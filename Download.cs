using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;

internal static class Download {
    internal const int CheckingCache = -100;
    internal const string Jack = "LBEE_TranslationPatch.zip";
    internal const string JackHash = "AB3DF88EB98C3E03E72B4A567AB0D67B75B8A9E6517F34767DB89611360761D0";
    const string JackUrl = "https://github.com/Jack-Myth/LBEE_TranslationPatch/releases/download/2026.10.1/" + Jack;

    internal static long RequiredBytes(Mode mode, bool local) {
        // Includes staging, the temporary voice backup, retained history and
        // headroom. A resumed download also needs room for the entire package.
        return (mode==Mode.Jack ? 6L : local ? 16L : 18L) * 1073741824L;
    }
    // This is a free-space check on a volume that already contains the game.
    // Always show the package size separately, and only the applicable threshold.
    internal static string SpaceInfo(Mode mode, bool local) {
        if (mode!=Mode.Jack && mode!=Mode.Full) throw new ArgumentOutOfRangeException("mode");
        string size=mode==Mode.Jack ? "33 MB" : "1.03 GB";
        string source=local ? "使用本地安装包" : "在线安装";
        string work=mode==Mode.Jack ? "临时复制部分游戏本体文件并备份原文件" :
            "临时复制部分游戏本体文件、合并语音并备份原文件";
        return "补丁约 "+size+"（"+source+"）。\n安装时需要"+work+"。\n请在游戏所在盘另留至少 "+
            (RequiredBytes(mode,local)/1073741824L)+" GiB 可用空间。";
    }
    internal static void RequireSpace(Mode mode, bool local, long available) {
        long needed=RequiredBytes(mode,local);
        if (available < needed) throw new IOException("游戏所在盘的可用空间不足。"+SpaceInfo(mode,local).Replace("\n"," "));
    }

    internal sealed class Cancelled : OperationCanceledException {
        internal Cancelled(string message,Exception cause,CancellationToken token)
            : base("已取消下载。"+message,cause,token) { }
    }

    static string PackagePath(Mode mode) {
        if (mode!=Mode.Jack && mode!=Mode.Full) throw new ArgumentOutOfRangeException("mode");
        string folder = AppDomain.CurrentDomain.BaseDirectory;
#if NET5_0_OR_GREATER
        // Single-file builds extract the runtime into a per-build temp directory.
        // Packages and resumable downloads belong beside the file the player ran.
        string host = Environment.ProcessPath;
        if (host!=null && !String.Equals(Path.GetFileName(host),"dotnet.exe",StringComparison.OrdinalIgnoreCase))
            folder = Path.GetDirectoryName(host);
#endif
        return Path.Combine(folder,mode==Mode.Jack ? Jack : Patch.Setup);
    }

    internal static bool HasLocalPackage(Mode mode) {
        return Resources.Exists(PackagePath(mode));
    }

    internal static string Ensure(Mode mode,string work,CancellationToken token,Action<string,int> progress) {
        bool jack = mode == Mode.Jack;
        string local = PackagePath(mode);
        bool supplied=Resources.Exists(local);
        RequireSpace(mode,supplied,new DriveInfo(Path.GetPathRoot(work)).AvailableFreeSpace);
        if (supplied) return local;
        return Fetch(new Uri(jack ? JackUrl : Patch.Url),local,work,jack ? 33278187L : 1029782278L,
                     jack ? JackHash : Patch.SetupHash,token,progress);
    }

    // Both routes use this path. Only the private staging file is open for writing
    // during a transfer. Packages.Unpack independently checks the pin under lock.
    internal static string Fetch(Uri uri,string local,string work,long size,string hash,
                                 CancellationToken token,Action<string,int> progress) {
        string fresh=Path.Combine(work,Path.GetFileName(local));
        var cache=new ResumeCache(local,size,hash);
        Resources.Match(fresh,"-");
        using (var stage=new FileStream(fresh,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.Read)) {
            progress("正在检查已有的下载进度…",CheckingCache);
            try {
                token.ThrowIfCancellationRequested();
                cache.Restore(stage,token);
            } catch (OperationCanceledException e) {
                throw new Cancelled("原有的下载记录未更改。",e,token);
            }
            try {
                // Negative progress keeps cancellation available, including the connection phase.
                string status=stage.Length==0 ? "正在连接下载服务器…" : stage.Length==size ?
                    "补丁已下载，正在校验…" : "正在续传，已保存 "+ResumeCache.Position(stage.Length);
                progress(status,-Math.Max(1,(int)(stage.Length*99/size)));
                Transfer(uri,stage,size,token,(text,percent) => progress(text,-Math.Max(1,percent)));
                token.ThrowIfCancellationRequested();
                progress("正在检查安装包是否完整…",0);
                cache.Verify(stage,token);
                token.ThrowIfCancellationRequested();
            } catch (Exception e) {
                // Protocol errors and a bad final digest must never become new progress.
                if (e is InvalidDataException ||
                    !(e is OperationCanceledException || e is HttpRequestException || e is IOException)) throw;
                progress("正在保存下载进度…",0);
                string result=cache.Interrupted(stage);
                if (e is OperationCanceledException) throw new Cancelled(result,e,token);
                throw new IOException("下载中断。"+result+" "+e.Message,e);
            }
        }
        if (!cache.Finish()) progress("安装包校验通过。续传记录已更改或被占用，已保留。",0);
        return fresh;
    }

