# RandomDraw 架构

> **v1.1.0 增补（当前交付）**：v1.1 的当前可见架构改为 **WinUI 3 壳 → `GlassHostPage`（WebView2）→ React 19 + 真实 liquid-glass-react（本地 GlassAssets）**，通过 JSON bridge 向 C# `MainViewModel` / `DrawAnimator` / `RandomDraw.Core` 发送 action 并接收 state/frame。C# 仍是随机、会话、历史、设置唯一权威。本文以下为 v1.0 Win2D 架构（旧 `MainPage`/TilePlateRenderer 仍编译但不再导航显示）；v1.1 详细数据流、协议、代码位置与限制见 [LIQUID_GLASS_IMPLEMENTATION.md](LIQUID_GLASS_IMPLEMENTATION.md) 第 2–3 节。

## 1. 总览

```text
MainPage.xaml / MainPage.xaml.cs  ── WinUI 3 控件、输入、快捷键、对话框、结果区 DOM
        │ 事件 / 命令                         ▲ Changed / Frame / Completed
        ▼                                     │
MainViewModel ── RandomDrawSession ── IRandomSource ── CryptoRandomSource
   │                 │                                  (RandomNumberGenerator.GetInt32)
   │                 └─ DrawRules / DrawRequest / DrawResult / DrawValidationException
   ├─ SettingsService / HistoryService / TelemetryService  → LocalFolder 下的 JSON / JSONL
   ├─ HardwareProbe → HardwareInfo → QualityProfiles.Recommend
   └─ TransitTimeline（冻结的结果 + 上一轮已用状态 + 独立装饰种子）
                     │
                     ├─ DrawAnimator（CompositionTarget.Rendering + Stopwatch，帧节拍节流）
                     └─ TilePlateRenderer（Win2D CanvasControl：字盘、方块、阴影、刻度）

随机核心 RandomDraw.Core（纯 C#）──► 呈现计算 RandomDraw.Rendering（纯 C#）──► App 外壳（WinUI 3/Win2D）
```

关键约束：`RandomDraw.Core` 和 `RandomDraw.Rendering` 不引用 WinUI、Win2D 或任何 UI 类型；App 不自行生成随机结果。时间线在 `StartDraw()` 中只接收**已经确定**的 `DrawResult.Values` 和一个与随机结果无关的装饰种子；界面纹理、翻面与装饰值没有任何路径回调到随机源。

## 2. 解决方案与依赖方向

| 项目 | TFM | 角色 | 依赖 |
| --- | --- | --- | --- |
| `src/RandomDraw.Core` | `net10.0` | 随机模型、规则校验、安全随机源、会话 | 无第三方包 |
| `src/RandomDraw.Rendering` | `net10.0` | `TileLayout`、`TransitTimeline` 纯函数呈现层 | 无第三方包 |
| `src/RandomDraw.App` | `net10.0-windows10.0.26100.0`，最低 `10.0.17763.0` | WinUI 3 壳、服务、视图模型、动画循环、Win2D 绘制 | Windows App SDK 2.7.2、Win2D 1.4.0、SDK.BuildTools、WinApp、Core、Rendering |
| `tests/RandomDraw.Tests` | `net10.0` | xUnit 单元测试 | xunit 2.9.3、runner 3.1.4、Test SDK 17.14.1、Core、Rendering |
| `tests/RandomDraw.Benchmarks` | `net10.0` | 无依赖控制台微基准 | Core |

App 采用 MVVM 风格的分工，但不使用完整 MVVM 框架：`MainViewModel` 通过 `Changed` 事件向外发出刷新信号，`MainPage.xaml.cs` 只负责视图协调。它没有被设计成可在其他 XAML 宿主中复用的通用库。

## 3. 随机核心（`RandomDraw.Core`）

### 模型与错误

- `DrawRequest(int MinValue, int MaxValue, int Count, DrawMode Mode = WithoutReplacement)`，默认 `1..44, count 1, 不重复`。
- `DrawResult(DrawRequest Request, ImmutableArray<int> Values, int? RemainingAfter)`。
- `DrawMode`：`WithoutReplacement` / `AllowDuplicates`。
- `DrawErrorCode`：`RangeReversed`、`RangeTooLarge`、`CountNotPositive`、`CountTooLarge`、`CountExceedsRange`、`InvalidMode`、`InsufficientRemaining`。`DrawValidationError(Code, Available?)` 是结构化错误；对外抛 `DrawValidationException`。

