using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// Paths never come from the manifest. A record identifies a private backup
// directory and two complete resource fingerprints in Resources.Keys order.
internal sealed class Layer {
    internal string Id, Before, After;
    internal Mode Mode;
    internal bool Bundled;
    internal string Encode() {
        return Id + "|" + Mode + "|" + (Bundled ? "1" : "0") + "|" + Before + "|" + After;
    }
    internal static Layer Parse(string line) {
        var f = line.Split('|');
        if (f.Length != 5 || !Regex.IsMatch(f[0],@"\A[0-9a-f]{32}\z") ||
            !new[]{"Jack","Full","Font"}.Contains(f[1]) || (f[2] != "0" && f[2] != "1"))
            throw new InvalidDataException("无法读取撤销记录。请保留游戏目录中的 .lbee-history 文件夹。");
        var item = new Layer {Id=f[0], Mode=(Mode)Enum.Parse(typeof(Mode),f[1]),
                              Bundled=f[2]=="1", Before=f[3], After=f[4]};
        foreach (string list in new[]{item.Before,item.After}) {
            var fields = list.Split(',');
            if (fields.Length != Resources.Keys.Length ||
                fields.Any(h => h!="-" && !Regex.IsMatch(h,@"\A[A-F0-9]{64}\z")))
                throw new InvalidDataException("撤销记录中的文件信息异常。请保留 .lbee-history 文件夹。");
        }
        return item;
    }
}

