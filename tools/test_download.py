"""Check the compiled application over loopback. Windows x64, .NET 10 SDK and Python 3.9+.

Supply the application DLL from a trusted WinUI 3 build.
No game, upstream files or internet needed.
Every attempt starts a new process in its own staging folder.
"""
import hashlib
import http.server
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import threading

ROOT = Path(__file__).resolve().parents[1]
BODY = hashlib.shake_256(b"LBEE deterministic HTTP fixture").digest(2 * 1024**2 + 7031)
PIN = hashlib.sha256(BODY).hexdigest().upper()
CUT = 254693
JACK = "LBEE_TranslationPatch.zip"
FULL = "LBEE_Uncensored_Patch_v1.7.6_setup.exe"


class Server(http.server.BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def do_GET(self):
        mode = self.path[1:]
        requested = self.headers.get("Range")
        self.server.calls.append((mode, requested))
        start = int(requested[6:-1]) if requested and mode not in ("ignore", "shorter") else 0
        if mode == "busy":
            self.send_error(503)
            return
        self.send_response(206 if start else 200)
        if start:
            first = start + int(mode == "wrong")
            self.send_header("Content-Range", f"bytes {first}-{len(BODY)-1}/{len(BODY)}")
        if mode not in ("overflow", "short", "unknown"):
            self.send_header("Content-Length", str(len(BODY) - start + int(mode == "length")))
        self.send_header("Connection", "close")
        self.end_headers()
        data = BODY[start:]
        if mode == "overflow":
            data += b"!"
        if mode == "damage":
            data = data[:-1] + bytes([data[-1] ^ 1])
        if mode in ("short", "cut"):
            data = data[:CUT]
        if mode == "shorter":
            data = data[:127]
        try:
            self.wfile.write(data)
        except (BrokenPipeError, ConnectionAbortedError, ConnectionResetError):
            pass


def run(exe, tmp, srv):
    # Load the actual application assembly, not a second copy of the download code.
    dotnet = shutil.which("dotnet")
    if not dotnet:
        raise SystemExit("The .NET 10 SDK is required.")
    shutil.copyfile(ROOT / "tools/DownloadTest.cs", tmp / "Program.cs")
    (tmp / "probe.csproj").write_text(
        '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework>'
        '<NuGetAudit>false</NuGetAudit><OutputType>Exe</OutputType></PropertyGroup></Project>', "utf-8")
    subprocess.run([dotnet, "build", "-o", tmp/"build", "--nologo", "-v:q"], cwd=tmp, check=True, timeout=90)
    env = dict(os.environ, PATH=str(exe.parent)+os.pathsep+os.environ["PATH"])
    count = 0

    def package(name, key=JACK):
        folder = tmp / name
        folder.mkdir(exist_ok=True)
        return folder / key

    def record(local):
        return Path(str(local) + ".lbee.resume")

    def legacy(local):
        return Path(str(local) + ".lbee.part")

    def attempt(local, route, start=0, code=0, msg="", action="-", digest=PIN):
        nonlocal count
        count += 1
        stage = tmp / f"stage {count}"
        stage.mkdir()
        url = f"http://127.0.0.1:{srv.server_port}/{route}"
        before = len(srv.calls)
        proc = subprocess.run([dotnet, tmp/"build/probe.dll", exe, url, local, stage, str(len(BODY)), digest, action],
                              cwd=tmp, env=env, capture_output=True, encoding="utf-8", timeout=20)
        assert proc.returncode == code and msg in proc.stdout, (route, proc.stdout, proc.stderr)
        wanted = [] if start is None else [(route, f"bytes={start}-" if start else None)]
        assert srv.calls[before:] == wanted, (route, wanted, srv.calls[before:])
        assert not list(local.parent.glob(".lbee-*.tmp"))
        f = stage / local.name
        actual = f.read_bytes() if f.is_file() else b""
        if code == 0:
            assert actual == BODY and proc.stdout.strip().endswith("OK")
            assert not record(local).exists() or action == "race"
        print(f"  {count:02d} {local.parent.name} {route}: start={start} staged={len(actual)} exit={code}")
        return actual, proc.stdout

    for key in (JACK, FULL):
        local = package("jack" if key == JACK else "full", key)
        for i in (0, 1):
            data, log = attempt(local, "cut", CUT*i, 1, "已保存")
            assert data == BODY[:CUT*(i+1)] and record(local).is_file()
            assert f"{len(data):,} 字节" in log and not legacy(local).exists()
        attempt(local, "resume", 2*CUT, msg="509,386 字节")
    print("PASS both routes: 0 -> 254693 -> 509386 -> pinned body")

    local = package("legacy")
    old = legacy(local)
    old.write_bytes(BODY[:13993])
    old.chmod(0o444)
    stamp = old.stat().st_mtime_ns
    try:
        a, _ = attempt(local, "cut", 13993, 1, "已保存")
        b, _ = attempt(local, "cut", len(a), 1, "已保存")
        attempt(local, "resume", len(b))
        assert old.read_bytes() == BODY[:13993] and old.stat().st_mtime_ns == stamp
    finally:
        old.chmod(0o600)
    print("PASS read-only legacy prefix never overwritten")

    local = package("cancel")
    attempt(local, "full", None, 2, "已取消下载", "pre")
    assert not record(local).exists()
    a, _ = attempt(local, "full", 0, 2, "已保存", "cancel")
    b, _ = attempt(local, "resume", len(a), 2, "已保存", "cancel")
    assert 0 < len(a) < len(b) < len(BODY)
    attempt(local, "resume", len(b))
    print("PASS cancel twice, then resume")

    local = package("network")
    attempt(local, "cut", 0, 1, "已保存")
    checkpoint = record(local).read_bytes()
    for route, text in [("shorter", "仍可从"), ("wrong", "续传位置"), ("length", "长度异常"),
                        ("overflow", "长度异常"), ("damage", "SHA-256"), ("busy", "仍可从")]:
        attempt(local, route, CUT, 1, text)
        assert record(local).read_bytes() == checkpoint
    attempt(local, "ignore", CUT, msg="服务器未接受续传")
    attempt(local, "full")
    attempt(local, "short", 0, 1, "已保存")
    attempt(local, "unknown", CUT)
    print("PASS 200/206, malformed responses, unknown length and intact previous checkpoint")

    local = package("bad-legacy")
    legacy(local).write_bytes(b"?" * 7000)
    attempt(local, "resume", 7000, 1, "SHA-256")
    attempt(local, "ignore", 7000)
    assert legacy(local).read_bytes() == b"?" * 7000
    legacy(local).write_bytes(BODY + b"x")
    attempt(local, "full", None, 1, "过大")
    legacy(local).write_bytes(BODY)
    attempt(local, "full", None)
    print("PASS bad prefix rejected, whole 200 replaces only stage, complete cache checked offline")

    local = package("tamper")
    attempt(local, "cut", 0, 1, "已保存")
    sealed = record(local).read_bytes()
    for bad in (b"foreign", sealed[:-7], bytes([sealed[0]^1])+sealed[1:], sealed[:-5]+bytes([sealed[-5]^1])+sealed[-4:]):
        record(local).write_bytes(bad)
        attempt(local, "full", None, 1, "续传记录损坏")
        assert record(local).read_bytes() == bad
    record(local).write_bytes(sealed)
    attempt(local, "full", None, 1, "续传记录损坏", digest="0"*64)
    other = package("moved")
    shutil.copyfile(record(local), record(other))
    attempt(other, "full", None, 1, "续传记录损坏")
    assert record(other).read_bytes() == sealed
    print("PASS altered contents, mismatched package and relocated cache refused before request")

    # A separate process holds a read handle without delete sharing on Windows.
    with record(local).open("rb") as held:
        attempt(local, "cut", CUT, 1, "本次新增进度未保存")
        assert held.read() == sealed
    assert record(local).read_bytes() == sealed
    attempt(local, "resume", CUT)
    local = package("race")
    attempt(local, "cut", 0, 1, "本次新增进度未保存", "race")
    assert record(local).read_bytes() == b"foreign"
    print("PASS update denied or foreign file created: no overwrite")
    print(f"PASS {count} separate processes, {len(srv.calls)} loopback requests")


if __name__ == "__main__":
    if not __debug__:
        raise SystemExit("Assertions must be enabled.")
    if len(sys.argv) != 2 or Path(sys.argv[1]).suffix.lower() != ".dll":
        raise SystemExit("Pass the trusted, uncompressed LBEE-FontFix-v1.1.0.dll from the build directory.")
    exe = Path(sys.argv[1]).resolve(strict=True)
    with tempfile.TemporaryDirectory(prefix="LBEE download ") as d, \
            http.server.ThreadingHTTPServer(("127.0.0.1", 0), Server) as server:
        server.calls = []
        thread = threading.Thread(target=server.serve_forever, daemon=True)
        thread.start()
        try:
            run(exe, Path(d).resolve(), server)
        finally:
            server.shutdown()
            thread.join(timeout=3)
