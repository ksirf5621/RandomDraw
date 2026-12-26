# RandomDraw v1.1 Liquid Glass · 开发进度

> 本项目每个阶段只维护这一份滚动进度记录；完整审计/研究在专门文档中。最后更新：2026-12-26。

## 当前阶段

- **Phase 0：项目与参考库审计、技术方案 —— 已完成。当前进入 Phase 2：独立 GlassLab 原型（按推荐路线 B，尚未改动主程序）。**
- 当前版本：应用仍为 v1.0.0，提交基线 `654331e`；Phase 0 仅新增三份 Liquid Glass 文档，未改任何应用/测试源码，未安装任何依赖。按任务书“按阶段推进、先验证再实现”的授权，不自停在纸面，继续独立原型验证。

## 已完成

- [x] 仓库状态与基线复核：`main` 干净，HEAD `654331e`；已安装 `RandomDraw.Desktop 1.0.0.0`（Developer 签名，Status Ok）。
- [x] 现有工程、Core/Rendering/App/Tests 源码与关键实现审计；有界性与“不改随机/时间线/Win2D 字盘”约束已列明。
- [x] 基线可复现性：`dotnet test` **68/68 通过**（0 失败）；Release x64 构建 **0 warnings / 0 errors**（增量约 65 s）；已安装 v1.0.0 启动并记录一次粗快照（PID 9612，Responding，WorkingSet64 127,254,528 B，PrivateMemorySize64 61,530,112 B）。**这不是正式稳态性能基线。**
- [x] 参考库 clone、通读与参数实测（源码行号/公式）：结论是 **SVG `<filter>` + CSS backdrop-filter，`shader` 模式只是 JS Canvas2D 位移图生成，不是 WebGL**；其公开 props 默认/实际行为、局限已写入研究文档。
- [x] WebView2 可行性：本机有 WebView2 Runtime 159.0.4402.78、Node v26.13.1/npm 11.20.0/pnpm 11.22.0，Windows App SDK 2.7.2 自带 WebView2 依赖；但 Microsoft Learn 明确 **WinUI 3 doesn't support transparent backgrounds**（无法透明叠加读取原生 WinUI/Win2D 背景）。React 未安装于仓库，未做原型。
- [x] 原生替代可行性调研：Win2D 1.4.0 元数据中确认存在 `DisplacementMapEffect`、`GaussianBlurEffect`、`ColorMatrixEffect`、`BlendEffect`、`PixelShaderEffect`、`CanvasRenderTarget` 等类型（未运行验证）。
- [x] A（WebView2+React）/ B（Win2D 原生） / C（混合）十维比较完成；**推荐 B**；Phase 2 独立原型验收计划和风险登记完成。
- [x] 写出三份文档：
  - `docs/LIQUID_GLASS_AUDIT.md`
  - `docs/LIQUID_GLASS_RESEARCH.md`
  - `docs/LIQUID_GLASS_PROGRESS.md`（本文件）

## 修改文件

- Phase 0 仅新增上述三份文档；无应用代码、无测试/项目配置、无依赖变更、无证书/MSIX 改动。Phase 2 的原型代码与证据将放在 `prototype/RandomDraw.GlassLab`，不混入 `src/RandomDraw.App`。

## 测试结果

| 项 | 结果 |
|---|---|
| 原有 xUnit | 68 / 68 通过，0 失败、0 跳过（v1.0.0 基线，未改代码） |
| Release x64 build | 成功；0 warnings / 0 errors（增量约 65 s） |
| 已安装包 | RandomDraw.Desktop 1.0.0.0，Developer 签名，Status Ok；已启动 |
| 新玻璃效果原型 | **进行中**：先创建独立 `prototype/RandomDraw.GlassLab`，用 Win2D 内置 displacement/blur 效果实测折射链路与帧成本；尚无结果 |
| WebView2/React 原型 | 未开始；Phase 0 未安装任何 npm 包 |
| 新方案性能 | **没有新实测数据**；不把文档中的工程估计当实测 |

## 未解决问题 / 决定点

1. **当前验证路线**：按研究文档推荐 B（WinUI 3 + Win2D 原生光学层）先做独立原型；暂不在生产引入 React/WebView2。如原型证明视觉或性能不达标，再向用户说明限制并评估 A/C 小实验，不能在未获同意时切换技术栈。
2. **“受控背景”边界**：原生路线由 Win2D 绘制背景/氛围场景，玻璃对其纹理做真实像素位移；不是任意 XAML/桌面/字盘像素的屏幕折射。若用户要求连 44 字盘也作为折射源，属于额外实验项，需另行验证，不能默认承诺。
3. 新材质性能未知：`DisplacementMapEffect` 等在新旧 GPU 上的视觉质量/帧成本/内存仍待 Phase 2 原生原型实测。v1.0.0 的 57–59 fps 是 UI 线程 cadence，不是 GPU 时间，也不是新方案结论。
4. 现有 UX 债：History 有记录时初始焦点仍在“清空记录”；ContentDialog 按钮 32px 未达 44px 目标——计划在 Phase 4 一并修。
5. 仍未验证的目标范围：Intel HD 530/UHD 630、150% DPI、数小时老化、GPU 时间/显存/温度。

## 下一项具体任务（现在执行）

- **Phase 2 — 独立原型**：新建 `prototype/RandomDraw.GlassLab`（WinUI 3 + Win2D，**不改 `src/RandomDraw.App`**），验证路线 B：
  1. 先按固定协议重采 v1.0.0 的正式稳态基线（idle/交互/内存/CPU/首帧时间）；
  2. 原型渲染受控 Win2D 背景 + Clear / Regular / Thick 玻璃卡 + Interactive 按钮或控制面板 + 至少一次 ContentDialog 玻璃承载试验；
  3. 输出截图前后对比、帧节拍原始数据、WS/Private/CPU、GC、10 分钟稳定性与 1280×720/resize 检查；
  4. 按研究文档 §6 的暂定 Go/No-Go 决策并更新本进度文件；通过后进入 Phase 3 整合，未通过则先优化或如实汇报限制与最小替代。

## 关键链接

- 项目审计：[LIQUID_GLASS_AUDIT.md](LIQUID_GLASS_AUDIT.md)
- 研究/技术方案：[LIQUID_GLASS_RESEARCH.md](LIQUID_GLASS_RESEARCH.md)
- 现有基线：[PERFORMANCE.md](PERFORMANCE.md) · [PROJECT_CONTEXT.md](PROJECT_CONTEXT.md) · [KNOWN_ISSUES.md](KNOWN_ISSUES.md)
- 既有证据：[evidence/README.md](evidence/README.md)
