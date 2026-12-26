# Evidence index

最终交付保留下列可复核证据。早期阶段截图/调试日志已清理；保留的 `phase*` 文件是过程里程碑。最终安装版以 `release-final-*` 下的截图为准。

| 文件 | 来源 / 证明内容 |
| --- | --- |
| `release-final-idle.png` | 最终签名 MSIX（1.0.0.0，16:45:41 构建）Explorer 启动后的默认 Idle：1–44、数量 1、不重复、Auto；品牌图标已生效 |
| `release-final-result.png` | 同一版最终包的抽取揭晓：`Ctrl+Enter` 从默认状态抽取，数字 13 瓷白抬起并带铜刻度，结果区显示 13，随后可再次抽取 |
| `release-final-settings.png` | 最终包设置对话框：Auto/Ultra/High/Balanced/Lite、硬件摘要、减少动效、完成/取消 |
| `release-final-history.png` / `release-history-empty-final.png` | 最终包的已填充历史与空历史状态；已知初始焦点在已填充历史时落到「清空记录」，见 KNOWN_ISSUES |
| `release-compact-1280x720.png` | 1280×720 紧凑布局截图（最终图标引入后的签名 Release；布局代码未再变动）；窗口在 96 DPI 下移至此尺寸后所有区域完整可用 |
| `brand-icon-preview.png` / `brand-icon-master.png` | 自绘 1024 母版及预览：深色玻璃底、瓷白浮雕“7”、黄铜刻度；由 `tools/generate_brand_assets.py` 生成 |
| `soak-30draws.csv` | 签名 Release 的 30 连抽稳定性循环原始 CSV：WorkingSetMB、PrivateMB、CPU、Handles、Threads；对应历史记录 31 条（含初始 1 次） |
| `ui-telemetry-raw.jsonl` | 清理历史前备份的 12 条 `animation-history.jsonl` 原始遥测（较早验证构建）：包含 Balanced/High/Lite/Ultra、暂停/跳过/减少动效与一条修复前 `ResultCount=2` 的缺陷记录；逐次数值用于 `PERFORMANCE.md` §3，非最终包全量回归 |
| `final-last-animation.json` | 最终签名包（16:45:41 构建）最后一轮冒烟的 `last-animation.json`：Balanced→Balanced、84 帧、平均 17.666 ms、P95 31.570 ms、最大 32.696 ms |
| `final-tests.txt` | 最终测试套件运行：`失败: 0，通过: 68，已跳过: 0，总计: 68`（约 962 ms）。测试覆盖 Core 与 Rendering；App 的 XAML/焦点交互不在 xUnit 自动化覆盖内，另行以 UIA 实测 |
| `phase2-core-benchmark.txt` | 无依赖控制台微基准原始输出（.NET 10.0.16、4 逻辑 CPU）；仅 Core 算法成本，不是 UI 帧率 |
| `phase1-first-launch.png` | Phase 1 模板空壳首次启动的历史记录 |
| `phase3-win2d-spike-debug.png` / `phase3-win2d-spike-release.png` | Win2D 11×4 方块 spike 在 Debug 与未裁剪 Release 的启动证据；促成后续 `PublishTrimmed=false` 决策 |

运行时的真实用户数据不在仓库内；最终安装版的数据位于 `%LOCALAPPDATA%\Packages\RandomDraw.Desktop_3zq4vsfmbcxh4\LocalState`。原始成功/失败数据、每档遥测和试验说明见 [PERFORMANCE.md](../PERFORMANCE.md) 与 [PROJECT_CONTEXT.md](../PROJECT_CONTEXT.md)。
