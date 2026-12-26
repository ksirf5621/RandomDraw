# RandomDraw · Project Context

> 状态日期：2026-12-26（UTC+8）  
> 当前阶段：**Phase 0 / E1 / Phase 1 已完成；开始 Phase 2 随机核心。**

## 产品目标

RandomDraw 是 Windows 11 原生随机抽取应用：C# / WinUI 3 / Windows App SDK。产品要同时成立两件事：**有产品辨识度的精密 3D 数字方块体验**，以及**经真实构建、测量和低配验证的工程质量**。界面以黑、白、灰为主，允许克制的低饱和单色高光；玻璃材质必须有层次并保证可读性。

完整范围（后续阶段逐项验证）：默认 1–44 的自定义范围、数量、单次/连续抽取、不重复/允许重复、重置、暂停/继续动画、结果与历史；键盘与焦点；四档画质与自动性能检测；测试、Release、MSIX 安装包、文档和已知问题。

## 不可违反的约束

- 技术栈是 WinUI 3 / Windows App SDK；不替换为 Avalonia、Tauri、Electron、WebView、React、Tailwind。
- 随机核心独立于 UI 与动画；结果先由安全随机算法确定，动画不能决定或改变结果；中断只影响表现。
- 使用 `RandomNumberGenerator.GetInt32()` 类安全接口；不重复抽取采用 Fisher–Yates 或经过验证的等效算法。
- 不为了性能牺牲核心功能、可访问性或随机正确性；不为视觉效果堆叠模糊、光效和粒子。
- 未经授权不改系统级配置、驱动或注册表。本次只做了用户确认过的开发者模式切换。
- 不虚构构建、测试、FPS 或设备结论；目标与实测分表。当前物理机不是 Intel HD 530 基线，不能外推。
- 用户要求：不安装 VS Code，不安装不需要的大型软件。
- 每阶段更新本文件、`TASKS.md`、`CHANGELOG.md`；每个主要 UI 阶段保留设计审查证据。

## 已验证的工具链与环境

- **主机**：Windows 11 专业版，10.0.26200，x64；交互式桌面；非管理员 DSH 会话（UAC 经用户确认后由系统弹窗授权）。
- **硬件（保守基线）**：AMD A8-7650K（WMI 2 核/4 逻辑处理器）、8 GB DDR3-1333、AMD Radeon R7 核显、驱动 27.20.12029.1000（2020-09-09）、WDDM 2.1、DX12 feature level 12_0；1920×1080 SDR；C: 初始空闲约 20.5 GB、D: 约 101 GB。**不是任务书的 Intel HD 530 设备，也不是当代开发机。**
- **显示与 DPI**：Win32 进程感知为 96 DPI / 100%，主屏有效模式 1920×1080；DxDiag 里“144 DPI (150%)”的旧读数有冲突，后续在应用内用 `GetDpiForWindow` + XamlRoot 再次记录。布局必须对 100% 与 150% 都稳健。
- **.NET SDK**：已装 **10.0.405**（commit 13555f31c6；MSBuild 18.9.25；运行时 10.0.16，LTS，Active，EOL 2028-11-14）；既有 .NET 8 运行时保留。SDK 目录约 423 MB。
- **WinApp CLI**：**0.9.0**（公开预览，x64 MSIX）。从官方 GitHub release 直接下载，SHA-256 与 winget 清单元数据一致，再用 `Add-AppxPackage` 安装。命令在 `%LOCALAPPDATA%\Microsoft\WindowsApps\winapp.exe`。`winget install` 当时无输出超时，已停止并用官方直链完成。
- **Windows App SDK**：**2.7.2** 稳定版（NuGet 固定；Base、WinUI、Runtime 等组件同版本）。
- **模板固定的构建依赖**：`Microsoft.Windows.SDK.BuildTools 10.0.28000.3231`、`Microsoft.WindowsAppSDK 2.7.2`、`Microsoft.Windows.SDK.BuildTools.WinApp 0.9.0`。
- **开发者模式**：经用户确认后以 UAC 提权脚本设置 `HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock`：`AllowAllTrustedApps=1`、`AllowDevelopmentWithoutDevLicense=1`，已非提权回读确认。除此之外未修改系统配置。
- **NuGet**：全局源为空；在仓库根 `NuGet.config` 中只为该项目组配置 nuget.org（`<clear/>` + v3 源），不改全局配置。NuGet 缓存约 1.446 GB（2039 文件）。C: 当前约有 29 GB 空闲（应以 `Get-PSDrive` 为准）。
- **已装 Windows App Runtime**：2.7.2（x64/x86）以及旧版 1.2/1.4/1.8；`winapp run` 负责为打包应用补齐依赖。