    static void Transfer(Uri uri,FileStream output,long size,CancellationToken token,Action<string,int> progress) {
        const int idleTimeout = 30000;
        token.ThrowIfCancellationRequested();
        long start=output.Length;
        if (start==size) return;
        if (start>size) throw new InvalidDataException("已保存的下载数据长度异常。请检查续传记录。");
        using (var handler=new HttpClientHandler { AutomaticDecompression=DecompressionMethods.None, UseProxy=!uri.IsLoopback })
        using (var client=new HttpClient(handler) { Timeout=Timeout.InfiniteTimeSpan })
        using (var request=new HttpRequestMessage(HttpMethod.Get,uri))
        using (var deadline=CancellationTokenSource.CreateLinkedTokenSource(token)) {
            request.Headers.UserAgent.ParseAdd("LBEE-FontFix");
            if (start>0) request.Headers.Range=new RangeHeaderValue(start,null);
            try {
                // Limit idle time, not the total time needed to transfer the whole archive.
                deadline.CancelAfter(idleTimeout);
                using (var response=client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,
                                                      deadline.Token).GetAwaiter().GetResult()) {
                    if (uri.Scheme=="https" && response.RequestMessage.RequestUri.Scheme!="https")
                        throw new InvalidDataException("下载地址不安全，已停止下载。请从原作者发布页获取对应版本的安装包。");
                    if (!response.IsSuccessStatusCode)
                        throw new IOException("请稍后重试。服务器返回 HTTP "+(int)response.StatusCode+"。");
                    bool whole=response.StatusCode==HttpStatusCode.OK;
                    var headers=response.Content.Headers;
                    var range=headers.ContentRange;
                    if (!whole && (response.StatusCode!=HttpStatusCode.PartialContent ||
                        range==null || !String.Equals(range.Unit,"bytes",StringComparison.OrdinalIgnoreCase) ||
                        range.From!=start || range.To!=size-1 || range.Length!=size))
                        throw new InvalidDataException("服务器返回的续传位置不正确，已停止下载。请稍后重试。");
                    if (headers.ContentLength.HasValue && headers.ContentLength.Value!=(whole ? size : size-start))
                        throw new InvalidDataException("下载文件长度异常，已停止下载。请核对补丁版本。");
                    token.ThrowIfCancellationRequested();

                    // A 200 in response to a range request replaces only the private
                    // scratch copy. The last valid checkpoint is still on disk.
                    if (whole) output.SetLength(0);
                    long offset=whole ? 0 : start;
                    output.Position=offset;
                    var buffer=new byte[131072];
                    long last=-1048576;
                    using (var stream=response.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                    using (deadline.Token.Register(stream.Dispose)) {
                        while (true) {
                            deadline.CancelAfter(idleTimeout);
                            int n=stream.ReadAsync(buffer,0,buffer.Length,deadline.Token).GetAwaiter().GetResult();
                            deadline.Token.ThrowIfCancellationRequested();
                            if (n==0) break;
                            if (offset+n>size) throw new InvalidDataException("下载文件长度异常，已停止下载。请核对补丁版本。");
                            output.Write(buffer,0,n);
                            offset+=n;
                            if (offset-last>=1048576 || offset==size) {
                                last=offset;
                                string label=whole && start>0 ? "服务器未接受续传，正在重新下载" :
                                    start>0 ? "正在续传" : "正在下载";
                                progress(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                                    "{0}   {1:N1} / {2:N1} MB",label,offset/1000000d,size/1000000d),
                                    (int)(offset*99/size));
                            }
                        }
                    }
                    if (offset!=size) throw new IOException("与下载服务器的连接已断开。");
                }
            } catch (Exception e) {
                token.ThrowIfCancellationRequested();
                if (deadline.IsCancellationRequested)
                    throw new IOException("服务器超过 30 秒没有响应，请稍后重试。",e);
                throw;
            }
        }
    }
}
