# RandomDraw 开发、构建与验收指南

本文记录如何从源码复现测试、Release 构建与签名安装包，以及本机实际踩过的工具链问题。安装与使用见 [USAGE.md](USAGE.md)；原始环境探测见 [PHASE0_ENVIRONMENT_REPORT.md](PHASE0_ENVIRONMENT_REPORT.md)。

> **v1.1.0 增补（当前构建流）**：在 v1.0 步骤前增加前端环节（Node v26.13.1）：`cd src\RandomDraw.Glass; npm install; npm test; npm run build` 生成 `src\RandomDraw.App\GlassAssets\`；再执行文中 .NET 测试/打包，把输出改为 `artifacts\RandomDraw_1.1.0.0_x64.msix`。WebView2 必须显式 `CoreWebView2Environment.CreateWithOptionsAsync(null, AppStoragePaths.Root\WebView2, options)` + `EnsureCoreWebView2Async(environment)`（无参会 native crash）；`PublishTrimmed` 保持 `false`。v1.1 最终包 SHA-256 `F7EF823EAE8D779083C53F47E9B1DFF50025E8FB0D50E0A4910241241605B601`；完整实现/验证见 [LIQUID_GLASS_IMPLEMENTATION.md](LIQUID_GLASS_IMPLEMENTATION.md)。以下工具链与签名说明仍然适用，UI 自动化部分描述的是 v1.0 WinUI 控件；v1.1 的 HTML 控件需 `winapp ui search` + 坐标点击（`inspect --interactive` 只见 WebView2 顶层容器）。

## 1. 环境基线

实际用于本次开发的工具（全部安装经过确认的最小工具链）：

| 组件 | 版本 / 位置 |
| --- | --- |
| Windows | Windows 11 专业版 10.0.26200，x64，1920×1080 @96 DPI |
| .NET SDK | 10.0.405（`C:\Program Files\dotnet\dotnet.exe`）；运行时 10.0.16 |
| WinApp CLI | 0.9.0（MSIX `winapp_0.9.0.0_x64__8wekyb3d8bbwe`；`winapp --version`） |
| Windows App SDK | 2.7.2（NuGet 包，非机器级 runtime 假定） |
| Win2D | Microsoft.Graphics.Win2D 1.4.0 |
| SDK BuildTools | Microsoft.Windows.SDK.BuildTools 10.0.28000.3231；Microsoft.Windows.SDK.BuildTools.WinApp 0.9.0 |
| 测试包 | xunit 2.9.3、xunit.runner.visualstudio 3.1.4、Microsoft.NET.Test.Sdk 17.14.1、coverlet.collector 6.0.4 |
| 品牌素材 | Pillow / numpy（本机 DSH Python）；Bahnschrift、Segoe UI Semibold、Microsoft YaHei |

没有安装 Visual Studio、VS Code、WebView 或跨平台 UI 框架。WinApp CLI 0.9.0 在安装时是公开预览版本；WinUI 模板包通过 `winapp new` 按需安装。NuGet 缓存首次 restore 约 1.45 GB。目标框架为 `net10.0-windows10.0.26100.0`，最低系统版本设为 `10.0.17763.0`；实际只在 Windows 11 26200 上验证。

### 必需的系统开关

- **Developer Mode**：已通过管理员脚本设置 `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock` 的 `AllowAllTrustedApps=1`、`AllowDevelopmentWithoutDevLicense=1`（经用户确认）。这是 WinApp / 开发注册所需。
- **本地开发证书信任**：本项目最终安装包使用自签名证书 `CN=RandomDrawDev`；已导入 `Cert:\CurrentUser\TrustedPeople` 与 `Cert:\LocalMachine\Root`。生产和分发前应改用受信任发布者证书。
- 除此之外未改动驱动、GPU 设置、注册表优化项或其他系统调优。

## 2. 首次准备

仓库根目录的 `NuGet.config` 显式指向 nuget.org：

```xml
<configuration>
  <packageSources>
    <clear />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />
  </packageSources>
</configuration>
```

若机器还没有工具链：安装 .NET 10 SDK 与 WinApp CLI，开启 Developer Mode，并确认 `dotnet --list-sdks` 显示 10.0.405、`winapp --version` 显示 0.9.0。`winget` 在本机首次安装 `Microsoft.WinAppCli` 时卡住无输出；最终从官方 GitHub release 下载 `winappcli_x64.msix`，核对 SHA-256 后 `Add-AppxPackage` 成功。.NET SDK 使用微软官方 `dotnet-sdk-10.0.405-win-x64.exe`，静默安装 `/install /quiet /norestart`。

## 3. 运行测试与构建

在仓库根 `RandomDraw\` 中运行：

```powershell
# 68 个单元测试（Core 29 + Rendering 39）
dotnet test tests\RandomDraw.Tests\RandomDraw.Tests.csproj -c Release --nologo -v:minimal