## 已构建并运行的基线（Phase 1）

- 官方模板 `winui` 生成的 `src/RandomDraw.App`：WinUI 3、`net10.0-windows10.0.26100.0`、最低 10.0.17763.0、x64、WinExe、自包含裁剪发布。模板命名空间仍为 `RandomDraw_App`（后续重命名）。
- `src/RandomDraw.Core`：类库，目标 `net10.0`；`tests/RandomDraw.Tests`：xUnit 2.9.3，引用 Core。默认 `Class1.cs` / `UnitTest1.cs` 是 Phase 1 占位符，Phase 2 替换。
- `RandomDraw.sln`：App / Core / Tests；支持 Debug/Release、x64/x86/ARM64 配置（App 的 Any CPU 映射到 x86）。
- **构建**：`dotnet build src\RandomDraw.App\RandomDraw.App.csproj -c Release -p:Platform=x64` 成功；首次有 2 条 IL2104 裁剪警告（来自 Windows SDK/WinRT 运行时），后续增量/解决方案构建 0 警告、0 错误。
- **测试**：基线 1 个 xUnit 测试通过（约 23 ms）。`dotnet test tests\RandomDraw.Tests\RandomDraw.Tests.csproj -c Release` 可直接运行。
- **测试运行器已知问题与处理**：testhost 17.14.1 在此受限子令牌环境中打开父进程失败（`Win32Exception (5)`）；测试工程设置官方提供的 `_MSTestEnableParentProcessQuery=false`，仅跳过父进程退出监视，不改发现/执行/断言。详见 `.csproj` 注释。
- **真实启动**：`winapp run . -c Release --arch x64 --detach --devtools off` 成功；AUMID `625F5A81-9E3B-45BA-AE01-B315FA222A8F_1z32rh13vfry6`，首启 PID 12172，响应正常。应用注册/启动依赖开发者模式（未启用前 `winapp run` 的真实报错已记录）。
- **证据**：`docs/evidence/phase1-first-launch.png`（1426×746，模板深色标题栏 + 空白内容）。这是启动证据，不是 UI 设计成果。
- 版本管理：在 `RandomDraw` 目录内使用独立本地 Git 仓库；不触碰工作区父目录的其他项目。

## Skill 状态

- 已通过 DSH 技能目录实际加载：`frontend-design`、`ui-ux-pro-max`、`emil-design-eng`、`impeccable`、`dsh-doc`、`computer-use`。
- Skill 文件位于 `C:\Users\ksirf\.agents\skills\<name>`；Windows 约束优先于其 Web 示例；不用于引入 Web 框架。
- 设计方向、`ui-ux-pro-max` 设计系统检索、`impeccable context`、正式设计审查尚未执行（没有实质 UI 产物前不假装执行）；在 Phase 3/4 执行并记录。
- CUA 曾因设置应用授权请求超时（`APP_ACCESS_TIMED_OUT`）；不重试未获许可的系统设置访问。项目内使用 WinApp CLI 的 UIA 工具做验证。

## 当前风险与未验证项

- WinApp CLI 0.9.0 是公开预览；MSIX 开发证书只适合作本地验证，发布需可信签名。
- 模板清单带有不需要的 `systemAIModels` 能力、占位图标和应用名，需在后续清理并品牌化。
- Win2D 依赖兼容性、Canvas 渲染路径、GPU 帧时间、低画质降级、150% DPI、长稳与 MSIX 安装全部**尚未验证**。
- 当前机器低于任务书 Intel 目标基线；FPS 只记录真实读数，不外推到 HD 530/UHD 630。

## 下一步（立即执行）

1. **Phase 2**：设计并实现随机核心（范围/数量/重复校验、CSPRNG、Fisher–Yates、确定性与可测试接口、结果模型），补齐边界与分布合理性测试、基准工程；构建并跑通测试后才进入 UI。
2. **Phase 3/4**：加载设计指导，确立视觉方向与设计系统；实现主界面、数字方块、抽取控制、设置/历史入口和玻璃材质；做首次正式设计审查。
3. **Phase 5–7**：3D 动效与可中断状态机、四档画质与性能检测、实测与优化、完整验收、Release/MSIX、文档与已知问题。

详细环境事实见 `PHASE0_ENVIRONMENT_REPORT.md`；任务进度见 `TASKS.md`；变更见 `CHANGELOG.md`。
