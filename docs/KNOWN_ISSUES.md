# 已知问题与验证边界

本文只列出未在最终交付前解决或未完成实测的事项；已完成的功能和测量见 [PROJECT_CONTEXT.md](PROJECT_CONTEXT.md) 与 [PERFORMANCE.md](PERFORMANCE.md)。

> **v1.1.0 增补（当前版本）**：v1.1 的已知问题以 [LIQUID_GLASS_IMPLEMENTATION.md](LIQUID_GLASS_IMPLEMENTATION.md) 第 7 节为准：真实 WebView rAF ≈46 fps 未达 60；High/Ultra/Lite 未在最终包逐档实测；Lite/Balanced 动画中暂时撤下 SVG/backdrop 滤镜；Win2D 字盘不再显示（WinUI3 WebView2 不支持透明，最终采用全窗口 React 库 UI）；自适应降档仍依据 C# tick；真实 rAF 遥测未写回、无完整 React E2E、未测 Intel/高 DPI/长时稳定。v1.1 的新 React 历史对话框初始焦点正确落在“完成”，旧 v1 “清空记录抢焦点”和按钮 32px 问题在新界面不复现；下面 1–3 条属于 v1.0 Win2D UI 的历史记录。

## 交互与视觉遗留

1. **有历史记录时，历史对话框的初始焦点落在「清空记录」**。空历史时初始焦点正确落在「完成」。我们尝试过在 `Opened`/`ShowAsync` 后用 `Focus()` 把焦点移到安全按钮，但实测在 30+ 条记录时仍被 ContentDialog 的首次焦点逻辑抢占。清空需要再一次点击「清空」确认，因此不是一键误删，但键盘/读屏用户的初始焦点不够理想。相关代码在 `src/RandomDraw.App/MainPage.xaml.cs` 的 `ShowHistoryDialogAsync`；`Status`: 未解决。
2. **对话框底部按钮没有达到设计系统的 44 px 高度。** 已为设置、重置确认、历史对话框设置派生的 `Dialog*ButtonStyle`，但实测历史对话框底部按钮仍为 WinUI 默认的 32 px 高度。视觉可用，属于低优先级精修债。
3. **硬件摘要文本在窄对话框内换行略显生硬**（例如 `… · 1920×1080 · 96 DPI (1x)`），不影响读数或操作。
4. **大边界值只在 Core/Rendering 层验证，未做 UI 级压力测试。** 范围上限 1,000,000、数量上限 10,000 有单元测试；UI 只实测到最多 6 个结果、1–44 与 11–20 等小范围。结果区按代码最多绘制 60 行数字，其余提示已保存至历史；10,000 个结果时的创建/滚动/复制性能未测。
5. **1366×768 @125% 或更小窗口没有实机验证。** 已验证 1440×900 与 1280×720（96 DPI，缩放 1.0）。紧凑布局在宽度 <1360 或高度 <820 时切换；没有强制最小窗口尺寸的 AppWindow 约束，极端缩小可能压缩排版。
6. **DPI 实测仅 96 DPI（1x）。** 早期 DxDiag 文本出现“System DPI Setting: 144 DPI”与有效 Win32 探测 96 不一致；以 `GetDpiForSystem`、`GetDpiForWindow`、`GetDpiForMonitor` 的有效值 96 进行验收。125% / 150% 需在实际环境补测。
7. **未实现生产级安装体验。** MSIX 使用本地自签名开发证书 `CN=RandomDrawDev`（密码见开发文档），不是受信任的发布者签名；分发给其他用户前需更换证书并重新打包。安装包/证书不纳入 git。

## 性能与设备覆盖

1. **没有在目标 Intel 核显上验证。** 目标基线是 Intel HD Graphics 530 / UHD Graphics 630；当前机器是 AMD A8-7650K（4 逻辑核 WMI 报告，2 物理核）+ AMD Radeon R7 核显、7.48 GB RAM、1920×1080 @59 Hz。只可把这个结果当作较老 AMD 核显的参考，不能证明 Intel 目标机表现。
2. **60 目标档没有严格达到 60 fps。** UI 线程帧到达节拍平均约 57–59 fps（帧间隔约 17.0–17.6 ms），且存在 31–42 ms 的单个最长间隔。Lite 约 34.5 ms/帧，接近 30 fps 档位上限。详见性能报告的逐档数字。
3. **遥测不是 GPU 计时。** `AnimationReport` 只统计 `CompositionTarget.Rendering` 的 UI 线程到达间隔，排除暂停段和 ≥250 ms 的挂起间隔；没有 GPUView/ETW、显存占用、核显频率或呈现延迟数据。
4. **自动降档逻辑未在真实慢帧场景下验证。** 实现会在 1200 ms 窗口内平均帧间隔超过 22.2 ms（60 档）或 41.7 ms（30 档）时逐档降级，最多两次，并记录 `WasAdaptivelyReduced`；本次安装版 31 次遥测全部为 `WasAdaptivelyReduced=false`，没有触发记录。
5. **稳定性循环约 2 分钟，不是长时间老化。** 30 连抽 + 1 次初始抽取，工作集 146.5→峰值 155.1→150.7 MB，私有内存 67.1→峰值 74.9→69.9 MB；GC 后有回落，未见持续单调增长，但不能替代数小时 soak。
6. **三维观感是 Win2D 2.5D 渲染而非 Direct3D 管线。** 方块厚度、投影、抬升、翻面与透视由分层渐变、偏移、缩放和阴影模拟，位置计算与图形缓存由 Win2D/Composition 处理；没有独立 Direct3D 设备或 shader 来呈现真实网格透视。它满足“优先 Composition、确有需要才 Direct3D”的约束，若未来要求真实 3D 相机则需另开渲染架构。
7. **剪贴板全量多值路径未单独做自动化测试。** 已验证单值复制文本为 `12`；代码对完整结果使用 `string.Join("、", result.Values)`，但未专门验证大量结果时的剪贴板内容。

## 开发与安装环境相关

1. **本机通过 `winapp run` 安装的松散开发包以 Low Integrity 运行。** Explorer AUMID 与此路径都未能写入 LocalState 或普通用户目录，应用因此无法持久化；这是本机 DSH/开发注册激活环境的限制，不代表普通机器必然如此。最终验收全部在签名的已安装 MSIX（Medium Integrity）上完成，持久化、历史和遥测在该路径正常。开发包路径的问题记录在 [DEVELOPMENT.md](DEVELOPMENT.md)。
2. **Release trimming 已禁用。** 模板默认的 ILLink/PublishTrimmed 会让 Win2D `CanvasControl` 启动崩溃（0xE0434352 / 80070002 / 退出码 -1073741189 类症状）；Debug 未裁剪版本渲染正常。最终无条件 `<PublishTrimmed>false</PublishTrimmed>`，`PublishReadyToRun=true` 保留。代价是分发体积较大（MSIX 约 35 MB）。
3. **当前机器上启用了 Developer Mode 并信任了本地开发证书。** 这是经用户确认的最小工具链安装方案的一部分：`AppModelUnlock` 两个 DWORD 置 1，证书加入 CurrentUser TrustedPeople 与 LocalMachine Root。没有修改驱动、GPU 设置或其他系统调优。
4. **网络搜索工具限制（环境）**：`web_search` 工具在本环境曾返回 HTTP 402；研究用官方文档通过 `web_fetch`/其他引擎读取。与本应用运行无关，应用本身不需要网络。
