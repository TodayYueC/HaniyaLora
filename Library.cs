using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;
namespace Studio;

partial class Shell
{
    void Choose(Project p)
    {
        if (busy) return;
        prefs.Hidden.RemoveAll(x => x.Equals(p.Key, StringComparison.OrdinalIgnoreCase));
        prefs.Paths.RemoveAll(x => x.Equals(p.Key, StringComparison.OrdinalIgnoreCase) || x.Equals(p.Root, StringComparison.OrdinalIgnoreCase));
        prefs.Paths.Insert(0, p.Key); prefs.Active = p.Key; prefs.Save();
        projects = prefs.Projects(); current = p; Navigate("工作区");
    }
    void Add()
    {
        var picker = new OpenFileDialog { Title = "添加 Unreal Engine 项目", Filter = "Unreal 项目 (*.uproject)|*.uproject", CheckFileExists = true };
        if (picker.ShowDialog(this) == true) Choose(Project.Open(picker.FileName));
    }
    void AddRoot()
    {
        var picker = new OpenFolderDialog { Title = "选择 Lore 仓库或项目根目录" };
        if (picker.ShowDialog(this) == true) Choose(Project.Open(picker.FolderName));
    }
    static string State(Project p) => !p.Repo ? "未建仓" : p.Remote == "" ? "本地仓库" : "已关联远端";
    static string Engine(Project p) => p.Entry == "" ? "Lore" : "UE " + (p.Engine.Length is > 0 and < 12 ? p.Engine : "项目");
    async void Reload()
    {
        if (await Do("刷新项目库", async _ => { projects = await Task.Run(prefs.Projects); current = projects.Find(x => x.Key == prefs.Active) ?? projects.FirstOrDefault(); }, false)) Navigate("项目库");
    }
    void Ignore()
    {
        if (current == null) { ShowText("UE 忽略规则", Project.Ignore); return; }
        var file = Path.Combine(P.Root, ".loreignore");
        if (File.Exists(file)) { ShowText("已有 .loreignore", File.ReadAllText(file)); return; }
        var create = Btn("生成文件", "\uE710", () => { }, 1); var dlg = Modal("UE 忽略规则", Dock(Output(Project.Ignore), V(Gap(Note("保存至 " + file + "。保留插件二进制文件，已跟踪的内容不受影响。"), 0, 0, 0, 12))), 700, 560, create);
        create.Click += (_, _) => dlg.DialogResult = true;
        if (dlg.ShowDialog() == true) { P.AddIgnore(); status.Text = "已生成 .loreignore"; if (page == "工作区") Navigate(page); }
    }
    void Setup()
    {
        var offline = Btn("创建本地仓库", "\uE710", () => Create(true), 1);
        var remote = Btn("创建远端仓库", "\uE753", () => Create(false));
        var area = V(Header(P.Name, Btn("项目库", "\uE72B", () => Navigate("项目库")), Btn("打开目录", "\uE8B7", () => Reveal(P.Root))),
            Gap(Box(V(Gap(Txt("为项目启用版本管理", 21, White, true), 0, 0, 0, 9), Note(P.Root),
                Gap(Note("可以先离线提交。服务器就绪后，在「服务器」中为 main 创建同 ID 的远端仓库，随后手动推送。"), 0, 18, 0, 22),
                Actions(offline, remote)), PanelBg, 26), 0, 0, 0, 16),
            Box(V(Dock(Txt("Unreal Engine 忽略规则", 16, White, true), right: Btn("查看规则", "\uE8A5", Ignore)),
                Gap(Note("建仓时若没有 .loreignore，将生成 UE 模板。默认排除 Saved、Intermediate、DerivedDataCache 等目录，保留 Content、Source、Config 和插件二进制文件。"), 0, 8))),
            Gap(Note("已有远端项目请克隆至空目录，避免重复建仓。"), 0, 16), Gap(Actions(Btn("克隆已有仓库", "\uE896", Clone)), 0, 14));
        main.Content = Gap(Scroll(Gap(area, 20, 14, 20, 22)), -20, -14, -20);
    }
    string DefaultUrl() => prefs.Server == "" ? "lores://" : prefs.Server + "/" + (current?.Slug ?? "");
    bool Trust(string url) => !url.StartsWith("lore://", StringComparison.OrdinalIgnoreCase) || new Uri(url).IsLoopback ||
        Confirm("连接未验证的服务器？", "lore:// 不验证服务器证书，gRPC 可能明文传输令牌。建议改用 lores://。仅在可信测试网络内继续。\n" + url, "继续");
    async void Create(bool local)
    {
        try
        {
            var p = P;
            var url = local ? "" : Ask("创建远端仓库", "填写包含新仓库名的 URL。已有项目请使用克隆。", "下一步", DefaultUrl());
            if (url == null) return;
            if (!local) { url = Lore.Url(url, true); if (!Trust(url)) return; }
            if (!Confirm("确认创建仓库", p.Root + "\n" + (local ? "仅在本地创建 .lore，仓库名为 " + p.Slug + "。" : "将在服务器创建空仓库并关联本地目录。\n" + url) + "\n缺少 .loreignore 时生成 UE 模板。本次不提交或上传文件。", "创建")) return;
            await Do("创建仓库", async ct =>
            {
                if (Directory.Exists(Path.Combine(p.Root, ".lore"))) throw new Exception("目录中已有 .lore，请先检查配置。");
                string[] args = local ? ["--offline", "--identity", prefs.User, "repository", "create", "--", p.Slug] : ["--identity", prefs.User, "repository", "create", url];
                Log("建仓", await Lore.Run(p.Root, args, ct));
                if (!File.Exists(Path.Combine(p.Root, ".loreignore"))) p.AddIgnore();
            }, false);
            Navigate("工作区");
        }
        catch (Exception ex) { Error(ex); }
    }
    async void Clone()
    {
        if (!File.Exists(Lore.Exe)) { Navigate("偏好设置"); return; }
        try
        {
            var value = Ask("克隆仓库", "输入完整的仓库 URL，随后选择空文件夹。", "选择目录", DefaultUrl()); if (value == null) return;
            string url = Lore.Url(value, true); if (!Trust(url)) return;
            var pick = new OpenFolderDialog { Title = "选择空目录作为新工作区" };
            if (pick.ShowDialog(this) != true) return; string dir = pick.FolderName;
            if (Directory.EnumerateFileSystemEntries(dir).Any() || Project.Open(dir).Repo) throw new Exception("需要一个位于其他仓库之外的空目录。");
            if (await Do("克隆仓库", async ct => Log("克隆", await Lore.Run(AppContext.BaseDirectory, ["--identity", prefs.User, "clone", url, dir], ct)), false)) Choose(Project.Open(dir));
        }
        catch (Exception ex) { Error(ex); }
    }
}
