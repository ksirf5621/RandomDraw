# RandomDraw · Changelog

本项目变更记录。日期使用本地日期（UTC+8）。只记录已经发生并验证的事。

## [0.2.0] - 2026-12-26

### Phase 2 · 可验证的随机核心

- 新增 `RandomDraw.Core` 模型与算法：`DrawRequest` / `DrawResult` / `DrawErrorCode` / `DrawValidationError`、`IRandomSource`、`CryptoRandomSource`（`RandomNumberGenerator.GetInt32`）、`DrawRules`、`DrawValidationException`、线程安全 `RandomDrawSession`。
- 范围两端包含，最多 1,000,000 个值；抽取数量 1..10,000；不重复模式不能超过范围大小；允许重复可跨范围大小；所有失败请求在消耗随机数或已抽值之前拒绝。
- 不重复模式用升序池 + 原地 Fisher–Yates；游标跨多次抽取延续，直到 Reset 或改变范围；允许重复模式每个值独立抽取并清除旧池。构造函数可注入随机源，无 UI/动画依赖。
- 修订并扩充单元测试：边界/错误码、默认值、顺序与随机映射、跨轮不重复、Reset/换范围/换数量/切模式、百万范围、Int32 极值、坏随机源、并发单抽、卡方分布冒烟。Release 共 **29/29 通过**，耗时约 855 ms。首次运行发现 1 个新测试期望错误，修正测试后通过；核心逻辑未因此改动。
- 新增 `tests/RandomDraw.Benchmarks`（无额外 NuGet 依赖）并加入 `RandomDraw.sln`；Core Release 微基准实测：默认轮单抽 0.925 µs/次、106.2 B/次；整轮 44 值 0.364 µs/值、10.0 B/值；1..1,000,000 抽 10（每次新池）3.73 ms/轮、约 4.0 MB/轮；允许重复单抽 0.560 µs/次；允许重复 10,000 值 0.380 µs/值。原始输出 `docs/evidence/phase2-core-benchmark.txt`。仅是 Core 单次运行均值，不代表 UI FPS 或目标 Intel 设备。
- 整解决方案 Release x64 重构建成功（0 错误；App 裁剪阶段有 2 条来自 `Microsoft.Windows.SDK.NET.dll` 与 `WinRT.Runtime.dll` 的已知 IL2104 警告），之后再次运行测试 29/29 通过（720 ms）。
- 更新 `PROJECT_CONTEXT.md`、`TASKS.md`、`CHANGELOG.md` 与证据索引。未引入新的渲染依赖，未开始 UI 实现。

## [0.1.0] - 2026-12-26

### Phase 1 · 工程初始化与首次真实启动

- 新增 .NET SDK 10.0.405（MSBuild 18.9.25 / .NET 10.0.16）与 WinApp CLI 0.9.0（官方 MSIX，哈希匹配）。`winget install` 超时未完成，改用官方直链并记录 SHA-256；未安装 VS Code 或 Visual Studio。
- 新增项目级 `NuGet.config`（仅 nuget.org，`<clear/>`）；修正首次模板安装失败（全局 NuGet 源为空）。
- 经用户确认的最小方案启用 Windows 开发者模式（`AppModelUnlock` 两开关，经 UAC 与回读确认），用于应用注册/启动。
- 用官方 `winui` 模板生成 `src/RandomDraw.App`，固定 Windows App SDK 2.7.2 / BuildTools / WinApp；创建 `RandomDraw.Core`、xUnit 测试工程和 `RandomDraw.sln`。
- Release x64 App 构建与整解决方案构建成功；首次构建有 2 条来自 Windows SDK/WinRT 的 IL2104 裁剪警告，后续增量/解决方案构建 0 警告 0 错误。
- 基线 xUnit 测试 1/1 通过。testhost 17.14.1 在受限子令牌下打开父进程报 `Win32Exception (5)`；在测试工程设 `_MSTestEnableParentProcessQuery=false`，只关闭父进程退出监视后测试可复现通过。
- `winapp run . -c Release --arch x64 --detach --devtools off` 真实启动成功（AUMID `625F5A81-9E3B-45BA-AE01-B315FA222A8F_1z32rh13vfry6`，首启 PID 12172，响应）。证据 `docs/evidence/phase1-first-launch.png`（1426×746，深色空白页为模板状态）。
- 新增根 `.gitignore`、本地 Git 仓库；更新 PROJECT_CONTEXT / TASKS / CHANGELOG 与证据索引。
- 解决并记录：无 SDK → 安装；无 NuGet 源 → 项目级配置；无开发者模式 → 经确认后开启；testhost 访问拒绝 → 关闭父进程监视。
- 未做：应用 UI/随机功能、Win2D 依赖、性能、安装包。首次窗口仅模板空页。

## [0.0.0] - 2026-12-26

### Phase 0 · 环境检查

- 新增 `PHASE0_ENVIRONMENT_REPORT.md`：记录 Windows 11 主机、AMD A8-7650K / Radeon R7 GPU、8 GB 内存、1920×1080 显示与图形驱动能力。
- 确认当时缺少 .NET SDK、Visual Studio/MSBuild、独立 Windows SDK 与 WinUI 模板，不能直接构建；Windows App Runtime 2.7.2 已存在但不能替代 SDK。
- 核实候选最小工具链：.NET SDK 10.0.405（LTS）+ WinApp CLI 0.9.0（公开预览）+ 开发者模式；不安装 VS Code 或完整 Visual Studio。
- 确认 DSH 可按需加载四个指定设计 Skill，并已实际加载；设计系统搜索与正式设计审查留待 UI 阶段。
- 新增 `PROJECT_CONTEXT.md`、`TASKS.md`、本变更记录。
- Phase 1 等待用户确认工具安装与开发者模式。
