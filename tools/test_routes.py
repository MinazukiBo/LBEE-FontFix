"""Compile a private fixture build. No game, network or upstream executable is used."""
import hashlib
import os
from pathlib import Path
import re
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[1]
FONT = "files/FONT.PAK"
DLL = "dsound.dll"
EXE = "LITBUS_WIN32.exe"
IMAGES = "BATTLE GM OTHCG PARTS PT SYSCG SYSCG2 EVENTCG".split()
keys = [DLL, FONT, "files/SCRIPT.PAK", "files/VOICE0.PAK"] + ["files/" + x + ".PAK" for x in IMAGES]
stock = {k: ("stock " + k).encode() for k in keys if k != DLL}
stock[EXE] = b"synthetic main"
full = {k: ("full " + k).encode() for k in keys}
full[FONT] = bytes(2934)
full[EXE] = stock[EXE]
jack = dict(full)
for k in ("files/VOICE0.PAK", "files/EVENTCG.PAK", "files/SYSCG2.PAK"):
    jack[k] = stock[k]
jack["files/SCRIPT.PAK"] = b"jack script"
jack["files/OTHCG.PAK"] = b"jack image"
fixed = bytes([1]) * 2934
variant = bytes([2]) * 2934
platform = [] if os.name == "nt" else ["mono"]


def sha(data):
    return hashlib.sha256(data).hexdigest().upper()


