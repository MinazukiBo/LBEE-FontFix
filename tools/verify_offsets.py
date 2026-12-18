"""Read-only checks for the annotated offset table, font and optional v1.0.1 release."""
import argparse
import csv
import re
import xml.etree.ElementTree as ET
from collections import Counter
from hashlib import sha256
from pathlib import Path
from struct import unpack_from


ROOT = Path(__file__).resolve().parents[1]
BEFORE = "3fff3bb234b3954fb6a4f78cb12caa8955326aa5b83e296e3292c447addfcd04"
AFTER = "2e0c007a52df65461a51a8d9e0307943d451c5c5fea5b981dad4926b7954655d"
RELEASE = "96e368050311f43a0d34a14dfbc47e0b9d7e27726cafa0243c344e5f3da26ed5"
SIZES = {16: 706, 18: 45, 20: 58, 24: 111, 28: 315, 30: 91, 32: 622, 36: 236}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def read_table():
    rows = []
    unique = {}
    counts = Counter()
    with (ROOT / "offsets.csv").open(encoding="utf-8", newline="") as f:
        reader = csv.reader(f)
        require(next(reader, []) == ["Offset", "Shift", "FontSize", "Character"], "Bad CSV header")
        for line, (pos, shift, size, char) in enumerate(reader, 2):
            pos, shift, size = int(pos), int(shift), int(size)
            require(pos >= 0 and (not rows or rows[-1][0] < pos), f"Offset order at line {line}")
            require(shift in (-1, 0, 1, 2) and size in SIZES, f"Invalid value at line {line}")
            require(len(char) == 1 and "\u4e00" <= char <= "\u9fff", f"Invalid glyph at line {line}")
            key = size, char
            require(unique.setdefault(key, shift) == shift, f"Conflicting values at line {line}")
            counts[key] += 1
            rows.append((pos, shift, size, char))
    require(all(n == (2 if size == 16 else 1) for (size, _), n in counts.items()), "Duplicate table mismatch")
    require(Counter(s for (s, c), v in unique.items() if v) == SIZES, "Unexpected glyph totals")
    require(len({c for (_, c), v in unique.items() if v}) == 1468, "Unexpected character count")
    require(Counter(v for _, v, _, _ in rows) == {-1: 1392, 0: 44, 1: 1428, 2: 70}, "Shift totals")
    return rows


def verify_table(rows):
    table = "Offset,Shift\n" + "".join(f"{pos},{v}\n" for pos, v, _, _ in rows)
    require(sha256(table.encode("ascii")).hexdigest() ==
            "c6ab24736af5c06044a106ca5b8ae6f9e725909fca8aad3af305757cc3c15866", "Offset/Shift changed")
    # Keep the two unversioned releases separate from the current player download.
    build = (ROOT / "docs/BUILD.md").read_text("utf-8")
    require(f"LBEE-FontFix.exe v1.0.1 | `{RELEASE}`".lower() in build.lower(),
            "Missing v1.0.1 EXE digest in docs/BUILD.md")
    name = ET.parse(ROOT / "WinUI/LBEE.WinUI.csproj").findtext(".//AssemblyName") + ".exe"
    entry = re.search(re.escape(name) + r" \| `([a-fA-F0-9]{64})`", build)
    require(entry is not None, f"Missing {name} digest in docs/BUILD.md")
    for doc in ("README.md", "README-AGENT.md"):
        require(name in (ROOT / doc).read_text("utf-8"), f"Missing {name} in {doc}")
    require(entry[1].lower() in (ROOT / "README.md").read_text("utf-8").lower(),
            "Player download digest differs from docs/BUILD.md")


def verify_release(path):
    exe = path.read_bytes()
    require(sha256(exe).hexdigest() == RELEASE, "Not the published v1.0.1 EXE")
    require((ROOT / "offsets.csv").read_bytes() in exe, "Embedded table differs from offsets.csv")


def verify_font(path, rows):
    data = bytearray(path.read_bytes())
    digest = sha256(data).hexdigest()
    require(digest in (BEFORE, AFTER), "Expected the original Chinese font or the fixed font")
    _, count, _, sector = unpack_from("<4I", data)
    tables = []
    for index in range(count):
        block, length = unpack_from("<II", data, 40 + 8 * index)
        tables.append((block * sector, length))
    for pos, shift, size, char in rows:
        start, length = next((k, n) for k, n in tables if k <= pos < k + n)
        actual_size, _, glyphs = unpack_from("<HHH", data, start)
        header = 6
        if glyphs == 100:
            glyphs, = unpack_from("<H", data, start + 6)
            header = 8
        mapping = start + header + 3 * glyphs
        index, = unpack_from("<H", data, mapping + 2 * ord(char))
        require(actual_size == size and 0 < index < glyphs and
                pos == start + header + 3 * index + 2, f"Wrong glyph or Y field at {pos}")
        data[pos] = shift & 255
    require(sha256(data).hexdigest() == AFTER, "Applying the table did not reproduce the fixed font")
    for pos, _, _, _ in rows:
        data[pos] = 0
    require(sha256(data).hexdigest() == BEFORE, "Restoring the table did not reproduce the original font")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--font", type=Path, help="Optional local FONT.PAK, never modified")
    parser.add_argument("--release", type=Path, help="Optional published v1.0.1 EXE, never executed")
    args = parser.parse_args()
    try:
        rows = read_table()
        verify_table(rows)
        print(f"OK: {len(rows)} offsets, {sum(SIZES.values())} adjusted glyphs, 1468 characters, table SHA-256")
        historical = ROOT / "LBEE-FontFix.exe"
        if args.release or historical.is_file():
            verify_release(args.release or historical)
            print("OK: published v1.0.1 SHA-256 and embedded table")
        else:
            print("SKIP: historical EXE not included. Pass --release to check v1.0.1.")
        if args.font:
            verify_font(args.font, rows)
            print("OK: all glyph mappings, Y fields, apply and restore hashes (in memory)")
    except (ValueError, OSError, csv.Error, StopIteration) as exc:
        parser.exit(1, f"FAIL: {exc}\n")
