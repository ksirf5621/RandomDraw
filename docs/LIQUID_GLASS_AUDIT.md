# RandomDraw v1.1 Liquid Glass · Phase 0 项目审计报告

- 日期：2026-12-26
- 范围：只读审计 v1.0.0 工程、现有测试/构建/已安装包、运行基线，以及新材质改造的约束。
- 基线：`main` @ `654331e`（`feat: deliver RandomDraw 1.0 with verified WinUI 3 release`），工作树在写入本报告前干净；已安装 `RandomDraw.Desktop 1.0.0.0`（Developer 签名，Status Ok）。
- 约束：本阶段未修改主程序源码，未安装新依赖，未做 WebView2/React 原型。参考库研究与架构建议见 [LIQUID_GLASS_RESEARCH.md](LIQUID_GLASS_RESEARCH.md)。

> **后续状态（2026-12-26 晚，已取代本页关于路线/技术的建议）**：用户随后明确要求实际使用 `liquid-glass-react`，而不是原生复刻。原生 Win2D 路线 B 原型因此弃用；最终实现采用 **WinUI 3 宿主 + 全窗口不透明 WebView2 中的 React 19 + 真实 liquid-glass-react 1.1.1**，C# 继续保持随机/业务权威。因此本文件依然有效的是对 v1.0 事实、约束与风险的审计；其中“不应把字盘改写为 React/DOM / 不引入 React”的方案结论已被用户决策取代。最终交付、真实性能与已知限制见 [LIQUID_GLASS_IMPLEMENTATION.md](LIQUID_GLASS_IMPLEMENTATION.md)。

## 1. 结论摘要

1. **v1.0.0 是可继续演进的稳定基线**：68/68 单元测试通过，Release x64 构建 0 警告 / 0 错误，已安装包可正常启动。随机、历史、设置、遥测和 44 块字盘的现有实现不需要为了玻璃效果重写。
2. **现有材质不是 Liquid Glass**：High/Ultra 的“毛玻璃”来自 WinUI `AcrylicBrush`，Balanced/Lite 是静态分层渐变；没有屏幕背景折射、色散位移、厚度法线、边缘高光或环境色彩采样。升级空间真实存在。
3. **主视觉资产必须保留**：`TilePlateRenderer`（Win2D）+ `CanvasControl` 负责 11×4、44 槽的立体数字块；本次不应把字盘改写为 React/DOM，也不应触碰随机算法与动画时间线。新玻璃层应围绕它工作。
4. **本机真实环境比旧前提更有利**：Node.js v26.13.1 / npm 11.20.0 / pnpm 11.22.0、WebView2 Runtime 159.0.4402.78 已存在；NuGet 的 Windows App SDK 2.7.2 也自带 Microsoft.Web.WebView2 依赖。真正的问题不是“装不上”，而是 WinUI 3 的 WebView2 不支持透明背景，参考库本身也不是 WebGL。
5. **建议下一阶段验证原生 Win2D 折射路线**：Win2D 1.4.0 元数据中已确认 `DisplacementMapEffect`、`GaussianBlurEffect`、`ColorMatrixEffect`、`BlendEffect`、`PixelShaderEffect` 等类型存在。先做独立原型，而不是在主界面铺开。完整比较与架构建议见研究文档。
6. **待修 UX 债与验收限制已确认**：有历史记录时，History 对话框初始焦点仍落在“清空记录”；对话框底部按钮实际仍为 32px 高；未验证 Intel HD 530/UHD 630、150% DPI、数小时长时间运行、GPU 时间与显存。任何新性能结论都必须重新测量，不能沿用 v1.0.0 数字。

## 2. 审计方法与证据

