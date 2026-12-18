using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Threading;

internal static class Packages {
    const string Translator = "16536007E796C80C0D891FCE6150CF89C5BC82C0F216BE038F96FF0E25B1E74D";
    const string Luck = "65262DA6F8B1C2AEF4F2CD67964BB0E01CB0EF80616E32575EF2F4785248D959";
    const string Cz = "2657601E798EF7B4B69005525F599EF76D5871E7D07A883825D7C0A154CAEF64";
    const string Merger = "EE8882FA3C50C38C6575C83DE3ABC0B0FD85B1377B81F0374C4F71E29F38846E";
    const string Voices = "BAB6B75B9E65D635B175B1F36A0986584835CADF94F4197125943F0193CBF623";

    static void Extract(ZipArchiveEntry entry,string target) {
        if (entry == null) throw new InvalidDataException("安装包不完整，缺少文件 " + Path.GetFileName(target));
        Resources.Match(target,"-");
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        using (var input = entry.Open())
        using (var output = new FileStream(target,FileMode.CreateNew,FileAccess.Write))
            input.CopyTo(output);
    }

    // The pinned v1.7.6 EXE contains a normal ZIP after its launcher, with
    // a 20-byte trailer. Only read the archive; never launch the installer.
    internal static void Unpack(Mode mode,string package,string work,string stage,string tools) {
        bool jack = mode == Mode.Jack;
        using (var locked = File.OpenRead(package)) {
            Resources.Match(package,jack ? Download.JackHash : Patch.SetupHash);
            string archive = package;
            if (!jack) {
                archive = Path.Combine(work,"payload.zip");
                using (var output = new FileStream(archive,FileMode.CreateNew,FileAccess.Write)) {
                    locked.Position = 371200;
                    locked.CopyTo(output);
                    output.SetLength(output.Length-20);
                }
            }
            using (var stream = File.OpenRead(archive))
            using (var zip = new ZipArchive(stream,ZipArchiveMode.Read)) {
                if (jack) {
                    const string prefix = "LBEE_TranslationPatch/";
                    foreach (var entry in zip.Entries) {
                        string name = entry.FullName;
                        if (!name.StartsWith(prefix,StringComparison.Ordinal) ||
                            name.Contains("..") || name.IndexOfAny(new[]{'\\',':'}) >= 0 || name.Contains("//"))
                            throw new InvalidDataException("汉化包中的文件路径异常，已停止安装。");
                        if (name.EndsWith("/",StringComparison.Ordinal) || name.EndsWith("/hactool.exe",StringComparison.Ordinal)) continue;
                        Extract(entry,Resources.At(tools,name.Substring(prefix.Length)));
                    }
                } else {
                    foreach (var key in Resources.Keys) {
                        if (key == Resources.Voice) continue;
                        string name = key;
                        if (Resources.JackFile(key) && key != Resources.Script && key != Resources.Dll)
                            name = "zh_files/"+Path.GetFileName(key);
                        Extract(zip.GetEntry(name),Resources.At(stage,key));
                    }
                    Extract(zip.GetEntry("tools/LBEE_VoiceMerge4.exe"),Path.Combine(tools,"LBEE_VoiceMerge4.exe"));
                    Extract(zip.GetEntry("voices/voices.bin"),Path.Combine(tools,"voices.bin"));
                }
            }
            // Only the ZIP created here, never a local installer or download cache.
            if (!jack) File.Delete(archive);
        }
    }

    static void Run(string exe,string args,string hash,bool interactive) {
        using (var locked = File.OpenRead(exe)) {
            Resources.Match(exe,hash);
            var start = new ProcessStartInfo(exe,args) {
                UseShellExecute=false, WorkingDirectory=Path.GetDirectoryName(exe), CreateNoWindow=!interactive
            };
            using (var process = Process.Start(start)) {
                if (process == null) throw new IOException("无法启动安装所需的程序。请检查该文件是否被拦截：" + Path.GetFileName(exe));
                process.WaitForExit();
                if (process.ExitCode != 0)
                    throw new IOException(Path.GetFileName(exe)+" 未能完成操作，安装已停止。错误代码 "+process.ExitCode);
            }
        }
    }

    internal static void Build(Mode mode,string game,string work,string stage,
                               CancellationToken cancel,Action<string,int> progress) {
        if (mode != Mode.Jack && mode != Mode.Full) throw new InvalidOperationException();
        bool jack = mode == Mode.Jack;
        progress("正在准备汉化安装包…",0);
        string package = Download.Ensure(mode,work,cancel,progress);
        cancel.ThrowIfCancellationRequested();
        progress("正在校验并解压安装包…",0);
        string tools = jack ? Operations.NewFolder(Path.GetTempPath(),"LBEE-"+Guid.NewGuid().ToString("N"))
                            : Operations.NewFolder(work,"tools");
        try {
            if (jack && tools.Contains(" "))
                throw new IOException("独立汉化程序无法从含空格的临时目录运行。请使用路径不含空格的 Windows 临时目录（TEMP）。无需移动游戏。");
            Unpack(mode,package,work,stage,tools);
            cancel.ThrowIfCancellationRequested();
            if (jack) {
                progress("正在准备安装所需的游戏文件…",0);
                var original = Resources.Inspect(game,progress);
                if (original.Kind != Kind.Steam) throw new IOException("只有尚未汉化的 Steam 原版可以安装独立汉化。");
                foreach (string k in Resources.Scope(mode))
                    if (k != Resources.Dll) Operations.Copy(Resources.At(game,k),Resources.At(stage,k),original.Hash[k]);
                // The upstream console reads a key even with --Skip_Description.
                // Give it a real console and an existing, staged executable path.
                string main = Path.Combine(stage,Resources.Exe);
                Operations.Copy(Path.Combine(game,Resources.Exe),main,Resources.BaseExe);
                string luck = Resources.At(tools,"Files/lucksystem.exe"), cz = Resources.At(tools,"Files/czutil.exe");
                progress("请按 Jack-Myth 窗口的提示按键，若要求另选游戏目录，请取消安装",0);
                using (var stagedExe = File.OpenRead(main))
                using (var a = File.OpenRead(luck))
                using (var b = File.OpenRead(cz)) {
                    Resources.Match(main,Resources.BaseExe);
                    Resources.Match(luck,Luck);
                    Resources.Match(cz,Cz);
                    Run(Path.Combine(tools,"LBEE_TranslationPatch.exe"),"--LBEE_EXE \""+main+"\"",Translator,true);
                }
            } else {
                progress("正在合并语音，可能需要几分钟…",0);
                string voice = Resources.At(stage,Resources.Voice), data = Path.Combine(tools,"voices.bin");
                Operations.Copy(Resources.At(game,Resources.Voice),voice,Resources.BaseVoice);
                using (var locked = File.OpenRead(data)) {
                    Resources.Match(data,Voices);
                    Run(Path.Combine(tools,"LBEE_VoiceMerge4.exe"),
                        "--pak \""+voice+"\" --data \""+data+"\" --expect-count 41266",Merger,false);
                }
                // The merger leaves a second copy of the 4 GB voice file. It
                // is safe to release only this validated, private stage backup.
                Resources.Match(voice,Resources.Expected[Resources.Voice]);
                string redundant=voice+".bak";
                if (Resources.Exists(redundant)) {
                    Resources.Match(redundant,Resources.BaseVoice);
                    File.Delete(redundant);
                }
            }
        } finally {
            if (jack) Operations.RemoveStage(tools);
        }
    }
}
