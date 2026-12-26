# RandomDraw · Changelog

本项目变更记录。日期使用本地日期（UTC+8）。只记录已经发生并验证的事。

## [1.1.0] - 2026-12-26 · Liquid Glass Edition

- 按用户要求实际使用 **liquid-glass-react 1.1.1**：新增 React 19 + Vite 前端 `src/RandomDraw.Glass/`，全部玻璃面板/按钮/开关/模态由真实 `<LiquidGlass>` 渲染；随机与业务仍由 C# `RandomDraw.Core` / `MainViewModel` / `DrawAnimator` 权威管理。
- 新增 `GlassHostPage.xaml(.cs)`（WebView2）与 JSON bridge（state/frame + action）；WebView2 用显式 `CreateWithOptionsAsync(null,userDataDir,options)` + `EnsureCoreWebView2Async`，避免无参调用的 native crash。MainWindow 改导航到 GlassHostPage；v1.0 旧 MainPage/Win2D 保留编译但不再显示。
- 新增 `GlassAssets` 生产包（本地 Vite 构建，无 CDN）；csproj 打包本地资产；版本升 1.1.0.0；移除 `systemAIModels`、使用开发证书签名的 MSIX。WinUI3 WebView2 不支持透明背景；实测后采用全窗口不透明 WebView2，并如实记录原 Win2D 字盘不再可见。
- 新的 Liquid Glass 界面：背景氛围、Win2D 之外的原生 React 数字盘（11 列、瓷白命中/灰瓷已用、扫描线、翻牌与抬升）、范围/数量/不重复、设置（Auto/Lite/Balanced/High/Ultra、减少动效、硬件/采样/当前有效档）、历史（内联清空确认）、重置确认、结果区、复制、实时校验与错误、键盘快捷键 `Ctrl+Enter/Ctrl+H/Ctrl+,/Esc`、UIA/ARIA 标识。修复了 History 初始焦点（新界面为“完成”）与按钮过小等旧 v1 对话框问题。
- 修复 v1.1 自测缺陷：嵌套 `.rail-slot .glass` 规则覆盖主按钮底色导致主按钮发暗（限定直接子级）；动画期间“直接揭晓”按钮被错误禁用（不再用 `inputsEnabled` 禁用它）；footer 文案从 Win2D 改为真实技术栈；重复抽取 `ResultCount` 已用结果值数量（原 v1 修复保留）。
- 性能：真实 WebView rAF（生产 bundle）从基线约 7 fps 优化到默认 Balanced 约 46 fps（avg 21.77ms，P95 33.6ms，max 200.2ms）；C# tick 18.74ms（P95 31.14ms）。措施：stage/rail 内容移出 SVG filtered 子树；Tile `React.memo`；Lite/Balanced 在 rolling/paused 暂时撤下 SVG filter+backdrop-filter（静止恢复，High/Ultra 保留实时滤镜）。**未达 60 fps；High/Ultra/Lite 未在最终包逐档测；Intel 核显未测。**
- 新增前端 Node 测试 5/5（bridge 通道/消息/状态帧订阅/坏消息；production bundle 结构/真实库标记/可访问 id/四档 fallback）；旧 .NET 测试仍 68/68。真实浏览器 rAF 仍通过 CDP 验收脚本测量，未回传 C# 遥测；C# `Note` 改为明确 “C# CompositionTarget.Rendering tick cadence; not WebView2 paint cadence or a GPU timestamp.”。
- 最终包 `artifacts/RandomDraw_1.1.0.0_x64.msix`：35,325,876 字节，SHA-256 `F7EF823EAE8D779083C53F47E9B1DFF50025E8FB0D50E0A4910241241605B601`，Valid（CN=RandomDrawDev）。干净 Remove/Add 后 Explorer 启动 → 抽取 29 → 优雅关闭重启 → 历史仍为 1 条 29。新增文档 `LIQUID_GLASS_IMPLEMENTATION.md`，更新 README、LIQUID_GLASS_PROGRESS 及各文档 v1.1 提示。

## [1.0.0] - 2026-12-26

### Phase 7 · 最终交付与本机验收

