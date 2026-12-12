# HaniyaLora 1.1.1

适用于 Windows x64 的独立 Lore 桌面客户端。在发布目录双击 **HaniyaLora.exe** 启动。应用使用 .NET 10 桌面运行时，界面由原生 WPF 控件绘制。

## 第一次使用

1. 在「项目库」中选择「添加项目」，选取 .uproject。也可以把工程文件拖入窗口，或用「打开目录」选择已有的 Lore 仓库。
2. 在「偏好设置」中填写新仓库的提交者名称。已有仓库沿用自身配置。
3. 在项目卡片点「启用版本管理」。未部署服务器时选择「创建本地仓库」。已有远端仓库时，使用「克隆仓库」并选择仓库之外的空目录。
4. 检查 .loreignore，尤其是项目私有配置、插件、打包输出、密钥和本地依赖。自动模板只在文件不存在时生成。它排除常见的 UE 缓存、根目录 Binaries 和编译中间文件，保留插件二进制。已经跟踪的文件不会被追溯忽略。
5. 保存 UE 编辑器里的更改，按 F5 扫描。选择文件后暂存，填写说明，点「本地提交」。选择目录可能连带处理子项。「全部暂存」包括搜索条件隐藏的文件。首次提交前建议检查「完整状态」。

若工作目录还没有独立备份，先备份再进行切换分支、同步、合并、反向提交等会修改文件的操作。操作前关闭 UE 编辑器，确认没有遗漏的未提交更改。离线仓库只在本机保存。

## 接入自己的服务器

- 在「服务器」保存根地址，如 `lores://studio.example.com:41337`。使用受信任的 TLS 证书、身份验证和持久存储。要求登录时点「登录」，通过官方 CLI 完成认证。「浏览仓库」会检查服务器访问权限。
- **已有离线历史** 时，先切回 main，在「服务器」点「关联新远端」，提供尚未占用的完整仓库地址，例如 `lores://studio.example.com:41337/MyGame`。客户端会请求创建同 ID 的新远端，在 .lore 中备份原配置，然后写入由官方客户端生成的远端地址。需要服务器允许创建仓库。确认后另行点击「推送」。其他分支需要分别推送。
- **已有远端项目** 请通过克隆接入，不要建同名仓库。若服务器创建成功后本地配置写入中断，先核对仓库 ID 和 .lore/config.toml，再决定如何恢复关联。
- 「同步」更新本地工作文件。「推送」才会上传当前分支的本地提交。更改默认服务器地址不会改写已有仓库。
- 团队协作时，在编辑关卡和资产前进入「文件锁」加锁，完成并推送后释放。权限和锁行为由服务器配置决定。

## 日常操作

- Ctrl + O 添加工程，F5 刷新，Esc 返回项目库。项目卡片右下角可切换项目，移出列表不会删除磁盘文件。
- 工作区支持多选、按路径或文件类型搜索。双击看差异，右键可查历史、复制路径、定位目录和管理锁。UE 二进制文件只展示文件信息，蓝图及关卡内容对比需在编辑器完成。
- 版本历史默认显示最近 500 条，可按版本号或提交说明筛选。单文件历史最多查询 100 条。克隆副本的早期历史可能需要在线获取。
- 分支支持本地创建、切换、合并，以及远端分支浏览。复杂冲突和远端分支检出可使用官方 CLI。反向提交会保留原历史。
- 项目统计按文件字节数计算，范围为 Content、Source、Config、Plugins，跳过重解析点、Binaries 和 Intermediate。最多枚举约 25 万项，不包含 .lore 仓库占用。概览刷新按钮可以清除缓存。
- 顶栏调色板提供铂雾、月岩、香槟和烟玫四种主题色。每种颜色都能选择浅色或深色，顶栏的太阳或月亮按钮只切换明暗。更改立即保存，按 Esc 或点击遮罩关闭面板。旧版曜石会迁移为铂雾深色。外观和最近项目保存在 `%LOCALAPPDATA%\HaniyaLora`。

## Lore 安装与检查更新

启动时检测用户安装目录和 PATH。缺失时「偏好设置」提供「下载最新版」。已安装时点「检查更新」，只有确认后才会安装。网络查询使用 GitHub 的 EpicGames/lore 最新稳定版，下载 Windows x64 客户端并比对 SHA-256。更新前关闭其他 Lore 进程，以免文件被占用。

托管位置为 `%LOCALAPPDATA%\Programs\EpicLore\bin`。替换已有托管版本后可在偏好设置恢复上一版。检查更新仅覆盖 Lore CLI。HaniyaLora 本身和远端服务器分别维护。新开终端后可运行 `lore --version`。

- [Lore 官方发行页](https://github.com/EpicGames/lore/releases/latest)
- [Lore 配置与连接方案](https://epicgames.github.io/lore/reference/lore-cli-config/)
- [官方使用指南](https://epicgames.github.io/lore/tutorials/quickstart/)

## 设计与源码

界面依据 [Haniya Relief UI](https://github.com/TodayYueC/haniya-relief-ui) 的原始色板、浮雕参数、手绘路径和动效规范移植。品牌图形使用 [Epic 的 Lore 字标](https://github.com/EpicGames/lore/blob/main/docs/assets/icons/Lore_TM_Black_V1.svg) 中的轨道形元素。HaniyaLora 是独立客户端。界面使用小米 [MiSans 字体](https://hyperos.mi.com/font/download)，应用已内嵌三种字重。Lore 的许可文件附于交付目录。

源码包解压后，在安装 .NET 10 SDK 的 Windows 设备上先阅读小米字体许可，再使用 PowerShell 运行 `./Get-MiSans.ps1` 获取原版字库，随后运行 `dotnet publish HaniyaLora.csproj -c Release -o publish`。无需 WebView、浏览器或 Node.js。
