// Loopback-only harness, separate from the application. Run via test_download.py.
using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;

static class DownloadTest {
    static int Main(string[] args) {
        Console.OutputEncoding=new UTF8Encoding(false);
        Uri endpoint=new Uri(args[1]);
        if (endpoint.Scheme!="http" || endpoint.Host!="127.0.0.1") return 10;
        var assembly=Assembly.LoadFrom(args[0]);
        var method=assembly.GetType("Download").GetMethod("Fetch",BindingFlags.NonPublic|BindingFlags.Static);
        string local=args[2], work=args[3], action=args[6], cache=local+".lbee.resume";
        long size=long.Parse(args[4]);
        using (var token=new CancellationTokenSource()) {
            bool injected=false;
            if (action=="pre") token.Cancel();
            Action<string,int> progress=delegate(string text,int pct) {
                Console.WriteLine("PROGRESS "+pct+" "+text);
                if (!injected && pct<0 && text.Contains(" MB")) {
                    injected=true;
                    if (action=="cancel") token.Cancel();
                    if (action=="race") File.WriteAllText(cache,"foreign");
                }
            };
            try {
                var result=method.Invoke(null,new object[]{endpoint,local,work,size,args[5],token.Token,progress});
                if ((string)result!=Path.Combine(work,Path.GetFileName(local))) return 11;
                Console.WriteLine("OK");
            } catch (TargetInvocationException e) {
                Console.WriteLine("ERROR "+e.InnerException.GetType().Name+" "+e.InnerException.Message);
                return e.InnerException is OperationCanceledException ? 2 : 1;
            }
            return 0;
        }
    }
}
