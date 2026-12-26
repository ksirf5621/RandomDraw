# RandomDraw v1.1 Liquid Glass · 参考库研究与技术方案

- 日期：2026-12-26
- 阶段：Phase 0（研究与方案，不修改主程序、不安装依赖）
- 基线：`main` @ `654331e`（v1.0.0）。项目审计见 [LIQUID_GLASS_AUDIT.md](LIQUID_GLASS_AUDIT.md)，进度见 [LIQUID_GLASS_PROGRESS.md](LIQUID_GLASS_PROGRESS.md)。
- **结论先行：推荐路线 B（WinUI 3 原生控件 + Win2D 光学玻璃层），不在生产中引入 React/WebView2。** 本机确有 Node、pnpm 和 WebView2 Runtime；不选它的是由于透明合成、参考库实现和本机性能/维护成本，而不是环境装不上或排斥 React。Phase 2 先做独立原型实测，未经确认不开始主界面重构。

> **后续决定与实测（已取代本页的路线 B 推荐）**：用户明确要求“不是还原复刻,是使用它的库”，因此实际使用 `liquid-glass-react`；原生 Win2D 原型被否决。后续 WebView2 实测确认 WinUI 3 的 WebView2 无法透明叠加，最终采用全窗口不透明 WebView2 + React 19 + 真实库（C# 保留随机/业务权威）；无参 `EnsureCoreWebView2Async` 的 native crash 与显式 `CreateWithOptionsAsync` 的可行路径、真实 rAF 性能（约 7→46 fps，未达 60）与四档折衷，见 [LIQUID_GLASS_IMPLEMENTATION.md](LIQUID_GLASS_IMPLEMENTATION.md)。本文件对参考库源码、props 与公式的事实研究仍然有效；路线评分与“无需 React”的结论仅作为 Phase 0 历史记录。

## 1. 研究范围、方法与证据等级

| 已做 | 证据 |
|---|---|
| clone 并通读参考库 | `%TEMP%\randomdraw-lg-reference\liquid-glass-react`，commit `ac48eab18d1f7f444ae30002d240cae29c863a21`；README、package.json、src/index.tsx（612 行）、src/shader-utils.ts（134 行）、src/utils.ts、示例页 styles |
| npm/GitHub 版本/许可证 | OpenAI 抓取工具对 GitHub/npm 部分请求被 SSRF 拦；用 GitHub git clone、raw/npm 元数据与本地文件确认；README 许可为 MIT |
| WebView2 官方能力 | Microsoft Learn `.../webview2/platforms/winui3-windows-app-sdk`（原文引用，见 §4）；`.../webview2/get-started/winui`；本机 WinUI 2.7.2 的 `Microsoft.UI.Xaml.xml` 与 NuGet 包 |
| 本机环境与工具链 | 实际执行：Node/npm/pnpm、.NET、WinApp CLI、NuGet 缓存、WebView2 Runtime 查询（见 §4.1） |
| v1.0.0 行为/构建基线 | 实际运行测试 68/68、Release x64 构建、检查已安装包并启动单次快照；详见审计报告 |
| Win2D 类型 | 扫描 `Microsoft.Graphics.Canvas.winmd` / `Interop.dll` 的元数据字符串，确认存在效果类型（不是性能/质量验证） |
| **未做（明确保留）** | 没有构建/运行 WebView2 或 React；没有运行 Win2D DisplacementMapEffect；没有测量新方案帧率、GPU 时间、显存或内存；没有修改 `src/`、`tests/` 或安装 npm 包 |

因此在下面的比较中，**可能性**与**已实测事实**严格区分：渲染质量与性能判断是待 Phase 2 验证的工程假设，不写成已有结果。

## 2. 核心参考库：rdev/liquid-glass-react

### 2.1 仓库事实

| 项 | 值 |
|---|---|
| 地址 / 本地 commit | https://github.com/rdev/liquid-glass-react · `ac48eab18d1f7f444ae30002d240cae29c863a21`（2025-06-13 的合并提交） |
| 包版本 | 1.1.1（npm latest 同为 1.1.1） |
| 许可 | MIT |
| peer 依赖 | `react >=18`、`react-dom >=18`；运行时代码没有额外大型依赖 |
| 代码 | `src/index.tsx` 22,831 B；`src/shader-utils.ts` 4,236 B；`src/utils.ts` 是 3 张预烘焙位移图的 base64（41,108 B） |
| 示例 | `liquid-glass-example/`：Next.js 15.3.3、React 19、依赖 `liquid-glass-react ^1.0.2`；没有生产构建/WebView2 接入示例 |
| 活跃度与边界 | 代码自 2025-06 后未变；README 明说 Safari/Firefox 对位移支持有限；没有 WinUI/WebView2 适配，也没有键盘/焦点/ARIA/reduced-motion 处理 |

### 2.2 最重要的发现：它不是 WebGL/Shader 库

README 把 `mode` 的第四个值叫 `shader`，容易误以为有 GPU shader；源代码不是这样：

1. `GlassFilter` 是内联 SVG `<filter>`。它用 `<feImage>` 载入位移图，用 `<feDisplacementMap xChannelSelect="R" yChannelSelect="B">` 位移源，再用 `feColorMatrix`、`feComponentTransfer`、`feGaussianBlur`、`feBlend`、`feComposite` 等拆出 R/G/B 通道并用 screen 混合，最后保留中心原始画面。
2. `standard | polar | prominent` 分别用 `src/utils.ts` 里三张预烘焙 base64 位图；`shader` 在 `useEffect` 中调用 `ShaderDisplacementGenerator.updateShader()`，是 **Canvas2D 的 JavaScript 逐像素循环** + `canvas.toDataURL()`，生成唯一 data URL 给 `feImage`。它仍然是 SVG displacement，不是 WebGL/GLSL/WebGPU，且在 UI 线程执行。
3. 视觉上的模糊来自 `.glass__warp` 的 CSS `backdrop-filter: blur(...) saturate(...)`，位移/色散由 SVG filter 完成。仓库没有 `.glsl`/`.wgsl`、WebGL context、GPU displacement pass，也没有任何 C#/WebView2 桥。