### 边界与规则（`DrawRules`）

| 规则 | 值 / 行为 |
| --- | --- |
| 默认范围 / 数量 | 1..44 / 1 |
| 范围大小上限 | 1,000,000 个值（含两端） |
| 数量上限 | 10,000 |
| 校验顺序 | 范围反向 → 范围过大 → 数量 ≤0 → 数量过大 → 未知模式 → 不重复模式下数量 > 范围大小；运行时 `Draw` 再检查剩余数量 |
| 失败是否消耗随机值 | 否；验证在安全源采样之前完成 |

UI 对输入还有更严格的可用整数限制（范围两端必须为 1..1,000,000 的整数），但 Core 不依赖 UI 文本解析。

### 采样

- `CryptoRandomSource` 包装 `RandomNumberGenerator.GetInt32(fromInclusive, toExclusive)`。不保留带种子的 `System.Random`，不把随机性建立在时间或 `Guid` 上。
- **不重复**：懒初始化升序池 `[min..max]`；采用原地 Fisher–Yates 从游标位置起在前向剩余区间取随机索引并交换；游标跨 `Draw` 保留。因此同一轮内与跨次连续抽取都不重复。范围改变时重新建池；`Reset()` 丢弃池；切到允许重复会清除旧池。内存最多约 4 MB（1,000,000 个 `int`）。
- **允许重复**：每个输出值独立调用安全源映射到 `[min, max]`；`RemainingAfter` 为 `null`，不保留已用池。
- 会话通过 `System.Threading.Lock` 串行化，线程安全。并发测试覆盖多线程不重复输出。
- `NextOffset` 对注入的 `IRandomSource` 返回值再做范围校验，错误源会抛 `InvalidOperationException`。

### 单元测试（29 个）

`tests/RandomDraw.Tests/DrawRulesTests.cs`、`RandomDrawSessionTests.cs`、`StatisticalDistributionTests.cs` 覆盖：默认值、每类错误码与极值边界、范围/数量变化、跨次唯一、耗尽与重置、失败不消耗、重复模式全范围、1,000,000 大范围、`int` 极值、错误随机源、`Parallel.For` 线程安全；以及两个卡方烟雾测试（6 面独立抽样 60,000 次、3! 排列 18,000 次）。这些统计测试只是烟雾级检查，不等同于密码学证明。算法安全性来自 .NET `RandomNumberGenerator`，不是自定义洗牌之外的密码学构造。

## 4. 呈现计算（`RandomDraw.Rendering`）

### `TileLayout`

- 固定 11 列、最多 44 槽（`Rows = ceil(tileCount / 11)`）。`Calculate(float canvasWidth, float canvasHeight, int tileCount)` 按宽度主导与约 74:98 的方块比计算整组布局，居中略偏上。
- 校验 `tileCount` 1..44，且画布至少 240×160 DIP（过小时抛 `ArgumentOutOfRangeException`）；渲染器在调用前也做画布保护。
- `Grid` 与 `Chassis` 为矩形；`GetTileOrigin(index)` 返回方块原点，`GetTileRect(index)` 返回方块矩形；`GetEmptyBayOrigin` 用于稀疏范围/允许重复模式的空槽。

### `TransitTimeline`

`TransitTimeline` 是一个**时间 → 画面描述**的纯函数对象：

```csharp
new TransitTimeline(
    int minValue, int maxValue,
    IReadOnlyList<int> resultValues,
    IReadOnlyList<int> priorSelectedValues,
    IReadOnlyList<int> priorSpentValues,
    bool allowDuplicates,
    int cosmeticSeed);

TileVisual GetTileVisual(int index, double timeMs);
ScanRule GetScanRule(double timeMs);
bool TryGetDustMote(int index, double timeMs, out float x, out float y, out float radius, out float alpha);
```

