# RandomDraw 设计系统 · Meridian Case / 子午字盘

> 方向：夜间值守的交通仪表盘 × 活字印刷字盘。产品应当安静、精密、有空间感；数字是第一视觉，黄铜色只用来指示动作与命中。
>
> 实现权威：`src/RandomDraw.App/Themes/Design.xaml` 与 `src/RandomDraw.App/Rendering/TilePlateRenderer.cs`。本文记录可执行的规范与审查结果，与代码一起维护。

> **v1.1.0 Liquid Glass 增补（当前交付）**：本文是 v1.0 Meridian Case / Win2D 设计系统。v1.1 保留色板、字体与数字优先原则，改由 React CSS 实现，并用真实 `liquid-glass-react` 取代 Acrylic/静态渐变面板；四玻璃基础材质（stage/rail/button/thick）参数、四档倍率、减少动效、Lite/Balanced 动画中暂时撤滤镜的折衷及实际截图见 [LIQUID_GLASS_IMPLEMENTATION.md](LIQUID_GLASS_IMPLEMENTATION.md) 第 3 节；v1.1 样式权威为 `src/RandomDraw.Glass/src/index.css` 与 `glass.jsx`。

## 1. 设计原则

1. **数字即主体。** 字盘占据主要面积；范围、数量和模式收进右侧窄栏，不使用大卡片堆叠。
2. **单色系，单一暖强调。** 黑 / 灰 / 瓷白为骨架，只有黄铜色（Signal Brass）承担主操作、选中刻度与焦点强调。
3. **材质有层次，不靠模糊堆叠。** 背景大气层、半透明面板、内凹字盘、凸起方块、投影各司其职；只有高画质/极致才支付实时 Acrylic 的成本。
4. **动效有目的。** 每次运动都解释一个状态变化：扫光象征读取，翻面确认命中，抬升宣布结果，铜刻度“停靠”。没有无意义的持续漂浮。
5. **原生与可读性优先。** 使用 WinUI 3 控件与 Windows Composition / Win2D 合成，保留标准焦点与键盘交互；装饰不得盖住数字。

## 2. 颜色 token

| 角色 | Token | 值 |
| --- | --- | --- |
| 应用背景底 | `BrushAtmosphereBase` | 线性渐变 `#0D1012 → #090B0D → #0E1114` |
| 暖色大气光晕 | `BrushAtmosphereWarm` | `#C4AB84` 低透明度 radial，0 → 0.40 → 1 渐隐 |
| 钢色大气光晕 | `BrushAtmosphereSteel` | `#56697A` 低透明度 radial |
| 主文字 | `BrushTextPrimary` | `#ECEEF0` |
| 次文字 | `BrushTextSecondary` | `#BAC1C8` |
| 三文字 | `BrushTextTertiary` | `#8E979F` |
| 强调 / 黄铜 | `BrushAccent` | `#C4AB84` |
| 强调 hover / pressed | `BrushAccentHover` / `BrushAccentPressed` | `#D2BC97` / `#B29A74` |
| 错误 | `BrushError` | `#E08A78` |
| 控件边缘 | `BrushControlBorder` | `#6B7680` |
| 结果井背景 | `BrushResultWell` | `#B30C0F12` |
| 主按钮渐变 | `BrushPrimary` | `#D2BC97 → #C0A780`，文字 `#14161A` |
| 字盘静态面 | `BrushStageStatic` | `#E81E242A → #E60F1317` 半透明纵向渐变 |
| 右栏静态面 | `BrushRailStatic` | `#EA1D2227 → #E612161A` |
| 实时玻璃面 | `BrushStageRealtime` / `BrushRailRealtime` | `AcrylicBrush`，tint `#151A1F` / `#1A1F24`，TintOpacity 0.58 / 0.62，带 Fallback |
| 字盘外壳（渲染器） | 石墨玻璃 | body 约 `#171C21 → #0B0D0F`，1 px 高光边 |
| 方块 Idle 面 | 石墨 | `#3B434B → #242B31`，墨色 `#ECEEF0` |
| 方块 Selected 面 | 瓷白 | `#F5F2EB → #DBD7CE`，墨色 `#17191B` |
| 方块 Spent 面 | 灰瓷 | `#97948B → #76736A`，墨色 `#2E2E2B` |
| 扫描线 / 命中刻度 | 黄铜 | `#C4AB84` 及其 alpha 渐变 |

