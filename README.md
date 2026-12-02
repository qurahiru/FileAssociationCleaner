# 文件关联清除器 / File Association Cleaner

一个采用白色简洁界面的便携小工具，支持简体中文和 English 即时切换。选择一个文件，确认后清除当前 Windows 账户中同扩展名文件的默认打开关联。

![C#](https://img.shields.io/badge/C%23-.NET_Framework_4.x-512BD4)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D6)

## 使用

1. 在仓库的 Releases 页面下载 `FileAssociationCleaner.exe`，直接运行。
   右上角可以切换“简体中文 / English”，初始语言跟随 Windows 界面语言。
2. 点击“选文件…”，选择要处理的文件类型中的任意一个文件。
3. 核对确认框里的扩展名，点击“确定”。
4. 在资源管理器中检查同类型文件的默认打开方式。旧图标或类型文字仍然存在时，可以关闭相关文件夹后重新打开，或保存工作后重新登录 Windows。

选中 `example.rpa` 后，操作影响当前账户下所有 `.rpa` 文件的默认关联。程序根据最后一个后缀识别类型，例如 `archive.tar.gz` 对应 `.gz`。无扩展名的文件自动跳过。

程序修改注册表中的文件关联设置。所选文件只用于识别后缀，程序不会读取其内容、改名或删除文件。中文扩展名及包含空格的扩展名也可识别。

## 备份与恢复

每次有设置需要清除时，程序会先将相关注册表项导出到以下目录，再执行修改。

```text
%LOCALAPPDATA%\FileAssociationCleaner\Backups\
```

完成操作后，可点击“备份位置”打开对应文件夹。备份通常包含 `FileExts.reg` 和/或 `Classes.reg`。如需恢复，可在原账户中导入对应文件。Windows 对部分默认应用设置有校验，恢复后仍可能需要通过系统“默认应用”页面重新选择应用。

## 支持范围

- 面向 Windows 10 / 11，使用 .NET Framework 4.x 与 WinForms。程序未声明支持 Windows XP。
- 中英切换覆盖主窗口、文件选择器标题、确认内容和状态信息。Windows 原生对话框按钮及系统返回的错误详情遵循系统语言。
- 清除当前用户的 `UserChoice`、`UserChoiceLatest`、扩展名的用户级默认 ProgID，以及匹配的用户级回退候选。
- 保留“打开方式”历史和无关的注册表值。
- Windows 可能回退到系统级默认应用。此时界面会显示仍在使用的应用。
- Windows 的受保护关联可能拒绝修改。程序会显示错误，并保留已经完成的修改前备份。发生部分修改时，可通过备份恢复相关设置。
- 系统查询结果、设置页面和资源管理器缓存偶尔不一致。请用实际双击和系统“默认应用”页面核对结果。
- 程序未做数字签名。

## 从源码构建

在 Windows PowerShell 或 PowerShell 中运行以下命令。脚本调用 Windows 自带的 .NET Framework C# 编译器，无需下载第三方 NuGet 包。

```powershell
.\build.ps1
```

输出文件为 `dist\FileAssociationCleaner.exe`。

运行回归检查可使用以下命令。检查会创建随机的临时扩展名关联，并在结束时清理这些临时注册表项。它会验证扩展名识别、无扩展名排除、备份失败时停止修改、旧版与新版默认选择、回退关联、重复运行和无关设置保留。

```powershell
.\build.ps1 -Test
```

## 文件结构

- `src/Program.cs` — 白色 WinForms 界面、中英切换与选文件流程。
- `src/Associations.cs` — 文件关联查询、备份、清除和 Shell 刷新通知。
- `src/app.manifest` — 当前用户权限与 DPI 设置。
- `src/Cleaner.ico` — 程序图标。
- `tests/SmokeTest.cs` — 临时扩展名回归检查。
- `tools/MakeIcon.cs` — 图标生成源码。

## 技术参考

使用微软提供的注册表和 Shell 接口实现。下列资料用于核对行为，项目未引入第三方文件关联修改脚本。

- [Windows 文件类型与关联](https://learn.microsoft.com/en-us/windows/win32/shell/fa-file-types)
- [QueryCurrentDefault](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-iapplicationassociationregistration-querycurrentdefault)
- [SHChangeNotify](https://learn.microsoft.com/en-us/windows/win32/api/shlobj_core/nf-shlobj_core-shchangenotify)
- [WinForms 源码](https://github.com/dotnet/winforms)

## English

A small, portable Windows utility with a clean white interface and a Simplified Chinese / English language switch. Select a file and confirm its extension to clear the current user's default association for that file type. Files without extensions are skipped. The selected file's contents are untouched. Native Windows dialog buttons and system error details use the system language.

Registry backups are saved before changes under `%LOCALAPPDATA%\FileAssociationCleaner\Backups`. Windows may retain a machine-wide default or block changes to protected associations. Check the resulting behavior in Explorer and Windows Settings. Build on Windows using `.\build.ps1`, or run `.\build.ps1 -Test` to include regression checks.
