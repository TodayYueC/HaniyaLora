#define Product "HaniyaLora"
#define Version GetVersionNumbersString(Payload + "\HaniyaLora.exe")
#define Repo "https://github.com/TodayYueC/HaniyaLora"
[Setup]
AppId={{14A23BC2-042D-403C-B772-D3174F106753}
AppName={#Product}
AppVersion={#Version}
AppVerName=HaniyaLora 0.1
AppPublisher=TodayYueC
AppPublisherURL={#Repo}
AppSupportURL={#Repo}/issues
AppUpdatesURL={#Repo}/releases
DefaultDirName={localappdata}\Programs\HaniyaLora
DefaultGroupName=HaniyaLora
DisableProgramGroupPage=yes
AllowNoIcons=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern dynamic
SetupIconFile=..\Studio.ico
UninstallDisplayIcon={app}\HaniyaLora.exe
OutputBaseFilename=HaniyaLora-0.1-win-x64-Setup
Compression=lzma2/normal
SolidCompression=yes
VersionInfoVersion={#Version}
VersionInfoCompany=TodayYueC
VersionInfoProductName=HaniyaLora
VersionInfoDescription=HaniyaLora 0.1 Setup
CloseApplications=yes
RestartApplications=no
UsePreviousAppDir=yes
ShowLanguageDialog=auto
DisableWelcomePage=no
[Languages]
Name: "zhcn"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"
[Messages]
zhcn.WelcomeLabel1=安装 HaniyaLora 0.1
zhcn.WelcomeLabel2=为当前用户安装 Unreal Engine 项目版本管理工具。%n%n已包含 .NET 桌面运行时。首次启动会检测 Lore 客户端，如需下载，可在「偏好设置」中安装。%n%n继续前请关闭正在运行的 HaniyaLora。
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
[Icons]
Name: "{userprograms}\HaniyaLora"; Filename: "{app}\HaniyaLora.exe"; WorkingDir: "{app}"; Check: not WizardNoIcons
Name: "{userdesktop}\HaniyaLora"; Filename: "{app}\HaniyaLora.exe"; WorkingDir: "{app}"; Tasks: desktopicon; Check: not WizardNoIcons
[Run]
Filename: "{app}\HaniyaLora.exe"; Description: "{cm:LaunchProgram,HaniyaLora}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent
