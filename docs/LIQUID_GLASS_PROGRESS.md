# RandomDraw v1.1 Liquid Glass · 开发进度

> 最后更新：2026-12-26（UTC+8）。v1.1.0 **已打包并安装验收**；完整实现/性能/限制见 [LIQUID_GLASS_IMPLEMENTATION.md](LIQUID_GLASS_IMPLEMENTATION.md)。

## 当前阶段

- **Phase 0–7 本轮交付已完成（带明确限制）**：Phase 0 审计和研究初稿推荐原生路线 B；随后因用户纠正“不是还原复刻,是使用它的库”（m02329），改用真实 `liquid-glass-react`。实测 WinUI3 WebView2 不支持透明后，采用**全窗口不透明 WebView2 的 React 19 + 真实库**方案，C# 保持业务权威。
- 最终包：`RandomDraw_1.1.0.0_x64.msix`，35,325,876 字节，SHA-256 `F7EF823EAE8D779083C53F47E9B1DFF50025E8FB0D50E0A4910241241605B601`，签名 Valid（CN=RandomDrawDev）；本机已卸载旧包、干净安装并验证。
- 尚未 git commit v1.1 工作；最后提交为 e4afb57（Phase 0 文档）。

## 阶段状态

| 阶段 | 状态 | 结果 |
| --- | --- | --- |
| Phase 0 项目审计 | ✅ | [LIQUID_GLASS_AUDIT.md](LIQUID_GLASS_AUDIT.md)：v1.0 基线 68 测试、Release 构建、Layout/性能限制 |
| Phase 1 参考库研究 | ✅ 初稿，路线已被用户纠正 | [LIQUID_GLASS_RESEARCH.md](LIQUID_GLASS_RESEARCH.md) 精确记录了库不是 WebGL、props 公式、透明限制；当时推荐 B 的结论不采纳 |
| Phase 2 原型验证 | ✅ 有结论 | 原生 Win2D GlassLab 被用户否决；WebLab 证明 WebView2 透明不可用；真实库 + WebView2 原型可运行。通过实测发现无参 EnsureCoreWebView2Async native crash，改用显式环境成功 |
| Phase 3 架构与 React 工程 | ✅ | `src/RandomDraw.Glass/`（React 19.3.1、liquid-glass-react 1.1.1、Vite 5.4.21）；`GlassHostPage`、JSON bridge、本地 GlassAssets |
| Phase 4 核心 UI 改造 | ✅（含取舍） | 真实库的面板、按钮、开关、设置/历史/重置模态、结果区、复制、快捷键；响应式样式写就但未在 v1.1 最终包逐项验证 |
| Phase 5 性能优化与画质 | ⚠️ 部分达成 | 真实 rAF 从约 7 fps→默认 Balanced 约 46 fps；仍未达 60，有长帧；High/Ultra 留实时滤镜但未完成最终逐档实测 |
| Phase 6 测试 | ⚠️ 部分 | 旧 68/68 通过；新增前端 5/5（bridge 与 production bundle）；大量 UI 交互为 UIA/CDP 手工验收，无完整 React DOM E2E |
| Phase 7 发布 | ✅ | 最终签名 MSIX、安装、Idle→抽 29→重启历史保留；文档、证据、已知问题落盘；待 git commit |

## 已完成（关键事实）

- [x] 基线审计：v1.0 源码 21 个 App 源文件；HEAD 654331e；`dotnet test` 68/68；Release 0 警告/0 错误；Node v26.13.1/npm 11.20/pnpm 11.22、WebView2 Runtime 159.0.4402.78 本来就在机器上（无需新装大型环境）。
- [x] 参考库源码研究：`liquid-glass-react` 1.1.1 是 SVG filter + CSS backdrop-filter，无 WebGL；公开 props displacementScale 70、blurAmount 0.0625、saturation 140、aberrationIntensity 2、elasticity 0.15、cornerRadius 999、mode standard/polar/prominent/shader；shader 是 JS Canvas2D O(W×H) 贴图生成；组件仅鼠标、无内建键盘/ARIA/减少动效。研究细节见 RESEARCH。
- [x] WebView2 可行性：WinUI 3 不支持透明，实测透明图仍为不透明深灰；全窗口 WebView2 方案成立。显式 `CreateWithOptionsAsync(null,userDataDir,options)` + `EnsureCoreWebView2Async(env)` 才能稳定初始化。
- [x] 原生 Win2D GlassLab 只作为被否决的实验；其实测 CanvasControl 每两 tick 才实际 Draw 一次（30fps）而 CanvasAnimatedControl 可用，但已被弃用，不能当作交付。
- [x] React/Vite 工程：真实 `<LiquidGlass>` 包装为 GlassSurface/GlassButton；四种材质 stage/rail/button/thick 与 tier 缩放；C#→React `state` / `frame`、React→C# `action`；可访问 id。
- [x] 修复的 v1.1 缺陷：主按钮变暗（嵌套 `.rail-slot .glass` 规则误覆盖，改为直接子级作用域）；直接揭晓按钮在动画中被误禁用（去掉次按钮 `disabled`）；重复抽取遥测 ResultCount 原 v1 的 bug 已继承修复（v1 已修）；History 初始焦点在新 React 对话框正确落在完成；重置/设置关闭后焦点回主按钮；footer 改为真实技术栈。
- [x] 性能优化：GlassSurface 内容移出 SVG filtered `.glass`（glass-overlay）；Tile `React.memo`；Lite/Balanced rolling/paused 暂时撤下 `.glass__warp` 的 filter+backdrop-filter（静止恢复，High/Ultra 保持实时）。测量：production 基线 12 帧/1602ms≈7.2fps → 最终 70 帧/1502ms avg21.77ms≈46fps；C# tick 18.74ms，P95 31.14ms，max 34ms；未触发降档。
- [x] 最终打包与验收：`RandomDraw_1.1.0.0_x64.msix` 安装 Status Ok、Developer 签名；Explorer AUMID 启动 PID 7964 → 抽取 29 → 优雅关闭重启 PID 10992 → 历史仍显示 29（1 条）。最终包中 dev flags 已删，加载打包资源而非 dev server；截图 `evidence/liquid-glass-v11-final-idle/result/history.png`。
- [x] 清理：验证后 Vite preview 后台 job 已终止；最终源码 `GlassHostPage` 仅保留 `--force-renderer-accessibility`，无 CDP/Vite flags；`DrawAnimator` Note 改为 `C# CompositionTarget.Rendering tick cadence; not WebView2 paint cadence or a GPU timestamp.`

