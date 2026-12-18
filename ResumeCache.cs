using System;
using System.IO;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

// A legacy .part is input only. Our single-file checkpoint is a prefix followed by
// a DPAPI-protected SHA-256 and its little-endian length. Never extract from it.
internal sealed class ResumeCache {
    readonly string legacy, path, expected;
    readonly long size;
    readonly byte[] entropy;
    string loaded;
    long start;
    string source;

    internal ResumeCache(string local, long size, string expected) {
        legacy=local+".lbee.part";
        path=local+".lbee.resume";
        this.size=size;
        this.expected=expected;
        entropy=Encoding.UTF8.GetBytes("LBEE-Resume-1|"+expected+"|"+
            size.ToString(CultureInfo.InvariantCulture)+"|"+Path.GetFullPath(path).ToUpperInvariant());
    }
    internal static string Position(long n) {
        return n.ToString("N0",CultureInfo.InvariantCulture)+" 字节";
    }
    // Read only the claimed prefix, never a trailer or an oversized file.
    static byte[] Copy(Stream input,Stream output,long count,CancellationToken token) {
        byte[] bytes=new byte[262144];
        using (var sha=SHA256.Create()) {
            input.Position=0;
            while (count>0) {
                token.ThrowIfCancellationRequested();
                int n=input.Read(bytes,0,(int)Math.Min(bytes.Length,count));
                if (n==0) throw new EndOfStreamException("保存的下载数据不完整。请核对续传记录。");
                output.Write(bytes,0,n);
                sha.TransformBlock(bytes,0,n,bytes,0);
                count-=n;
            }
            sha.TransformFinalBlock(bytes,0,0);
            return sha.Hash;
        }
    }
    static string Hex(byte[] digest) { return BitConverter.ToString(digest).Replace("-",""); }

    // Authenticate the package identity, owner and directory as well as the bytes.
    string ReadRecord(Stream input,Stream output,CancellationToken token) {
        if (input.Length<6 || input.Length>size+8196) throw new InvalidDataException();
        using (var reader=new BinaryReader(input,Encoding.UTF8,true)) {
            input.Position=input.Length-4;
            int n=reader.ReadInt32();
            long length=input.Length-4-n;
            if (n<1 || n>8192 || length<1 || length>size) throw new InvalidDataException();
            input.Position=length;
            string digest=Hex(ProtectedData.Unprotect(reader.ReadBytes(n),entropy,DataProtectionScope.CurrentUser));
            if (digest!=Hex(Copy(input,output,length,token))) throw new InvalidDataException();
            return digest;
        }
    }

    internal void Restore(FileStream stage,CancellationToken token) {
        if (Resources.Exists(path)) {
            source=path;
            try {
                using (var input=File.OpenRead(path)) loaded=ReadRecord(input,stage,token);
            } catch (Exception e) {
                if (!(e is CryptographicException || e is InvalidDataException || e is EndOfStreamException)) throw;
                throw new IOException("续传记录损坏，或账号、工具位置、补丁版本已变化。请先用原 Windows 账号从原目录重试。仍然失败时，将这个文件移到其他位置再下载："+path,e);
            }
        } else if (Resources.Exists(legacy)) {
            source=legacy;
            using (var input=File.OpenRead(legacy)) {
                if (input.Length>size) throw new IOException("旧版下载缓存过大。请将这个文件移到其他位置再下载："+legacy);
                Copy(input,stage,input.Length,token);
            }
        }
        start=stage.Length;
    }

    // A complete body must match the upstream pin, even if a legacy prefix was used.
    internal void Verify(FileStream stage,CancellationToken token) {
        if (stage.Length!=size || Hex(Copy(stage,Stream.Null,size,token))!=expected)
            throw new InvalidDataException("安装包未通过 SHA-256 校验，已停止安装。"+
                (source==null ? "请从原作者发布页重新下载对应版本的安装包。" : "请将这个缓存文件移到其他位置再下载："+source));
    }

    bool SameRecord() {
        if (!Resources.Exists(path)) return loaded==null;
        if (loaded==null) return false;
        using (var input=File.OpenRead(path))
            return ReadRecord(input,Stream.Null,CancellationToken.None)==loaded;
    }
    // The old checkpoint remains usable until the new record has been written,
    // flushed, reread and verified in the same directory. Never update a .part.
    void Publish(FileStream stage) {
        string temp=Path.Combine(Path.GetDirectoryName(path),".lbee-"+Guid.NewGuid().ToString("N")+".tmp");
        bool created=false;
        try {
            using (var output=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)) {
                created=true;
                byte[] digest=Copy(stage,output,stage.Length,CancellationToken.None);
                if (stage.Length==size && Hex(digest)!=expected)
                    throw new InvalidDataException("安装包未通过 SHA-256 校验。请重新下载。");
                byte[] receipt=ProtectedData.Protect(digest,entropy,DataProtectionScope.CurrentUser);
                using (var writer=new BinaryWriter(output,Encoding.UTF8,true)) {
                    writer.Write(receipt);
                    writer.Write(receipt.Length);
                }
                output.Flush(true);
                if (ReadRecord(output,Stream.Null,CancellationToken.None)!=Hex(digest))
                    throw new IOException("续传记录未写完。请检查工具所在盘的可用空间。");
            }
            if (!SameRecord()) throw new IOException("续传记录已变化，未覆盖现有文件。");
            if (loaded==null) File.Move(temp,path);
            else File.Replace(temp,path,null);
            created=false;
        } finally {
            if (created) {
                try { File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
    static bool CacheError(Exception e) {
        return e is IOException || e is UnauthorizedAccessException ||
            e is InvalidDataException || e is CryptographicException || e is System.Security.SecurityException;
    }
    internal string Interrupted(FileStream stage) {
        string warning="";
        try {
            if (stage.Length>start && stage.Length<=size) {
                Publish(stage);
                return "已保存 "+Position(stage.Length)+"。请从原目录打开工具，选择同一项安装以尝试续传。若服务器不支持续传，将重新下载。";
            }
        } catch (Exception e) {
            if (!CacheError(e)) throw;
            warning="本次新增进度未保存。"+e.Message+" ";
        }
        try {
            if (!SameRecord() || (loaded==null && start>0 &&
                (!Resources.Exists(legacy) || new FileInfo(legacy).Length!=start)))
                return warning+"下载缓存已变化。请确认没有其他程序正在修改它。";
            return warning+(start>0 ? "仍可从 "+Position(start)+" 处尝试续传。" : "没有可用的下载进度，下次将重新下载。");
        } catch (Exception e) {
            if (!CacheError(e)) throw;
            return warning+"无法读取原来的下载进度。请保留工具旁的续传记录。";
        }
    }
    internal bool Finish() {
        if (loaded==null) return true;
        try {
            if (!SameRecord()) return false;
            File.Delete(path);
            return true;
        } catch (Exception e) {
            if (!CacheError(e)) throw;
            return false;
        }
    }
}