| 类别 | 实际执行 |
|---|---|
| 文档审计 | 读取 README、PROJECT_CONTEXT、ARCHITECTURE、DEVELOPMENT、PERFORMANCE、DESIGN_SYSTEM、KNOWN_ISSUES、USAGE，以及既有证据索引 |
| 源码审计 | 核对 App / Core / Rendering / Tests 项目；重点读取 MainWindow、MainPage、MainViewModel、DrawAnimator、TilePlateRenderer、QualityProfile、Design.xaml、清单与 csproj；也检查 v1.0.0 遗留的构建与运行时事实 |
| 构建与测试 | `dotnet test tests\RandomDraw.Tests\RandomDraw.Tests.csproj -c Release --nologo -v:minimal` → 68/68 通过（约 1 s，0 失败/0 跳过）；`dotnet build src\RandomDraw.App\RandomDraw.App.csproj -c Release -p:Platform=x64` → 成功，0 warnings / 0 errors（增量约 65 s） |
| 已安装包 | `Get-AppxPackage RandomDraw.Desktop` → Version 1.0.0.0 / X64 / Status Ok / SignatureKind Developer / InstallLocation `C:\Program Files\WindowsApps\RandomDraw.Desktop_1.0.0.0_x64__3zq4vsfmbcxh4` |
| 运行基线 | 启动已安装 v1.0.0，一次快速快照（PID 9612，Responding，Title RandomDraw，WorkingSet64 127,254,528 B，PrivateMemorySize64 61,530,112 B）；早前粗采样记录 Handles 923、Threads 28、3 s 空闲 CPU 时间增量约 15.6 ms。**这是启动后的单次快照，不是正式稳态基线** |
| 外部资料 | 参考库 clone 后逐文件阅读；Microsoft Learn 的 WebView2 WinUI 3 平台页与入门页（PowerShell 获取，网页抓取器对 learn.microsoft.com 的 SSRF 拦截使 `web_fetch` 不可用）；WinUI / Win2D NuGet 包元数据检查 |
| 未做 | 未构建原型，未测 WebGL/SVG filter 或 DisplacementMapEffect 的实际帧率，未测 WebView2 托管、未动系统设置，未安装 npm 包 |

参考库 clone 位于 `%TEMP%\randomdraw-lg-reference\liquid-glass-react`（临时目录，不随仓库交付；commit `ac48eab18d1f7f444ae30002d240cae29c863a21`）。

## 3. 机器、系统与工具链

| 项 | 实测值 | 对本次改造的意义 |
|---|---|---|
| OS | Windows 11 专业版 10.0.26200 x64，交互桌面会话 | 可运行 WinUI 3、Win2D、WebView2 Runtime |
| CPU | AMD A8-7650K Radeon R7（2 物理核 / 4 逻辑线程，3.29 GHz 标称） | 比任务书 Intel i5 六代 / HD 530 基线更老；只能证明在本机可行，不能外推 Intel 性能 |
| RAM | 8 GB DDR3（OS 可见 7,302,512 KB；审计快照可用约 1.9 GB） | 新增运行时必须严格衡量内存；当前已安装 app 单次快照约 61.5 MB private |
| GPU | AMD Radeon(TM) R7 Graphics，驱动 27.20.12029.1000；另有 GameViewer 虚拟显示适配器 | Win2D 当前已在此 GPU 上渲染；真实折射/色散成本待原型实测 |
| 显示 | 1920×1080 @ 59 Hz，96 DPI（100%），任务栏上工作区 1920×1032 | 只实测过 100% 缩放；150% DPI 仍是待验证项 |
| 磁盘 | C: 可用约 24 GB（审计时 25.68 GB） | 足够 NuGet/npm 与原型，但不应无谓下载大型工具 |
| .NET | SDK 10.0.405、运行时 10.0.16、MSBuild 18.9.25 | 现有目标 `net10.0-windows10.0.26100.0` 可用 |
| Windows App SDK | 2.7.2（WinUI 2.7.2；依赖 Microsoft.Web.WebView2 1.0.3719.77） | 运行时与 SDK 已就位 |
| Win2D | Microsoft.Graphics.Win2D 1.4.0（已引用、已能渲染） | 原生 GPU 效果无需新增大依赖 |
| WinApp CLI | 0.9.0 | 可用 `winapp run` 调试、`winapp package` 输出签名 MSIX |
| Node 工具 | `C:\Program Files\nodejs\node.exe` v26.13.1；npm 11.20.0；pnpm 11.22.0；DSH 自带 node v24.22.3 / pnpm 11.28.5 | 环境可用；仓库内未安装 React/Vite/node_modules |
| WebView2 Runtime | 159.0.4402.78（Evergreen） | 可以运行 WebView2；但透明窗口限制见研究文档 |
| 参考库 | rdev/liquid-glass-react，package v1.1.1，MIT，React ≥18 peer | 仅作为视觉/算法参考；不是 WebGL 库，没有 WebView2 适配 |

