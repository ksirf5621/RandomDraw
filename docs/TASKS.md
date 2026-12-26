# RandomDraw · Tasks

> 最后更新：2026-12-26（UTC+8）  
> 当前状态：**Phase 0–7 的本机交付完成**。最终 MSIX 已构建、安装、冒烟；完整测试 68/68；文档与证据已落盘。未达目标与未验证设备见下方“后续 / 未完成”，不要把它们当作已完成。
>
> **v1.1.0 Liquid Glass 增补（2026-12-26 晚）**：v1.0 任务表保留为历史。v1.1 已完成：真实 `liquid-glass-react`（React 19 + WebView2 全窗口 UI，C# 保持权威）、四档设置入口与减少动效、历史/设置/重置模态、快捷键/焦点、最终 MSIX 1.1.0.0（35,325,876 字节，SHA-256 `F7EF…B601`）干净安装并验证抽 29→重启历史保留；.NET 68/68，前端 5/5。**未完全达成**：真实 rAF 约 46 fps（未达 60）、High/Ultra 最终逐档性能、Intel 核显、v1.1 高 DPI/小窗口、完整浏览器 E2E、浏览器 rAF 遥测写回；Win2D 字盘不在 v1.1 可见界面。详见 [LIQUID_GLASS_IMPLEMENTATION.md](LIQUID_GLASS_IMPLEMENTATION.md)、[LIQUID_GLASS_PROGRESS.md](LIQUID_GLASS_PROGRESS.md)。

## 阶段总览

| 阶段 | 状态 | 证据 / 说明 |
| --- | --- | --- |
| Phase 0 环境检查 | ✅ 完成 | `PHASE0_ENVIRONMENT_REPORT.md`；确认原环境缺 SDK，不能直接构建 |
| E1 工具链补齐 | ✅ 完成 | .NET SDK 10.0.405、WinApp CLI 0.9.0、WinAppSDK 2.7.2、Win2D 1.4.0；用户确认后开启开发者模式并信任本地开发证书 |
| Phase 1 项目初始化 | ✅ 完成 | 解决方案、四个工程（App/Core/Rendering/Tests/Benchmarks）、固定依赖、Release、真实启动、基线测试 |
| Phase 2 随机核心 | ✅ 完成 | 安全随机、Fisher–Yates 会话、Core 29 测试、微基准 |
| Phase 3 基础 UI | ✅ 完成 | 主界面、字盘、控制区、设置/历史/重置对话框、复制、键盘、焦点、新品牌图标；最终 Release 截图 |
| Phase 4 设计系统与材质 | ✅ 完成（含遗留） | `DESIGN_SYSTEM.md`、`Themes/Design.xaml`、静态/Acrylic 分层玻璃、五态按钮、数字排版、审查 1–5；按钮 44px 目标在对话框未达，见下 |
| Phase 5 3D 与动画 | ✅ 完成 | Win2D 统一渲染的 44 方块字盘、翻面/抬升/阴影/铜刻度、扫光/光尘、结果揭晓、暂停/继续/跳过/减少动效；Rendering 39 测试 |
| Phase 6 性能与适配 | ✅ 本机实测完成 / 目标部分未达 | 四档手动切换、自动推荐、硬件探测、遥测、自适应降档代码、实测数据；本机 60 档约 57–59 fps（非严格 60）、Intel 目标机未测、降档未触发 |
| Phase 7 验收与发布 | ✅ 本机交付完成（含已知债） | Release + 签名 MSIX、安装/启动/冒烟、30 连抽、使用/设计/架构/开发/性能/已知问题文档、证据索引；生产签名与全面设备验收未做 |

## Phase 0 / E1 · 已完成

- [x] 检查 Windows 11、CPU/GPU/内存/显示/DPI、原开发环境；记录 WinUI 3 初始不具备构建条件及候选最小工具链（`PHASE0_ENVIRONMENT_REPORT.md`）。
- [x] 读取 DSH 技能目录；实际加载四个设计 Skill，记录来源/本地路径；未冒充执行不存在的自动加载。
- [x] 输出环境报告并等待用户确认；用户确认最小工具链（m00157）。
- [x] 安装 .NET SDK 10.0.405（官方安装器，SHA-256 核对，静默安装 exit 0）；安装 WinApp CLI 0.9.0（官方 MSIX，哈希核对，`winget` 超时后直装）。
- [x] 建立仓库级 `NuGet.config` 修复首次模板安装失败（exit 106 / 无源），未改全局 NuGet 配置。
- [x] 经用户确认开启 Developer Mode（`AppModelUnlock` 两 DWORD），回读确认；没有改驱动或其他系统调优。

## Phase 1 · 已完成