internal sealed class History {
    internal readonly string Root, Pending, Index;
    internal readonly List<Layer> Items = new List<Layer>();
    internal Layer Top { get { return Items.LastOrDefault(); } }
    readonly byte[] entropy;
    readonly string header = "LBEE1|" + string.Join(",",Resources.Keys);
    internal string Initial { get; private set; }
    internal string CommittedMarker { get; private set; }
    internal string CommittedState { get; private set; }
    internal History(string game) {
        Root = Path.Combine(game,".lbee-history");
        Index = Path.Combine(Root,"stack.dat");
        Pending = Path.Combine(Root,"pending");
        entropy = Encoding.UTF8.GetBytes(Path.GetFullPath(game).TrimEnd('\\','/').ToUpperInvariant());
        if (!Resources.Exists(Root)) { Initial = "-"; return; }
        Initial = Resources.Digest(Index);
        if (Resources.Exists(Pending)) ReadPending();
        if (Initial == "-" || new FileInfo(Index).Length > 1048576)
            throw new IOException("找不到完整的撤销记录。请保留以下文件夹：" + Root);
        foreach (string line in Read(Index).Skip(1)) {
            var item = Layer.Parse(line);
            if (Top != null && Top.After != item.Before)
                throw new IOException("前后两次的撤销记录不一致。请保留备份，暂时不要重新安装。");
            Items.Add(item);
        }
    }
    // The receipt is protected separately from the stack. Only the exact
    // committed index AND resource snapshot can make a stale marker harmless.
    // This includes the last undo, where the resulting stack is empty.
    byte[] MarkerEntropy { get { return entropy.Concat(Encoding.ASCII.GetBytes("|pending2")).ToArray(); } }
    internal string Begin(string work, string id, string nextHash, string target) {
        byte[] marker = ProtectedData.Protect(Encoding.UTF8.GetBytes(id+"|"+nextHash+"|"+target),
                                            MarkerEntropy,DataProtectionScope.CurrentUser);
        // Publish only a complete, durable receipt. A failed write stays in the private stage.
        string temp = Path.Combine(work,"pending.next");
        Resources.Match(temp,"-");
        using (var file = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
            file.Write(marker,0,marker.Length);
            file.Flush(true);
        }
        string digest;
        using (var sha = SHA256.Create())
            digest = BitConverter.ToString(sha.ComputeHash(marker)).Replace("-","");
        Resources.Match(temp,digest);
        Resources.Match(Pending,"-");
        File.Move(temp,Pending);
        Resources.Match(Pending,digest);
        return digest;
    }
    void ReadPending() {
        string message="无法确认上次操作是否完成。请先保留备份和临时文件，不要重装，也不要删除以下文件："+Pending;
        if (new FileInfo(Pending).Length > 16384) throw new IOException(message);
        using (var locked = File.OpenRead(Pending)) {
            string[] fields;
            try {
                var raw=ProtectedData.Unprotect(File.ReadAllBytes(Pending),MarkerEntropy,DataProtectionScope.CurrentUser);
                fields=Encoding.UTF8.GetString(raw).Split('|');
            } catch (CryptographicException e) { throw new IOException(message,e); }
            if (fields.Length!=3 || !Regex.IsMatch(fields[0],@"\A[0-9a-f]{32}\z") ||
                Initial=="-" || fields[1]!=Initial) throw new IOException(message);
            CommittedState=fields[2];
            CommittedMarker=Resources.Digest(Pending);
        }
    }
    internal void ClearPending(string digest) {
        for (int attempt=0;;attempt++) {
            Resources.Match(Pending,digest);
            try { File.Delete(Pending); return; }
            catch (IOException) {
                if (attempt>=4) throw;
                System.Threading.Thread.Sleep(100*(attempt+1));
            }
        }
    }
    // Empty stacks authorize nothing. Only the exact header may use the portable
    // user-bound format. All live layers and all pending receipts stay path-bound.
    static readonly byte[] EmptyEntropy = Encoding.ASCII.GetBytes("LBEE1|empty-only");
    string[] Read(string path) {
        try {
            byte[] raw = File.ReadAllBytes(path), data;
            try { data = ProtectedData.Unprotect(raw,entropy,DataProtectionScope.CurrentUser); }
            catch (CryptographicException) {
                data = ProtectedData.Unprotect(raw,EmptyEntropy,DataProtectionScope.CurrentUser);
                if (!data.SequenceEqual(Encoding.UTF8.GetBytes(header))) throw;
            }
            string[] lines = Encoding.UTF8.GetString(data).Split('\n');
            if (lines[0] != header) throw new IOException("当前工具无法读取此版本的撤销记录。请使用原来安装时的工具。");
            return lines;
        } catch (CryptographicException) {
            throw new IOException("无法读取撤销记录。请使用安装时的 Windows 账号和原游戏目录。若仍失败，请保留备份。");
        }
    }
    internal void Prepare(string path) {
        string text = string.Join("\n", new[]{header}.Concat(Items.Select(i => i.Encode())));
        var data = ProtectedData.Protect(Encoding.UTF8.GetBytes(text),Top==null ? EmptyEntropy : entropy,DataProtectionScope.CurrentUser);
        if (data.Length > 1048576) throw new IOException("撤销记录过大，已停止操作。请保留现有备份。");
        using (var file = new FileStream(path,FileMode.CreateNew,FileAccess.Write)) {
            file.Write(data,0,data.Length);
            file.Flush(true);
        }
        if (string.Join("\n",Read(path)) != text) throw new IOException("无法保存完整的撤销记录。请检查游戏所在盘的可用空间和写入权限。");
    }
    internal void Initialize(string game,string work) {
        Resources.Match(Index,Initial);
        if (Initial != "-") return;
        var empty = new History(game);
        string folder = Operations.NewFolder(work,"empty");
        string temp = Path.Combine(folder,"stack.dat");
        empty.Prepare(temp);
        Initial = Patch.Hash(temp);
        Directory.Move(folder,Root);
    }
    internal string Folder(Layer layer) { return Path.Combine(Root,layer.Id); }
    internal string PreviousError { get; private set; }
    internal void VerifyPrevious() {
        if (Items.Count < 2) return;
        try { VerifyBackup(Items[Items.Count-2]); }
        catch (IOException e) { PreviousError=e.Message; }
        catch (UnauthorizedAccessException e) { PreviousError=e.Message; }
    }
    internal bool CanUndo(Mode mode) {
        if (PreviousError!=null && Top.Mode==mode) return false;
        return Top != null && (Top.Mode == mode || (mode == Mode.Font && Top.Bundled));
    }
    // Never sweep history. Retire only the identified transaction's known
    // files. Non-recursive directory removal leaves any foreign files intact.
    internal void Retire(string game, Layer item, bool fontOnly, string indexHash, string pendingHash) {
        Resources.Match(Index,indexHash);
        Resources.Match(Pending,pendingHash);
        string folder = Folder(item);
        string bundled = Path.Combine(folder,"bundled.font");
        if (fontOnly) {
            Resources.Match(Resources.At(game,Resources.Font),Patch.Before);
            Resources.Match(bundled,Patch.Before);
            File.Delete(bundled);
            return;
        }
        string[] hashes = item.Before.Split(',');
        foreach (string k in Resources.Scope(item.Mode)) {
            string expected = hashes[Array.IndexOf(Resources.Keys,k)];
            if (expected=="-") continue;
            string file = Resources.At(folder,k);
            Resources.Match(file,expected);
            Resources.Match(Resources.At(game,k),expected);
            File.Delete(file);
        }
        if (item.Bundled) {
            Resources.Match(bundled,Patch.Before);
            File.Delete(bundled);
        }
        string files = Path.Combine(folder,"files");
        if (Resources.Exists(files)) Directory.Delete(files);
        Directory.Delete(folder);
    }
    internal void VerifyBackup(Layer item) {
        VerifyBackup(item,Folder(item));
    }
    internal void VerifyBackup(Layer item,string folder) {
        string[] hashes = item.Before.Split(',');
        foreach (string key in Resources.Scope(item.Mode))
            Resources.Match(Resources.At(folder,key),hashes[Array.IndexOf(Resources.Keys,key)]);
        if (item.Bundled) Resources.Match(Path.Combine(folder,"bundled.font"),Patch.Before);
    }
}
