using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("LBEE-FontFix")]
[assembly: System.Reflection.AssemblyProduct("Little Busters! English Edition 中文字库对齐修正")]
[assembly: System.Reflection.AssemblyVersion("1.0.1.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.1.0")]

internal sealed class FontFix : Form {
    readonly TextBox path = new TextBox();
    readonly Label state = new Label();
    readonly Button choose = new Button(), apply = new Button(), undo = new Button();
    readonly ProgressBar bar = new ProgressBar();
    bool busy, ready, closeAfterCancel;
    CancellationTokenSource download;
    [STAThread] static int Main(string[] args) {
        if (args.Length > 0) return Agent.Execute(args);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new FontFix());
        return 0;
    }
    internal FontFix() {
        Text = "Little Busters!  •  中文字库修正 v1.0.1";
        Font = new Font("Microsoft YaHei UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96,96);
        ClientSize = new Size(600,328);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.White;
        var heading = new Label { Text = "Steam 版汉化补全与字库对齐", Font = new Font(Font.FontFamily, 15, FontStyle.Bold) };
        heading.SetBounds(22,18,550,38);
        var credits = new Label { Text = "补全  Oya4me  v1.7.6     /     汉化  Jack-Myth     /     非官方字库修正", ForeColor = Color.DimGray };
        credits.SetBounds(24,60,555,28);
        path.SetBounds(26,102,458,30);
        path.ReadOnly = true;
        choose.SetBounds(494,100,80,30);
        choose.Text = "浏览…";
        state.SetBounds(24,147,550,72);
        bar.SetBounds(26,222,548,7);
        undo.Text = "仅撤销字库修正";
        undo.SetBounds(26,261,170,40);
        apply.BackColor = Color.FromArgb(12,91,119);
        apply.ForeColor = Color.White;
        apply.FlatStyle = FlatStyle.Flat;
        apply.SetBounds(404,261,170,40);
        Controls.AddRange(new Control[]{heading,credits,path,choose,state,bar,undo,apply});
        Shown += async delegate {
            try { path.Text = Patch.Detect(); await Inspect(); }
            catch(Exception ex) { state.Text = ex.Message; }
        };
        choose.Click += async delegate {
            using (var dlg = new FolderBrowserDialog {Description = "选择包含 LITBUS_WIN32.exe 的目录", ShowNewFolderButton = false}) {
                if (dlg.ShowDialog(this) == DialogResult.OK) { path.Text = dlg.SelectedPath; await Inspect(); }
            }
        };
        apply.Click += async delegate {
            if (download != null) { CancelDownload(); return; }
            if (ready) { Close(); return; }
            if (apply.Text == "重新检查") { await Inspect(); return; }
            await Run(false);
        };
        undo.Click += async delegate {
            if (MessageBox.Show(this, "仅将字库恢复到汉化原版？\r\n汉化和补全会保留，存档不变。", Text, MessageBoxButtons.YesNo) == DialogResult.Yes)
                await Run(true);
        };
        FormClosing += (s,e) => {
            if (download != null) { closeAfterCancel = true; CancelDownload(); e.Cancel = true; }
            else if (busy) e.Cancel = true;
        };
    }

    void CancelDownload() {
        apply.Enabled = false;
        state.Text = "正在暂停下载并保留进度…";
        download.Cancel();
    }

    void Progress(string text, int percent) {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired) { BeginInvoke(new Action<string,int>(Progress),text,percent); return; }
        if (download != null && download.IsCancellationRequested) return;
        state.Text = text;
        bar.Value = percent;
    }

    void LockControls() {
        busy = true;
        choose.Enabled = undo.Enabled = apply.Enabled = false;
        ready = false;
        apply.Text = "请稍候";
        Progress("正在检查游戏文件…",0);
    }

    void Present(Resources.State result) {
        ready = result == Resources.State.Ready;
        undo.Enabled = ready || result == Resources.State.CustomFont;
        if (ready) {
            apply.Text = "关闭";
            Progress("主程序、v1.7.6 补全和修正后的字库校验通过，无需重装。\r\n未测试游戏启动、模组或存档兼容性。首次安装补全后请开新档。",100);
        } else if (result == Resources.State.NeedsFont || result == Resources.State.CustomFont) {
            apply.Text = "仅修正字库";
            Progress("v1.7.6 补全校验通过。修正前会自动备份当前字库。\r\n仅修正字库无需开新档。",0);
        } else {
            bool resume = !File.Exists(Download.Setup) && File.Exists(Download.Cache) && new FileInfo(Download.Cache).Length > 0;
            apply.Text = resume ? "继续下载补全" : "安装补全并修正字库";
            string msg = File.Exists(Download.Setup) ? "将校验本地 v1.7.6 安装器。" :
                resume ? "检测到下载进度，可继续下载 v1.7.6。" : "将从原作者的 GitHub 获取约 1.03 GB 的安装器。";
            Progress(msg + "\r\n首次安装补全前请备份存档，安装后请开新档。\r\n在原向导中选择同一目录，完成后先别启动游戏。",0);
        }
        apply.Enabled = true;
    }

    void Failed(Exception ex) {
        ready = undo.Enabled = false;
        apply.Text = "重新检查";
        apply.Enabled = true;
        Progress(ex.Message,0);
    }

    async Task Inspect() {
        LockControls();
        string game = path.Text;
        try { Present(await Task.Run(() => Resources.Check(game,Progress))); }
        catch (Exception ex) { Failed(ex); }
        finally { busy = false; choose.Enabled = true; }
    }

    async Task Run(bool restore) {
        if (busy) return;
        LockControls();
        string game = path.Text;
        try {
            Patch.RequireClosed();
            var result = await Task.Run(() => Resources.Check(game,Progress));
            if (result == Resources.State.NeedsSetup) {
                if (restore) throw new IOException("游戏文件已改变，请重新检查。");
                using (var source = new CancellationTokenSource()) {
                    download = source;
                    apply.Text = "取消下载";
                    apply.Enabled = true;
                    try {
                        await Task.Run(() => Download.Ensure(source.Token,Progress));
                        source.Token.ThrowIfCancellationRequested();
                    } catch (OperationCanceledException) {
                        Present(result);
                        state.Text = "已取消下载。保留的进度将在下次安装时自动使用。";
                        return;
                    } catch (Exception ex) {
                        Present(result);
                        state.Text = ex.Message + "\r\n未运行安装器。可重试，或将正确的安装包放在本工具旁。";
                        return;
                    } finally { download = null; }
                }
                apply.Enabled = false;
                if (await Task.Run(() => Resources.Check(game,Progress)) != Resources.State.NeedsSetup)
                    throw new IOException("游戏文件已改变，请重新检查。");
                apply.Text = "等待原向导";
                Patch.RequireClosed();
                Progress("请在补全向导中选择同一游戏目录，按提示处理存档。\r\n完成后关闭向导，等待字库修正结束再启动游戏。",0);
                using (var p = Process.Start(new ProcessStartInfo(Download.Setup) {UseShellExecute = true,WorkingDirectory = Path.GetDirectoryName(Download.Setup)})) {
                    if (p == null) throw new IOException("无法打开原安装器。");
                    await Task.Run(() => p.WaitForExit());
                    if (p.ExitCode != 0) throw new IOException("原向导未成功结束，未执行字库修正。");
                }
                result = await Task.Run(() => Resources.Check(game,Progress));
                if (result == Resources.State.NeedsSetup)
                    throw new IOException("未检测到 v1.7.6。请检查原向导与游戏目录。");
            }
            await Task.Run(() => Resources.RequirePatchedGame(game));
            Progress("正在校验字库并备份…",95);
            var backup = await Task.Run(() => Patch.Fix(Path.Combine(game,Resources.Font),restore));
            Present(restore ? Resources.State.NeedsFont : Resources.State.Ready);
            if (backup != "") MessageBox.Show(this,(restore ? "已恢复汉化原版字库，汉化和补全已保留。" : "字库修正已写入并通过校验。") + "\r\n字库备份保存在\r\n" + backup,Text);
        } catch(Exception ex) { Failed(ex); }
        finally {
            busy = false;
            choose.Enabled = true;
            if (closeAfterCancel) Close();
        }
    }
}
