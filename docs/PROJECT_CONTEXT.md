# RandomDraw · Project Context

> 状态日期：2026-12-26（UTC+8）  
> 当前状态：**Phase 0–7 的本机开发与交付已完成**。签名 MSIX 已构建、安装并实测；设计、架构、开发、性能、使用说明和已知问题均已落盘。未达成的目标与未验证的设备边界保留在 `KNOWN_ISSUES.md` 与 `PERFORMANCE.md`，没有用“已完成”掩盖它们。
>
> **v1.1.0 Liquid Glass Edition（当前交付，2026-12-26 晚）**：按用户要求实际使用 `liquid-glass-react` 1.1.1；新界面为 WinUI 3 宿主 + 全窗口不透明 WebView2 + React 19，C# 保持随机/业务权威。最终包 `RandomDraw_1.1.0.0_x64.msix`（35,325,876 字节，SHA-256 `F7EF823EAE8D779083C53F47E9B1DFF50025E8FB0D50E0A4910241241605B601`）已干净安装并验证抽取 29、重启后历史保留；.NET 68/68 + 前端 5/5 测试通过。真实 WebView rAF 约 46 fps（未达 60）；Win2D 字盘不再显示；完整说明见 [LIQUID_GLASS_IMPLEMENTATION.md](LIQUID_GLASS_IMPLEMENTATION.md) 与 [LIQUID_GLASS_PROGRESS.md](LIQUID_GLASS_PROGRESS.md)。本文以下内容主要是 v1.0 基线，v1.1 现状以新文档为准。

## 产品与最终结果

RandomDraw 是 Windows 11 原生随机抽取桌面应用，使用 C#、WinUI 3、Windows App SDK 2.7.2 与 Win2D 1.4.0。设计方向「Meridian Case / 子午字盘」把夜间交通仪表和活字字盘的气质结合：深色分层玻璃、石墨数字方块、瓷白选中面、一条低饱和黄铜色刻度。

已实现并验收：默认 1–44 的自定义范围、自定义数量（输入与步进）、单次与连续抽取、不重复/允许重复、重置本轮、暂停/继续、直接揭晓、Esc 跳过、结果区、复制、历史上限 100 条与清空确认、设置对话框与四档画质（Lite/Balanced/High/Ultra 的正式名称为 **轻量 / 均衡 / 高画质 / 极致**）、自动推荐、减少动效、键盘快捷键、品牌图标与安装包。随机核心独立于 UI/动画；结果在动画开始前确定并冻结，中断只影响呈现。

## 不可违反的约束（仍然有效）

- 技术栈固定为 WinUI 3 / Windows App SDK；没有使用 Avalonia、Tauri、Electron、WebView、React 或 Tailwind。
- 随机核心独立于 UI 与动画；使用 `RandomNumberGenerator.GetInt32()`，不重复模式采用原地 Fisher–Yates 游标；动画不能决定或改变结果。
- 设计以黑、白、灰为主，仅用克制黄铜强调；不为“高级感”堆叠霓虹、模糊、粒子。没有用性能借口删掉核心功能。
- 不虚构构建、测试、FPS、设备结论；目标与实测分开。
- 系统级修改仅限用户确认的两项：开启 Windows Developer Mode；信任本地测试证书。没有改驱动、GPU 设置或其他系统调优。
- 用户要求不安装 VS Code，不装不需要的大型软件：本机只补了 .NET SDK 10.0.405 与 WinApp CLI 0.9.0；没有 Visual Studio/VS Code。
- 每个阶段文档：本文件、`TASKS.md`、`CHANGELOG.md`；设计审查见 `DESIGN_SYSTEM.md`。

## 最终交付与身份

