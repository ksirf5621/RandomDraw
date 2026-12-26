# RandomDraw · Liquid Glass Edition

RandomDraw 是一个 Windows 11 随机抽取桌面应用。**v1.1.0** 保留 C# / WinUI 3 / Windows App SDK 的随机与业务核心，并按用户要求实际使用 [`liquid-glass-react`](https://github.com/rdev/liquid-glass-react)（1.1.1）构建全新的 Liquid Glass 界面：C# 宿主通过 WebView2 承载 React 19，随机结果、会话池、历史与设置仍全部由 C# 权威管理，动画只负责呈现。

设计延续「Meridian Case / 子午字盘」的黑、灰、瓷白与暖铜色系；新界面把玻璃面板、按钮、对话框升级为真实库的 SVG `feDisplacementMap` 折射与背景模糊，数字块改由 React DOM 呈现。

![RandomDraw v1.1 最终安装版揭晓状态](docs/evidence/liquid-glass-v11-final-result.png)

## 版本与交付

| 项目 | 当前交付 |
| --- | --- |
| 版本 | **1.1.0.0 · Liquid Glass Edition** |
| 安装包 | [GitHub Release v1.1.0 · RandomDraw_1.1.0.0_x64.msix](https://github.com/ksirf5621/RandomDraw/releases/download/v1.1.0/RandomDraw_1.1.0.0_x64.msix) — 35,325,876 字节，SHA-256 `F7EF823EAE8D779083C53F47E9B1DFF50025E8FB0D50E0A4910241241605B601` |
| 签名 | 本地开发证书 `CN=RandomDrawDev`，`Get-AuthenticodeSignature = Valid`；公钥证书见 [Release 附件 devcert.cer](https://github.com/ksirf5621/RandomDraw/releases/download/v1.1.0/devcert.cer)；仅用于本地测试 |
| 界面技术 | WinUI 3 宿主 **WebView2** + React 19.3.1 + **liquid-glass-react 1.1.1**；Vite 5.4.21 本地打包，无 CDN |
| 核心 | C# `RandomDraw.Core`（加密随机源、Fisher–Yates、轮次规则）+ `MainViewModel` + `DrawAnimator`，与 v1.0 一致 |
| 自动化测试 | .NET **68 / 68** 通过（Core 29 + Rendering 39）；前端 **5 / 5** 通过（bridge 3 + production bundle 2） |
| 验证机器 | Windows 11 专业版 26200，AMD A8-7650K（4 逻辑核），7.48 GB RAM，AMD Radeon R7，1920×1080 @ 96 DPI |

**重要边界（先看）：**

- **这是真实库，不是仿制。** 所有主面板、按钮、开关、设置/历史/重置对话框均为实际 `liquid-glass-react` 的 `<LiquidGlass>` 节点；没有用 CSS `backdrop-filter` 假冒库。该库本身是 SVG filter + CSS backdrop-filter（`shader` 模式为 JS 生成贴图），不是 WebGL。
- **WinUI 3 的 WebView2 不支持透明背景**（Microsoft Learn 官方文档明确说明）。我们用 Windows App SDK 2.7.2 实测：WebView2 始终铺成不透明深灰，无法叠在 WinUI/Win2D 内容上。因此采用**全窗口不透明 WebView2**；旧 Win2D 字盘代码/测试仍保留，但 1.1.0 可见界面不再包含 Win2D 字盘，这是明确的取舍。
- **性能没有达到严格 60 fps。** 最终 production bundle 在本机默认 Auto→Balanced 的真实 WebView rAF 平均 **21.77 ms≈46 fps**（P95 33.6 ms、max 200.2 ms），C# `CompositionTarget.Rendering` tick 平均 18.74 ms（≈54.6 条/秒）。此前未优化生产基线仅约 7 fps。Lite/Balanced 在动画进行中会暂时撤下 SVG/backdrop 滤镜以确保可用（静止恢复），High/Ultra 保留实时滤镜但未取得最终包的完整性能成绩。**没有在 Intel HD Graphics 530 / UHD 630 上测试，不能外推。** 详见 [Liquid Glass 实现与验收](docs/LIQUID_GLASS_IMPLEMENTATION.md)。

## 功能

- 默认范围 **1–44**，可自定义起止值（1–1,000,000）；抽取数量 1–10,000，可输入或步进调整。
- 不重复抽取：轮内和跨次连续抽取均唯一；使用线程安全 `RandomDrawSession`（升序池、原地 Fisher–Yates、游标连续），允许重复使用独立加密随机采样。
- 单次/连续抽取、重置本轮、暂停/继续、直接揭晓、`Esc` 跳过；**随机结果在动画开始前已确定**，暂停、跳过或关闭动画都不改变结果。
- 结果区、复制完整结果、历史记录（最新在前、最多 100 条、LocalState 持久化）与清空确认。
- 四档画质「轻量 / 均衡 / 高画质 / 极致」+ 自动推荐（本机 Auto→Balanced）；设置和减少动效写入原 `settings.json`。
- 键盘：`Ctrl+Enter` 抽取/继续，`Ctrl+H` 历史，`Ctrl+,` 设置，`Esc` 关闭模态或跳过动画；对话框关闭后焦点回到主按钮。
- 历史/设置/重置确认是新的 Liquid Glass 模态：初始焦点在「完成」或取消类按钮，清空历史需内联二次确认。
- v1.1 最终安装包已验证：干净安装 → Idle → 抽取 29 → 优雅关闭并重启 → 历史仍显示 29；`.NET` 68 与前端 5 项测试通过。

## 安装与运行

当前这台开发机已安装最终签名包并信任其本地证书，可在开始菜单搜索 **RandomDraw**，或：

```powershell
Start-Process explorer.exe -ArgumentList 'shell:AppsFolder\RandomDraw.Desktop_3zq4vsfmbcxh4!App'
```

在另一台机器上，先从 [Releases v1.1.0](https://github.com/ksirf5621/RandomDraw/releases/tag/v1.1.0) 下载 `RandomDraw_1.1.0.0_x64.msix` 与 `devcert.cer` 到同一目录。该证书是本地开发自签证书（到期 2027-12-26，仅在信任来源时使用）；用**管理员 PowerShell** 信任它并安装：

```powershell
certutil -addstore -f Root .\devcert.cer
Add-AppxPackage -Path .\RandomDraw_1.1.0.0_x64.msix
```

若要覆盖安装**同一版本号但内容不同**的包，Windows 会报 `0x80073CFB`，需先 `Stop-Process -Name RandomDraw.App` → `Remove-AppxPackage RandomDraw.Desktop` → `Add-AppxPackage`；移除会清空该包的 `LocalState`。从 v1.0.0 升级到 v1.1.0.0 已实测保留原历史/设置。该包是开发证书自签，公开分发前需换成受信任发布者证书（本次未配置生产签名）。

## 从源码构建与测试

环境：Windows 11 x64、.NET SDK **10.0.405**、WinApp CLI **0.9.0**、Node **v26.13.1**/npm 11.20.0、WebView2 Runtime。本机首次安装的工具链与原始验证见 [环境报告](docs/PHASE0_ENVIRONMENT_REPORT.md) 和 [开发指南](docs/DEVELOPMENT.md)。

```powershell
# 1) 前端（产生 src\RandomDraw.App\GlassAssets）
cd src\RandomDraw.Glass
npm install
npm test
npm run build
cd ..\..

# 2) 核心/渲染测试与 .NET 构建
dotnet test tests\RandomDraw.Tests\RandomDraw.Tests.csproj -c Release --nologo -v:minimal
dotnet build RandomDraw.sln -c Release -p:Platform=x64

# 3) 签名 MSIX（证书密码仅用于本项目本地开发）
winapp package .\src\RandomDraw.App\RandomDraw.App.csproj -c Release --arch x64 `
  --cert .\artifacts\devcert.pfx --cert-password randomdraw-dev `
  --output .\artifacts\RandomDraw_1.1.0.0_x64.msix
```

- 最终静态资产哈希：`index-C1tQAlOi.js`（302,191 字节）与 `index-C5Jlnsxr.css`（35,631 字节）；源码在 `src/RandomDraw.Glass/`，构建输出在 `src/RandomDraw.App/GlassAssets/`。`node_modules` 不入库，运行时不需要网络；`npm install`/重建时需要。
- **不要启用 `PublishTrimmed`**：旧 Win2D `CanvasControl` 路径在裁剪后启动崩溃，v1.0/v1.1 的 csproj 均保持 `PublishTrimmed=false`。
- WebView2 必须用显式 `CoreWebView2Environment.CreateWithOptionsAsync(null, userDataDir, options)` + `EnsureCoreWebView2Async(environment)`；无参 `EnsureCoreWebView2Async()` 在本 WinUI 投影 native crash（已实测，见实现文档）。

## 文档

| 文档 | 内容 |
| --- | --- |
| [Liquid Glass 实现与验收](docs/LIQUID_GLASS_IMPLEMENTATION.md) | **v1.1 首选**：最终架构、真实库接入、玻璃参数、四档折衷、性能对比、已验证/未验证、已知问题与复现 |
| [Liquid Glass 进度](docs/LIQUID_GLASS_PROGRESS.md) | 滚动阶段记录与最终状态 |
| [Phase 0 项目审计](docs/LIQUID_GLASS_AUDIT.md) / [参考库研究](docs/LIQUID_GLASS_RESEARCH.md) | 初始 v1.0 审计与库源码研究（历史记录；当时推荐的原生路线 B 已被用户指令与后续实测否决，详见文首说明） |
| [使用说明](docs/USAGE.md) | 操作、快捷键、保存位置与边界行为（适用于两版核心交互） |
| [已知问题](docs/KNOWN_ISSUES.md) | v1.0 遗留 + 请结合实现文档的 v1.1 限制 |
| [v1.0 性能报告](docs/PERFORMANCE.md) | 旧 Win2D 路径基线与 Core 微基准；v1.1 测量以实现文档为准 |
| [架构](docs/ARCHITECTURE.md) / [开发指南](docs/DEVELOPMENT.md) / [设计系统](docs/DESIGN_SYSTEM.md) | v1.0 架构与指导；v1.1 变更见实现文档 |
| [项目上下文](docs/PROJECT_CONTEXT.md) / [任务](docs/TASKS.md) / [变更日志](docs/CHANGELOG.md) | 历史状态 + v1.1 增补 |
| [证据索引](docs/evidence/README.md) | 两版关键截图、原始性能/测试输出 |
| [维护指南](MAINTAINING.md) | 版本号位置、构建/签名/发布流程、证书与更新注意事项、不可回归项 |

## 项目结构

```text
RandomDraw/
├─ src/
│  ├─ RandomDraw.Core/       安全随机、规则、会话池（v1.0 原样）
│  ├─ RandomDraw.Rendering/  11 列布局与确定性时间线（旧 Win2D 路径仍编译/测试）
│  ├─ RandomDraw.Glass/      React 19 + liquid-glass-react 前端源码（Vite）
│  └─ RandomDraw.App/        WinUI 3 壳、MainViewModel、DrawAnimator、服务、GlassHostPage、旧 Win2D MainPage
├─ tests/
│  ├─ RandomDraw.Tests/      xUnit 68 项（Core 29 + Rendering 39）
│  └─ RandomDraw.Benchmarks/ Core 微基准
├─ tools/generate_brand_assets.py
├─ docs/                     审计、研究、实现、设计、性能、证据
├─ （历史 prototype 实验原型已清理，不随交付；相关记录见实现文档）
└─ artifacts/                本地构建输出（.gitignore 排除；正式安装包与公钥证书见 GitHub Releases）
```

## 验收摘要

- **已实测**：最终包干净安装、默认 Idle、抽取、揭晓 29、关闭重启后历史持久化；旧 Core/Rendering 68 测试；前端 bridge/产物 5 测试；生产 bundle 上的快捷键、设置/历史对话框焦点、暂停冻结、直接揭晓、重置确认、输入校验、允许重复、减少动效、复制、清空历史、生产 rAF 性能采样（Balanced≈46 fps，非 60）。
- **未达标 / 未充分验证**：严格 60 fps、High/Ultra 最终包逐档实测、Intel 目标核显、高 DPI/更小窗口的 v1.1 布局、数小时老化、GPU 时间戳、真实浏览器 rAF 遥测写回 C#；**Win2D 可见字盘不在 v1.1 界面中**。
- 原始数字、失败实验与取舍均保留在文档中，没有把估算当成实测。
