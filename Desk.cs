using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace Studio;

partial class Shell
{
    sealed class DeskState
    {
        public string Query = "", Scope = "", Last = "";
        public bool CheckedOnly;
        public HashSet<string> Folders = new(StringComparer.OrdinalIgnoreCase);
    }
    readonly Dictionary<string, DeskState> desks = new(StringComparer.OrdinalIgnoreCase);
    sealed record Node(string Path, bool Folder, int Depth)
    {
        public bool Open { get; init; }
        public Thickness Indent => new(Depth * 13, 0, 0, 0);
        public string Name => System.IO.Path.GetFileName(Path);
        public Image Icon => I(Folder ? Open ? "chevD" : "chevR" : Path.EndsWith(".umap", StringComparison.OrdinalIgnoreCase) ? "image" : Path.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) ? "box" : "note", 16, Folder ? Lilac : Muted);
    }
    static string ShortName(string value, int limit) => value.Length <= limit ? value : value[..(limit - 1)] + "…";

    void Workspace()
    {
        var p = P;
        if (!desks.TryGetValue(p.Root, out var state)) desks[p.Root] = state = new();
        bool managed = p.Repo;
        bool online = managed && p.Remote.Length > 0;
        Button Tool(string label, string icon, Action run, int style = 2, string tip = "")
        {
            var b = Btn(label, icon, run, style, tip);
            b.Height = 36;
            if (label == "") b.Width = 36;
            b.Padding = new(label == "" ? 0 : 10, 0, label == "" ? 0 : 10, 0);
            Feedback.SetCurve(b, new(13));
            return b;
        }
        var changes = new ListBox { SelectionMode = SelectionMode.Extended, ItemTemplate = (DataTemplate)FindResource("Change") };
        var tree = new ListBox { ItemTemplate = (DataTemplate)FindResource("Node") };
        var filter = Input(state.Query, "搜索变更  Ctrl + F"); filter.MinHeight = 36; filter.Width = 174;
        var hint = Gap(Txt("搜索变更   Ctrl + F", 12, Muted), 15); hint.IsHitTestVisible = false;
        var search = new Grid(); search.Children.Add(filter); search.Children.Add(hint);
        var empty = Txt("正在扫描…", 14, Muted); empty.HorizontalAlignment = HorizontalAlignment.Center; empty.IsHitTestVisible = false;
        var area = new Grid(); area.Children.Add(changes); area.Children.Add(empty);
        List<Change> rows = [], visible = [];
        string raw = "";
        PersonalBranch? personal = null;
        var queue = new Queue<(bool add, string[] paths)>();
        bool writing = false;
        int browseId = 0;
        bool rebinding = false;
        var title = Txt("待提交", 17, White, true);
        var rev = Tool("", "branch", () => Navigate("分支管理"), 0, "切换或管理分支");
        rev.Width = double.NaN; rev.Padding = new(12, 0, 12, 0); rev.MaxWidth = 205;
        var project = Tool("", "", ProjectMenu, 0, "切换项目  Ctrl + P");
        project.Width = double.NaN;
        project.Content = Dock(Txt(p.Name, 15, White, true), left: Gap(I("box", 20, Lilac), 0, 0, 9), right: I("chevD", 16));
        project.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        project.Padding = new(12, 0, 12, 0); project.Height = 43;
        var all = Tool("整个项目", "folder", () => { });
        var location = Txt("", 12, Muted);
        var railFooter = H(Tool("", "home", () => Navigate("项目库"), 2, "项目库"),
            Tool("", "db", () => Navigate("服务器"), 2, "服务器"),
            Tool("", "list", () => Navigate("操作日志"), 2, "操作日志"),
            Tool("", "sliders", () => Navigate("偏好设置"), 2, "偏好设置"));
        railFooter.HorizontalAlignment = HorizontalAlignment.Center;
        var fold = Tool("", "shrink", () => { }, 2, "折叠全部");
        rail.Width = 234;
        side.Content = Dock(tree, V(Gap(project, 4, 5, 4, 11), Dock(all, right: fold), Gap(Rule(), 4, 8, 4, 5)),
            V(Gap(Rule(), 4, 8, 4, 8), railFooter));
        var history = Tool("已提交", "clock", () => { });
        var toolbar = new List<FrameworkElement> { Tool("", "refresh", () => Navigate("工作区"), 2, "重新扫描  F5") };
        var upload = Tool("推送", "upload", Push, 0);
        if (online)
        {
            toolbar.Add(Tool("同步", "download", Sync, 0));
            toolbar.Add(upload);
            toolbar.Add(Tool("", "lock", () => Navigate("文件锁"), 2, "文件锁"));
        }
        else if (managed) toolbar.Add(Tool("本地仓库", "db", () => Navigate("服务器"), 2, "本地可提交。UE 联机需关联 Lore 服务器"));
        if (p.Entry != "") toolbar.Add(Tool("启动 UE", "play", () => Launch(p.Entry), 0));
        var header = Dock(managed ? rev : Txt("本地工作区", 21, White, true), right: Actions(toolbar.ToArray()));
        rev.HorizontalAlignment = HorizontalAlignment.Left;
        var included = Tool("", "", () => { }, 2, "只看已勾选的变更");
        included.Width = double.NaN; included.Padding = new(10, 0, 10, 0);
        var clear = Tool("", "close", () => { }, 2, "清除筛选并显示整个项目");
        var more = Tool("", "info", () => ShowText("完整状态", raw), 2, "完整状态");
        var bar = Dock(H(title, Gap(included, 10), Gap(history, 6)), right: H(search, clear, more));
        var add = Tool("加入所选", "plus", () => { });
        var remove = Tool("移出所选", "minus", () => { });
        var select = Tool("全选", "check", () => { }, 2, "勾选当前列表中的全部变更  Ctrl + A");
        var master = Tool("", "", () => { }, 2, "全选当前列表");
        master.Width = 30; master.Height = 29; master.HorizontalAlignment = HorizontalAlignment.Left;
        Feedback.SetCurve(master, new(6));
        var box = new Border { Width = 17, Height = 17, CornerRadius = new(5), BorderThickness = new(1.4) };
        master.Content = box;
        var selectedCount = Txt("", 12, Muted);
        var selectionTools = H(add, remove);
        var submit = Tool("提交…", "send", () => { }, 1); submit.IsEnabled = false;
        var ops = Dock(H(select, Gap(selectedCount, 9), Gap(selectionTools, 10)), right: submit);
        var diff = Tool("Diff", "code", () => { }, 0, "查看当前工作文件与本地版本的差异  Ctrl + D");
        var columns = Dock(location, right: H(diff, Gap(Tool("忽略规则", "sliders", Ignore), 10)));
        var labels = new Grid { Height = 32, Margin = new(11, 0, 11, 0) };
        foreach (var w in new[] { 36, 58, 0, 58 }) labels.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
        var names = new[] { "勾选", "操作", "文件与路径", "类型" };
        labels.Children.Add(master);
        for (int i = 1; i < names.Length; i++)
        {
            var label = Txt(names[i], 12, Muted);
            if (i == 3) label.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(label, i); labels.Children.Add(label);
        }
        var backed = Tool("查看已备份文件", "folder", () => { if (personal != null) ShowPersonal(p, personal); }, 0);
        var what = Note("");
        var banner = Gap(Dock(what, right: Gap(backed, 12)), 0, 0, 0, 12);
        banner.Visibility = Visibility.Collapsed;
        var upper = Dock(area, V(banner, bar, Gap(columns, 0, 7, 0, 7), Rule(), labels), V(Gap(Rule(), 0, 6, 0, 12), ops));
        var board = Box(managed ? upper : Dock(V(Gap(Note("双击左侧文件查看内容或属性，右键可定位和复制路径。"), 6, 18)), SetupPanel()), PanelBg, 18, 23);
        var pages = new ContentControl { Content = board }; var lastPalette = Palette.Current;
        var view = Dock(pages, Gap(header, 0, 0, 0, 16));
        main.Content = view;
        void Pending()
        {
            if (pages.Content == board) return;
            if (lastPalette != Palette.Current) { Navigate("工作区"); return; }
            pages.Content = board;
            crumb.Text = "工作区     /     " + p.Name;
            Motion.Enter(pages); Refresh(false);
        }
        history.Click += (_, _) =>
        {
            lastPalette = Palette.Current;
            crumb.Text = "已提交     /     " + p.Name;
            HistoryPanel(pages, Pending); Motion.Enter(pages);
        };
        all.Click += (_, _) => Scope("");
        fold.Click += (_, _) => { state.Folders.Clear(); Scope(""); Browse(); };
        included.Click += (_, _) => { state.CheckedOnly = !state.CheckedOnly; Filter(); };
        clear.Click += (_, _) => { filter.Clear(); state.CheckedOnly = false; Scope(""); };
        master.Click += (_, _) => CheckAll();
        select.Click += (_, _) => CheckAll();
        add.Click += (_, _) => Stage(true, Selected());
        remove.Click += (_, _) => Stage(false, Selected());
        submit.Click += (_, _) => Submit();
        bool Active() => ReferenceEquals(main.Content, view) && current == p;
        view.Unloaded += (_, _) => { browseId++; };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        timer.Tick += (_, _) => { timer.Stop(); if (Active() && !writing) Filter(); };
        filter.TextChanged += (_, _) => { state.Query = filter.Text; timer.Stop(); timer.Start(); };
        view.PreviewKeyDown += (_, e) =>
        {
            if (busy || activeSheet != null) return;
            if (pages.Content != board) { if (e.Key == Key.Escape) { e.Handled = true; Pending(); } return; }
            if (!managed) return;
            if (e.Key == Key.A && Keyboard.FocusedElement is not TextBox && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                e.Handled = true;
                CheckAll((Keyboard.Modifiers & ModifierKeys.Shift) == 0);
                return;
            }
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { filter.Focus(); filter.SelectAll(); e.Handled = true; }
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control && submit.IsEnabled) { e.Handled = true; Submit(); }
            if (e.Key == Key.Escape) { e.Handled = true; clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        };
        bool ValidFile(Change row) => !row.Target.EndsWith('/');
        void OpenSelected()
        {
            if (!busy && changes.SelectedItems.Count == 1 && changes.SelectedItem is Change row && ValidFile(row))
                OpenDiff(p, row.Target, row);
        }
        diff.Click += (_, _) => OpenSelected();
        tree.SelectionChanged += (_, _) =>
        {
            if (rebinding || tree.SelectedItem is not Node node) return;
            if (pages.Content != board) Pending();
            if (node.Folder) { Scope(node.Path); return; }
            var match = rows.FirstOrDefault(x => x.Target.Equals(node.Path, StringComparison.OrdinalIgnoreCase));
            if (match != null)
            {
                if (!visible.Contains(match)) { state.CheckedOnly = false; filter.Clear(); Scope(""); }
                changes.SelectedItem = match; changes.ScrollIntoView(match);
            }
            else changes.UnselectAll();
        };
        tree.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(tree, e.OriginalSource as DependencyObject) is not ListBoxItem { Content: Node node }) return;
            if (node.Folder)
            {
                e.Handled = true;
                if (e.ClickCount == 1) { tree.Focus(); Toggle(node); }
            }
            else if (e.ClickCount == 2)
            {
                e.Handled = true;
                var match = rows.FirstOrDefault(x => x.Target.Equals(node.Path, StringComparison.OrdinalIgnoreCase));
                OpenDiff(p, node.Path, match);
            }
        };
        tree.PreviewKeyDown += (_, e) =>
        {
            if (tree.SelectedItem is not Node node) return;
            if (!node.Folder && e.Key == Key.Enter)
            { e.Handled = true; OpenDiff(p, node.Path, rows.FirstOrDefault(x => x.Target == node.Path)); return; }
            if (node.Folder && (e.Key == Key.Enter || e.Key == Key.Right && !node.Open || e.Key == Key.Left && node.Open))
            { e.Handled = true; Toggle(node); }
        };
        tree.PreviewMouseRightButtonDown += (_, e) => e.Handled = true;
        tree.PreviewMouseRightButtonUp += (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(tree, e.OriginalSource as DependencyObject) is ListBoxItem { Content: Node node })
            { e.Handled = true; FileActions(node.Path); }
        };
        changes.AddHandler(Button.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if (e.OriginalSource is Button { DataContext: Change row } tick)
            { e.Handled = true; Motion.Pop(tick); Stage(!row.Included, [row]); }
        }));
        changes.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.A && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
            { e.Handled = true; CheckAll((Keyboard.Modifiers & ModifierKeys.Shift) == 0); }
            else if (e.Key == Key.Space && changes.SelectedItems.Count > 0)
            { e.Handled = true; var chosen = Selected(); Stage(chosen.Any(x => !x.Included), chosen); }
            else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None) { e.Handled = true; OpenSelected(); }
            else if (e.Key == Key.Apps && changes.SelectedItem is Change item) { e.Handled = true; FileActions(item.Target); }
        };
        changes.SelectionChanged += (_, _) =>
        {
            if (rebinding) return;
            UpdateSelection();
            if (changes.SelectedItem is Change item)
            {
                state.Last = item.Path;
                if (changes.SelectedItems.Count == 1 && changes.ItemContainerGenerator.ContainerFromItem(item) is ListBoxItem row)
                    Motion.Highlight(row);
            }
        };
        changes.PreviewMouseRightButtonDown += (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(changes, e.OriginalSource as DependencyObject) is ListBoxItem { Content: Change row } hit)
            { e.Handled = true; if (!hit.IsSelected) changes.SelectedItem = row; }
        };
        changes.PreviewMouseRightButtonUp += (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(changes, e.OriginalSource as DependencyObject) is ListBoxItem { Content: Change row })
            { e.Handled = true; FileActions(row.Target); }
        };
        changes.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount != 2 || busy || e.OriginalSource is not DependencyObject source) return;
            if (ItemsControl.ContainerFromElement(changes, source) is not ListBoxItem { Content: Change row }) return;
            for (var it = source; it is Visual && it is not ListBoxItem; it = VisualTreeHelper.GetParent(it))
                if (it is Button) { e.Handled = true; return; }
            e.Handled = true;
            if (ValidFile(row)) OpenDiff(p, row.Target, row);
            else Scope(row.Target.TrimEnd('/'));
        };
        view.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.D && Keyboard.Modifiers == ModifierKeys.Control && pages.Content == board)
            { e.Handled = true; OpenSelected(); }
        };
        UpdateSelection(); UpdateTotals(); Browse();
        if (managed) Refresh(true);
        List<Change> Selected() => changes.SelectedItems.Cast<Change>().ToList();
        void UpdateSelection()
        {
            var selected = changes.SelectedItems.Cast<Change>();
            add.IsEnabled = selected.Any(x => !x.Included);
            remove.IsEnabled = selected.Any(x => x.Included);
            diff.IsEnabled = changes.SelectedItems.Count == 1 && changes.SelectedItem is Change ch && ValidFile(ch);
            selectionTools.Visibility = changes.SelectedItems.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            add.Visibility = add.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
            remove.Visibility = remove.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
        }
        void Scope(string path)
        {
            Pending(); state.Scope = path; state.Last = "";
            if (path == "") tree.SelectedItem = null;
            if (managed) { Filter(); Motion.Enter(area, 5); }
        }
        void Toggle(Node n)
        {
            if (!state.Folders.Remove(n.Path)) state.Folders.Add(n.Path);
            Scope(n.Path); Browse(n.Path);
        }
        async void Browse(string? focus = null)
        {
            int id = ++browseId;
            var expanded = new HashSet<string>(state.Folders, StringComparer.OrdinalIgnoreCase);
            var nodes = new List<Node>();
            void Visit(string folder, int depth)
            {
                var opts = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
                foreach (var item in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", opts)
                    .Where(x => x.Name.ToLowerInvariant() is not (".lore" or ".git" or ".vs" or "intermediate" or "deriveddatacache" or "saved" or "binaries"))
                    .OrderBy(x => x is FileInfo).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                {
                    string rel = p.Relative(item.FullName);
                    bool directory = item is DirectoryInfo;
                    var node = new Node(rel, directory, depth);
                    nodes.Add(node);
                    if (directory && expanded.Contains(rel)) Visit(item.FullName, depth + 1);
                }
            }
            try { await Task.Run(() => Visit(p.Root, 0)); }
            catch (Exception ex) { if (Active()) status.Text = ex.Message; }
            if (id != browseId || !Active()) return;
            rebinding = true;
            tree.ItemsSource = nodes.Select(n => n with { Open = expanded.Contains(n.Path) }).ToList();
            if (focus != null && tree.Items.OfType<Node>().FirstOrDefault(n => n.Path == focus) is Node target)
            { tree.SelectedItem = target; tree.ScrollIntoView(target); }
            rebinding = false;
        }

        void CheckAll(bool? value = null)
        {
            if (visible.Count == 0 || (busy && !writing)) return;
            bool check = value ?? visible.Any(x => !x.Included);
            Motion.Pop(box);
            Stage(check, visible, true);
        }
        void UpdateTotals()
        {
            int n = rows.Count(x => x.Included);
            int checkedCount = visible.Count(x => x.Included);
            bool full = visible.Count != 0 && checkedCount == visible.Count;
            master.IsEnabled = select.IsEnabled = visible.Count > 0;
            var caption = full ? "取消全选" : "全选";
            var description = full ? "移出当前列表的所有勾选项  Ctrl + Shift + A" : "勾选当前列表所有项  Ctrl + A";
            select.Content = H(Gap(I(full ? "minus" : "check", 17, Lilac), 0, 0, 7), Txt(caption, 14, White, true));
            master.ToolTip = select.ToolTip = description;
            System.Windows.Automation.AutomationProperties.SetName(master, caption + "当前列表");
            System.Windows.Automation.AutomationProperties.SetName(select, caption);
            System.Windows.Automation.AutomationProperties.SetItemStatus(master, full ? "已全选" : checkedCount > 0 ? "部分勾选" : "未勾选");
            box.BorderBrush = B(checkedCount > 0 ? Lilac : Muted);
            box.Background = B(checkedCount > 0 ? Lilac : Clear);
            box.Child = checkedCount > 0 ? I(full ? "check" : "minus", 14, Back) : null;
            selectedCount.Text = $"{checkedCount} / {visible.Count}";
            included.Content = Txt("已勾选  " + n, 13, state.CheckedOnly ? Lilac : White, true);
            included.Tag = state.CheckedOnly ? "Selected" : "Flat";
            title.Text = (personal == null ? "待提交  " : "本地改动  ") + rows.Count;
            submit.Content = H(Gap(I("send", 17, "onPrimary"), 0, 0, 7), Txt(personal == null ? $"提交 {n} 项…" : $"存到本地 {n} 项…", 13, "onPrimary", true));
            submit.IsEnabled = n > 0 && !writing;
        }
        void Filter(bool preserve = false)
        {
            var q = state.Query.Trim();
            hint.Visibility = q.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            visible = rows.Where(x => (!state.CheckedOnly || x.Staged)
                && (state.Scope == "" || x.Target.StartsWith(state.Scope + "/", StringComparison.OrdinalIgnoreCase))
                && (q == "" || x.Path.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Type.Contains(q) || x.Kind.Contains(q))).ToList();
            // A Lore directory target is recursive. Exclude parents of filtered-out rows.
            if (visible.Count < rows.Count && visible.Any(x => x.Target.EndsWith('/')))
            {
                var shown = visible.ToHashSet();
                var hiddenParents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var row in rows)
                {
                    if (shown.Contains(row)) continue;
                    var path = row.Target.TrimEnd('/');
                    for (int j = path.LastIndexOf('/'); j > 0; j = path.LastIndexOf('/', j - 1))
                        hiddenParents.Add(path[..(j + 1)]);
                }
                visible.RemoveAll(x => hiddenParents.Contains(x.Target));
            }
            UpdateTotals();
            clear.IsEnabled = state.Scope != "" || q != "" || state.CheckedOnly;
            location.Text = (state.Scope == "" ? "整个项目" : state.Scope) + "   /   " + visible.Count + " 项";
            location.ToolTip = state.Scope;
            empty.Text = rows.Count == 0 ? personal == null ? "本地没有待提交的更改" : "没有新的本地改动。已备份的文件请在上方查看。" : visible.Count == 0 ? "没有匹配项，按 Esc 清除筛选" : "";
            var prior = preserve ? Selected().Select(x => x.Target).ToHashSet(StringComparer.OrdinalIgnoreCase) : null;
            var scroll = Descendant<ScrollViewer>(changes);
            var offset = scroll?.VerticalOffset ?? 0;
            rebinding = true;
            changes.ItemsSource = visible;
            if (prior?.Count > 0)
            {
                var keep = visible.Where(x => prior.Contains(x.Target)).ToList();
                if (keep.Count == visible.Count) changes.SelectAll();
                else foreach (var item in keep) changes.SelectedItems.Add(item);
            }
            if (!preserve) changes.SelectedItem = visible.FirstOrDefault(x => x.Path == state.Last);
            rebinding = false;
            UpdateSelection();
            scroll?.ScrollToVerticalOffset(preserve ? offset : 0);
        }
        async void Refresh(bool scan)
        {
            if (!Active() || busy || !managed) return;

            if (!await Do(scan ? "扫描文件" : "刷新清单", async ct =>
            {
                raw = await Lore.Run(p.Root, scan ? ["--offline", "status", "--scan"] : ["--offline", "status"], ct);
                rows = await Task.Run(() => Change.Parse(raw).OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase).ToList());
                personal = null;
                var currentBranch = Regex.Match(raw, @"(?m)^On branch (.+) revision \d+").Groups[1].Value;
                try { personal = await PersonalBranch.Read(p, currentBranch, ct); }
                catch (Exception ex) when (ex is not OperationCanceledException) { Log("识别个人备份", ex.Message); }
            })) { rows = []; Filter(); empty.Text = "扫描未完成，请按 F5 重试"; return; }
            var m = Regex.Match(raw, @"(?m)^On branch (.+) revision (\d+)");
            var branch = m.Success ? m.Groups[1].Value : "分支";
            banner.Visibility = personal == null ? Visibility.Collapsed : Visibility.Visible;
            what.Text = personal == null ? "" : $"UE 已启用个人分支。要让团队从 {personal.Parent} 获取修改，请在 UE 点击「检入变更」。";
            upload.Content = H(Gap(I("upload", 18, Lilac), 0, 0, 7), Txt(personal == null ? "推送" : "上传备份"));
            upload.ToolTip = personal == null ? "推送当前分支" : "上传个人版本，不会更新 " + personal.Parent;
            System.Windows.Automation.AutomationProperties.SetName(upload, personal == null ? "推送" : "上传备份");
            rev.Content = H(Gap(I("branch", 18, Lilac), 0, 0, 8), Txt((personal == null ? ShortName(branch, 13) : ShortName(personal.Parent, 8) + " 个人备份") + (m.Success ? "   ·   R" + m.Groups[2].Value : ""), 13, White, true), Gap(I("chevD", 15), 7));
            rev.ToolTip = branch + "  ·  管理分支";
            Filter(); Motion.Enter(area, 7);
        }
        void FileActions(string path)
        {
            if (busy) return;
            var buttons = V();
            var file = Path.GetFullPath(path, p.Root);
            var change = rows.FirstOrDefault(x => x.Target == path);
            var folder = path.EndsWith('/') || Directory.Exists(file);
            var menu = new Sheet(this, ShortName(Path.GetFileName(path.TrimEnd('/')), 23), buttons, 308, 0, null, Mouse.GetPosition(layers));
            void Option(string name, string icon, Action run)
            {
                var b = Tool(name, icon, () => { menu.Close(); run(); });
                b.HorizontalContentAlignment = HorizontalAlignment.Left;
                buttons.Children.Add(Gap(b, 0, 2));
            }
            if (!folder) Option(change == null ? "查看文件" : "Diff  ·  查看差异", "code", () => OpenDiff(p, path, change));
            if (change != null)
            {
                var chosen = changes.SelectedItems.Contains(change) ? Selected() : [change];
                if (chosen.Any(x => !x.Included)) Option("加入提交清单", "plus", () => Stage(true, chosen));
                if (chosen.Any(x => x.Included)) Option("移出提交清单", "minus", () => Stage(false, chosen));
            }
            if (managed && !folder)
            {
                Option("文件历史", "clock", () => Op("文件历史", ["file", "history", "--", path, "100"], false, true, stop: true));
                if (online)
                {
                    Option("锁定状态", "info", () => Op("锁定状态", ["lock", "status", "--", path], false, true, stop: true));
                    Option("加锁", "lock", () => { if (Confirm("加锁", path, "加锁")) Op("加锁", ["lock", "acquire", "--", path], false, true); });
                    Option("解锁", "key", () => { if (Confirm("解锁", path, "解锁")) Op("解锁", ["lock", "release", "--", path], false, true); });
                }
            }
            buttons.Children.Add(Gap(Rule(), 4, 5, 4, 5));
            Option("复制相对路径", "copy", () => Clipboard.SetText(path));
            Option("打开所在目录", "folder", () => Reveal(Directory.Exists(file) ? file : Path.GetDirectoryName(file)!));
            menu.ShowDialog();
        }

        async void Stage(bool include, List<Change> selection, bool wholeList = false)
        {
            if (!Active() || busy && !writing) return;
            var items = selection.Where(x => x.Included != include).ToList();
            if (items.Count == 0) return;
            var paths = items.Select(x => x.Target).Distinct().ToArray();
            if (!wholeList && paths.Any(x => x.EndsWith('/')) && !Confirm("包含目录", "目录操作会同时处理未选中的子项。只想提交部分文件时，请单独勾选文件。", "继续")) return;
            if (!Active() || !rows.Contains(items[0])) return;
            queue.Enqueue((include, paths));
            foreach (var item in items) item.SetIncluded(include);
            UpdateSelection();
            UpdateTotals();
            if (writing) return;
            writing = true;
            header.IsEnabled = bar.IsEnabled = columns.IsEnabled = submit.IsEnabled = false;
            bool ok = await Do("更新提交清单", async ct =>
            {
                // Keep row input live. Serialize Lore writes and read back its authoritative state.
                do
                {
                    await Task.Delay(85, ct);
                    while (queue.TryDequeue(out var batch))
                    {
                        var targets = batch.paths.AsEnumerable();
                        while (queue.TryPeek(out var next) && batch.add == next.add)
                            targets = targets.Concat(queue.Dequeue().paths);
                        var unique = targets.Distinct().ToArray();
                        foreach (var path in unique) p.Relative(Path.GetFullPath(path, p.Root));
                        var tmp = Path.GetTempFileName();
                        try
                        {
                            await File.WriteAllLinesAsync(tmp, unique, ct);
                            Log("更新清单", await Lore.Run(p.Root, ["--offline", batch.add ? "stage" : "unstage", "--targets", tmp], ct));
                        }
                        finally { File.Delete(tmp); }
                    }
                    raw = await Lore.Run(p.Root, ["--offline", "status"], ct);
                    var result = await Task.Run(() => Change.Parse(raw).OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase).ToList());
                    if (queue.Count == 0) rows = result;
                } while (queue.Count > 0);
            }, false, true);
            queue.Clear();
            writing = false;
            header.IsEnabled = bar.IsEnabled = columns.IsEnabled = true;
            if (ok) { Filter(true); Motion.Pop((UIElement)included.Content); }
            else Refresh(true);
        }
        async void Submit()
        {
            if (busy || !Active()) return;
            var pending = rows.Where(x => x.Staged).ToList();
            if (pending.Count == 0) return;
            var draft = Input(drafts.GetValueOrDefault(p.Root, ""), "提交说明");
            draft.Height = 78; draft.AcceptsReturn = true; draft.TextWrapping = TextWrapping.Wrap; draft.MaxLength = 4000;
            draft.VerticalContentAlignment = VerticalAlignment.Top; draft.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            var files = new ListBox { ItemsSource = pending.Select(x => x.Type + "    " + x.Path).ToList() };
            var shown = visible.ToHashSet(); int hidden = pending.Count(x => !shown.Contains(x));
            var caption = Note($"{p.Name}   ·   共 {pending.Count} 项" + (hidden == 0 ? "" : $"    包含筛选隐藏的 {hidden} 项") + (personal == null ? "\n只提交已暂存的内容，推送需要单独操作。" : $"\n只保存到本机个人分支。要交给团队，请在 UE 中选择「检入变更」。"));
            var form = V(Gap(caption, 0, 0, 0, 12), Txt("提交说明", 14, White, true), Gap(draft, 0, 8, 0, 14), Gap(Rule(), 0, 0, 0, 6));
            var footer = H(); footer.HorizontalAlignment = HorizontalAlignment.Right;
            var dlg = Modal("核对提交清单", Dock(files, form, Gap(footer, 0, 12)), 640, 550);
            var ok = Btn("本地提交", "check", () => dlg.DialogResult = true, 1);
            ok.IsEnabled = !string.IsNullOrWhiteSpace(draft.Text);
            draft.TextChanged += (_, _) => { drafts[p.Root] = draft.Text; ok.IsEnabled = !string.IsNullOrWhiteSpace(draft.Text); };
            footer.Children.Add(Btn("取消", "", dlg.Close)); footer.Children.Add(Gap(ok, 14));
            dlg.Loaded += (_, _) => draft.Focus();
            draft.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control && ok.IsEnabled) { e.Handled = true; dlg.DialogResult = true; } };
            if (dlg.ShowDialog() != true) return;

            if (await Do("本地提交", async ct =>
            {
                var check = await Lore.Run(p.Root, ["--offline", "status"], ct);
                if (!pending.Select(x => (x.Path, x.Code)).SequenceEqual(Change.Parse(check).Where(x => x.Staged).OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase).Select(x => (x.Path, x.Code))) || !raw.Split('\n').Take(2).SequenceEqual(check.Split('\n').Take(2)))
                    throw new Exception("仓库或提交清单已经变化，请重新核对。");
                Log("提交", await Lore.Run(p.Root, ["--offline", "commit", "--", draft.Text.Trim()], ct));
            }, false))
            { drafts.Remove(p.Root); state.CheckedOnly = false; state.Query = ""; filter.Clear(); state.Scope = ""; cached.Remove(p.Root); }
            Refresh(true);
        }
    }
}
