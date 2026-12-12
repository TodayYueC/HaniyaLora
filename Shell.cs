global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Input;
global using System.IO;
global using System.Diagnostics;
global using System.Text.RegularExpressions;
global using Microsoft.Win32;
using System.Windows.Shell;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Runtime.InteropServices;
namespace Studio;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, a) => { MessageBox.Show(a.Exception.Message, "HaniyaLora"); a.Handled = true; };
        try
        {
            var saved = Settings.Read(); Palette.Apply(saved.Theme, saved.Night); var w = new Shell(); MainWindow = w; w.Show();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "HaniyaLora"); Shutdown(); }
    }
}
partial class Shell : Window
{
    const string White = "EEF1FA", Muted = "A1ABC3", Lilac = "B8AEFF", Green = "65DBB9", PanelBg = "191E2B", Line = "2A3142", Back = "10131D", Clear = "00000000";
    static SolidColorBrush B(string s) => Palette.Brush(s);
    static T Gap<T>(T e, double l = 0, double t = 0, double r = 0, double b = 0) where T : FrameworkElement { e.Margin = new(l, t, r, b); return e; }
    static TextBlock Txt(string s, double size = 14, string color = White, bool bold = false) => new()
    {
        Text = s,
        FontSize = size,
        Foreground = B(color),
        FontWeight = FontWeight.FromOpenTypeWeight(bold ? 520 : 330),
        TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center
    };
    static Image I(string s, double size = 18, string color = Muted) => Art.Icon(s, size, color);
    static TextBlock Note(string s) { var n = Txt(s, 13, Muted); n.TextWrapping = TextWrapping.Wrap; n.LineHeight = 22; return n; }
    static StackPanel Stack(Orientation o, params UIElement[] children)
    {
        var p = new StackPanel { Orientation = o }; foreach (var e in children) p.Children.Add(e); return p;
    }
    static StackPanel H(params UIElement[] e) => Stack(Orientation.Horizontal, e);
    static StackPanel V(params UIElement[] e) => Stack(Orientation.Vertical, e);
    static DockPanel Dock(UIElement fill, UIElement? top = null, UIElement? bottom = null, UIElement? left = null, UIElement? right = null)
    {
        var d = new DockPanel();
        void Put(UIElement? e, System.Windows.Controls.Dock side) { if (e != null) { DockPanel.SetDock(e, side); d.Children.Add(e); } }
        Put(top, System.Windows.Controls.Dock.Top); Put(bottom, System.Windows.Controls.Dock.Bottom);
        Put(left, System.Windows.Controls.Dock.Left); Put(right, System.Windows.Controls.Dock.Right); d.Children.Add(fill); return d;
    }
    static Border Box(UIElement? e = null, string bg = PanelBg, double pad = 18, double radius = 26, string border = Line) => new Ceramic()
    {
        Mode = radius == 0 ? "Flat" : bg == PanelBg ? "Raised" : "Thin",
        Child = e,
        Padding = new(pad),
        CornerRadius = new(radius)
    };
    static Border Badge(string s, string color = Lilac, string bg = "302D50") => new Ceramic { Mode = "Inset", Child = Txt(s, 12, color, true), Padding = new(12, 6, 12, 6), CornerRadius = new(20), VerticalAlignment = VerticalAlignment.Center };
    static TextBox Input(string value = "", string hint = "")
    {
        var t = new TextBox { Text = value, ToolTip = hint == "" ? null : hint };
        if (hint != "") System.Windows.Automation.AutomationProperties.SetName(t, hint);
        return t;
    }
    static ScrollViewer Scroll(UIElement child) => new() { Content = child, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    Button Btn(string text, string icon, Action act, int kind = 0, string tip = "")
    {
        string fg = kind switch { 1 => "onPrimary", 2 => Muted, 3 => Lilac, _ => White };
        var row = H();
        if (icon != "") row.Children.Add(Gap(I(icon, 20, kind == 0 ? Lilac : fg), 0, 0, text == "" ? 0 : 8));
        if (text != "") { var label = Txt(text, 14, fg, kind == 1); if (kind != 1) label.FontWeight = FontWeight.FromOpenTypeWeight(380); row.Children.Add(label); }
        var b = new Button { Content = row, ToolTip = tip == "" ? null : tip, HorizontalContentAlignment = HorizontalAlignment.Center };
        b.Tag = kind switch { 1 => "Primary", 2 => "Flat", 3 => "Selected", _ => "Thin" };
        if (text == "") b.Width = 44;
        Feedback.SetCurve(b, new(text == "" || kind != 2 ? 22 : 14));
        b.RenderTransformOrigin = new(.5, .5); var scale = new ScaleTransform(); b.RenderTransform = scale;
        void Zoom(double value, int ms)
        {
            if (!SystemParameters.ClientAreaAnimation) return;
            var transition = new System.Windows.Media.Animation.DoubleAnimation(value, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut } };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, transition); scale.BeginAnimation(ScaleTransform.ScaleYProperty, transition);
        }
        b.PreviewMouseLeftButtonDown += (_, _) => Zoom(.98, 140);
        b.PreviewMouseLeftButtonUp += (_, _) => Zoom(1, 220);
        b.MouseLeave += (_, _) => Zoom(1, 220);
        if (kind == 2 || text == "") b.Padding = new Thickness(text == "" ? 0 : 10, 0, text == "" ? 0 : 10, 0);
        System.Windows.Automation.AutomationProperties.SetName(b, text == "" ? tip : text);
        b.Click += (_, _) => { try { act(); } catch (Exception ex) { Error(ex); } };
        return b;
    }
    static StackPanel Actions(params FrameworkElement[] buttons)
    {
        var h = H(); foreach (var b in buttons) { if (h.Children.Count > 0) Gap(b, 13); h.Children.Add(b); }
        return h;
    }
    static Border Rule()
    {
        return new Border { Tag = "Divider", Height = 2, Background = new LinearGradientBrush(Palette.Current.Shadow, Palette.Current.Hi, 90), Opacity = .46 };
    }
    static TextBox Output(string value) => new()
    {
        Text = value,
        IsReadOnly = true,
        TextWrapping = TextWrapping.Wrap,
        FontSize = 13,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        VerticalContentAlignment = VerticalAlignment.Top,
        Padding = new(16)
    };
    static void Launch(string name) => Process.Start(new ProcessStartInfo(name) { UseShellExecute = true });
    static void Reveal(string path)
    {
        var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"..\explorer.exe")) { UseShellExecute = false };
        psi.ArgumentList.Add(path); Process.Start(psi);
    }
    readonly Settings prefs = Settings.Read();
    List<Project> projects = [];
    Project? current;
    Project P => current ?? throw new Exception("请先选择项目。");
    readonly Border rail;
    readonly ContentControl main = new(), side = new();
    readonly TextBlock crumb = Txt("项目库", 13, Muted), status = Txt("就绪", 12.5, Muted);
    readonly List<string> entries = [];
    string page = "项目库", version = "检测中";
    bool busy;
    CancellationTokenSource? cancellation;
    readonly Button cancel;
    readonly ProgressBar progress = new() { Width = 72, Height = 3, Foreground = B(Lilac), Background = B(Line), BorderThickness = new(0), Visibility = Visibility.Collapsed };
    readonly Dictionary<string, string> drafts = [];
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int val, int size);
    static void Dark(Window win)
    {
        win.SourceInitialized += (_, _) => { int dark = Palette.Current.Dark ? 1 : 0; DwmSetWindowAttribute(new WindowInteropHelper(win).Handle, 20, ref dark, 4); };
    }
    public Shell()
    {
        Title = "HaniyaLora"; FontFamily = (FontFamily)FindResource("MiSans"); FontWeight = FontWeight.FromOpenTypeWeight(330); FontSize = 14;
        PreviewMouseDown += (_, _) => Feedback.SetKeyboard(this, false);
        PreviewKeyDown += (_, e) => { if (e.Key is Key.Tab or Key.Left or Key.Right or Key.Down or Key.Up) Feedback.SetKeyboard(this, true); };
        Width = Math.Min(1250, SystemParameters.WorkArea.Width * .94); Height = Math.Min(818, SystemParameters.WorkArea.Height * .94);
        MinWidth = 960; MinHeight = 620; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = B(Back); Foreground = B(White); UseLayoutRounding = true; Dark(this);
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 56, ResizeBorderThickness = new(6), GlassFrameThickness = new(0), UseAeroCaptionButtons = false });
        var brand = H(Gap(Art.Mark(false, 34), 24, 0, 11), Txt("HaniyaLora", 19, White, true)); brand.Width = 205;
        var buttons = H();
        foreach (var b in new[]{Btn("","\uE921",()=>WindowState=WindowState.Minimized,2,"最小化"),
            Btn("","\uE922",()=>WindowState=WindowState==WindowState.Normal?WindowState.Maximized:WindowState.Normal,2,"最大化 / 还原"),
            Btn("","\uE8BB",Close,2,"关闭")}) { b.Width = 42; Feedback.SetCurve(b, new(14)); buttons.Children.Add(b); }
        WindowChrome.SetIsHitTestVisibleInChrome(buttons, true);
        var appearance = Btn("", "palette", Themes, 2, "切换主题");
        var toggle = Btn("", Palette.Current.Dark ? "sun" : "moon", ToggleDark, 2, "切换明暗模式");
        var themeBar = H(appearance, toggle, Gap(buttons, 18, 0, 10)); WindowChrome.SetIsHitTestVisibleInChrome(themeBar, true);
        var titleBar = Dock(crumb, left: brand, right: themeBar); titleBar.Height = 64;
        rail = Box(side, PanelBg, 12, 32); rail.Width = 182; rail.Margin = new(22, 7, 0, 8);
        cancel = Btn("停止", "", () => cancellation?.Cancel(), 2); cancel.Visibility = Visibility.Collapsed; cancel.Height = 26; Feedback.SetCurve(cancel, new(12));
        var foot = Dock(status, left: H(Gap(I("\uE756", 15, Muted), 28, 0, 10), Gap(progress, 0, 0, 10)), right: H(cancel, Gap(Txt("F5   刷新      Ctrl + P   切换项目      Ctrl + O   添加项目", 12, Muted), 12, 0, 30)));
        foot.Height = 42;
        var host = Dock(Gap(main, 30, 6, 30, 10), titleBar, foot, rail);
        StateChanged += (_, _) => host.Margin = new(WindowState == WindowState.Maximized ? 7 : 0);
        host.Background = B(Back); layers.Children.Add(host); Content = layers;
        Closing += (_, e) => { if (activeSheet != null) { e.Cancel = true; activeSheet.Close(); } };
        Closing += (_, e) => { if (busy) { e.Cancel = true; status.Text = "任务仍在运行，请待操作结束后关闭。"; } };
        KeyDown += (_, e) =>
        {
            if (busy || activeSheet != null) return;
            if (e.Key == Key.P && Keyboard.Modifiers == ModifierKeys.Control) ProjectMenu();
            if (e.Key == Key.F5) { cached.Clear(); if (page == "项目库") Reload(); else Navigate(page); }
            if (e.Key == Key.O && Keyboard.Modifiers == ModifierKeys.Control) Add();
            if (e.Key == Key.Escape && page != "工作区") Navigate(current?.Repo == true ? "工作区" : "项目库");
        };
        AllowDrop = true; Drop += (_, e) =>
        {
            if (!busy && activeSheet == null && e.Data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0)
            {
                var path = paths[0];
                if (Directory.Exists(path) || path.EndsWith(".uproject", StringComparison.OrdinalIgnoreCase)) Choose(Project.Open(path));
            }
        };
        Loaded += async (_, _) =>
        {
            await Do("加载项目库", async token =>
            {
                projects = await Task.Run(prefs.Projects);
                current = projects.Find(p => p.Key == prefs.Active) ?? projects.FirstOrDefault();
                try { version = Installer.Find() is string cli ? await Installer.VersionText(cli, token) : "未安装"; }
                catch { version = "未检测到"; }
            }, false);
            Navigate(!Version.TryParse(version, out _) ? "偏好设置" : current != null ? "工作区" : "项目库");
        };
    }
    void Sidebar()
    {
        rail.Width = 182; var nav = V(); var lower = V();
        void Item(StackPanel stack, string label, string icon)
        {
            var active = page == label;
            var b = Btn(label, icon, () => Navigate(label), active ? 3 : 2);
            b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Height = 44; Feedback.SetCurve(b, new(16)); b.Padding = new(17, 0, 4, 0);
            var h = (StackPanel)b.Content;
            Gap((FrameworkElement)h.Children[0], 0, 0, 13);
            ((TextBlock)h.Children[1]).FontSize = 14;
            stack.Children.Add(Gap(b, 0, 0, 0, 5));
        }
        Item(nav, "项目库", "home"); Item(nav, "工作区", "layout"); Item(nav, "版本历史", "clock"); Item(nav, "分支管理", "branch"); Item(nav, "文件锁", "lock");
        nav.Children.Add(Gap(Rule(), 14, 8, 14, 14));
        Item(nav, "服务器", "db"); Item(nav, "操作日志", "list");
        Item(lower, "偏好设置", "sliders");
        var cli = Btn("", "", () => Navigate("偏好设置"), 2, "检测 Lore 与更新"); cli.Width = double.NaN; Feedback.SetCurve(cli, new(16)); cli.Height = 54;
        cli.Content = H(Art.Mark(true, 22), Gap(Txt(version, 12, Muted), 8));
        lower.Children.Add(cli);
        side.Content = Dock(Scroll(Gap(nav, 0, 8)), bottom: lower);
    }
    void Navigate(string next)
    {
        if (busy) return;
        Palette.Fade(main); page = next; status.Text = "就绪"; crumb.Text = page + (current != null && page != "项目库" ? "     /     " + P.Name : "");
        if (next != "工作区" || current == null) Sidebar();
        if (next == "项目库") { Library(); return; }
        if (next == "偏好设置") { Preferences(); return; }
        if (next == "操作日志") { Logs(); return; }
        if (!File.Exists(Lore.Exe)) { Navigate("偏好设置"); return; }
        if (next == "服务器") { Server(); return; }
        if (current == null) { main.Content = V(Header("选择项目"), Box(V(Note("添加 UE 工程或已有的 Lore 仓库即可开始。"), Gap(Actions(Btn("添加项目", "\uE710", Add, 1)), 0, 20)))); return; }
        if (!P.Repo && next != "工作区") { Navigate("工作区"); return; }
        switch (next)
        {
            case "工作区": Workspace(); break;
            case "版本历史": History(); break;
            case "分支管理": Branches(); break;
            case "文件锁": Locks(); break;
        }
    }
    DockPanel Header(string title, params FrameworkElement[] actions)
    {
        var row = Dock(Txt(title, 25, White, true), right: Actions(actions)); row.MinHeight = 40; return Gap(row, 0, 0, 0, 20);
    }
    void Error(Exception ex)
    {
        status.Text = ex.Message.Split('\n')[0]; Log("失败", ex.Message);
        ShowText("操作未完成", ex.Message);
    }
    void Log(string op, string text)
    {
        var s = Regex.Replace(text, @"(?i)(bearer\s+|token[=: ]+)\S+", "$1***");
        entries.Insert(0, $"{DateTime.Now:HH:mm:ss}    {op}     {current?.Name}\n" + (s.Length > 2400 ? s[..2400] + " …" : s));
        if (entries.Count > 120) entries.RemoveAt(120);
    }
    async Task<bool> Do(string label, Func<CancellationToken, Task> run, bool stop = true)
    {
        if (busy) return false;
        busy = true; main.IsEnabled = side.IsEnabled = false; status.Text = label + " …";
        progress.Visibility = Visibility.Visible; progress.IsIndeterminate = true;
        if (stop) cancel.Visibility = Visibility.Visible;
        using var source = cancellation = new();
        var sw = Stopwatch.StartNew();
        try
        {
            await run(source.Token);
            status.Text = $"{label}  ·  完成     {sw.Elapsed.TotalSeconds:0.00} s";
            return true;
        }
        catch (OperationCanceledException) { status.Text = "已停止，请刷新确认仓库状态。"; return false; }
        catch (Exception ex) { Error(ex); return false; }
        finally
        {
            main.IsEnabled = side.IsEnabled = true; busy = false; cancellation = null;
            cancel.Visibility = progress.Visibility = Visibility.Collapsed; progress.IsIndeterminate = false;
        }
    }
    async void Op(string label, string[] args, bool refresh = true, bool show = false, string? dir = null, bool stop = false)
    {
        var root = dir ?? P.Root; string output = ""; if (refresh) cached.Clear();
        if (await Do(label, async ct => { output = await Lore.Run(root, args, ct); Log(label, output); }, stop))
        {
            if (show) ShowText(label, output);
            if (refresh) Navigate(page);
        }
    }
    void ShowText(string title, string raw)
    {
        var t = Output(raw == "" ? "暂无记录" : raw);
        var copy = Btn("复制内容", "\uE8C8", () => Clipboard.SetText(t.Text));
        var dlg = Modal(title, t, 850, 580, copy); dlg.ShowDialog();
    }
    string? Ask(string title, string description, string confirm, string? initial = null)
    {
        var field = initial == null ? null : Input(initial);
        var box = V(Gap(Note(description), 0, 0, 0, 24));
        if (field != null) box.Children.Add(Gap(field, 0, 0, 0, 20));
        var dlg = Modal(title, box);
        var ok = Btn(confirm, "", () => { if (field != null && string.IsNullOrWhiteSpace(field.Text)) { field.Focus(); return; } dlg.DialogResult = true; }, 1);
        var row = Actions(Btn("取消", "", dlg.Close), ok); row.HorizontalAlignment = HorizontalAlignment.Right; box.Children.Add(row);
        if (field != null) { field.SelectAll(); dlg.Loaded += (_, _) => field.Focus(); dlg.DefaultButton = ok; }
        return dlg.ShowDialog() == true ? field?.Text.Trim() ?? "ok" : null;
    }
    bool Confirm(string title, string info, string ok) => Ask(title, info, ok) != null;
    void Logs()
    {
        var text = Output(string.Join("\n\n", entries));
        main.Content = Dock(text, Header("本次会话日志", Btn("复制", "\uE8C8", () => Clipboard.SetText(text.Text)), Btn("清空", "\uE74D", () => { entries.Clear(); Logs(); })));
    }
}
