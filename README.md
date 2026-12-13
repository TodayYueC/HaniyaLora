# HaniyaLora

用 Windows 原生桌面界面管理 Unreal Engine 项目的 [Lore](https://github.com/EpicGames/lore) 版本历史。可以先在本地提交，等团队服务器就绪后再关联远端并推送。

**[下载 Windows x64 安装包](https://github.com/TodayYueC/HaniyaLora/releases/latest)**　按当前用户安装，内置 .NET 桌面运行时。首次启动时按需下载官方 Lore 客户端。

在 UE 里启用保存时自动备份后，地图可能已经进入个人分支。在「工作区 → 查看已备份文件 → 核对团队版本」可查看哪些文件仍与团队版本不同。要交给队友，在 UE 里点「检入变更」，核对文件后再确认。详见[官方 UE 指南](https://epicgames.github.io/lore/tutorials/getting-started-with-lore-for-unreal-editor/)。

![工作区与变更清单](docs/workspace.png)

## 使用场景

- **项目库**　拖入 `.uproject`，查看引擎版本、资产与关卡占用、大文件列表，或启动 UE。
- **工作区**　按目录筛选改动，右键选择 Diff 或双击文件对比增删行，用表头复选框批量勾选当前列表，按 Ctrl + Enter 核对完整清单并提交。按 Ctrl + P 切换项目。蓝图和关卡的内容对比请在 UE 编辑器中完成。
- **版本与协作**　查询版本和单文件历史，管理分支、文件锁、克隆、同步和推送。可验证及切换项目身份，推送后自动核对远端版本签名。
- **Lore 客户端**　启动时检测本机的 `lore.exe`。在偏好设置中下载或检查官方稳定版，安装前核对 SHA-256。
- **外观**　铂雾、月岩、香槟和烟玫都支持浅色与深色。用顶栏的太阳或月亮图标切换明暗，保留当前主题色。

| 烟玫 · 工作区 | 香槟 · 外观设置 |
| --- | --- |
| ![烟玫深色](docs/night.png) | ![香槟浅色](docs/appearance.png) |

![按需查看 Diff](docs/diff.png)

截图中的 Aurora 为演示工程，路径与统计数据均为示例。

## 从源码运行

需要 Windows x64 和 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)。使用 PowerShell 执行以下命令。

```powershell
git clone https://github.com/TodayYueC/HaniyaLora.git
Set-Location HaniyaLora
./Get-MiSans.ps1
dotnet publish ./HaniyaLora.csproj -c Release -o publish
./publish/HaniyaLora.exe
```

首次构建前请阅读[小米 MiSans 许可协议](https://hyperos.mi.com/font/download)。脚本从小米官方站点下载 MiSans 并核对三种字重的 SHA-256，也可以用 `./Get-MiSans.ps1 -Archive ./MiSans.zip` 指定已下载的官方压缩包。字体随应用内嵌，运行时无需联网获取。

将发布目录复制到其他电脑时，请保留完整目录，并安装 .NET 10 Desktop Runtime。程序使用 WPF，无需 WebView 或 Node.js。

首次使用可先在「偏好设置」检测 Lore，再从「项目库」添加工程。添加工程只会登记路径，创建仓库和推送需要单独操作。首次提交前请检查 `.loreignore` 和待提交列表，排除密钥与本地配置。

详见[使用指南](GUIDE.md)，包括离线仓库接入服务器、忽略规则、历史查询范围和快捷键。服务器需要自行部署。

## 构建安装包

安装 Inno Setup 7.1.1 并将 ISCC.exe 加入 PATH，在仓库根目录运行以下 PowerShell 7 命令。也可以通过 `-Compiler` 指定编译器路径。

```powershell
./installer/Build.ps1
```

安装包和 SHA-256 校验文件位于 `publish/installer`。发布标签 v0.1 对应客户端内部版本 1.3.2。

## 许可与致谢

- HaniyaLora 源码采用 [MIT 许可证](LICENSE)，以 [Haniya Relief UI](https://github.com/TodayYueC/haniya-relief-ui) 的设计规范为基础，使用原生 WPF 绘制。
- 界面使用 [MiSans 字体](https://hyperos.mi.com/font/download)，字体版权归小米所有，适用独立许可。
- [Lore 字标及轨道图形](https://github.com/EpicGames/lore/blob/main/docs/assets/icons/Lore_TM_Black_V1.svg) 来自 Epic Games 的 Lore 项目，附有[上游许可](LORE-LICENSE.txt)。Lore CLI 由用户单独安装。
- HaniyaLora 是独立社区项目，与 Epic Games 无隶属关系。相关名称及商标归各自权利人所有。
