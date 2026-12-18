"""Windows release regression tests. Only read the specified copy. CLI targets a temporary fixture."""
import argparse
from hashlib import sha256
from pathlib import Path
import shutil
import subprocess
from tempfile import TemporaryDirectory


def snapshot(root):
    return {p.relative_to(root): sha256(p.read_bytes()).digest() if p.is_file() else None
            for p in root.rglob("*")}


def expect_rejection(root, filename, exe):
    before = snapshot(root)
    for mode in (["--check"], ["--deploy", "--mode", "font"]):
        result = subprocess.run([exe, *mode, "--game", root],
                                cwd=root, capture_output=True, encoding="utf-8", timeout=30)
        last = result.stdout.strip().splitlines()[-1]
        if result.returncode != 21 or not last.startswith("21 ERROR ") or filename not in last:
            raise AssertionError(f"{mode} should reject {filename}: {result.stdout}")
        if snapshot(root) != before:
            raise AssertionError(f"{mode} modified the fixture")
        print(f"OK: {' '.join(mode)} rejected {filename} without writes")


def run_checks(source, root, exe):
    files = root / "files"
    files.mkdir()
    # Reach the identity checks without copying several GiB of game assets.
    for name in "BATTLE GM PT OTHCG SYSCG PARTS SYSCG2 EVENTCG VOICE0 FONT".split():
        (files / (name + ".PAK")).touch()
    script = files / "SCRIPT.PAK"
    shutil.copyfile(source / "files" / script.name, script)
    main = root / "LITBUS_WIN32.exe"
    main.write_bytes(b"invalid")
    expect_rejection(root, main.name, exe)
    shutil.copyfile(source / main.name, main)
    script.write_bytes(bytes(18368940))
    expect_rejection(root, script.name, exe)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game", type=Path, help="Test copy with a supported game executable")
    parser.add_argument("--app", type=Path, required=True, help="Trusted v1.1.1 release executable")
    args = parser.parse_args()
    if args.app.name.lower() != "lbee-fontfix-v1.1.1.exe":
        parser.error("Use the single-file v1.1.1 release, never the historical EXE.")
    with TemporaryDirectory(prefix="LBEE test ") as tmp:
        run_checks(args.game, Path(tmp), args.app.resolve(strict=True))