- 最终 Release x64 由 `winapp package` 签名打包：35,181,881 字节，SHA-256 `240E8EC1BF6EC1C656ABC3F91721D71C12E46D13FD1A7FF83EC503C0C7ECABD1`，`CN=RandomDrawDev` 开发证书，`Get-AuthenticodeSignature=Valid`。安装包与开发证书保留在 `artifacts/`（被 `.gitignore` 忽略）。
- 修复 `MainPage.StartDraw` 中重复结果数误传：`DrawAnimator.Begin` 现接收结果值数量 `PendingResult.Values.Length` 而非选中格数；复测 1–2 范围、6 个允许重复结果时 `ResultCount=6`。
- `MainPage.UpdateResultWell` 现在在对话框打开时禁用 `CopyResultButton`；Settings/History 关闭后通过低优先级调度把焦点还给 `PrimaryButton`，实测随后 Ctrl+Enter 可立即抽取。
- History 初始焦点尝试（均未彻底修复有记录时的初始焦点）：`Opened` 事件、DispatcherQueueTimer 连续 Focus（40 ms × 12）、`ShowAsync` 后等待 140 ms × 5 并 Focus「完成」。最终行为：空历史初始焦点在「完成」；有历史时仍在「清空记录」；关闭后焦点恢复主按钮。作为已知 UX 债记录，不再继续迭代。
- 增加对话框按钮派生样式（Primary 44 高，History 完成用主按钮样式）。实测 ContentDialog 底部按钮仍为 32 px 高，列入 `KNOWN_ISSUES.md`。
- 重写 `App.xaml.cs` 为干净启动实现，移除全部临时 `OutputDebugString`/`TryLog` 诊断；最终源码无硬编码日志路径。
- 最终验证：`dotnet test` 68/68（Core 29 + Rendering 39，~962 ms）；最终 MSIX Remove/Add-AppxPackage 安装后由 Explorer 启动 PID 352 / HWND 1181148；Ctrl+H 空历史焦点正确、关闭后 Ctrl+Enter 抽得 13、设置开关正常；最终遥测 Balanced 84 帧、平均 17.666 ms、P95 31.570 ms、最大 32.696 ms。
- 证据清理：删除早期中稿与旧包截图/日志；最终重拍 `release-final-idle.png`、`release-final-result.png`、`release-final-settings.png`、`release-final-history.png`、`release-history-empty-final.png`；保留 `release-compact-1280x720.png`、`soak-30draws.csv`、`final-tests.txt`、品牌母版/预览及阶段证据。索引见 `docs/evidence/README.md`。
- 写齐并校对 README、USAGE、DESIGN_SYSTEM、ARCHITECTURE、DEVELOPMENT、PERFORMANCE、KNOWN_ISSUES，覆盖旧的 PROJECT_CONTEXT/TASKS/CHANGELOG 为本轮最终状态；修正 USAGE 中错误类名 `RandomNumberService` 为 `RandomDrawSession` + `CryptoRandomSource`、文档笔误以及 TileLayout API 描述。
- 未解决/未验证项目明确保留在 `KNOWN_ISSUES.md` 和 `PERFORMANCE.md`：历史初始焦点、对话框按钮高度、Intel 核显实机、125%/150% DPI、严格 60 fps（本机 60 档约 57–59 fps）、GPUView/ETW、自适应降档真实触发、长时 soak、生产签名。

## [0.4.0] - 2026-12-26

### Phase 6 · 四档画质、遥测与实测

- 增加 `QualityProfiles` 四档画像：Lite 30 fps（静态玻璃、2 层阴影、无光效）、Balanced 60 fps（静态、3 层）、High 60 fps（WinUI Acrylic 实时模糊、4 层、光扫）、Ultra 60 fps（Acrylic、5 层、光扫 + 最多 12 个光尘）。正式显示名：轻量 / 均衡 / 高画质 / 极致。
- `HardwareProbe` 读取 CPU、逻辑核、物理内存、活动显示适配器、屏幕尺寸与 DPI（过滤远程/虚拟适配器，避免幽灵 Intel 项）；`QualityProfiles.Recommend` 给本机 Balanced；用户手动选择保存到 `settings.json`。
- 设置对话框支持 Auto/四档和「减少动效」，并显示硬件摘要、自动推荐、最近 UI 节拍；`MainPage` 在接收「完成」后应用并切换静态/实时玻璃画刷。
- `DrawAnimator` 以 CompositionTarget.Rendering 回调间隔记录帧节拍与 P95/Max、暂停/跳过/减少动效标志；持续慢帧健康检查可触发 `TryDegradeTier` 并最多降两档，**本机全部样本均未触发**。
- 实测（安装版 Release）：Balanced 平均约 17.1–17.5 ms/帧、High 约 17.0 ms、Ultra 约 16.9–17.8 ms（UI 节拍约 57–59 fps，未严格 60）；Lite 约 34.5 ms/帧（约 29 fps，符合 30 上限）。这些是 UI 线程回调节拍，不是 GPU 时间戳；完整表格与限制见 `docs/PERFORMANCE.md`。
- 30 连抽约 2 分钟稳定性记录：30/30 成功；工作集 146.5→155.1→150.7 MB；私有 67.1→74.9→69.9 MB；CPU 3.7→23.0 s；句柄 974→984；线程 26→30；未观察到单调内存增长；见 `docs/evidence/soak-30draws.csv`。不是数小时老化结论。
- 实测并记录：暂停/继续（暂停帧 SHA-256 相同）、跳过、Esc、四档切换、减少动效（时间线 0 ms，RenderedFrames=1）、Ctrl+Enter/H/,、复制单值、历史清空/取消/确认、重启后历史与设置加载。发现并记录本机 `winapp run` 松散包 Low Integrity 无法写持久化存储的问题；最终以签名 MSIX（Medium Integrity）验收。

