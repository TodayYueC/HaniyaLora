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

    sealed record DiffLine(string Symbol, string Code, Brush Tone, Brush Ink);
    static IEnumerable<DiffLine> DiffLines(string diff)
    {
        bool hunk = false;
        foreach (var line in diff.Split('\n').Take(500))
        {
            if (line.StartsWith("@@"))
            {
                hunk = true;
                yield return new("…", line.Trim('@', ' '), B(Clear), B(Muted));
            }
            else if (!hunk && (line.StartsWith("--- ") || line.StartsWith("+++ "))) continue;
            else if (hunk && line.StartsWith('+')) yield return new("+", line[1..], B("addedBg"), B("added"));
            else if (hunk && line.StartsWith('-')) yield return new("−", line[1..], B("removedBg"), B("removed"));
            else if (hunk) yield return new("", line.StartsWith(' ') ? line[1..] : line, B(Clear), B(White));
        }
    }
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
        var preview = Output("");
        preview.MinHeight = 0; preview.Padding = new(10, 5, 10, 5);
        var outputHost = new ContentControl { Content = preview, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        var fileName = Txt("文件预览", 14, White, true);
        var filter = Input(state.Query, "搜索变更  Ctrl + F"); filter.MinHeight = 36; filter.Width = 174;
        var hint = Gap(Txt("搜索变更   Ctrl + F", 12, Muted), 15); hint.IsHitTestVisible = false;
        var search = new Grid(); search.Children.Add(filter); search.Children.Add(hint);
        var empty = Txt("正在扫描…", 14, Muted); empty.HorizontalAlignment = HorizontalAlignment.Center; empty.IsHitTestVisible = false;
        var area = new Grid(); area.Children.Add(changes); area.Children.Add(empty);
        List<Change> rows = [], visible = [];
        string raw = "", previewPath = "";
        CancellationTokenSource? reading = null;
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
        if (online)
        {
            toolbar.Add(Tool("同步", "download", Sync, 0));
            toolbar.Add(Tool("推送", "upload", Push, 0));
            toolbar.Add(Tool("", "lock", () => Navigate("文件锁"), 2, "文件锁"));
        }
        else if (managed) toolbar.Add(Tool("关联远端", "link", () => Navigate("服务器")));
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
        var select = Tool("全选可见", "check", () => { changes.SelectAll(); changes.Focus(); }, 2, "选中当前筛选的所有行  Ctrl + A");
        var submit = Tool("提交…", "send", () => { }, 1); submit.IsEnabled = false;
        var ops = Dock(H(select, add, remove), right: submit);
        var fileHistory = Tool("文件历史", "clock", FileHistory);
        var reveal = Tool("", "folder", RevealFile, 2, "定位文件");
        var expand = Tool("", "expand", () => ShowText(previewPath, preview.Text), 2, "展开预览");
        var lockFile = Tool("加锁", "lock", () => Lock(true));
        var unlock = Tool("解锁", "key", () => Lock(false));
        var detailTools = online ? H(fileHistory, lockFile, unlock, reveal, expand) : H(fileHistory, reveal, expand);
        var previewBox = Dock(outputHost, Gap(Dock(fileName, right: detailTools), 0, 0, 0, 6));
        var columns = Dock(location, right: Tool("忽略规则", "code", Ignore));
        var upper = Dock(area, V(bar, columns, Rule()), V(Gap(Rule(), 0, 5, 0, 8), ops));
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3.5, GridUnitType.Star), MinHeight = 212 });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(14) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star), MinHeight = 104 });
        var split = new GridSplitter
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Background = Brushes.Transparent,
            ResizeDirection = GridResizeDirection.Rows,
            ResizeBehavior = GridResizeBehavior.PreviousAndNext,
            Focusable = false,
            Template = (ControlTemplate)FindResource("Grip")
        };
        grid.Children.Add(upper); grid.Children.Add(split); Grid.SetRow(split, 1);
        grid.Children.Add(previewBox); Grid.SetRow(previewBox, 2);
        if (!managed)
        {
            grid.Children.Remove(upper);
            grid.RowDefinitions[0].Height = GridLength.Auto;
            grid.RowDefinitions[0].MinHeight = 0;
            grid.Children.Remove(split);
            fileHistory.Visibility = Visibility.Collapsed;
            grid.Children.Add(SetupPanel());
        }
        var board = Box(grid, PanelBg, 16, 23);
        var pages = new ContentControl { Content = board }; var lastPalette = Palette.Current;
        var view = Dock(pages, Gap(header, 0, 0, 0, 16));
        main.Content = view;
        void Pending()
        {
            if (pages.Content == board) return;
            if (lastPalette != Palette.Current) { Navigate("工作区"); return; }
            pages.Content = board;
            crumb.Text = "工作区     /     " + p.Name;
            Refresh(false);
        }
        history.Click += (_, _) =>
        {
            lastPalette = Palette.Current; reading?.Cancel();
            crumb.Text = "已提交     /     " + p.Name;
            HistoryPanel(pages, Pending);
        };
        all.Click += (_, _) => Scope("");
        fold.Click += (_, _) => { state.Folders.Clear(); Scope(""); Browse(); };
        included.Click += (_, _) => { state.CheckedOnly = !state.CheckedOnly; Filter(); };
        clear.Click += (_, _) => { filter.Clear(); state.CheckedOnly = false; Scope(""); };
        add.Click += (_, _) => Stage(true, Selected());
        remove.Click += (_, _) => Stage(false, Selected());
        submit.Click += (_, _) => Submit();
        bool Active() => ReferenceEquals(main.Content, view) && current == p;
        view.Unloaded += (_, _) => { reading?.Cancel(); browseId++; };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        timer.Tick += (_, _) => { timer.Stop(); if (Active()) Filter(); };
        filter.TextChanged += (_, _) => { state.Query = filter.Text; timer.Stop(); timer.Start(); };
        view.PreviewKeyDown += (_, e) =>
        {
            if (busy || activeSheet != null) return;
            if (pages.Content != board) { if (e.Key == Key.Escape) { e.Handled = true; Pending(); } return; }
            if (!managed) return;
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { filter.Focus(); filter.SelectAll(); e.Handled = true; }
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control && submit.IsEnabled) { e.Handled = true; Submit(); }
            if (e.Key == Key.Escape) { e.Handled = true; clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        };
        tree.SelectionChanged += (_, _) =>
        {
            if (tree.SelectedItem is Node node)
            {
                if (pages.Content != board) Pending();
                if (node.Folder) Scope(node.Path);
                else
                {
                    var match = rows.FirstOrDefault(x => x.Target.Equals(node.Path, StringComparison.OrdinalIgnoreCase));
                    if (match != null && visible.Contains(match)) { changes.SelectedItem = match; changes.ScrollIntoView(match); }
                    else { changes.UnselectAll(); Inspect(node.Path, match); }
                }
            }
        };
        tree.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(tree, e.OriginalSource as DependencyObject) is ListBoxItem { Content: Node node } && node.Folder)
                Toggle(node);
        };
        tree.PreviewKeyDown += (_, e) =>
        {
            if (tree.SelectedItem is not Node node || !node.Folder) return;
            if (e.Key == Key.Enter || e.Key == Key.Right && !state.Folders.Contains(node.Path) || e.Key == Key.Left && state.Folders.Contains(node.Path))
            { e.Handled = true; Toggle(node); }
        };
        tree.PreviewMouseRightButtonUp += (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(tree, e.OriginalSource as DependencyObject) is ListBoxItem { Content: Node node })
            { e.Handled = true; FileActions(node.Path); }
        };
        changes.AddHandler(Button.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if (e.OriginalSource is Button { DataContext: Change row }) { e.Handled = true; state.Last = row.Path; Stage(!row.Staged, [row]); }
        }));
        changes.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Space && !busy && changes.SelectedItems.Count > 0)
            { e.Handled = true; Stage(Selected().Any(x => !x.Staged), Selected()); }
        };
        changes.SelectionChanged += (_, _) =>
        {
            if (rebinding) return;
            UpdateSelection();
            if (changes.SelectedItem is Change item && changes.SelectedItems.Count == 1)
            { state.Last = item.Path; Inspect(item.Target, item); }
            else Inspect("", null);
        };
        changes.PreviewMouseRightButtonUp += (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(changes, e.OriginalSource as DependencyObject) is ListBoxItem { Content: Change row })
            { e.Handled = true; FileActions(row.Target); }
        };
        changes.MouseDoubleClick += (_, e) =>
        {
            if (changes.SelectedItem is Change row && previewPath == row.Target && expand.IsEnabled)
                ShowText(previewPath, preview.Text);
        };
        SetPreview("", "选择文件查看差异或资产信息");
        UpdateSelection(); Browse();
        if (managed) Refresh(true);
        else if (p.Entry != "") Inspect(p.Relative(p.Entry), null);
        else SetPreview("", "在左侧选择文件查看内容。");

        List<Change> Selected() => changes.SelectedItems.Cast<Change>().ToList();
        void UpdateSelection()
        {
            add.IsEnabled = Selected().Any(x => !x.Staged);
            remove.IsEnabled = Selected().Any(x => x.Staged);
            select.IsEnabled = visible.Count > 0;
        }
        void Scope(string path)
        {
            Pending(); state.Scope = path; state.Last = "";
            if (path == "") tree.SelectedItem = null;
            if (!managed) { SetPreview("", path == "" ? "选择文件查看内容。" : path + "/"); return; }
            Filter();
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
            tree.ItemsSource = nodes.Select(n => n with { Open = expanded.Contains(n.Path) }).ToList();
            if (focus != null && tree.Items.OfType<Node>().FirstOrDefault(n => n.Path == focus) is Node target)
            { tree.SelectedItem = target; tree.ScrollIntoView(target); }
        }

        void Filter()
        {
            var q = state.Query.Trim();
            hint.Visibility = q.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            visible = rows.Where(x => (!state.CheckedOnly || x.Staged)
                && (state.Scope == "" || x.Target.StartsWith(state.Scope + "/", StringComparison.OrdinalIgnoreCase))
                && (q == "" || x.Path.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Type.Contains(q) || x.Kind.Contains(q))).ToList();
            int n = rows.Count(x => x.Staged);
            included.Content = Txt("已勾选  " + n, 13, state.CheckedOnly ? Lilac : White, true);
            included.Tag = state.CheckedOnly ? "Selected" : "Flat";
            title.Text = "待提交  " + rows.Count;
            submit.Content = H(Gap(I("send", 17, "onPrimary"), 0, 0, 7), Txt($"提交 {n} 项…", 13, "onPrimary", true));
            submit.IsEnabled = n > 0;
            clear.IsEnabled = state.Scope != "" || q != "" || state.CheckedOnly;
            location.Text = (state.Scope == "" ? "整个项目" : state.Scope) + "   /   " + visible.Count + " 项";
            location.ToolTip = state.Scope;
            empty.Text = rows.Count == 0 ? "本地没有待提交的更改" : visible.Count == 0 ? "没有匹配项，按 Esc 清除筛选" : "";
            rebinding = true;
            changes.ItemsSource = visible;
            var target = visible.FirstOrDefault(x => x.Path == state.Last) ?? visible.FirstOrDefault(x => x.Kind != "目录") ?? visible.FirstOrDefault();
            changes.SelectedItem = target;
            rebinding = false;
            UpdateSelection();
            if (target != null) { changes.ScrollIntoView(target); Inspect(target.Target, target); }
            else Inspect("", null);
        }
        async void Refresh(bool scan)
        {
            if (!Active() || busy || !managed) return;
            reading?.Cancel();
            if (!await Do(scan ? "扫描文件" : "刷新清单", async ct =>
            {
                raw = await Lore.Run(p.Root, scan ? ["--offline", "status", "--scan"] : ["--offline", "status"], ct);
                rows = await Task.Run(() => Change.Parse(raw).OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase).ToList());
            })) { rows = []; Filter(); empty.Text = "扫描未完成，请按 F5 重试"; return; }
            var m = Regex.Match(raw, @"(?m)^On branch (.+) revision (\d+)");
            var branch = m.Success ? m.Groups[1].Value : "分支";
            rev.Content = H(Gap(I("branch", 18, Lilac), 0, 0, 8), Txt(ShortName(branch, 13) + (m.Success ? "   ·   R" + m.Groups[2].Value : ""), 13, White, true), Gap(I("chevD", 15), 7));
            rev.ToolTip = branch + "  ·  管理分支";
            Filter();
        }
        void SetPreview(string path, string text)
        {
            previewPath = path;
            fileName.Text = path == "" ? "文件预览" : Path.GetFileName(path.TrimEnd('/'));
            fileName.ToolTip = path;
            outputHost.Content = preview;
            preview.Text = text; preview.ScrollToHome();
            bool file = path != "" && !path.EndsWith('/');
            fileHistory.IsEnabled = lockFile.IsEnabled = unlock.IsEnabled = managed && file;
            reveal.IsEnabled = expand.IsEnabled = path != "";
        }
        async void Inspect(string path, Change? item)
        {
            reading?.Cancel();
            if (path == "") { SetPreview("", changes.SelectedItems.Count > 1 ? $"已选择 {changes.SelectedItems.Count} 项，按空格批量加入或移出提交清单。" : "点选左侧项目文件查看信息和历史。"); return; }
            if (path.EndsWith('/')) { SetPreview(path, path + "\n勾选目录会同时处理其子项。"); return; }
            using var source = reading = new CancellationTokenSource();
            try
            {
                var full = Path.GetFullPath(path, p.Root);
                var rel = p.Relative(full);
                var file = new FileInfo(full);
                string meta = rel + "\n" + (file.Exists ? $"{Bytes(file.Length)}    ·    {file.LastWriteTime:yyyy-MM-dd HH:mm}" : "本地文件不存在");
                SetPreview(path, meta);
                if (item?.Code == "V" || file.Exists && file.Length > 2_000_000 ||
                    Path.GetExtension(rel).ToLowerInvariant() is not (".cpp" or ".h" or ".cs" or ".ini" or ".json" or ".md" or ".txt" or ".uproject" or ".uplugin" or ".usf" or ".ush" or ".py" or ".hpp" or ".xml" or ".loreignore" or ".csv")) return;
                await Task.Delay(150, source.Token);
                if (item == null)
                {
                    if (file.Exists && file.Length <= 128000 && !rel.Split('/').Any(x => x.StartsWith('.')))
                    {
                        var text = await File.ReadAllTextAsync(full, source.Token);
                        if (Active() && !source.IsCancellationRequested) preview.Text = meta + "\n\n" + text;
                    }
                    return;
                }
                var diff = await Lore.Run(p.Root, ["--offline", "diff", "--", rel], source.Token);
                if (!Active() || source.IsCancellationRequested) return;
                preview.Text = diff == "" ? meta : diff.Length > 60000 ? diff[..60000] + "\n… 预览已截断" : diff;
                var lines = DiffLines(preview.Text).ToList();
                if (lines.Count > 0)
                {
                    fileName.Text += "   ·   工作文件对比 R" + Regex.Match(raw, @"revision (\d+)").Groups[1].Value;
                    if (lines.Count >= 495 || diff.Length > 60000) lines.Add(new("…", "部分内容已省略", B(Clear), B(Muted)));
                    var content = new ItemsControl { ItemsSource = lines, ItemTemplate = (DataTemplate)FindResource("Delta"), FocusVisualStyle = null };
                    outputHost.Content = new Ceramic { Mode = "Inset", CornerRadius = new(15), Padding = new(10, 9, 8, 9), Child = Scroll(content) };
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (Active() && !source.IsCancellationRequested) preview.Text = path + "\n" + ex.Message; }
            finally { if (reading == source) reading = null; }
        }
        void FileHistory() => Op("文件历史", ["file", "history", "--", previewPath, "100"], false, true, stop: true);
        void RevealFile()
        {
            var full = Path.GetFullPath(previewPath, p.Root);
            Reveal(Directory.Exists(full) ? full : Path.GetDirectoryName(full)!);
        }
        void Lock(bool acquire)
        {
            var label = acquire ? "锁定文件" : "释放锁";
            if (Confirm(label, previewPath, label)) Op(label, ["lock", acquire ? "acquire" : "release", "--", previewPath], false, true);
        }
        void FileActions(string path)
        {
            var buttons = V(Gap(Note(path), 0, 0, 0, 12));
            var dlg = Modal("文件操作", buttons, 480);
            void Option(string name, string icon, Action run)
            {
                var b = Tool(name, icon, () => { dlg.Close(); run(); });
                b.HorizontalContentAlignment = HorizontalAlignment.Left;
                buttons.Children.Add(Gap(b, 0, 4));
            }
            var file = Path.GetFullPath(path, p.Root);
            var change = rows.FirstOrDefault(x => x.Target == path);
            if (change != null) Option(change.Staged ? "移出提交清单" : "加入提交清单", change.Staged ? "minus" : "plus", () => Stage(!change.Staged, [change]));
            if (managed && !path.EndsWith('/') && !Directory.Exists(file))
            {
                Option("文件历史", "clock", () => Op("文件历史", ["file", "history", "--", path, "100"], false, true, stop: true));
                if (online)
                {
                    Option("锁定状态", "info", () => Op("锁定状态", ["lock", "status", "--", path], false, true, stop: true));
                    Option("加锁", "lock", () => { Inspect(path, change); Lock(true); });
                    Option("解锁", "key", () => { Inspect(path, change); Lock(false); });
                }
            }
            Option("复制相对路径", "copy", () => Clipboard.SetText(path));
            Option("打开所在目录", "folder", () => Reveal(Directory.Exists(file) ? file : Path.GetDirectoryName(file)!));
            dlg.ShowDialog();
        }
        async void Stage(bool include, List<Change> selection)
        {
            if (busy || !Active()) return;
            var paths = selection.Where(x => x.Staged != include).Select(x => x.Target).Distinct().ToArray();
            if (paths.Length == 0) return;
            if (paths.Any(x => x.EndsWith('/')) && !Confirm("包含目录", "目录操作会同时处理未选中的子项。只想提交部分文件时，请单独勾选文件。", "继续")) return;
            reading?.Cancel();
            if (await Do(include ? "加入提交清单" : "移出提交清单", async ct =>
            {
                foreach (var path in paths) p.Relative(Path.GetFullPath(path, p.Root));
                var tmp = Path.GetTempFileName();
                try
                {
                    await File.WriteAllLinesAsync(tmp, paths, ct);
                    Log("更新清单", await Lore.Run(p.Root, ["--offline", include ? "stage" : "unstage", "--targets", tmp], ct));
                }
                finally { File.Delete(tmp); }
            }, false)) Refresh(false);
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
            var caption = Note($"{p.Name}   ·   共 {pending.Count} 项" + (hidden == 0 ? "" : $"    包含筛选隐藏的 {hidden} 项") + "\n只提交已暂存的内容，推送需要单独操作。");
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
            reading?.Cancel();
            if (await Do("本地提交", async ct =>
            {
                var check = await Lore.Run(p.Root, ["--offline", "status"], ct);
                if (!pending.SequenceEqual(Change.Parse(check).Where(x => x.Staged).OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase)) || !raw.Split('\n').Take(2).SequenceEqual(check.Split('\n').Take(2)))
                    throw new Exception("仓库或提交清单已经变化，请重新核对。");
                Log("提交", await Lore.Run(p.Root, ["--offline", "commit", "--", draft.Text.Trim()], ct));
            }, false))
            { drafts.Remove(p.Root); state.CheckedOnly = false; state.Query = ""; filter.Clear(); state.Scope = ""; cached.Remove(p.Root); }
            Refresh(true);
        }
    }
}
