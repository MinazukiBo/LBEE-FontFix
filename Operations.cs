using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;

internal sealed class Operations {
    internal readonly Snapshot State;
    internal readonly History History;
    internal readonly string Game;
    readonly Action<string,int> progress;
    internal string Warning { get; private set; }
    void Warn(string message) {
        Warning = Warning == null ? message : Warning + Environment.NewLine + message;
    }
    internal void CheckUndo() {
        if (History.Top!=null) History.VerifyBackup(History.Top);
        History.VerifyPrevious();
    }
    internal Operations(string game, Action<string,int> report) {
        Game = Path.GetFullPath(game);
        progress = report;
        History = new History(Game);
        State = Resources.Inspect(Game,report);
        if (History.Top != null) State.RequireSame(History.Top.After);
        if (History.CommittedMarker!=null) {
            State.RequireSame(History.CommittedState);
            Resources.Match(History.Index,History.Initial);
            if (History.Top!=null) History.VerifyBackup(History.Top);
            Warning="上次更改已生效，无需重复操作。工具会在下次修改前清理临时标记，请勿手动删除。";
        }
    }
    internal string Identity {
        get { return State.Fingerprint + "|" + (History.Top == null ? "-" : History.Top.Id); }
    }
    internal void Allow(Mode mode, bool undo) {
        if (!undo) State.Allow(mode,Game);
        else if (!History.CanUndo(mode))
            throw new IOException("暂时无法撤销这项操作。请先撤销最近的修改。若本工具没有相应记录，就无法撤销。");
    }
    internal delegate void Produce(Mode mode,string game,string work,string stage,
                                   CancellationToken cancel,Action<string,int> progress);

    internal void Execute(Mode mode, bool undo, CancellationToken cancel, Produce produce) {
        Allow(mode,undo);
        Patch.RequireClosed();
        using (var guard = new Mutex(false,"LBEE-FontFix-Deploy")) {
            bool locked;
            try { locked = guard.WaitOne(0); } catch (AbandonedMutexException) { locked = true; }
            if (!locked) throw new IOException("工具正在处理其他操作。请等它完成后再试。");
            try {
                if (undo && mode==History.Top.Mode) {
                    History.VerifyPrevious();
                    if (History.PreviousError!=null)
                        throw new IOException("之前的备份有问题，本次没有替换游戏文件。"+History.PreviousError);
                }
                if (!undo && History.Top != null) History.VerifyBackup(History.Top);
                if (History.CommittedMarker!=null) {
                    Resources.Match(History.Index,History.Initial);
                    Resources.Inspect(Game,progress).RequireSame(History.CommittedState);
                    if (History.Top!=null) History.VerifyBackup(History.Top);
                    try { History.ClearPending(History.CommittedMarker); }
                    catch (IOException e) { throw new IOException("上次更改已生效，临时标记仍被占用或无法清理。本次没有修改游戏文件。"+e.Message,e); }
                    Warning=null;
                }
                ExecuteLocked(mode,undo,cancel,produce);
            }
            finally { guard.ReleaseMutex(); }
        }
    }

    internal static string NewFolder(string parent,string name) {
        string folder = Path.Combine(parent,name);
        if (Resources.Exists(folder)) throw new IOException("临时文件夹已存在。请保留它并检查以下路径：" + folder);
        Directory.CreateDirectory(folder);
        if (!Resources.Exists(folder)) throw new IOException("无法创建文件夹。请检查以下位置的写入权限：" + folder);
        return folder;
    }
    internal static void Copy(string from,string to,string digest) {
        Resources.Match(from,digest);
        if (digest=="-") return;
        Resources.Match(to,"-");
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        File.Copy(from,to,false);
        Resources.Match(to,digest);
    }

