# RandomDraw

RandomDraw 是一个原生 Windows 11 随机抽取桌面应用：C#、WinUI 3、Windows App SDK 与 Win2D 构建，不依赖 WebView、Electron 或浏览器运行时。

设计方向「子午字盘 / Meridian Case」把精密交通仪表与活字字盘放在一起：深色静态玻璃、石墨数字方块、瓷白命中选择、一道低饱和黄铜色刻度。随机由 .NET 加密随机源决定，动画只负责呈现，永远不会重新决定结果。

![RandomDraw 最终界面](docs/evidence/release-final-result.png)

## 版本与交付

| 项目 | 当前交付 |
| --- | --- |
| 版本 | 1.0.0.0 |
| 安装包 | [`artifacts/RandomDraw_1.0.0.0_x64.msix`](artifacts/RandomDraw_1.0.0.0_x64.msix)，35,181,881 字节，SHA-256 `240E8EC1BF6EC1C656ABC3F91721D71C12E46D13FD1A7FF83EC503C0C7ECABD1` |
| 签名 | 本地开发证书 `CN=RandomDrawDev`，签名 Valid；仅用于本地测试 |
| 目标框架 | `net10.0-windows10.0.26100.0`，最低系统版本 `10.0.17763.0` |
| 自动化测试 | 68 / 68 通过（Core 29 + Rendering 39），0 失败、0 跳过；见 [`final-tests.txt`](docs/evidence/final-tests.txt) |
| 正式验证机器 | Windows 11 专业版 26200，AMD A8-7650K，4 逻辑核，7.48 GB RAM，AMD Radeon R7，1920×1080 @ 96 DPI |

**验证边界先写在前面：** 这台机器不是指定的 Intel HD Graphics 530 / UHD Graphics 630 基线，不能据此宣称那两类核显上的性能或兼容性。60 目标档实测的 UI 线程帧节拍平均约 57–59 fps，**没有达到逐帧 ≤16.67 ms 的严格 60 fps**；Lite 档实测符合 30 fps 节拍上限。遥测是 `CompositionTarget.Rendering` 到达节拍，不是 GPU 时间戳或呈现延迟。详见 [性能报告](docs/PERFORMANCE.md) 与 [已知问题](docs/KNOWN_ISSUES.md)。

## 功能

- 默认范围 1–44，可自定义起止值；抽取数量默认 1，可输入或步进调整。
- 不重复抽取：轮内与跨次连续抽取均不重复，使用线程安全的 `RandomDrawSession`（升序池、原地 Fisher–Yates、游标连续）；也用可重复模式做独立安全采样。
- 单次、连续抽取、重置本轮、历史记录（最新在前，最多 100 条，仅存本机）、复制完整结果。
- 抽取期间暂停 / 继续，`直接揭晓` 与 `Esc` 跳过，动画被中断时结果不改变。
- 四档画质「轻量 / 均衡 / 高画质 / 极致」与自动推荐；高画质/极致启用实时 Acrylic 玻璃，极致才有光尘；减少动效直接给出已固定的结果。
- 动画遥测写入本地 JSONL：帧节拍、P95、最大帧间隔、暂停/跳过/减少动效标记。应用不请求网络。
- 键盘操作：`Ctrl+Enter`、`Ctrl+H`、`Ctrl+,`、`Esc`；所有核心操作提供 UIA AutomationId 与可见提示。

## 安装与运行

当前这台开发机已经安装最终签名包并信任其本地开发证书，可直接从开始菜单搜索 **RandomDraw** 启动，或运行：

```powershell
Start-Process explorer.exe -ArgumentList 'shell:AppsFolder\RandomDraw.Desktop_3zq4vsfmbcxh4!App'
```

在一台尚未信任证书的新机器上，需要先信任 [`artifacts/devcert.cer`](artifacts/devcert.cer)（当前用户 TrustedPeople 与 Root，或本机 Root；仅用于本地测试），再执行：

```powershell
Add-AppxPackage -Path .\artifacts\RandomDraw_1.0.0.0_x64.msix
```

`devcert.pfx` / `devcert.cer` 是自签名开发证书，密码 `randomdraw-dev` 只适用于本项目的本地测试。面向其他用户分发前，必须改用受信任的发布者证书签名并重新打包（本任务书未授权采购或配置生产签名）。`artifacts/` 被 `.gitignore` 忽略，但本次交付目录中保留了安装包与证书文件。