def build(tmp):
    # Only substitute input fingerprints, the embedded offset resource and the
    # package producer. Keep the real CLI, checks, DPAPI, I/O and undo engine.
    src = {p.name: p.read_text("utf-8") for p in ROOT.glob("*.cs")}
    for key, value in dict(BaseExe=stock[EXE], VanillaFont=stock[FONT],
                           BaseVoice=stock["files/VOICE0.PAK"], ChineseScript=jack["files/SCRIPT.PAK"],
                           PreviousOth=jack["files/OTHCG.PAK"], SteamScriptSha1=stock["files/SCRIPT.PAK"],
                           Before=full[FONT], After=fixed, Script=full["files/SCRIPT.PAK"]).items():
        f = "Patch.cs" if key in ("Before", "After", "Script") else "Resources.cs"
        pattern = r'(const string ' + key + r' = ")([A-F0-9]{40,64})"'
        digest = hashlib.sha1(value).hexdigest().upper() if key == "SteamScriptSha1" else sha(value)
        src[f], n = re.subn(pattern, lambda m: m[1] + digest + '"', src[f])
        assert n == 1, key
    src["Patch.cs"] = src["Patch.cs"].replace(
        "964D3DD5FCC45AFF84523A3BBE4FD66B74DA2D8C8D7A75344387E1EAF570B11A", sha(variant))
    def resource(m):
        name = {'Oth': 'files/OTHCG.PAK', 'Voice': 'files/VOICE0.PAK'}.get(m[1], m[1].strip('"'))
        d = hashlib.sha1(stock[name]).hexdigest().upper() if len(m[2]) == 40 else sha(full[name])
        return m[0].replace(m[2], d)
    src["Resources.cs"] = re.sub(r'\{("[^"]+"|Oth|Voice),\s*"([A-F0-9]{40,64})"', resource, src["Resources.cs"])
    src["Packages.cs"] = '''
using System;
using System.IO;
using System.Threading;
internal static class Packages {
    internal static void Build(Mode mode,string game,string work,string stage,CancellationToken token,Action<string,int> progress) {
        if (mode == Mode.Font) throw new Exception("Font-only called the producer");
        foreach (string k in Resources.Scope(mode)) {
            string f = Resources.At(stage,k);
            if (k == Resources.Font) File.WriteAllBytes(f,new byte[2934]);
            else if (mode == Mode.Jack && k == Resources.Script) File.WriteAllText(f,"jack script");
            else if (mode == Mode.Jack && k == Resources.Oth) File.WriteAllText(f,"jack image");
            else File.WriteAllText(f,"full "+k);
        }
        string alteration = Environment.GetEnvironmentVariable("LBEE_TEST_CHANGE");
        if (alteration == "game") File.WriteAllText(Resources.At(game,"files/GM.PAK"),"changed externally");
        if (alteration == "stage") File.WriteAllText(Resources.At(stage,Resources.Dll),"wrong DLL");
    }
}
'''
    hook = "done.Push(k);"
    assert src["Operations.cs"].count(hook) == 1
    src["Operations.cs"] = src["Operations.cs"].replace(hook, hook + '''
                if (before != "-" && after != "-" && Environment.GetEnvironmentVariable("LBEE_TEST_CHANGE") == "partial") {
                    File.Move(current,prior);
                    throw new IOException("injected partial replacement");
                }
''')
    hook = "File.Replace(next,History.Index,previous);"
    assert src["Operations.cs"].count(hook) == 1
    src["Operations.cs"] = src["Operations.cs"].replace(hook, hook + '''
            if (Environment.GetEnvironmentVariable("LBEE_TEST_CHANGE") == "commit")
                throw new IOException("injected after index swap");
            if (Environment.GetEnvironmentVariable("LBEE_TEST_CHANGE") == "index")
                File.WriteAllText(History.Index,"changed after commit");
''')
    hook = "else File.Replace(source,current,prior);"
    assert src["Operations.cs"].count(hook) == 1
    src["Operations.cs"] = src["Operations.cs"].replace(hook, hook + '''
                if (done.Count == 1 && Environment.GetEnvironmentVariable("LBEE_TEST_CHANGE") == "displaced") {
                    File.WriteAllText(current,"changed after swap");
                    throw new IOException("foreign update");
                }
                if (done.Count.ToString() == Environment.GetEnvironmentVariable("LBEE_TEST_FAIL"))
                    throw new IOException("injected after swap");
''')
    for path, body in src.items():
        (tmp / path).write_text(body, encoding="utf-8-sig")
    (tmp / "fixture.csv").write_text("Offset,Shift\n" + "".join(f"{i},1\n" for i in range(2934)), "ascii")
    csc = (Path(os.environ["SystemRoot"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
           if os.name == "nt" else "mcs")
    subprocess.run([csc, "-nologo", "-target:exe", "-out:fixture.exe", "-resource:fixture.csv,offsets.csv",
                    "-r:System.Drawing.dll", "-r:System.Windows.Forms.dll", "-r:System.Security.dll",
                    "-r:System.IO.Compression.dll", *src], cwd=tmp, check=True)


def snapshot(g, all_files=False):
    return {p.relative_to(g).as_posix(): (p.read_bytes(), p.stat().st_mtime_ns) if p.is_file() else None
            for p in g.rglob("*") if all_files or not p.relative_to(g).parts[0].startswith(".lbee-")}


def run(tmp):
    build(tmp)
    def game(name, files):
        g = tmp / name
        (g / "files").mkdir(parents=True)
        for k, data in files.items():
            (g / k).write_bytes(data)
        (g / "savedata").mkdir()
        (g / "savedata/user.sav").write_bytes(b"unchanged")
        (g / "files/other.mod").write_bytes(b"keep")
        return g

    def call(g, args, code=0, fail=0, readonly=False, change=""):
        old = snapshot(g, True) if readonly else None
        env = dict(os.environ, LBEE_TEST_FAIL=str(fail), LBEE_TEST_CHANGE=change)
        result = subprocess.run([*platform, str(tmp / "fixture.exe"), *args.split(), "--game", str(g)],
                                capture_output=True, cwd=tmp, env=env, timeout=60)
        assert result.returncode == code, (args, result.returncode, result.stdout.decode(), result.stderr.decode())
        if change == "partial":
            assert b"injected partial replacement" in result.stdout
        if change == "commit":
            assert b"injected after index swap" in result.stdout
        if fail:
            assert b"injected after swap" in result.stdout
        if readonly:
            assert old == snapshot(g, True)
        assert (g / "savedata/user.sav").read_bytes() == b"unchanged"
        assert (g / "files/other.mod").read_bytes() == b"keep"

    def assert_state(g, expected):
        for k in keys + [EXE]:
            p = g / k
            assert (p.read_bytes() if p.exists() else None) == expected.get(k), k

    g = game("Steam original", stock)
    call(g, "--check", 11, readonly=True)
    call(g, "--deploy", 20, readonly=True)
    call(g, "--deploy --mode font", 21, readonly=True)
    call(g, "--deploy --mode junk", 20, readonly=True)
    call(g, "--deploy --mode jack --mode full", 20, readonly=True)
    call(g, "--check --mode jack", 20, readonly=True)
    call(g, "--undo", 20, readonly=True)
    call(g, "--undo --mode jack", 21, readonly=True)
    for route, output in (("jack", jack), ("full", full)):
        call(g, "--deploy --mode " + route)
        assert_state(g, {**output, FONT: fixed})
        call(g, "--check", readonly=True)
        call(g, "--deploy --mode jack", 21, readonly=True)
        call(g, "--deploy --mode font", 21, readonly=True)
        if route == "full":
            call(g, "--deploy --mode full", 21, readonly=True)
        call(g, "--undo --mode " + route)
        assert_state(g, stock)
        print("OK: Steam ->", route, "-> Steam, new DLL removed")
    for label, data in (("standalone", jack), ("complete", full), ("variant", {**jack, FONT:variant})):
        g = game(label, data)
        old = snapshot(g)
        call(g, "--check", 10, readonly=True)
        call(g, "--deploy --mode font")
        assert {k for k,v in snapshot(g).items() if old.get(k)!=v} == {FONT}
        call(g, "--undo --mode font")
        assert_state(g, data)
        call(g, "--undo --mode jack", 21, readonly=True)
        call(g, "--undo --mode full", 21, readonly=True)
        print("OK: only FONT.PAK changed and exact prior font restored:", label)
    g = game("layers", stock)
    call(g, "--deploy --mode jack")
    call(g, "--deploy --mode full")
    call(g, "--undo --mode jack", 21, readonly=True)
    call(g, "--undo --mode font")
    assert_state(g, full)
    call(g, "--deploy --mode font")
    call(g, "--undo --mode full", 21, readonly=True)
    call(g, "--undo --mode font")
    call(g, "--undo --mode full")
    assert_state(g, {**jack, FONT:fixed})
    call(g, "--undo --mode jack")
    assert_state(g, stock)
    print("OK: paired and later font layers, reverse-order checks")
    for route, data, n in (("jack",stock,3),("full",stock,5),("font",jack,1)):
        g = game("failure"+route, data)
        call(g, "--deploy --mode "+route, 24, n)
        assert_state(g, data)
        call(g, "--deploy --mode "+route)
        after = snapshot(g)
        call(g, "--undo --mode "+route, 24, n)
        assert {k:v[0] for k,v in after.items() if v} == {k:v[0] for k,v in snapshot(g).items() if v}
        call(g, "--undo --mode "+route)
        assert_state(g, data)
        print("OK: rollback and retry for apply and undo",route)
    for fault in ("partial", "commit"):
        g = game(fault, stock)
        call(g, "--deploy --mode jack", 24, change=fault)
        assert_state(g, stock)
        call(g, "--check", 11, readonly=True)
        call(g, "--deploy --mode jack")
        index = g / ".lbee-history/stack.dat"
        installed = index.read_bytes()
        call(g, "--undo --mode jack", 24, change=fault)
        assert_state(g, {**jack, FONT:fixed})
        assert index.read_bytes() == installed
        call(g, "--undo --mode font", 24, change=fault)
        assert_state(g, {**jack, FONT:fixed})
        assert index.read_bytes() == installed
        call(g, "--undo --mode font")
        assert_state(g, jack)
        call(g, "--undo --mode jack")
        assert_state(g, stock)
        print("OK: recover files and index on apply, undo and bundled font undo:", fault)
    g = game("index conflict", stock)
    call(g, "--deploy --mode full", 24, change="index")
    assert_state(g, stock)
    assert (g / ".lbee-history/stack.dat").read_bytes() == b"changed after commit"
    assert (g / ".lbee-history/pending").exists()
    assert list(g.glob(".lbee-stage-*/displaced/stack.dat"))
    call(g, "--check", 21, readonly=True)
    g = game("mid-operation",stock)
    call(g,"--deploy --mode jack",24,change="stage",readonly=True)
    call(g,"--deploy --mode full",24,change="game")
    assert_state(g,{**stock,"files/GM.PAK":b"changed externally"})
    g = game("conflict during rollback",stock)
    call(g,"--deploy --mode jack",24,change="displaced")
    assert (g / DLL).read_bytes()==b"changed after swap"
    assert (g / ".lbee-history/pending").exists() and list(g.glob(".lbee-stage-*"))
    call(g,"--deploy --mode jack",21,readonly=True)
    g = game("external Jack",jack)
    call(g,"--deploy --mode full")
    call(g,"--undo --mode full")
    assert_state(g,jack)
    call(g,"--undo --mode jack",21,readonly=True)
    print("OK: staged substitution, mid-operation change and pre-existing third-party install")
    g = game("unknown", {**stock, DLL:b"unrelated"})
    call(g, "--deploy --mode jack", 21, readonly=True)
    g = game("unknown-image", {**stock,"files/GM.PAK":b"modified"})
    call(g, "--deploy --mode full", 21, readonly=True)
    g = game("bad-script", {**jack, "files/SCRIPT.PAK":b"unknown"})
    call(g, "--deploy --mode font", 21, readonly=True)
    g = game("legacy", {**jack, "files/FONT.PAK.before-apply-old.bak":b"not a manifest"})
    call(g, "--undo --mode jack", 21, readonly=True)
    call(g, "--undo --mode font", 21, readonly=True)
    (g / "files/VOICE0.PAK.bak").write_bytes(b"history")
    call(g, "--deploy --mode full", 21, readonly=True)
    g = game("foreign",stock)
    call(g,"--deploy --mode jack")
    (g / DLL).write_bytes(b"later change")
    call(g,"--undo --mode jack",21,readonly=True)
    (g / DLL).write_bytes(jack[DLL])
    backup = next((g / ".lbee-history").glob("*/files/FONT.PAK"))
    backup.write_bytes(b"damaged")
    call(g,"--undo --mode jack",24,readonly=True)
    index = g / ".lbee-history/stack.dat"
    index.write_bytes(b"tampered")
    call(g,"--undo --mode jack",21,readonly=True)
    g = game("interruption", full)
    (g / ".lbee-history").mkdir()
    (g / ".lbee-history/pending").write_bytes(b"interrupted")
    call(g, "--deploy --mode font",21,readonly=True)
    if os.name != "nt":
        g = game("links", stock)
        (g / DLL).symlink_to(g / "savedata/user.sav")
        call(g,"--deploy --mode jack",21,readonly=True)
        g = game("linked backup", jack)
        call(g, "--deploy --mode font")
        backup = next((g / ".lbee-history").glob("*/files/FONT.PAK"))
        real = backup.with_name("original")
        backup.rename(real)
        backup.symlink_to(real)
        call(g, "--check", 21, readonly=True)
        call(g, "--undo --mode font", 24, readonly=True)
    print("OK: unknown resources, prior backups, later changes, corrupt backups/index, interruption")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory(prefix="lbee fixtures ") as d:
        run(Path(d).resolve())