## [0.3.0] - 2026-12-26

### Phase 3–5 · 子午字盘 UI、Win2D 渲染与可中断动画

- 设计方向确定为「Meridian Case / 子午字盘」：深色分层玻璃、石墨方块、瓷白选中面、黄铜 Signal Brass 刻度；采用 Bahnschrift 数字与 Segoe UI Variable/Microsoft YaHei UI；设计 token/规则/审查记录见 `docs/DESIGN_SYSTEM.md`。四个指定设计 Skill 通过 DSH 实际加载，子代理产出研究草稿 `docs/design-research-draft.md`（未被当作最终验收）。
- 验证 Win2D 1.4.0 与 WinAppSDK 2.7.2/.NET 10 在真实 WinUI 3 应用中渲染 Canvas 字盘。Release 裁剪版启动崩溃定位并修复为无条件 `<PublishTrimmed>false</PublishTrimmed>`；保留 PublishReadyToRun。
- 新增纯 C# `RandomDraw.Rendering`：`TileLayout`（11 列、最多 44 槽、画布保护）与 `TransitTimeline`（冻结结果的确定性时间线；扫光翻面/两次命中翻面/抬升/铜刻度/光尘；装饰种子独立）；39 个测试，加上 Core 共 68/68 通过。
- 新增 App 层：`MainViewModel`（Idle/Rolling/Paused/Revealed、输入校验、不重复轮次、历史/设置、用后状态、有效档位、降档）、`Services`（Settings/History/Telemetry/AppStoragePaths/HardwareProbe）、`DrawAnimator`、`TilePlateRenderer`、`Themes/Design.xaml` 与完整 `MainPage`/`MainWindow`。
- 重做 `MainWindow` 与 `MainPage`：自定义 WinUI TitleBar、1440×900 初始居中与 96 DPI 适配；左字盘舞台与右控制栏；44 个统一 Win2D 方块；范围/数量/模式/主次按钮/结果区/复制；设置、历史、重置确认对话框；紧凑布局 1280×720 实测；移除模板 `systemAIModels` capability 并改包身份为 `RandomDraw.Desktop` / `CN=RandomDrawDev`。
- 品牌：新增 `tools/generate_brand_assets.py`，生成 7 字牌母版、AppIcon.ico/PNG 及全部 Windows tile/splash 素材；`AppIcon.png` 纳入 csproj，标题栏替换破损模板图标。
- 结果与动画分离：`StartDraw` 先从 `RandomDrawSession` 取冻结结果，再构造时间线；扫光中的瞬态数字不进入结果/历史；暂停冻结帧、继续同一时间线、跳过/减少动效提交同一固定结果；历史仅在揭晓时追加一次，最多 100 条；设置 JSON 原子写入。
- 修复编译问题：`MainViewModel.Changed` 是 `Action`（handler 无参）；`KeyboardAccelerator` 无 `Tag` 改用字典；`FontWeights` 属 `Microsoft.UI.Text`。修复遥测 ResultCount 问题（见 1.0.0）。

## [0.2.0] - 2026-12-26

### Phase 2 · 可验证的随机核心

