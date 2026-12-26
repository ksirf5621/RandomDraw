# RandomDraw 性能与稳定性报告

> 结论先行：这台机器上，四档切换、动画与 30 连抽均实测可用；**60 目标档的 UI 线程帧节拍平均约 57–59 fps，没有达到严格 60 fps**；**没有在指定的 Intel HD Graphics 530 / UHD Graphics 630 上测试**，不能把这里的数字外推到目标核显。全部数字来自本机实际安装版或 Release Core 基准，见证据链接。

> **v1.1.0 增补（2026-12-26 晚）**：本文以下数字是 **v1.0 Win2D 路径的 C# tick 基线**，不是 v1.1 的 WebView2 真实帧率。v1.1 的实测：Idle WebView rAF ≈59.9 fps；最终生产 bundle 默认 Auto→Balanced 动画真实 rAF **avg 21.77 ms≈46 fps（70 帧/1502.3 ms，P95 33.6 ms，max 200.2 ms）**；C# tick avg 18.74 ms（82 ticks/1499.7 ms，P95 31.14，max 34.0），未触发降档；此前未优化生产基线约 7 fps。测量文件 `evidence/liquid-glass-v11-perf-production.txt`，完整方法/四档折衷/未验证项见 [LIQUID_GLASS_IMPLEMENTATION.md](LIQUID_GLASS_IMPLEMENTATION.md) 第 4 节。v1.1 测得未达到 60 fps，High/Ultra 完整实时滤镜的最终性能未测。

## 1. 测试对象与环境

| 项目 | 值 |
| --- | --- |
| 验证机器 | Windows 11 专业版 10.0.26200，x64，系统语言中文 |
| CPU | AMD A8-7650K Radeon R7，10 Compute Cores 4C+6G；WMI 报告 2 物理核 / 4 逻辑处理器 |
| 内存 | 2 × 4 GB DDR3-1333（总物理 7,477,772,288 字节） |
| 显卡 | AMD Radeon(TM) R7 Graphics（驱动 27.20.12029.1000，2020-09-09）；另有远程/虚拟显示适配器，不是性能测试目标 |
| 显示 | 1920×1080，59 Hz，有效 DPI 96（1.0×）；主窗口 1440×900（测试窗口大小） |
| 系统运行时 | .NET 10.0.16（SDK 10.0.405）；Windows App SDK 2.7.2；Win2D 1.4.0；WinApp CLI 0.9.0 |
| 安装包 | 签名的 `RandomDraw.Desktop_1.0.0.0_x64`，已安装（Developer 签名，Medium Integrity） |
| 测量方式 | `DrawAnimator` 统计 `CompositionTarget.Rendering` 回调之间的 UI 线程节拍；报告中平均值/P95/最大值均为此节拍；见 `docs/KNOWN_ISSUES.md` |

这不是 HD 530 / UHD 630 机器；CPU 与 GPU 都不符合任务书指定的保守 Intel 基线。因此本报告只可视为“较老 AMD 核显设备上的参考数据”。

## 2. 质量档位画像

来自 `QualityProfiles`（`src/RandomDraw.App/Models/QualityProfile.cs`）。`FpsCap` 是目标节拍上限，不是自动达成的帧率。

| 档位 | 目标上限 | 玻璃材质 | 阴影层数 / 相对强度 | 扫光 / 光尘 | 说明 |
| --- | --- | --- | --- | --- | --- |
| 轻量 Lite | 30 fps | 静态深色渐变，无实时模糊 | 2 层 / 0.72 | 无 / 无 | 保留抬升、翻面、瓷面与铜刻度 |
| 均衡 Balanced | 60 fps | 静态多层半透明渐变，无实时模糊 | 3 层 / 0.90 | 无 / 无 | 当前机器的自动推荐 |
| 高画质 High | 60 fps | WinUI AcrylicBrush 实时模糊 | 4 层 / 1.00 | 有 / 无 | 封面高光切层 |
| 极致 Ultra | 60 fps | WinUI AcrylicBrush 实时模糊 | 5 层 / 1.12 | 有 / 有（12 个光尘） | 最完整材质，仍需以实测为准 |