系统 Accent 颜色映射也全部改暖为黄铜：`SystemAccentColor=#C4AB84`，ToggleSwitch/RadioButton 的 on、checked、knob 键在 `Design.xaml` 内重映射，避免默认蓝色泄入。错误色只用于内联校验文本，不用于装饰。

## 3. 字体

| 用途 | 字族 | 用法 |
| --- | --- | --- |
| 界面正文 | Segoe UI Variable Text，回退 Microsoft YaHei UI | 中文为主，14 px 正文、12–13 px 说明，避免全大写字母间距标签 |
| 展示标题 | Segoe UI Variable Display，回退 Microsoft YaHei UI | H1「随机抽取」24 px SemiBold（紧凑 22 px） |
| 数字 | Bahnschrift（Semibold） | 方块数字、输入值、结果英雄数字与历史值；具有等宽数字的工业仪表气质 |

数字默认零填充到两位（`01`–`44`），当最大值超过 99 时不强行补位；最大值超过 99 或极大范围时仍用同一字族。结果区单值英雄字号约 104 px（Viewbox 自适应），多值约 26 px 两列；历史预览 21 px；范围/数量输入约 20 px。方块的 CanvasTextFormat 在布局/档位变化时缓存复用，避免每帧分配字体对象。

## 4. 布局与空间

- 画面：一张编辑式仪表台，而非卡片瀑布。所有视觉层次来自材质、内凹与明暗，不用大圆角把一切切成卡片。
- 自定义标题栏 + 页头：H1 在左；右上是低对比度的「记录」与「设置」ghost 按钮；按钮含细线 FontIcon（E81C / E713）而非装饰性图标库。
- 双栏主体：左侧舞台（`StageGlass`，星号宽）占绝对主动；右侧 rail 336 px（紧凑 312 px）装表单与结果。
- 舞台内部：上边小标题「数字盘」+ 舞台元信息（范围 / 数量 / 模式）+ 右侧状态点及状态；下方是单个 Win2D `CanvasControl`，它画字盘外壳、所有方块、阴影、刻度与尘埃。**44 个方块不是 44 个 XAML 控件。**
- 右侧纵向序列：范围 → 数量步进 → 校验行（固定留高，平时留空，避免错误出现时整栏跳动）→ 不重复开关及说明 → 主按钮（52 px）→ 次按钮槽 / 信任提示 → 结果井（内凹、最小高度 144 px）。
- 字盘几何：固定 11 列，最多 4 行（44 槽）；方块保持约 74:98 的纵横比，宽度主导、整组在画布中水平居中并略偏上；布局由 `TileLayout.Calculate(width, height, tileCount)` 统一生成，校验 `tileCount=1..44`、画布至少 240×160 DIP。范围小于 44 时末行留空槽，看起来仍像完整字盘。
- 间距：外边距以 32 / 24 为基线；紧凑模式外边距 24 / 20，栏间距 20；内容节奏以 8 px 步进。
- 圆角：面板 8 px；按钮/输入 6 px；方块 4 px；结果井 6 px。拒绝药丸形卡片泛滥。
- 初始窗口 1440×900 DIP，按 DPI 缩放后在工作区内居中，四周至少 24 px 安全边距。紧凑断点：宽 <1360 或高 <820 时启用紧凑布局（标题 22、页头 52、轨宽 312、内边距 20/24、行距 8）。在 1280×720、96 DPI 下验证全部控件可达。响应式由 `MainPage.xaml.cs` 的 `ApplyResponsiveLayout` 在 `SizeChanged` 时更新。