`TileVisual` 描述数值、前后样式、样式混合、翻面 Y 缩放、抬升与刻度透明度。时间线完全不调用随机核心；`cosmeticSeed` 只产生扫光期间的无意义瞬态数字，`resultValues` 是唯一能进入最终瓷面的值。

时间常量（ms）：`Retire=180`、`ScanStart=220`、`ScanEnd=600`、`FocusStart=860`、`Gather=210`、`FocusStaggerCap=28`、`FirstFlip=150`、`Hold=40`、`FinalFlip=220`、`Settle=200`、`DustMoteCount=12`。

- 已选索引按结果顺序且去重；允许重复时同一字块只对应一个瓷面，但结果列表保留全部重复值。
- 范围 > 44 时 `TileCount=44`，命中的前 44 个结果值按顺序对应字块（稀疏展示）；完整结果在结果列表和历史中。计算/验证由 Core 与渲染层分别测试。
- **可中断性**：暂停 = 保持时间不前进；继续 = 同一时间函数继续求值；跳过 = 求值 `DurationMs`；减少动效 = 不播放动画、直接终态。结果不依赖时间线状态。
- 39 个 Rendering 测试覆盖布局包含/不重叠/非法画布与数量、扫光翻面、两次翻面与抬升、已选/已用样式、稀疏 bay、尘埃边界、构造参数校验、装饰种子不影响最终值等。

## 5. 应用层

### `MainViewModel`（`ViewModels/MainViewModel.cs`）

- 状态：`SessionPhase { Idle, Rolling, Paused, Revealed }`；拥有一个 `RandomDrawSession`、设置/历史/遥测服务；缓存已应用范围与数量、已用值集合、当前结果与待揭晓结果、时间线、轮内抽取次数、有效 `QualityProfile`。
- 生命周期：构造时探测硬件、读取设置与历史、解析有效档位并校验初始输入（默认值）。
- **`StartDraw()`**：校验当前输入；调用 `session.Draw(request)` 得到冻结的 `DrawResult`；捕获上一轮的已选/已用值作为 retire 起点；用独立的 `RandomNumberGenerator.GetInt32` 产生装饰种子并构造 `TransitTimeline`；进入 `Rolling` 并返回时间线。此时不会改变已用池，也不会写历史。
- **`Reveal()`**：原子地只提交一次：在不重复模式把新值加入已用集合；设置 `CurrentResult`；轮内计数 +1；把含完整值的新条目插入历史头部、裁剪到 100 并保存；进入 `Revealed`；清除待揭晓状态。跳过与减少动效走同一个 `Reveal()`。
- **`PauseDraw()` / `ResumeDraw()`**：仅在动画进行时改变 `Rolling ↔ Paused` 并触发通知。
- **`ResetRound()`**：在有/无确认后由视图调用；清空会话、当前/待揭晓结果、已用状态、轮计数与自适应标记，回到 Idle；历史保留。
- **`ClearHistory()`**：清空历史列表并持久化。
- **`ApplySettings(preference, reduceMotion, systemAnimationsEnabled)`**：仅在非动画中可用；保存 `AppSettings`；把 Auto 解析为 `QualityProfiles.Recommend(Hardware)` 或用户明确选择的档位；`ReduceMotion` 有效值 = 用户设置 || 系统动画关闭。
- **`TryDegradeTier(out QualityProfile next)`**：仅 Rolling 且高于 Lite 时下降一档，写 `WasAdaptivelyReduced` 标志；不改保存的首选项。
- 输入校验错误、步进边界、主/次按钮标签、状态点文本、硬件摘要等均为 VM 派生属性。范围/模式的有效变化重置一轮；数量变化保留轮次和结果；无效文本不会改动已应用的范围/数量。

### `DrawAnimator`（`Animations/DrawAnimator.cs`）

