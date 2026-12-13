using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Diagnostics;

namespace Studio;

record Project(string Root, string Entry, string Engine)
{
    public string Slug
    {
        get
        {
            var safe = Regex.Replace(Name, "[^A-Za-z0-9_-]+", "-").Trim('-', '_');
            return safe == "" ? "UE-Project" : safe[..Math.Min(60, safe.Length)];
        }
    }
    public string Name => Entry.Length == 0 ? Path.GetFileName(Root) : Path.GetFileNameWithoutExtension(Entry);
    public string Config => Path.Combine(Root, ".lore", "config.toml");
    public bool Repo => File.Exists(Config);
    public string Remote => Repo ? Regex.Match(File.ReadAllText(Config), "(?m)^remote_url\\s*=\\s*\"([^\"]*)\"").Groups[1].Value : "";
    public static Project Open(string path)
    {
        var entry = File.Exists(path) ? Path.GetFullPath(path) : "";
        var dir = entry.Length == 0 ? Path.GetFullPath(path) : Path.GetDirectoryName(entry)!;
        if (!Directory.Exists(dir)) throw new DirectoryNotFoundException(dir);
        if (entry == "") entry = Directory.EnumerateFiles(dir, "*.uproject").FirstOrDefault() ?? "";
        var root = dir;
        for (var here = new DirectoryInfo(dir); here != null; here = here.Parent)
            if (File.Exists(Path.Combine(here.FullName, ".lore", "config.toml"))) { root = here.FullName; break; }
        var engine = "";
        if (entry != "")
        {
            try
            {
                using var j = JsonDocument.Parse(File.ReadAllText(entry), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                if (j.RootElement.TryGetProperty("EngineAssociation", out var v)) engine = v.GetString() ?? "";
            }
            catch (JsonException) { }
        }
        return new(root, entry, engine);
    }
    public string Key => Entry == "" ? Root : Entry;
    public string Relative(string path)
    {
        var rel = Path.GetRelativePath(Root, path).Replace('\\', '/');
        if (rel == ".." || rel.StartsWith("../") || Path.IsPathRooted(rel) || rel.StartsWith(".lore/", StringComparison.OrdinalIgnoreCase))
            throw new Exception("请选择当前仓库内的工作文件。");
        return rel;
    }
    public const string Ignore = """
# HaniyaLora | Unreal Engine
/Binaries/
/DerivedDataCache/
/Intermediate/
/Saved/
/.vs/
/.idea/
/.vscode/
/.git/
/.svn/
/.hg/
Plugins/**/Intermediate/
*.sln
*.slnx
*.suo
*.VC.db
*.VC.opendb
*.opensdf
*.user
*.xcodeproj/
*.xcworkspace/
*.log
*.tmp
.env
.env.*
*.pfx
*.key
*.pem
""";
    public void AddIgnore()
    {
        using var fs = new FileStream(Path.Combine(Root, ".loreignore"), FileMode.CreateNew, FileAccess.Write);
        fs.Write(Encoding.UTF8.GetBytes(Ignore + "\n"));
    }
}
class Settings
{
    public static string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HaniyaLora");
    public static string Prefs => Path.Combine(Home, "projects.json");
    public List<string> Paths { get; set; } = [];
    public List<string> Hidden { get; set; } = [];
    public string Active { get; set; } = "";
    public string User { get; set; } = Environment.UserName;
    public string Server { get; set; } = "";
    public int Theme { get; set; } = 0;
    public bool Night { get; set; }
    public bool Discover { get; set; } = true;
    public static Settings Read()
    {
        if (!File.Exists(Prefs)) return new();
        var raw = File.ReadAllText(Prefs);
        var result = JsonSerializer.Deserialize<Settings>(raw) ?? new();
        // In v1.0 index 1 was the standalone Obsidian palette.
        using var doc = JsonDocument.Parse(raw);
        if (doc.RootElement.ValueKind == JsonValueKind.Object && !doc.RootElement.TryGetProperty("Night", out _))
        {
            result.Night = result.Theme == 1;
            if (result.Theme > 0) result.Theme--;
        }
        result.Theme = Math.Clamp(result.Theme, 0, 3);
        return result;
    }
    public void Save()
    {
        Directory.CreateDirectory(Home);
        var tmp = Prefs + Guid.NewGuid() + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tmp, Prefs, true);
    }
    public List<Project> Projects()
    {
        var paths = new List<string>(Paths);
        if (Discover)
        {
            var ue = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UnrealEngine");
            if (Directory.Exists(ue)) foreach (var version in Directory.GetDirectories(ue).OrderDescending())
            {
                foreach (var platform in new[] { "Windows", "WindowsEditor" })
                {
                    var cfg = Path.Combine(version, "Saved", "Config", platform, "EditorSettings.ini");
                    if (!File.Exists(cfg)) continue;
                    foreach (var line in File.ReadLines(cfg))
                    {
                        var m = Regex.Match(line, "^RecentlyOpenedProjectFiles=.*?ProjectName=\"([^\"]+\\.uproject)\"");
                        if (m.Success && File.Exists(m.Groups[1].Value)) paths.Add(Path.GetFullPath(m.Groups[1].Value));
                    }
                }
            }
        }
        var result = new List<Project>();
        foreach (var path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var item = Project.Open(path);
                if (!Hidden.Contains(item.Key, StringComparer.OrdinalIgnoreCase) && !result.Any(p => p.Key.Equals(item.Key, StringComparison.OrdinalIgnoreCase))) result.Add(item);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
        return result;
    }
}
sealed class Change(bool staged, string code, string path) : System.ComponentModel.INotifyPropertyChanged
{
    public bool Staged { get; } = staged;
    public string Code { get; } = code;
    public string Path { get; } = path;
    public string Target => Code == "V" ? Path.Split(" -> ")[^1] : Path;
    public bool Included { get; private set; } = staged;
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    public void SetIncluded(bool value)
    {
        Included = value;
        PropertyChanged?.Invoke(this, new(nameof(Included)));
        PropertyChanged?.Invoke(this, new(nameof(State)));
    }
    public string Name => System.IO.Path.GetFileName(Target.TrimEnd('/'));
    public string Folder => Code == "V" ? Path : System.IO.Path.GetDirectoryName(Target.TrimEnd('/'))?.Replace('\\', '/') ?? "";
    public Brush Tone => Palette.Brush(Code switch { "A" => "added", "D" => "removed", _ => "B8AEFF" });
    public Image Icon => Art.Icon(Kind switch { "目录" => "folder", "源码" => "code", "关卡" => "image", "资产" => "box", "配置" => "sliders", _ => "note" }, 17, "A1ABC3");
    public string State => Included ? "移出提交清单" : "加入提交清单";
    public string Type => Code switch { "A" => "新增", "D" => "删除", "M" => "修改", "R" or "V" => "移动", _ => Code };
    public string Kind => System.IO.Path.GetExtension(Path).ToLowerInvariant() switch { ".umap" => "关卡", ".uasset" => "资产", ".ini" or ".uproject" or ".uplugin" => "配置", ".cs" or ".cpp" or ".h" or ".hpp" => "源码", _ => Path.EndsWith('/') ? "目录" : "文件" };
    public static List<Change> Parse(string raw)
    {
        List<Change> changes = [];
        bool? staged = null;
        foreach (var l in raw.Split('\n'))
        {
            var line = l.TrimEnd();
            if (line.EndsWith(':')) { staged = line == "Changes staged for commit:"; continue; }
            if (staged.HasValue && line.Length > 2 && line[1] == ' ' && char.IsAsciiLetterUpper(line[0]))
                changes.Add(new(staged.Value, line[..1], line[2..].TrimStart()));
        }
        return changes;
    }
}
static class Lore
{
    public static string Exe => Installer.Find() ?? Managed;
    public static string Managed => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "EpicLore", "bin", "lore.exe");
    public static async Task<string> Run(string root, string[] args, CancellationToken token)
    {
        var psi = new ProcessStartInfo(Exe) { UseShellExecute = false, WorkingDirectory = root, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
        psi.Environment["NO_COLOR"] = "1"; psi.Environment["LORE_USER_AGENT"] = "HaniyaLora/1.3";
        foreach (var a in new[] { "--no-pager", "--non-interactive" }.Concat(args)) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new Exception("无法运行 Lore");
        p.StandardInput.Close();
        async Task<string> Capture(StreamReader sr, int max)
        {
            var b = new StringBuilder(); var block = new char[16384]; int n;
            while ((n = await sr.ReadAsync(block).ConfigureAwait(false)) > 0)
            {
                if (b.Length + n > max) { try { p.Kill(true); } catch { } throw new Exception("输出过大，请缩小范围。"); }
                b.Append(block, 0, n);
            }
            return b.ToString().TrimEnd();
        }
        var stdout = Capture(p.StandardOutput, 64 * 1024 * 1024);
        var stderr = Capture(p.StandardError, 32 * 1024 * 1024);
        using var stop = token.Register(() => { try { p.Kill(true); } catch { } });
        await Task.WhenAll(p.WaitForExitAsync(), stdout, stderr).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        var output = stdout.Result; var err = stderr.Result;
        if (p.ExitCode != 0) throw new Exception($"Lore · {p.ExitCode}\n" + (err.Length > 0 ? err : output));
        return output.Length > 0 ? output : err;
    }
    public static string Url(string raw, bool repo)
    {
        var s = raw.Trim().TrimEnd('/');
        if (!Uri.TryCreate(s, UriKind.Absolute, out var u) || u.Scheme is not ("lore" or "lores") || string.IsNullOrEmpty(u.Host) || u.UserInfo != "" || u.Query != "" || u.Fragment != "" || s.Contains("..") || s.Any(char.IsWhiteSpace) || s.IndexOfAny(['\\', '"', '@']) >= 0 || repo != (u.AbsolutePath.Length > 1))
            throw new Exception(repo ? "请填写含仓库名的完整地址，例如 lores://host:41337/MyGame" : "请填写服务器根地址，例如 lores://host:41337");
        return s;
    }
    // A fresh clone may have only the current revision locally.
    public static async Task<string> ReadHistory(Project p, string[] args, CancellationToken token)
    {
        try { return await Run(p.Root, ["--offline", .. args], token); }
        catch (Exception ex) when (ex.Message.StartsWith("Lore · 79\n") && p.Remote != "")
        {
            return await Run(p.Root, args, token);
        }
    }
    public static async Task Bind(Project p, string url, CancellationToken token)
    {
        var original = File.ReadAllText(p.Config);
        if (p.Remote.Length > 0 || !Regex.IsMatch(original, "(?m)^remote_url = \"\"\\r?$")) throw new Exception("仅支持由 Lore 创建、尚未配置远端的标准离线仓库。");
        var status = await Run(p.Root, ["--offline", "status", "--revision-only"], token);
        var id = Regex.Match(status, @"(?m)^Repository ([a-f0-9]{32})").Groups[1].Value;
        if (id == "" || !status.Contains("On branch main revision ")) throw new Exception("请切回 main 分支后再关联远端。");
        var folder = Directory.CreateTempSubdirectory("LoreStudio-");
        try
        {
            await Run(folder.FullName, ["repository", "create", "--id", id, url], token);
            var config = Path.Combine(folder.FullName, ".lore", "config.toml");
            var line = File.ReadLines(config).First(x => x.StartsWith("remote_url = "));
            if (File.ReadAllText(p.Config) != original) throw new Exception("远端已创建，但本地配置已变化。请检查后手动关联。");
            string suffix = Guid.NewGuid().ToString("N");
            File.WriteAllText(p.Config + "." + suffix, original.Replace("remote_url = \"\"", line));
            File.Replace(p.Config + "." + suffix, p.Config, p.Config + "." + suffix + ".bak");
        }
        finally { try { folder.Delete(true); } catch (IOException) { } }
    }
}
