using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("LBEE-FontFix")]
[assembly: System.Reflection.AssemblyProduct("Little Busters! English Edition 中文汉化与排版修正")]
[assembly: System.Reflection.AssemblyVersion("1.1.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.1.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.1.0-preview")]

internal sealed class FontFix : Form {
    readonly TextBox path = new TextBox { ReadOnly=true };
    readonly ComboBox routes = new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList };
    readonly Label info = new Label(), state = new Label();
    readonly ProgressBar bar = new ProgressBar();
    readonly Button choose = new Button { Text="浏览…" }, inspect = new Button { Text="重新检查" };
    readonly Button apply = new Button(), undo = new Button(), cancel = new Button { Text="取消下载" };
    Operations current;
    bool busy;
    CancellationTokenSource download;

    [STAThread] static int Main(string[] args) {
        if (args.Length>0) return Agent.Execute(args);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new FontFix());
        return 0;
    }
    internal FontFix() {
        Text = "LBEE-FontFix  •  1.1.0 预览版";
        Font = new Font("Microsoft YaHei UI",10);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96,96);
        ClientSize = new Size(660,450);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.White;
        var heading = new Label {Text="Steam 版简体中文汉化与排版修正",Font=new Font(Font.FontFamily,15,FontStyle.Bold)};
        heading.SetBounds(22,18,620,40);
        path.SetBounds(24,70,408,32);
        choose.SetBounds(440,68,80,32);
        inspect.SetBounds(528,68,108,32);
        routes.SetBounds(24,118,612,32);
        routes.Items.AddRange(new object[]{"1   Jack-Myth 独立汉化 + 排版修正（不装补全）",
            "2   Oya4me v1.7.6 补全包汉化 + 排版修正","3   仅修正已有汉化的排版（离线）"});
        info.SetBounds(24,164,612,88);
        state.SetBounds(24,258,612,86);
        bar.SetBounds(24,350,612,8);
        undo.SetBounds(24,382,214,42);
        cancel.SetBounds(248,382,126,42);
        apply.SetBounds(384,382,252,42);
        apply.BackColor = Color.FromArgb(12,91,119);
        apply.ForeColor = Color.White;
        apply.FlatStyle = FlatStyle.Flat;
        Controls.AddRange(new Control[]{heading,path,choose,inspect,routes,info,state,bar,undo,apply,cancel});
        routes.SelectedIndexChanged += delegate { UpdateActions(); };
        routes.SelectedIndex=0;
        Shown += async delegate {
            try { path.Text=Patch.Detect(); await Check(); }
            catch (Exception e) { state.Text=e.Message; }
        };
        inspect.Click += async delegate { await Check(); };
        choose.Click += async delegate {
            using (var dlg = new FolderBrowserDialog {Description="选择包含 LITBUS_WIN32.exe 的目录",ShowNewFolderButton=false}) {
                if (dlg.ShowDialog(this)==DialogResult.OK) { path.Text=dlg.SelectedPath; await Check(); }
            }
        };
        apply.Click += async delegate { await Change(false); };
        undo.Click += async delegate { await Change(true); };
        cancel.Click += delegate { if (download!=null) download.Cancel(); cancel.Enabled=false; };
        FormClosing += (s,e) => { if (busy) e.Cancel=true; };
    }
    Mode Selection { get { return (Mode)routes.SelectedIndex; } }
    string Description(Mode mode) {
        if (mode==Mode.Font) return "只改 FONT.PAK，不下载、不改剧情、图片或语音。仅排版无需开新档。";
        string route = mode==Mode.Jack ?
            "仅限 Steam 原版。Jack-Myth 2026.10.1（约 33 MB）会在暂存副本上运行，需在弹出的窗口按键。进游戏后选择英文。" :
            "适用于 Steam 原版或受支持的独立汉化。补全包（约 1.03 GB）会替换剧情、图片和语音。";
        return route+"\r\n请先另行备份存档，安装后开新档。工具不会迁移存档。";
    }
    void UpdateActions() {
        Mode mode=Selection;
        apply.Text=mode==Mode.Jack ? "安装独立汉化并修正排版" : mode==Mode.Full ? "安装补全包并修正排版" : "仅修正排版";
        undo.Text=mode==Mode.Font ? "仅撤销排版" : mode==Mode.Jack ? "撤销独立汉化安装" : "撤销补全包安装";
        info.Text=Description(mode);
        choose.Enabled=inspect.Enabled=routes.Enabled=!busy;
        apply.Enabled=undo.Enabled=cancel.Enabled=false;
        if (busy || current==null) return;
        var s=current.State;
        string name=s.Kind==Kind.Steam ? "Steam 原版" : (s.Kind==Kind.Full ? "补全包汉化" : "独立汉化")+
            (s.Fixed ? "，排版已修正" : "，可修正排版");
        string reason="";
        try { current.Allow(mode,false); apply.Enabled=true; }
        catch (Exception e) { reason=e.Message; }
        undo.Enabled=current.History.CanUndo(mode);
        var top=current.History.Top;
        string history=top==null ? "无本工具的撤销记录。" : top.Mode==Mode.Font ? "请先撤销最近的排版修正。" :
            "可撤销最近的"+(top.Mode==Mode.Full ? "补全包" : "独立汉化")+"安装。"+(top.Bundled ? "选第 3 项可单独撤销排版。" : "");
        state.Text="文件检查结果："+name+"。"+reason+"\r\n"+history+"\r\n文件校验不代表已验证启动或存档兼容性。";
    }
    void Report(string text,int percent) {
        if (InvokeRequired) { Invoke(new Action<string,int>(Report),text,percent); return; }
        state.Text=text;
        bar.Value=Math.Abs(percent);
        cancel.Enabled=percent<0 && download!=null && !download.IsCancellationRequested;
    }
    async Task Check() {
        busy=true; current=null; UpdateActions();
        string game=path.Text;
        try {
            if (!Patch.Valid(game)) throw new IOException("请选择包含 LITBUS_WIN32.exe 的 Steam 游戏目录。");
            current=await Task.Run(delegate {
                var op=new Operations(game,Report);
                if (op.History.Top!=null) op.History.VerifyBackup(op.History.Top);
                return op;
            });
            if (current.State.Kind!=Kind.Steam) routes.SelectedIndex=2;
        } catch (Exception ex) { state.Text=ex.Message; }
        finally { busy=false; UpdateActions(); }
    }
    async Task Change(bool restore) {
        if (busy || current==null) return;
        Mode mode=Selection;
        string action=restore ? undo.Text : apply.Text;
        string msg=!restore ? Description(mode) : mode==Mode.Font ?
            "恢复上次修正前的字库，保留汉化和补全。" :
            "从本次备份恢复安装前的文件，移走本次新增且未更改的文件。存档不变。";
        if (MessageBox.Show(this,path.Text+"\r\n"+msg+"\r\n确认"+action+"？",Text,
            MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
        busy=true; UpdateActions();
        var selected=current;
        string result;
        try {
            using (download=new CancellationTokenSource()) {
                await Task.Run(delegate {
                    var op=new Operations(selected.Game,Report);
                    if (op.Identity!=selected.Identity) throw new IOException("状态已改变，请重新检查。");
                    op.Execute(mode,restore,download.Token,Packages.Build);
                });
            }
            result=action+"完成。\r\n备份与记录："+selected.History.Root;
        } catch (OperationCanceledException) { result="已取消。"; }
          catch (Exception ex) { result=ex.Message; }
        finally { download=null; }
        MessageBox.Show(this,result,Text);
        await Check();
    }
}