- `Begin(durationMs, fpsCap, startTier, resultCount, tileCount)` 同步发出 `Frame(0)` 后订阅 `CompositionTarget.Rendering`，由 `Stopwatch` 驱动 `Frame(timeMs)`，按 `1000/fpsCap − 0.75 ms` 节流（Lite 30，其余 60）。它不修改任何抽取状态。
- `Pause()` 冻结时间并停止累计活跃区间；`Resume()` 继续；`CompleteNow()` 发出最终帧并完成一次；`Cancel()`/`Dispose()` 解除订阅并清理计时器。它是一次性动画会话，每次抽取重新 `Begin`。
- 忽略 ≥250 ms 的间隔（避免窗口拖动/挂起污染），每次暂停/恢复/目标改变后重新采样；统计 `AverageFrameMs`、`P95FrameMs`、`MaxFrameMs`、`RenderedFrames`、`ActiveMs`、`TimelineMs` 以及暂停/跳过/降档标记。`Completed` 在解除订阅后发出报告。
- 健康检查：累计至少 1200 ms 活跃窗口且至少 20 个间隔后，平均间隔 > 1000/45 ms（60 档）或 > 1000/24 ms（30 档）触发 `SlowFramesSustained`（每次抽取最多两次）；页面调用 VM 降档并变更 animator 的帧目标。**注意：这里的统计是 UI 线程渲染回调节拍，不是 GPU 时间戳；本次测试没有触发降档。**
- 报告写入 `AnimationReport`：`StartTier`、`EndTier`、`TargetFps`、`ResultCount`（结果值数量，不是选中格数）、`TileCount`、`TimelineMs`、`ActiveMs`、`RenderedFrames`、平均/P95/最大帧间隔、WasPaused/WasSkipped/WasReducedMotion/WasAdaptivelyReduced、Note。减少动效由页面直接构造一条 `RenderedFrames=1` 的报告。

### `MainPage.xaml.cs` 协调职责

- `Loaded` 注册加速键、同步渲染器与 UI、初始化焦点到主按钮；`Unloaded` 取消动画并释放渲染资源。`SizeChanged` 调用 `ApplyResponsiveLayout` 并重绘。
- `HandlePrimaryAction()` 在 Idle/Revealed 开始抽取，Rolling 暂停，Paused 继续。`StartDraw()` 调用 `_vm.StartDraw()`；减少动效时直接设置最终帧 + `Reveal` + 报告；否则 `_renderer.BeginTimeline` 和 `_animator.Begin`。
- 动画 `Frame` → `_renderer.SetTime(ms)` + `PlateCanvas.Invalidate()`（只失效一张 Win2D 画布）；`Completed` → `_vm.Reveal()`，`_renderer.SetStatic(...)` 与最终 UI。`SlowFramesSustained` → 降档/改变帧目标并切换玻璃画刷。
- `ViewModel_Changed` → 根据有效档位切换 `StageGlass`/`RailGlass` 的静态/实时画刷，保持静态结果渲染与标签、校验、输入状态同步。设置只在用户点「完成」后由 `ApplySettings` 应用。
- 窗口结果区：单值 Viewbox 大字号；多值两列最多 60 个，其余提示已保存到历史；复制按钮把 `CurrentResult.Values` 全部以 `、` 连接；关闭对话框后延时把键盘焦点还给 `PrimaryButton`。
- 对话框打开时禁用输入、标题栏操作和主/次按钮，并禁用复制按钮；点击遮罩/Esc 关闭原生 ContentDialog 由控件处理。
- **已知 UX 债**：已填充历史对话框的初始焦点仍会落在「清空记录」（见 KNOWN_ISSUES）。

### 服务与保存

