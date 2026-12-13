namespace Studio;

record RemoteState(string Branch, string Local, string Head, string Remote, string Tip, string Raw)
{
    public PersonalBranch? Personal { get; init; }
    public string DisplayBranch => Personal == null ? Branch : Personal.Parent + " 个人备份";
    public bool Same => Head == Tip && Tip.Length > 0;
    public bool Ahead => !Same && Raw.Contains("Local branch is ahead of remote");
    public bool Behind => !Same && Raw.Contains("Local branch is behind remote");
    public string Summary => Same ? Personal == null ? "已同步" : "个人备份已上传，团队版本请另行核对" : Ahead ? "有本地提交待推送" : Behind ? "远端有更新" :
        Remote == "" ? "未找到远端分支" : "分支版本不同，请检查历史";
    public string Versions => $"{DisplayBranch}     ·     本地 R{Local}     /     远端 " + (Remote == "" ? "—" : "R" + Remote);
    public static bool AuthFailure(string raw) => Regex.IsMatch(raw,
        @"(?i)not logged in|not authenticated|unauthenticated|^Lore · 16\b");
    public static RemoteState Parse(string raw)
    {
        // Lore may exit successfully after printing only the offline part of status.
        if (AuthFailure(raw)) throw new Exception("未登录当前仓库\n" + raw);
        var local = Regex.Match(raw, @"(?m)^On branch (.+?) revision (\d+) -> ([a-f0-9]{64})\s*$");
        var remote = Regex.Match(raw, @"(?m)^Remote revision (\d+) -> ([a-f0-9]{64})\s*$");
        bool newBranch = Regex.IsMatch(raw, @"(?i)(branch .*(not found|does not exist|not .*remote)|no remote branch)");
        if (!local.Success || (!remote.Success && !newBranch))
            throw new Exception("无法确认远端版本，请检查服务器连接与项目身份。\n" + raw);
        return new(local.Groups[1].Value, local.Groups[2].Value, local.Groups[3].Value,
            remote.Groups[1].Value, remote.Groups[2].Value, raw);
    }
}

static partial class Lore
{
    public static async Task<RemoteState> Inspect(Project p, CancellationToken ct, string? identity = null)
    {
        string[] options = identity == null ? [] : ["--identity", identity];
        var result = await Run(p.Root, [.. options, "status", "--revision-only"], ct);
        var state = RemoteState.Parse(result);
        return state with { Personal = await PersonalBranch.Read(p, state.Branch, ct) };
    }

    // Only touch top-level keys in the standard config written by Lore.
    static Regex Field(string key) => new($@"(?m)^{key}[ \t]*=[ \t]*""([^""\r\n]*)""[ \t]*(?=\r?$)");
    static string Top(string config) => Regex.Split(config, @"(?m)^[ \t]*\[")[0];
    static string ReplaceField(string config, string key, string line)
    {
        if (Field(key).Matches(Top(config)).Count != 1 || !Field(key).IsMatch(line))
            throw new Exception("无法安全修改仓库配置，请检查 .lore/config.toml 的 " + key + " 字段。");
        return Field(key).Replace(config, _ => line, 1);
    }
    public static string MergeRemote(string original, string generated)
    {
        var top = Top(generated);
        var remote = Field("remote_url").Match(top);
        if (remote.Groups[1].Value == "") throw new Exception("新仓库没有返回服务器地址。");
        var merged = ReplaceField(original, "remote_url", remote.Value);
        var identity = Field("identity").Match(top);
        // The authenticated name can differ from the local author's display name.
        return identity.Success ? ReplaceField(merged, "identity", identity.Value) : merged;
    }
    public static string WithIdentity(string config, string value)
    {
        if (value.Length == 0 || value.Any(char.IsControl) || value.IndexOfAny(['"', '\\']) >= 0)
            throw new Exception("请填写有效的 Lore 登录身份。");
        return ReplaceField(config, "identity", "identity = \"" + value + "\"");
    }
    public static void SaveConfig(Project p, string original, string updated)
    {
        if (original == updated) return;
        string tmp = p.Config + "." + Guid.NewGuid().ToString("N");
        File.WriteAllText(tmp, updated);
        try
        {
            if (File.ReadAllText(p.Config) != original)
                throw new Exception("仓库配置已变更，本次未覆盖。请刷新后检查远端关联。");
            File.Replace(tmp, p.Config, tmp + ".bak");
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
}