### 3.1 开发/测试环境特别说明

- **安装版与 loose 注册版的完整性差异**：在 DSH 激活下，`winapp run` 注册的 loose 包进程为 Low Integrity，写 `LocalState`/`%LOCALAPPDATA%\RandomDraw`/`%TEMP%\RandomDraw` 全部被拒；依赖持久化的验收必须使用已签名并正式安装的 MSIX（本机当前为 Developer 签名；证书/自签信任只影响本机）。
- MSIX 重装若遇 `0x80073CFB`（相同 identity 不同内容），先停止 `RandomDraw.App`，再 `Remove-AppxPackage` 旧包后重新 `Add-AppxPackage`。
- `PublishTrimmed=False` 必须保留：v1.0.0 的 Win2D `CanvasControl` 在模板默认 Trim 的 Release 下启动崩溃，关闭后 Debug/Release 均通过。不能为省体积重新启用。
- WinApp CLI 的 `--debug-output` 不能与 `--json` 或 `--detach` 同用；日志在 `%TEMP%` 的 `winapp-dumps`。`winapp ui send-keys` 对快捷键/真实输入需要 `--via send-input`；UIA `set-value` 对 WinUI TextBox 曾出现表面成功但实际 UI 未改的现象，文本框输入应以 `send-keys ... --via send-input --target <id>` 为准。

## 4. v1.0.0 工程盘点

### 4.1 项目与职责

| 项目 | 技术/职责 |
|---|---|
| `src/RandomDraw.Core` | 纯随机域：`RandomNumberGenerator.GetInt32`，不重复模式为升序池 + 原地 Fisher–Yates 的 `RandomDrawSession`；`DrawRules` 限制范围 1..1,000,000、数量 1..10,000 |
| `src/RandomDraw.Rendering` | 纯几何与时间轴：`TileLayout`（11 列、最多 4 行、44 槽、74:98 方块比例）与 `TransitTimeline`（Retire 180 ms、Scan 220–600 ms、Focus 860 ms 起、翻转/抬升/铜刻度/尘埃；结果在动画前已固定，扫描只显示装饰性过渡数字） |
| `src/RandomDraw.App` | WinUI 3 桌面应用：`MainWindow` 自定义标题栏 + Frame；`MainPage.xaml/.cs` 约 550 行 XAML + 1,300 行 code-behind；`MainViewModel` 事件驱动（`Changed` 为 `Action`）；`DrawAnimator` 用 `CompositionTarget.Rendering` 与 Stopwatch；`TilePlateRenderer` 用 Win2D 绘制透明画布上的 44 块字盘；设置/历史/遥测 JSON 落盘到 LocalFolder |
| `tests/RandomDraw.Tests` | xUnit，68 个测试（Core 29 + Rendering 39）；统计分布只作 smoke test，不宣称密码学证明 |
| `tests/RandomDraw.Benchmarks` | 无依赖 Core 微基准，证据在 `docs/evidence/phase2-core-benchmark.txt` |

App 仅 21 个 .cs/.xaml 源文件（不含生成物）。MainPage.xaml.cs 34,995 B、TilePlateRenderer.cs 21,591 B、MainViewModel.cs 19,130 B。既有 RNG、动画与 UI 的职责边界清楚；不建议为 React 重搭这些业务层。

### 4.2 主界面与现有交互