# 完整解决方案 Release 构建
dotnet build RandomDraw.sln -c Release -p:Platform=x64 --nologo -v:minimal

# 只构建应用（0 warning / 0 error，约 2 分钟）
dotnet build src\RandomDraw.App\RandomDraw.App.csproj -c Release -p:Platform=x64 --nologo -v:minimal
```

测试为 68/68 通过，0 失败、0 跳过。最终一次测试输出保存在 [`docs/evidence/final-tests.txt`](evidence/final-tests.txt)。App 的单项目 Release 构建为 0 警告、0 错误；较早的完整解决方案构建存在 2 个来自 `Microsoft.Windows.SDK.NET.dll` / `WinRT.Runtime.dll` 的 IL2104 警告（不是本项目代码错误；`PublishTrimmed=false` 后不应把它当作本项目的裁剪产物）。若完整解决方案构建出现新警告，以该次命令输出为准并记录，不要隐去。

### 测试工程的两个非显然决定

1. `tests\RandomDraw.Tests\RandomDraw.Tests.csproj` 设置了 `<_MSTestEnableParentProcessQuery>false</_MSTestEnableParentProcessQuery>`。在本机受限父令牌下，vstest 默认的父进程存活探测使 testhost 抛出 `System.ComponentModel.Win32Exception (5) ... SetParentProcessExitCallback`；关闭该探测后 68 个测试可靠通过。
2. `RandomDraw.App.csproj` **无条件**设置 `<PublishTrimmed>false</PublishTrimmed>`。模板默认 Release 裁剪会让 Win2D 的 `CanvasControl` 在启动时失败（见 §7），不得为了体积重新开启。

## 4. 签名、安装包与安装循环

证书已经生成并受本机信任。在新环境重新生成时：

```powershell
winapp cert generate --manifest .\src\RandomDraw.App\Package.appxmanifest `
  --output .\artifacts\devcert.pfx --password randomdraw-dev --valid-days 365 --export-cer --json
```

本项目交付的证书指纹 `FDD19D5B1BEA7827BC994872724D03DC6BEFFA3E`，到期 2027-12-26；`artifacts\devcert.cer` 的 SHA-256 为 `5317C66C985ED878E10FBED5D78769B5478201BC05F8485D3B39B7CA91458CF5`。`devcert.pfx` 密码是 `randomdraw-dev`，只用于本地测试，请不要用于生产签名。证书与 MSIX 被根 `.gitignore` 排除，但仍保留在本次交付目录 `artifacts\`。

信任证书（当前机器已做过；需要管理员）：把 `devcert.cer` 加入当前用户 `TrustedPeople` 与 `LocalMachine\Root`。本机曾因 `Import-Certificate` 报“不允许使用 UI”而改用管理员 `certutil -addstore -f Root artifacts\devcert.cer`。若只做本地更新安装，Windows 仍可能因根不受信任而报 `0x800B0109`。

构建并签名 MSIX：

```powershell
winapp package .\src\RandomDraw.App\RandomDraw.App.csproj -c Release --arch x64 `
  --cert .\artifacts\devcert.pfx --cert-password randomdraw-dev `
  --output .\artifacts\RandomDraw_1.0.0.0_x64.msix
