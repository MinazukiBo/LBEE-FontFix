using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;
using Windows.Graphics;
using Windows.System;

namespace LBEE.Desktop;

public sealed partial class MainWindow : Window
{
    private Operations current;
    private CancellationTokenSource download;
    private bool initialized, busy, settingLocation, showingDialog, hasError;
    private int generation;
    private string failure = "";
    private static readonly string[] RouteNames = { "独立汉化", "补全包汉化", "仅修正排版" };
    private static readonly string[] Actions = { "安装独立汉化", "安装补全包", "修正排版" };
    private static readonly string[] Restores = { "撤销独立汉化", "撤销补全包", "仅撤销排版" };
    private Mode Selection => FontOnly.IsChecked == true ? Mode.Font : Full.IsChecked == true ? Mode.Full : Mode.Jack;

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    public MainWindow()
    {
        InitializeComponent();
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "FontFix.ico"));
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TopBar);
        AppWindow.Closing += (_, args) => args.Cancel = busy || showingDialog;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        double scale = Math.Max(1.0, GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0);
        int w = Math.Min((int)Math.Round(686 * scale), area.Width - 16);
        int h = Math.Min((int)Math.Round(606 * scale), area.Height - 16);
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = Math.Min((int)(456 * scale), w);
            presenter.PreferredMinimumHeight = Math.Min((int)(365 * scale), h);
        }
        AppWindow.MoveAndResize(new RectInt32(area.X+(area.Width-w)/2, area.Y+(area.Height-h)/2, w, h));
        Apply.IsEnabled = Undo.IsEnabled = false;
        FontOnly.IsChecked = true;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (initialized) return;
        initialized = true;
        Root.ActualThemeChanged += (_, _) => { if (!busy) RefreshView(); };
        try
        {
            string folder = Program.InitialFolder ?? Patch.Detect();
            if (String.IsNullOrEmpty(folder)) ResetForPath();
            else await CheckAsync(folder);
        }
        catch (Exception ex) { ReportFailure(ex); }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (Body == null || Footer == null) return;
        int gutter = e.NewSize.Width < 560 ? 16 : 28;
        Body.Padding = new Thickness(gutter, 12, gutter, 22);
        Footer.Padding = new Thickness(gutter, 16, gutter, 16);
    }

    private void SetLocation(string path)
    {
        compact = null;
        settingLocation = true;
        try
        {
            Location.Text = path;
            Location.SelectionStart = path.Length;
            ToolTipService.SetToolTip(Location, path);
        }
        finally { settingLocation = false; }
    }

    // A compact value is only a display label. Checks and confirmations always
    // use the original absolute path. Editing restores that full path first.
    private string compact;
    private string FolderText => compact != null && current != null && Location.Text == compact ? current.Game : Location.Text;

    private void RevealFolder()
    {
        if (Location == null || busy || Location.FocusState != FocusState.Unfocused || current == null ||
            Location.ActualWidth < 60 || FolderText != current.Game) return;
        string path = current.Game;
        var measure = new TextBlock { FontFamily = Location.FontFamily, FontSize = Location.FontSize };
        bool Fits(string value)
        {
            measure.Text = value;
            measure.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            return measure.DesiredSize.Width < Location.ActualWidth - Location.Padding.Left - Location.Padding.Right - 10;
        }
        string label = path;
        if (!Fits(path))
        {
            string root = Path.GetPathRoot(path);
            var parts = path.Substring(root.Length).TrimEnd('\\').Split('\\');
            if (parts.Length > 1)
            {
                string prefix = root + "…\\";
                label = prefix + parts[^1];
                for (int i = parts.Length-2; i > 0; --i)
                {
                    string candidate = prefix + String.Join("\\", parts, i, parts.Length-i);
                    if (!Fits(candidate)) break;
                    label = candidate;
                }
            }
        }
        compact = label != path ? label : null;
        if (Location.Text == label) return;
        settingLocation = true;
        try
        {
            Location.Text = label;
            Location.SelectionStart = 0;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(Location, path);
        }
        finally { settingLocation = false; }
    }

    private void Location_GotFocus(object sender, RoutedEventArgs e)
    {
        if (compact == null || current == null || FolderText != current.Game) return;
        SetLocation(current.Game);
        Location.SelectAll();
    }

    private void Location_LostFocus(object sender, RoutedEventArgs e) => RevealFolder();
    private void Location_SizeChanged(object sender, SizeChangedEventArgs e) => RevealFolder();

    private void Location_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (initialized && !settingLocation && !busy && (current == null || FolderText != current.Game)) ResetForPath();
    }

    // Never let an edit reuse a previous folder's authorization or undo history.
    private void ResetForPath()
    {
        current = null;
        failure = "";
        hasError = false;
        compact = null;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(Location, Location.Text);
        ToolTipService.SetToolTip(Location, Location.Text);
        RefreshView();
    }

    private async void Location_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && !busy && !showingDialog)
        {
            e.Handled = true;
            await CheckAsync(FolderText);
        }
    }

    private void ReportFailure(Exception error)
    {
        current = null;
        hasError = true;
        failure = error.Message;
        RefreshView();
    }

    private async void Browse_Click(object sender, RoutedEventArgs e)
    {
        if (busy || showingDialog) return;
        string selected = null;
        showingDialog = true;
        try
        {
            var picker = new FolderPicker(AppWindow.Id) { CommitButtonText = "选择游戏目录" };
            var item = await picker.PickSingleFolderAsync();
            selected = item?.Path;
        }
        catch (Exception ex) { ReportFailure(ex); }
        finally { showingDialog = false; }
        if (!String.IsNullOrEmpty(selected)) await CheckAsync(selected);
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        if (!busy && !showingDialog) await CheckAsync(FolderText);
    }

    private void Route_Checked(object sender, RoutedEventArgs e)
    {
        if (initialized && !busy) RefreshView();
    }

    private void StatusLine(string text, string glyph, string color)
    {
        Status.Text = text;
        StatusIcon.Glyph = glyph;
        StatusIcon.Foreground = (Brush)Application.Current.Resources[color];
    }

    private static string StateText(Snapshot state) => state.Kind == Kind.Steam ? "Steam 原版，尚未汉化" :
        (state.Kind == Kind.Full ? "Oya4me v1.7.6" : "Jack-Myth 2026.10.1") +
        (state.Fixed ? "，排版已修正" : "，尚未修正排版");

    private void RefreshView()
    {
        var mode = Selection;
        Apply.Content = Actions[(int)mode];
        Undo.Content = Restores[(int)mode];
        Apply.IsEnabled = Undo.IsEnabled = false;
        Details.Visibility = current == null && !hasError ? Visibility.Collapsed : Visibility.Visible;
        if (busy) return;
        if (current == null)
        {
            if (hasError)
                StatusLine("游戏目录检查未通过", "\uEA39", "SystemFillColorCriticalBrush");
            else
                StatusLine(String.IsNullOrWhiteSpace(Location.Text) ? "请选择游戏目录" : "按 Enter 或 F5 检查这个目录",
                           "\uE946", "TextFillColorSecondaryBrush");
            Hint.Text = hasError ? failure.TrimEnd('。') : "选择目录后自动检查游戏文件，确认操作后才会修改";
            return;
        }

        var s = current.State;
        var history = current.History;
        var warning = current.Warning;
        if (history.PreviousError != null) warning = "之前的备份无法通过检查，暂时无法撤销整次安装。请点“查看详情”";
        StatusLine(StateText(s), warning == null ? "\uE73E" : "\uE7BA",
                   warning == null ? "SystemFillColorSuccessBrush" : "SystemFillColorCautionBrush");
        var availability = new RouteState(current, mode);
        Undo.IsEnabled = availability.Undo;
        Apply.IsEnabled = availability.Apply;
        string message;
        if (availability.Apply)
        {
            message = mode == Mode.Font ? "本次只备份并修改中文字库，不会改动存档文件" :
                "安装后旧存档可能无法读取，请先自行备份存档";
        }
        else
        {
            message = mode switch
            {
                Mode.Font when s.Fixed => "排版已修正，无需重复操作",
                Mode.Font when s.Kind == Kind.Steam => "请先选择“独立汉化”或“补全包汉化”，两项都包含排版修正",
                Mode.Jack when s.Kind != Kind.Steam => "“独立汉化”只适用于尚未汉化的 Steam 原版",
                Mode.Full when s.Kind == Kind.Full => "补全包已安装，无需重复操作",
                _ => availability.Reason
            };
            if (Undo.IsEnabled) message = mode == Mode.Font
                ? "“仅撤销排版”只恢复字库，保留当前汉化"
                : "撤销会恢复安装前的剧情脚本，请先自行备份存档";
            else if (history.Top != null && history.Top.Mode != mode)
                message += "\n上一次操作是“" + RouteNames[(int)history.Top.Mode] + "”";
        }
        Hint.Text = (warning ?? message)?.TrimEnd('。') ?? "";
    }

    private void SetBusy(bool value)
    {
        busy = value;
        generation++;
        Location.IsReadOnly = value;
        Browse.IsEnabled = Refresh.IsEnabled = About.IsEnabled = Details.IsEnabled = !value;
        Jack.IsEnabled = Full.IsEnabled = FontOnly.IsEnabled = !value;
        Dismiss.IsEnabled = !value;
        Undo.Visibility = Apply.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
        ProgressArea.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        Cancel.Visibility = Visibility.Collapsed;
        Progress.IsIndeterminate = value;
        Dismiss.Visibility = Visibility.Visible;
        if (value) Progress.Value = 0;
        else RefreshView();
    }

    private Action<string, int> Reporter()
    {
        int epoch = generation;
        var queue = DispatcherQueue;
        return (text, value) => queue.TryEnqueue(() =>
        {
            if (epoch != generation || !busy) return;
            ProgressLabel.Text = text;
            ToolTipService.SetToolTip(ProgressLabel, text);
            Progress.IsIndeterminate = value == 0 || value == Download.CheckingCache;
            if (!Progress.IsIndeterminate) Progress.Value = Math.Abs(value);
            bool canCancel = value < 0 && download != null;
            Cancel.Visibility = canCancel ? Visibility.Visible : Visibility.Collapsed;
            Dismiss.Visibility = canCancel ? Visibility.Collapsed : Visibility.Visible;
            Cancel.IsEnabled = canCancel && !download.IsCancellationRequested;
            if (download != null)
                Hint.Text = canCancel ? "点“取消下载”后，请等工具提示是否已保存进度再关闭" : "操作完成前，请勿启动游戏或改动游戏文件";
        });
    }

    private async Task CheckAsync(string folder, Mode? keep = null)
    {
        if (busy || showingDialog) return;
        current = null;
        failure = "";
        hasError = false;
        SetBusy(true);
        Details.Visibility = Visibility.Collapsed;
        StatusLine("正在检查游戏文件…", "\uE895", "TextFillColorSecondaryBrush");
        Hint.Text = "检查期间不会修改游戏文件";
        ProgressLabel.Text = "正在检查游戏目录…";
        try
        {
            string raw = (folder ?? "").Trim().Trim('"');
            SetLocation(raw);
            if (String.IsNullOrWhiteSpace(raw) || !Path.IsPathFullyQualified(raw))
                throw new IOException("请输入完整路径，或点“浏览…”选择含 LITBUS_WIN32.exe 的文件夹。");
            string path = Path.GetFullPath(raw);
            SetLocation(path);
            var report = Reporter();
            current = await Task.Run(() =>
            {
                var op = new Operations(path, report);
                op.CheckUndo();
                return op;
            });
            var selected = keep ?? (current.State.Kind == Kind.Steam ? Mode.Jack :
                current.State.Fixed && current.History.Top != null ? current.History.Top.Mode : Mode.Font);
            (selected == Mode.Jack ? Jack : selected == Mode.Full ? Full : FontOnly).IsChecked = true;
        }
        catch (Exception ex) { ReportFailure(ex); }
        finally { SetBusy(false); RevealFolder(); }
    }

    private async Task<bool> Dialog(string title, string text, string primary = null, DataTemplate titleTemplate = null)
    {
        if (showingDialog) return false;
        showingDialog = true;
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = Root.XamlRoot,
                RequestedTheme = Root.ActualTheme,
                Title = title,
                TitleTemplate = titleTemplate,
                Content = new ScrollViewer
                {
                    MaxHeight = Math.Max(120, Root.ActualHeight - 220),
                    Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true }
                },
                CloseButtonText = primary == null ? "关闭" : "取消",
                DefaultButton = ContentDialogButton.Close
            };
            if (primary != null) dialog.PrimaryButtonText = primary;
            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }
        finally { showingDialog = false; }
    }

    private async void About_Click(object sender, RoutedEventArgs e)
    {
        await Dialog("LBEE FontFix",
            "适用于 Steam 版《Little Busters! English Edition》。\n\n" +
            "可安装 Jack-Myth 2026.10.1 独立汉化或 Oya4me v1.7.6 补全包。\n已安装其中一版时，可离线修正排版。\n\n" +
            "Jack-Myth 2026.12.19 已修正排版，无需使用本工具。\n\n" +
            "游戏版权归 Key / VISUAL ARTS 所有。",
            titleTemplate: (DataTemplate)Root.Resources["AboutTitle"]);
    }

    private async void Details_Click(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        string text = FolderText + "\n\n";
        if (current == null) text += failure;
        else
        {
            text += StateText(current.State) + "\n\n";
            if (Selection != Mode.Font && Apply.IsEnabled)
            {
                try { text += Download.SpaceInfo(Selection, Download.HasLocalPackage(Selection)) + "\n\n"; }
                catch (Exception ex) { text += "无法检查安装包。" + ex.Message + "\n\n"; }
            }
            var history = current.History;
            text += history.Top == null ? "本工具在这个游戏目录下没有可撤销的操作。" :
                "上一次操作是“" + RouteNames[(int)history.Top.Mode] + "”。\n游戏文件备份目录（不含存档）\n" + history.Root;
            if (history.Top?.Bundled == true) text += "\n\n要保留汉化，请选“仅修正排版”，再点“仅撤销排版”。";
            if (history.PreviousError != null) text += "\n\n之前的备份有问题，暂时无法撤销整次安装。\n" + history.PreviousError;
            if (current.Warning != null) text += "\n\n" + current.Warning;
        }
        await Dialog("检查结果", text);
    }

    private async void Apply_Click(object sender, RoutedEventArgs e) => await Change(false);
    private async void Undo_Click(object sender, RoutedEventArgs e) => await Change(true);
    private void Dismiss_Click(object sender, RoutedEventArgs e) { if (!busy && !showingDialog) Close(); }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (download == null || !Cancel.IsEnabled) return;
        Cancel.IsEnabled = false;
        download.Cancel();
    }

    private static string Describe(Mode mode, bool undo, bool local)
    {
        if (mode == Mode.Font)
            return (undo ? "将恢复修正前的中文字库，保留当前汉化。" :
                "将先备份中文字库，再调整对白中部分汉字的上下位置。") +
                "\n此操作不会更换剧情脚本，也不会改动存档文件。\n\n请先退出游戏。";
        if (undo)
            return "将恢复安装前的游戏文件（包括剧情脚本），并移除本次安装新增的文件。" +
                "\n\n用当前汉化版本新建或覆盖的存档，撤销后可能无法读取。" +
                "\n请先退出游戏并自行备份存档。撤销无法找回已被覆盖的存档。";
        string package = mode == Mode.Jack ?
            "将安装 Jack-Myth 2026.10.1 旧版汉化并修正排版。" :
            "将安装 Oya4me v1.7.6 补全包并修正排版。";
        string steps = mode == Mode.Jack ?
            "\n\n请按 Jack-Myth 窗口的提示按键。\n如果弹窗要求另选游戏目录，请取消安装。" : "";
        return package + "\n\n安装会更换剧情脚本，旧存档可能无法读取。\n请先退出游戏并自行备份存档。安装后建议开新档。" +
            "\n\n" + Download.SpaceInfo(mode, local) + steps;
    }

    private async Task Change(bool undo)
    {
        if (busy || showingDialog || current == null || !(undo ? Undo : Apply).IsEnabled) return;
        var prior = current;
        var mode = Selection;
        string label = (undo ? Restores : Actions)[(int)mode];
        bool needsPackage = !undo && mode != Mode.Font;
        bool local;
        try { local = needsPackage && Download.HasLocalPackage(mode); }
        catch (Exception ex) { await Dialog("无法检查安装包", ex.Message); return; }
        if (!await Dialog(label + "？", prior.Game + "\n\n" + Describe(mode, undo, local), label)) return;
        if (current != prior || mode != Selection || FolderText != prior.Game) return;

        SetBusy(true);
        ProgressLabel.Text = "正在重新核对文件…";
        string title, result, warning = null;
        try
        {
            using var tokenSource = new CancellationTokenSource();
            download = tokenSource;
            var report = Reporter();
            result = await Task.Run(() =>
            {
                var op = new Operations(prior.Game, report);
                if (op.Identity != prior.Identity) throw new IOException("游戏文件已变化。请按 F5 重新检查，再选择操作。");
                if (needsPackage && local != Download.HasLocalPackage(mode))
                    throw new IOException("工具旁的安装包有变化。请重新选择操作，核对所需空间。");
                try { op.Execute(mode, undo, tokenSource.Token, Packages.Build); }
                finally { warning = op.Warning; }
                if (undo) return mode == Mode.Font ? "已恢复修正前的中文字库，汉化版本未变。" :
                    "已恢复安装前的游戏文件。工具没有改动存档文件。";
                string next = mode == Mode.Font ? "已修正排版，剧情脚本和存档文件未改动。" :
                    (mode == Mode.Jack ? "进入游戏后请选择英文，游戏会显示简体中文。\n" : "") +
                    "剧情脚本已更换，建议开新档。";
                return next + "\n\n游戏文件备份目录（不含存档）\n" + op.History.Root;
            });
            title = label + "完成";
        }
        catch (Download.Cancelled ex) { title = "下载已取消"; result = ex.Message; }
        catch (OperationCanceledException) { title = "已取消"; result = "请确认游戏目录后再试。"; }
        catch (Exception ex) { title = "操作未完成"; result = ex.Message; }
        finally { download = null; }
        if (warning != null) result += "\n\n注意\n" + warning;
        try { await Dialog(title, result); }
        finally { SetBusy(false); }
        await CheckAsync(prior.Game, mode);
    }
}
