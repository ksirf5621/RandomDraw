# Evidence index

本目录只保留可复核的交付与基线证据。临时测试截图、被否决的原生 GlassLab 原型截图及其构建目录、失败的 Vite 开发缓存已清理。最终版本是 **v1.1.0 Liquid Glass Edition**；`release-*` 等文件是 **v1.0.0 Win2D 基线** 的历史证据，不要与当前界面混淆。

## v1.1.0 — Liquid Glass Edition（当前交付）

| 文件 | 证明内容 |
| --- | --- |
| `liquid-glass-v11-final-idle.png` | 最终签名 MSIX 1.1.0.0 干净安装后的 Idle：1–44、数量 1、不重复、Auto→Balanced；真实 Liquid Glass 界面与品牌图标 |
| `liquid-glass-v11-final-result.png` | 同一最终安装包点击「抽取」后的揭晓：结果 29，对应方块抬升为瓷白并带铜刻度；主按钮变为「再抽一次 →」 |
| `liquid-glass-v11-final-history.png` | 优雅关闭→重启后的历史对话框：仍显示 1 条记录 29（本地持久化验收）；初始焦点在「完成」 |
| `liquid-glass-v11-settings.png` / `liquid-glass-v11-history.png` | 设置对话框（画质、自动推荐、硬件、减少动效、采样）与多记录历史对话框的状态截图（来自已做功能验证的 v1.1 构建） |
| `liquid-glass-v11-reset-dialog.png` | 不重复模式本轮已有结果时的重置确认模态 |
| `liquid-glass-v11-paused.png` / `liquid-glass-v11-paused-B.png` | 暂停后间隔 700 ms 的两张截图，SHA-256 相同，用于证明帧冻结 |
| `liquid-glass-v11-duplicates.png` / `liquid-glass-v11-multi-result.png` | 允许重复的 6 值结果（含重复值）与不重复模式的多值结果布局 |
| `liquid-glass-v11-reduced-motion.png` | 开启减少动效后立即揭晓的界面状态 |
| `liquid-glass-v11-perf-production.txt` | 生产 bundle 的 CDP/rAF 原始测量：Idle rAF ≈59.9 fps；默认 Balanced 动画 avg 21.77 ms ≈46 fps、P95 33.6 ms、max 200.2 ms；C# tick avg 18.74 ms。不是 GPU 时间戳 |
| `v11-frontend-tests.txt` / `v11-dotnet-tests.txt` | v1.1 测试结果：Node 前端 5/5 通过；.NET 68/68 通过 |
| `weblab-transparent-test.png` / `weblab-startup.log` | WebView2 透明背景失败试验截图与启动/异常日志：证明 WinUI 3 WebView2 不能透明叠在 WinUI 背景上，最终采用全窗口不透明 WebView2 |

## v1.0.0 — Win2D 基线（历史）

| 文件 | 证明内容 |
| --- | --- |
| `release-final-idle.png` / `release-final-result.png` / `release-final-settings.png` | v1.0 最终包的 Win2D 界面与设置对话框 |
| `release-final-history.png` / `release-history-empty-final.png` | v1.0 历史对话框与空状态；已知“初始焦点落到清空记录”的问题仅在 v1.0 Win2D UI 中存在，v1.1 React 模态不复现 |
| `release-compact-1280x720.png` | v1.0 紧凑窗口 1280×720 布局；v1.1 未重新做小窗口实测 |
| `final-last-animation.json` / `ui-telemetry-raw.jsonl` | v1.0 的 C# tick 遥测样本；`ui-telemetry-raw.jsonl` 包含修复前 ResultCount 缺陷记录，用于性能历史对照 |
| `soak-30draws.csv` | v1.0 30 连抽内存/CPU 原始 CSV（约 2 分钟窗口，非长时测试） |
| `final-tests.txt` | v1.0 的 .NET 测试 68/68（v1.1 仍保留同一套 .NET 68 测试） |
| `phase1-first-launch.png` / `phase2-core-benchmark.txt` | Phase 1 模板空壳留档、Phase 2 Core 无依赖微基准原始输出 |
| `brand-icon-master.png` / `brand-icon-preview.png` | 自绘 1024 母版与预览（深色玻璃底、瓷白浮雕 7、黄铜刻度） |

说明：v1.1 的真实浏览器帧节奏来自 CDP + `requestAnimationFrame` 实测，原始数据在 `liquid-glass-v11-perf-production.txt`；C# `AnimationReport` 记录的是 `CompositionTarget.Rendering` tick，不能与浏览器绘制帧率或 GPU 时间混用。完整判断、四档折衷、验收步骤与已知限制见 [LIQUID_GLASS_IMPLEMENTATION.md](../LIQUID_GLASS_IMPLEMENTATION.md) 与 [KNOWN_ISSUES.md](../KNOWN_ISSUES.md)。