这点决定了两件事：不能把参考库当成“现成 GPU 玻璃引擎”；但它对**边缘位移、RGB 色散、边缘高光和交互参数**的配方仍可被原生 Win2D 效果重新实现，而不必引入 React 运行时。

### 2.3 公开 API 与实际行为（以源代码为准）

`LiquidGlass` 是默认导出；公开默认值（README 与 `src/index.tsx:268-285` 一致）如下。内部 `GlassContainer` 自己的默认值不同（displacementScale 25 / blurAmount 12 / saturation 180，padding `24px 32px`，glassSize 270×69）；只有直接使用内部组件才会绕过公开默认。

| 属性 | 公开默认 | 实际用途与影响（源码依据） |
|---|---:|---|
| `displacementScale` | 70 | 边缘像素位移强度。standard/polar/prominent 模式用负号，shader 模式用正号（`index.tsx:72,84,96`）；`overLight` 时减半（:489）。R 通道用 `displacementScale`，G 为 `scale*(sign - aberrationIntensity*0.05)`，B 为 `scale*(sign - aberrationIntensity*0.1)`。越大，边缘折射越强；不是 CSS px 的直接线性值 |
| `blurAmount` | 0.0625 | 不是像素值本身；实际 `backdropFilter: blur((overLight ? 12 : 4) + blurAmount * 32)px saturate(saturation%)`（:190-193）。默认深底为 6px，overLight 为 14px；README 的 0.0625 很小但会被公式放大 |
| `saturation` | 140 | 直接拼入 `saturate(140%)` |
| `aberrationIntensity` | 2 | 影响 RGB 通道的位移差（×0.05/×0.1）、RGB 后的 `feGaussianBlur stdDeviation=max(0.1, 0.5 - I*0.1)`、边缘 mask 的 `feComponentTransfer` 离散值（含 `I*0.05`）。SVG 中还声明了以 `Math.max(30, 80 - I*2)%` 为 stop 的 radialGradient；扫描 filter 链未见其被引用，不能假定它贡献了效果。值越大色散/柔化越强 |
| `elasticity` | 0.15 | 无真正的弹簧物理。边缘 200px 激活区：`fade = 1 - edgeDistance/200`；`translate((mouseX - centerX)*elasticity*0.1*fade, (mouseY - centerY)*... )`；`stretchIntensity = min(centerDistance/300, 1)*elasticity*fade`；scaleX 约 `1 + |nx|*si*0.3 - |ny|*si*0.15`，scaleY 对称，最小 clamp 到 0.8；有 onClick 且点击时 `scale(0.96)`。CSS 是 `transition: all ease-out 0.2s` |
| `cornerRadius` | 999 | 胶囊；用于 border-radius/裁剪/覆盖层，可传较小值 |
| `mode` | `"standard"` | `standard/polar/prominent` 用预烘焙位图；`shader` 在 glassSize/mode 改变时用 JS CPU 重算位移图（首次未生成时回退 standard）。大面板的 `width×height` 循环与 `toDataURL` 会很贵 |
| `overLight` / `globalMousePos` / `mouseOffset` / `mouseContainer` 等 | 依组件 | overLight 增加黑色底层、把位移减半、把模糊提高到 14px；外部可接管指针位置以在鼠标容器扩大时跟踪；`onClick` 还决定是否渲染 hover/active 高光层 |

### 2.4 组成结构和微交互

一个 `LiquidGlass` 实际是一叠绝对定位的图层：

1. **GlassContainer（.glass）**：圆角、overflow hidden、box-shadow、CSS `transition: all ease-out .2s`、内部内容层 `z-index:1`（带轻微 text-shadow 保证清晰）。
2. **折射层（span.glass__warp）**：绝对定位、受 SVG `filter: url(#...)` 和 CSS `backdrop-filter` 共同作用；根 ID 用 React `useId()` 保证实例唯一。
3. **两条玻璃边高光（span）**：1.5px padding，mask 只露出边缘；`mix-blend-mode: screen/overlay`；白色线性渐变的角度为 `135 + mouseOffset.x*1.2deg`；随指针位移改变透明度和内阴影。它主要是“渐变角度随指针变化”的模拟高光，不是环境像素采样。
4. **三层动作高光**：仅有 `onClick` 时叠在玻璃上，blend overlay，hover/active 时透明度升高（约 0.4/0.5/0.8）。
5. **overLight 黑层**：约 20% 透明黑，减少过亮背景对位移/彩边的影响。

它没有 `requestAnimationFrame` 弹簧仿真；所有形变是鼠标事件驱动 React 重渲染 + 0.2s CSS transition。pointer move 很频繁时成本明显，且没有防抖/批处理。

### 2.5 适用性评估：哪些参考、哪些不照搬

**值得转译的概念**

- 用**圆角边缘位移场**代替统一模糊：中心不变，只有边缘带发生采样位移。
- **RGB 分离的位移/模糊**产生彩边，用量收敛；`aberrationIntensity` 默认 2 的参考量级可作为起点。
- **厚度/边缘蒙版**：内阴影、外沿高光、薄半透明边三者叠加产生玻璃体量感。
- **指针驱动的高光角度/位置与按压形变**，但要把逐鼠标事件的 React 重渲染改为受控状态更新，并尊重减少动效。
- 按材质使用**不同的模糊、saturation、位移振幅**，而非只改一个全局透明值。

**不应照搬的部分**

- SVG `<filter>` + `backdrop-filter` + 每实例 `useId` 滤镜的 DOM 实现；这是网页的运行时，不是 WinUI 可用的光学管线。
- 999px 全是胶囊的做法；RandomDraw 目前的 4–8px 仪器面板语言与“子午字盘”需要保留。
- 鼠标专属的组件语义：库本身没有键盘、ARIA、焦点环、reduced-motion；现有应用的原生按钮/开关/对话框不能因此降级。
- 用 `shader` 这个 CPU Canvas2D 生成器作为“GPU 加速”卖点，或无上限增加玻璃实例数。
- 直接复制示例库的“玻璃盖在网络图片上”的演示，而忽略 RandomDraw 真正的内容层次（字盘在左，玻璃材质是服务它而不是抢焦点）。