- [x] 建立 `RandomDraw.sln`、`src/RandomDraw.App`、`src/RandomDraw.Core`、`tests/RandomDraw.Tests`（后续增加 Rendering 与 Benchmarks）。
- [x] 固定 .NET/Windows App SDK/BuildTools/WinApp/Win2D 版本；确认 `.NET SDK 10.0.405` 与 WinAppSDK 2.7.2 可构建、可运行。
- [x] 解决 testhost 受限令牌问题（`_MSTestEnableParentProcessQuery=false`）；基线测试通过。
- [x] 首次 Release 构建与真实启动（`winapp run`，模板空白窗口）；记录早期 DPI 冲突与有效 96 DPI。
- [x] 本地 Git 初始化、`.gitignore`、阶段文档与首次提交（`b482e18`）。

## Phase 2 · 随机核心（已完成）

- [x] 模型/错误码：`DrawRequest`、`DrawResult`、`DrawMode`、`DrawErrorCode`、`DrawValidationError`、`DrawValidationException`。
- [x] `IRandomSource` / `CryptoRandomSource`（`RandomNumberGenerator.GetInt32`）。
- [x] 规则：两端包含；范围最多 1,000,000 个值；数量 1..10,000；不重复不能超过范围大小；不允许/不重复/未知模式/剩余不足等错误路径；失败不消耗。
- [x] 线程安全 `RandomDrawSession`；不重复升序池 + 原地 Fisher–Yates 游标，跨次延续；范围/重置重开；重复模式独立抽样且清池。
- [x] 29 个 Core 单元测试：错误码、边界、确定性映射、跨轮唯一、耗尽/重置、重复模式、百万范围、Int32 极值、坏随机源、并发、卡方烟雾。
- [x] 无依赖 `tests/RandomDraw.Benchmarks` 微基准与原始输出 `evidence/phase2-core-benchmark.txt`。
- [x] 阶段文档与提交 `adf080d`。

## Phase 3–5 · UI、设计系统、3D 与动画（已完成）

- [x] 用设计研究草稿（`design-research-draft.md`）确定并调整产品方向“子午字盘 / Meridian Case”；将适用规则写入 `DESIGN_SYSTEM.md`。
- [x] Win2D 1.4.0 可行性 spike：统一 Canvas 画布、Bahnschrift 数字、方块材质；发现并修复 Release trimming 启动崩溃（`PublishTrimmed=false`）。
- [x] 新主题 `Themes/Design.xaml`：调色板、氛围渐变、静态与 Acrylic 玻璃、按钮 Normal/Hover/Pressed/Disabled/Focus 状态、Toggle/Radio 覆盖。
- [x] 新 `MainWindow` 标题栏（WinUI `TitleBar`、窗口居中 1440×900、DPI 感知、标题栏颜色）；品牌 7 字牌母版与全套 PNG/ICO 素材；最终标题栏图标目视确认。
- [x] `MainPage.xaml` 完整布局：左舞台 + 右控制栏、结果区、Copy、设置/历史/重置确认对话框、紧凑响应式布局（1280×720 实测）。
- [x] `RandomDraw.Rendering`：11 列 `TileLayout` 与确定性 `TransitTimeline`；39 个测试覆盖布局、扫光、两次翻面、抬升、铜刻度、稀疏 bay、光尘、装饰种子不影响结果；全解决方案共 68 测试。
- [x] `TilePlateRenderer`：阴影层、挤出厚度、面渐变、抬升/flip、圆角底盘、铜刻度、扫光、光尘、静态已用/选中状态；按档位切换。
- [x] `DrawAnimator`：CompositionTarget.Rendering + Stopwatch、帧节流、暂停/恢复/跳过、取消/资源释放、活跃/平均/P95/最大间隔与健康检查；报告写入遥测。
- [x] `MainViewModel`：Idle/Rolling/Paused/Revealed、校验与输入边界、轮次/已用/历史/设置/降低动效状态、ApplySettings、TryDegradeTier、完整结果与复制。
- [x] 生命周期：结果先行冻结；扫光瞬态为装饰；暂停零前进（两张截图哈希一致）；继续/跳过/减少动效均提交同一个已定结果；历史只在揭晓时追加一次。
- [x] 图标/标题/暗色背景/清单清理（身份、capability、背景色）；中英文排版、可读性与 5 轮设计审查记录写入 `DESIGN_SYSTEM.md`。
- [x] 移除模板 `systemAIModels` 能力与占位品牌资源；清单仅 `runFullTrust`。

## Phase 6 · 画质、性能与适配