## 5. 材质与玻璃层次

1. **大气层**：背景使用低对比度线性渐变叠两团非常淡的暖/冷径向光，给深色表面一点空间空气感；不使用高饱和紫蓝与霓虹。
2. **舞台 / 轨面板**：
   - Lite / Balanced：静态半透明分层渐变（`BrushStageStatic` / `BrushRailStatic`），上缘略亮、下缘更深，1 px 低 alpha 高光边 + 轻阴影。零实时模糊成本。
   - High / Ultra：`AcrylicBrush` 实时模糊（`BrushStageRealtime` / `BrushRailRealtime`）叠在同一布局上；`ApplyProfileVisuals` 根据 `QualityProfile.UsesRealtimeBlur` 切换 `StageGlass.Background` 与 `RailGlass.Background`。Acrylic 自带可用性回退。
3. **字盘外壳**：由 `TilePlateRenderer` 绘制，像一件嵌入桌面的精密夹具——阴影层、上缘反光、内凹槽位与暖铜扫描线；它本身不再套一个大卡片，避免“卡中卡”。
4. **方块**：每枚由投影（随抬升增大/下移/变软）、厚度侧面（挤出暗面）与正面渐变组成；抬起的命中方块正面转为瓷白、墨字、底部停靠 1.5 px 铜刻度。未选中保持石墨；之前抽过的数字变灰瓷。阴影层数及强度由档位控制（Lite 2 层 .72；Balanced 3 层 .90；High 4 层 1.0；Ultra 5 层 1.12）。
5. **高画质细节**：High/Ultra 有光扫（cover sheen）叠层；只有 Ultra 有最多 12 个从时间线获得的稀疏光尘；所有效果都在 Win2D 画布内，不投射到数字文字上，不覆盖读数。未使用 WebView 或一套额外的 CSS 滤镜。

### 四档画质（产品名 = 实现枚举）

| 档位 | 目标上限 | 实时模糊 | 光扫 | 光尘 | 阴影层 | 核心动画 |
| --- | --- | --- | --- | --- | --- | --- |
| 轻量 Lite | 30 fps | 否（静态渐变） | 否 | 否 | 2 | 扫光 + 全部命中抬升/翻面/刻度 |
| 均衡 Balanced | 60 fps | 否（静态渐变） | 否 | 否 | 3 | 同上 |
| 高画质 High | 60 fps | AcrylicBrush | 是 | 否 | 4 | 同上 |
| 极致 Ultra | 60 fps | AcrylicBrush | 是 | 是 | 5 | 同上 |

档位只改变**表现成本**，不改变随机范围、随机结果、布局结构、文案层级或核心抽取动画。目标帧上限不是实测保证；自动降档只能降低非核心效果，仍保留核心抬升与翻转。数值与实测见 [PERFORMANCE.md](PERFORMANCE.md)。

## 6. 动效语言

实现位于 `src/RandomDraw.Rendering/TransitTimeline.cs`（纯函数）和 `src/RandomDraw.App/Animations/DrawAnimator.cs`（时钟）、`TilePlateRenderer.cs`（绘制）。随机结果在 `t=0` 之前就由 Core 固定；时间线只读取 `resultValues`，另用独立的 `cosmeticSeed` 生成无意义的翻面过渡数字，绝无反向通道。

| 阶段 | 时间（ms） | 行为 |
| --- | --- | --- |
| Retire | 0–180 | 上一次揭晓的方块降下、铜刻度淡出；之前已用的值变灰瓷 |
| Scan | 220–600 | 一道黄铜扫描线横越字盘，每个方块按列依次轻轻翻到“路过候选”再翻回；这些候选只是装饰，不是结果 |
| Focus | 从 860 起 | 只有命中的方块启动：依次抬升、第一次翻到候选、短暂停留，再翻到**固定结果**并把正面转为瓷白 |
| 完成 | 最后一枚启动 + 150 + 40 + 220 | 铜刻度淡入、方块停靠；最后留 200 ms 稳定 |

