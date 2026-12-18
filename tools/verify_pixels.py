"""Read-only glyph geometry regression for the two known Chinese font packs."""
import argparse
from array import array
from collections import Counter
from hashlib import sha256
from pathlib import Path
from statistics import median
from struct import unpack_from
import sys

from verify_offsets import BEFORE, AFTER, ROOT, SIZES, read_table, require


THRESHOLDS = (32, 64, 96, 128, 160, 192, 224)
# First remapped Han index in each atlas of the pinned Chinese pack.
FIRST = {16: 5679, 18: 5679, 20: 5679, 24: 5679, 28: 5683, 30: 5679, 32: 5679, 36: 1068}


def load(path, digest):
    data = path.read_bytes()
    require(sha256(data).hexdigest() == digest, f"Unexpected SHA-256 for {path}")
    return data


def entries(data):
    _, count, _, sector = unpack_from("<4I", data)
    names = data[40 + count * 8:sector].split(b"\0", count)[:count]
    for i, name in enumerate(names):
        start, length = unpack_from("<II", data, 40 + i * 8)
        pos = start * sector
        yield name.decode("utf8"), pos, memoryview(data)[pos:pos + length]


def decode_atlas(data):
    """Decode the CZ1 alpha plane. The enclosing pack has already been authenticated."""
    start, w, h, depth = unpack_from("<IHHH", data, 4)
    require(data[:3] == b"CZ1" and depth == 8, "Unexpected atlas format")
    palette = bytes(data[start + 3:start + 1024:4])
    start += 1024
    blocks, = unpack_from("<I", data, start)
    cursor = start + 4 + 8 * blocks
    out = bytearray()
    singles = [bytes([v]) for v in range(256)]
    for block in range(blocks):
        words, length = unpack_from("<II", data, start + 4 + 8 * block)
        codes = array("H", bytes(data[cursor:cursor + 2 * words]))
        if sys.byteorder == "big":
            codes.byteswap()
        cursor += words * 2
        table = singles.copy()
        prev = table[codes[0]]
        expected = len(out) + length
        for code in codes:
            curr = prev + prev[:1] if code == len(table) else table[code]
            out.extend(curr)
            table.append(prev + curr[:1])
            prev = curr
        require(len(out) == expected, "Unexpected CZ1 block size")
    require(cursor == len(data) and len(out) == w * h, "Unexpected CZ1 image size")
    return w, out.translate(palette)


def glyph_rows(plane, width, block, index):
    line, column = divmod(index, 100)
    pos = line * block * width + column * block
    return [plane[pos + j * width:pos + j * width + block] for j in range(block)]