- [x] `QualityProfile` 四档画像与显示名、自动推荐（当前机器 Balanced）、手动四档切换、实时/静态玻璃切换。
- [x] `HardwareProbe`：CPU、逻辑核、内存、活动 GPU（避开幽灵 Intel/虚拟适配器）、屏幕尺寸、DPI。
- [x] `TelemetryService` 本地 JSON/JSONL；`AnimationReport`（含 ResultCount 修复）与 UI 线程帧节拍；默认关闭网络（应用无网络请求）。
- [x] `DrawAnimator` 慢帧持续检测与 `TryDegradeTier` 降档代码；最多两档、标记 `WasAdaptivelyReduced`、不改保存首选项。**本次实测没触发**。
- [x] 减少动效设置与系统动画读取；不播放动画、直接终态并写真实报告。
- [x] 四档实测与原始数据：Balanced/High/Lite/Ultra（见 `PERFORMANCE.md` §3）；本机 60 档约 57–59 fps，Lite 符合 30 上限，**严格 60 fps 未达到**。
- [x] Core 微基准、30 连抽约 2 分钟 CSV（`soak-30draws.csv`）、内存/CPU/句柄/线程记录、无持续单调增长观察。
- [x] 遥测 `ResultCount` 缺陷（重复模式取选中格数）修复并复测 `ResultCount=6`。
- [ ] 在 Intel HD 530/UHD 630 实机验证并调参（**未做**）。
- [ ] GPUView/ETW/显存级计时、严格 60 fps 优化与自动降档真实慢帧验证（**未做**）。
- [ ] 125%/150% DPI、更小屏幕（**未做**）；数小时长稳（**未做**）；10,000 结果 UI 压力与多值剪贴板专门测试（**未做**）。

## Phase 7 · 发布与文档

- [x] 修复 `App.xaml.cs` 临时诊断日志（移除后无 `OutputDebugString`/硬编码路径）；最终 `App.xaml.cs` 干净。
- [x] 反复构建/签名 MSIX；最终 16:45:41 产物 35,181,881 字节，SHA-256 见 README/PROJECT_CONTEXT；签名 Valid。
- [x] 最终包 Remove/Add-AppxPackage 安装、Explorer AUMID 启动（PID 352）；持久化、历史/设置目录、遥测写入验证。
- [x] 最终冒烟：默认 Idle、Ctrl+H 空历史焦点「完成」、关闭后 Ctrl+Enter 抽得 13、设置开合、标题栏新图标；最终截图重拍。
- [x] 功能测试：默认/自定义范围、数量、单抽/连抽、唯一与重复、耗尽提示、反转/超限错误、暂停/继续冻结、直接揭晓、Esc、重置、历史/清空/取消、Ctrl+Enter/H/,、单值复制、四档、减少动效、紧凑布局。
- [x] 清理过期证据；保留 `release-final-*`、先前的布局/材质证据与原始数据。
- [x] 写齐 README/USAGE/KNOWN_ISSUES/DESIGN_SYSTEM/ARCHITECTURE/DEVELOPMENT/PERFORMANCE/PROJECT_CONTEXT/TASKS/CHANGELOG/evidence README；核对版本、哈希、测试数、数字与链接。
- [x] 最终 68/68 测试；最终 MSIX 与本轮源码一致；本地 git 提交最终交付。
- [ ] 生产级受信任代码签名（**未授权/未做**，本地自签名仅测试）。

## 已知遗留 / 后续修复（不计为完成）

- [ ] **已填充历史的对话框初始焦点落在「清空记录」**：尝试过 Opened、DispatcherQueueTimer、ShowAsync 后 5 次 Focus，实测有历史时仍被 ContentDialog 抢占；空历史时焦点正确且关闭后还原主按钮。已写入 `KNOWN_ISSUES.md`，不继续在本轮迭代。
- [ ] **对话框底部按钮高度 32 px（设计目标 44）**：已加 Dialog* 派生样式但 ContentDialog 模板/布局下实测未达；非阻塞，列入 UX 债。
- [ ] 硬件摘要窄对话框换行略生硬。
- [ ] 公开分发需要生产代码签名证书并替换本地开发证书；当前安装包仅本机/受信任证书环境可安。
- [ ] 未在公告的 Intel 目标核显/高 DPI/更小窗口/数小时运行上验证；见 `PERFORMANCE.md`、`KNOWN_ISSUES.md`。

## 已记录风险 / 环境限制

- 物理机 AMD A8-7650K + Radeon R7，不是 Intel HD 530 / UHD 630；不能外推性能结论。
- 本机 `winapp run` 松散开发包 Low Integrity，ApplicationData 与普通目录访问被拒；已安装的签名 MSIX 为 Medium Integrity，全部持久化验收在该包上完成。此现象属本机开发激活环境限制，已记录在 DEVELOPMENT/KNOWN_ISSUES。
- Win2D 与 Release trimming 不兼容 → 永久关闭裁剪（体积代价约 35 MB 包）；不得回退。
- WinApp CLI 0.9.0 为公开预览；表格与截图为单机实测，不是所有设备的保证。
