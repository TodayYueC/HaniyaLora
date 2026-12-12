namespace Studio;

partial class Shell
{
    void Sync()
    {
        if (Confirm("从远端同步", P.Remote + "\n同步可能修改工作文件。请先保存并关闭编辑器，确认本地改动已提交。不会强制重置本地内容。", "同步"))
            Op("同步", ["sync"]);
    }
    void Push()
    {
        if (Trust(P.Remote) && Confirm("推送当前分支", P.Name + "  →  " + P.Remote + "\n当前分支尚未推送的提交将上传至此仓库。", "推送")) Op("推送", ["push"], true, true);
    }
    void Workspace()
    {
        var p = P;
        var refresh = Btn("", "\uE72C", Workspace, 2, "扫描文件系统  F5");
        var tools = new List<FrameworkElement> { refresh, Btn("目录", "\uE8B7", () => Reveal(p.Root)) };
        if (p.Entry != "") tools.Add(Btn("启动 UE", "\uE768", () => Launch(p.Entry)));
        if (p.Remote != "") { tools.Add(Btn("同步", "\uE895", Sync)); tools.Add(Btn("推送", "\uE898", Push, 1)); }
        else tools.Add(Btn("关联远端", "\uE753", () => Navigate("服务器")));
        var headline = Header(p.Name, tools.ToArray());
        var title = Txt("正在扫描变更…", 15, White, true);
        var rev = Txt("", 13, Lilac, true);
        string raw = "";
        var list = new ListBox { SelectionMode = SelectionMode.Extended, ItemTemplate = (DataTemplate)FindResource("Change") };
        var filter = Input("", "按文件名、类型、状态筛选"); filter.Width = 192; filter.Padding = new(9, 5, 9, 5); filter.MinHeight = 34;
        var hint = Gap(Txt("搜索路径、类型或状态", 12, Muted), 11); hint.IsHitTestVisible = false;
        var search = new Grid(); search.Children.Add(filter); search.Children.Add(hint);
        var info = Dock(H(title, Gap(rev, 14)), right: Actions(search, Btn("", "\uE9D5", () => ShowText("完整状态", raw), 2, "完整状态")));
        var empty = Txt("", 14, Muted); empty.HorizontalAlignment = HorizontalAlignment.Center; empty.IsHitTestVisible = false;
        var area = new Grid(); area.Children.Add(list); area.Children.Add(empty);
        List<Change> rows = [];
        void Filter()
        {
            var q = filter.Text.Trim();
            hint.Visibility = q == "" ? Visibility.Visible : Visibility.Collapsed;
            var data = q == "" ? rows : rows.Where(x => x.Path.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Kind.Contains(q) || x.State.Contains(q) || x.Type.Contains(q)).ToList();
            list.ItemsSource = data;
            empty.Text = data.Count == 0 ? (rows.Count > 0 ? "没有匹配的变更" : raw.Contains("No tracked changes") ? "工作区干净，暂无文件变更" : "请查看完整状态") : "";
        }
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        timer.Tick += (_, _) => { timer.Stop(); Filter(); };
        filter.TextChanged += (_, _) => { timer.Stop(); timer.Start(); };
        void Diff()
        {
            if (list.SelectedItem is not Change change) throw new Exception("请先选择文件。");
            if (change.Path.EndsWith('/')) return;
            var full = Path.GetFullPath(change.Target, p.Root);
            var rel = p.Relative(full);
            var file = new FileInfo(full);
            if (change.Code == "V" || change.Kind is "关卡" or "资产" || file.Exists && file.Length > 2_000_000)
            {
                ShowText("资产信息", rel + "\n" + change.Type + "  ·  " + change.State + (file.Exists ? $"\n{file.Length:N0} 字节\n修改时间  {file.LastWriteTime:g}" : "\n本地文件不存在") + "\n\n大型文件和 UE 二进制资产不加载文本差异。"); return;
            }
            Op("工作文件差异", ["diff", "--", rel], false, true, stop: true);
        }
        list.PreviewMouseRightButtonUp += (_, e) =>
        {
            if (list.SelectedItem is not Change item) return;
            e.Handled = true;
            try
            {
                string full = Path.GetFullPath(item.Target, p.Root);
                string path = p.Relative(full);
                var buttons = V(); var dlg = Modal("文件操作", buttons, 500);
                void ActionButton(string label, string icon, Action action)
                {
                    var b = Btn(label, icon, () => { dlg.Close(); action(); }, 2);
                    b.HorizontalContentAlignment = HorizontalAlignment.Left; buttons.Children.Add(Gap(b, 0, 4));
                }
                buttons.Children.Add(Gap(Note(path), 8, 0, 8, 12));
                buttons.Children.Add(Gap(Rule(), 0, 0, 0, 6));
                ActionButton("复制相对路径", "\uE8C8", () => Clipboard.SetText(path));
                ActionButton("打开所在目录", "\uE8B7", () => Reveal(Path.GetDirectoryName(full.TrimEnd('\\'))!));
                if (!item.Target.EndsWith('/'))
                {
                    ActionButton("查看文件历史", "\uE81C", () => Op("文件历史", ["file", "history", "--", path, "100"], false, true, stop: true));
                    if (p.Remote != "")
                    {
                        ActionButton("查看锁定状态", "\uE72E", () => Op("锁定状态", ["lock", "status", "--", path], false, true, stop: true));
                        ActionButton("锁定文件", "\uE72E", () => { if (Confirm("锁定文件", path, "锁定")) Op("锁定文件", ["lock", "acquire", "--", path], false, true); });
                        ActionButton("释放锁", "\uE785", () => { if (Confirm("释放锁", path, "释放")) Op("释放锁", ["lock", "release", "--", path], false, true); });
                    }
                }
                dlg.ShowDialog();
            }
            catch (Exception ex) { Error(ex); }
        };
        list.MouseDoubleClick += (_, _) => { try { Diff(); } catch (Exception ex) { Error(ex); } };
        var stage = Btn("暂存所选", "", () => Stage(true, list.SelectedItems.Cast<Change>().ToList()), 3);
        var unstage = Btn("取消暂存", "", () => Stage(false, list.SelectedItems.Cast<Change>().ToList()));
        var diff = Btn("差异", "\uE8A5", Diff);
        stage.IsEnabled = unstage.IsEnabled = diff.IsEnabled = false;
        list.SelectionChanged += (_, _) =>
        {
            var selected = list.SelectedItems.Cast<Change>();
            stage.IsEnabled = selected.Any(x => !x.Staged); unstage.IsEnabled = selected.Any(x => x.Staged);
            diff.IsEnabled = list.SelectedItems.Count == 1;
        };
        var ops = Dock(Actions(stage, unstage, diff), right: Actions(Btn("忽略规则", "", Ignore, 2), Btn("全部暂存", "\uE73A", () =>
        {
            if (Confirm("暂存全部变更", "包含列表过滤掉的文件和新增文件。请先核对忽略规则和完整状态。", "暂存全部")) Op("全部暂存", ["--offline", "stage", "--scan", "--", "."]);
        })));
        var changes = Box(Dock(area, V(info, Gap(Rule(), 0, 10, 0, 4)), V(Gap(Rule(), 0, 6, 0, 12), ops)), PanelBg, 15);
        var draft = Input(drafts.GetValueOrDefault(p.Root, ""), "提交说明"); draft.MaxLength = 4000;
        var draftHint = Gap(Txt("写下这次修改的内容…", 13, Muted), 14); draftHint.IsHitTestVisible = false;
        var msg = new Grid(); msg.Children.Add(draft); msg.Children.Add(draftHint);
        int n = 0;
        var commit = Btn("本地提交", "\uE73E", () =>
        {
            string text = draft.Text.Trim();
            if (text != "" && Confirm("提交暂存内容", $"将当前暂存区提交至 {p.Name}，不会自动推送。\n\n{text[..Math.Min(240, text.Length)]}", "提交"))
                Commit(text);
        }, 1);
        async void Commit(string text)
        {
            if (await Do("提交", async ct => Log("提交", await Lore.Run(p.Root, ["--offline", "commit", "--", text], ct)), false))
            {
                drafts.Remove(p.Root); Workspace();
            }
        }
        void Enable() { commit.IsEnabled = n > 0 && draft.Text.Trim().Length > 0; draftHint.Visibility = draft.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; }
        draft.TextChanged += (_, _) => { drafts[p.Root] = draft.Text; Enable(); }; Enable();
        var count = Txt("已暂存  0", 13, Green, true);
        var bottom = Box(Dock(msg, left: Gap(count, 0, 0, 15), right: Gap(commit, 12)), PanelBg, 16);
        main.Content = Dock(changes, headline, Gap(bottom, 0, 14));
        Load();
        async void Load()
        {
            if (!await Do("扫描变更", async ct =>
            {
                raw = await Lore.Run(p.Root, ["--offline", "status", "--scan"], ct);
                rows = await Task.Run(() => Change.Parse(raw));
            })) { title.Text = "未完成扫描，请刷新"; return; }
            var m = Regex.Match(raw, @"(?m)^On branch (.+) revision (\d+)");
            rev.Text = m.Success ? $"{m.Groups[1]}    /    R{m.Groups[2]}" : "";
            n = rows.Count(x => x.Staged); count.Text = "已暂存  " + n; title.Text = $"文件变更   {rows.Count}";
            Enable(); Filter();
        }
    }
    async void Stage(bool add, List<Change> selected)
    {
        try
        {
            var paths = selected.Where(x => x.Staged != add).Select(x => x.Target).Distinct().ToArray();
            if (paths.Length == 0) return;
            if (paths.Any(x => x.EndsWith('/')) && !Confirm("包含目录", "对目录操作将同时处理其子项，包括未选中的文件。", "继续")) return;
            foreach (var x in paths) P.Relative(Path.GetFullPath(x, P.Root));
            var tmp = Path.GetTempFileName();
            try
            {
                await File.WriteAllLinesAsync(tmp, paths);
                if (await Do(add ? "暂存" : "取消暂存", async ct => Log("更新暂存区", await Lore.Run(P.Root, ["--offline", add ? "stage" : "unstage", "--targets", tmp], ct)), false)) Workspace();
            }
            finally { File.Delete(tmp); }
        }
        catch (Exception e) { Error(e); }
    }
    async void History()
    {
        var list = new ListBox(); var detail = new ContentControl(); var search = Input("", "筛选提交记录");
        var panel = V(Gap(Txt("筛选提交说明或版本号", 13, Muted), 0, 0, 0, 8), Gap(search, 0, 0, 0, 10));
        var left = Box(Dock(list, panel), PanelBg, 14); left.Width = Math.Max(290, (ActualWidth - 290) * .38);
        var restore = Btn("反向提交", "", () =>
        {
            if (list.SelectedItem is string line && Confirm("撤销此版本的改动", "将尝试创建一个新的反向提交，保留原始历史。请确保工作区干净且编辑器已关闭。\n" + line, "继续"))
                Op("反向提交", ["revision", "revert", line.Split(' ')[0]], true, true);
        });
        var note = Txt("选择版本查看文件变更", 13, Muted);
        string metadata = "";
        var check = Btn("完整信息", "\uE8A5", () => ShowText("版本信息", metadata), 3);
        var fileHistory = Btn("单文件历史", "\uE8B7", () =>
        {
            var picker = new OpenFileDialog { Title = "查看文件最近 100 个版本", InitialDirectory = P.Root };
            if (picker.ShowDialog(this) == true) Op("文件历史", ["file", "history", "--", P.Relative(picker.FileName), "100"], false, true, stop: true);
        });

        main.Content = Dock(Dock(detail, bottom: Gap(Dock(note, right: Actions(check, restore)), 0, 12)), Header("版本历史", fileHistory, Btn("刷新", "\uE72C", History), Btn("工作区", "\uE8B7", () => Navigate("工作区"))), left: Gap(left, 0, 0, 14));
        string raw = "";
        check.IsEnabled = restore.IsEnabled = false;
        if (!await Do("读取最近 500 个版本", async ct => raw = await Lore.ReadHistory(P, ["history", "500", "--oneline"], ct))) return;
        var rows = raw.Split('\n').Select(x => x.TrimEnd()).Where(x => Regex.IsMatch(x, @"^\d+ ")).ToList();
        void Filter() { list.ItemsSource = rows.Where(s => s.Contains(search.Text, StringComparison.OrdinalIgnoreCase)).ToArray(); }
        Filter(); search.TextChanged += (_, _) => Filter();
        if (rows.Count == 0) { detail.Content = Box(Note(raw == "" ? "提交后可在这里查看最近 500 个版本。" : raw)); return; }
        async void Show(string line)
        {
            var id = line.Split(' ')[0];
            detail.Content = null; restore.IsEnabled = false; check.IsEnabled = false;
            if (!await Do("读取版本详情", async ct => metadata = await Lore.ReadHistory(P, ["revision", "info", "--delta", id], ct))) return;
            note.Text = "R" + id; restore.IsEnabled = true; check.IsEnabled = true;
            string Field(string key) => Regex.Match(metadata, "(?m)^" + key + @"[ \t]*:[ \t]*(.*)").Groups[1].Value.Trim();
            var date = DateTimeOffset.TryParse(Field("Date"), out var dt) ? dt.LocalDateTime.ToString("yyyy-MM-dd   HH:mm") : Field("Date");
            var author = Field("Creator"); if (author == "") author = "未署名";
            var signature = Field("Signature"); if (signature.Length > 12) signature = signature[..12];
            var summary = Txt(line[(id.Length + 1)..], 18, White, true); summary.TextWrapping = TextWrapping.Wrap; summary.MaxHeight = 72;
            var head = Box(V(Dock(summary, left: Gap(Badge("R" + id), 0, 0, 12)), Gap(Note(author + "    ·    " + date + "    ·    " + signature), 0, 10)));
            var files = new ListBox();
            files.ItemsSource = metadata.Split('\n').Where(l => Regex.IsMatch(l, @"^[A-Z] ")).Select(l => l[0] switch { 'A' => "新增    " + l[2..], 'D' => "删除    " + l[2..], 'M' => "修改    " + l[2..], _ => l }).ToList();
            detail.Content = Dock(Box(Dock(files, Gap(Txt("变更内容", 15, White, true), 0, 0, 0, 12)), PanelBg, 14), Gap(head, 0, 0, 0, 14));
        }
        list.SelectionChanged += (_, _) => { if (list.SelectedItem is string s) Show(s); };
        list.SelectedIndex = 0;
    }
    void Branches()
    {
        var list = new ListBox(); var detail = new ContentControl(); bool remoteList = false;
        string? Selected() => (list.SelectedItem as string)?.TrimStart('*', ' ').Trim();
        var create = Btn("新建分支", "\uE710", () =>
        {
            var name = Ask("新建分支", "以当前版本为起点，新建后自动切换。", "创建", "");
            if (name != null) Op("创建分支", ["--offline", "branch", "create", "--", name]);
        }, 1);
        var local = Btn("切换到所选", "", () =>
        {
            if (Selected() is string target && Confirm("切换分支", "切换至 " + target + " 将更新工作文件，请先保存修改并关闭 UE。", "切换")) Op("切换分支", ["--offline", "branch", "switch", "--", target]);
        });
        var merge = Btn("合入当前分支", "", () =>
        {
            if (Selected() is string target && Confirm("合并分支", "将 " + target + " 合入当前分支。无冲突时自动提交，请先保存并关闭 UE。", "合并")) Op("合并分支", ["--offline", "branch", "merge", "--message", "Merge " + target, "--", target], true, true);
        }, 3);
        async void Load(bool remote)
        {
            string info = "";
            if (!await Do("查询分支", async ct => info = await Lore.Run(P.Root, [remote ? "--remote" : "--offline", "branch", "list"], ct))) return;
            list.ItemsSource = info.Split('\n').Where(x => x.StartsWith('*') || x.StartsWith("  ")).Select(x => x.TrimEnd()).ToList();
            remoteList = remote; local.IsEnabled = merge.IsEnabled = false;
            detail.Content = Output(info);
            if (list.Items.Count > 0) list.SelectedItem = list.Items.Cast<string>().FirstOrDefault(x => x.StartsWith('*')) ?? list.Items[0];
            else if (remote) detail.Content = Output(info + "\n\n可使用 Lore CLI 检出远端分支。");
        }
        var remotes = Btn("远端分支", "\uE753", () => Load(true)); remotes.IsEnabled = P.Remote != "";
        var conflicts = Actions(Btn("列出冲突", "", () => Op("冲突文件", ["--offline", "branch", "merge", "conflicts", "list"], false, true)),
            Btn("标记已解决", "", () => PickFiles("标记已解决", ["--offline", "branch", "merge", "resolve"])),
            Btn("中止合并", "", () => { if (Confirm("中止合并", "未完成的冲突处理将丢失。", "中止")) Op("中止合并", ["--offline", "branch", "merge", "abort"]); }));
        var left = Box(Dock(list, Gap(Txt("分支列表", 15, White, true), 0, 0, 0, 12))); left.Width = 270;
        main.Content = Dock(Dock(detail, Gap(Actions(local, merge), 0, 0, 0, 14), Gap(conflicts, 0, 14)),
            Header("分支管理", Btn("本地分支", "", () => Load(false)), remotes, create), left: Gap(left, 0, 0, 14));
        list.SelectionChanged += async (_, _) =>
        {
            if (Selected() is not string name) return;
            var here = (list.SelectedItem as string)?.StartsWith('*') == true;
            local.IsEnabled = merge.IsEnabled = !remoteList && !here;
            string raw = "";
            if (!await Do("读取分支", async ct => raw = await Lore.Run(P.Root, [remoteList ? "--remote" : "--offline", "branch", "info", "--", name], ct))) return;
            var title = Dock(Txt(name, 20, White, true), right: Badge(remoteList ? "远端" : here ? "当前分支" : "本地分支"));
            var lines = V(title, Gap(Rule(), 0, 16, 0, 12));
            foreach (var l in raw.Split('\n').Skip(1))
            {
                var fields = l.Trim().Split(": ", 2); if (fields.Length < 2) continue;
                var key = fields[0] switch { "Latest" => "本地版本", "Parent" => "父分支", "Remote Latest" => "远端版本", "Scope" => "作用域", "Creator" => "创建者", "Created" => "创建时间", "ID" => "分支 ID", _ => fields[0] };
                var val = fields[1].Trim(); if (val.Length == 64 && val.All(c => c == '0')) val = fields[0] == "Latest" ? "未读取" : "尚未推送";
                if (fields[0] == "Scope") val = val.Split(" (")[0];
                if (fields[0] == "Created" && DateTimeOffset.TryParse(val, out var dt)) val = dt.LocalDateTime.ToString("yyyy-MM-dd   HH:mm");
                var label = Txt(key, 13, Muted); label.Width = 94;
                var t = Txt(val, 13, White); t.ToolTip = val;
                lines.Children.Add(Gap(Dock(t, left: label), 0, 7, 0, 7));
            }
            lines.Children.Add(Gap(Actions(Btn("完整信息", "\uE8A5", () => ShowText("分支信息", raw), 2)), 0, 12));
            detail.Content = Scroll(Box(lines));
        };
        Load(false);
    }
    void PickFiles(string title, string[] cmd)
    {
        var picker = new OpenFileDialog { Title = title, InitialDirectory = P.Root, Multiselect = true, Filter = "所有文件|*.*|UE 资产|*.uasset;*.umap" };
        if (picker.ShowDialog(this) != true) return;
        var paths = picker.FileNames.Select(P.Relative).ToArray();
        if (Confirm(title, $"共 {paths.Length} 个文件\n" + string.Join("\n", paths.Take(6)), "确定")) Op(title, [.. cmd, "--", .. paths], false, true);
    }
    void Locks()
    {
        if (P.Remote == "") { main.Content = V(Header("文件锁"), Box(V(Note("团队文件锁需要关联远端。推送资产后，即可在编辑前锁定关卡和资源。"), Gap(Actions(Btn("关联服务器", "\uE753", () => Navigate("服务器"), 1)), 0, 16)))); return; }
        var area = Output("查询当前仓库中所有分支的锁记录，或选择工作文件进行操作。");
        main.Content = Dock(area, V(Header("文件锁", Btn("查询全部", "\uE72C", Read), Btn("释放锁", "\uE785", () => PickFiles("释放锁", ["lock", "release"])),
            Btn("锁定文件", "\uE72E", () => PickFiles("锁定文件", ["lock", "acquire"]), 1)), Gap(Note(P.Remote), 0, 0, 0, 16)));
        async void Read() { await Do("查询锁", async ct => { var text = await Lore.Run(P.Root, ["lock", "query"], ct); area.Text = text == "" ? "暂无记录" : text; }); }
    }
}
