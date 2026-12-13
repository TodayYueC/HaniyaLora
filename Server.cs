namespace Studio;

partial class Shell
{
    void Server()
    {
        string currentServer = current != null && Uri.TryCreate(P.Remote, UriKind.Absolute, out var u) ? u.GetLeftPart(UriPartial.Authority) : "";
        var host = Input(prefs.Server != "" ? prefs.Server : currentServer == "" ? "lores://" : currentServer, "服务器根地址");
        string SaveServer()
        {
            string s = Lore.Url(host.Text, false);
            if (!Trust(s)) return "";
            prefs.Server = s; prefs.Save(); status.Text = "已保存首选地址，未修改项目关联"; return s;
        }
        void Login()
        {
            var s = SaveServer(); if (s == "") return;
            var psi = new ProcessStartInfo(Lore.Exe) { UseShellExecute = true, WorkingDirectory = AppContext.BaseDirectory };
            psi.ArgumentList.Add("login"); psi.ArgumentList.Add(s); Process.Start(psi);
            status.Text = "已启动 Lore 官方登录流程。完成后可浏览仓库。";
        }
        var connection = Box(V(Gap(Txt("HaniyaLora 首选服务器", 16, White, true), 0, 0, 0, 10),
            Gap(Note("填写根地址，例如 lores://studio.example.com:41337。登录凭据由 Lore CLI 管理。"), 0, 0, 0, 16),
            Dock(host, right: Gap(Actions(Btn("保存", "", () => SaveServer()), Btn("登录", "\uE77B", Login),
                Btn("浏览仓库", "\uE8B7", () => { var s = SaveServer(); if (s != "") Op("远端仓库", ["repository", "list", s], false, true, AppContext.BaseDirectory, true); }, 1)), 10))));
        var area = V(Header("服务器", Btn("克隆仓库", "\uE896", Clone)), connection);
        if (current != null)
        {
            var info = V(Gap(Txt("当前项目   /   " + P.Name, 16, White, true), 0, 0, 0, 10));
            if (!P.Repo)
            {
                info.Children.Add(Note("本项目尚未建仓。你可以在工作区创建本地仓库或直接创建远端仓库。"));
                info.Children.Add(Gap(Actions(Btn("前往工作区", "\uE8A7", () => Navigate("工作区"))), 0, 15));
            }
            else if (P.Remote == "")
            {
                info.Children.Add(Gap(Note("当前为本地仓库，可以离线提交。UE 的 Lore 插件登录需要仓库关联的服务器地址，单独保存上方地址不会让编辑器联机。"),0,0,0,10));
                info.Children.Add(Note("为离线仓库创建同 ID 的新远端，并备份本地配置。此操作不会上传提交。请先切回 main 分支。"));
                info.Children.Add(Gap(Actions(Btn("关联新远端", "\uE71B", Bind, 1)), 0, 16));
            }
            else
            {
                info.Children.Add(Note(P.Remote));
                info.Children.Add(Gap(Actions(Btn("检查状态", "\uE72C", () => Op("远端状态", ["status", "--revision-only"], false, true, stop: true)),
                    Btn("同步", "\uE895", Sync), Btn("推送", "\uE898", Push, 1)), 0, 16));
            }
            area.Children.Add(Gap(Box(info), 0, 16));
        }
        area.Children.Add(Gap(Note("修改默认地址不会更改已有仓库的远端。团队部署建议启用受信任的 TLS 证书、身份验证和持久存储。"), 0, 18));
        main.Content = Gap(Scroll(Gap(area, 20, 14, 20, 22)), -20, -14, -20);
        async void Bind()
        {
            try
            {
                var value = Ask("关联新远端", "输入一个尚未使用的仓库地址。此步骤会在服务器上创建空仓库。", "下一步", host.Text.Trim() == "lores://" ? "lores://" : host.Text.TrimEnd('/') + "/" + P.Slug);
                if (value == null) return;
                var url = Lore.Url(value, true); if (!Trust(url)) return;
                if (!Confirm("确认关联", P.Root + "\n→ " + url + "\n将修改 .lore/config.toml 并保留备份。", "创建并关联")) return;
                if (await Do("关联远端", ct => Lore.Bind(P, url, ct), false)) { Log("关联远端", url); Server(); }
            }
            catch (Exception e) { Error(e); }
        }
    }
}