## 从源码构建与测试

环境要求：Windows 11、.NET SDK **10.0.405**、WinApp CLI **0.9.0**。本机工具链、安装位置和原始验证见 [环境报告](docs/PHASE0_ENVIRONMENT_REPORT.md)。在本仓库根目录执行：

```powershell
dotnet test tests\RandomDraw.Tests\RandomDraw.Tests.csproj -c Release --nologo -v:minimal
dotnet build RandomDraw.sln -c Release -p:Platform=x64
winapp package .\src\RandomDraw.App\RandomDraw.App.csproj -c Release --arch x64 `
  --cert .\artifacts\devcert.pfx --cert-password randomdraw-dev `
  --output .\artifacts\RandomDraw_1.0.0.0_x64.msix
```

更完整的工具链、证书/信任、安装循环、UI 自动化方法与工程注意事项见 [DEVELOPMENT.md](docs/DEVELOPMENT.md)。`dotnet test` 首次在受限父令牌环境下需要项目里已加的 `_MSTestEnableParentProcessQuery=false` 兼容设置，详情同文。

## 文档

| 文档 | 内容 |
| --- | --- |
| [使用说明](docs/USAGE.md) | 所有操作、状态、快捷键、保存位置与边界行为 |
| [设计系统](docs/DESIGN_SYSTEM.md) | 视觉方向、token、玻璃材质、3D/动效、响应式与设计审查记录 |
| [架构](docs/ARCHITECTURE.md) | 分层、依赖方向、随机内核、时间线、渲染器、状态机与持久化 |
| [开发指南](docs/DEVELOPMENT.md) | 可复现命令、签名/安装、测试与 UI 自动化、工具链踩坑 |
| [性能报告](docs/PERFORMANCE.md) | 测试方法、四档实测、Core 微基准、30 连抽内存/稳定性 |
| [已知问题](docs/KNOWN_ISSUES.md) | 未解 UX 债、未验证硬件/边界、签名与测量解释 |
| [项目上下文](docs/PROJECT_CONTEXT.md) / [任务](docs/TASKS.md) / [变更日志](docs/CHANGELOG.md) | 状态、决策、阶段完成记录与剩余事项 |
| [设计研究草稿](docs/design-research-draft.md) | 由设计研究子代理产出的原始提案（含未采纳的建议；权威实现以设计系统为准） |
| [证据索引](docs/evidence/README.md) | 截图、原始测试/性能输出、CSV 与里程碑记录 |

## 项目结构

```text
RandomDraw/
├─ src/
│  ├─ RandomDraw.Core/       纯 C# 随机模型、规则、安全随机源、会话与 Fisher–Yates
│  ├─ RandomDraw.Rendering/ 纯 C# 的 11 列字盘布局与确定性动画时间线
│  └─ RandomDraw.App/        WinUI 3 壳、服务、MainViewModel、DrawAnimator、Win2D 渲染器
├─ tests/
│  ├─ RandomDraw.Tests/      xUnit：随机内核 + 时间线/布局
│  └─ RandomDraw.Benchmarks/ 无依赖 Core 微基准控制台
├─ tools/generate_brand_assets.py  品牌母版与图标/磁贴 PNG、ICO 生成
├─ docs/                     设计、架构、开发、性能、阶段与证据
└─ artifacts/                本机签名安装包与开发证书（用 .gitignore 排除）
```

## 验收摘要

- **已做**：Release 编译、最终签名 MSIX 的 Remove/Add 重装并 Explorer 启动、默认/自定义范围、单抽、连抽、不重复与可重复、暂停/继续（帧冻结截图哈希一致）、直接揭晓、Esc 跳过、重置确认、历史/清空、设置/四档画质、减少动效、快捷键、复制、弹窗关闭后的焦点恢复、30 连抽内存/CPU 记录。
- **未做或未充分做**：Intel 目标核显实机、125%/150% DPI、低于 1280×720 的布局、数小时长时间运行、GPUView/ETW 级帧时间、严格 60 fps 达标、生产证书签名、自动降档阈值压力测试。

RandomDraw 的最终设计、代码与所有实测数字都可以在以上文档和 `docs/evidence/` 中复核。
