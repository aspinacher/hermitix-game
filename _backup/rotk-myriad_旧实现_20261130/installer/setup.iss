; 三国演义·万象书（WanXiangShu）Windows 安装包脚本 — Inno Setup 6
; 编译：ISCC.exe setup.iss  （需本机安装 Inno Setup 6，https://jrsoftware.org/isdl.php）
; 输出：dist/WanXiangShu-setup-win64-0.1.0.exe
; 特性：向导默认可修改安装位置（自定义安装路径） + 开始菜单/桌面快捷方式 + 可选安装后运行

#define MyAppName "三国演义·万象书"
#define MyAppNameEn "WanXiangShu"
#define MyAppVersion "0.1.0"
#define MyAppPublisher "一颗菠菜"
#define MyAppURL "https://gitee.com/aspinacher/hermitix-game"

[Setup]
AppId={{7E3A91C4-2B5D-4F8E-9C1A-WanXiangShu001}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppNameEn}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=no
AllowNoIcons=yes
; 安装位置可自定义：DirPage 默认保留“浏览”按钮，用户可改到任意磁盘/目录
DirExistsWarning=no
OutputDir=..\..\dist
OutputBaseFilename=WanXiangShu-setup-win64-{#MyAppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\WanXiangShu.exe

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Default.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务:"; Flags: unchecked

[Files]
; 主程序 + 资源包（导出层产物，embed_pck=false，两者必须同目录）
Source: "..\game\export\windows\WanXiangShu.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\game\export\windows\WanXiangShu.pck"; DestDir: "{app}"; Flags: ignoreversion
; 绿色版同款说明文档
Source: "..\..\dist\portable_readme.tmp"; DestDir: "{app}"; DestName: "使用说明.txt"; Flags: ignoreversion deleteafterinstall

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\WanXiangShu.exe"
Name: "{group}\卸载 {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\WanXiangShu.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\WanXiangShu.exe"; Description: "立即运行 {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; 仅删程序文件，用户存档（AppData user://）保留
Type: files; Name: "{app}\WanXiangShu.exe"
Type: files; Name: "{app}\WanXiangShu.pck"
Type: files; Name: "{app}\使用说明.txt"