namespace Studio;

sealed record PersonalBranch(string Name, string Parent, string Base, string Head)
{
    public static bool Candidate(string name) => Regex.IsMatch(name, @"^.+-[0-9a-fA-F]{32}$");

    public static async Task<PersonalBranch?> Read(Project project, string branch, CancellationToken ct)
    {
        if (!Candidate(branch)) return null;
        string raw = await Lore.Run(project.Root, ["--offline", "branch", "info", "--", branch], ct);
        if (!Regex.IsMatch(raw, @"(?im)^\s*Category: personal\s*$")) return null;
        var parent = Regex.Match(raw, @"(?m)^\s*Parent: (.+) at ([0-9a-f]{64})\s*$");
        var head = Regex.Match(raw, @"(?m)^\s*Latest: ([0-9a-f]{64})\s*$");
        if (!parent.Success || !head.Success) return null;
        return new(branch, parent.Groups[1].Value, parent.Groups[2].Value, head.Groups[1].Value);
    }

    public static List<Change> Files(string raw)
    {
        var items = Change.Parse("Changes not staged for commit:\n" + raw);
        var parents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in items)
            for (int i = entry.Target.IndexOf('/'); i >= 0; i = entry.Target.IndexOf('/', i + 1))
                parents.Add(entry.Target[..i]);
        return items.Where(c => !parents.Contains(c.Target.TrimEnd('/')) && !c.Target.EndsWith('/')).ToList();
    }
}

partial class Shell
{
    sealed record BackupRow(Change Item, string Team)
    {
        public string Target => Item.Target;
        public string Type => Item.Type;
        public Brush Tone => Item.Tone;
        public Image Icon => Item.Icon;
        public string Kind => Item.Kind;
    }

    async void ShowPersonal(Project project, PersonalBranch branch)
    {
        string raw = "";
        if (!await Do("读取个人分支与分叉点的差异", async ct =>
        {
            raw = await Lore.Run(project.Root, ["--offline", "revision", "diff", branch.Base, "--target", branch.Head], ct);
        })) return;
        var rows = PersonalBranch.Files(raw);
        var files = new ListBox { ItemTemplate = (DataTemplate)FindResource("BackupFile"), ItemsSource = rows.Select(c => new BackupRow(c, "未核对")).ToList() };
        var note = Note($"这是本机个人记录里的修改，包含 UE 保存时自动备份的文件。请点「核对团队版本」查看哪些内容队友能从 {branch.Parent} 获取。要交给团队，请在 UE 点「检入变更」。");
        var originalRows = rows;
        var compare = Btn("核对团队版本", "refresh", () => { });
        compare.IsEnabled = project.Remote != "";
        compare.Click += async (_, _) =>
        {
            if (busy || !Trust(project.Remote)) return;
            string report = "";
            var differences = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool ok = await Do("核对团队版本", async ct =>
            {
                var info = await Lore.Run(project.Root, ["--remote", "branch", "info", "--", branch.Parent], ct);
                var tip = Regex.Match(info, @"(?m)^\s*Remote Latest: ([0-9a-f]{64})\s*$").Groups[1].Value;
                if (tip == "") throw new Exception("未能读取团队版本，请检查登录状态。");
                if (tip != branch.Head)
                {
                    var delta = tip == branch.Base ? raw : await Lore.ReadHistory(project,
                        ["revision", "diff", tip, "--target", branch.Head], ct);
                    foreach (var item in PersonalBranch.Files(delta)) differences.Add(item.Target);
                }
                report = $"{branch.Parent}  ·  {DateTime.Now:HH:mm:ss} 核对。标为「团队已有」的文件与团队版本相同。「与团队不同」的文件请在 UE 的「检入变更」里核对。";
            });
            if (!ok) return;
            note.Text = report;
            files.ItemsSource = originalRows.Select(c => new BackupRow(c, differences.Contains(c.Target) ? "与团队不同" : "团队已有")).ToList();
        };
        var count = Txt($"{rows.Count} 项变更    ·    {rows.Count(c => c.Kind == "关卡")} 个关卡", 14, White, true);
        var details = Btn("原始差异", "note", () => ShowText("分支差异", branch.Name + "\n" + raw), 2);
        var header = V(note, Gap(Dock(count, right: Actions(compare, details)), 0, 12, 0, 7), Rule());
        var history = Btn("文件历史", "clock", () =>
        {
            if (files.SelectedItem is BackupRow c) Op("文件历史", ["--offline", "file", "history", "--", c.Target, "100"], false, true, stop: true);
        });
        history.IsEnabled = false;
        files.SelectionChanged += (_, _) => history.IsEnabled = files.SelectedItem != null;
        Modal("我的备份   /   " + branch.Parent, Dock(files, header), 810, 560, history).ShowDialog();
    }
}