    void ExecuteLocked(Mode mode, bool undo, CancellationToken cancel, Produce produce) {
        string id = Guid.NewGuid().ToString("N");
        string work = NewFolder(Game,".lbee-stage-"+id);
        bool keep = false;
        try {
            string stage = NewFolder(work,"new");
            Directory.CreateDirectory(Path.Combine(stage,"files"));
            string[] scope = Resources.Scope(mode);
            string[] target = State.Fingerprint.Split(',');
            Layer added = null, retired = null;
            bool fontOnly = false;
            if (undo) {
                var last = History.Top;
                retired = last;
                progress("正在检查备份文件…",0);
                History.VerifyBackup(last);
                if (mode == Mode.Font && last.Bundled) {
                    Copy(Path.Combine(History.Folder(last),"bundled.font"),Resources.At(stage,Resources.Font),Patch.Before);
                    target[Array.IndexOf(Resources.Keys,Resources.Font)] = Patch.Before;
                    last.After = string.Join(",",target);
                    last.Bundled = false;
                    fontOnly = true;
                } else {
                    target = last.Before.Split(',');
                    foreach (string k in scope)
                        Copy(Resources.At(History.Folder(last),k),Resources.At(stage,k),target[Array.IndexOf(Resources.Keys,k)]);
                    History.Items.RemoveAt(History.Items.Count-1);
                }
            } else {
                added = new Layer {Id=id,Mode=mode,Before=State.Fingerprint,Bundled=mode!=Mode.Font};
                if (mode == Mode.Font)
                    Copy(Resources.At(Game,Resources.Font),Resources.At(stage,Resources.Font),State.Hash[Resources.Font]);
                else {
                    produce(mode,Game,work,stage,cancel,progress);
                    Copy(Resources.At(stage,Resources.Font),Path.Combine(work,"bundled.font"),Patch.Before);
                }
                Patch.Align(Resources.At(stage,Resources.Font));
                foreach (string k in scope) target[Array.IndexOf(Resources.Keys,k)] = Resources.Output(mode,stage,k);
                added.After = string.Join(",",target);
                History.Items.Add(added);
            }
            cancel.ThrowIfCancellationRequested();
            // No game writes until the entire original set and the authorization
            // selected at the start still match, including non-target resources.
            Resources.Inspect(Game,progress).RequireSame(State.Fingerprint);
            if (!undo) State.Allow(mode,Game);
            string next = Path.Combine(work,"stack.next");
            History.Prepare(next);
            string digest = Patch.Hash(next);
            Patch.RequireClosed();
            History.Initialize(Game,work);
            string markerDigest = History.Begin(work,id,digest,string.Join(",",target));
            bool committed=false, published=false;
            try {
                if (added != null) {
                    progress("正在备份并检查原有游戏文件…",0);
                    string folder = NewFolder(work,"backup");
                    foreach (string k in scope)
                        Copy(Resources.At(Game,k),Resources.At(folder,k),State.Hash[k]);
                    if (added.Bundled) File.Move(Path.Combine(work,"bundled.font"),Path.Combine(folder,"bundled.font"));
                    History.VerifyBackup(added,folder);
                    Resources.Match(History.Folder(added),"-");
                    Directory.Move(folder,History.Folder(added));
                    published=true;
                }
                cancel.ThrowIfCancellationRequested();
                Apply(work,stage,scope,target,next,digest,markerDigest,ref keep);
                committed=true;
            } finally {
                if (!keep) {
                    // At this point the new stack is committed or rollback has
                    // completed. Keep pending until retirement finishes.
                    Layer unused = committed ? retired : published ? added : null;
                    if (unused != null) {
                        try {
                            progress("正在核对并清理本次操作不再需要的备份…",0);
                            History.Retire(Game,unused,fontOnly,committed ? digest : History.Initial,markerDigest);
                        } catch (Exception ex) {
                            Warn("备份未完全清理，请保留并检查 "+History.Folder(unused)+"。"+ex.Message);
                        }
                    }
                    try { History.ClearPending(markerDigest); }
                    catch (Exception e) {
                        if (!committed) {
                            keep=true;
                            throw new IOException("操作未完成，无法清理临时标记。请勿重新安装，请保留 "+work+" 和 "+History.Root+"。"+e.Message,e);
                        }
                        Warn("更改已生效，无需重复操作。请重新检查游戏目录，勿删除以下临时文件："+History.Pending);
                    }
                }
            }
        } finally {
            if (!keep) {
                try { RemoveStage(work); }
                catch (Exception ex) { Warn("临时文件夹未清理，请保留并检查 " + work + "。"+ex.Message); }
            }
        }
    }

