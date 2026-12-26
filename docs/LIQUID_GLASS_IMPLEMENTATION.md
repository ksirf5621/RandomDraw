# RandomDraw v1.1.0 · Liquid Glass Edition 实现与验收

> 交付日期：2026-12-26（UTC+8）。本版按照用户要求 **实际使用 `liquid-glass-react`**；不是 Win2D 仿制。当前可安装产物是签名 MSIX，主界面由不透明 WebView2 中的 React 19 + `liquid-glass-react` 1.1.1 呈现。

![最终安装版揭晓状态](evidence/liquid-glass-v11-final-result.png)

## 1. 交付身份

| 项目 | 最终值 |
| --- | --- |
| 版本 | 1.1.0.0（Liquid Glass Edition） |
| 安装包 | [GitHub Release v1.1.0 · RandomDraw_1.1.0.0_x64.msix](https://github.com/ksirf5621/RandomDraw/releases/download/v1.1.0/RandomDraw_1.1.0.0_x64.msix)，35,325,876 字节，构建于 2026-12-26 21:05:28 |
| SHA-256 | `F7EF823EAE8D779083C53F47E9B1DFF50025E8FB0D50E0A4910241241605B601` |
| 签名 | `CN=RandomDrawDev`，`Get-AuthenticodeSignature = Valid`；本机开发证书，非生产发布证书 |
| 包身份 | `RandomDraw.Desktop_1.1.0.0_x64__3zq4vsfmbcxh4`，AUMID `RandomDraw.Desktop_3zq4vsfmbcxh4!App` |
| 运行依赖 | Windows 11 x64；WebView2 Runtime（本机 159.0.4402.78）；.NET/Windows App Runtime 由打包项目提供 |
| 最终验证 | 干净安装后 Idle 可读；点击「抽取」得到 29；关闭并重新启动后历史保留（1 条，29），证明打包资源与 LocalState 持久化均生效 |

本机已安装该包并信任开发证书。重装同一版本但不同内容时，需先 `Remove-AppxPackage`；这会清除该包的 `LocalState`。安装步骤、公钥证书与发布流程见 [README](../README.md)、[DEVELOPMENT.md](DEVELOPMENT.md) 和 [MAINTAINING.md](../MAINTAINING.md)。

## 2. 最终架构：C# 权威 + React 显示

```text
WinUI 3 Window / GlassHostPage (WebView2)
        │  state (JSON, C#→JS) / frame (JSON, C#→JS)
        ▼
React 19 UI  ←  bridge.js  ←  http(s)://randomdraw.glass 本地静态资源
  Stage · Rail · Dialogs · Icons
  GlassSurface / GlassButton ──> liquid-glass-react 1.1.1（原库）
        │  action (JSON, JS→C#)
        ▼
GlassHostPage.xaml.cs
   │ Changed / Frame / Completed / SlowFramesSustained
   ▼
MainViewModel ── RandomDrawSession ── CryptoRandomSource
   │                 └─ Fisher–Yates / DrawRules / 会话池（未改）
   ├─ DrawAnimator（原有时间线时钟与四档降档）
   └─ SettingsService / HistoryService / TelemetryService（LocalFolder，数据路径不变）
```

- **随机与业务权威全部在 C#**：React 只发送动作意图，不能生成随机值、不能改会话池；JS→C# 消息由 C# 校验，未知动作/非法 JSON 忽略。设置只接受合法画质枚举与布尔值。
- **桥协议**：JS→C# 为 `{type:"action", action, ...detail}`；C#→JS 为 `{type:"state", ...}` 全量快照和 `{type:"frame", ruleVisible, ruleX, ruleOpacity, tiles:[{v,from,to,blend,flip,lift,tick}]}`。动作包括 `hello, primary, pause, resume, skip, secondary, resetRound, clearHistory, toggleUnique, setMin/setMax/setCount, stepCount, copy, applySettings`。新的 `hello` 会重发状态，首次状态由订阅时立即补发。
- **WebView2 宿主**：`GlassHostPage.xaml(.cs)` 使用显式 `CoreWebView2Environment.CreateWithOptionsAsync(null, AppStoragePaths.Root\WebView2, options)` 与 `EnsureCoreWebView2Async(environment)`。在 WinUI 投影上无参 `EnsureCoreWebView2Async()` 会 native crash；必须使用这条已验证路径。`AdditionalBrowserArguments = "--force-renderer-accessibility"` 让 HTML 控件能被 UIA/读屏树识别。开发期的 CDP / Vite dev flags 已在最终源码中移除。
- **资源**：Vite 5.4.21 将 React/`liquid-glass-react` 打入 `src/RandomDraw.App/GlassAssets/`（index.html、index-C1tQAlOi.js、index-C5Jlnsxr.css）。WebView2 通过虚拟主机映射 `https://randomdraw.glass/` 读取本地文件；无 CDN、无运行时网络请求。生产构建为单 JS+CSS 哈希资源。
- **旧代码**：v1.0 的 Win2D 字盘、旧 `MainPage.xaml(.cs)` 与 Windows Composition 动画代码保留在仓库和测试中（68 个 .NET 测试不变），但 `MainWindow` 不再导航到旧 `MainPage`，因此 v1.1 可见界面**不再包含 Win2D 字盘**。

### 2.1 为什么不是“WinUI 外壳 + 透明 WebView2 玻璃叠加”

用户要求在真实库存在的前提下实际使用它；按此先验证了 WebView2。事实证明：

1. 官方文档写明 WinUI 3 不支持 WebView2 透明背景；在 Windows App SDK 2.7.2 的实测中，设置 `DefaultBackgroundColor = #00000000`、HTML 透明后，WebView2 仍铺成不透明深灰，底下的 WinUI 渐变/文字不可见（见 `evidence/weblab-transparent-test.png` 与失败日志）。
2. 由于不能透明叠加，最终采用**全窗口不透明 WebView2**。这保住了真实 `liquid-glass-react` 的折射（SVG `feDisplacementMap`）和背景模糊，但取代了原计划的 Win2D 字盘与 WinUI 控件；这是任务约束冲突下选定的可运行实现，不应被描述为“完全保留了 Win2D 主界面”。
3. 更早的原生 Win2D GlassLab 原型是按“复刻材质”方向做的独立实验，被用户 2026-12-26 的指令纠正后弃用；它的图片只作过程证据，不是本次交付界面。

## 3. 界面与真实库用法

所有玻璃表面都直接渲染真实 `liquid-glass-react` 的 `<LiquidGlass>`，不是 CSS 近似：

- `GlassSurface`：在固定尺寸 slot 内放 `<LiquidGlass style="position:absolute;top:50%;left:50%;width:100%;height:100%" padding="0">`；React 内容（标题、数字块、表单、结果）是滤镜外覆盖层，位于 z-index 更高层。**文字从不经过位移滤镜**，保持清晰。
- `GlassButton`：使用库根节点 `onClick`（真实点击必须发生在 `.glass` 根内），内部原生 `<button>` 负责键盘、焦点、aria 状态；`role="switch"`、`aria-checked` 等透传到原生按钮。库的透明 overlay 会被最小 Tailwind shim（如 `.pointer-events-none`）保证不挡点击。
- 布局保持 Meridian Case 暗色暖铜色系：品牌「7」字牌、右上记录/设置、左侧 11 列 44 槽数字盘、右侧范围/数量/不重复开关/主按钮/次按钮/结果井，底部图例与快捷键说明。设置、历史、重置确认均为自绘模态，打开时主界面 `inert`，Esc 关闭；关闭后钥匙键盘焦点回到 `#primary-draw`（重置确认例外回到可用次按钮/主按钮/设置按钮）。
- 历史对话框的初始焦点现在落在「完成」（`history-close`）；清空需要内联二次确认（`#history-clear` → `#clear-confirm`）。旧 v1 的“初始焦点在清空记录”和底部按钮过小问题在新 React 对话框不复现。
- 所有主要控件带稳定 `id`/`aria-label`：`primary-draw`、`secondary-action`、`history-button`、`settings-button`、`min-input`、`max-input`、`count-input`、`validation-text`、`settings-apply`、`settings-cancel`、`history-close`、`reset-confirm`、`reset-cancel` 等。

### 3.1 材质参数

四种基础材质将库的公开 props 映射到画面；同档内所有玻璃共用一套参数（`src/RandomDraw.Glass/src/glass.jsx`）：

| 材质 | 使用位置 | displacementScale | blurAmount | saturation | aberrationIntensity | elasticity | cornerRadius |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| stage | 数字盘大面板 | 46 | 0.09 | 138 | 2.2 | 0.12 | 28 |
| rail | 右侧控制面板 | 36 | 0.12 | 130 | 2.0 | 0.10 | 26 |
| button | 按钮/开关/步进 | 24 | 0.07 | 155 | 2.2 | 0.28 | 16 |
| thick | 设置/历史/确认弹窗 | 54 | 0.17 | 134 | 2.5 | 0.10 | 26 |

`TIER_GLASS` 对 `displacementScale / blurAmount / elasticity` 分别应用倍率：Lite `0.64 / 0.55 / 0.20`，Balanced `0.80 / 0.74 / 0.55`，High `0.93 / 0.88 / 0.85`，Ultra `1.06 / 1.0 / 1.0`。`calm`（减少动效时）把 elasticity 置 0。上述参数与默认 cornerRadius 均在运行时传给真实库；SVG filter id 与 `glass__warp` 节点由库生成。

### 3.2 四档与性能折衷（重要）

- 四档枚举与「自动 → Balanced（本机）」逻辑仍由 C# `QualityProfiles` 决定，设置对话框可选手动 Lite(1) / Balanced(2) / High(3) / Ultra(4) 或 Auto(0)；选择写入原 `settings.json`，关闭即切换。
- **实测发现**：在本机保留库的 SVG filter + backdrop-filter 连续动画时，WebView2 每帧只有 7–9 fps（见第 4 节）。因此实现只在 **Lite/Balanced 的 rolling/paused 阶段**暂时撤下 `.glass__warp` 的 `filter` 与 `backdrop-filter`（仍保留玻璃壳与布局；静止后滤镜恢复）；**High/Ultra 保留实时滤镜**。这个 tier-aware fallback 在 `App.jsx` 的 `tier-${state.effectiveTier}` 与 `index.css` 中实现。
- 附带效应：Balanced 档下动画进行中的大面板玻璃折射/模糊会变弱，结束后应当恢复。若按“任何时候都必须是完整实时折射”的严格标准，这一折衷并未完全满足；它是在本机可操作性下做出的明确取舍。High/Ultra 的完整实时玻璃在最终包中的流畅度未达到可宣称水准，需更高性能设备或后续 GPU 路径。
- `Stage` 的数字格用 `React.memo` 和自定义 comparator，仅变化的格子重渲染；状态对象每帧由 C# 推送，不依赖 React 做业务判断。

## 4. 实测性能：真实 WebView rAF vs C# 时钟

**不能把 C# 的 `CompositionTarget.Rendering` tick 当作 WebView 实际帧率，也不能当作 GPU 时间戳。** v1.1 的 `AnimationReport` 保留为 C# tick 遥测并在 Note 中明确写出这一点；浏览器真实帧节奏是在开发验收中用 CDP `requestAnimationFrame` 采样得到的。

| 场景（本机 AMD A8-7650K / Radeon R7 / 8 GB） | WebView2 rAF 平均间隔 | 约合 | C# tick 平均间隔 | 备注 |
| --- | ---: | ---: | ---: | --- |
| Idle，初始基线 | 16.69 ms | 59.9 fps | — | 不重绘时接近 60 |
| 初始生产版，Balanced 单抽（未优化） | 154.8 ms | 7.2 fps | 26.80 ms（59 ticks） | 自适应降档 Balanced→Lite |
| 移出覆盖层/切过滤/排除动画后的实验 | 20–35 ms 仅无滤镜时 | 28–45 fps | ~24–27 ms | 仍常触发降档；仅 C# tick 快不算数 |
| **最终生产 bundle，Auto→Balanced 单抽（2 值）** | **21.77 ms**（70 帧 / 1502.3 ms；P95 33.6，max 200.2 ms） | **≈46 fps** | **18.74 ms**（82 ticks / 1499.7 ms；P95 31.14，max 33.99） | 未触发自适应降档；保存于 `evidence/liquid-glass-v11-perf-production.txt` |
| 最终 bundle 暖机后同类样本 | 20.53 ms（75 帧 / 1519 ms） | ≈49 fps | 18.29 ms（84 ticks） | 波动在 20–22 ms 区间 |

结论：经过“移除 stage/rail 嵌套玻璃覆盖层 → memo 数字格 → 动效中撤下 SVG filter/backdrop-filter”后，默认 Balanced 的真实 rAF 从 **约 7 fps 提升到约 46 fps**，但**仍未达到 60 fps 目标，也没有消除长帧尖峰（max 200 ms）**。这是旧四核 APU 上的实际结果；没有在 Intel HD 530/UHD 630 上测试，不能外推。

更细的归因、各实验条件与数字见 `evidence/liquid-glass-v11-perf-production.txt`、本文件的验收记录，以及旧版的性能基线 [PERFORMANCE.md](PERFORMANCE.md)。旧 v1.0 README 中“57–59 fps”的说法只适用于改版前 Win2D 路径的 C# tick；在 v1.1 中不应用作真实帧率。

### 4.1 遥测与降档注意事项

- `DrawAnimator` 的健康检查/自动降档阈值（60 档 avg>22.22 ms、30 档 avg>41.67 ms 的 C# tick 窗口）未针对 WebView2 重新设计；本机新的 Balanced 最终样本刚好不再触发，但重负载/High/Ultra 仍可能触发降档。降档只影响有效 tier，不改已保存的偏好，也不改随机结果。
- `RenderedFrames / AverageFrameMs / P95FrameMs / MaxFrameMs` 是 C# tick 采样的统计；`Note` 已改为 `C# CompositionTarget.Rendering tick cadence; not WebView2 paint cadence or a GPU timestamp.`。减少动效时仍会立即显示已经固定的结果并记录 `WasReducedMotion=true`。
- **未实现**“把浏览器 rAF 统计写回 C# 遥测”；这是后续工作。当前真实浏览器指标需要开发期 CDP 脚本才能得到，不能由最终用户从 telemetry 文件直接读出。

## 5. 功能验收记录

### 5.1 最终安装包（1.1.0.0，21:05 构建）上验证

- 干净卸载旧 1.1.0.0 → 安装新 MSIX → Explorer AUMID 启动：`Responding=True`，窗口标题 RandomDraw，加载的是本地打包资源，不是开发服务器。
- 默认 Idle：1–44、数量 1、不重复、Auto→Balanced，主按钮可读；截图 [`liquid-glass-v11-final-idle.png`](evidence/liquid-glass-v11-final-idle.png)。
- 点击「抽取」→ 揭晓 29（结果区大号 29、字盘对应格瓷白抬起带铜刻度）：[`liquid-glass-v11-final-result.png`](evidence/liquid-glass-v11-final-result.png)。
- 优雅关闭后重启：历史仍显示 29，标题“1 条记录 · 最新在前 · 仅保存在此设备”：[`liquid-glass-v11-final-history.png`](evidence/liquid-glass-v11-final-history.png)。确认 LocalState 的 `history.json` 与 `telemetry/` 写入；`settings.json` 由改动设置或 UI 写。
- 最终 `.NET` 测试：68/68（Core 29 + Rendering 39），记录 [`v11-dotnet-tests.txt`](evidence/v11-dotnet-tests.txt)。新前端 Node 测试：5/5（bridge 通信/状态帧订阅 3 项 + production bundle 结构 2 项），记录 [`v11-frontend-tests.txt`](evidence/v11-frontend-tests.txt)。

### 5.2 生产 bundle（与最终包同一份 `GlassAssets`，通过本地 Vite preview + CDP 加速检查）已验证

最终打包前，为运行完整交互自动化，曾在已安装宿主上用 `use-vite-dev.flag` 指向本地 Vite preview 服务同一份生产构建文件并开启 CDP。以下功能结论由该验证获得；最终源码/包已移除这些开发 flags，并再次完成 5.1 的打包资源冒烟：

- **抽取 / 连续抽取**：单值、范围 11–20 数量 3 的三个不同值；范围 1–2 数量 6 允许重复；界面、历史、结果为 2 列与溢出省略，状态与按钮文案正确。
- **暂停/继续**：暂停后等 700 ms 的两张截图像素完全相同（`liquid-glass-v11-paused.png`, `liquid-glass-v11-paused-B.png`），继续后结果为 27；`WasPaused=true`。
- **跳过/直接揭晓**：动画中点次按钮「直接揭晓」会立即提交已固定的结果（如 14），记录 `WasSkipped=true`。此路径最初因次按钮在 `inputsEnabled=false` 时被错误禁用而失效，后已修复。
- **重置**：不重复且本轮已抽时请求确认，确认后清空本轮进度/结果并保留历史；允许重复时立即重置。截图 [`liquid-glass-v11-reset-dialog.png`](evidence/liquid-glass-v11-reset-dialog.png)。
- **范围/数量/模式/校验**：最小值>最大值、不重复数量超过范围大小、剩余不足均给出中文提示并禁用抽按钮；允许重复与不重复切换；数量步进器/输入；输入边界 1–1,000,000 / 1–10,000（高层逻辑由原 Core 验证，UI 未测到全部极值）。
- **设置与四档**：Settings 打开/取消/应用，写入 `settings.json`；Auto 推荐 Balanced；Ultra 的选择曾生效。四档材质参数和选择入口在源码中均有；**最终生产展开下仅 Balanced（Auto）取得完整可报告性能样本；High/Ultra 完整实时滤镜状态及逐档流畅度未完成最终实测**。Lite 的视觉/动效行为只做了早期开发验证，最终包未逐档重拍。
- **减少动效**：开启后立即显示已固定结果，记录 `WasReducedMotion=true` 并跳过扫描/翻转。截图 [`liquid-glass-v11-reduced-motion.png`](evidence/liquid-glass-v11-reduced-motion.png)。
- **历史**：打开（焦点在「完成」）、滚动、内联清空确认（取消保留记录、确认清空并写 `[]`）、空状态、关闭后焦点回到主按钮；截图见 [`liquid-glass-v11-history.png`](evidence/liquid-glass-v11-history.png) 与 [`liquid-glass-v11-final-history.png`](evidence/liquid-glass-v11-final-history.png)。
- **快捷键**（CDP `rawKeyDown` 无文本注入，验证于最终生产 bundle）：`Ctrl+H` 打开历史、`Ctrl+,` 打开设置、`Esc` 关闭模态、`Ctrl+Enter` 开始新抽取、`Esc` 在动画中跳过；焦点在对话框关闭后回到 `#primary-draw`。
- **复制**：结果区的复制按钮把完整结果写入剪贴板（如 `14、20、18`），并在 1.6 秒内显示“已复制”。
- **数据兼容**：首次把 v1.1 安装到 v1.0 上时保留 LocalState 中的 v1 历史和设置（升级安装验证）；之后的同版本内容更新需要 Remove/Add，会清空 LocalState 属于 Windows 开发包行为。

### 5.3 主要截图

- [最终安装版 Idle](evidence/liquid-glass-v11-final-idle.png) · [最终安装版结果 29](evidence/liquid-glass-v11-final-result.png) · [最终安装版历史持久化](evidence/liquid-glass-v11-final-history.png)
- [设置对话框](evidence/liquid-glass-v11-settings.png) · [历史对话框（多记录）](evidence/liquid-glass-v11-history.png) · [重置确认](evidence/liquid-glass-v11-reset-dialog.png)
- [暂停冻结](evidence/liquid-glass-v11-paused.png) · [允许重复结果](evidence/liquid-glass-v11-duplicates.png) · [减少动效](evidence/liquid-glass-v11-reduced-motion.png) · [多值结果](evidence/liquid-glass-v11-multi-result.png)
- [透明 WebView2 试验失败图](evidence/weblab-transparent-test.png)（证明不能直接叠在 WinUI 背景上）

## 6. 测试与工程状态

- `dotnet test ... -c Release`：**68/68 通过**；旧 Core/Rendering/Timeline 测试未改。
- `npm test`：**5/5 通过** —— `bridge.test.mjs` 覆盖消息频道只挂一次、动作 JSON 包装、state 订阅与晚订阅补发、坏 JSON/未知消息忽略、frame 仅发给活跃订阅者并可退订；`artifacts.test.mjs` 验证打包 HTML 只引用本地哈希资源、JS/CSS 含真实库标记、可访问控件 id、tier fallback、减少动效 CSS。
- 未新增完整 React DOM/浏览器 E2E 自动化；上述交互大量依赖 CDP + UIA 手工验收。需要后续在 CI 中用 WebView2/Playwright 或 WinApp UIA 验证真实 HTML 交互、完整四档性能与关闭/重启恢复。
- `npm run build` 成功（最终资产哈希：`index-C1tQAlOi.js` 302,191 字节、`index-C5Jlnsxr.css` 35,631 字节、`index.html` 448 字节；`npm run build` 报 gzip 后 JS 110.69kB、CSS 8.18kB）。
- 运行 `npm install` 需要联网；运行/重建后应用不请求网络。依赖版本：react/react-dom 19.3.1、liquid-glass-react 1.1.1、vite 5.4.21（package.json 范围 ^5.4.14）、@vitejs/plugin-react ^4.3.4；用 Node 26.13.1 实测；npm 提示 esbuild postinstall 脚本未批准，但构建成功。

## 7. 已知问题 / 未达标与边界

1. **性能不是 60 fps**：本机最终 Balanced 的真实 WebView rAF 平均 ≈46 fps，仍有 P95 33.6 ms / max 200 ms 的尖峰。High/Ultra 在动画期间保留实时滤镜，预期更慢（早期开发预览曾见 Ultra→High、Balanced→Lite 降档），未完成最终包逐档实测；Lite 也未在最终包逐档测真实 rAF。Intel HD 530/UHD 630 完全未测。
2. **Win2D 字盘没有出现在 v1.1 可见界面**：因 WinUI3 WebView2 不支持透明，选用全窗口 React UI 后，原 Win2D 数字盘被 DOM 数字盘替代。旧 v1.0 代码与测试保留，但“保留原 Win2D 主视觉”的要求未达到；这与用户后续“必须使用真实库”的指令冲突，我们选择了后者并在此明示。
3. **Balanced/Lite 动画中的降本折衷**：动画中暂时关闭背景折射/模糊滤镜，只保留玻璃壳；静止时恢复。因此这两档动画过程并非完整实时折射；High/Ultra 不关闭滤镜但性能未达标。
4. **自适应降档仍以 C# tick 为依据**，不是 WebView rAF；可能对浏览器绘制开销不敏感。No browser rAF telemetry persisted; CDP measurement is not in shipped app.
5. **旧 v1 高管/低端（High/Ultra）与部分交互仅做开发预览验证**；最终打包安装版只做默认 Idle→抽 29→重启历史持久性的冒烟，未在最终安装版重新逐项跑完所有功能。生产 preview 与最终 bundle 相同文件；已移除 dev flags。
6. **环境局限**：96 DPI 1×、只验证 1440×900（本机窗口）和开发期 1280×720？v1.1 的最终包未重新验证紧缩布局/1280×720（v1.0 曾验过）；未测多显示器、触控笔、高对比度模式实际画面、150% DPI、睡眠恢复、数小时老化、Intel 目标 GPU。
7. **签名**：自签名开发证书；其他机器需信任证书后才能安装，不适合公开分发。
8. 更早的 v1.0 遗留问题（大边界 UI、未测设备等）仍见 [KNOWN_ISSUES.md](KNOWN_ISSUES.md)；但旧 v1 的 History 初始焦点/对话框按钮小的问题在新 React 对话框中不再复现。

## 8. 复现构建

```powershell
cd src\RandomDraw.Glass
npm install
npm test
npm run build                 # 输出到 ..\RandomDraw.App\GlassAssets
cd ..\..
dotnet test tests\RandomDraw.Tests\RandomDraw.Tests.csproj -c Release --nologo -v:minimal
winapp package .\src\RandomDraw.App\RandomDraw.App.csproj -c Release --arch x64 `
  --cert .\artifacts\devcert.pfx --cert-password randomdraw-dev `
  --output .\artifacts\RandomDraw_1.1.0.0_x64.msix
```

如需在未信任 `devcert.cer` 的机器安装，按 [DEVELOPMENT.md](DEVELOPMENT.md) 的开发证书说明把证书放入当前用户/本机受信任存储；仅用于本地测试。开发期曾用的 Vite preview/CDP flags 已从源码删除；若需复测，需临时自行添加或使用 WinApp UIA 搜索 HTML 控件（`winapp ui search` 在 `--force-renderer-accessibility` 下工作；`inspect --interactive` 只暴露 WebView2 顶层容器，HTML 控件请用 `search` 与坐标点击）。

## 9. 相关文档

- 审计与事实基线：[LIQUID_GLASS_AUDIT.md](LIQUID_GLASS_AUDIT.md)（Phase 0 初始审计；其中“建议不引入 React”的旧结论已被用户指令与最终实现取代，见文首说明）。
- 参考库源码研究与方案：[LIQUID_GLASS_RESEARCH.md](LIQUID_GLASS_RESEARCH.md)（Phase 0；路线 B 推荐已被否决，保留为决策过程证据）。
- 滚动进度与最终阶段：[LIQUID_GLASS_PROGRESS.md](LIQUID_GLASS_PROGRESS.md)
- 旧 v1.0 架构/性能/已知问题：[ARCHITECTURE.md](ARCHITECTURE.md) · [PERFORMANCE.md](PERFORMANCE.md) · [KNOWN_ISSUES.md](KNOWN_ISSUES.md)
- 证据索引：[evidence/README.md](evidence/README.md)
