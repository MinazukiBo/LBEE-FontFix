using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

// No dialogs in command-line mode. Redirect stdout and wait for the process.
internal static class Agent {
    static void Log(string line) {
        try {
            var bytes = Encoding.UTF8.GetBytes(line + "\r\n");
            using (var output = Console.OpenStandardOutput()) output.Write(bytes,0,bytes.Length);
        } catch (IOException) { }
    }
    static void Progress(string message, int percent) { }
    static int Result(int code, string message) {
        Log(code + " " + message);
        return code;
    }
    internal static int Execute(string[] args) {
        if ((args.Length != 1 && (args.Length != 3 || args[1] != "--game")) ||
            (args[0] != "--check" && args[0] != "--deploy"))
            return Result(20,"Usage: LBEE-FontFix.exe --check|--deploy [--game PATH]");
        int error = 20;
        try {
            string game = args.Length == 3 ? Path.GetFullPath(args[2]) : Patch.Detect();
            if (!Patch.Valid(game)) return Result(20,"GAME_NOT_FOUND 请用 --game 指定唯一的目标目录。");
            Log("GAME " + game);
            error = 21;
            var status = Resources.Check(game, Progress);
            if (status == Resources.State.Ready) return Result(0,"READY");
            if (args[0] == "--check")
                return status == Resources.State.NeedsSetup ? Result(11,"NEEDS_SETUP") : Result(10,"NEEDS_FONT");
            Patch.RequireClosed();
            if (status == Resources.State.NeedsSetup) {
                var seven = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"7-Zip","7z.exe");
                if (!File.Exists(seven)) return Result(22,"NEEDS_7ZIP 请安装 64 位 7-Zip 或使用原图形向导。");
                if (new DriveInfo(Path.GetPathRoot(game)).AvailableFreeSpace < 12L*1024*1024*1024)
                    return Result(22,"NEEDS_SPACE 游戏盘暂存需要 12 GiB 可用空间。");
                error = 23;
                Download.Ensure(CancellationToken.None,Progress);
                error = 24;
                Install(game,seven);
            } else {
                Resources.RequirePatchedGame(game);
                error = 24;
                string backup = Patch.Fix(Path.Combine(game,Resources.Font),false);
                if (backup != "") Log("BACKUP " + backup);
            }
            if (Resources.Check(game,Progress) != Resources.State.Ready)
                throw new IOException("最终校验未通过。");
            return Result(0,"READY");
        } catch(Exception ex) { return Result(error,"ERROR " + ex.Message); }
    }
    static void Run(string exe, string args, string dir) {
        var info = new ProcessStartInfo(exe,args) {
            WorkingDirectory=dir, UseShellExecute=false, CreateNoWindow=true
        };
        using (var p = Process.Start(info)) {
            p.WaitForExit();
            if (p.ExitCode != 0)
                throw new IOException(Path.GetFileName(exe) + " 执行失败，退出码 " + p.ExitCode);
        }
    }
    static void Install(string game,string seven) {
        Resources.RequireExecutable(game);
        // Never use an existing backup directory as scratch space.
        string dir = Path.Combine(game,".lbee-stage-" + Guid.NewGuid().ToString("N"));
        string backup = Path.Combine(game,Resources.Backup);
        string voiceBackup = Path.Combine(game,Resources.Voice + ".bak");
        var keys = new List<string>(Resources.Expected.Keys);
        keys.Add(Resources.Font);
        var original = new Dictionary<string,string>();
        foreach (var key in keys) {
            string current = Path.Combine(game,key);
            if (!File.Exists(current)) {
                if (key != "dsound.dll") throw new IOException("缺少 " + key);
                original[key] = null;
                continue;
            }
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("文件是链接，未部署 " + key);
            original[key] = key == Resources.Script ? Resources.CheckedScript(game) : Patch.Hash(current);
        }
        if (original[Resources.Script] == Patch.Script || original[Resources.Voice] != Resources.BaseVoice ||
            Directory.Exists(backup) || File.Exists(voiceBackup))
            throw new IOException("存在补全或备份，已停止。");
        Patch.RequireClosed();
        Directory.CreateDirectory(dir);
        try {
            using (var locked = File.OpenRead(Download.Setup)) {
                Patch.VerifySetup(Download.Setup);
                Run(seven, "x -y -o\"" + dir + "\" \"" + Download.Setup +
                    "\" dsound.dll files\\*.PAK zh_files\\*.PAK tools\\LBEE_VoiceMerge4.exe voices\\voices.bin",dir);
            }
            foreach (string pak in Directory.GetFiles(Path.Combine(dir,"zh_files"),"*.PAK"))
                File.Move(pak,Path.Combine(dir,"files",Path.GetFileName(pak)));
            string merger = Path.Combine(dir,@"tools\LBEE_VoiceMerge4.exe");
            if (Patch.Hash(merger) != "EE8882FA3C50C38C6575C83DE3ABC0B0FD85B1377B81F0374C4F71E29F38846E")
                throw new IOException("语音合并工具校验失败。");
            string voice = Path.Combine(dir,Resources.Voice);
            File.Copy(Path.Combine(game,Resources.Voice),voice);
            Run(merger,"--pak \"" + voice + "\" --data \"" + Path.Combine(dir,@"voices\voices.bin") +
                "\" --expect-count 41266",dir);
            Patch.Fix(Path.Combine(dir,Resources.Font),false);
            foreach (var key in keys) {
                string target = key == Resources.Font ? Patch.After : Resources.Expected[key];
                if (Patch.Hash(Path.Combine(dir,key)) != target)
                    throw new IOException("暂存校验未通过 " + key);
            }
            Patch.RequireClosed();
            Resources.RequireExecutable(game);
            if (Resources.CheckedScript(game) != original[Resources.Script])
                throw new IOException("暂存期间 SCRIPT.PAK 已变化，未替换文件。");
            if (Directory.Exists(backup) || File.Exists(voiceBackup))
                throw new IOException("检测到已有备份，未替换文件。");
            Directory.CreateDirectory(backup);
            Log("BACKUP " + backup);
            Log("BACKUP " + voiceBackup);
            var done = new Stack<string>();
            try {
                foreach (var key in keys) {
                    Patch.RequireClosed();
                    string current = Path.Combine(game,key);
                    string prior = key == Resources.Voice ? voiceBackup : Path.Combine(backup,Path.GetFileName(key));
                    string next = Path.Combine(dir,key);
                    if (File.Exists(prior)) throw new IOException("已有备份 " + prior);
                    if (original[key] == null) File.Move(next,current);
                    else {
                        if (Patch.Hash(current) != original[key]) throw new IOException("安装期间文件发生变化 " + key);
                        if (original[key] == (key == Resources.Font ? Patch.After : Resources.Expected[key])) continue;
                        File.Replace(next,current,prior);
                    }
                    done.Push(key);
                }
                if (Resources.Check(game,Progress) != Resources.State.Ready)
                    throw new IOException("安装后校验失败。");
            } catch (Exception failure) {
                var failed = new List<string>();
                while (done.Count > 0) {
                    var key = done.Pop();
                    string current = Path.Combine(game,key);
                    string prior = key == Resources.Voice ? voiceBackup : Path.Combine(backup,Path.GetFileName(key));
                    try {
                        if (original[key] == null) File.Move(current,Path.Combine(dir,key));
                        else File.Replace(prior,current,null);
                    } catch { failed.Add(key); }
                }
                if (failed.Count > 0) throw new IOException("回滚未完成，请检查备份 " + backup + " 和 " + String.Join(", ",failed),failure);
                if (Directory.GetFileSystemEntries(backup).Length == 0) Directory.Delete(backup);
                throw;
            }
        } finally {
            // Only the unique scratch directory created above belongs to this operation.
            try { Directory.Delete(dir,true); } catch { Log("STAGING_REMAINS " + dir); }
        }
    }
}
