# RandomDraw 维护指南

适用版本：**v1.1.0 Liquid Glass Edition**。面向之后继续维护这个仓库的开发者/助手。当前架构与取舍见 [docs/LIQUID_GLASS_IMPLEMENTATION.md](docs/LIQUID_GLASS_IMPLEMENTATION.md)，工具链细节见 [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md)。

## 仓库与发布

- GitHub：<https://github.com/ksirf5621/RandomDraw>，默认分支 `main`，公开仓库。
- 当前 Release：`v1.1.0`，安装包与公钥证书是 Release 附件（不在 Git 历史里）。
- `.gitignore` 排除 `artifacts/`、`**/node_modules/`、`**/bin/`、`**/obj/`、`*.pfx`、`*.cer`、`*.msix`。**不要提交/上传 `devcert.pfx` 或任何签名私钥。**
- `src/RandomDraw.App/GlassAssets/` 是 Vite 的生产输出，刻意随 Git 提交，保证只拿源码也能离线打包；修改前端后必须重新 `npm run build` 并一起提交。

## 先知道这些不可回归项

1. **随机结果在动画开始前已经确定**：`RandomDraw.Core` 不依赖 UI/动画。不要改由 React/JS 生成随机数或决定结果；C# `MainViewModel` + `DrawAnimator` 仍是权威，JS 只显示和发送 action。
2. **实际使用库**：v1.1 的面板/按钮/模态是真实 `liquid-glass-react@1.1.1` 节点；不要把玻璃退回成普通 CSS/Acrylic 仿制。`GlassHostPage` 是 WebView2 宿主与 bridge。
3. **WinUI 3 WebView2 不支持透明叠加**：v1.1 采用全窗口不透明 WebView2；Win2D 字盘仍编译并参与 68 项 .NET 测试，但不在 v1.1 可见界面里。不要在没有重新验证的情况下宣称恢复透明/可见 Win2D 字盘。
4. **WebView2 初始化**：必须用显式的 `CoreWebView2Environment.CreateWithOptionsAsync(null, userDataFolder, options)` + `EnsureCoreWebView2Async(environment)`；无参调用在本机投影上 native crash。不要删 `force-renderer-accessibility`（HTML 控件的 UIA 依赖它）。
5. **`PublishTrimmed` 保持 `false`**：v1.0 Win2D `CanvasControl` 在裁剪后启动崩溃；v1.1 的 csproj 仍保留该设置。
6. **持久化数据和包身份**：`RandomDraw.Desktop` / `CN=RandomDrawDev`。`LocalState` 下 `history.json`、`settings.json`、`telemetry/` 与 WebView2 用户目录都在这里。保持 Package Identity 才能升级；换 Publisher/Name 会被视为另一个应用，读不到旧数据。同版本不同内容不能原地更新（`0x80073CFB`），必须先移除再装，而那会清掉 LocalState。
7. **性能表述要区分指标**：`AnimationReport` 是 C# `CompositionTarget.Rendering` tick，不是 WebView 绘制帧或 GPU 时间。当前真实 WebView rAF 的实测基线、失败实验与四档取舍见实现文档第 4 节；v1.1 已知限制见 [docs/KNOWN_ISSUES.md](docs/KNOWN_ISSUES.md)。不要重写成“已稳定 60fps”。

## 版本号在哪里改

发版时同步下列位置（当前为 1.1.0）：

- `src/RandomDraw.App/Package.appxmanifest` 的 `<Identity ... Version="1.1.0.0" />`（MSIX 版本，四段）。
- `src/RandomDraw.Glass/package.json` 的 `"version": "1.1.0"`，然后在该目录运行 `npm install --package-lock-only --ignore-scripts`（或 `npm version 1.2.0 --no-git-tag-version`）更新 `package-lock.json`。
- `README.md` 顶部版本/安装包哈希/Release 链接；`docs/CHANGELOG.md` 新条目；相关实现/性能/已知问题/进度文档。
- 生成的新 MSIX 文件名用 `artifacts/RandomDraw_<MSIX版本>_x64.msix`，并同步 README、实现文档和本仓库 Release 附件。

## 日常改动与验证

环境：Windows 11 x64、.NET SDK **10.0.405**、WinApp CLI **0.9.0**、Node **26.13.1**/npm 11.20.0、WebView2 Runtime。首次工具链验证见 [docs/PHASE0_ENVIRONMENT_REPORT.md](docs/PHASE0_ENVIRONMENT_REPORT.md)。

```powershell
# 前端：修改 src\RandomDraw.Glass\src\* 之后必须重新生成 GlassAssets
cd src\RandomDraw.Glass
npm install          # 仅首次或锁文件更新
npm test             # 当前 5/5
npm run build        # 输出到 ..\RandomDraw.App\GlassAssets

cd ..\..
dotnet test tests\RandomDraw.Tests\RandomDraw.Tests.csproj -c Release --nologo -v:minimal   # 当前 68/68
dotnet build RandomDraw.sln -c Release -p:Platform=x64
```