```

最终产物：**35,181,881 字节**，构建时间 2026-12-26 16:45:41，SHA-256 `240E8EC1BF6EC1C656ABC3F91721D71C12E46D13FD1A7FF83EC503C0C7ECABD1`，`Get-AuthenticodeSignature` = Valid（`CN=RandomDrawDev`）。每次重建后应重新计算 SHA-256 并更新 README/交付说明。

安装/重装循环（最终验收使用）：

```powershell
Get-Process -Name RandomDraw.App -ErrorAction SilentlyContinue | Stop-Process
Remove-AppxPackage -Package RandomDraw.Desktop_3zq4vsfmbcxh4
Add-AppxPackage -Path .\artifacts\RandomDraw_1.0.0.0_x64.msix
Start-Process explorer.exe -ArgumentList 'shell:AppsFolder\RandomDraw.Desktop_3zq4vsfmbcxh4!App'
```

包身份：`RandomDraw.Desktop`，PFN / AUMID family `RandomDraw.Desktop_3zq4vsfmbcxh4`，FullName `RandomDraw.Desktop_1.0.0.0_x64__3zq4vsfmbcxh4`。上述 `Remove-AppxPackage` 只移除当前用户的测试包；重新安装后 LocalState（设置、历史、遥测）会从空开始。若仅覆盖同版且内容变化的包，`Add-AppxPackage` 可能报 `0x80073CFB`（同身份同版本但内容不同），此时先移除再安装。迭代期间可在重新打包前关闭测试进程。

### 为什么必须用已安装的签名 MSIX 验收

本机 `winapp run` 注册的**松散开发包**（`bin\...\AppX`）获得的进程令牌为 Low Mandatory Level（完整性 0x1000），Microsoft.WindowsAppSDK 的 `ApplicationData.Current` 被拒绝（“拒绝访问”），且写入包 LocalState、LocalCache、`%LOCALAPPDATA%`、`%TEMP%` 都被拒绝，导致 ViewModel 在字段初始化时无法创建存储路径并崩溃；Explorer AUMID 启动同一松散包也一样，直接从 AppX 可执行文件启动则不加载 UI。通过 `winapp package` 生成 developer-signed MSIX 并安装后，进程以 Medium Integrity（0x2000）运行，ApplicationData/LocalState 写入正常，历史和遥测全部可用。**这种 Low Integrity 现象是本机开发注册环境的限制，不是普通用户安装签名 MSIX 时必然出现的问题。**

代码中 `AppStoragePaths` 仍保留多级尝试并在失败时返回不抛出的路径；服务捕获 I/O 错误，使 UI 在无法持久化的环境中至少能启动（仅内存）。这不能替代正常安装版的持久化验收。

## 5. UI 自动化与截图

前提：应用已通过 Explorer 启动并运行（找到 PID 与 HWND）。PowerShell 示例（`winapp` 的 `ui` 命令）：

```powershell
winapp ui inspect -a <pid> --interactive --depth 14 --json |
  Set-Content "$env:TEMP\ui-tree.json" -Encoding utf8