def measure(before, after, size, rows):
    records = [(pos, data) for name, pos, data in entries(before) if name == f"info{size}"]
    pictures = [data for name, _, data in entries(before)
                if name.endswith(str(size)) and data[:3] == b"CZ1"]
    require(len(records) == (2 if size == 16 else 1), f"{size} info count")
    require(len(pictures) == (5 if size == 16 else 4), f"{size} atlas count")
    require(all(data == pictures[0] for data in pictures), f"{size} style mismatch")
    pos, data = records[0]
    for start, duplicate in records[1:]:
        require(duplicate == data and after[start:start+len(data)] == after[pos:pos+len(data)],
                f"{size} duplicate info mismatch")
    width, plane = decode_atlas(pictures[0])
    actual, block, count = unpack_from("<3H", data)
    require(actual == size and block == size + 1 and count != 100, "Unexpected metrics")
    mapping = 6 + 3 * count
    for offset, shift, font_size, letter in rows:
        if font_size != size:
            continue
        index, = unpack_from("<H", data, mapping + 2 * ord(letter))
        require(FIRST[size] <= index < count and
                offset in (start + 8 + 3 * index for start, _ in records),
                f"Wrong Han glyph or Y field at {offset}")
        require(before[offset] == 0 and after[offset] == shift % 256, f"Wrong shift at {offset}")
    refs = [[] for _ in THRESHOLDS]
    sample = {}
    seen = set()
    for code in range(0x4E00, 0xA000):
        index, = unpack_from("<H", data, mapping + 2 * code)
        if not index:
            continue
        require(index < count and index not in seen, "Index out of range or aliased")
        seen.add(index)
        peaks = list(map(max, glyph_rows(plane, width, block, index)))
        y, = unpack_from("<b", data, 8 + 3 * index)
        new_y, = unpack_from("<b", after, pos + 8 + 3 * index)
        candidate = index >= FIRST[size]
        centers = []
        for i, threshold in enumerate(THRESHOLDS):
            ink = [j for j, a in enumerate(peaks) if a >= threshold]
            if not ink and not candidate:
                continue
            require(ink, f"Blank glyph {size} U+{code:04X}")
            lo, hi = ink[0], ink[-1] + 1
            center = (lo + hi) / 2 + y
            if candidate:
                centers.append(center)
            elif hi - lo >= size * 0.8:
                refs[i].append(center)
        if candidate:
            require(y == 0, "Expected zero original Y")
            edge = max((v for j, v in enumerate(peaks) if not 0 <= j + new_y < size), default=0)
            sample[chr(code)] = (centers, new_y, edge)
        else:
            require(new_y == y, "Existing Han glyph moved")
    require(len(sample) == (861 if size == 36 else 1434), f"{size} sample size")
    require(min(map(len, refs)) > 500, f"{size} too few reference characters")
    targets = list(map(median, refs))
    result = {}
    for char, (centers, shift, edge) in sample.items():
        delta = [v - target for v, target in zip(centers, targets)]
        result[char] = (shift, delta[3], median(delta), edge)
    require(sum(v[0] != 0 for v in result.values()) == SIZES[size], f"{size} count")
    return result


def check(original, fixed, app=None):
    rows = read_table()
    if app:
        require((ROOT / "offsets.csv").read_bytes() in app.read_bytes(),
                "Application does not embed this exact table")
    before, after = load(original, BEFORE), load(fixed, AFTER)
    expected = bytearray(before)
    for offset, shift, _, _ in rows:
        expected[offset] = shift % 256
    require(expected == after, "Bytes outside the expected changes differ")
    del expected
    counts = Counter()
    sensitive = []
    print("size   tested   moved   better@128   tied@128   worse@128   edge>0   edge>=128")
    for size in sorted(SIZES):
        measurements = measure(before, after, size, rows)
        c = Counter(tested=len(measurements))
        for char, (shift, main, wide, edge) in measurements.items():
            if not shift:
                continue
            c["moved"] += 1
            error = abs(main + shift) - abs(main)
            c["better" if error < 0 else "tied" if error == 0 else "worse"] += 1
            c["faint"] += edge > 0
            c["solid"] += edge >= 128
            if abs(wide + shift) > abs(wide):
                sensitive.append(f"{size}/U+{ord(char):04X}")
        counts.update(c)
        print(f'{size:4} {c["tested"]:8} {c["moved"]:7} {c["better"]:12} {c["tied"]:10}'
              f' {c["worse"]:11} {c["faint"]:8} {c["solid"]:11}')
    require(counts["tested"] == 10899 and counts["moved"] == 2184, "Wrong sample size")
    require(counts["solid"] == counts["worse"] == 0, "Core ink regression")
    print("PASS: byte identity, signed Y, duplicate records, style atlases and alpha >= 128")
    print(f'REVIEW: {counts["faint"]} shifted glyphs have faint ink beyond nominal height.')
    print(f"REVIEW: {len(sensitive)} wider-threshold median regressions:", " ".join(sensitive))
    print("Geometry only. Actual game clipping and optical perception are not measured.")


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--before", type=Path, required=True, help="Unmodified Chinese FONT.PAK")
    p.add_argument("--after", type=Path, required=True, help="Fixed FONT.PAK")
    p.add_argument("--app", type=Path, help="Optional uncompressed WinUI application DLL, read as bytes only")
    args = p.parse_args()
    try:
        check(args.before, args.after, args.app)
    except (ValueError, OSError, IndexError) as exc:
        p.exit(1, f"FAIL: {exc}\n")