- 布局：1440×900 初始窗口，左边是 `StageGlass`（标题/StageMeta/状态点 + 唯一 `CanvasControl PlateCanvas`，Margin 14,2,14,14），右边 `RailColumn` 336（范围两个输入、数量 −/计数/+、校验文案、不重复开关、主按钮、次按钮/trust line、ResultWell）。小窗口下有 compact 布局（约 1280×720 验证通过）。
- 现有输入：`MinInput`、`MaxInput`、`CountInput`；`UniqueToggle`；`PrimaryButton` 依状态为 抽取/暂停/继续/再抽一次；`SecondaryButton` 为 直接揭晓/重置本轮；`CopyResultButton`；`HistoryButton`、`SettingsButton`。
- 对话框：`SettingsDialog`、`HistoryDialog`、`ResetConfirmDialog` 为 MainPage 同一 XAML 中的 `ContentDialog`。打开时主界面大部分控件 disabled；Esc 可直接揭晓；Ctrl+Enter / Ctrl+H / Ctrl+, 等快捷键由 `KeyboardAccelerator` 注册。
- 历史：revealed 时追加一次，最新在前，LocalState `history.json`，最多 100 条；重置保留历史；清空历史为内联二次确认。设置 `settings.json`；遥测 `telemetry/last-animation.json` 与 `telemetry/animation-history.jsonl`。
- 仍存在的 UX 债（v1.0.0 已知问题，不得在 Liquid Glass 改造中被视觉加重）：
  1. 有历史记录时，History 打开后初始键盘焦点在危险操作“清空记录”，预期是“完成”；空历史时正常。
  2. `ContentDialog` 底部按钮仍是 32px 高（尝试自定义样式未实际改变模板按钮高度），与 44px 触控目标的整体语言不一致。
  3. 尚无浅色主题、150% DPI 或数小时长期运行验收；30 连抽只覆盖约 2 分钟。
- 可访问性资产：现有 `AutomationId`（PrimaryDrawButton、SecondaryButton、MinInput/MaxInput/CountInput、UniqueToggle、CopyResultButton 等）、LiveSetting 的 Announcer、键盘快捷键、Focus 状态、Reduced Motion 分支。新材质层不得删除这些，尤其是不要把原生按钮换成无 role 的 div。

### 4.3 材质与设计资产

- 设计方向是 “Meridian Case / 子午字盘”：夜班精密仪器 × 活字字盘；强制深色。核心 token：bg `#0C0E10/#0B0D0F/#11151A`、stage `#111417`、rail `#171B1F`、text `#ECEEF0/#BAC1C8/#8E979F`、Signal Brass `#C4AB84`（hover `#D2BC97`、pressed `#B29A74`）、error `#E08A78`、idle 石墨块 ≈`#3B434B→#242B31`、selected porcelain `#F5F2EB→#DBD7CE`（ink `#17191B`）、spent ash `#97948B→#76736A`。字体：Segoe UI Variable / Microsoft YaHei UI + Bahnschrift SemiBold 数字；面板圆角约 8、控件 6、方块约 4。
- `Themes/Design.xaml` 目前包含：字体、全部画刷 token、氛围背景（基色 + 两个径向暖/钢色）、`StageStatic`/`RailStatic` 静态半透明渐变、`BrushStageRealtime`/`BrushRailRealtime` 的 `AcrylicBrush`，以及 Primary/Secondary/Ghost 按钮、TextBox、ToggleSwitch、RadioButton 等轻量覆盖和自定义按钮状态。
- **现状不是折射**：v1.0.0 的 High/Ultra 用 Windows Acrylic，Balanced/Lite 用静态渐变；没有对屏幕/字盘像素采样，没有位移、法线、厚度、色散、边缘聚光或指针光线响应。现有玻璃基本附着在“背景 + 阴影 + 细边框 + 半透明填充”的层次上。
- 图标已经自制（`tools/generate_brand_assets.py` → 1024 母版衍生，AppIcon.png/ico 和全部 MSIX 素材，“7”瓷牌 + 铜刻度）；新的玻璃层不得覆盖掉这一已验收的品牌资产。
- 已有一套视觉证据：`docs/evidence/release-final-idle.png`、`release-final-result.png`、`release-final-settings.png`、`release-final-history.png`、`release-compact-1280x720.png`、`brand-icon-preview.png` 等。

