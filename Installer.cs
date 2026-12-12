using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
namespace Studio;

record Release(Version Number, string Url, string Digest, long Length);
static class Installer
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromMinutes(5), DefaultRequestHeaders = { { "User-Agent", "HaniyaLora/1.1" } } };
    public static string? Find()
    {
        if (File.Exists(Lore.Managed)) return Lore.Managed;
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            var d = dir.Trim().Trim('"');
            if (Path.IsPathFullyQualified(d) && !d.StartsWith(@"\\") && File.Exists(Path.Combine(d, "lore.exe"))) return Path.Combine(d, "lore.exe");
        }
        return null;
    }
    public static async Task<string> VersionText(string exe, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(10000);
        using var p = Process.Start(new ProcessStartInfo(exe, "--version") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe)!, RedirectStandardOutput = true, RedirectStandardError = true })!;
        using var stop = timeout.Token.Register(() => { try { p.Kill(true); } catch { } });
        var reply = await p.StandardOutput.ReadToEndAsync(timeout.Token); await p.WaitForExitAsync(timeout.Token);
        var m = Regex.Match(reply, @"^lore (\d+\.\d+\.\d+)");
        if (p.ExitCode != 0 || !m.Success) throw new Exception("当前 Lore 客户端无法启动。");
        return m.Groups[1].Value;
    }
    public static async Task<Release> Latest(CancellationToken ct)
    {
        using var response = await http.GetAsync("https://api.github.com/repos/EpicGames/lore/releases/latest", ct);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(ct));
        var tag = doc.RootElement.GetProperty("tag_name").GetString()!;
        if (!Regex.IsMatch(tag, @"^v\d+\.\d+\.\d+$")) throw new Exception("无法确认最新稳定版。");
        var filename = $"lore-{tag}-x86_64-pc-windows-msvc.zip";
        var asset = doc.RootElement.GetProperty("assets").EnumerateArray().First(x => x.GetProperty("name").GetString() == filename);
        var sha = asset.GetProperty("digest").GetString() ?? "";
        var length = asset.GetProperty("size").GetInt64();
        if (!Regex.IsMatch(sha, "^sha256:[0-9a-f]{64}$") || length <= 0 || length > 500000000) throw new Exception("官方文件缺少校验信息。");
        return new(Version.Parse(tag[1..]), $"https://github.com/EpicGames/lore/releases/download/{tag}/{filename}", sha[7..], length);
    }
    public static async Task<byte[]> Download(Release release, IProgress<int> progress, CancellationToken ct)
    {
        const int chunk = 1048576;
        var data = new byte[release.Length];
        long done = 0;
        await Parallel.ForEachAsync(Enumerable.Range(0, (int)((release.Length + chunk - 1) / chunk)), new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = 6 }, async (i, token) =>
        {
            int start = i * chunk, limit = Math.Min(data.Length, start + chunk);
            for (int pass = 0; ; pass++)
            {
                try
                {
                    using var limitTime = CancellationTokenSource.CreateLinkedTokenSource(token); limitTime.CancelAfter(TimeSpan.FromMinutes(2));
                    using var msg = new HttpRequestMessage(HttpMethod.Get, release.Url);
                    msg.Headers.Range = new RangeHeaderValue(start, limit - 1);
                    using var result = await http.SendAsync(msg, HttpCompletionOption.ResponseHeadersRead, limitTime.Token);
                    result.EnsureSuccessStatusCode();
                    if (result.Content.Headers.ContentRange?.From != start || result.Content.Headers.ContentRange?.To != limit - 1) throw new IOException("下载分段校验失败。");
                    using var stream = await result.Content.ReadAsStreamAsync(limitTime.Token);
                    await stream.ReadExactlyAsync(data.AsMemory(start, limit - start), limitTime.Token);
                    progress.Report((int)(Interlocked.Add(ref done, limit - start) * 100 / release.Length)); break;
                }
                catch (Exception) when (pass < 2 && !token.IsCancellationRequested) { await Task.Delay(1000, token); }
            }
        });
        return data;
    }
    public static async Task<string> Install(Release release, byte[] data, CancellationToken ct, string? destination = null)
    {
        if (!Convert.ToHexString(SHA256.HashData(data)).Equals(release.Digest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("SHA-256 校验不匹配，安装已取消。");
        var exe = destination ?? Lore.Managed; var home = Path.GetDirectoryName(exe)!;
        Directory.CreateDirectory(home);
        string staging = Directory.CreateDirectory(Path.Combine(home, "stage-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
            foreach (var name in new[] { "lore.exe", "LICENSE.txt", "THIRD-PARTY-NOTICES.txt" })
            {
                var file = zip.Entries.SingleOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (file == null || file.Length > 650000000) throw new Exception("压缩包内容不符合预期。");
                file.ExtractToFile(Path.Combine(staging, name));
            }
            string fresh = Path.Combine(staging, "lore.exe");
            string v = await VersionText(fresh, ct); if (v != release.Number.ToString()) throw new InvalidDataException("版本与发布标签不一致。");
            ct.ThrowIfCancellationRequested();
            foreach (var n in new[] { "LICENSE.txt", "THIRD-PARTY-NOTICES.txt" }) File.Copy(Path.Combine(staging, n), Path.Combine(home, n), true);
            if (File.Exists(exe)) File.Replace(fresh, exe, exe + ".previous");
            else File.Move(fresh, exe);
            if (destination == null)
            {
                using var key = Registry.CurrentUser.OpenSubKey("Environment", true);
                string path = (string?)key?.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames) ?? "";
                if (!path.Split(';').Contains(home, StringComparer.OrdinalIgnoreCase))
                    key?.SetValue("Path", home + ";" + path, RegistryValueKind.ExpandString);
            }
            return v;
        }
        finally { try { Directory.Delete(staging, true); } catch (IOException) { } }
    }
}
partial class Shell
{
    async void CheckLore(bool download)
    {
        var stateLine = updateStatus;
        await Do("检测 Lore", async ct =>
        {
            string? path = Installer.Find();
            version = "未安装";
            if (path != null) { try { version = await Installer.VersionText(path, ct); } catch (Exception) when (!ct.IsCancellationRequested) { version = "不可用"; } }
            if (!download) { stateLine.Text = path ?? "未找到 Lore，点击下载最新版。"; return; }
            var latest = await Installer.Latest(ct);
            if (Version.TryParse(version, out var installed) && installed >= latest.Number)
            {
                stateLine.Text = $"已是最新版本   ·   {version}"; return;
            }
            var decision = Confirm("安装 Lore " + latest.Number, "来源为 EpicGames/lore 官方稳定版。\n下载后验证 SHA-256，再安装到当前用户目录。已有托管版本会备份，其他位置的 Lore 保持原样。\n\n" + Lore.Managed, "下载并安装");
            if (!decision) return;
            var report = new Progress<int>(n => { status.Text = "下载 Lore     " + n + "%"; });
            var bytes = await Installer.Download(latest, report, ct);
            cancel.Visibility = Visibility.Collapsed; status.Text = "校验文件并安装";
            version = await Installer.Install(latest, bytes, ct);
            stateLine.Text = "已安装 " + version;
        });
        var info = stateLine.Text; Sidebar(); Preferences(); updateStatus.Text = info;
    }
    TextBlock updateStatus = Txt("");
    async void Rollback()
    {
        if (!Confirm("恢复上一版 Lore", "将用上次更新前的文件替换当前 CLI，请先关闭其他 Lore 进程。", "恢复上一版")) return;
        await Do("恢复上一版", async ct =>
        {
            var path = Lore.Managed; var bak = path + ".previous"; var prev = await Installer.VersionText(bak, ct);
            File.Replace(bak, path, path + ".replaced"); version = prev;
        }, false);
        Sidebar(); Preferences();
    }
}