自动推荐（`Recommend(HardwareInfo)`）：<4 逻辑核或内存 <7 GB（十进制）→ Lite；≥8 核且内存 ≥15 GB 且有可识别独显 → Ultra；≥8 核且 ≥15 GB → High；其余 → Balanced。该机器 4 核、约 7.48 GB、AMD 集成显卡 → Balanced。用户可手动选择 Ultra / High / Balanced / Lite，保存到 `settings.json`，下一次打开仍生效。真实慢帧自动降档只在 Rolling 且仍有档位可降时降一档，最多两次，并记录 `WasAdaptivelyReduced`；**本次实测未触发**，仅模拟和代码级存在。

## 3. UI 实测：逐档与交互节拍

除另行说明外，每次为范围 1–44（或括号内标注的范围）、不重复、抽取完成后读取 `LocalState\telemetry\last-animation.json`。所有档位测试都使用已安装签名 Release 包与 1440×900 窗口。

| 档位 / 场景 | 结果数 / 目标 | 时间线 ms | 活跃 ms | 渲染回调帧 | 平均间隔 ms | P95 ms | 最大 ms | 备注 |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| Balanced 单抽（首次安装包） | 1 / 60 | 1470 | 1475.74 | 86 | 17.32 | 18.11 | 32.85 | 首抽不重复 |
| Balanced 单抽（另一次，切档后） | 1 / 60 | 1470 | 1485.5 | 88 | 17.07 | 17.06 | 33.97 | 从设置选择 Balanced |
| High 单抽 | 1 / 60 | 1470 | 1485.6 | 88 | 17.03 | 16.83 | 32.38 | 实时 Acrylic + 高光 |
| Lite 单抽 | 1 / 30 | 1470 | 1471.7 | 44 | 34.53 | 48.70 | 49.63 | 约 29 fps 节拍，符合 30 上限 |
| Ultra 单抽 | 1 / 60 | 1470 | 1479.25 | 86 | 17.48 | 23.34 | 44.82 | 实时 Acrylic + 光尘 |
| Ultra 三连抽（11–20，3 个） | 3 / 60 | 1526 | 1530.31 | 91 | 16.90 | 17.14 | 31.03 | 两条结果时长为多值时间线 |
| Ultra 暂停后继续（11–20，3 个） | 3 / 60 | 1526 | 1531.24 | 87 | 17.81 | 19.51 | 54.56 | `WasPaused=true` |
| Ultra 直接揭晓（11–20，3 个） | 3 / 60 | 1526 | 1092.96 | 62 | 18.19 | 31.89 | 59.70 | `WasSkipped=true`；实际显示早于时间线终点 |
| Ultra Esc 跳过（11–20，3 个） | 3 / 60 | 1526 | 615.72 | 36 | 17.48 | 27.87 | 31.65 | `WasSkipped=true` |
| Auto → Balanced（30 连抽汇总） | 每次 1 / 60 | 1470 | 平均 1477.51 | 平均 85.68（70–88） | 平均 17.56 | 平均 20.87 | 平均 33.31 | 31 条记录（含测试前 1 次），见 §4 |
| Ultra 减少动效 / 直接终态 | 1 / Auto | 0 | 0 | 1 | — | — | — | 不播放扫光/翻面，直接显示固定结果；不用于 FPS 统计 |

说明：

- “平均间隔”与 FPS 的换算：`1000 / AverageFrameMs`。60 目标档约 56.9–59.2 fps；Lite 约 29.0 fps。`AverageFrameMs` 是两次 `CompositionTarget.Rendering` 之间的平均间隔，不是 GPU 执行时间或最终呈现延迟；不能证明每一帧都在 16.67 ms 内呈现。`MaxFrameMs` 出现过 30–60 ms 的单次尖峰（拖动/命令/UIA 自动化会叠加影响）。
- 表中“首次切档 Ultra 单抽”的结果为 12；其余结果 13、10、3、37 等是不同轮次，仅用于遥测对照，不构成统计抽样结论。
- 三连抽 Ultra 的 `ResultCount=3` 验证了重复值修复：修复前把选中格数（2）误写入结果数，重复值结果出现 6 个数字时曾记录 `ResultCount=2`。修复后 `ResultCount=6`（位置：`MainPage.xaml.cs` 的 `StartDraw` 只计算一次结果计数并传给 `DrawAnimator.Begin`），再次实测 `1–2`、`6 个`、允许重复结果时为 6。
- 设置切档只影响玻璃、阴影层、光效和帧上限；随机与布局逻辑保持相同。四档截图（`docs/evidence/release-compact-1280x720.png` 等）与记录用于人工复核；最终包重装后只进行了冒烟抽取得 13（见 §5）。
- 已知 UX 债：有记录时历史对话框初始焦点落在「清空记录」；对话框底部按钮仍为 32px 高；标题栏图标与全部素材已在最终包修复，证据见 `docs/evidence/release-final-idle.png`。