### 4.4 画质档现状（源代码值）

| 档位 | 名称 | FpsCap | 实时模糊 | 高光 | 尘埃 | 阴影层数 | 强度 |
|---|---|---:|---|---|---|---:|---:|
| Lite | 轻量 | 30 | 否 | 否 | 否 | 2 | 0.72 |
| Balanced | 均衡 | 60 | 否 | 否 | 否 | 3 | 0.90 |
| High | 高画质 | 60 | 是（AcrylicBrush） | 是 | 否 | 4 | 1.00 |
| Ultra | 极致 | 60 | 是（AcrylicBrush） | 是 | 是 | 5 | 1.12 |

自动推荐逻辑只读 CPU 逻辑线程/内存/显卡名称等静态信息（本机推荐 Balanced）；不读帧时间。运行期降档 `TryDegradeTier` 在 `SlowFramesSustained` 时按 Ultra→High→Balanced→Lite 降一档并改帧率上限，最多两次/次动画，不改随机结果、不写偏好；这条路径尚未在真实慢帧设备上触发验证（所有已测遥测 `WasAdaptivelyReduced=false`）。新材质需扩展现有 profile，但要保证这条安全网能真正作用于新渲染负载。

### 4.5 动画/持久化/验证事实

- 从 `Begin` 到 `Reveal`，随机结果已由 VM 固定；`TransitTimeline` 仅展示固定结果，扫描阶段所有块翻到“过路候选”，最终只有命中块抬升、双翻成瓷白并落铜刻度。暂停会冻结时钟；跳过/直接揭晓把同一结果立即定格；减少动效走同结果的无动画分支。新玻璃层只能读这些状态，不得产生或修改结果。
- 已有真实 UI 验证（v1.0.0）：单抽/多抽、不重复/允许重复（含实际重复值）、范围与数量校验、重置确认与取消、暂停帧冻结（两张截图 SHA-256 相同）、继续、直接揭晓、Esc 跳过、Ctrl+Enter/Ctrl+H/Ctrl+,、复制结果、清空历史、历史持久化并在重启后加载、四档/减少动效/自动推荐、1280×720 响应式、30 连抽约 2 分钟稳定性。验证是通过已安装 Release MSIX + `winapp ui` 自动化；遥测只是 UI 线程 `CompositionTarget.Rendering` 帧间隔，不是 GPU 时间戳。
- 因此新材质验证必须做到：旧 68 测试保留并通过；核心/动画状态机回归；新玻璃层关闭/失败时界面仍可操作；读屏/键盘路径不回退。

## 5. 现有性能证据（仅作 v1.0.0 起点）

以下取自既有 `docs/PERFORMANCE.md` 与 evidence 中的遥测/CSV；所有数值都是 UI 线程帧节拍样本，**不是** GPU 时间。测试机是 AMD A8-7650K + Radeon R7，不是任务书中的 Intel 核显。

| 样本（1–44、单抽、不重复，除非说明） | 目标 | 平均帧间隔 | P95 | Max | 帧数 | ActiveMs | 粗略节拍 |
|---|---:|---:|---:|---:|---:|---:|---:|
| Balanced | 60 | 17.067 ms | 17.062 ms | 33.969 ms | 88 | 1485.5 | ≈58.6 fps |
| High | 60 | 17.026 ms | 16.833 ms | 32.379 ms | 88 | 1485.6 | ≈58.7 fps |
| Lite | 30 | 34.528 ms | 48.702 ms | 49.632 ms | 44 | 1471.7 | ≈29.0 fps |
| Ultra（3 个数字） | 60 | 16.8988 ms | 17.1361 ms | 31.0349 ms | 91 | 1530.3 | ≈59.2 fps |
| Ultra（单抽，后一次） | 60 | 17.4847 ms | 23.3386 ms | 44.8203 ms | 86 | 1479.3 | ≈57.2 fps |