| 服务 | 文件 | 行为 |
| --- | --- | --- |
| `AppStoragePaths` | `Services/AppStoragePaths.cs` | 根目录先取 `ApplicationData.Current.LocalFolder.Path`；失败时依次尝试包家族 LocalState、LocalCache、`%LOCALAPPDATA%`、`%TEMP%`（用于受限调试环境）。最终 `ForFile` 不抛异常；服务会吞掉 I/O 失败，保证 UI 在无写权限路径下也能启动（此时仅内存，不持久化）。 |
| `SettingsService` | `Services/SettingsService.cs` | 读 `settings.json`，失败回退默认 `{ QualityPreference: Auto, ReduceMotion: false }`；保存用临时文件 + 原子移动。只有用户点「完成」才会创建/更新文件；尚未修改设置时文件可能不存在。 |
| `HistoryService` | `Services/HistoryService.cs` | 读取 `history.json`，过滤空值条目；保存 `List<HistoryEntry>`（`Timestamp`、`Minimum`、`Maximum`、`Count`、`AllowDuplicates`、`Values`、`RemainingAfter` 等），新条目在最前，上限 100。 |
| `TelemetryService` | `Services/TelemetryService.cs` | 写 `telemetry/last-animation.json` 并追加 `telemetry/animation-history.jsonl`；只在本机。每次抽取（含跳过、减少动效、降档）一条。 |
| `HardwareProbe` | `Services/HardwareProbe.cs` | CPU 名称（注册表）、`Environment.ProcessorCount`、`GlobalMemoryStatusEx` 物理内存、活动显示适配器（`EnumDisplayDevices`，过滤远程/GameViewer/基本适配器，并尝试按 DriverDesc 匹配注册表 `qwMemorySize`）、屏幕宽高、`GetDpiForSystem`。 |

安装版数据根（实际验证位置）：

```text
C:\Users\ksirf\AppData\Local\Packages\RandomDraw.Desktop_3zq4vsfmbcxh4\LocalState\
```

MSIX 安装版的 `ApplicationData` 可用；用 `winapp run` 的松散开发注册在本机以 Low Integrity 运行时被拒绝写入，因此最终验收路径固定为“签名 MSIX → 安装 → Explorer AUMID 启动”。详见 [DEVELOPMENT.md](DEVELOPMENT.md)。

### 画质检测与切换

`QualityProfiles` 定义四档画像（`FpsCap`、实时模糊、光扫、光尘、阴影层数/强度、显示名称、摘要）。`Recommend(Hardware)` 使用逻辑核、总内存和独显名称做保守首启推荐（见 [USAGE.md](USAGE.md) 规则），当前机器得到 Balanced；手动选择由用户保存的首选项控制。页面切换 `StageGlass.Background` 与 `RailGlass.Background`（静态/实时），并把档位给渲染器（阴影/光效）和动画器（帧上限）。自动降档只改变本次 `EffectiveProfile`，不改偏好文件，也不改随机逻辑。

## 6. 打包与部署结构

- `Package.appxmanifest`：Identity `RandomDraw.Desktop`，发布者 `CN=RandomDrawDev`，版本 1.0.0.0，`uap10:TrustLevel="mediumIL"`、`uap10:RuntimeBehavior="packagedClassicApp"`；只有 `runFullTrust` capability。`systemAIModels` 等模板遗留能力已移除。
- `RandomDraw.App.csproj`：WinUI 3 应用；`ApplicationIcon=Assets\AppIcon.ico`；`AppIcon.png` 以 Content 纳入；`PublishTrimmed=false` 无条件（Win2D 需要），`PublishReadyToRun=true` 仅 Release 非 Debug。未裁剪是已记录的工程决策，见 KNOWN_ISSUES。
- 打包由 WinApp CLI 0.9.0 的 `winapp package` 完成；MSIX 使用本地开发证书签名；`artifacts/` 被 `.gitignore` 忽略但作为交付物保留。
- 依赖版本：.NET SDK 10.0.405 / 运行时 10.0.16；Windows App SDK 2.7.2；Win2D 1.4.0；Microsoft.Windows.SDK.BuildTools 10.0.28000.3231；Microsoft.Windows.SDK.BuildTools.WinApp 0.9.0；xunit 2.9.3、xunit.runner.visualstudio 3.1.4、Microsoft.NET.Test.Sdk 17.14.1、coverlet.collector 6.0.4。首次完整 restore 约 1.45 GB NuGet 缓存。

## 7. 非目标 / 不做的抽象

- 不引入 MVVM 工具包、DI 容器、日志框架、图表库、WebView、React 或任何跨平台 UI 工具包。
- 不为“看起来像架构”而增加接口层：随机源接口只为测试替换与边界防御；渲染时间线是纯数据类；服务类就是具体实现。
- 不把随机结果保存在动画器/渲染器中；它们只看到不可变的输入副本。结果历史写入唯一发生在 `Reveal()`。