    internal static void RemoveStage(string folder) {
        if (!Resources.Exists(folder)) return;
        foreach (string entry in Directory.GetFileSystemEntries(folder)) {
            if (!Resources.Exists(entry)) continue;
            if (Directory.Exists(entry)) RemoveStage(entry);
            else File.Delete(entry);
        }
        Directory.Delete(folder);
    }

    // ReplaceFile may report failure after the old file has already moved.
    // Reconcile the paths on disk, including the failed operation. Never
    // discard an unexpected version displaced by a race during rollback.
    static void Recover(string current,string prior,string source,string before,string after) {
        string live = Resources.Digest(current);
        if (live == before && !Resources.Exists(prior)) return; // no change
        if (before == "-") Resources.Match(source,"-"); // our move must have consumed its source
        Resources.Match(prior,before);
        string rejected = prior + ".reverted";
        Resources.Match(rejected,"-");
        if (live == "-" && before != "-") {
            Resources.Match(source,after);
            File.Move(prior,current);
        } else {
            Resources.Match(current,after);
            if (before == "-") File.Move(current,rejected);
            else File.Replace(prior,current,rejected);
            Resources.Match(rejected,after);
        }
        Resources.Match(current,before);
    }

    void Apply(string work,string stage,string[] scope,string[] target,string next,string digest,
               string markerDigest,ref bool keep) {
        var done = new Stack<string>();
        string old = NewFolder(work,"displaced");
        string previous = Path.Combine(old,"stack.dat");
        bool committing = false;
        try {
            foreach (string k in scope) {
                string before = State.Hash[k], after = target[Array.IndexOf(Resources.Keys,k)];
                if (before == after) continue;
                string current = Resources.At(Game,k), source = Resources.At(stage,k);
                string prior = Path.Combine(old,Path.GetFileName(k));
                progress("正在更新 " + k,done.Count*100/scope.Length);
                Patch.RequireClosed();
                Resources.RequireExecutable(Game);
                Resources.Match(source,after);
                Resources.Match(prior,"-");
                Resources.Match(current,before);
                done.Push(k);
                if (before == "-") File.Move(source,current);
                else if (after == "-") File.Move(current,prior);
                else File.Replace(source,current,prior);
                Resources.Match(prior,before);
                Resources.Match(current,after);
            }
            if (History.Top != null) History.VerifyBackup(History.Top);
            Resources.Inspect(Game,progress).RequireSame(string.Join(",",target));
            Patch.RequireClosed();
            Resources.Match(History.Pending,markerDigest);
            Resources.Match(previous,"-");
            Resources.Match(next,digest);
            Resources.Match(History.Index,History.Initial);
            committing = true;
            File.Replace(next,History.Index,previous);
            Resources.Match(previous,History.Initial);
            Resources.Match(History.Index,digest);
        } catch (Exception failure) {
            var failed = new List<string>();
            if (committing) {
                try { Recover(History.Index,previous,next,History.Initial,digest); }
                catch { failed.Add("stack.dat"); }
            }
            while (done.Count > 0) {
                string k = done.Pop();
                try {
                    string current = Resources.At(Game,k), prior = Path.Combine(old,Path.GetFileName(k));
                    string before = State.Hash[k], after = target[Array.IndexOf(Resources.Keys,k)];
                    Recover(current,prior,Resources.At(stage,k),before,after);
                } catch { failed.Add(k); }
            }
            if (failed.Count > 0) {
                keep = true;
                throw new IOException("以下文件未能恢复原状，请先不要启动游戏或重装：" + string.Join(",",failed) + "。请保留 " + work + " 和 " + History.Root,failure);
            }
            throw;
        }
    }
}
