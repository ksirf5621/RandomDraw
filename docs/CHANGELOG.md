# RandomDraw · Changelog

本项目变更记录。日期使用本地日期（UTC+8）。只记录已经发生并验证的事。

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