- 30 连抽（约 2 分钟，Auto/Balanced）：WS 146.5→150.7 MB（峰 155.1），Private 67.1→69.9 MB（峰 74.9），CPU 3.7→23.0 s，Handles 974→984，Threads 26→30；WS 有波动和回落，没有在窗口内观察到单调持续增长。31 条遥测均 Balanced/60 目标且未触发降档；AverageFrameMs 均值 17.564 ms、P95 均值 20.870 ms、Max 均值 33.306 ms，平均 85.68 帧。
- Core 微基准（Release）：1..44 不重复轮次 ≈0.925 µs/draw、106.2 B/draw；1,000,000 范围新池 ≈373 µs/value、4 MB/轮；仅说明随机核心不是 UI 动画的瓶颈。
- **不足**：60 目标未达到严格稳定的 60 fps；没有 Intel HD 530/UHD 630、无 GPU 时间/显存/温度/功耗、无 >2 分钟老化、DPI 100% 以外数据缺失。v1.1.0 的“提升”“变快”只能相对同一台机器/同一测量方式而言；改造前需按 Phase 2 固定协议采集更严格的 v1.0.0 稳态基线。

## 6. 需求到现状的差距（Gap）

| Liquid Glass 要求 | v1.0.0 现状 | Phase 0 判断 |
|---|---|---|
| 真实背景折射（非普通模糊/透明） | 无；只有 Acrylic 与半透明填充 | 最大缺口；必须新增折射渲染通路 |
| 玻璃厚度/圆角边缘过渡/高光层 | 有细边框、静态渐变、柔和阴影；没有基于法线/SDF 的光学层 | 可在 Win2D 材质层中重建 |
| RGB 色散/环境色采样 | 无 | 需用通道位移/颜色矩阵近似，原型实测真实感 |
| 动态背景/指针响应/按压弹性 | 仅按钮有 Hover/Pressed 视觉状态；无指针驱动的玻璃光线/形变 | 需要新的交互状态通路，且必须可中断、减少动效 |
| Clear / Regular / Thick / Interactive 四材质 | 只有档位（Lite…Ultra），无材质语义分类 | 建立材质 token 与映射，不复用旧名字混为一谈 |
| 40+ 字盘保留 Win2D、随机权威、历史/设置/时间线不动 | 已有 | 新架构的硬约束；不可用 iframe/DOM 代替 |
| 四档画质+真实测量 | 已有档位与 cadence 遥测；无新玻璃预算 | 需给新材质成本建模，实测后调参 |
| 修复 History 焦点/32px 对话框按钮 | 未修 | 归入本次改造，不作为已完成项 |
| 可访问性/离线 MSIX | v1.0.0 有原生 UIA/Keyboard/ReducedMotion；离线 MSIX 已可用 | 新层必须证明不破坏；React/WebView2 方案需要重新建立这些资产 |

## 7. 审计给出的事实约束（供方案设计使用）