- 单值时间线总长约 **1470 ms**；多个命中时按 28 ms 上限间隔错峰，三个结果约 1526 ms；开始前已经知道终点。Test 验证选中 Index 的顺序、结果不变性、暂停时同一时刻同一 `TileVisual`。
- 命中顺序：`SelectedIndices` 按结果顺序排名（重复值只对应一枚字块，但结果列表保留多个值）。
- 缓动：翻面缩放使用平滑的 in/out 三角/余弦混合；抬升使用略过冲后回稳的弹簧感插值，但幅度约字块高度的 8.5%，避免眩晕。扫描线线性穿过，符合仪表读数的机械感；不同元素有各自的错峰，而不是所有对象同一曲线齐步走。
- **暂停**冻结 `elapsed`，画面状态由时间重新求值，所以与暂停前一致（截图哈希相同）；**继续**不重置时间。**直接揭晓 / Esc** 直接把时间置为 `DurationMs` 并只提交一次。**减少动效**不走时间线，立即展示已固定的最终画面并记录 `RenderedFrames=1`。
- 不显示加载转圈、HUD、粒子的持续装饰性循环；尘埃只在 Ultra 的时间线函数内抽样、受生命期限制。
- 动效时长、错峰在 `TransitTimelineTests` 有单元测试；`DrawAnimator` 的 UI 时钟、暂停及完成由已安装 Release 的 UIA/截图实测。

## 7. 控件与交互规范

- **主按钮**：52 px 高，黄铜渐变背景、深墨色文字；Normal / PointerOver（更亮）/ Pressed（更暗）/ Disabled（低透明度）/焦点环（系统高对比外框）。只有真正的主操作使用此视觉重量。
- **次按钮**：44 px，透明/深色描边；用于「重置本轮」「直接揭晓」。文字与边框对比克制，不与主按钮抢。
- **Ghost 按钮**：标题栏操作「记录」「设置」；hover 用白色低 alpha 面，不含大面积永久填充。
- **输入与步进**：44 px 高、Bahnschrift 数字居中；步进器 44×44 独立按钮，有禁用边界。输入经过数字过滤，空或越界由内联校验行说明原因并禁用主按钮。
- **ToggleSwitch / RadioButton**：沿用原生 WinUI 控件与焦点；颜色经资源键重映射到黄铜/墨色，不把开关做成陌生控件。
- **结果井**：内凹的深色圆角区域而非第三张玻璃卡；铜签名只出现在结果数字与选中字块上。空、占位、结果三种状态稳定切换。
- **对话框**：原生 `ContentDialog`，深色内容、细描边、8 px 圆角。Settings 用 RadioButtons + 减少动效 ToggleSwitch + 硬件摘要；History 使用内联滚动列表与就地清空确认；重置使用确认对话框。
- **可访问性与自动化**：主要控件提供 `AutomationProperties.Name` / `AutomationId`（`PrimaryButton`、`SecondaryButton`、`MinInput`、`MaxInput`、`CountInput`、`UniqueToggle`、`HistoryButton`、`SettingsButton`、各 `Quality*Radio` 等）；键盘快捷键覆盖主操作与弹窗；状态文字放在 `Announcer` live region。没有正式测量 WCAG 对比数值，颜色选择以可读性和实际目检为准。

## 8. 品牌与图标

- 方向：深色玻璃圆角底，中心一块略抬起的瓷白活字牌「7」，字母之外以一条黄铜刻度定位；不使用渐变彩虹或霓虹描边。
- `tools/generate_brand_assets.py` 生成 1024 母版并派生：`Assets/AppIcon.png`、多尺寸 `AppIcon.ico`、LockScreen/Splash/Square/Store/Wide 等清单素材；保留 `brand-icon-preview.png` 与 `brand-icon-master.png` 在证据目录。
- 标题栏使用 `Assets/AppIcon.png`；窗口/任务栏图标使用 `ApplicationIcon` 指向的 `Assets/AppIcon.ico`；Wide 磁贴是图标 + RandomDraw 字标 + 黄铜线；Splash 是图标 + 字标 + 文案“随机抽取 · 安静而精确”。

