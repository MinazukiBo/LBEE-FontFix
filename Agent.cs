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
            if (!Patch.Valid(game)) return Result(20,"GAME_NOT_FOUND 请指定唯一的 Steam 游戏根目录。");
            Log("GAME "+game);
            error = 21;
            var op = new Operations(game,delegate {});
            Log("STATE "+op.State.Kind+" "+(op.State.Fixed ? "ALIGNED" : "UNALIGNED"));
            if (check && op.History.Top!=null) op.History.VerifyBackup(op.History.Top);
            foreach (Mode route in Enum.GetValues(typeof(Mode)))
                if (op.History.CanUndo(route)) Log("UNDO "+route.ToString().ToLowerInvariant());
            if (check) {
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
                Log("NOTICE 请先另行备份存档，安装后开新档。独立汉化需要在上游窗口按键确认。");
            op.Execute(mode,undo,CancellationToken.None,Packages.Build);
            Log("HISTORY "+op.History.Root);
            return Result(0,undo ? "RESTORED" : "READY");
        } catch (Exception ex) { return Result(error,"ERROR "+ex.Message); }
    }
}
