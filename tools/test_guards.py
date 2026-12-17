"""Windows regression tests. Only read from the supplied game, run against a temporary fixture."""
import argparse
from hashlib import sha256
from pathlib import Path
import shutil
import subprocess
from tempfile import TemporaryDirectory


def snapshot(root):
    return {p.relative_to(root): sha256(p.read_bytes()).digest() if p.is_file() else None
            for p in root.rglob("*")}


def expect_rejection(root, filename):
    before = snapshot(root)
    for mode in ("--check", "--deploy"):
        result = subprocess.run([root / "LBEE-FontFix.exe", mode, "--game", root],
                                cwd=root, capture_output=True, encoding="utf-8", timeout=30)
        last = result.stdout.strip().splitlines()[-1]
        if result.returncode != 21 or not last.startswith("21 ERROR ") or filename not in last:
            raise AssertionError(f"{mode} should reject {filename}: {result.stdout}")
        if snapshot(root) != before:
            raise AssertionError(f"{mode} modified the fixture")
        print(f"OK: {mode} rejected {filename} without writes")


def run_checks(source, root):
    shutil.copyfile(Path(__file__).resolve().parents[1] / "LBEE-FontFix.exe", root / "LBEE-FontFix.exe")
    files = root / "files"
    files.mkdir()
    # Reach the identity checks without copying several GiB of game assets.
    for name in "BATTLE GM PT OTHCG SYSCG PARTS SYSCG2 EVENTCG VOICE0 FONT".split():
        (files / (name + ".PAK")).touch()
    script = files / "SCRIPT.PAK"
    shutil.copyfile(source / "files" / script.name, script)
    main = root / "LITBUS_WIN32.exe"
    main.write_bytes(b"invalid")
    expect_rejection(root, main.name)
    shutil.copyfile(source / main.name, main)
    script.write_bytes(bytes(18368940))
    expect_rejection(root, script.name)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game", type=Path, help="Steam game directory with a supported executable")
    with TemporaryDirectory(prefix="LBEE test ") as tmp:
        run_checks(parser.parse_args().game, Path(tmp))
