# RandomDraw · Tasks

> 最后更新：2026-12-26（UTC+8）  
> 当前阶段：**Phase 2 随机核心完成，进入 Phase 3–4 设计研究与基础 UI。**

## 阶段总览

| 阶段 | 状态 | 证据 / 说明 |
| --- | --- | --- |
| Phase 0 环境检查 | ✅ 完成 | `PHASE0_ENVIRONMENT_REPORT.md` |
| E1 工具链补齐 | ✅ 完成 | .NET SDK 10.0.405、WinApp CLI 0.9.0、Windows App SDK 2.7.2；用户确认后开启开发者模式 |
| Phase 1 项目初始化 | ✅ 完成 | 解决方案、三工程、固定依赖、Release 构建、真实启动截图与基线测试 |
| Phase 2 随机核心 | ✅ 完成 | CryptoRandomSource、Fisher–Yates 会话、29 个测试通过、Core 微基准与证据 |
| Phase 3 基础 UI | 🔄 进行中 | 先设计研究与渲染可行性验证，再实现主界面、数字方块、操作与设置入口；设计审查 |
| Phase 4 设计系统与材质 | ⏳ 待开始 | DESIGN_SYSTEM.md、玻璃层与状态规范；设计审查 |
| Phase 5 3D 与动画 | ⏳ 待开始 | 投影、抬升/翻转、揭晓、暂停/继续/中断 |
| Phase 6 性能与适配 | ⏳ 待开始 | 四档画质、检测、分配与帧时间、低配实测 |
| Phase 7 验收与发布 | ⏳ 待开始 | 验收、长稳、Release、MSIX、说明、已知问题 |

## E1 · 已完成

- [x] 用户确认最小安装方案（m00157）。
- [x] 下载并校验 .NET SDK 10.0.405 官方安装器（SHA-256 匹配），静默安装 exit 0。
- [x] WinApp CLI 0.9.0 官方 MSIX 下载、哈希校验、Add-AppxPackage 安装成功。
- [x] 项目级 `NuGet.config` 恢复 nuget.org；未改全局源。
- [x] 经用户确认（UAC）开启开发者模式两开关，非提权回读为 1。
- [x] 记录真实版本、磁盘代价、首次模板安装失败（无 NuGet 源）与修正。

## Phase 1 · 已完成

- [x] 建立 `RandomDraw.sln`、`src/RandomDraw.App`、`src/RandomDraw.Core`、`tests/RandomDraw.Tests`；结构已为后续目录留空间。
- [x] 固定 .NET SDK 10.0.405 / Windows App SDK 2.7.2 / BuildTools 10.0.28000.3231 / WinApp CLI 0.9.0。
- [x] `dotnet build src\RandomDraw.App\RandomDraw.App.csproj -c Release -p:Platform=x64` 成功；另有整解决方案 Release x64 构建成功。
- [x] 基线 xUnit 测试通过；解决受限令牌下 testhost 父进程监视失败（仅关闭该监视）。
- [x] `winapp run . -c Release --arch x64 --detach --devtools off` 真实启动成功，进程响应；保存截图 `docs/evidence/phase1-first-launch.png`。
- [x] 记录实际 DPI 读数与冲突；待应用内遥测再次确认（Win32 有效 96 DPI；DxDiag 旧读 144）。
- [x] 本地 Git 版本管理；根 `.gitignore` 排除 bin/obj/签名与构建产物。
- [x] 更新 PROJECT_CONTEXT / TASKS / CHANGELOG。

## Phase 2 · 随机核心（已完成）

- [x] 模型与接口：`DrawRequest`（含 Mode）、`DrawResult`、`DrawValidationError`、`IRandomSource`、`CryptoRandomSource`（`RandomNumberGenerator.GetInt32`）。
- [x] 校验：反向范围、范围超过 1,000,000、Int32 溢出、数量 ≤ 0 / > 10,000、不重复时数量 > 范围大小、未定义模式、剩余不足；异常带结构化错误码；空集合/越界源有守护。
- [x] 默认范围 1–44、默认 1 个；`RandomDrawSession` 线程安全、与 UI/动画解耦；结果先确定。
- [x] 不重复：升序池 + 原地 Fisher–Yates，游标跨请求延续；换范围重开一轮、换数量保持、Reset 重开；`AllowDuplicates` 独立抽样且清除不重复池。内存最多约 4 MB。
- [x] 单元测试：`DrawRulesTests`、`RandomDrawSessionTests`、`SequenceRandomSource`、`StatisticalDistributionTests`；29/29 通过（Release，约 855 ms）。
- [x] 加 `tests/RandomDraw.Benchmarks` 控制台并纳入解决方案；整解决方案 Release x64 重构建成功（0 错误，2 条已知的第三方 IL2104 裁剪警告）；运行结果保存 `docs/evidence/phase2-core-benchmark.txt`；随后 29/29 测试通过。
- [x] 更新 PROJECT_CONTEXT / TASKS / CHANGELOG。已知：统计检验只是冒烟；微基准只是单次均值，非 UI FPS/目标机结论。

## Phase 3/4/5 · 待细化

- [ ] 读取指定 Skill 实际规则并执行设计研究（`ui-ux-pro-max` 设计系统检索、`impeccable context`），确定视觉方向与设计 token。
- [ ] 技术验证：Win2D 版本/依赖、统一 Canvas 渲染路径、3D 表现与低配降级；在实现全套 3D 前先跑通最小原型。
- [ ] 主布局、数字方块统一渲染、控制区、设置与历史面板。
- [ ] 可访问的按钮五态、键盘操作、数字输入校验提示、结果播报。
- [ ] Win2D/Composition 渲染路线和关键性能验证后再规模化。
- [ ] 3D 方块视觉：正面数字、厚度、阴影、透视、选中与未选中；抬升/翻转。
- [ ] 动效状态机：先定结果→动画→揭晓；暂停/继续/中断不改变结果；降低动态效果。
- [ ] 每个主要 UI 阶段执行设计审查并记录问题、文件、方案、结果与遗留。

## Phase 6/7 · 待细化

- [ ] 四档画质与性能检测（CPU/GPU/内存/分辨率/DPI/图形支持）；可手动覆盖。
- [ ] 渲染循环与每帧分配检查、自适应降级（仅非核心特效）。
- [ ] 实测 FPS/帧时间/内存/长稳，目标与实测分表。
- [ ] 全功能验证、视觉审查、安装包、用户说明、已知问题。

## 已记录的风险 / 已知问题

- 物理机为 AMD A8-7650K / Radeon R7，不是 Intel HD 530 基线；不外推性能结论。
- WinApp CLI 0.9.0 为公开预览；MSIX 开发签名仅本地测试用途。
- testhost 17.14.1 在本环境需 `.csproj` 中的父进程监视开关；其余测试链路已验证。
- 模板清单有 `systemAIModels` 与占位品牌资产待清理。
- Win2D 依赖、GPU 帧时间、150% DPI、长稳、安装包待实测。