| 项目 | 值 |
| --- | --- |
| 应用版本 / 包身份 | 1.0.0.0 / `RandomDraw.Desktop_1.0.0.0_x64__3zq4vsfmbcxh4`，AUMID `RandomDraw.Desktop_3zq4vsfmbcxh4!App` |
| 安装包 | `artifacts\RandomDraw_1.0.0.0_x64.msix`，35,181,881 字节，构建于 2026-12-26 16:45:41 |
| SHA-256 | `240E8EC1BF6EC1C656ABC3F91721D71C12E46D13FD1A7FF83EC503C0C7ECABD1` |
| 签名 | `CN=RandomDrawDev`，`Get-AuthenticodeSignature` Valid；本地自签名证书，非生产发布者 |
| 证书 | `artifacts\devcert.cer` / `devcert.pfx`（密码 `randomdraw-dev`，仅本地测试），指纹 `FDD19D5B1BEA7827BC994872724D03DC6BEFFA3E` |
| 已安装验证 | 本机 `RandomDraw.Desktop` Developer 包，Medium Integrity；Explorer 启动与 LocalState 持久化实测可用 |
| 自动化测试 | **68/68 通过**（Core 29 + Rendering 39），0 失败、0 跳过；`docs/evidence/final-tests.txt` |
| 主要文档 | `README.md`、`USAGE.md`、`DESIGN_SYSTEM.md`、`ARCHITECTURE.md`、`DEVELOPMENT.md`、`PERFORMANCE.md`、`KNOWN_ISSUES.md`、本文件、`TASKS.md`、`CHANGELOG.md`、`docs/evidence/README.md` |
| 最终截图 | `docs/evidence/release-final-idle.png`、`release-final-result.png`、`release-final-settings.png`、`release-final-history.png`、`release-history-empty-final.png` |

交付时的本机 LocalState 有最后一轮冒烟抽取的 1 条历史（结果 13），默认设置未保存（Auto / ReduceMotion=false）。应用进程可能仍在运行，关闭窗口即可。

## 工具链与环境（已验证）

- **主机**：Windows 11 专业版 10.0.26200 x64；交互式桌面；非管理员 DSH 会话（UAC 经用户确认后授权）。
- **硬件**：AMD A8-7650K Radeon R7，4 逻辑处理器（WMI 2 物理核）；2×4 GB DDR3-1333（总物理 7.48 GB）；活动 GPU AMD Radeon(TM) R7 Graphics，驱动 27.20.12029.1000（2020-09-09），WDDM 2.1，DX12 feature level 12_0；1920×1080@59 Hz；有效 DPI 96（1x）。**这不是任务书的 Intel HD Graphics 530 / UHD 630 基线。**
- **.NET**：安装 SDK **10.0.405**（MSBuild 18.9.25，运行时 10.0.16 LTS，EOL 2028-11-14），原 .NET 8 运行时保留。官方安装包 SHA-256 核对后静默安装，exit 0。
- **WinApp CLI**：**0.9.0**（公开预览），官方 MSIX 下载、SHA-256 核对、`Add-AppxPackage` 安装；`winget install` 首次无输出超时后采用官方直链。命令在 `%LOCALAPPDATA%\Microsoft\WindowsApps\winapp.exe`。
- **NuGet**：模板 restore 前全局源为空，导致 `winapp new` exit 106；在仓库根 `NuGet.config` 中局部配置 nuget.org，未改全局配置。NuGet 缓存约 1.446 GB。
- **依赖版本**：Windows App SDK 2.7.2；Win2D 1.4.0；Microsoft.Windows.SDK.BuildTools 10.0.28000.3231；BuildTools.WinApp 0.9.0；xunit 2.9.3 / runner 3.1.4 / Test SDK 17.14.1 / coverlet 6.0.4。
- **系统开关**：经用户确认开启 Developer Mode（`AppModelUnlock` 两 DWORD 置 1）并信任开发证书（CurrentUser TrustedPeople + LocalMachine Root）。详见 `DEVELOPMENT.md`。
- 详细 Phase 0 环境探测与冲突读数（DxDiag 144 DPI vs 有效 96 DPI）见 `PHASE0_ENVIRONMENT_REPORT.md`；有效值 96 DPI 后续在 Win32/窗口测量中复核。

## 架构与实现摘要

