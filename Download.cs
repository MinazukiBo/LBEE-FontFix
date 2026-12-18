using System;
using System.IO;
using System.Net;
using System.Threading;

internal static class Download {
    internal const string Jack = "LBEE_TranslationPatch.zip";
    internal const string JackHash = "AB3DF88EB98C3E03E72B4A567AB0D67B75B8A9E6517F34767DB89611360761D0";
    const string JackUrl = "https://github.com/Jack-Myth/LBEE_TranslationPatch/releases/download/2026.10.1/" + Jack;

    // Never append to a user-supplied file. Resume from a private copy of the
    // prefix and only publish a new cache entry when the name is unoccupied.
    internal static string Ensure(Mode mode,string work,CancellationToken token,Action<string,int> progress) {
        bool jack = mode == Mode.Jack;
        string file = jack ? Jack : Patch.Setup;
        string local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,file);
        string partial = local+".lbee.part";
        if (Resources.Exists(local)) return local;
        string fresh = Path.Combine(work,file);
        if (Resources.Exists(partial)) File.Copy(partial,fresh,false);
        try {
            // Negative progress marks the cancellable download phase.
            Transfer(new Uri(jack ? JackUrl : Patch.Url),fresh,jack ? 33278187L : 1029782278L,token,
                     (text,percent) => progress(text,-Math.Max(1,percent)));
            token.ThrowIfCancellationRequested();
        } catch {
            try {
                if (Resources.Exists(fresh) && !Resources.Exists(partial)) File.Copy(fresh,partial,false);
            } catch (IOException) { }
              catch (UnauthorizedAccessException) { }
            throw;
        }
        return fresh;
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
                            throw new InvalidDataException("服务器返回错误的续传位置。");
                        long expected = whole ? size : size - start;
                        if (response.ContentLength != -1 && response.ContentLength != expected)
                            throw new InvalidDataException("下载长度异常。");
                        token.ThrowIfCancellationRequested();
                        // For HTTP 200, consume the prefix again without appending it.
                        // For HTTP 206, Content-Range must match the exact suffix above.
                        // Only the package's final SHA-256 check accepts the combined bytes.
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
                                    string label = offset < start ? "服务器不支持续传，重新接收" : "下载上游文件";
                                    progress(label + "  ·  " + offset/1048576 + " / " + size/1048576 + " MiB", (int)(offset*99/size));
                                }
                            }
                        }
                        if (offset != size) throw new IOException("连接提前中断，请重试。");
                    }
                } catch (Exception) {
                    token.ThrowIfCancellationRequested();
                    throw;
                }
            }
        }
    }
}
