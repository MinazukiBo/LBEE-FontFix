// Only compiled in the disposable test application built by test_layout.py.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace LBEE.Desktop;

public sealed partial class MainWindow
{
    static FrameworkElement FindMark(DependencyObject parent)
    {
        for (int i=0; i<VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is FrameworkElement element && element.Name=="OuterEllipse") return element;
            var result = FindMark(child);
            if (result != null) return result;
        }
        return null;
    }

    static double Center(FrameworkElement target, RadioButton row) =>
        target.TransformToVisual(row).TransformPoint(new Windows.Foundation.Point(0, target.ActualHeight/2)).Y;

    async Task<bool> CheckLayoutAsync()
    {
        var result = Path.Combine(AppContext.BaseDirectory, "layout.txt");
        var lines = new List<string>();
        try
        {
            var rows = new[]{ Jack, Full, FontOnly };
            foreach (var entry in new[] { (Jack, Mode.Jack, "2026.10.1"), (Full, Mode.Full, "v1.7.6") })
            {
                var note = (TextBlock)((Grid)entry.Item1.Content).Children[2];
                string help = Microsoft.UI.Xaml.Automation.AutomationProperties.GetHelpText(entry.Item1);
                if (!note.Text.Contains(entry.Item3) || !help.Contains(entry.Item3) ||
                    !Describe(entry.Item2, false, false).Contains(entry.Item3) ||
                    !Describe(entry.Item2, false, true).Contains(entry.Item3))
                    throw new Exception("Missing upstream version for "+entry.Item2);
            }
            lines.Add("OK version labels, accessible help and both installation prompts");
            foreach (bool undo in new[]{false, true})
            {
                var font = Describe(Mode.Font, undo, false);
                if (!font.Contains("不会更换剧情脚本") || !font.Contains("不会改动存档文件") ||
                    font.Contains("开新档") || font.Contains("继续使用原存档"))
                    throw new Exception("Font-only message must describe the scope, not promise save compatibility");
                foreach (var mode in new[]{Mode.Jack, Mode.Full})
                foreach (bool local in new[]{false, true})
                {
                    var prompt = Describe(mode, undo, local);
                    if (!prompt.Contains("剧情脚本") || !prompt.Contains("备份存档") ||
                        !prompt.Contains("可能无法读取") ||
                        !prompt.Contains(undo ? "新建或覆盖" : "开新档"))
                        throw new Exception("Missing save warning for "+mode+" undo="+undo);
                }
            }
            foreach (var row in rows)
            {
                var help = Microsoft.UI.Xaml.Automation.AutomationProperties.GetHelpText(row);
                var note = (TextBlock)((Grid)row.Content).Children[2];
                if (note.Text.EndsWith("。") || help.EndsWith("。"))
                    throw new Exception("Trailing full stop in a short option for "+row.Name);
                if (!help.Contains(row == FontOnly ? "不修改存档文件" : "备份存档"))
                    throw new Exception("Missing accessible save guidance for "+row.Name);
            }
            lines.Add("OK save wording for font, install, undo and accessible help");
            foreach (var theme in new[]{ElementTheme.Light, ElementTheme.Dark})
            {
                Root.RequestedTheme = theme;
                await Task.Delay(225);
                if (AppMark.Source is not BitmapImage icon || icon.PixelWidth == 0 ||
                    AppMark.ActualWidth < 1 || AppMark.ActualHeight != AppMark.ActualWidth ||
                    TopBar.IconSource is not BitmapIconSource small || small.ShowAsMonochrome ||
                    !File.Exists(Path.Combine(AppContext.BaseDirectory,"Assets","FontFix.ico")))
                    throw new Exception("Window icon or header artwork is missing");
                lines.Add($"OK {theme} header artwork, title bar and window icon");
                foreach (var chosen in rows)
                {
                    chosen.IsChecked = true;
                    var first = new Dictionary<RadioButton, (double mark, double text, double height)>();
                    foreach (bool wrap in new[]{false, true})
                    {
                        foreach (var row in rows)
                        {
                            var description = (TextBlock)((Grid)row.Content).Children[2];
                            description.MaxWidth = wrap ? 102 : double.PositiveInfinity;
                        }
                        await Task.Delay(225);
                        Routes.UpdateLayout();
                        foreach (var row in rows)
                        {
                            var mark = FindMark(row) ?? throw new Exception("Missing radio indicator");
                            var label = (Grid)row.Content;
                            var title = (TextBlock)label.Children[0];
                            var amount = (TextBlock)label.Children[1];
                            var note = (TextBlock)label.Children[2];
                            double y = Center(mark,row), t = Center(title,row), s = Center(amount,row);
                            if (mark.ActualHeight<1 || title.ActualHeight<1 || Math.Abs(y-t)>2 ||
                                Math.Abs(y-s)>1 || Center(note,row)<=t+title.ActualHeight/2)
                                throw new Exception($"Misaligned {row.Name} mark {y} title {t} size {s}");
                            if (!wrap) first[row] = (y,t,note.ActualHeight);
                            else if (Math.Abs(y-first[row].mark)>0.1 || Math.Abs(t-first[row].text)>0.1 ||
                                     note.ActualHeight<=first[row].height)
                                throw new Exception("Description wrapping changed the first line of "+row.Name);
                        }
                    }
                    lines.Add($"OK {theme} {chosen.Name} selected, all three first lines stable after wrapping");
                }
            }
            foreach (var mode in new[]{Mode.Jack, Mode.Full})
                foreach (bool local in new[]{false,true})
                {
                    string text = Describe(mode, false, local);
                    long gib = Download.RequiredBytes(mode, local)/1073741824L;
                    if (!text.Contains("补丁约 ") || !text.Contains("游戏本体文件") ||
                        !text.Contains("\n请在游戏所在盘另留至少 "+gib+" GiB 可用空间。") ||
                        text.Split(" GiB").Length!=2 || Describe(mode,true,local).Contains(" GiB"))
                        throw new Exception("Space description "+text);
                }
            if (Describe(Mode.Font,false,false).Contains(" GiB"))
                throw new Exception("Offline font correction must not report package space");
            lines.Add("PASS WinUI layout and conditional disk-space text");
        }
        catch (Exception ex) { lines.Add("FAIL "+ex); }
        finally { File.WriteAllLines(result, lines); Close(); }
        return true;
    }
}
