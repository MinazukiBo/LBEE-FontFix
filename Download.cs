using System;
using System.IO;
using System.Net;
using System.Threading;

internal static class Download {
    internal const long Size = 1029782278;
    internal static string Setup { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Patch.Setup); } }
    internal static string Cache { get { return Setup + ".lbee.part"; } }

    internal static void Ensure(CancellationToken token, Action<string,int> progress) {
        // A complete .part file is still untrusted. Check the pinned release
        // digest before renaming it, even when no network transfer was needed.
        if (!File.Exists(Setup)) {
            progress("正在连接 GitHub…",0);
            Transfer(new Uri(Patch.Url),Cache,Size,token,progress);
            token.ThrowIfCancellationRequested();
            progress("正在校验原安装器…",99);
            if (Patch.Hash(Cache) != Patch.SetupHash) {
                var bad = Cache + "." + Guid.NewGuid().ToString("N") + ".invalid";
                File.Move(Cache,bad);
                throw new InvalidDataException("下载校验失败，已单独保留无效文件。请重新下载。");
            }
            token.ThrowIfCancellationRequested();
            File.Move(Cache,Setup);
        } else {
            progress("正在校验本地安装器…",98);
            Patch.VerifySetup(Setup);
        }
        token.ThrowIfCancellationRequested();
    }

    internal static void Transfer(Uri uri, string file, long size, CancellationToken token, Action<string,int> progress) {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        token.ThrowIfCancellationRequested();
        if (File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("下载缓存是链接，请选择其他目录。");
        using (var output = new FileStream(file, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read)) {
            long start = output.Length;
            if (start == size) return;
            if (start > size) throw new IOException("下载缓存长度异常。请移开 " + file);
            var request = (HttpWebRequest)WebRequest.Create(uri);
            request.UserAgent = "LBEE-FontFix";
            request.Timeout = 30000;
            request.ReadWriteTimeout = 30000;
            request.AutomaticDecompression = DecompressionMethods.None;
            if (start > 0) request.AddRange(start);
            using (token.Register(request.Abort)) {
                try {
                    using (var response = (HttpWebResponse)request.GetResponse()) {
                        if (uri.Scheme == "https" && response.ResponseUri.Scheme != "https")
                            throw new InvalidDataException("下载重定向异常。");
                        bool whole = response.StatusCode == HttpStatusCode.OK;
                        string range = "bytes " + start + "-" + (size-1) + "/" + size;
                        if (!whole && (response.StatusCode != HttpStatusCode.PartialContent ||
                            response.Headers["Content-Range"] != range))
                            throw new InvalidDataException("服务器返回错误的续传位置。已保留进度。");
                        long expected = whole ? size : size - start;
                        if (response.ContentLength != -1 && response.ContentLength != expected)
                            throw new InvalidDataException("下载长度异常。已保留进度。");
                        token.ThrowIfCancellationRequested();
                        // For HTTP 200, consume the prefix again without appending it.
                        // For HTTP 206, Content-Range must match the exact suffix above.
                        // Only Ensure's final SHA-256 check accepts the combined bytes.
                        output.Position = start;
                        long offset = whole ? 0 : start;
                        var buffer = new byte[131072];
                        long last = -1048576;
                        using (var stream = response.GetResponseStream()) {
                            int n;
                            while ((n = stream.Read(buffer,0,buffer.Length)) > 0) {
                                token.ThrowIfCancellationRequested();
                                if (offset + n > size) throw new InvalidDataException("安装器长度异常。");
                                int skip = (int)Math.Max(0,Math.Min(n,start-offset));
                                output.Write(buffer,skip,n-skip);
                                offset += n;
                                if (offset-last >= 1048576 || offset == size) {
                                    last = offset;
                                    string label = offset < start ? "服务器不支持续传，重新接收" : "下载 v1.7.6";
                                    progress(label + "  ·  " + offset/1048576 + " / " + size/1048576 + " MiB", (int)(offset*99/size));
                                }
                            }
                        }
                        if (offset != size) throw new IOException("连接提前中断，已保留进度。");
                    }
                } catch (Exception) {
                    token.ThrowIfCancellationRequested();
                    throw;
                }
            }
        }
    }
}