- `RandomDraw.Core`（net10.0，无第三方依赖）：`DrawRequest` / `DrawResult` / `DrawMode` / `DrawErrorCode` / `DrawValidationException`、`DrawRules`、`IRandomSource`、`CryptoRandomSource`、线程安全 `RandomDrawSession`。范围 1..1,000,000 个值，数量 1..10,000；不重复池跨次延续，允许重复逐值独立采样；非法或剩余不足请求在消耗前拒绝。详见 `ARCHITECTURE.md`。
- `RandomDraw.Rendering`（net10.0 classlib）：`TileLayout`（固定 11 列、最多 44 槽）与 `TransitTimeline`（结果已冻结的纯时间函数；扫光/两次翻面/抬升/铜刻度；`cosmeticSeed` 仅装饰，不影响结果）。39 个测试，连同 Core 共 68 个。
- `RandomDraw.App`（WinUI 3 + Win2D）：`MainViewModel`（Idle/Rolling/Paused/Revealed 状态、输入校验、轮次规则、历史、设置、有效档位、自适应降档）；`DrawAnimator`（CompositionTarget.Rendering + Stopwatch、节流、暂停/跳过、帧节拍报告）；`TilePlateRenderer`（Win2D 统一画布：立体字块、阴影、渐变、抬升/翻面、铜刻度、扫光、光尘）；服务（Settings/History/Telemetry、HardwareProbe、AppStoragePaths）；`Themes/Design.xaml` 与完整 `MainPage`/`MainWindow`。
- 打包：WinApp CLI `winapp package` 生成签名 MSIX；证书/安装包在 `artifacts/`（被 .gitignore 排除但保留在交付目录）。

## 设计系统与交付证据

- 视觉：深色「子午字盘」；色板 token 见 `DESIGN_SYSTEM.md`（如底色 `#0C0E10`、Signal Brass `#C4AB84`、瓷白表面 `#F5F2EB→#DBD7CE`）；UI 字体 Segoe UI Variable / Microsoft YaHei UI，数字 Bahnschrift SemiBold。
- 布局：1440×900 默认；左主舞台 + 右控制栏（336，紧凑 312）；已验证 1280×720 紧凑布局；未验证更小尺寸与 125%/150% DPI。
- 四档：Lite（静态、2 层阴影、无光效）/ Balanced（静态、3 层）/ High（实时 Acrylic、4 层、光扫）/ Ultra（实时 Acrylic、5 层、光扫+Dust 12）。当前机器自动推荐 Balanced。
- 设计审查记录（5 轮，包含问题、文件、方案、结果、遗留）在 `DESIGN_SYSTEM.md`；最终品牌母版/预览在 `docs/evidence/brand-icon-*.png`。
- 四个指定 Skill（frontend-design、ui-ux-pro-max、emil-design-eng、impeccable）已通过 DSH 实际加载；设计研究草稿 `docs/design-research-draft.md` 由子代理产出（声明其未构建/未做 UI 自动化）。草稿是参考，最终实现与审查由主代理完成，权威为 `DESIGN_SYSTEM.md` 与设计资源代码。

## 实测结果（简版，详见 PERFORMANCE.md）

- 60 目标档实际 UI 线程帧节拍均值约 **17.0–17.6 ms（约 57–59 fps）**，单次最大间隔 30–60 ms；**没有达到严格 60 fps**。Lite 约 34.5 ms/帧（约 29 fps，符合 30 上限）。这些是 `CompositionTarget.Rendering` 回调节拍，**不是 GPU 时间戳**。
- Balanced/High/Ultra 均在本机手动切换并实测；Ultra 三连抽、暂停后继续、跳过、Esc 均生成报告；`WasAdaptivelyReduced` 在全部样本中为 false（自动降档未被真实慢帧触发）。
- 30 连抽（约 2 分钟）：30/30 成功，历史 31 条；工作集 146.5→峰值 155.1→150.7 MB；私有 67.1→峰值 74.9→69.9 MB；CPU 3.7→23.0 s；句柄 974→984；线程 26→30；未见单调内存增长，但非长时老化。
- Core 微基准：默认不重复单抽 0.925 µs / 106.2 B；44 个整轮 0.364 µs/值；1,000,000 范围不重复抽 10 约 3.73 ms/轮、4,000,365 B/轮；允许重复 10,000 个 0.380 µs/值。详见 `evidence/phase2-core-benchmark.txt`。
- 最终包冒烟：安装后 PID 352，Ctrl+H 空历史初始焦点「完成」；Ctrl+Enter 抽得 13（历史 1 条，遥测 Balanced 84 帧/17.666 ms 均值/最大 32.696 ms）；设置开关可开合。最终 `dotnet test` 68/68。
- 已复测 UI：默认/自定义范围与数量、允许重复与不重复的边界/耗尽提示、暂停/继续（逐字节相同暂停帧）、直接揭晓、Esc 跳过、重置确认、历史清空/取消/确认、四档切换、减少动效、Ctrl+Enter/Ctrl+H/Ctrl+,/Esc、单值复制、1280×720 紧凑布局、新标题栏图标、关闭 Settings/History 后焦点恢复主按钮。