## 9. 设计审查记录

按“主要阶段完成后审查并落地”的纪律，本轮实际执行并记录的审查如下（问题 → 所在组件 → 方案 → 结果 / 遗留）。

| 轮次 / 范围 | 发现的问题 | 文件 / 组件 | 修改与结果 | 未解决 / 后续 |
| --- | --- | --- | --- | --- |
| 审查 1：首个完整 UI 渲染 | 模板图标为破图占位、视觉语言不完整；舞台与右栏高度与空状态需要平衡 | `MainWindow.xaml`、`Assets/*`、`MainPage.xaml`、`Design.xaml` | 生成品牌字牌“7”全量图标/磁贴；确认舞台/rail 层级与字号；标题栏最终通过截图目检 | 随后审查继续发现对话框按钮 UX 细节 |
| 审查 2：设置 / 历史对话框 | 设置面板信息密度高但层级清楚；硬件摘要换行生硬；对话框按钮沿用 32 px 默认高度并被模板拉宽；历史为空时焦点尚可，填充历史时初始焦点落在破坏性「清空记录」 | `MainPage.xaml`（三个 ContentDialog）、`Design.xaml`、`MainPage.xaml.cs` | 增补 `DialogPrimaryButtonStyle` / `DialogSecondaryButtonStyle` 并应用到 Settings/Reset/History；在关闭后把焦点还给 PrimaryButton（实测 Ctrl+Enter/内容正常）；CopyResultButton 在对话框打开时禁用 | 底部按钮实测仍为 32 px；已填充历史初始焦点仍落在清空按钮（二次确认仍在），列入 KNOWN_ISSUES |
| 审查 3：交互与键盘 | UIA `set-value` 写入文本框表现不稳定；对话框关闭后快捷键无响应；复制按钮在模态下仍可 UIA 激活；重复抽 6 个值但遥测 `ResultCount=2` | `MainPage.xaml.cs`、`MainPage.xaml` | 改用真实 send-keys 验证输入；关闭后 DispatcherQueue 恢复 Primary 焦点并实测 Ctrl+Enter；`CopyResultButton.IsEnabled` 纳入 `_dialogOpen`；提升 `resultCount` 并传入 Animator，重复抽取遥测修正为 6 | 初始焦点问题见上；UIA set-value 仍仅作辅助 |
| 审查 4：四档材质与紧凑布局 | 早期各档标题栏图标仍是占位；Ultra 截图带 tooltip 弹窗不适合作为归档图；需要确认布局在 720p 仍然可用 | `TilePlateRenderer.cs`、`QualityProfile.cs`、`MainPage.xaml*.cs` | 用新图标重拍最终 Release 截图；Lite/High 对比显示 High 有实时玻璃与光扫层次而 Lite 更平更省；1280×720 通过 `MoveWindow` 实测无控件越出窗口，风格与层级保持 | 未在真实 125% DPI/更小尺寸或 Intel 核显上检查；最终截图见 `docs/evidence/` |
| 审查 5：最终验收回归 | 30 连抽中内存先升后回、无明显单调泄漏；鼠标焦点/快捷键切换；历史清空确认层级 | 已安装签名 Release | 30 次全部成功、历史 31 条、进程持续响应；空历史初始焦点正确、关闭后焦点回到 Primary；清空需二次确认且可取消 | 约 2 分钟窗口不是长时间 soak；初始焦点残留与对话框按钮高度仍未完全解决 |

> 后续修改 UI 时，应先重读本表与 `KNOWN_ISSUES.md`，保留“结果先定、动画只呈现、数字优先、单一黄铜强调、Lite 无实时模糊”的不可变原则。
