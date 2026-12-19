using System;
using System.IO;
using System.Text;
using System.Threading;

internal static class Agent {
    static void Log(string line) {
        try {
            var bytes = Encoding.UTF8.GetBytes(line+"\r\n");
            using (var output = Console.OpenStandardOutput()) output.Write(bytes,0,bytes.Length);
        } catch (IOException) { }
    }
    static int Result(int code,string message) {
        Log(code+" "+message);
        return code;
    }
    static int Usage() {
        return Result(20,"Usage: --check [--game PATH] | --deploy|--undo --mode jack|full|font --game PATH");
    }
    internal static int Execute(string[] args) {
        if (args.Length == 0) return Usage();
        bool check = args[0]=="--check", undo = args[0]=="--undo";
        if (!check && !undo && args[0]!="--deploy") return Usage();
        string game = null, choice = null;
        for (int i=1;i<args.Length;i+=2) {
            if (i+1>=args.Length || string.IsNullOrWhiteSpace(args[i+1])) return Usage();
            if (args[i]=="--game" && game==null) game=args[i+1];
            else if (args[i]=="--mode" && choice==null) choice=args[i+1];
            else return Usage();
        }
        if (check && choice!=null) return Usage();
        if (choice!=null && choice!="jack" && choice!="full" && choice!="font") return Usage();
        if (!check && game==null) return Usage();
        int error = 20;
        try {
            game = game==null ? Patch.Detect() : Path.GetFullPath(game);
            if (!Patch.Valid(game)) return Result(20,"GAME_NOT_FOUND 请用 --game 指定包含 LITBUS_WIN32.exe 和 files 的游戏目录。");
            Log("GAME "+game);
            error = 21;
            bool announced=false;
            var op = new Operations(game,delegate(string message,int value) {
                if (value<0 && value!=Download.CheckingCache && !announced) {
                    Log("DOWNLOAD "+message);
                    announced=true;
                }
            });
            Log("STATE "+op.State.Kind+" "+(op.State.Fixed ? "ALIGNED" : "UNALIGNED"));
            if (check) {
                op.CheckUndo();
                if (op.Warning!=null) Log("WARNING "+op.Warning);
                if (op.History.PreviousError!=null) Log("WARNING 之前的备份有问题，暂时无法撤销整次安装。"+op.History.PreviousError);
                foreach (Mode route in Enum.GetValues(typeof(Mode)))
                    if (op.History.CanUndo(route)) Log("UNDO "+route.ToString().ToLowerInvariant());
                if (op.State.Kind==Kind.Steam) return Result(11,"NEEDS_TRANSLATION");
                if (!op.State.Fixed) return Result(10,"NEEDS_FONT");
                return Result(0,"READY");
            }
            // Never let an old automatic --deploy invocation choose a package.
            if (choice==null) return Usage();
            Mode mode = (Mode)Enum.Parse(typeof(Mode),choice,true);
            op.Allow(mode,undo);
            error = 24;
            if (!undo && mode!=Mode.Font)
                Log("NOTICE 安装会更换剧情脚本，旧存档可能无法读取。请先自行备份存档，安装后建议开新档。"+(mode==Mode.Jack ?
                    "请按 Jack-Myth 窗口的提示按键。若要求另选游戏目录，请取消安装。" : "补全包校验通过后会合并语音，请稍候。"));
            if (undo && mode!=Mode.Font)
                Log("NOTICE 撤销会恢复安装前的剧情脚本。安装后新建或覆盖的存档可能无法读取，撤销前请自行备份存档。");
            try { op.Execute(mode,undo,CancellationToken.None,Packages.Build); }
            finally {
                if (op.Warning!=null)
                    foreach (string line in op.Warning.Split(new[]{Environment.NewLine},StringSplitOptions.RemoveEmptyEntries))
                        Log("WARNING "+line);
            }
            Log("HISTORY "+op.History.Root);
            return Result(0,undo ? "RESTORED" : "READY");
        } catch (Exception ex) { return Result(error,"ERROR "+ex.Message); }
    }
}