- 前端核心文件：`src/RandomDraw.Glass/src/{App,Rail,Stage,Dialogs,glass,bridge}.jsx|js`、`index.css`；宿主/桥接：`src/RandomDraw.App/GlassHostPage.xaml(.cs)`；随机/业务权威：`src/RandomDraw.Core/`、`src/RandomDraw.App/ViewModels/MainViewModel.cs`、`src/RandomDraw.App/Animations/DrawAnimator.cs`。
- 不要直接编辑 `GlassAssets/` 的哈希文件，它们由 Vite 生成。可以用 `npm run dev` + 临时 LocalState flag 快测，但**最终打包前要清理开发 flags、重新 build，并检查加载的是打包资源而不是 dev server**。
- UI 自动化：`winapp ui inspect --interactive` 只见到 WebView2 顶层容器；应使用 `winapp ui search "<文本>" -a <pid> --json` 查找 HTML 控件，再用 `winapp ui click --at x,y -a <pid> --json`（跨进程 WebView 的 `invoke` 可能报 `stale_element`）。旧 WinUI 页面仍可直接 `invoke`。
- 每次 UI/动效改动按任务书要求做视觉/交互审查；更新证据和文档。`docs/evidence/README.md` 是证据索引，最终截图来自最终签名包，不要把开发截图/中间失败状态混入“最终”。

## 签名与打包

当前安装包是**本地开发证书**（`CN=RandomDrawDev`，自签，到期 2027-12-26，指纹 `FDD19D5B1BEA7827BC994872724D03DC6BEFFA3E`）。仅用于本机/本地测试；公开分发前应替换为受信任的代码签名证书，且证书 Subject 与清单 `Publisher` 必须匹配。已有本地 `artifacts/devcert.pfx`（密码见 `docs/DEVELOPMENT.md`）不随 Git 或 Release 发布；需要时可按 `docs/DEVELOPMENT.md` 用 `winapp cert generate` 重建**新**开发证书。

```powershell
# 1) 测试并生成签名 MSIX（输出文件名随版本改）
winapp package .\src\RandomDraw.App\RandomDraw.App.csproj -c Release --arch x64 `
  --cert .\artifacts\devcert.pfx --cert-password randomdraw-dev `
  --output .\artifacts\RandomDraw_1.1.0.0_x64.msix

# 2) 本机核验与安装验收（会先移除已装包，清掉 LocalState；只在测试环境这样做）
Get-FileHash .\artifacts\RandomDraw_1.1.0.0_x64.msix -Algorithm SHA256
Get-AuthenticodeSignature .\artifacts\RandomDraw_1.1.0.0_x64.msix
Stop-Process -Name RandomDraw.App -ErrorAction SilentlyContinue
Remove-AppxPackage RandomDraw.Desktop -ErrorAction SilentlyContinue
Add-AppxPackage -Path .\artifacts\RandomDraw_1.1.0.0_x64.msix
Start-Process explorer.exe -ArgumentList 'shell:AppsFolder\RandomDraw.Desktop_3zq4vsfmbcxh4!App'
```

验收通过标准（至少）：干净安装进入 Idle 且主按钮可读；抽取后揭晓一次；优雅关闭并重启后历史仍在；`.NET` 68 与前端 5 测试通过。最终包默认只做了上述安装冒烟，其余交互在开发/生产 bundle 上验证；每次改动后按影响面补充验证。

## 发布 checklist（GitHub）

```powershell
# 1) 提交代码与文档（确认工作树里没有遗留的临时文件/私钥）
git status --short
git add -A
git commit -m "fix: ..."   # 或 feat/docs/release
git push origin main

# 2) 写相应 Release notes（示例用 docs/releases/v1.1.0.md），给版本打 tag 并推送
git tag -a v1.1.0 -m "RandomDraw v1.1.0 Liquid Glass Edition"
git push origin v1.1.0

# 3) 生成校验文件（MSIX + 公钥证书；绝对不要上传 devcert.pfx）
Get-FileHash .\artifacts\RandomDraw_1.1.0.0_x64.msix, .\artifacts\devcert.cer -Algorithm SHA256 |
  ForEach-Object { "{0}  {1}" -f $_.Hash, (Split-Path $_.Path -Leaf) } |
  Set-Content -LiteralPath .\artifacts\SHA256SUMS.txt -Encoding ASCII

gh release create v1.1.0 .\artifacts\RandomDraw_1.1.0.0_x64.msix .\artifacts\devcert.cer .\artifacts\SHA256SUMS.txt `
  --repo ksirf5621/RandomDraw --title "RandomDraw v1.1.0 · Liquid Glass Edition" `
  --notes-file .\docs\releases\v1.1.0.md
```

- Release 附件至少包含：MSIX、公钥证书 `devcert.cer`、`SHA256SUMS.txt`。源代码 zip 由 GitHub 自动生成。
- 发布后检查：`gh release view <tag> --repo ksirf5621/RandomDraw --json url,isDraft,isPrerelease,assets`；点开 README/实现文档的下载链接确认可用。
- 当前仓库没有配置 GitHub Actions CI。后续可加 Windows CI 跑前端构建/测试与 .NET 测试，但首次配置后要确认 Actions 实际通过再写“CI 绿”。
- 当前仓库尚未选择项目级 LICENSE（第三方依赖各有自己的许可；`liquid-glass-react` 为 MIT）。公开维护时请先决定许可证，补 LICENSE/第三方声明后再发布；不要直接将用户机器私有文件或签名私钥纳入仓库。