## 3. WebView2 / React 路线的可行性

### 3.1 本机条件（实测）

- 已安装 **WebView2 Runtime 159.0.4402.78**（Evergreen）；Node `C:\Program Files\nodejs\node.exe` **v26.13.1**、npm 11.20.0、pnpm 11.22.0。DSH 自带 node v24.22.3/pnpm 11.28.5。
- Windows App SDK 2.7.2 的 Microsoft.WindowsAppSDK.WinUI 已声明依赖 **Microsoft.Web.WebView2 1.0.3719.77**，NuGet 缓存里已有 1.0.3179.45 和 1.0.3719.77；最新稳定为 1.0.4443.33。WinUI 2.7.2 的 `Microsoft.UI.Xaml.xml` 确认存在 `Microsoft.UI.Xaml.Controls.WebView2`，含 `CoreWebView2`、`Source`、`DefaultBackgroundColor` 等成员。
- 仓库内**没有** React/Vite/node_modules；npm registry 当前 latest：react/react-dom 19.3.1、vite 8.4.6、@vitejs/plugin-react 6.4.0、typescript 7.1.2。只做了查询，没有安装。
- C: 可用约 24 GB。因此“需要先装 Node”不是当前主要障碍；真正需要决定的是是否值得承担下一个运行时与重构。

### 3.2 硬限制：WinUI 3 的 WebView2 不支持透明背景

