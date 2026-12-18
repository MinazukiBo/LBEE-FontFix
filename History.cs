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
            throw new InvalidDataException("撤销清单格式异常。");
        var item = new Layer {Id=f[0], Mode=(Mode)Enum.Parse(typeof(Mode),f[1]),
                              Bundled=f[2]=="1", Before=f[3], After=f[4]};
        foreach (string list in new[]{item.Before,item.After}) {
            var fields = list.Split(',');
            if (fields.Length != Resources.Keys.Length ||
                fields.Any(h => h!="-" && !Regex.IsMatch(h,@"\A[A-F0-9]{64}\z")))
                throw new InvalidDataException("撤销清单指纹异常。");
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
            throw new IOException("撤销清单缺失或异常，请保留 " + Root);
        foreach (string line in Read(Index).Skip(1)) {
            var item = Layer.Parse(line);
            if (Top != null && Top.After != item.Before)
                throw new IOException("撤销记录不连续，已停止。");
            Items.Add(item);
        }
    }
    // The receipt is protected separately from the stack. Only the exact
    // committed index AND resource snapshot can make a stale marker harmless.
    // This includes the last undo, where the resulting stack is empty.
    byte[] MarkerEntropy { get { return entropy.Concat(Encoding.ASCII.GetBytes("|pending2")).ToArray(); } }
    internal string Begin(string id, string nextHash, string target) {
        byte[] marker = ProtectedData.Protect(Encoding.UTF8.GetBytes(id+"|"+nextHash+"|"+target),
                                            MarkerEntropy,DataProtectionScope.CurrentUser);
        using (var file = new FileStream(Pending,FileMode.CreateNew,FileAccess.Write,FileShare.Read)) {
            file.Write(marker,0,marker.Length);
            file.Flush(true);
        }
        string digest;
        using (var sha = SHA256.Create())
            digest = BitConverter.ToString(sha.ComputeHash(marker)).Replace("-","");
        Resources.Match(Pending,digest);
        return digest;
    }
    void ReadPending() {
        string message="上次操作未完成或无法确认，请保留备份和暂存目录并人工核对："+Pending;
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
    string[] Read(string path) {
        try {
            var data = ProtectedData.Unprotect(File.ReadAllBytes(path),entropy,DataProtectionScope.CurrentUser);
            string[] lines = Encoding.UTF8.GetString(data).Split('\n');
            if (lines[0] != header) throw new IOException("不支持的撤销清单版本。");
            return lines;
        } catch (CryptographicException) {
            throw new IOException("清单已损坏或用户、目录不匹配，无法安全撤销。");
        }
    }
    internal void Prepare(string path) {
        string text = string.Join("\n", new[]{header}.Concat(Items.Select(i => i.Encode())));
        var data = ProtectedData.Protect(Encoding.UTF8.GetBytes(text),entropy,DataProtectionScope.CurrentUser);
        if (data.Length > 1048576) throw new IOException("撤销清单过大，已停止。");
        using (var file = new FileStream(path,FileMode.CreateNew,FileAccess.Write)) {
            file.Write(data,0,data.Length);
            file.Flush(true);
        }
        if (string.Join("\n",Read(path)) != text) throw new IOException("清单写入校验失败。");
    }
    internal void Initialize(string game,string work) {
        Resources.Match(Index,Initial);
        if (Initial != "-") return;
        var empty = new History(game);
        string temp = Path.Combine(work,"empty");
        empty.Prepare(temp);
        Operations.NewFolder(game,".lbee-history");
        File.Move(temp,Index);
        Initial = Patch.Hash(Index);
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
    internal void VerifyBackup(Layer item) {
        string[] hashes = item.Before.Split(',');
        foreach (string key in Resources.Scope(item.Mode))
            Resources.Match(Resources.At(Folder(item),key),hashes[Array.IndexOf(Resources.Keys,key)]);
        if (item.Bundled) Resources.Match(Path.Combine(Folder(item),"bundled.font"),Patch.Before);
    }
}
