# RandomDraw · Phase 0 环境检查报告

> 检查时间：2026-12-26 13:02–13:06（UTC+8）  
> 阶段边界：只做 Phase 0。未安装软件、未修改系统设置、未创建工程、未进行渲染或性能基准测试。  
> 检查方式：PowerShell / CIM / 注册表只读查询、DxDiag、文件系统只读检查、包管理器元数据查询、官方文档与 NuGet 元数据核对。

## 1. 结论

1. **这是 Windows 11 原生环境**：Windows 11 专业版 64 位、版本 10.0.26200、交互式桌面会话、DirectX 12 可用。具备在本机开发和运行原生 WinUI 3 应用的操作系统基础。
2. **当前不能直接构建**：没有 .NET SDK、MSBuild/Visual Studio、独立 Windows SDK 或 WinUI 模板；`dotnet --list-sdks` 为空。开发者模式也未发现启用迹象。
3. **本机是较弱的 AMD 核显参考机，不是任务书的 Intel 目标基线**：CPU 为 AMD A8-7650K，GPU 为 AMD Radeon R7 Graphics。内存 8 GB、分辨率 1920×1080 与目标环境一致。它适合做低配置门槛的真实测试机，不能代替 Intel HD 530 / UHD 630 验证。
4. **建议的最小工具链**：.NET SDK 10.0.405 + WinApp CLI 0.9.0（公开预览）+ 开发者模式；不安装 VS Code，不安装完整 Visual Studio。这是 [Microsoft 官方命令行 WinUI 路线](https://learn.microsoft.com/en-us/windows/apps/get-started/start-here)，无需单独安装 Windows SDK 或 MSBuild。是否真正可构建以安装后的首次 Release 构建为准。
5. **没有性能成绩**：目前没有编译产物、渲染代码或帧时间数据，不能宣称任何 FPS、卡顿情况或兼容性。目标 FPS 与实测数据将在后续阶段分开记录。
6. **阶段状态**：Phase 0 检查完成。Phase 1 等待用户确认最小安装方案及开发者模式后再开始。

## 2. 系统与权限

| 项目 | 实测 | 说明 |
| --- | --- | --- |
| 操作系统 | Windows 11 专业版 64 位，10.0.26200，Build 26200 | UEFI，LongPathsEnabled = 1 |
| 机器名 / 主板 | KSIRF / Colorful C.A68M-E PRO V15 | BIOS：AMI 4.6.5，2018-12-27 |
| 当前目录 | `C:\Users\ksirf\Documents\deepseek-harness\default-workspace` | 已有其它项目；不触碰，不把 RandomDraw 混入它们 |
| 计划项目目录 | `C:\Users\ksirf\Documents\deepseek-harness\default-workspace\RandomDraw` | 检查时不存在；本阶段只新增 Phase 0 文档 |
| 会话 | Console，UserInteractive = True，China Standard Time | 有可交互桌面，可使用窗口级 CUA |
| 权限 | 当前进程非管理员 | `Get-AppxPackage -AllUsers` 与预置包查询被拒绝；UAC/系统设置需要用户配合 |
| DSH 权限 | danger-full-access，审批提示关闭 | 可按策略写工作区；不申请提权；不修改注册表、驱动或系统配置 |
| 磁盘 | C: 118.95 GB，可用 20.48 GB；D: 170.09 GB，可用 101.01 GB | 计划工程在 C: |
| Git | 2.56.1.windows.2，`C:\Program Files\Git\cmd\git.exe` | 可用 |
| 包管理器 | winget 1.30.320；App Installer 1.30.319.0 | 可查询 winget 源；尚未安装包 |
| 网络 | api.nuget.org、learn.microsoft.com、winget/GitHub API 可达 | `web_search` 因 DeepSeek 搜索 API 余额不足失败；其它搜索与直接抓取正常 |

## 3. 硬件、图形与显示

### 3.1 CPU、内存、存储

| 项目 | 实测 | 与任务书的关系 |
| --- | --- | --- |
| CPU | AMD A8-7650K Radeon R7，4C+4G 标记；WMI：2 物理核 / 4 逻辑处理器，约 3.29 GHz，L2 4 MB | 不是 Intel Core i5 第六代及以上；属于更弱、更老的参考机 |
| 虚拟化 | HypervisorPresent = True；VBS 状态值 2，SecurityServicesRunning = {0} | 只记录，未修改 |
| 内存 | 2×4 GB DDR3-1333；总物理 7,477,772,288 字节；OS 可见约 7,132 MB；采样时空闲约 3.35 GB | 满足 8 GB 档；空闲内存不算宽裕 |
| 存储 | 工程盘 C: 可用约 20.48 GB | 够用但需控制依赖体积，安装后复核 |

### 3.2 GPU、驱动与 DirectX

| 项目 | 实测 |
| --- | --- |
| 活动 GPU | AMD Radeon(TM) R7 Graphics（集成，PCI\VEN_1002&DEV_1313） |
| 驱动 | 27.20.12029.1000，日期 2020-09-09 |
| DirectX 能力（DxDiag） | DirectX 12；Feature Levels 12_0、11_1、11_0、10_1、10_0、9_x；适配器属性含 D3D11_GRAPHICS、D3D12_GRAPHICS；WDDM 2.1 |
| DxDiag 设备状态 | No Problem；硬件调度 Available/AlwaysOff、Enabled: False |
| 显存 | WMI / 注册表约 1 GiB；DxDiag：专用 990 MB、共享 3565 MB、显示内存 4556 MB；这些都是报告值，未做设备显存配额测试 |
| 其它显示适配器 | GameViewer Virtual Display Adapter 存在；Intel HD Graphics 条目为 Present=False 的幽灵设备，不是活动目标 GPU |
| HDR | 不支持；当前 SDR |

**解读**：有可用的硬件图形加速基础，但驱动较旧、GPU 远低于任务书基线。不能据此推断 Intel 核显表现，也不能只靠 API 能力宣称 Windows Composition 在本机足够流畅；必须在 Phase 1 启动真实窗口、Phase 5/6 实测帧时间与资源占用。

### 3.3 显示与 DPI

- 主显示器 `\\.\DISPLAY1`：1920×1080，32 bpp，当前刷新率 59 Hz；显示器型号 TCL SMART TV，HDMI，原生 1920×1080@60；DxDiag 显示无问题。
- 工作区 1920×1032，任务栏占用 48 像素。
- **DPI 读数不一致，需在 WinUI 窗口内复核**：
  - DPI-aware 进程调用 `GetDpiForSystem()` 返回 **96**；`GetDpiForMonitor()` 的有效 DPI 为 **96×96**；注册表 `AppliedDPI` 为 **96**。
  - DxDiag 文本却写着 “User DPI Setting: 96 DPI (100 percent)”、“System DPI Setting: 144 DPI (150 percent)”、“DWM DPI Scaling: UnKnown”。
  - 因此本报告不把 150% 当作既成事实；Phase 1 必须在真实 WinUI 窗口读取 `XamlRoot.RasterizationScale` / `GetDpiForWindow` 并截图核对，同时设计需覆盖 100% 与 150% 缩放。当前没有窗口，无法最终确认。

## 4. 构建工具链就绪度

| 依赖 / 工具 | 现状 | 判断 |
| --- | --- | --- |
| .NET | 仅有 host/runtime：.NET 8.0.29 x64、Microsoft.NETCore.App 8.0.29、Microsoft.WindowsDesktop.App 8.0.29 | **无 SDK，不能构建** |
| `dotnet --list-sdks` | 空，“No SDKs were found” | 需要安装 SDK |
| Visual Studio / Build Tools | 未发现 `vswhere.exe`、Visual Studio 目录、PATH 中的 MSBuild | 不计划安装 IDE；CLI 路线的 .NET SDK 自带构建引擎 |
| Windows SDK | 未发现 `Windows Kits\10` 或相关环境变量 | CLI 路线按官方文档不需要单独装独立 Windows SDK |
| WinUI 模板 / Windows App SDK 开发包 | 未安装；`%USERPROFILE%\.nuget\packages` 不存在 | 需通过模板包与 NuGet 还原取得 |
| Windows App Runtime | 当前用户已装 2.7.2.0 x64/x86，另有旧版 1.8、1.4、1.2 与 CBS 包 | 有运行时 ≠ 有 SDK/编译工具；旧版运行时已过支持期，不作为开发依据 |
| 开发者模式 | `AppModelUnlock` 存在，但 `AllowAllTrustedApps`、`AllowDevelopmentWithoutDevLicense` 均未发现 | 推断未启用；官方 CLI 路线要求开发者模式 |
| 网络 | NuGet 与 Microsoft Learn HTTP 200；winget show 可查询 | 依赖还原可行，实际首次还原待验证 |

## 5. Skill 支持

- **DSH 支持 Skill 自动发现与按需加载**。实际调用 `skill` 工具成功加载了任务书指定的四个 Skill：
  - `frontend-design` — `C:\Users\ksirf\.agents\skills\frontend-design`
  - `ui-ux-pro-max` — `C:\Users\ksirf\.agents\skills\ui-ux-pro-max`
  - `emil-design-eng` — `C:\Users\ksirf\.agents\skills\emil-design-eng`
  - `impeccable` — `C:\Users\ksirf\.agents\skills\impeccable`
- 同时加载了 `dsh-doc` 与 `computer-use`。已核对目录内 `SKILL.md` 路径与加载结果，不是假装加载。目录中只有这四个用户 Skill。
- 采用原则：以任务书与 Windows 官方文档为先；Skill 作为设计/动效/审查方法使用，不引入 Web 技术栈，不机械叠加规则。`ui-ux-pro-max` 的设计系统搜索与 `impeccable context` 等辅助流程留到对应的 UI 阶段，在真实界面产出前执行并记录结果；当前没有 UI，不能宣称已经做过设计审查。
- 本机 CUA 能力查询结果：Windows、可用交互桌面、窗口级 UI 自动化与截图可用，系统级输入不可用。后续只需窗口级操作，不请求系统输入。

## 6. 已核实的候选版本

| 组件 | 候选版本 | 依据 | 下载体积 |
| --- | --- | --- | --- |
| .NET SDK | **10.0.405**（对应 .NET 10.0.16，LTS，Active） | 官方 release metadata：发布日期 2026-12-08，EOL 2028-11-14；`winget show` 同版本 | 安装器 208.3 MB |
| WinApp CLI | **0.9.0**，x64 MSIX，公开预览 | MS Learn CLI 快速开始；`winget show`，发布日期 2026-12-21 | MSIX 31.4 MB |
| Windows App SDK | **2.7.2** 稳定版 | [官方发布通道](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-channels)与 NuGet 索引；2026-12-08 发布；2.0 线支持至 2027-04-29 | 首次还原时由 NuGet 下载，体积未测 |
| UI / 语言栈 | C# + WinUI 3 + Windows App SDK | [官方 WinUI 命令行指南](https://learn.microsoft.com/en-us/windows/apps/dev-tools/winapp-cli/guides/winui)面向 C# WinUI 给出的流程 | — |

**兼容性边界**：官方文档说明 CLI 路线需要 .NET 10 SDK 或更高、WinApp CLI 0.6+（当前 0.9.0）与开发者模式，模板以 `net10.0-windows...` 为目标框架；NuGet 的 `Microsoft.WindowsAppSDK 2.7.2` 依赖集合完整可解析。上述组合是“有官方依据的候选”，**不是已经验证通过的构建组合**。WinApp CLI 仍是公开预览；若它无法稳定完成构建/运行/打包，将先定位原因并汇报，不在未经同意的情况下改装完整 Visual Studio 或其它大型工具。

以上体积是下载体积，不是安装后磁盘占用。首次 `winapp new` 还会按需拉取官方 WinUI 模板包，首次构建会还原 Windows App SDK 依赖；这些真实占用在安装后记录。当前未安装任何新软件。

## 7. 下一步实施计划（待确认）

### 需用户确认的事项

1. 同意安装 **.NET SDK 10.0.405**（下载约 208.3 MB）和 **WinApp CLI 0.9.0**（下载约 31.4 MB，公开预览）；不安装 VS Code、不安装完整 Visual Studio。
2. 由用户启用 Windows **开发者模式**（设置 → 系统 → 面向开发人员），或明确授权我通过窗口级操作引导开启。安装/开启过程如出现 UAC 或系统提示，由用户确认。
3. 上述确认完成前不开始 Phase 1，不写应用代码、不还原工程依赖。

### 确认后的分阶段门禁

| 阶段 | 工作 | 退出条件 |
| --- | --- | --- |
| 环境补齐 E1 | 安装并核对工具；验证开发者模式；确认 C: 剩余空间 | `dotnet --info` 显示 10.0.405；`winapp --version` 可用；记录实际磁盘占用 |
| Phase 1 工程初始化 | 建解决方案、App/Core/Tests/Benchmarks、依赖固定、最小 WinUI 窗口、首次 Release 构建、启动并截图 | 空白窗口真实启动；Release 构建与基础测试通过；记录 DPI 实际值 |
| Phase 2 随机核心 | 安全随机、Fisher–Yates 不重复抽取、输入边界与异常、独立单元测试与大范围测试 | 随机核心与 UI/动画解耦，测试全部通过，无未解释失败 |
| Phase 3 基础 UI | 主窗口布局、数字网格、范围/数量/模式、单次/连续、历史、重置、键盘焦点 | 核心流程可操作、可中断、可用键盘；开工后做第一次设计审查 |
| Phase 4 设计系统与玻璃材质 | DESIGN_SYSTEM.md、颜色/字体/间距/圆角、分层玻璃、阴影与所有交互状态 | 真实界面截图审查；100%/150% 不破版；问题—组件—方案—结果—遗留可追溯 |
| Phase 5 3D 与动画 | 抬升/下沉/翻转/旋转、结果揭晓、暂停继续、可中断；随机结果先确定 | 动画不决定结果；中断不改变结果；真机录屏/帧数据 |
| Phase 6 性能与适配 | 四档画质、自动检测、手动切换、低配置降级、分配与帧时间优化 | 本机四档实测记录；目标与实测分表；内存无持续增长 |
| Phase 7 验收发布 | 完整功能/视觉/动效/长稳测试、Release、MSIX 安装包、使用说明、已知问题 | 可复现构建；测试与审查证据齐全；未验证的 Intel 设备明确列为未验证 |

每个阶段先构建、测试、修复，再进入下一阶段；同步更新 `PROJECT_CONTEXT.md`、`TASKS.md`、`CHANGELOG.md`。设计系统、视觉与性能细节不提前写死在 Phase 0。

## 8. 证据与限制

- 本报告依赖只读采集与官方元数据；没有 WMI 注册表写入、没有系统配置/驱动修改、没有服务安装。
- DxDiag 在 13:02 生成于临时目录（GBK 编码），已转换文本核对；它列出两个显示适配器，任务相关的是 AMD Radeon R7 Graphics 与虚拟显示适配器。
- DPI、显存数值来自不同接口且部分不一致，已如实标注；最终以 WinUI 运行时读数为准。
- 未测试：WinUI 构建、窗口启动、Windows Composition、GPU 占用、帧率、内存增长、安装包。相关结论留待后续阶段实测。
- 外部检索：`web_search` 工具因 DeepSeek 搜索 API HTTP 402 失败；Exa/Bing/Tavily 多引擎搜索与 `web_fetch` 可用。官方证据：
  - [Build your first WinUI app（2026-12-16）](https://learn.microsoft.com/en-us/windows/apps/get-started/start-here)
  - [Using WinApp CLI with WinUI（2026-12-14）](https://learn.microsoft.com/en-us/windows/apps/dev-tools/winapp-cli/guides/winui)
  - [Windows App SDK release channels](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-channels)
  - [Windows App SDK 2.0 release notes（含 2.7.2）](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-notes/windows-app-sdk-2-0?pivots=stable)
  - [.NET 10 release metadata](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json)（LTS、Active、EOL 2028-11-14、SDK 10.0.405）
  - [Microsoft.WindowsAppSDK 2.7.2 nuspec](https://api.nuget.org/v3-flatcontainer/microsoft.windowsappsdk/2.7.2/microsoft.windowsappsdk.nuspec)