## 关键决策与踩坑记录

1. **Win2D 需要关闭裁剪**：模板 Release 默认 `PublishTrimmed=true` 使 `CanvasControl` 启动崩溃（调试转储 `80070002`/`80004005`，Debug 正常）。最终无条件 `PublishTrimmed=false`，`PublishReadyToRun=true` 保留；MSIX 约 35 MB。
2. **测试 host 兼容**：vstest 父进程探测在当前受限令牌下报 `Win32Exception (5)`；测试工程设 `_MSTestEnableParentProcessQuery=false`，不影响发现/执行/断言。
3. **本机 `winapp run` 开发包为 Low Integrity**：无法写 ApplicationData/LocalState/用户临时目录，导致真实崩溃和不可持久化；改用签名 MSIX（Medium Integrity）后全部正常。这是本机 DSH/开发注册激活环境的限制，不是普通已安装应用的问题。`AppStoragePaths` 仍保留不抛异常的降级路径，服务吞 I/O 失败以确保 UI 至少能启动。
4. **模板清理**：清单身份改为 `RandomDraw.Desktop`/`CN=RandomDrawDev`；移除 `systemAIModels` 能力；应用标题图标替换为自绘品牌 7 字牌整套素材；`PublishTrimmed` 修正见上。
5. **首次打包**：证书需导入 Root 才能让 MSIX 验签有效；`winapp package` 首次输出约 34.89 MB，最终 35.18 MB。`artifacts` 不入 Git。
6. **`MainViewModel.Changed` 是 `Action`**，处理函数无参数；`KeyboardAccelerator` 没有 `Tag`，用字典映射；`FontWeights` 使用 `Microsoft.UI.Text`。这些编译期教训已记录在 `DEVELOPMENT.md`。

## 已知问题与未验证（不隐藏）

- **已填充历史记录时，History 对话框初始键盘焦点仍落在「清空记录」**（空历史时正确落在「完成」）。尝试 Opened/定时 Focus/ShowAsync 后多次 Focus 均未彻底修复，最终作为已知 UX 债保留；清空有二次确认，关闭后焦点恢复主按钮，Ctrl+H/Ctrl+Enter 正常。详见 `KNOWN_ISSUES.md`。
- 对话框底部按钮实测仍为 32 px 高（设计目标 44 px），属于低优先视觉债；硬件摘要在窄对话框换行略生硬。
- **未在 Intel HD 530 / UHD 630、125%/150% DPI、1366×768 或更小窗口实测**；不能宣称兼容这些目标。
- **严格 60 fps 未达标**；自动降档未被真实慢帧触发，仅代码路径与阈值存在；没有 GPUView/ETW 或显存数据。
- 只做过约 2 分钟/30 连抽稳定性测试，没有数小时 soak；大范围 1,000,000、10,000 个结果的 UI 压力测试未做；多值剪贴板路径未单独自动化实测。
- 自签名开发证书不是生产发布方案；公开分发需受信任证书与签名。
- `RandomDraw.Core` 统计检验是分布偏置冒烟，不是密码学证明；安全性依赖 .NET `RandomNumberGenerator`。

## 立即状态与后续建议

- **当前交付冻结**：最终 MSIX 已构建/安装/冒烟；文档已齐；唯一未决源码尝试（历史初始焦点）已记录且不再继续迭代。若继续开发，优先级：修复历史初始焦点并补自动化；在目标 Intel 核显和 125/150% DPI 上跑四档与 30 连抽；以 GPU/ETW 工具定位 60 帧差距；补多值/大规模输入 UI 压力测试；更换正式签名。
- 详细命令与故障排查见 `DEVELOPMENT.md`；使用说明见 `USAGE.md`；设计依据见 `DESIGN_SYSTEM.md`；数值原始证据索引见 `evidence/README.md`。