## 修改/新增文件（v1.1）

- 新增 `src/RandomDraw.Glass/`：`package.json`、`package-lock.json`、`vite.config.js`、`index.html`、`src/{App,Rail,Stage,Dialogs,Icons,glass}.jsx`、`src/{bridge,main}.js`、`src/index.css`、`tests/{bridge,artifacts}.test.mjs`。
- 新增 `src/RandomDraw.App/GlassAssets/`（生产打包的 index.html + JS/CSS）与 `GlassHostPage.xaml(.cs)`。
- 改 `src/RandomDraw.App/RandomDraw.App.csproj`（GlassAssets content、Win2D refs 早先已有）、`MainWindow.xaml.cs`（导航 GlassHostPage）、`Package.appxmanifest`（1.1.0.0；uap10 TrustLevel/RuntimeBehavior）、`Animations/DrawAnimator.cs`（Note 说明）、根 `.gitignore`（node_modules）。
- 新/改文档：README、本文件、LIQUID_GLASS_IMPLEMENTATION.md、LIQUID_GLASS_AUDIT.md（文首增补）、LIQUID_GLASS_RESEARCH.md（文首增补）、旧文档追加 v1.1 提示。
- 未改随机核心 `src/RandomDraw.Core`、布局/时间线 `src/RandomDraw.Rendering`（源码与测试保持）。
- 旧 `MainPage.xaml(.cs)`、Win2D TilePlateRenderer、Design.xaml 仍编译保留，但不再被 MainWindow 导航显示。

## 测试结果

| 项 | 结果 |
| --- | --- |
| `.NET` xUnit（v11） | **68 / 68 通过**（Core 29 + Rendering 39），0 失败、0 跳过；见 `evidence/v11-dotnet-tests.txt` |
| 前端 `npm test` | **5 / 5 通过**（bridge 3 + production bundle 结构 2）；见 `evidence/v11-frontend-tests.txt` |
| Release package | `winapp package` 成功，MSIX 35,325,876 字节，Valid（CN=RandomDrawDev）；见 `LIQUID_GLASS_IMPLEMENTATION.md` |
| 最终安装包冒烟 | 干净安装→Idle→点击抽取 29→CloseMainWindow→Explorer 重启→历史记录仍为 29（1 条）；过程可复核 |
| 生产 bundle 交互验收 | 默认/单抽/三连抽/允许重复/校验/暂停冻结/继续/直接揭晓/重置确认/设置取消与应用/减少动效/历史清空/复制/Ctrl 快捷键/焦点恢复均通过（生产预览 + CDP） |
| 性能 | Idle rAF≈59.9fps；最终 Balanced 动画 rAF avg21.77ms≈46fps（P95 33.6、max 200.2ms）；C# tick≈54.6/s；**未达 60** |
| 未验证 | High/Ultra/Lite 最终包逐档性能；Intel HD530/UHD630；高 DPI；手机形态；数小时 soak；完整浏览器 E2E 自动测试 |

## 未解决问题

1. 60fps 未达；High/Ultra 保留完整实时滤镜时本机可能大幅掉帧/自适应降档；Lite/Balanced 动画中撤滤镜是视觉折衷，不是完整实时折射。
2. v1.1 可见界面不再有 Win2D 字盘（WebView2 透明性限制 + 用户选择真实库；已在 README/实现文档明确）。
3. 遥测只记录 C# tick；真实 WebView rAF 只在验收脚本测量，未持久化；自适应降档阈值仍按 C# tick。
4. 前端自动化覆盖有限（bridge/产物结构）；大量 UI 交互用一次性 CDP/UIA 验证，不在 `npm test` 中。
5. 最终包仅完成默认路径冒烟；完整交互矩阵在相同生产 bundle 的 preview 模式验证，未在最终包逐项重跑。
6. 旧自签证书、D3D/GPU 时间戳未测、大边界未做 UI 压测等见 `KNOWN_ISSUES.md`。

## 下一项具体任务

本轮交付已完成并停止；后续若要继续：

1. 在目标 Intel 核显和 150% DPI 上跑最终包，测四档真实 rAF 与降档行为；
2. 实现浏览器 rAF 统计回传 C# 遥测并基于真实帧时间调整 tier fallback（GPU 方向或更激进的内容隔离）；
3. 补齐 Playwright/WebView2 E2E 与可重复性能脚本，更新证据索引，清理/归档 `prototype/`（当前为未提交实验目录）。