- 新增 `RandomDraw.Core` 模型与算法：`DrawRequest` / `DrawResult` / `DrawErrorCode` / `DrawValidationError`、`IRandomSource`、`CryptoRandomSource`（`RandomNumberGenerator.GetInt32`）、`DrawRules`、`DrawValidationException`、线程安全 `RandomDrawSession`。
- 范围两端包含，最多 1,000,000 个值；抽取数量 1..10,000；不重复模式不能超过范围大小；允许重复可跨范围大小；所有失败请求在消耗随机数或已抽值之前拒绝。
- 不重复模式用升序池 + 原地 Fisher–Yates；游标跨多次抽取延续，直到 Reset 或改变范围；允许重复模式每个值独立抽取并清除旧池。构造函数可注入随机源，无 UI/动画依赖。
- 修订并扩充单元测试：边界/错误码、默认值、顺序与随机映射、跨轮不重复、Reset/换范围/换数量/切模式、百万范围、Int32 极值、坏随机源、并发单抽、卡方分布冒烟。Release 共 **29/29 通过**，耗时约 855 ms。首次运行发现 1 个新测试期望错误，修正测试后通过；核心逻辑未因此改动。
- 新增 `tests/RandomDraw.Benchmarks`（无额外 NuGet 依赖）并加入 `RandomDraw.sln`；Core Release 微基准实测：默认轮单抽 0.925 µs/次、106.2 B/次；整轮 44 值 0.364 µs/值、10.0 B/值；1..1,000,000 抽 10（每次新池）3.73 ms/轮、约 4.0 MB/轮；允许重复单抽 0.560 µs/次；允许重复 10,000 值 0.380 µs/值。原始输出 `docs/evidence/phase2-core-benchmark.txt`。仅是 Core 单次运行均值，不代表 UI FPS 或目标 Intel 设备。
- 整解决方案 Release x64 重构建成功（0 错误；App 裁剪阶段有 2 条来自 `Microsoft.Windows.SDK.NET.dll` 与 `WinRT.Runtime.dll` 的已知 IL2104 警告），之后再次运行测试 29/29 通过（720 ms）。
- 更新 `PROJECT_CONTEXT.md`、`TASKS.md`、`CHANGELOG.md` 与证据索引。未引入新的渲染依赖，未开始 UI 实现。

## [0.1.0] - 2026-12-26

### Phase 1 · 工程初始化与首次真实启动

- 新增 .NET SDK 10.0.405（MSBuild 18.9.25 / .NET 10.0.16）与 WinApp CLI 0.9.0（官方 MSIX，哈希匹配）。`winget install` 超时未完成，改用官方直链并记录 SHA-256；未安装 VS Code 或 Visual Studio。
- 新增项目级 `NuGet.config`（仅 nuget.org，`<clear/>`）；修正首次模板安装失败（全局 NuGet 源为空）。
- 经用户确认的最小方案启用 Windows 开发者模式（`AppModelUnlock` 两开关，经 UAC 与回读确认），用于应用注册/启动。
- 用官方 `winui` 模板生成 `src/RandomDraw.App`，固定 Windows App SDK 2.7.2 / BuildTools / WinApp；创建 `RandomDraw.Core`、xUnit 测试工程和 `RandomDraw.sln`。
- Release x64 App 构建与整解决方案构建成功；首次构建有 2 条来自 Windows SDK/WinRT 的 IL2104 裁剪警告，后续增量/解决方案构建 0 警告 0 错误。
- 基线 xUnit 测试 1/1 通过。testhost 17.14.1 在受限子令牌下打开父进程报 `Win32Exception (5)`；在测试工程设 `_MSTestEnableParentProcessQuery=false`，只关闭父进程退出监视后测试可复现通过。
- `winapp run . -c Release --arch x64 --detach --devtools off` 真实启动成功（AUMID `625F5A81-9E3B-45BA-AE01-B315FA222A8F_1z32rh13vfry6`，首启 PID 12172，响应）。证据 `docs/evidence/phase1-first-launch.png`（1426×746，深色空白页为模板状态）。
- 新增根 `.gitignore`、本地 Git 仓库；更新 PROJECT_CONTEXT / TASKS / CHANGELOG 与证据索引。
- 解决并记录：无 SDK → 安装；无 NuGet 源 → 项目级配置；无开发者模式 → 经确认后开启；testhost 访问拒绝 → 关闭父进程监视。
- 未做：应用 UI/随机功能、Win2D 依赖、性能、安装包。首次窗口仅模板空页。

## [0.0.0] - 2026-12-26

### Phase 0 · 环境检查

- 新增 `PHASE0_ENVIRONMENT_REPORT.md`：记录 Windows 11 主机、AMD A8-7650K / Radeon R7 GPU、8 GB 内存、1920×1080 显示与图形驱动能力。
- 确认当时缺少 .NET SDK、Visual Studio/MSBuild、独立 Windows SDK 与 WinUI 模板，不能直接构建；Windows App Runtime 2.7.2 已存在但不能替代 SDK。
- 核实候选最小工具链：.NET SDK 10.0.405（LTS）+ WinApp CLI 0.9.0（公开预览）+ 开发者模式；不安装 VS Code 或完整 Visual Studio。
- 确认 DSH 可按需加载四个指定设计 Skill，并已实际加载；设计系统搜索与正式设计审查留待 UI 阶段。
- 新增 `PROJECT_CONTEXT.md`、`TASKS.md`、本变更记录。
- Phase 1 等待用户确认工具安装与开发者模式。