本报告的逐次读数可在 [`evidence/ui-telemetry-raw.jsonl`](evidence/ui-telemetry-raw.jsonl) 中复核。该 JSONL 是从 `%LOCALAPPDATA%\\Packages\\RandomDraw.Desktop_3zq4vsfmbcxh4\\LocalState\\telemetry\\animation-history.jsonl` 在清理历史前备份得到的 12 条原始记录（较早的验证构建；其中允许重复首次记录仍保留修复前的 `ResultCount=2`，用于说明缺陷，不计入性能结论）。最终包最后一轮冒烟记录见 [`evidence/final-last-animation.json`](evidence/final-last-animation.json)。索引说明见 `docs/evidence/README.md`。

## 4. 连续 30 次与约 2 分钟稳定性

在 16:30 构建的签名安装包上（当时设置文件不存在 → Auto → Balanced），关闭“不重复抽取”，用 UIA 连续触发主按钮 30 次，每次等待约 2150 ms 后截取进程与遥测。原始 CSV：[`evidence/soak-30draws.csv`](evidence/soak-30draws.csv)。

| 指标 | 起点 → 结束（峰值） |
| --- | --- |
| 成功抽取 | 30 / 30；历史最终 31 条（含测试前 1 条），最新结果 16 |
| 进程响应 | 全部采样时 `Responding=True` |
| 工作集 | 146.5 → 150.7 MB（峰值 155.1 MB） |
| 私有内存 | 67.1 → 69.9 MB（峰值 74.9 MB） |
| CPU 时间 | 3.7 s → 23.0 s |
| 句柄 | 974 → 984 |
| 线程 | 26 → 30 |
| 遥测条数 | 31（全部 Balanced、target 60、skipped 0、adaptivelyReduced 0） |
| AverageFrameMs | 均值 17.564（最小 17.022，最大 21.501） |
| P95FrameMs | 均值 20.870（最大 33.382） |
| MaxFrameMs | 均值 33.306（最大 41.602） |
| ActiveMs / Frames | 均值 1477.514 ms / 85.68 帧（70–88） |

解释：工作集/私有内存在 GC 后有回落，没有持续单调增长；CPU 时间增长与 30 次持续动画一致。该测试只有约 2 分钟、不是长时间老化测试；未记录 GPU 时钟/电压/显存/呈现延迟；不能据此承诺数小时运行或目标核显上同样的内存行为。

同样的 2 分钟窗口内，UI 线程节拍均值降到 17.564 ms（约 56.9 fps），且尾部有 33–42 ms 的间隔。这说明 60 fps 是目标上限，不是所有机器/所有时刻的保证。

## 5. 最终包冒烟与修复验证

- 最终 MSIX（16:45:41，35,181,881 字节，SHA-256 `240E8EC1BF6EC1C656ABC3F91721D71C12E46D13FD1A7FF83EC503C0C7ECABD1`）完成 Remove/Add-AppxPackage 安装与 Explorer 启动（PID 352 / HWND 1181148）。
- 默认空闲界面用 `Ctrl+H` 打开空历史对话框：焦点落在「完成」；关闭后用 `Ctrl+Enter` 抽取得到 13；再打开/关闭设置；历史 1 条。该次最终包遥测：Balanced→Balanced，60 目标，84 帧，平均 17.666 ms，P95 31.570 ms，最大 32.696 ms，活跃 1474.28 ms。该轮没有重新跑全部档位节拍；逐档读数见表 §3，来自同一代码路径的先前安装构建。最终改动为历史焦点轮询的代码变动和文档，随后重新测试并重新打包。
- 最终 `dotnet test` 结果：68/68 通过，0 失败、0 跳过；输出保存于 [`evidence/final-tests.txt`](evidence/final-tests.txt)。测试覆盖 Core 29 个、Rendering 39 个。
- 四档手动切换与实测：Lite 30 上限、Balanced/High/Ultra 60 上限均曾实际切换并抽取；当前机器的自动推荐 Balanaced 已核对。
- 已复测 UI：默认/自定义范围与数量、不重复连续抽取与耗尽提示、允许重复（1–2 ×6 得 `[2,2,2,1,1,2]` 并重复面），暂停/继续（两张暂停 PNG SHA-256 一致），直接揭晓、Esc 跳过、`Ctrl+Enter`、`Ctrl+H`、`Ctrl+,`、复制单值、重置确认、设置完成/取消、历史清空/取消/确认、减少动效直接终态、1280×720 紧凑布局、标题栏新图标。

