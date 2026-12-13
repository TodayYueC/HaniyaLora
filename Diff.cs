namespace Studio;

partial class Shell
{
    static T? Descendant<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as T ?? Descendant<T>(child)) is T match) return match;
        }
        return null;
    }

    sealed record DiffLine(string Symbol, string Code, string BackgroundKey, string TextKey, int? Before = null, int? After = null)
    {
        public Brush Tone => B(BackgroundKey);
        public Brush Ink => B(TextKey);
    }
    static List<DiffLine> DiffLines(string diff)
    {
        var result = new List<DiffLine>();
        bool hunk = false;
        int before = 1, after = 1;
        using var reader = new StringReader(diff);
        while (reader.ReadLine() is string line)
        {
            if (result.Count >= 12000)
            {
                result.Add(new("…", "已显示前 12,000 行，可复制完整差异。", Clear, Muted));
                break;
            }
            if (line.Length > 4000) line = line[..4000] + " …";
            if (line.StartsWith("@@"))
            {
                hunk = true;
                var m = Regex.Match(line, @"^@@ -(\d+)(?:,\d+)? \+(\d+)");
                if (m.Success) { int.TryParse(m.Groups[1].Value, out before); int.TryParse(m.Groups[2].Value, out after); }
                result.Add(new("⋯", line.Trim('@', ' '), "selected", Lilac));
            }
            else if (!hunk) continue;
            else if (line.StartsWith('+')) result.Add(new("+", line[1..], "addedBg", "added", null, after++));
            else if (line.StartsWith('-')) result.Add(new("−", line[1..], "removedBg", "removed", before++, null));
            else if (line.StartsWith(' ')) result.Add(new("", line[1..], Clear, White, before++, after++));
            else result.Add(new("", line, Clear, Muted));
        }
        return result;
    }

    void OpenDiff(Project p, string path, Change? change)
    {
        if (busy || path.EndsWith('/')) return;
        try
        {
            var full = Path.GetFullPath(path, p.Root);
            var relative = p.Relative(full);
            var file = new FileInfo(full);
            var ext = Path.GetExtension(relative).ToLowerInvariant();
            bool asset = ext is ".umap" or ".uasset" or ".ubulk" or ".uexp";
            bool text = ext is ".cpp" or ".h" or ".cs" or ".ini" or ".json" or ".md" or ".txt" or ".uproject" or ".uplugin" or ".usf" or ".ush" or ".py" or ".hpp" or ".xml" or ".loreignore" or ".csv" or ".vsconfig" or ".sln" or ".slnx" or ".yaml" or ".yml" or ".hlsl" or ".toml" or ".csproj" or ".gitignore" or ".bat" or ".sh" or ".ps1";
            string meta = relative + "\n" + (file.Exists ? $"{Bytes(file.Length)}    ·    {file.LastWriteTime:yyyy-MM-dd HH:mm}" : "本地文件不存在");
            if (asset || !text || change?.Code == "V" || file.Exists && file.Length > 2_000_000)
            {
                var why = asset ? "UE 二进制资产，请在编辑器中查看内容。"
                    : change?.Code == "V" ? "已移动    " + change.Path : "仅预览已识别的文本文件，上限 2 MB。";
                Modal(asset ? "UE 资产信息" : "文件信息", V(Note(meta), Gap(Rule(), 0, 16, 0, 16), Note(why)), 580).ShowDialog();
                return;
            }
            var title = Txt(relative, 14, White, true); title.ToolTip = relative;
            var summary = Txt("正在读取…", 13, Muted);
            var host = new ContentControl();
            var nav = H();
            var toolbar = Dock(title, right: H(Gap(summary, 12), nav));
            var body = Dock(host, Gap(toolbar, 0, 0, 0, 14));
            string raw = "";
            var copy = Btn("复制", "copy", () => { if (raw != "") Clipboard.SetText(raw); }, 2);
            copy.IsEnabled = false;
            using var source = new CancellationTokenSource();
            var ct = source.Token;
            var dlg = Modal(change == null ? "查看文件" : "Diff   /   本地版本与工作文件", body, Math.Min(1100, ActualWidth - 72), Math.Min(820, ActualHeight - 76), copy);
            dlg.Loaded += async (_, _) =>
            {
                try
                {
                    bool added = change?.Code == "A";
                    if (change == null || added)
                    {
                        if (!file.Exists) { summary.Text = "文件已不存在"; return; }
                        raw = await File.ReadAllTextAsync(full, ct);
                    }
                    else raw = await Lore.Run(p.Root, ["--offline", "diff", "--", relative], ct);
                    if (ct.IsCancellationRequested) return;
                    if (change == null)
                    {
                        summary.Text = Bytes(file.Length);
                        host.Content = Output(raw);
                    }
                    else
                    {
                        var lines = await Task.Run(() => DiffLines(added ? "@@ 新文件 @@\n+" + raw.TrimEnd('\n', '\r').Replace("\n", "\n+") : raw), ct);
                        if (ct.IsCancellationRequested) return;
                        if (lines.Count == 0)
                        {
                            summary.Text = "对比结果";
                            host.Content = Output(raw == "" ? "当前工作文件没有文本差异。" : raw);
                        }
                        else
                        {
                            summary.Text = $"+{lines.Count(x => x.Symbol == "+")}    −{lines.Count(x => x.Symbol == "−")}";
                            var table = new ListBox
                            {
                                ItemTemplate = (DataTemplate)FindResource("Delta"),
                                ItemsSource = lines,
                                ItemContainerStyle = (Style)FindResource("DiffRow")
                            };
                            host.Content = table;
                            var hunks = lines.Where(x => x.Symbol == "⋯").ToArray();
                            if (hunks.Length > 1)
                            {
                                var pos = 0; var meter = Gap(Txt($"1 / {hunks.Length}", 12, Muted), 15, 0, 0, 0);
                                void Jump(int delta)
                                {
                                    pos = (pos + delta + hunks.Length) % hunks.Length;
                                    meter.Text = $"{pos + 1} / {hunks.Length}";
                                    table.ScrollIntoView(hunks[pos]);
                                    Motion.Enter(table, 5);
                                }
                                nav.Children.Add(meter);
                                nav.Children.Add(Btn("", "chevU", () => Jump(-1), 2, "上一处差异"));
                                nav.Children.Add(Btn("", "chevD", () => Jump(1), 2, "下一处差异"));
                            }
                        }
                    }
                    copy.IsEnabled = raw != "";
                    Motion.Enter(host);
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { if (!ct.IsCancellationRequested) { summary.Text = "读取失败"; host.Content = Output(ex.Message); } }
            };
            try { dlg.ShowDialog(); } finally { source.Cancel(); }
        }
        catch (Exception ex) { Error(ex); }
    }
}
