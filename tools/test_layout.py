"""Windows desktop smoke test for native WinUI rows. Does not open a game or look up Steam."""
import os
from pathlib import Path
import shutil
import subprocess
import tempfile


ROOT = Path(__file__).resolve().parents[1]


def run(work):
    for path in [*ROOT.glob("*.cs"), ROOT / "offsets.csv"]:
        shutil.copyfile(path, work / path.name)
    gui = work / "WinUI"
    shutil.copytree(ROOT / "WinUI", gui, ignore=shutil.ignore_patterns("bin", "obj", "publish", ".vs"))
    shutil.copyfile(ROOT / "tools/LayoutTest.cs", gui / "LayoutTest.cs")
    code = gui / "MainWindow.xaml.cs"
    body = code.read_text("utf-8")
    hook = "string folder = Program.InitialFolder ?? Patch.Detect();"
    if body.count(hook) != 1:
        raise RuntimeError("The UI entry point has changed. Update the test hook first.")
    code.write_text(body.replace(hook, "if (await CheckLayoutAsync()) return;\n            string folder = null;"),
                    encoding="utf-8")
    project = "LBEE.WinUI.csproj"
    subprocess.run(["dotnet", "restore", project, "-r", "win-x64", "-p:Platform=x64",
                    "--locked-mode", "--source", "https://api.nuget.org/v3/index.json"],
                   cwd=gui, check=True, timeout=240)
    subprocess.run(["dotnet", "build", project, "--no-restore", "-c", "Release", "-r", "win-x64",
                    "-p:Platform=x64", "-v:q"], cwd=gui, check=True, timeout=240)
    exe, = (gui / "bin").rglob("LBEE-FontFix-v1.1.0.exe")
    subprocess.run([exe, "--ui", "--game", str(work)], cwd=exe.parent, check=True, timeout=45)
    text = (exe.parent / "layout.txt").read_text("utf-8-sig")
    print(text, end="")
    if not text.rstrip().endswith("PASS WinUI layout and conditional disk-space text"):
        raise RuntimeError("The native layout check failed")


if __name__ == "__main__":
    if os.name != "nt":
        raise SystemExit("This test needs an interactive Windows x64 desktop.")
    with tempfile.TemporaryDirectory(prefix="lbui-") as folder:
        run(Path(folder))