## 6. Core 微基准（不包含 UI）

运行：`dotnet run --project tests\RandomDraw.Benchmarks\RandomDraw.Benchmarks.csproj -c Release`（.NET 10.0.16，Windows 10.0.26200，4 逻辑 CPU）。原始输出 [`evidence/phase2-core-benchmark.txt`](evidence/phase2-core-benchmark.txt)。

| 场景 | 耗时 | 分配 |
| --- | ---: | ---: |
| 范围 1–44，不重复，单次抽 1 个（44 抽一轮含 Reset） | 0.925 µs/次 | 106.2 B/次 |
| 范围 1–44，不重复，一次抽完 44 个 | 0.364 µs/值 | 10.0 B/值 |
| 范围 1–1,000,000，不重复，抽 10 个（每轮新建池） | 373.248 µs/值（约 3.73 ms/轮） | 4,000,365 B/轮 |
| 允许重复，单次抽 1 个 | 0.560 µs/次 | 104.0 B/次 |
| 允许重复，一次抽 10,000 个 | 0.380 µs/值 | 4.0 B/值 |

这些是 Release Core 微基准，不是端到端 UI 延迟。它们只用于确认算法无阻塞式大分配、范围为百万时单轮几毫秒；未对 1,000,000 范围做 UI 级动画压力测试。

## 7. 未达目标 / 未验证项目

- **Intel HD 530 / UHD 630 未验证**：不能宣称兼容性；本机只有 AMD R7。建议在目标机重新跑同一脚本、四种档位与 30 次连续抽样，再决定是否调整自动推荐阈值。
- **严格 60 fps 未达成**：所有 60 档 UI 节拍样本均值约 17–17.6 ms，最坏尖峰 30–60 ms。若把 60 作为硬门槛，需要进一步降低阴影层数/XAML 覆盖层数、把标题栏/背景移出每帧重绘，或接入 GPU 计时工具（ETW/GPUView）定位；本次没有把 60 目标写成“已达标”。
- **DPI 125% / 150%、1366×768 及其他屏幕未实测**：只实测 1920×1080@96 DPI、1440×900 与 1280×720 两种窗口。
- **自动降档没触发**：代码触发条件为 1200 ms 活跃窗口、至少 20 个间隔、平均 >22.2 ms（60 档）或 >41.7 ms（30 档）；本机样本未持续超过阈值，后续需要在人为限帧/压力场景验证降档是否真的发生且不改变结果。
- **长时间运行未验证**：仅 2 分钟/30 连抽；没有数小时 soak、没有 GPU 占空比、显存、温度或功耗数据。
- **UI 最大输入未做压力测试**：范围 1,000,000、数量 10,000 只有 Core 测试；结果区按代码最多显示 60 个数值并提示其余已在历史中，未对 10,000 项历史一条的结果做 UI 截图和剪贴板实测。
- **没有独立 GPU 计时**：不能声称 GPU 上 60 fps，也不能用本报告的节拍数字代替 GPUView/ETW 数据。

## 8. 复现方式

1. 按 [DEVELOPMENT.md](DEVELOPMENT.md) 运行测试、构建、签名并安装；
2. 以 Explorer AUMID 启动（避免本机 loose `winapp run` 的 Low Integrity 问题）；
3. 开一次抽取，读取 `LocalAppData%\Packages\RandomDraw.Desktop_3zq4vsfmbcxh4\LocalState\telemetry\last-animation.json`；
4. 连续切换四档，重复第 3 步，记录 `AverageFrameMs`、`P95FrameMs`、`MaxFrameMs`、`RenderedFrames`、`ActiveMs`；
5. 30 连抽可按 [`evidence/soak-30draws.csv`](evidence/soak-30draws.csv) 的列结构重采样内存/CPU/句柄/线程。
