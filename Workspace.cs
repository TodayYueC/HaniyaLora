namespace Studio;

partial class Shell
{
    void Sync()
    {
        if (Trust(P.Remote) && Confirm("从远端同步", P.Remote + "\n同步可能修改工作文件。请先保存并关闭编辑器，确认本地改动已提交。不会强制重置本地内容。", "同步"))
            Op("同步", ["sync"]);
    }
    void History() => HistoryPanel(main, null);
    async void HistoryPanel(ContentControl host, Action? pending)
    {
        var list = new ListBox(); var detail = new ContentControl(); var search = Input("", "筛选提交记录");
        var panel = V(Gap(Txt("筛选提交说明或版本号", 13, Muted), 0, 0, 0, 8), Gap(search, 0, 0, 0, 10));
        var left = Box(Dock(list, panel), PanelBg, 14); left.Width = Math.Clamp((ActualWidth - 320) * .36, 235, 355);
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

        var heading = pending == null
            ? Header("版本历史", fileHistory, Btn("刷新", "refresh", History), Btn("工作区", "folder", () => Navigate("工作区")))
            : Gap(Dock(Txt("已提交", 17, White, true), left: Gap(Btn("待提交", "chevL", pending, 2), 0, 0, 14),
                right: Actions(fileHistory, Btn("", "refresh", () => HistoryPanel(host, pending), 2, "刷新历史"))), 0, 0, 0, 14);
        host.Content = Dock(Dock(detail, bottom: Gap(Dock(note, right: Actions(check, restore)), 0, 12)), heading, left: Gap(left, 0, 0, 14));
        string raw = "";
        check.IsEnabled = restore.IsEnabled = false;
        if (!await Do("读取最近 500 个版本", async ct => raw = await Lore.ReadHistory(P, ["history", "500", "--oneline"], ct))) return;
        var rows = raw.Split('\n').Select(x => x.TrimEnd()).Where(x => Regex.IsMatch(x, @"^\d+ ")).ToList();
        void Filter()
        {
            list.ItemsSource = rows.Where(s => s.Contains(search.Text, StringComparison.OrdinalIgnoreCase)).ToArray();
            detail.Content = null; note.Text = "选择版本查看文件变更"; check.IsEnabled = restore.IsEnabled = false;
        }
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
    sealed record BranchEntry(string Name, bool Here)
    {
        public override string ToString()
        {
            var label = PersonalBranch.Candidate(Name) ? Name[..^33] + " · " + Name[^32..^26] + "…" : Name;
            return (Here ? "●  " : "    ") + label;
        }
    }
    void Branches()
    {
        var list = new ListBox(); var detail = new ContentControl(); bool remoteList = false;
        string? Selected() => (list.SelectedItem as BranchEntry)?.Name;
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
            list.ItemsSource = info.Split('\n').Where(x => x.StartsWith('*') || x.StartsWith("  ")).Select(x => new BranchEntry(x[2..].TrimEnd(), x.StartsWith('*'))).ToList();
            remoteList = remote; local.IsEnabled = merge.IsEnabled = false;
            detail.Content = Output(info);
            if (list.Items.Count > 0) list.SelectedItem = list.Items.Cast<BranchEntry>().FirstOrDefault(x => x.Here) ?? list.Items[0];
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
            var here = list.SelectedItem is BranchEntry { Here: true };
            local.IsEnabled = merge.IsEnabled = !remoteList && !here;
            string raw = "";
            if (!await Do("读取分支", async ct => raw = await Lore.Run(P.Root, [remoteList ? "--remote" : "--offline", "branch", "info", "--", name], ct))) return;
            bool personal = Regex.IsMatch(raw, @"(?im)^\s*Category: personal\s*$");
            var parentName = Regex.Match(raw, @"(?m)^\s*Parent: (.+) at ").Groups[1].Value;
            var title = Dock(Txt(personal ? parentName + " · 个人备份" : name, 20, White, true), right: Badge(remoteList ? "远端" : here ? "当前分支" : "本地分支"));
            title.ToolTip = name;
            var lines = V(title, Gap(Rule(), 0, 16, 0, 12));
            if (personal) lines.Children.Add(Gap(Note("UE 在这里备份修改。团队成员从 " + parentName + " 更新时，只能拿到已检入的内容。"), 0, 0, 0, 12));
            foreach (var l in raw.Split('\n').Skip(1))
            {
                var fields = l.Trim().Split(": ", 2); if (fields.Length < 2) continue;
                if (fields[0] == "Category") continue;
                var key = fields[0] switch { "Latest" => "本地版本", "Parent" => "父分支", "Remote Latest" => "远端版本", "Scope" => "作用域", "Creator" => "创建者", "Created" => "创建时间", "ID" => "分支 ID", _ => fields[0] };
                var val = fields[1].Trim(); if (val.Length == 64 && val.All(c => c == '0')) val = fields[0] == "Latest" ? "未读取" : "尚未推送";
                if (fields[0] == "Remote Latest" && !remoteList && val == "尚未推送") val = "请在服务器页检查";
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