1. **WinUI 3 的 WebView2 不支持透明背景**。官方文档写明 “WinUI 3 doesn't support transparent backgrounds.”，并引用 Transparent background support issue #2992。不能设计成“透明 WebView2 覆盖在现有 WinUI/字盘上读取背景”。若坚持 WebView2 方案，整块玻璃及其背景需由 Web 页面自己绘制（遮挡原有 XAML UI），或走无官方保证的截图/共享纹理桥，这需要 Phase 2 实测且违背最低复杂度原则。
2. **参考库不是 WebGL/Shader 实现**。核心是 SVG `<filter>`（`feImage` + `feDisplacementMap` + RGB 通道拆分/模糊/合成）与 CSS `backdrop-filter`；`shader` 模式是 JS Canvas2D 逐像素生成位移贴图。它揭示的是光学配方、材质参数和层次结构，而不是可直接嵌入 WinUI 3 的渲染器。参考库自身 `README` 也提示 Chromium 外的降级；没有键盘、焦点、ARIA、reduced-motion。
3. **Win2D 已有可用的原生效果类型**：`Microsoft.Graphics.Canvas.winmd` 的字符串/元数据核对确认存在 `DisplacementMapEffect`、`GaussianBlurEffect`、`ColorMatrixEffect`、`BlendEffect`、`PixelShaderEffect`、`CanvasRenderTarget`、`CanvasCommandList`（另有 AlphaMaskEffect、CrossFadeEffect、DirectionalBlurEffect、TurbulenceEffect）。它们与当前 Win2D 1.4.0 同一依赖，不需要新的运行时；但**尚未运行验证**效果质量/性能。
4. **Win2D 不能凭空抓取任意 XAML 子树作为折射纹理**。能稳定做的是：用 Win2D 自己渲染一层背景/氛围场景到纹理，再让玻璃材质对该源纹理做位移和色彩处理。这是“受控背景场景的折射”，不是对任意控件或桌面壁纸的实时屏幕折射。Phase 2 原型必须验证：折射的是真实绘制出来的像素（不是贴一张假高光图）；同时要在 UI 方案上如实说明这一边界。
5. **不能新增运行时大依赖而不先问**。当前没有 React/Vite 安装于仓库；Node/pnpm/WebView2 Runtime 已可用使原型成本低于预期，但生产采用 React 会引入打包、启动、内存、可访问性和双技术栈维护成本。是否值得必须由 Phase 2 数据决定，而不是预设。
6. **环境/流程限制**：已安装签名 MSIX 是本机持久化验收唯一可靠途经；loose winapp 包低完整性失败是已知代理环境现象。每次安装循环耗时且容易混淆旧版本，应记录版本号/哈希与 PID。发布前清理 Debug 日志与过期证据；不提交证书、pfx、MSIX（已有 .gitignore）。

## 8. 基线与 Phase 2 的衔接

- Phase 0 不更改应用代码或依赖，只新增本审计、研究方案与进度记录（`docs/LIQUID_GLASS_*.md`）。
- 进入 Phase 2 之前必须先得到用户对推荐路线的确认；若用户选择 WebView2 路线，则先做 WebView2 透明/非透明可行性实验而不是直接改主界面。
- Phase 2 的**独立原型**（暂定 `prototype/RandomDraw.GlassLab`，不改 `src/RandomDraw.App`）至少包含：受控背景（渐变 + 高对比细节）+ Clear/Regular/Thick 三块玻璃卡 + Interactive 玻璃按钮/面板；材质需显示真实像素位移、圆角边缘、色散与指针高光；测 UI 帧节拍、WS/Private、CPU 时间、启动时间、交互延迟；并保存截图与原始数据。原型完成后按量化 exit criteria 再决定是否整合主程序。
- 正式整合前将重新采集 v1.0.0 稳态基线与 A/B 相同协议数据；当前报告的单次快照只用于初判，不能当作新方案的“提升百分比”依据。

## 9. 可复现命令（只读/不修改源码）

```powershell
cd C:\Users\ksirf\Documents\deepseek-harness\default-workspace\RandomDraw
git status --short; git rev-parse --short HEAD
dotnet test tests\RandomDraw.Tests\RandomDraw.Tests.csproj -c Release --nologo -v:minimal
dotnet build src\RandomDraw.App\RandomDraw.App.csproj -c Release -p:Platform=x64
Get-AppxPackage RandomDraw.Desktop | Select-Object Name,Version,Architecture,Status,SignatureKind
Get-Process RandomDraw.App | Select-Object Id,Responding,MainWindowTitle,WorkingSet64,PrivateMemorySize64,Handles
```

完整的参考库算法/默认值/公式、WebView2 透明性证据、原生方案设计、A/B/C 十维比较、Phase 2 验证清单和风险登记见 [LIQUID_GLASS_RESEARCH.md](LIQUID_GLASS_RESEARCH.md)；阶段进度见 [LIQUID_GLASS_PROGRESS.md](LIQUID_GLASS_PROGRESS.md)。