winapp ui invoke PrimaryButton -a <pid> --json
winapp ui get-value ResultValue -a <pid>
winapp ui send-keys 'ctrl+a 11' -a <pid> --via send-input --target MinInput
winapp ui screenshot -a <pid> -w <hwnd> -o .\docs\evidence\release-final-result.png --json
```

要点：

- `inspect --interactive` 的 `windows[0].elements` 是扁平数组；默认非交互检查的 JSON 结构不同，不可用同一路径解析。`--interactive` 只列可交互元素，不含 TextBlock，结果文本可用 `get-value <AutomationId>` 或 LocalState 的 history/telemetry 验证。
- **文本框**：`winapp ui set-value` 对这批 WinUI 3 `TextBox` 不可靠（曾出现显示值与 UIA 值不一致/只第一次生效）；用 `send-keys 'ctrl+a 新值' --via send-input --target <MinInput|MaxInput|CountInput>`。这是自动化工具限制，不代表键盘/鼠标用户不可输入。
- **键盘快捷方式**：`winapp ui send-keys 'ctrl+enter'`、`ctrl+h`、`ctrl+comma`、`esc` 必须带 `--via send-input`；默认 PostMessage 方式不会触发 WinUI `KeyboardAccelerator`。聚焦文本框时应使用 `--target`，不同目标选择器用 UIA 名称或 AutomationId。
- 同名的 `PrimaryButton` / `CloseButton` 会出现在 ContentDialog 内，与主页面 AutomationId 冲突；检查当前模态元素并用 `inspect` 返回的 slug（例如 `btn-primarybutton-0aab`）或可访问名称（如“完成”）操作。
- 截图时若鼠标停在按钮上，可能出现弹窗/工具提示的第二窗口（截图会变宽或出现 tooltip）；用 `-w <hwnd>` 指定主窗口并把指针移出；最终证据使用 `release-final-*.png`（1426×893 的完整主窗截图）。
- `winapp run --json --debug-output` 和 `--detach --debug-output` 是互斥的；`--debug-output` 会阻塞到进程退出并把 first-chance exception/native debug 输出打出来。临时调试不要留在源码；本项目的 `App.xaml.cs` 已清理为干净版本，`App.xaml.cs` 内没有 `OutputDebugString`/日志/硬编码路径。
- `winapp run . -c Debug --arch x64 --detach --devtools off --json` 会让 WinApp 自行构建到其期望的 `bin\...`；`dotnet build -p:Platform=x64` 输出到 `bin\x64\...`，因此交叉使用 `--no-build` 时会找不到 AppxManifest。应用启动后可用 `Get-Process -Name RandomDraw.App` 找 PID。
- 要读取安装版 LocalState：`C:\Users\ksirf\AppData\Local\Packages\RandomDraw.Desktop_3zq4vsfmbcxh4\LocalState\`（`history.json`、`settings.json`、`telemetry\last-animation.json`、`telemetry\animation-history.jsonl`）。`ConvertFrom-Json` 后数组要写成 `@($h)` 再取 `.Count`；直接对管道结果取 `.Count` 在 PowerShell 5.1 会误为 1。

## 6. 素材生成与视觉

`tools\generate_brand_assets.py` 用母版生成 app icon、标题栏 PNG、Windows 磁贴/启动图与预览：

```powershell
& 'C:\Users\ksirf\.dsh\dsh-runtimes\dsh-next-primary-runtime\dependencies\python\python.exe' tools\generate_brand_assets.py
```

（任何带 Pillow、numpy 与所需字体的 Python 都可等价使用。）生成并覆盖 `src\RandomDraw.App\Assets\AppIcon.png`、`AppIcon.ico` 及全部 PNG；`AppIcon.png` 在 csproj 中作为 `<Content Include="Assets\AppIcon.png" />` 纳入输出。预览写到 `docs\evidence\brand-icon-preview.png` 与 `brand-icon-master.png`。设计 token、排版、材质、动效决策与审查见 [DESIGN_SYSTEM.md](DESIGN_SYSTEM.md)。

## 7. 已踩过并定位的坑（避免回退）

| 症状 | 根因 | 处理 |
| --- | --- | --- |
| `dotnet new` / `winapp new`：exit 106，未配置任何 NuGet 源 | 机器 NuGet 全局源为空 | 仓库级 `NuGet.config` 加 nuget.org（不依赖改全局配置） |
| Release 启动即退出，Debug 正常；无事件日志；debug dump 里循环 `80070002`/`80004005` | 模板的 Win2D 与 ILLink 裁剪不兼容 | `<PublishTrimmed>false</PublishTrimmed>` 无条件；保留 ReadyToRun |
| `dotnet test`：Win32Exception (5) at `DefaultEngineInvoker.SetParentProcessExitCallback` | vstest 17.14.1 父进程探测在当前受限令牌失败 | 测试项目 `<_MSTestEnableParentProcessQuery>false</_MSTestEnableParentProcessQuery>` |
| 编译找不到 `FontWeights` | WinUI 3 的 `FontWeights` 在 `Microsoft.UI.Text` | `using Microsoft.UI.Text;`，不是 `Windows.UI.Text` |
| 新 UI 可编译但启动崩溃 `UnauthorizedAccessException`/`No writable application data folder`，无日志文件 | 本机 `winapp run` 松散包在 Low IL 运行，无法创建目录/写 ApplicationData；文件日志被吞 | 用签名的已安装 MSIX 验收（Medium IL）；保存路径逻辑容错；不要靠 `winapp run` 验证历史/设置/遥测持久化 |
| `Add-AppxPackage` 报 0x80073CFB（同版不同内容）或 0x800B0109（不受信任） | 同身版本覆盖规则；本地开发证书未被信任 | 关闭并移除旧包再装；把 devcert 导入当前用户 TrustedPeople 与 LocalMachine Root |
| `winapp ui send-keys ctrl+h` 没反应 | 默认 PostMessage 不触发 KeyboardAccelerator | 加 `--via send-input` |
| `winapp ui set-value` 对 TextBox 不生效 | 该控件/工具的 ValuePattern 行为 | 用 `send-keys 'ctrl+a ...' --via send-input --target ...` |
| 头一次构建/测试报若干 WMC9999/CS 级联错误 | 先修第一个 C# 错误，XAML 编译器随后恢复 | 看 `bin\...\*.log` 或终端首要错误，不逐个修级联 |
| 首次 `winapp package` 报 `Get-AuthenticodeSignature UnknownError` | 根证书尚未受信任 | 管理员导入 Root；最终签名 Valid |
| 历史对话框在有记录时初始焦点落在「清空记录」 | WinUI ContentDialog 首次焦点逻辑抢占；已尝试从 `Opened` 到 `ShowAsync` 前后多次 Focus | **未完全解决**；已记录在 KNOWN_ISSUES，不再声称修复。空历史焦點正确，关闭后焦点恢复主按钮已验证 |

## 8. 证据与重新采样

所有交付截图位于 [`docs/evidence/`](evidence/) 并有索引 [`evidence/README.md`](evidence/README.md)。最终包截图是 `release-final-idle.png`、`release-final-result.png`、`release-final-settings.png`、`release-final-history.png`、`release-history-empty-final.png`；较早的布局证据包括 `release-compact-1280x720.png`。性能原始数字见 [PERFORMANCE.md](PERFORMANCE.md)、`soak-30draws.csv` 与 `phase2-core-benchmark.txt`。不要用已移除的早期中稿/spike 截图或在文案中保留过期数字；新增截图时请沿用上述命名并更新索引。

最终包已经验证到的范围、未验证项与已知债务见 [KNOWN_ISSUES.md](KNOWN_ISSUES.md)、[PROJECT_CONTEXT.md](PROJECT_CONTEXT.md) 与 [PERFORMANCE.md](PERFORMANCE.md)；任务状态见 [TASKS.md](TASKS.md)。
