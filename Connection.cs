namespace Studio;

partial class Shell
{
    static void SignIn(string address)
    {
        var psi = new ProcessStartInfo(Lore.Exe) { UseShellExecute = true, WorkingDirectory = AppContext.BaseDirectory };
        psi.ArgumentList.Add("auth"); psi.ArgumentList.Add("login"); psi.ArgumentList.Add(address);
        Process.Start(psi);
    }

    static string ProjectAccount(Project p) => p.Identity == "" ? "默认身份" : p.Identity;
    void ConnectedProject(StackPanel info, Project p)
    {
        var heading = Txt("尚未检查", 16, White, true);
        var detail = Note("检查当前分支与服务器上的版本是否一致。");
        var details = Btn("详情", "note", () => { }, 2);
        details.Visibility = Visibility.Collapsed;
        string last = "";
        details.Click += (_, _) => ShowText("Lore 远端状态", last);
        var panel = Dock(V(heading, Gap(detail, 0, 5)), right: details);
        void ShowResult(RemoteState result)
        {
            last = result.Raw;
            heading.Text = result.Summary;
            heading.Foreground = B(result.Same ? Green : Lilac);
            detail.Text = result.Versions + "     ·     " + DateTime.Now.ToString("HH:mm:ss");
            details.Visibility = Visibility.Visible;
            Motion.Enter(panel, 5);
            status.Text = result.Summary + "    " + result.Versions;
        }
        async void Check()
        {
            try
            {
                if (busy || !Trust(p.Remote)) return;
                heading.Text = "正在检查…"; heading.Foreground = B(White);
                detail.Text = "正在读取当前分支的远端版本。"; details.Visibility = Visibility.Collapsed;
                var state = await ReadRemote(p);
                if (state != null) ShowResult(state);
                else { heading.Text = "未确认远端状态"; detail.Text = status.Text; }
            }
            catch (Exception ex) { Error(ex); }
        }
        void LoginHere()
        {
            string address = Lore.Url(new Uri(p.Remote).GetLeftPart(UriPartial.Authority), false);
            if (!Trust(address)) return;
            SignIn(address);
            status.Text = "完成官方登录后，请核对项目身份并检查状态。";
        }
        async void Switch()
        {
            try
            {
                var original = File.ReadAllText(p.Config);
                string? name = Ask("切换项目身份", "填写已在此服务器登录的 Lore 身份。验证通过后才会备份并修改项目配置，历史提交保持原样。",
                    "验证并保存", p.Identity)?.Trim();
                if (name == null || !Trust(p.Remote)) return;
                var updated = Lore.WithIdentity(original, name);
                if (await Do("验证项目身份", async ct =>
                {
                    var state = await Lore.Inspect(p, ct, name);
                    ct.ThrowIfCancellationRequested();
                    Lore.SaveConfig(p, original, updated);
                    Log("验证项目身份", state.Raw);
                }))
                {
                    Server();
                    status.Text = "已验证项目身份    " + name;
                }
            }
            catch (Exception ex) { Error(ex); }
        }

        info.Children.Add(Dock(V(Note(p.Remote), Gap(Txt("项目身份    " + ProjectAccount(p), 14, White, true), 0, 6)),
            right: Actions(Btn("登录此服务器", "db", LoginHere, 2), Btn("切换身份", "sliders", Switch, 2))));
        info.Children.Add(Gap(Rule(), 0, 16, 0, 16));
        info.Children.Add(panel);
        info.Children.Add(Gap(Actions(Btn("检查状态", "refresh", Check), Btn("同步", "download", Sync),
            Btn("推送", "upload", () => PushCurrent(ShowResult), 1)), 0, 18));
    }

    async Task<RemoteState?> ReadRemote(Project p)
    {
        RemoteState? result = null;
        bool ok = await Do("检查远端状态", async ct =>
        {
            result = await Lore.Inspect(p, ct);
            Log("远端状态", result.Raw);
        });
        return ok ? result : null;
    }

    void Push() => PushCurrent(null);
    async void PushCurrent(Action<RemoteState>? display)
    {
        try
        {
            var p = P;
            string config = File.ReadAllText(p.Config);
            if (busy || p.Remote == "" || !Trust(p.Remote)) return;
            var before = await ReadRemote(p);
            if (before == null) return;
            display?.Invoke(before);
            if (before.Same || before.Behind)
            {
                var reason = before.Same && before.Personal != null ? "要让团队获取这些修改，请在 UE 点击「检入变更」。" : before.Same ? "本地和远端版本一致，没有需要推送的提交。" : "请保存工作文件，检查本地改动后再同步。";
                status.Text = before.Summary;
                if (display == null || before.Behind)
                    Modal(before.Summary, V(Txt(before.Versions, 15, White, true), Gap(Note(reason), 0, 12))).ShowDialog();
                return;
            }
            if (!Confirm("推送当前分支", p.Name + "   /   " + ProjectAccount(p) + "\n" + p.Remote +
                "\n\n" + before.Versions + (before.Personal == null ? "\n将上传该分支尚未推送的提交，不包含未提交的修改。" : "\n只上传个人备份。要交给团队，请在 UE 点击「检入变更」。"), "推送")) return;
            if (!await Do("推送 " + before.DisplayBranch, async ct =>
            {
                if (File.ReadAllText(p.Config) != config) throw new Exception("项目配置已更改，请重新检查状态。");
                var local = await Lore.Run(p.Root, ["--offline", "status", "--revision-only"], ct);
                if (!local.Contains($"On branch {before.Branch} revision {before.Local} -> {before.Head}"))
                    throw new Exception("本地分支或版本已更改，请重新检查状态。");
                Log("推送", await Lore.Run(p.Root, ["push", "--", before.Branch], ct));
            }, false)) return;
            var after = await ReadRemote(p);
            if (after == null)
            {
                status.Text = "推送命令已执行，未能复核远端，请重新检查状态。";
                return;
            }
            display?.Invoke(after);
            bool verified = after.Branch == before.Branch && after.Tip == before.Head;
            status.Text = verified ? $"已推送并验证    {before.DisplayBranch}    R{before.Local}" : "远端版本与预期不同，请检查历史。";
            if (!verified || display == null)
                Modal(status.Text, V(Txt(p.Name, 16, White, true), Gap(Note(after.Versions), 0, 10))).ShowDialog();
        }
        catch (Exception ex) { Error(ex); }
    }
}