Microsoft Learn 的 [WebView2 for WinUI 3 apps](https://learn.microsoft.com/en-us/microsoft-edge/webview2/platforms/winui3-windows-app-sdk) 平台页原文：

> "In WebView2 for WinUI 3, the DefaultBackgroundColor setting exists on the WebView2 XAML object. … **Transparency: WinUI 3 doesn't support transparent backgrounds.** See Transparent background support for WebView2? · Issue #2992."

即 `DefaultBackgroundColor` 可以让 WebView2 的背景显示为某一颜色（例如深色），但不能把透明 WebView2 叠在 WinUI 3 / Win2D 控件上、让后面的像素透出来做 backdrop。`EnsureCoreWebView2Async`、`SetVirtualHostNameToFolderMapping` 等只解决托管/本地资源映射，不解决透明合成。此结论与 v0.x 的已知问题一致：不要把“WebView2 是 XAML 控件”误解成“可以像普通 XAML Border 一样透明叠加”。

因此，任何 A/C 路线都必须面对以下三选一：

1. **Web 页面自己画整个背景和全部界面**（不透明的全窗口 WebView2），然后把 Win2D 字盘以图片/帧流/或原生覆盖层方式放进页面。这样玻璃只能折射 Web 自己画出的背景；不可能直接折射原生字盘/XAML 像素。
2. **用 Win32/Composition 互操作把 WebView2 的窗口嵌入并强制透明**：官方文档明确不支持，属于未验证 hack；不列入可交付方案。
3. **在 WebView2 周围保留原生 XAML/Win2D，WebView2 仅占不透明子区域**（例如右栏全部由 React 画，字盘留在原生区）：玻璃效果存在于各区域的交界处，左右割裂、交互/对话框共享困难，且没有把字盘置于玻璃后的效果。

### 3.3 如果仍坚持 WebView2，背景帧桥的成本上限

把 Win2D 的背景送到 WebView2 的 WebGL 纹理，需要至少一条这样的链路：

`Win2D CanvasRenderTarget → 后台缓冲拷贝/编码 → C#↔JS 传输 → ImageBitmap/WebGL 纹理上传 → 玻璃着色器采样`

在 1440×900、BGRA8 下，一帧原始像素为 1440×900×4 = **5,184,000 bytes（≈4.94 MiB）**；60 fps 相当于 **311 MB/s** 的像素搬运（还不含纹理上传与多重滤镜）。1920×1080 为 8.29 MB/帧、约 497 MB/s。WebView2 的 `CoreWebView2SharedBuffer` 可能减少一些拷贝（其 docs 存在），但仍跨进程且有同步/生命周期问题；**尚未阅读 API 细节、未写实验**。在 AMD A8 + 8GB DDR3 上，这不能作为默认设计。即使可行，也只证明了“可以传帧”，不证明 60 fps 的玻璃质感与低延迟输入。

### 3.4 若采用混合路线，Bridge 的最低协议设计（备查）

如果用户在看完原型后仍要求 React/WebView2，可按下述协议实现；Phase 0 不实现：

- **唯一权威在 C#**：随机池、历史、设置验证、动画状态、QualityProfile 都由 `MainViewModel`/服务决定。React 只发送意图并显示投影状态；不得生成随机数、修改池、决定结果或覆盖设置。C# 不接受 JS 传入的任意 DrawResult/History 作为事实。
- **消息信封**：JSON 文本，`{ v: 1, seq: number, type: string, payload: … }`。宿主→Web 用 `PostWebMessageAsJson`；Web→宿主用 `window.chrome.webview.postMessage`；启动差量用只读 `stateSnapshot`，避免靠消息到达顺序假定初始状态。序号用于发现重复/乱序，幂等处理（同一 `actionId` 重放不重复抽）。
- **宿主 → Web**（至少）：`ready`（宿主能力/协议版本）、`stateSnapshot`（phase/min/max/count/allowDuplicates/spent/result/history/settings/profile）、`drawStarted`（`drawId`、固定 `values`、`timelineMs`、`fpsCap`、`startTier`、计时参数）、`drawPaused`、`drawResumed`、`drawSkipped`、`drawRevealed`（结果与历史）、`settingsChanged`、`qualityChanged`、`historyUpdated`、`glassInteraction`（如启用 pointer 反馈）。时间轴只发固定参数，避免每帧大量消息；前端仅按宿主给的 phase/时刻做视觉，不自行改结果。
- **Web → 宿主**（至少）：`clientReady`（版本/能力）、`action { name, actionId?, payload? }`，允许的动作如 `primary`、`secondary`、`toggleUnique`、`stepCount`、`copyResult`、`openSettings`、`openHistory`、`setPreference`、`setReduceMotion`、`clearHistory`、`closeDialog`。宿主校验当前 phase/是否对话框打开；非法动作返回错误并重发 `stateSnapshot`。
- **异常**：WebView2 初始化失败（Runtime 缺失/文件缺失）→ 显示原生错误并保持主窗口可用；JS 未 ready 时宿主排队但不自动执行“抽取”；重复/畸形/超大消息丢弃并计数；导航失败或 Web 崩溃时重新加载本地打包页面，重放 `stateSnapshot`；退出/切换时取消订阅，避免僵尸回调。页面资源全部本地（虚拟主机名映射/Asset 打包），不依赖 CDN。
- **验收**：C# 单元测试覆盖协议序列化/验证/幂等；Web 端组件/协议测试；WinApp UI 自动化覆盖随机、暂停/继续/跳过、历史/设置、焦点、高对比度与减少动效；内存/启动/帧节拍与原生基线对比。没有这些，不合并 React 路线。

### 3.5 WebView2 路线判断

技术可行吗？**作为不透明全 Web 页面或带割裂区域的嵌页是可行的；作为“透明玻璃覆盖在现有 WinUI/Win2D 上并折射底层”在官方文档下不可行。** 前者需要重写主界面/交互/自动化/主题，多出一个 Chromium 运行时和资产构建链，并面对旧 A8 上的性能与内存风险；这与任务“保留 RandomDraw 原生体验、最小复杂度”的目标冲突。故本方案不推荐把 A/C 作为默认落地路线；若用户愿意以全新 UI 架构为代价，才进入相应的 Phase 2 实验。

## 4. 原生 Win2D 玻璃光学管线（推荐路线 B）

### 4.1 已有能力（不是新依赖）

`Microsoft.Graphics.Win2D 1.4.0` 已在本项目使用且通过 Release 真实验证。对其 `lib/net45/Microsoft.Graphics.Canvas.winmd` 与 `Microsoft.Graphics.Canvas.Interop.dll` 做字符串元数据核对，确认有：

- `DisplacementMapEffect`、`GaussianBlurEffect`、`ColorMatrixEffect`、`BlendEffect`、`CompositeEffect`、`AlphaMaskEffect`、`CrossFadeEffect`、`DirectionalBlurEffect`、`TurbulenceEffect`、`PixelShaderEffect`
- `CanvasRenderTarget`、`CanvasCommandList`

这意味着原生路线不需要新的 NuGet 包，就能先搭出题目 P0/P1 的主要元素：位移折射、RGB 分通道色散、模糊、颜色/对比调整、边缘蒙版和合成。若最终需要基于 SDF 法线的高质量边缘高光/环境采样，再评估 `PixelShaderEffect` + HLSL；它是备选，不是前置条件。**Phase 2 必须验证这些效果在当前 R7 驱动上实际编译/绘制成功，而非只凭类型存在。**

### 4.2 真实折射如何发生（避免“假玻璃”）

WinUI 3 的公开 API 不能把任意 XAML 子树在任意时刻可靠地抓成一张可被另一控件采样的纹理；用普通 `AcrylicBrush` 或透明填充更不是折射。架构上采用一种**受控背景 × Win2D 材质**的两层渲染：

1. **背景场景层**：由 Win2D 绘制一个确定性的环境画面到离屏纹理（`CanvasRenderTarget`，可缓存在 `CanvasCommandList` 或需更新时重画）：深色基底、暖铜与冷钢的大尺度柔光、微弱的网格/刻度线、缓慢起伏的低频光团，以及可在玻璃边缘折射出可见形变的少量高对比细节。这是“真实 GPU 像素”，不是静态贴图占位。
2. **玻璃材质层**：对每一个圆角玻璃表面，把它在世界坐标下覆盖的那块背景源纹理按材质参数处理：用一张由圆角 SDF 生成的位移贴图驱动 `DisplacementMapEffect`；边缘带分别对 R/G/B 用不同位移/模糊；用 `GaussianBlurEffect` 做磨砂、`ColorMatrixEffect` 做饱和/对比/通道分离、`BlendEffect`/`CompositeEffect` 做高光/内阴影/叠加；最后裁剪到圆角。背景的高对比结构在玻璃边缘被拉伸/弯折、通道之间有微彩边——这是可被截图验证的像素位移，不是“表面加一层白色渐变”。
3. **内容层**：现有 WinUI 文本/控件/原生自动化叠在玻璃层上方，保持文字锋利（内容本身不参与位移/模糊）。背景源必须与玻璃面板的世界坐标/尺寸对齐，窗口大小、DPI、面板移动时更新裁切。

**诚实的边界**：B 折射的是由我们绘制、对外呈现的 Win2D 背景场景；它不是对“后方任意 XAML 控件、其他窗口或桌面壁纸”的通用屏幕拍照。主字盘 `PlateCanvas` 是独立控件，仍在其上方正常绘制，不会被材质模糊掉；右栏/面板/对话框的玻璃折射来自同一受控背景。若要“玻璃盖在字盘上也实时折射字盘像素”，需要额外把字盘渲染目标作为材质输入或将其纳入统一画布；这属于 Phase 2 需额外验证的可选项，不能作为默认承诺。这个边界必须由用户确认接受。

### 4.3 四种 Liquid Glass 材质的几何/光学配方（Phase 2 迭代起点）

以下是**起始目标值**，不是已实测调好的数值；Phase 2 以截图/性能数据收敛。

| 材质 | 主要使用 | 透明/着色 | 模糊 | 边缘位移/厚度 | 色散 | 高光/交互 |
|---|---|---|---|---|---|---|
| **Clear Glass** 清透 | 浮动工具、轻量 chip、次要按钮 | 最轻的冷/暖 tint，约 6–10% 叠色，不能盖住数字对比 | 最低，边缘折射必须可辨 | 较窄 bevel，位移幅度中等，边缘高光细而亮 | 低 | 静态细微边缘反光；指针 hover 小幅增亮 |
| **Regular Glass** 常规 | 主面板、控制面板、右栏 | 深色烟玻璃底（约 12–18% 叠色） | 中等，内部柔化但背景大形仍可见 | 中宽 bevel，圆角过渡平滑，边缘有厚度 | 中 | 指针靠近时高光角度/位置轻微响应；Pressed 压缩 0.98–0.99 |
| **Thick Glass** 厚 | 设置/历史/确认对话框、重点结果卡 | 更深烟色，不透明度较高，保证正文/数字 AAA 级可读 | 较高 | 大 bevel，内外双层边缘、阴影/内阴影更明显 | 中–高但边缘克制 | 打开时柔和上浮，背景只做轻微光照变化，不晃动 |
| **Interactive Glass** 交互 | 主抽取按钮、开关/步进器等可按压控件 | 继承 Regular/Clear 的基底 | 小面积，成本低 | 边缘位移+指针聚光；hover 增亮；pressed 向内压 + 短暂释放 | 低 | 指针位置驱动高光；最大 200px 作用半径；动画可中断；减少动效时仅保留静态焦点/状态描边 |

- 关键颜色仍由 `Design.xaml`/新材质 token 管理：基底 `#0C0E10`、Signal Brass `#C4AB84`、瓷白选中数字 `#F5F2EB`、辅助文字等；**位移不能让文字/数字后退到不可读**。所有 High/Ultra 的玻璃使用真实折射；Balanced 使用较低分辨率/较小位移的全功能低配版；Lite 用便宜的静态玻璃/直接降级为已有低层材质，不声称做了实时折射。四档具体开关与预算在 Phase 5 实测后定，不能提前伪称“60 FPS”。
- 色散区域只发生在折射边缘；中央仍然清晰无色偏，避免“廉价彩虹边”。

### 4.4 与现有 WinUI 3 / Win2D 结构如何结合

1. 保留 `TilePlateRenderer`、`PlateCanvas`、`TransitTimeline`、`DrawAnimator`、`RandomDrawSession` 不动。新层只是背景与玻璃表面的**渲染实现**；VM 的固定结果、暂停/跳过/减少动效等状态继续驱动时间线。
2. 推荐将新渲染代码放在独立、可测试的库（暂名 `src/RandomDraw.Glass`，C# + Win2D）中：`GlassMaterialProfile`/token、`GlassBackdropRenderer`、`GlassSurfaceRenderer`、`DisplacementMapBuilder`、`PointerLightState`，由 App 引用。若 Phase 2 证明不需要独立 assembly，也可落在 App 的 `Rendering/Glass`；不在 Phase 0 决定最终文件数，优先清晰。
3. 现有 `StageGlass`/`RailGlass` 的 XAML Border 背景改由 Win2D 玻璃控件/层的输出承担；现有文字与控件叠在上方。右栏的输入、按钮、开关的玻璃表面通过**自定义控件模板**（如 `GlassButton`、`GlassToggle` 等，仍继承/包装原生 Button/ToggleSwitch）拥有自己的透明背景与玻璃 Canvas；绝不能改成无键盘语义的纯 Canvas 绘制控件。
4. 对话框：`ContentDialog` 的默认背景需替换/包裹成 Thick Glass 表面（或自定义承载），并保留其原生焦点陷阱、Esc/默认按钮、Safe Area、ScrollViewer。Phase 2 原型需至少验证一个 ContentDialog 风格浮层的玻璃渲染，否则 Phase 4 可能返工。
5. 窗口/DPI：背景坐标用当前 XamlRoot 的尺寸与 RasterizationScale；支持 resize/最小 1280×720；96 DPI 只是本机现状，150% 用虚拟尺寸/布局与 DPI 测试验证。
6. 交互：玻璃层默认 `IsHitTestVisible=false`（纯材质背板），沿用底层 XAML 控件的输入/Automation；新的指针光照/按压状态可用 `PointerEntered/Exited/Moved/Pressed/Released/CaptureLost` 或 VisualStateManager 的动画回调驱动少量材质参数，不引入每帧 XAML 布局。减少动效时禁动态光/形变但保留对比边缘和状态颜色。
7. 数据流：`MainViewModel` 仍唯一权威；材质层只订阅已公开状态（phase/profile/result/history/settings），不写业务状态；`TilePlateRenderer` 与玻璃层都由同一 `CompositionTarget.Rendering` 时钟或事件触发重绘，避免两个时钟各自扫全屏。

### 4.5 性能工程与预算（Phase 2/5 验证）

- **目标环境优先**：当前机器 Radeon R7 是老旧 iGPU，只能作为下界；目标是 HD 530/UHD 630，最终无法在此机器外推。四档的 FpsCap 是目标不是保证；在旧机上先量后调。
- 只在需要时重绘：
  - 空闲：静态材质/背景缓存，可零持续 invalidate；仅在窗口/主题/画质变化时重建。
  - 指针：只在命中的玻璃表面局部更新光斑/高光参数，节流到显示帧；指针不移动就停止。
  - 抽取动画：`PlateCanvas` 已有每帧 `SetTime→Invalidate`；玻璃背景只在必要时（发光物缓慢漂移或抽取氛围）有限更新，不能让每个玻璃部件各自全窗口重合成。
- 预算削减顺序（不关核心）：降位移贴图/背景纹理分辨率 → 减少/关闭色散通道 → 降低或冻结非核心背景光运动 → 减少/关闭次要玻璃表面（改用低成本静态） → 自动降档（复用现有 safety net 思路，扩展触发）；抽取时间线/随机逻辑不变。
- 内存：一次性预生成每档位移图与背景，按尺寸缓存，按 profile 释放；不要每帧 new CanvasRenderTarget/brush/bitmap；禁止每帧读回像素（GPU→CPU readback 会阻塞且贵）；全窗口像素读回路径在 B 中不需要。
- 观测口径：`CompositionTarget.Rendering` UI 线程 cadence、活跃/空闲 CPU、`WorkingSet/Private`、GC 次数、启动首帧耗时、交互响应延迟、渲染目标/像素占用；GPU 时间戳如 WinApp ETW/WPR 不可得则如实记录未得，不拿 UI cadence 冒充 GPU 时间。
- 验收是相对本机 v1.0.0 基线（§5 的 Phase 2 前置实测）而言；对结果做 A/B 同窗口尺寸、同持续时间、同层级和同缩放比例比较。

## 5. 架构方案十维比较

方案定义：

- **A = WinUI 3 + WebView2 + React**：网页负责主要/全部界面与玻璃，通过桥与 C# 通信；依赖参考库的 SVG/React 实现。
- **B = WinUI 3 + Win2D 原生光学材质**：保留原生控件和字盘，用 Win2D 效果/自写 glass renderer；不引入 WebView2/React。
- **C = WinUI 3 + WebView2 + Win2D 混合**：React/网页负责玻璃 chrome，原生 Win2D 负责字盘，通过桥/纹理集成。

评分（Phase 0 工程判断，非实测；5 最好，1 最差）：

| # | 维度 | A WebView2+React | B Win2D 原生 | C 混合 | 主要依据 |
|---:|---|---:|---:|---:|---|
| 1 | Liquid Glass 视觉还原度（折射/色散/厚度/高光） | 4 | 4 | 4 | A 有参考库配方但可移植性未知；B 可用 D2D 效果重建且有自写 shader 余量；C 两套渲染层也需各自实现。均需 Phase 2 证明 |
| 2 | 真实背景折射/自动背景采样 | 2 | 4 | 2 | A 只能采样网页内背景；官方文档禁止透明叠加 WinUI；B 可采样自绘 Win2D 背景（需确认“受控背景”边界）；C 同 A 且割裂 |
| 3 | GPU/60fps 可行性（目标 R7→HD530/UHD630） | 2 | 3 | 2 | A 多进程 Chromium + SVG filter/backdrop-filter + setState 隐患；B 原生 D2D 但多张离屏效果仍待实测；C 叠加二者成本 |
| 4 | CPU/内存（8GB 老机） | 2 | 4 | 2 | WebView2 + JS 堆额外常驻；B 复用已加载 Win2D；C 最重 |
| 5 | 交互延迟/动画中断响应 | 3 | 5 | 3 | B 同一 UI 线程、现有状态机；A/C 多一跳 JS/桥，输入时序与焦点复杂 |
| 6 | 与现有 Win2D 字盘/XAML 控件/自动化的整合 | 1 | 4 | 2 | A 重写全部；B 保留 `TilePlateRenderer`+UIA 控件，只换材质层；C 字盘不能自然处于网页玻璃下 |
| 7 | 开发复杂度/工期确定性 | 2 | 3 | 1 | A 需 React+WebView2+桥+重测全 UI；B 新建原生材质但无需双运行时；C 最复杂 |
| 8 | 长期维护性 | 2 | 4 | 1 | B 单一 C#/WinUI 技术栈；A 两套前端/版本链；C 两套 runtime + IPC |
| 9 | MSIX 打包、离线与运行时依赖 | 3 | 5 | 2 | B 无新运行时/资产链，现有签名流程即用；A 要静态资源/VirtualHost/WebView2 Runtime，虽本机有但增加变数 |
| 10 | 可访问性/键盘/高 DPI 不退化 | 2 | 5 | 2 | B 沿用 XAML 控件/UIA/键盘与现有焦点策略；A 需在 React 重建 role/焦点/快捷键；C 两域焦点同步难 |
| | **合计（满分 50）** | **23** | **41** | **21** | 判断性评分，用于选择验证方向，不作为最终质量凭证 |

**建议：路线 B。** 不是因为它“必然更好看/更快”（这些尚未验证），而是它把不确定性放在可独立验证的渲染原型中，同时保留已交付、已验证的随机/动画/可访问性/打包资产；A/C 的核心前提（透明叠加折射原生背景）已被官方文档否定，要弥合只能重构整个 UI，风险与成本明显更高。若 Phase 2 发现 B 的视觉或帧预算不达标，优先调参/降场景覆盖面/用可选 HLSL 解决；**不以退回到普通 Acrylic/CSS blur 冒充 Liquid Glass**。若用户坚持 A/C，则应先做 §3 的实验并在同一验收标准下比较，不直接大规模改主程序。

## 6. Phase 2 独立原型计划（推荐路线 B）

Phase 0 已完成、未修改主程序。以下按推荐路线 B 作为独立原型验证执行；在技术可行性验证前不改主程序。

**位置与范围**

- 新建独立的 `prototype/RandomDraw.GlassLab`（WinUI 3 + Win2D，x64，可不用安装或仅独立运行；不改 `src/RandomDraw.App`）。若构建模板已有，使用当前 .NET 10 / WindowsAppSDK 2.7.2 / Win2D 1.4.0，遵循同一 `PublishTrimmed=False` 经验。
- 一个 1440×900 测试窗口：受控 Win2D 背景场景（渐变+柔光+高对比小元素），上方渲染至少：
  1. Clear Glass 浮卡（如工具条/chip）；
  2. Regular Glass 主面板（≳ 600×400）与右栏式 Regular 面板；
  3. Thick Glass 对话框/浮层；
  4. Interactive Glass 按钮/控制条，处理 Hover/Pressed/Focus/Disabled 视觉，原生命名与 AutomationId 至少能验证焦点/输入；
  5. 可选：一个实际 ContentDialog 玻璃封装的本机试验，确认模态层。
- 提供实时参数面板（仅原型）：displacement amplitude、bevel width、blur radius、saturation、aberration、tint/opacity、指针光强度、quality preset；有静态/动态切换、Reduce Motion、明暗测试背景切换。参数面板可简化但不遮挡主要原型。
- 实现路径优先用 Win2D 内置效果（`CanvasRenderTarget` + `DisplacementMapEffect`/`GaussianBlurEffect`/`ColorMatrixEffect`/`BlendEffect` 组合），不先写 HLSL；若内置无法达到目标边缘感，再开一条最小 PixelShaderEffect 试验，不并行铺开复杂代码。

**验证项与证据**

1. **真实性**：arrange 前后/折射强度不同/关闭背景图案的截图，证明玻璃边缘真实位移了背景像素、RGB 有受控色散且中心仍清楚；不是仅加半透明填充/模糊。
2. **可读性**：Clear/Regular/Thick 下的示例文字（中文、数字、状态标签）目视对比；自动颜色对比辅助检查；文字不参与位移。
3. **交互**：hover/press/focus/disabled 的 VisualState 与指针高光；点击后状态变化；快速移入移出/缩放中断时不卡；Reduce Motion 下不播放动态光且状态可辨。
4. **性能**：同一机器上记录 idle（>10 s）与连续交互（>10 s）的 UI 帧节拍分布（均值/P95/Max/掉帧指标）、WorkingSet/Private、Handles/Threads、CPU 时间、GC 次数；用固定窗口尺寸 1440×900、96 DPI、相同背景。与重新采集的 v1.0.0 稳态基线并列；原始计时另存以便复算。不得只报一个 FPS 数字或把 UI 线程 cadence 叫 GPU 时间。
5. **稳定性**：连续跑≥10 分钟（至少一次）无崩溃、无持续内存增长；resize 到 1280×720 与返回；最小化/恢复；内容缩放 100%；至少一次检查启动首帧时间。
6. **回归边界**：原型不参与现有测试计数时保持原 68 测试绿；加入 Glass 数学/位移图生成/材质 profile 的单元测试；若原型有独立项目，新增测试需在最终整合前并入 `tests/RandomDraw.Tests`。

**暂定 Go/No-Go 门槛（可据实测再校准，不预称达标）**

- 功能：至少 3 种材质+Interactive 的折射/色散/边缘/按压被截图确认；清楚可见地不同于 v1.0.0 Acrylic；文字/输入可用，焦点路径正常。
- 性能：先取得可靠 v1.0.0 稳态基线；原型在 1440×900、代表面板常驻 + Interactive 指针移动时，不得把 UI 线程平均帧节拍比基线恶化到难以维持 60 目标（暂定：平均间隔相对基线恶化 ≤1.5 ms 时进入整合评估；>3 ms 或 P95 明显恶化则先优化/降低效果，不得直接宣称 60）。R7 上结果不向 HD 530/UHD 630 外推。
- 内存：相对 v1.0.0 启动后基线，新增常驻 Private 不得无界增长；持续操作不出现单调泄漏；目标增量在原型报告里明确写出（暂以“稳定且无持续增长”为准，不先定不切实际数字）。
- 若上述不达标：优先改背景/位移分辨率、缓存、减少同时玻璃面积、用 simpler static tier；**不**回退成普通模糊并宣称完成。若原生路线被证明达不到用户的视觉要求，再向用户汇报并请其选择 A/C 的原型实验，不能在未获同意时切换技术栈/引入 React。

**预计交付物（Phase 2）**

- 原型源码与构建/运行命令；
- 截图/前后对比与原始性能 CSV/JSON；
- `docs/LIQUID_GLASS_PROGRESS.md` 更新：通过/否决项、实测数据、剩余风险；
- 按 Go/No-Go 结果更新进度记录：达到门槛后进入 Phase 3 整合；未达门槛先优化或向用户说明限制、最小替代与后续选择。原型阶段仍不修改 `RandomDraw.App` 主界面。

## 7. 后续阶段（Phase 3–7）概要

- **Phase 3 架构/Glass 核心**：把原型收敛为可测试的 `RandomDraw.Glass` 渲染库（或确定放入 App Rendering 的目录）；公开 `GlassMaterialProfile`、背景场景生成、位移图/材质渲染、缓存、dirty-region；绑定现有 QualityProfile 与 Design token；确保源/渲染器解耦，不把渲染写进 VM。
- **Phase 4 UI 改造**：按“主窗口氛围背景 → StageGlass/RailGlass 容器 → 控制面板与输入 → 按钮/开关/步进器 → ResultWell → History/Settings/Reset 对话框 → 标题栏与 API 细节”顺序小步整合，每步构建+截图+UI 自动化验证核心流程不回归；保留 44 字盘与所有快捷键/自动化 ID。修复 History 初始焦点和对话框按钮高度。
- **Phase 5 四档画质/性能**：为 Lite/Balanced/High/Ultra 定义新材质参数与成本预算；接入自动推荐、运行期降档（扩展安全网但不改 RNG/时间线）；做与 v1.0.0 基线的同条件比较；必要时用 ETW/WPR 或 D3D 时间戳取更接近 GPU 的数据并说明局限。
- **Phase 6 测试/可访问性**：原 68 测试持续绿；新增材质/几何/缓存/状态测试；UI 自动化验证四档、交互、焦点、键盘、高对比度/减少动效/数据持久化；做最终安装版 soak；做设计自审（对照 frontend-design / emil-design-eng / impeccable 等适用规则，不把 web 实现照搬）。
- **Phase 7 发布**：更新版本 1.1.0、重新生成图标不动（现品牌保留）、Release、签名 MSIX、干净安装/卸载/重装、证据和文档（README/PROJECT_CONTEXT/PERFORMANCE/KNOWN_ISSUES 等只在不干扰开发时更新；开发期优先更新 `LIQUID_GLASS_PROGRESS.md`）。最终交付完整源码、最终 MSIX、架构/实现/性能/测试/截图/已知问题。

## 8. 风险登记

| 风险 | 级别 | 影响 | 缓解/验证 |
|---|---|---|---|
| Win2D 内置效果组合达不到 Liquid Glass 的折射质感（看起来像扭曲/塑料） | 高 | 视觉验收失败 | Phase 2 先做 Clear/Regular/Thick + Interactive 分材质原型；必要时才用 PixelShaderEffect/HLSL；不以模糊充数 |
| 老 R7/未来 HD530 上多张离屏效果掉帧 | 高 | 60 目标不达、低端不流畅 | 背景/位移贴图低分辨率；静态缓存；局部重绘；四档预算；先测后调；降档不改核心动画；基线对比 |
| Win2D 不能直接折射任意 XAML/字盘 | 中（已界定） | 若用户要求“所有后方像素”则方案需扩展 | 事前写明受控背景边界；可考虑把字盘/上方层作为可选材质输入做实验，但作为额外而非承诺；用户确认 |
| 视觉与可读性冲突（色散/高光干扰数字） | 中 | 重要数字不清 | 中央无位移、只在边缘带色散；用高对比瓷白选中块；contrast/截图审核；减少动效模式；用户可调强度？不新增过多设置，先固定 token |
| XAML overlay/Win2D 层次与窗口调整的重绘/裁剪 bug | 中 | 闪烁、边缘裁切、焦点不匹配 | 统一坐标/Dpi/RasterizationScale；Phase 2 原型覆盖 resize、最小/恢复、DPI；UI 自动化+截图对比 |
| 对话框/Popup 未继承玻璃层或背景异常 | 中 | 设置/历史像旧样式、破坏统一 | 原型必须验证 ContentDialog 样式承载，不留到 Phase 7 |
| 动态光/指针引发高频重绘或 GC | 中 | 开销上升、卡顿 | 与 `CompositionTarget.Rendering` 同步；脏区/状态比较；缓存 brush/纹理；空闲停表；测量每帧分配 |
| WebView2 透明误解导致错误架构返工 | 已识别 | 大量重写 | 本研究引用官方原文；若用户仍要 A/C 先做透明/非透明最小实验和协议原型再决定 |
| 参考库许可/实现被直接复制带来的维护负担 | 低-中 | 质量/支持风险 | MIT 许可可借鉴但无需拷贝代码；仅汲取配方；B 路线为零新增运行时 |
| 测试/证据只跑 happy path 或只报均值 | 中 | 伪性能结论 | 固定协议、保留原始数据、报告均值/P95/Max/帧数/时间/尺寸/档位；不虚构 GPU 时间、不外推 Intel |
| 低完整性 loose 包/测试环境问题再次发生 | 已识别 | 持久化失败被误判为应用 bug | 使用安装的 Developer-signed MSIX 验收；开发 debug 可用于视觉但注明限制；重建后核对哈希/PID |
| 开发过程膨胀失控（引入 Node/WebView2 + 原型 + 文档） | 中 | 上下文/时间浪费 | 按进度文件逐阶段，Phase 2 原型是唯一新工作；生产 B 方案不增加 npm/WebView2 运行时 |

## 9. Phase 0 出口与开放事项

1. **当前按推荐路线 B（WinUI 3 + Win2D 原生光学玻璃层）进入 Phase 2 独立原型验证。** 玻璃折射的是控制良好的 Win2D 背景场景；字盘作为原生 Canvas 位于材质层上方，不直接成为玻璃的折射源。这个“受控背景”边界保留为原型验收和后续整合的前提。
2. 如果用户要求 React/WebView2（A/C）或要“任意后方像素/字盘也进入玻璃折射”，请明确告知；这会改变原型验证内容（透明能力官方已否定叠加，将先做最小可证伪实验而不是直接主界面重构）。单纯“为了用 React”不建议。
3. Phase 2 原型以本文件 §6 的 Go/No-Go 为继续条件；原型迭代不改主程序，结果写入 `LIQUID_GLASS_PROGRESS.md` 并如实向用户汇报。
4. 暂不需要额外安装（Node/pnpm/WebView2 Runtime 已在；Win2D 已引用；没有 npm 包安装）。若 A/C 被选择，将在获得确认后再安装 React/Vite 等依赖。

**Phase 0 已完成，现进入 Phase 2 独立原型阶段。** 已交付：[LIQUID_GLASS_AUDIT.md](LIQUID_GLASS_AUDIT.md)、本文件、[LIQUID_GLASS_PROGRESS.md](LIQUID_GLASS_PROGRESS.md)。主程序与依赖在原型验证前保持不变；尚无新的原型或性能数据。

## 10. 来源

- Reference repo: https://github.com/rdev/liquid-glass-react ，本地 clone commit `ac48eab18d1f7f444ae30002d240cae29c863a21`；载入文件路径见 §1/§2。
- Microsoft Learn — WebView2 for WinUI 3 apps: https://learn.microsoft.com/en-us/microsoft-edge/webview2/platforms/winui3-windows-app-sdk （原文 “WinUI 3 doesn't support transparent backgrounds.”，引用 Issue #2992）
- Microsoft Learn — Get started with WebView2 in WinUI 3 apps: https://learn.microsoft.com/en-us/microsoft-edge/webview2/get-started/winui
- Microsoft Learn — WebView2Reference CoreWebView2SharedBuffer: https://learn.microsoft.com/en-us/microsoft-edge/webview2/reference/winrt/microsoft_web_webview2_core/corewebview2sharedbuffer （仅确认文档存在，未使用）
- Microsoft Learn — WebView2 Win32 IDL: https://learn.microsoft.com/en-us/microsoft-edge/webview2/reference/win32/webview2-idl （仅确认文档存在）
- NuGet — Microsoft.Web.WebView2: https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/index.json （版本查询）
- NuGet — Microsoft.Graphics.Win2D 1.4.0（已在本机 `%USERPROFILE%\.nuget\packages\microsoft.graphics.win2d\1.4.0`；`Microsoft.Graphics.Canvas.winmd` 类型名扫描）
- NuGet — Windows App SDK 2.7.2 的 `Microsoft.WindowsAppSDK.WinUI` nuspec 依赖：Microsoft.Web.WebView2 1.0.3719.77
- 项目内部：`src/RandomDraw.App/Rendering/TilePlateRenderer.cs`、`src/RandomDraw.Rendering/TransitTimeline.cs`、`src/RandomDraw.Rendering/TileLayout.cs`、`src/RandomDraw.App/ViewModels/MainViewModel.cs`、`src/RandomDraw.App/MainPage.xaml(.cs)`、`Themes/Design.xaml`、`docs/PERFORMANCE.md`、`docs/DESIGN_SYSTEM.md`、`docs/evidence/`、`docs/PROJECT_CONTEXT.md`

注：本文件中的参考库行号对应本地 clone 的 `src/index.tsx`；Win2D 类型名来自二进制元数据字符串扫描，实际 API 签名与运行行为以 Phase 2 原型和最终生成文档为准。
