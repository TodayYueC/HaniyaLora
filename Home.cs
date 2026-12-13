using System.Windows.Interop;
using System.Windows.Controls.Primitives;
namespace Studio;

partial class Shell
{
    record Summary(long[] Sizes, int[] Counts, bool Limited, List<(string path, long size)> Largest);
    readonly Dictionary<string, Task<Summary>> cached = new();
    static string Bytes(long n) => n >= 1073741824 ? $"{n / 1073741824d:F2} GB" : n >= 1048576 ? $"{n / 1048576d:F1} MB" : n >= 1024 ? $"{n / 1024d:F1} KB" : $"{n} B";
    static Ceramic Tile(string glyph, double size = 38) => new() { Mode = "Thin", Child = I(glyph, size * .56, Lilac), CornerRadius = new(size * .32), Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
    static FrameworkElement PanelTitle(string name, string glyph, UIElement? right = null) => Gap(Dock(Txt(name, 16, White, true), left: Gap(Tile(glyph), 0, 0, 14), right: right), 0, 0, 0, 17);
    void Preferences()
    {
        var name = Input(prefs.User, "提交者");
        var toggle = Btn(prefs.Discover ? "已开启" : "已关闭", "", () => { prefs.Discover = !prefs.Discover; prefs.Save(); Reload(); }, 3);
        updateStatus = Note(Installer.Find() ?? "未检测到 Lore。可以在这里下载安装官方稳定版。");
        var update = Btn(Version.TryParse(version, out _) ? "检查更新" : "下载最新版", "download", () => CheckLore(true), 1);
        var row = Actions(Btn("重新检测", "refresh", () => CheckLore(false)), update);
        if (File.Exists(Lore.Managed + ".previous")) row.Children.Add(Gap(Btn("恢复上一版", "clock", Rollback), 12));
        var block = Box(V(Dock(H(Gap(Art.Mark(true, 29), 0, 0, 16), Txt("CLI  " + version, 15, White, true)), right: row), Gap(updateStatus, 0, 16)), PanelBg, 24);
        var theme = Box(V(Txt("外观主题", 17, White, true), Gap(ThemeSelector(), 0, 14)));
        var who = Box(V(Dock(Txt("提交者名称", 15, White, true), right: Actions(name, Btn("保存", "check", () => { if (name.Text.Trim() == "") return; prefs.User = name.Text.Trim(); prefs.Save(); status.Text = "已保存提交者"; }))),
            Gap(Note("仅用于新建离线仓库。远端仓库使用 Lore 登录身份，可在「服务器」中切换。"), 0, 8, 0, 12), Rule(),
            Gap(Dock(Txt("发现 UE 最近项目", 15, White, true), right: Actions(Btn("恢复隐藏的项目", "", () => { prefs.Hidden.Clear(); prefs.Save(); Reload(); }, 2), toggle)), 0, 14)));
        name.Width = 190;
        var body = Gap(V(block, Gap(theme, 0, 22), Gap(who, 0, 22), Gap(Note("HaniyaLora  1.3.2     ·     Release 0.1     ·     Haniya Relief UI     ·     使用 MiSans 字体"), 8, 20)), 18, 15, 18, 22);
        main.Content = Dock(Gap(Scroll(body), -18, 0, -18), Header("偏好设置", Btn("Lore 文档", "note", () => Launch("https://epicgames.github.io/lore/"))));
    }
    void Library()
    {
        var actions = Actions(Btn("", "refresh", () => { cached.Clear(); Reload(); }, 2, "刷新"), Btn("打开目录", "folder", AddRoot), Btn("克隆仓库", "download", Clone), Btn("添加项目", "plus", Add, 1));
        var top = Dock(Txt("项目库", 25, White, true), right: actions);
        if (current == null)
        {
            var blank = V(Art.Mark(false, 76), Gap(Txt("选择 Unreal Engine 项目", 20, White, true), 0, 22, 0, 10), Note("拖入 .uproject 文件，或打开本地仓库。"), Gap(Btn("选择项目", "folder", Add), 0, 22));
            foreach (FrameworkElement e in blank.Children) e.HorizontalAlignment = HorizontalAlignment.Center;
            blank.VerticalAlignment = VerticalAlignment.Center;
            main.Content = Dock(blank, top); return;
        }
        var p = P;
        var title = Txt(p.Name, 26, White, true); title.ToolTip = p.Root;
        var name = Dock(title, right: Gap(Actions(Badge(Engine(p), Muted), Badge(State(p), Muted)), 12));
        var addr = Txt(p.Root, 12.5, Muted); addr.ToolTip = p.Root;
        var proj = V(name, Gap(addr, 0, 10));
        var shortcuts = Actions(Btn(p.Repo ? "查看变更" : "启用版本管理", "branch", () => Navigate("工作区"), 1));
        if (p.Entry != "") shortcuts.Children.Add(Gap(Btn("启动 UE", "play", () => Launch(p.Entry)), 14));
        shortcuts.Children.Add(Gap(Btn("", "folder", () => Reveal(p.Root), 0, "在资源管理器中打开"), 14));
        var more = Btn("切换项目", "chevD", ProjectMenu, 2); more.HorizontalAlignment = HorizontalAlignment.Right;
        var hero = Box(V(Dock(proj, left: Gap(Tile("box", 60), 0, 0, 21)), Gap(Dock(shortcuts, right: more), 0, 24)), PanelBg, 26);
        var breakdown = new ContentControl { Content = Note("正在读取项目文件…") };
        var largest = new ContentControl();
        var left = Box(Dock(breakdown, PanelTitle("项目文件", "chart")), PanelBg, 22);
        var right = Box(Dock(largest, PanelTitle("按大小排列", "list")), PanelBg, 22);
        var grid = new Grid(); grid.ColumnDefinitions.Add(new()); grid.ColumnDefinitions.Add(new()); Grid.SetColumn(right, 1);
        grid.Children.Add(Gap(left, 0, 0, 11)); grid.Children.Add(Gap(right, 11));
        var bottom = Dock(Txt("统计 Content、Source、Config 和 Plugins", 12, Muted), right: Actions(Btn("忽略规则", "code", Ignore, 2), Btn("服务器", "db", () => Navigate("服务器"), 2)));
        var body = Gap(V(hero, Gap(grid, 0, 24), Gap(bottom, 3, 16)), 20, 20, 20, 16);
        main.Content = Dock(Gap(Scroll(body), -20, 2, -20), top);
        Fill();
        async void Fill()
        {
            try
            {
                if (!cached.TryGetValue(p.Root, out var pending)) cached[p.Root] = pending = Task.Run(() => Inventory(p.Root));
                var data = await pending; if (current != p || page != "项目库") return;
                var count = data.Counts.Sum(); var total = data.Sizes.Sum();
                var list = V(Gap(Dock(Txt(Bytes(total), 27, White, true), right: Txt((data.Limited ? "抽样 " : "") + $"{count:N0} 项", 13, Muted)), 0, 0, 0, 15));
                string[] names = ["资产", "关卡", "源码", "配置", "其他"];
                for (int i = 0; i < 5; i++)
                {
                    double f = total > 0 ? data.Sizes[i] / (double)total : 0;
                    var bar = new Grid(); bar.ColumnDefinitions.Add(new() { Width = new(f > 0 ? Math.Max(f, .04) : 0, GridUnitType.Star) });
                    bar.ColumnDefinitions.Add(new() { Width = new(1 - f, GridUnitType.Star) });
                    bar.Children.Add(new Border { CornerRadius = new(6), Tag = "ChartFill", Background = Palette.Current.Glaze, Height = 9 });
                    var track = new Ceramic { Mode = "Inset", CornerRadius = new(6), Height = 10, Child = bar, VerticalAlignment = VerticalAlignment.Center };
                    var size = Txt(Bytes(data.Sizes[i]), 13, White); size.Width = 80; size.TextAlignment = TextAlignment.Right;
                    var label = Txt(names[i], 13, Muted); label.Width = 43;
                    var line = Dock(track, left: label, right: size); line.Height = 36; line.ToolTip = data.Counts[i] + " 个文件";
                    list.Children.Add(line);
                }
                breakdown.Content = list;
                var items = V(); int index = 0;
                foreach (var f in data.Largest.Take(5))
                {
                    if (index++ > 0) items.Children.Add(Rule());
                    var label = Txt(Path.GetFileName(f.path), 13.5, White); label.ToolTip = f.path;
                    string kind = Path.GetExtension(f.path).ToLowerInvariant() switch { ".uasset" => "box", ".umap" => "image", ".ini" => "sliders", _ => "code" };
                    var line = Dock(label, left: Gap(I(kind, 20, Lilac), 0, 0, 12), right: Gap(Txt(Bytes(f.size), 12.5, Muted), 12));
                    line.Height = 46; items.Children.Add(line);
                }
                if (index == 0) items.Children.Add(Note("暂无项目文件"));
                largest.Content = items;
            }
            catch (Exception ex) { breakdown.Content = Note(ex.Message); }
        }
        if (!File.Exists(Lore.Exe)) status.Text = "未找到 Lore，请到偏好设置下载最新版。";
    }
    void ProjectMenu()
    {
        var query = Input("", "搜索项目"); var list = V(); var root = Dock(Scroll(list), V(Gap(query, 0, 0, 0, 16)), Gap(Actions(Btn("添加项目", "plus", () => { }), Btn("打开目录", "folder", () => { })), 0, 14));
        var dlg = Modal("切换项目", root, 700, 500);
        void Refresh()
        {
            list.Children.Clear();
            foreach (var p in projects.Where(x => x.Key.Contains(query.Text, StringComparison.OrdinalIgnoreCase)))
            {
                var open = Btn("打开", "arrow", () => { dlg.Close(); Choose(p); }, 3);
                var hide = Btn("", "trash", () =>
                {
                    dlg.Close(); if (!Confirm("移出项目库", p.Name + " 将保留在磁盘。", "移出")) return;
                    prefs.Paths.Remove(p.Key); prefs.Hidden.Add(p.Key); prefs.Save(); Reload();
                }, 2, "移出列表");
                list.Children.Add(Gap(Dock(V(Txt(p.Name, 16, White, true), Gap(Txt(p.Root, 12, Muted), 0, 6)), right: Actions(open, hide)), 5, 10, 5, 10));
            }
        }
        var controls = (StackPanel)root.Children[1]; ((Button)controls.Children[0]).Click += (_, _) => { dlg.Close(); Add(); }; ((Button)controls.Children[1]).Click += (_, _) => { dlg.Close(); AddRoot(); };
        query.TextChanged += (_, _) => Refresh(); Refresh(); dlg.ShowDialog();
    }
    static Summary Inventory(string root)
    {
        var totals = new long[5]; var counts = new int[5]; var largest = new List<(string path, long size)>();
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        int count = 0;
        foreach (var name in new[] { "Content", "Source", "Config", "Plugins" })
        {
            var folder = new DirectoryInfo(Path.Combine(root, name)); if (!folder.Exists) continue;
            foreach (var f in folder.EnumerateFiles("*", options))
            {
                if (++count > 250000) break;
                try
                {
                    if (f.FullName.Contains(@"\Intermediate\", StringComparison.OrdinalIgnoreCase) || f.FullName.Contains(@"\Binaries\", StringComparison.OrdinalIgnoreCase)) continue;
                    int i = f.Extension.ToLowerInvariant() switch { ".uasset" => 0, ".umap" => 1, ".cpp" or ".h" or ".cs" or ".hpp" => 2, ".ini" or ".json" or ".uplugin" => 3, _ => 4 };
                    long len = f.Length; totals[i] += len; counts[i]++;
                    if (largest.Count < 6 || len > largest[^1].size)
                    {
                        largest.Add((Path.GetRelativePath(root, f.FullName), len)); largest.Sort((a, b) => b.size.CompareTo(a.size));
                        if (largest.Count > 6) largest.RemoveAt(6);
                    }
                }
                catch (IOException) { }
            }
        }
        return new(totals, counts, count > 250000, largest);
    }
}
