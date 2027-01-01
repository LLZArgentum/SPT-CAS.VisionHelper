# CAS VisionHelper 0.4.3.0 · UI 重绘（A · 精密控制台）与物品 ID 查询工具验收报告

> **2027-01-01 20:30 更新：已实机取证并发布 0.4.3.1 修复版（见本节）。** 下文 §1–§7 为 0.4.3.0 首次交付时的记录，部分结论（如「未实机验证」「等宽字体」「常规页含刷新策略」「顶栏热键键帽」）已被 0.4.3.1 取代。

## 0.4.3.1 实机取证与修复（已实机验证）

0.4.3.0 实机测试反馈 5 项问题，均已定位并修复；修复版 `0.4.3.1`（DLL 397,824 字节，SHA-256 `cf15339025a2fe848717a152c448a9213303fa01c409f5bc4c4a213aef11a722`）已在游戏主菜单实机验证并截取全部页面截图（`docs/ui-redesign/evidence-0.4.3.1/`，17 张）。

### 根因与修复对照

| # | 实机现象 | 根因 | 修复 |
| --- | --- | --- | --- |
| 1 | 详细信息页版本号"消失"；「启用模组」「配置页启用热键」按钮文字不对 | `UiFonts.GetMono` 用 `Font.CreateDynamicFontFromOSFont(new[]{"Cascadia Code","Consolas",...})` 创建的动态等宽字体在当前 Unity/IL2CPP 下会让 IMGUI 渲染出**上一次绘制过的文本**（版本号位置显示成标签「目标版本」、键帽显示成相邻说明文字；同一 bug 也导致查询窗口 Enter 键帽显示标题副文本、物品 ID 列显示物品名、自定义物品 ID 行显示名称、颜色弹窗 HEX 框显示旧输入） | 移除等宽 OS 动态字体，`DsStyle` 统一使用已验证正常的正文动态字体（`UiFonts.Get`）；`mono` 仅保留为样式缓存键。版本摘要条同时精简为 `SPT-5.0.1-48982` / `v0.4.3.1` / 打包时间，悬停「目标版本」查看「目标版本 + 客户端版本」完整值 |
| 2 | 敌人/队友标记预览窗遮挡区域太靠左；下方单独标记预览消失 | 旧 `DrawScenePreview` 在窄栏中把人物与墙挤在舞台上半部（地面线按文字栈高度定位），墙处于 52%–69% 水平位置，舞台下半部大片空白；新左栏没有单独标记预览 | 重写场景预览：人物沿舞台底部地面线行走，遮挡墙移到右侧（`rect.xMax - 34 - 46`），人物右行至墙后演示遮挡剔除；左栏在场景预览下方新增独立「标记样式预览」面板（`DrawMarkerPreview`）；修正 `DemoMarkerStack`（按 `MarkerPainter` 实际 66 单位计算）与预览锚点（此前把设计单位与像素混加导致标记文字顶出面板） |
| 3 | 「敌人/队友标记」右侧三标签页，另两个标记功能未统一 | 地点页、物品页仍为单卡纵向分组，刷新配置塞在左栏 | 新增通用 `DrawMarkerTabs`；三页统一「左栏预览 + 总开关（含模块热键键帽）/ 遮挡 / 距离 / 精确」+ 右栏「常规 / 刷新 / 高级」+ 标签栏右侧高级状态摘要；新增 `DrawPlaceRefreshTab` / `DrawItemRefreshTab` / `DrawPlaceAdvancedTab` / `DrawItemAdvancedTab` 与统一刷新周期输入 `DsPeriodInput` |
| 4 | 某些选项（如强制刷新热键）出现多次 + 文本错乱 | 敌人页「常规」标签包含刷新策略/强制刷新热键/刷新追踪，而「刷新」标签又完整重复一套；「文本错乱」同 #1（等宽动态字体） | 常规页只保留阵营矩阵；刷新策略 / 周期 / 渐隐 / 强制刷新热键 / 刷新追踪只在「刷新」页出现一次；文本错乱随 #1 消失 |
| 5 | 二级功能右上角的功能名称没有对齐方框，希望移除该方框并把启用/禁用状态右移 | 顶栏右侧原为「状态胶囊 + 热键键帽」，键帽因 #1 显示了面包屑文本（看起来像写着功能名称的方框且溢出） | 敌人/地点/物品三页 `DrawTopBar` 不再传热键键帽，右上角只保留「已启用 / 已停用」状态胶囊并靠最右；模块热键键帽移到左栏「启用… / 应用…」行开关左侧 |

附带修复：`Esc` 现在按「查询设置 → 查询窗口 tooltip → 查询窗口」与「颜色弹窗 / 新建配置弹窗 → 主界面」的层级关闭，不再在弹窗打开时直接关掉整个配置页（实机验证：新建配置弹窗按 Esc 只关闭弹窗，停留在自定义物品页）。

### 0.4.3.1 实机验证记录

| 页面 | 结果 | 截图 |
| --- | --- | --- |
| 详细信息 | 版本摘要条（目标版本 / 模组版本 v0.4.3.1 / 打包时间 2027/01/01-20:27:00）、三项设置（启用模组 [未定义]+开关、配置页启用热键 [F9]、物品ID查询工具 [查询]）、SYSTEM STATUS（画面标记 3/3、辅助 HUD 开启、配置热键 F9）均正确 | `01_details.png` |
| 敌人/队友标记 | 左栏场景预览（墙在右侧，人物/标记随行走、墙后隐藏并变暗）+ 标记样式预览面板 + 4 行快速开关；常规 = 14 阵营矩阵（搜索/全选/清空/双迷你开关）；刷新 = 5 行刷新规则 + 说明；高级 = 显示目标尸体 / 标记样式；标签栏摘要「尸体 开 · 样式 标准」 | `02_enemy_general.png`、`03_enemy_refresh.png`、`04_enemy_advanced.png` |
| 地点标记 | 常规 = 任务地点 + 撤离点/转移点（A/U 独立开关与色块）；刷新 = 5 行刷新规则；高级 = 路径点（锁定）与临时路径点（热键/颜色/开关）；标签栏摘要「路径点 锁定 · 临时路径点 开」 | `05_place_general.png`、`06_place_refresh.png`、`07_place_advanced.png` |
| 物品标记 | 常规 = 6 类别分段 + 当前类别详情 + 自定义物品入口；刷新 = 5 行刷新规则；高级 = 标记样式；摘要「样式 标准 · 类别 4/6 开启」；预览任务物品标记（TYPE NAME 25m） | `08_item_general.png`、`09_item_refresh.png`、`10_item_advanced.png` |
| 物品 ID 查询 | 输入 `590a3584` 回车 → 1 条结果「可充电电池 / 590a3584…2790 / ⓘ」；ⓘ 展开「物品描述」tooltip（标题 + 自动换行描述 + 底部提示）；设置窗口（查询范围下拉、即时搜索开关、自动保存说明、关闭 X）显示正常，Esc 逐级关闭 | `11_query_result.png`、`12_query_tooltip.png`、`13_query_settings.png` |
| 自定义物品 / 弹窗 | 列表名称与完整物品 ID 正常显示、删除 ×、色块、开关；新建配置弹窗（目标信息、颜色 00FF00、36 色板 12×3、搜索区、范围下拉）；颜色配置弹窗（HEX FF99CC、大预览、10×4 色板、撤销/关闭） | `14_custom_items.png`、`15_add_item_modal.png`、`16_color_modal.png` |
| 位置编辑器 | 顶部浮动条（取消 / 完成 / 撤销）+ 示例 HUD（125s）+ 5% 安全区参考线；取消按钮可点击返回 | `17_position_editor.png` |

注：物品 ID 列现使用正文动态字体（非等宽），属修复文字错乱后的取舍；「ID 使用等宽字体」验收项改判为**不通过（有意取舍）**。

---

- 基线：0.4.2.5（`1894bc6`）
- 输入：`docs/ui-redesign/rewrite-kit/`（来自 `CAS-UI-Handoff-Package.zip`，原样入库）
- 产出：0.4.3.0 源码、`CHANGELOG-0.4.3.md`、本报告
- 构建：`dotnet build -c Release` → **0 警告 / 0 错误**；`CAS.VisionHelper.Client.dll` 396,800 字节，SHA-256 `0c28a9890db330bc3c652425a5ee74e376b97db840b040b2a22ff6a0e3b97c59`
- 部署：已复制到 `D:/01Programs/03Games/09SPT/SPT5/BepInEx/plugins/CAS.VisionHelper/CAS.VisionHelper.Client.dll`（2027-01-01 19:40）
- 实机状态：**尚未实机运行验证**（调查时游戏进程未运行）。本报告中所有「通过」均为源码静态核对或离线逻辑测试结论，涉及运行时交互/观感的条目单列为「通过（待实机确认）」。

---

## 1. 实施概要

| 项 | 结果 |
| --- | --- |
| 技术栈确认 | 现有架构为 Unity IMGUI 自绘（BepInEx 6 IL2CPP / .NET 10），`VisionHelperUi` 部分类按页面拆分；设计基准 `900 × 560`、`BaseScale = 1.5`，缩放 `_scale = clamp(min(w/1920, h/1080) * 1.5, 0.85, 1.5)`，1080p 下窗口 `1350 × 840`。因此未引入 HTML/CSS，而是把交接包令牌直接落到 IMGUI 绘制层。 |
| 主题 | 仅实现 A · 精密控制台（未做 B/C 主题切换；C 的紧凑密度、B 的左侧母页导航作为后续备选）。 |
| 新增设计系统 | `VisionHelperUi.Design.cs`：尺寸令牌、分级连续曲率绘制 `DsSq/DsCard`、文本 `DsLabel/DsStyle`（带样式缓存）、图标 `DsIcon/DsIconBadge`、控件 `DsButton/DsIconButton/DsKeycap/DsKeycapButton/DsSwitch/DsMiniSwitch/DsMiniButton/DsSearchField/DsFieldBackground`、公共片段 `DrawTopBar/DrawPageTitle/DsCardHead`。 |
| 连续曲率 | `UiTextures.SquircleColor(w,h,r,color,n,corners)`：逐像素超椭圆 `|qx/r|^n + |qy/r|^n <= 1`，角部 3×3 超采样，按 3×3＝九天格缓存；`RoundedColor` 统一转调 `n=4.0`。 |
| 新页面结构 | 侧栏 60px 图标栏（logo + 3 个母页 + 撤销/返回/关闭，带 tooltip）；每页顶部 64px 面包屑/状态栏 + 页面标题区。 |
| 新查询工具 | `ItemQueryCatalog.cs`（只读索引 + 多语言按帧加载 + 排序去重）、`QueryToolConfig.cs`（`query.json`）、`VisionHelperUi.Query.cs`（查询窗口 + 设置窗口 + tooltip + 键盘）。 |

---

## 2. 代码改动文件清单

### 2.1 新增

| 文件 | 作用 |
| --- | --- |
| `src/CAS.VisionHelper.Client/VisionHelperUi.Design.cs` | 设计系统：令牌常量、连续曲率绘制、控件与公共布局片段、`_drawingOverlay` 浮层输入放行标志、`DsIconButton` tooltip、`DsSearchField` 阻塞保护 |
| `src/CAS.VisionHelper.Client/VisionHelperUi.EnemyPage.cs` | 敌人/队友标记页（预览栏 + 常规/刷新/高级标签页 + 14 阵营矩阵 + 搜索/全选/清空） |
| `src/CAS.VisionHelper.Client/VisionHelperUi.Query.cs` | 物品 ID 查询窗口、设置窗口、表格、骨架/空/错误态、tooltip、footer、键盘与复制 |
| `src/CAS.VisionHelper.Client/ItemQueryCatalog.cs` | 物品查询索引与查询任务（`items.json` ID 列表、`ch.json` 名称/描述、多语言名称缓存、排序去重、上限 200） |
| `src/CAS.VisionHelper.Client/QueryToolConfig.cs` | `query.json`：`NameScope`（简体中文/多语言）、`InstantSearch` |
| `CHANGELOG-0.4.3.md` | 0.4.3.0 更新日志（含 0.4.2.0→0.4.2.5 汇总） |
| `docs/ui-redesign/rewrite-kit/` | 交接包原文入库（53 个文件，5.0 MB） |
| `docs/ui-redesign/ACCEPTANCE-0.4.3.md` | 本报告 |
| `docs/ui-redesign/design-board-A.png` | 设计板（A 方案）首屏截图，作为视觉参照 |

### 2.2 修改

| 文件 | 变更 |
| --- | --- |
| `VisionHelperUi.cs` | A 方案配色常量；`DrawWindowBackground`（窗口/侧栏连续曲率贴图）；`DrawSidebar`（图标栏 + `DsRailButton`）；`Draw()`（`_inputBlocked` 增补、Esc 优先查询窗口、浮层绘制顺序、`_drawingOverlay`、`FinishClose`/`Toggle`/`HandleDrag` 处理查询窗口）；`DrawDetailsPage` 重写（版本摘要条 + 三项设置卡 + 状态侧栏 + 快捷入口，无测试开关）；`DrawMarkerHomePage`/`DrawAssistHomePage` 重写；`Dropdown`/`DrawDropdownPopup` 重绘与阻塞守卫；`DrawTooltip` 限制在窗口内且改到浮层之后绘制；`DrawEnemyPage` 旧实现改名 `DrawEnemyPageLegacy` 保留。 |
| `VisionHelperUi.Items.cs` | 物品标记页重写：左侧预览/刷新设置，右侧 6 类别分段、当前类别详情卡（改色/开关/说明）、自定义物品入口、标记样式。 |
| `VisionHelperUi.Place.cs` | 地点标记页重写：按任务地点、撤离点/转移点（可用/不可用独立开关与配色）、路径点（锁定行 + 临时路径点）分组。 |
| `VisionHelperUi.AssistHud.cs` | 健康状态页重写（左预览 + 右设置）；位置编辑增加 5% 安全区参考线与方向键微调（4px / Shift 12px，可撤销）。 |
| `VisionHelperUi.ItemConfigs.cs` | 自定义物品页重写：56px 行高、删除二次确认（2.5s 内二次点击，可撤销）、空态、底部排序/搜索/新建；搜索键加 tooltip。 |
| `VisionHelperUi.AddItem.cs` | 新建配置弹窗改用 `DsSq` 遮罩 + `DsCard`；色板 12×3；底部搜索范围/搜索框/按钮布局。 |
| `VisionHelperUi.Presets.cs` | 颜色配置弹窗重写（392×436：目标标记/目标颜色、HEX 输入 + 预览、84px 大预览、10×4 色板、撤销/关闭按钮 + tooltip、点击面板外关闭）；图标按钮补 tooltip。 |
| `VisionHelperUi.PresetsInline.cs` | 删除已完成重写、不再使用的旧折叠状态字段 `_placePresetExpanded`。 |
| `UiTextures.cs` | 新增 `SquircleColor`；`RoundedColor` 统一走连续曲率（n=4）。 |
| `UiFonts.cs` | 新增等宽字体 `MonoFonts` / `GetMono`（Cascadia Code → Consolas → Courier New → 回退正文字体）。 |
| `Plugin.cs`、`CAS.VisionHelper.Client.csproj` | 版本 `0.4.2.5` → `0.4.3.0`。 |
| `README.md`、`packaging/README.md`、`build.ps1` | 新 UI 与查询工具说明、`query.json`；`build.ps1` 的 SptLabel 改为 `SPT-5.0.1-48982`。 |

未改动：服务端/标记渲染逻辑（`MarkerBehaviour`、`MarkerPainter`、`QuestLocationResolver`、`ItemPageConfig`、`EnemyPageConfig` 等 0.4.2.x 代码），查询工具只读 SPT 数据，不写入任何游戏数据。

---

## 3. 设计令牌与连续曲率实现

### 3.1 令牌落地

| 令牌（`04_DESIGN_TOKENS.json` A 方案） | 代码常量 | 值 |
| --- | --- | --- |
| canvas / rail / header | `WindowBg` / `SidebarBg` / `HeaderBg` | `#0B0E11` / `#11161A` / `#0F1317` |
| surface / surface2 / surface3 | `PanelBg` / `Surface2` / `Surface3` | `#13181D` / `#191F25` / `#222A31` |
| border | `Divider` / `AppLine` | `#293139` |
| text / muted / faint | `TextPrimary` / `TextSecondary` / `TextFaint` | `#F2F5F7` / `#98A3AD` / `#68737E` |
| accent / accentInk / accentSoft | `Accent` / `AccentInk` / `AccentSoft` | `#B7E36A` / `#17210A` / 11% |
| success / warning / danger | `Success` / `Warning` / `Danger` | `#6FCF97` / `#F0B35A` / `#EF6B6B` |
| focus | 输入框边框 + 3px 柔光 | `#B7E36A` |
| 版式 | `DsRailW=60`、`DsHeaderH=64`、`DsPad=24`、内容宽 `W-60-48` | 与令牌一致 |
| 查询窗口 / 设置窗口 / 表格 | `760×458` / `520×310` / 表头 34、行高 48 | 与令牌一致（设置窗高度 310 低于令牌未限定的自由高度） |
| 开关 | 40×22 轨道 + 16px 滑块，n=2 | 与令牌一致 |
| 字号 | 标题 24 粗、区块 16 粗、设置项 12 粗、正文 11–12、辅助 9.5–10、ID 10–12 等宽 | 对应 title/section/setting/body/helper/id |

对比度（WCAG 2.1 相对亮度计算）：

| 前景 / 背景 | 对比度 |
| --- | --- |
| TextPrimary `#F2F5F7` / PanelBg `#13181D` | 16.31 : 1 |
| TextPrimary / WindowBg `#0B0E11` | 17.67 : 1 |
| TextSecondary `#98A3AD` / PanelBg | 6.95 : 1 |
| TextSecondary / Surface2 `#191F25` | 6.47 : 1 |
| Accent `#B7E36A` / WindowBg | 13.09 : 1 |
| AccentInk `#17210A` / Accent | 11.29 : 1 |
| Danger `#EF6B6B` / PanelBg | 5.94 : 1 |
| TextFaint `#68737E` / PanelBg | **3.69 : 1**（仅用于占位符、禁用态、极次要说明，未用于正文；见 §6.2） |

### 3.2 连续曲率

- 公式：角部归一化坐标 `u = fx/r`、`v = fy/r`，内部判定 `u^n + v^n <= 1`；`n=2` 退化为圆弧（stadium），`n>2` 为超椭圆（连续曲率观感）。
- 分级指数（`VisionHelperUi.Design.cs`）：`NWindow = 4.2`（窗口、主卡阴影卡、颜色/查询/设置窗口、顶栏）、`NCard = 4.0`（`DsCard` 卡片、表头）、`NControl = 3.6`（按钮、输入框、下拉框、键帽、开关外框）、`NIconButton = 3.2`（图标按钮）、`NSwatch = 3.0`（色块、小徽标、大预览色块）。
- 开关轨道：`DsSwitch/DsMiniSwitch` 用 `n = 2`、半径 = 半高 → 保持 stadium 半圆端点语义。
- 角位裁切：`corners` 位掩码 `1=左上 2=右上 4=右下 8=左下`。侧栏仅左侧圆角（`1|8`）、顶栏仅上侧两角（`1|2`）、查询表头仅上两角（`1|2`），与外层窗口圆角贴合，避免矩形内角顶出。
- 抗锯齿：角部像素 3×3 超采样求覆盖率（0/9…9/9），非角部像素直接实心；贴图 `FilterMode.Bilinear`、`Clamp`。
- 缓存：`UiTextures` 以 `sqc:{w}x{h}:{r}:{n:0.0}:{corners}:{rgb a}` 为键缓存贴图；同一分辨率下键集合固定（颜色为常量、字号/尺寸只与 `_scale` 有关），不会随交互增长。
- 回退方案：IMGUI 没有 CSS `corner-shape` 属性，本实现**不依赖任何边框圆角属性**，所有圆角都由 CPU 按超椭圆方程烘焙成贴图，等价于始终使用「真实回退路径」（超椭圆路径栅格化），在任何环境下形状一致。
- 焦点环与阴影：IMGUI 直接按坐标绘制、不使用裁切蒙版；本轮修正 `DsFieldBackground` 的绘制顺序为「先外发光 → 再边框 → 再填充 → 后文字」，避免发光叠在输入框填充之上；弹窗/查询窗口阴影先于卡片绘制。

### 3.3 本轮收尾修正（相对交接后首版）

| 修正 | 位置 |
| --- | --- |
| 图标按钮可访问名称：`DsIconButton` 新增可选 `tooltip`，悬停 0.55s 显示（查询窗口关闭/设置、设置窗口关闭、颜色弹窗关闭/撤销、自定义物品搜索）；`DrawTooltip` 改到浮层之后绘制并夹紧在窗口范围内 | `VisionHelperUi.Design.cs`、`VisionHelperUi.cs`、`VisionHelperUi.Query.cs`、`VisionHelperUi.Presets.cs`、`VisionHelperUi.ItemConfigs.cs` |
| `DsSearchField` 在 `_closing` 或 `_inputBlocked`（弹窗/下拉打开）时不再创建 `TextField`，只显示只读外观，防止点击穿透到底层输入框 | `VisionHelperUi.Design.cs` |
| 查询输入框空值报错红框改到 `TextField` 之前绘制，不再遮盖输入内容与光标 | `VisionHelperUi.Query.cs` |
| 敌人页标签栏右侧新增高级页状态摘要「尸体 开/关 · 样式 简单/标准」，切到常规/刷新页时仍可见 | `VisionHelperUi.EnemyPage.cs` |
| 尺寸/指数与令牌对齐：顶栏 62→64、查询行高 47→48、图标按钮 `n=3.2` | `VisionHelperUi.Design.cs`、`VisionHelperUi.Query.cs` |

---

## 4. 物品 ID 查询工具说明

### 4.1 数据源

| 数据 | 文件（只读） | 读取方式 |
| --- | --- | --- |
| 物品 ID 列表 | `SPT_Runtime/SPT_Data/database/templates/items.json` | `Utf8JsonReader` 流式：读取顶层属性名作为 ID，跳过每个物品对象内部（不反序列化 2 万+ 物品），`ById` 去重 |
| 中文名称 / 描述 | `locales/global/ch.json` | `JsonDocument` 解析，取 `<id> Name` 与 `<id> Description`；仅保留 ID 属于物品库的条目 |
| 多语言名称 | `locales/global/*.json`（除 `ch.json`，按文件名排序） | 首次需要多语言查询时枚举；`AdvanceQuery()` 每个 Unity 帧最多解析 1 个语言文件（`Time.frameCount` 去重，规避 OnGUI 每帧多次事件回调）；解析出的名称写入 `BaseItem.OtherNames` 缓存，`_loadedLangCount` 跨查询保留 |
| 查询设置 | `CAS_Data/VisionHelper/setup/query.json`（`CasPaths.SetupFile("query.json")`，与 `enemy.json`、`item.json`、`place.json`、`assist.json` 同目录） | `QueryToolConfig`，`UnsafeRelaxedJsonEscaping`，字段修改即保存 |

基础索引 `EnsureBaseLoaded()` 懒加载一次并常驻内存；打开查询窗口时触发预加载。之后每次查询只在内存索引上扫描，不重复解析数据库。

### 4.2 匹配与排序

1. **名称段（rank 0 精确 / rank 1 包含，`OrdinalIgnoreCase`）**：简体中文模式只匹配 `NameZh`；多语言模式匹配 `NameZh + OtherNames`（已缓存语言 + 本次逐帧新加载的语言），同一物品取最优 rank。
2. **ID 段（rank 2 精确 / rank 3 前缀 / rank 4 包含，小写序数比较）**：遍历全部物品，跳过名称段已命中的 ID（按物品 ID 去重）。
3. 最终顺序：名称段整体在前（rank → 显示名 → ID），ID 段在后（rank → ID）。
4. 显示名：`NameZh` → 本次多语言命中的非中文名（若该物品无中文名）→ 物品 ID。
5. 结果整体替换：只在 `FinalizeResults()` 内 `ResultList.Clear()` 后重建；当前查询任务错误时不触碰 `ResultList`，因此上一次的结果保留。
6. 上限：`MaxResults = 200`，`LastTotal` 记录总数，footer 在总数 > 200 时追加「（显示前 200 条）」。

离线逻辑验证（临时控制台工程引用 `ItemQueryCatalog.cs`，直接读取本机 SPT 5.0.1 数据）：

| 用例 | 结果 |
| --- | --- |
| 基础索引 | `已加载物品索引 6060 条`（items.json 流式读取 + ch.json 名称/描述，约 300 ms 一次性） |
| `电池`（简体中文） | 8 条，首条为精确匹配「电池」（rank 0，`57864ee62459775490116fc1`），其余为 rank 1 包含匹配，约 7 ms |
| `590a358486f77429692b2790` | 1 条，rank 2，显示名「可充电电池」，带描述 |
| `印制电路板` | 1 条，rank 0，带描述 |
| `电池`（多语言，首次） | 19 帧 / 19 个语言文件 / 约 373 ms 累计（每帧 1 个文件，约 20 ms/帧），8 条，首条 rank 0「电池」 |
| `battery`（多语言，缓存后） | 8 条，约 8 ms，首条 rank 0「电池」（英文名精确命中，显示中文名） |
| 纯空白 `"   "` | `StartQuery` 返回 false、不发起查询，`Results` 仍为上一次的 8 条（验证「拒绝/失败不清空旧结果」） |

### 4.3 状态流转

```
关闭 --OpenQueryWindow--> 空闲(初始提示态, 清空结果, 焦点入搜索框)
空闲/结果态 --SubmitQuery(非空)--> [简体中文] FinalizeResults -> 结果态 / 空结果态 / 错误态
                                  [多语言]   已全部缓存 -> FinalizeResults -> 结果态/空结果态
                                             未全部缓存 -> JobRunning(骨架加载态, 每帧解析 1 个语言) -> FinalizeResults
查询任务异常 -> LastError 非空; 旧 ResultList 保留 -> 结果区仍显示旧结果, footer 红字显示错误
                                             (若无旧结果则空态显示「查询失败」+ 错误文本 + 「重试」)
```

- 加载态：`DrawQuerySkeleton` 三列脉冲占位 + 「正在读取多语言名称并查询…」。
- 初始态：`DrawQueryHintState`（「输入物品名称或 ID 后按 Enter 或点击『搜索』」+ 规则提示）。
- 空结果态：`DrawQueryEmptyState`（「未找到匹配物品」/「请检查名称、ID 或查询范围。」）。
- 错误态：见上；`SubmitQuery` 失败时同时弹 toast 显示 `LastError`。
- 输入校验：空串/纯空白不提交，输入框红框 + toast「请输入物品名称或 ID」，输入变化即清除错误。
- 其他 toast：「已复制物品 ID」。

### 4.4 键盘与鼠标行为

| 输入 | 行为 |
| --- | --- |
| 打开窗口 | `_queryFocusPending` → `GUI.FocusControl("cas_query_input")`，焦点落搜索框（待实机确认） |
| Enter / 小键盘 Enter | 提交查询（`SubmitQuery`），与焦点无关；输入框内右侧有 `Enter` 键帽提示（即时搜索开启时键帽置灰） |
| Esc（顶层 `Draw()` 优先处理） | ① 关闭 tooltip → ② 关闭设置窗口/下拉 → ③ 关闭查询窗口 |
| 方向键 Up/Down（输入框未聚焦时） | 移动选中行并 `EnsureRowVisible` 滚动 |
| Space（输入框未聚焦且有选中行） | 切换该行描述 tooltip（等同点击 ⓘ） |
| 鼠标点击 ⓘ | 打开/关闭该行描述 tooltip（`ToggleQueryTooltip`，单例）；再点同一图标关闭 |
| 点击窗口内其他位置 | 关闭 tooltip（设置窗口打开时不误关） |
| 点击行（名称/ID 区域） | 选中该行并复制完整物品 ID 到剪贴板 |
| 滚轮（结果区） | 滚动结果并关闭 tooltip；滚轮（tooltip 内）：滚动长描述（最多显示 9 行，按 10px 字号实测换行宽度缓存） |
| 点击查询窗口关闭 X / 设置齿轮 | 关闭窗口 / 切换设置窗口（设置打开时关闭 X 禁用，齿轮高亮；设置打开时主窗口控件被 `_inputBlocked` 禁用） |
| 即时搜索 | 开启后：搜索键禁用；`_queryWasFocused && !afterFocus`（失焦边沿）且 trim 非空且与上次提交不同 → 自动 `SubmitQuery()`；Enter 仍可立即提交 |
| 设置窗口 | 「物品名称查询范围」下拉（简体中文 / 多语言）与「即时搜索」开关，改动即写入 `query.json`，下一次 `SubmitQuery` 读取生效；关闭 X / Esc 关闭 |

### 4.5 查询工具文件与关键位置

- `ItemQueryCatalog.cs`：`EnsureBaseLoaded`、`ReadItemIds`、`LoadChineseNamesAndDescriptions`、`LoadLocaleCore`、`StartQuery`、`AdvanceQuery`、`CollectChineseNameMatches`、`CollectAllStoredNameMatches`、`FinalizeResults`。
- `VisionHelperUi.Query.cs`：`OpenQueryWindow`、`CloseQueryWindow`、`HandleQueryEscape`、`SubmitQuery`、`DrawQueryOverlay`、`DrawQueryWindow`、`DrawQueryHeader`、`DrawQueryTable`、`ToggleQueryTooltip`、`DrawQuerySkeleton`、`DrawQueryHintState`、`DrawQueryEmptyState`、`DrawQueryFooter`、`DrawQueryTooltip`、`WrapQueryText`、`DrawQuerySettingsWindow`。
- `QueryToolConfig.cs`：`NameScope`、`InstantSearch`、`Scopes = { "简体中文", "多语言" }`、`Load/Save`。

---

## 5. 验收清单逐项结果

状态说明：**通过**＝代码已实现且静态核对无误；**通过（待实机确认）**＝代码已实现，但结论依赖运行时交互或观感；**部分通过**＝有实现但存在偏差/简化；**不适用**＝IMGUI 环境无对应机制或该项为纯交付物。

### 5.1 需求完整性

| 项 | 结果 | 依据 |
| --- | --- | --- |
| 移除「启用测试/未完成功能」 | 通过 | `DrawDetailsPage` 仅三项：`string[] titles = { "启用模组", "配置页启用热键", "物品ID查询工具" }`；全工程无测试开关 |
| 顺序：启用模组 → 配置页启用热键 → 物品 ID 查询工具 | 通过 | 同上，`DrawDetailsPage` 逐行渲染 |
| 查询工具可从详细信息页打开 | 通过 | 「查询」主按钮 → `OpenQueryWindow()`；侧栏快捷入口「物品数据库」同样打开 |
| 查询窗口右上从右到左为关闭、设置 | 通过 | `DrawQueryHeader`：`closeRect` 居右，`gearRect = closeRect.x - 8 - btn` |
| 结果含物品名称、物品 ID、物品描述三列 | 通过 | `DrawQueryTable` 表头：名称 42% / ID 58% / 描述固定 54px 居中 |
| 描述列统一圆圈 i 图标 | 通过 | 每行 `info.png` 18px 居中于 26px 圆形热区 |
| 点击 i 显示 tooltip，再点同一图标关闭 | 通过 | `ToggleQueryTooltip` 同行再点置 -1 |
| 先按名称、后按 ID | 通过 | `FinalizeResults` 名称段（0/1）整体排在 ID 段（2/3/4）前；离线实测通过 |
| 每次查询整体替换结果 | 通过 | 仅 `FinalizeResults` 内 `ResultList.Clear()` 后重建；输入过程中不查询（即时搜索仅失焦触发） |
| 查询设置支持简体中文 / 多语言 | 通过 | `QueryToolConfig.NameScope` + 设置窗口下拉 + `SubmitQuery` 传入 `config.IsMultiLanguage` |
| 即时搜索开启时搜索键禁用 | 通过 | `DsButton(searchBtnRect, "搜索", true, instant \|\| QuerySettingsOpen, ...)` |
| 非纯空白输入失焦时自动查询 | 通过（待实机确认） | `if (instant && _queryWasFocused && !afterFocus)` + trim 非空 + 与 `_queryLastSubmitted` 不同才提交 |

### 5.2 全局视觉

| 项 | 结果 | 依据 |
| --- | --- | --- |
| `900 × 560` 逻辑尺寸 | 通过 | `DesignW = 900f`、`DesignH = 560f`、`W = DesignW * _scale` |
| `1.5×` 输出 `1350 × 840`，无模糊或错位 | 通过（待实机确认） | 1080p `_scale = min(1,1)*1.5 = 1.5`；贴图按整数像素烘焙 + 双线性过滤。无实机截图 |
| 侧栏、页头、内容区层级清晰 | 通过（待实机确认） | 60px 图标栏（`SidebarBg`）+ 64px 顶栏（`HeaderBg`、面包屑、状态胶囊、热键键帽）+ 24px 边距内容区 |
| 颜色、字体、间距、圆角来自统一令牌 | 部分通过 | 主页面、查询窗口、弹窗主体走 `Ds*`；`VisionHelperUi.AddItem.cs` 左栏标签/底部搜索框与按钮底仍用旧 `Style`/`RoundedColor`，`DrawColorPreview`、位置编辑器顶部浮动条（整屏覆盖层）亦沿用旧辅助。视觉一致，但未完全令牌化 |
| 正文对比度 ≥ 4.5:1 | 通过 | 实测：TextPrimary 16.31、TextSecondary 6.95/6.47、Danger 5.94、AccentInk/Accent 11.29；TextFaint 3.69 仅用于占位/禁用等非正文（见 §6.2） |
| 所有图标按钮有可访问名称或 tooltip | 通过 | 侧栏 `DsRailButton` tooltip；`DsIconButton` 支持 `tooltip` 且全部调用点已传（关闭查询窗口/查询设置/关闭查询设置/关闭颜色配置/撤销改色/搜索）；其余为文字按钮或装饰性徽标 |
| 开启、选中、成功、警告、危险状态可区分 | 部分通过 | 开启/选中＝Accent（`AccentSoft` 背景 + 3px 指示条/高亮边框）；危险/错误＝Danger（HEX 无效、查询失败、空输入）；禁用＝淡化 + 0.45 透明度。`Success`/`Warning` 令牌已定义，但 0.4.3 界面中尚无明确的成功/警告语义落点（toast 目前用中性浮层色） |
| 未出现「卡片里再套卡片」 | 通过 | 主页面为「左预览卡 + 右分区卡」两栏结构，卡内用分隔线/行分区，无嵌套卡片；弹窗为单卡 |

### 5.3 连续曲率

| 项 | 结果 | 依据 |
| --- | --- | --- |
| 窗口使用连续曲率 | 通过 | `DrawWindowBackground`：`SquircleColor(W, H, UInt(22f), WindowBg, 4.2f, 15)`；弹窗/查询窗 `DsCard(..., NWindow=4.2f)` |
| 卡片使用连续曲率 | 通过 | `DsCard` 默认 `NCard = 4.0f`（边框 + 内缩填充双贴图） |
| 按钮、输入框、下拉框使用连续曲率 | 通过 | `DsButton`/`DsFieldBackground`/`DsSearchField`/`Dropdown` 均用 `NControl = 3.6f` |
| 色块与小徽标使用小半径连续曲率 | 通过 | 色块/色板/大预览 `NSwatch = 3.0f`；图标徽标半径 9–12、`n = 3.6`；图标按钮 `n = 3.2f` |
| 开关轨道保留 stadium 语义 | 通过 | `DsSwitch`/`DsMiniSwitch`：`n = 2f`，半径 = 高度一半 |
| 焦点环与阴影未被 mask 裁剪 | 通过 | IMGUI 直接绘制无裁切组；`DsFieldBackground` 改为外发光先画，弹窗阴影先于卡片 |
| 不支持 `corner-shape` 的环境有真实回退 | 通过 | 不使用任何 CSS/边框圆角属性：全部圆角由 `UiTextures.SquircleColor` 按超椭圆方程逐像素烘焙（即真实回退路径始终生效） |
| `1.5×` 缩放下边缘平滑 | 通过（待实机确认） | 角部 3×3 超采样 + `FilterMode.Bilinear` + `Clamp`；贴图按实际像素尺寸缓存。无实机截图 |

### 5.4 详细信息页

| 项 | 结果 | 依据 |
| --- | --- | --- |
| 版本信息压缩为摘要条或三张信息卡 | 通过 | 顶部摘要条三栏：目标版本 / 模组版本 / 打包时间 |
| 长目标版本可查看完整值 | 通过（待实机确认） | 目标版本栏悬停显示 `目标版本：<完整值>` tooltip（限宽裁切显示） |
| 三项设置顺序正确 | 通过 | `启用模组` → `配置页启用热键` → `物品ID查询工具` |
| 状态侧栏信息与真实模块状态一致 | 通过 | `SYSTEM STATUS` 卡实时读取：已启用/已停用、画面标记 n/3、辅助 HUD、配置热键；快捷入口「物品数据库」「作者主页」 |
| 作者与主页入口保留 | 通过 | 快捷入口「作者主页」→ `Application.OpenURL`；底部作者与 URL |

### 5.5 敌人/队友标记

| 项 | 结果 | 依据 |
| --- | --- | --- |
| 实时预览可用 | 通过（待实机确认） | `DrawScenePreview` 左栏预览卡，含开关演示与 23m 演示标记 |
| 总开关、热键、刷新配置可见 | 通过 | 左栏：启用、遮挡剔除、标记距离、精确标记；右栏常规/刷新：刷新策略、强制刷新热键、刷新追踪、周期、渐隐 |
| 刷新策略支持始终 / 周期 / 从不 | 通过 | `EnemyPageConfig.RefreshModes` 下拉 |
| 周期与从不状态的关联控件正确禁用或启用 | 通过 | 常规页：`periodDisabled = !on \|\| mode == "始终"` 作用于强制刷新热键；刷新页：`periodEnabled = on && mode == "周期"` 作用于周期/渐隐，`refreshKeyEnabled = on && mode != "始终"` 作用于热键 |
| 14 阵营标记与尸体开关合并为统一矩阵 | 通过 | `DrawEnemyPresetMatrix`：2 列 × 7 行，每行色块 + 名称 + `io.png` 标记开关 + `skull.png` 尸体开关 |
| 阵营支持搜索、全选、清空 | 通过 | 搜索框 `cas_enemy_preset_search`（匹配中文名或键名）；「全选」「清空」经 `SetAllEnemyPresetsVisible` 记录可撤销快照 |
| 高级设置可收起且状态摘要保留 | 通过（形式偏差） | 高级设置收入「高级」标签页，切走即收起；标签栏右侧常驻摘要「尸体 开/关 · 样式 简单/标准」。未做手风琴折叠面板 |

### 5.6 地点 / 物品 / HUD

| 项 | 结果 | 依据 |
| --- | --- | --- |
| 地点预设按任务、撤离、转移、路径点分组 | 通过 | 右栏三组：任务地点（主线剧情/支线）、撤离点/转移点（`DrawPlaceDualRow`：可用 A / 不可用 U 独立开关 + 配色 + 标签）、路径点（锁定行 + 临时路径点） |
| 锁定项显示原因 | 通过 | 路径点行说明「路径点功能暂未开放（锁定关闭）」，开关禁用并标「已锁定」 |
| 物品类别可使用 tab 或分段控件切换 | 通过 | 6 类别 2 列分段（色块 + 名称），切换后下方详情卡展示当前类别 |
| 不可用物品类别显示原因 | 部分通过 | 不可用类别置灰并标「暂不可用」，详情卡与色块禁用；但未展示逐类别的具体原因文案（当前 6 类全部可用，此分支仅作防御） |
| 自定义物品入口明显 | 通过 | 物品页独立「自定义物品配置」入口卡（图标徽标 + 说明 + ›），点击进入自定义物品页 |
| HUD 预览与位置配置入口清晰 | 通过 | 健康状态页左栏 168px 预览 + 说明/归一化坐标；右栏「配置显示位置」按钮 → `StartPositionEdit()` |

### 5.7 自定义物品与弹窗

| 项 | 结果 | 依据 |
| --- | --- | --- |
| 自定义物品列表行高统一 | 通过 | 行高 `U(56f)` |
| 删除有二次确认 | 通过 | 首次点击进入待确认（`_customDeleteId` / `_customDeleteUntil = now + 2.5s`），再次点击才删除并记录 Undo |
| 排序与搜索状态可保留 | 通过 | 排序写入配置 `itemSort`（`config.SortMode`）；搜索词保存在会话字段 `_customFilter` / `_itemSearch` |
| 空列表有空态与新建入口 | 通过 | 空态：图标 + 「暂无自定义物品」/「没有匹配的自定义物品」+ 新建按钮；底部工具条始终有「新建」 |
| 新建弹窗包含目标信息、颜色、搜索结果与范围 | 通过 | 左栏：目标物品名称 / 目标物品 ID / 标记颜色（HEX 输入 + 预览）+ 36 色板；右栏：搜索结果；底部：范围下拉（3 档）+ 搜索框 + 放大镜 |
| 36 色板为 `12 × 3` | 通过 | `col = i % 12; row = i / 12;`，`Swatches.Length == 36` |
| 非法 HEX 禁止保存 | 通过 | `TryAddCustomItem`：`EnemyPageConfig.TryParseHex` 失败则置 `_addColorInvalid = true` 并返回；颜色弹窗中非法 HEX 标红「HEX 格式无效」且 `ApplyColorBuffer` 直接返回不写配置 |
| 颜色保存后关联预览立即更新 | 通过 | 颜色弹窗与新建弹窗均为即时生效：`_colorSet(hex)` 写回配置并 `Save()`，预览与色块同帧读取当前值 |

### 5.8 物品 ID 查询

| 项 | 结果 | 依据 |
| --- | --- | --- |
| 窗口打开后焦点落在搜索框 | 通过（待实机确认） | `OpenQueryWindow` 置 `_queryFocusPending`；`DrawQueryWindow` 中 `GUI.FocusControl("cas_query_input")` |
| Enter 可提交查询 | 通过 | `DrawQueryWindow` KeyDown Return/KeypadEnter → `SubmitQuery()` |
| Esc 可关闭 tooltip 或窗口 | 通过 | `HandleQueryEscape`：tooltip → 设置 → 窗口，顶层 `Draw()` 优先消费 |
| 空字符串与纯空白不会提交 | 通过 | `SubmitQuery` trim 后为空 → 红框 + toast 返回；`ItemQueryCatalog.StartQuery` 同样拒绝 |
| 名称精确匹配排在名称包含匹配之前 | 通过 | rank 0 / 1；离线「电池」首条精确 |
| 名称匹配整体排在 ID 匹配之前 | 通过 | `FinalizeResults` 先写 named 再写 idHits；离线验证 |
| 结果按物品 ID 去重 | 通过 | ID 段跳过 `_jobNameHits.ContainsKey`；`ReadItemIds` 用 `ById` 去重 |
| ID 使用等宽字体 | 通过 | `DsLabel(..., mono: true)` → `UiFonts.GetMono`（Cascadia Code / Consolas / Courier New） |
| ID 完整值可复制或查看 | 通过 | 点击行复制完整 ID 到 `GUIUtility.systemCopyBuffer` + toast「已复制物品 ID」；列宽不足时裁剪显示 |
| tooltip 单例显示 | 通过 | 单一 `_queryTooltipRow`；切换行即替换 |
| 点击外部可关闭 tooltip | 通过 | `MouseDown` 且不在 `_queryTipRect`、不在 `_queryActiveInfoRect`、设置未打开 → 关闭 |
| tooltip 靠近边界自动翻转 | 通过（待实机确认） | `DrawQueryTooltip` 靠底翻转至图标上方，并夹紧在窗口/表格范围内 |
| 长描述可滚动或展开 | 通过 | `WrapQueryText` 按 10px 字号换行；最多显示 9 行，滚轮滚动（`_queryTipScroll`） |
| 空结果态存在 | 通过 | `DrawQueryEmptyState`「未找到匹配物品」 |
| 加载态存在 | 通过 | `JobRunning` → `DrawQuerySkeleton` + 「正在读取多语言名称并查询…」+ footer「正在查询…」 |
| 错误态存在且保留上一次结果 | 通过 | 任务异常只设 `_lastError`，旧 `ResultList` 不清空 → 结果区保留旧结果、footer 显示红字错误；无旧结果时空态显示「查询失败」+ 错误 + 「重试」 |
| 查询范围显示正确 | 通过 | footer 右侧「查询范围：<NameScope>」实时读取 `QueryToolConfig.Current` |
| 查询设置保存后影响下一次查询 | 通过 | 修改即 `Save()`；`SubmitQuery` 每次读取 `QueryToolConfig.Current.IsMultiLanguage` |

### 5.9 位置编辑器

| 项 | 结果 | 依据 |
| --- | --- | --- |
| 隐藏主窗口进入全屏编辑 | 通过 | `StartPositionEdit` / `DrawPositionEditorOverlay`（主窗口隐藏期间整屏覆盖层） |
| 浮动工具条包含取消、完成、撤销 | 通过 | 顶部居中浮动条：`IconClose`（取消）→ `IconCheck`（完成）→ `IconUndo`（撤销，无历史时禁用） |
| 取消恢复原位置 | 通过 | `CancelPositionEdit` 恢复进入编辑时坐标 |
| 完成保存位置 | 通过 | 完成按钮写回配置并保存 |
| 撤销至少支持一步 | 通过 | `_positionUndoStack` 栈式多步（拖动前与方向键微调前均压栈） |
| 支持方向键微调或等效方式 | 通过 | 方向键 4px、Shift 12px，`ClampPosition` 夹紧，压栈可撤销 |
| 安全区与吸附参考线可见 | 部分通过 | 已绘制 5% 安全区参考线（`guide` 白色 7% 透明度）；未实现边缘/中线吸附及吸附参考线 |

### 5.10 性能与稳定性

| 项 | 结果 | 依据 |
| --- | --- | --- |
| 查询不会每次重新解析整个数据库 | 通过 | 基础索引一次性常驻；`StartQuery` 仅内存扫描；多语言每个文件只解析一次并写入 `OtherNames` 缓存 |
| 大量结果使用虚拟列表或分批渲染 | 通过 | `GUI.BeginGroup(rowsRect)` + 仅绘制 `first..last` 可见行；最多 200 条；多语言解析每帧 1 个文件 |
| 页面切换无闪烁 | 通过（待实机确认） | 无异步页面加载；贴图/样式/预览缓存；页面切换无重建延迟 |
| 弹窗与 tooltip 无内存泄漏或重复监听 | 通过 | IMGUI 即时模式，无事件监听器注册；`UiTextures` 缓存键只与尺寸/常量颜色/n/corners 有关，数量有界；`_queryTipLines` 按物品 ID 缓存并随切换替换 |
| 窗口缩放后布局不溢出 | 通过（待实机确认） | 所有尺寸经 `U()`（`_scale`）换算，`_scale` 夹紧在 `[0.85, 1.5]`；`DrawTooltip` 已夹紧到窗口内。无实机多分辨率测试 |
| 无未处理异常导致游戏崩溃 | 通过（待实机确认） | `Draw()` 整体 try/catch，`[界面] 绘制失败` 限频每 5 秒一条；`finally` 复位 `_drawingOverlay` 与 `GUI.color/depth`。待查看 `BepInEx/LogOutput.log` |

### 5.11 交付物

| 项 | 结果 | 说明 |
| --- | --- | --- |
| 代码改动与文件清单 | 通过 | 本报告 §2 |
| 设计令牌与连续曲率实现说明 | 通过 | 本报告 §3 |
| 查询数据源、匹配逻辑与状态流转说明 | 通过 | 本报告 §4 |
| 关键页面截图 | 部分完成 | 实机截图未取得（游戏未运行）。可用视觉参照：`docs/ui-redesign/design-board-A.png`（设计板首屏）、`docs/ui-redesign/rewrite-kit/design-board.html`（浏览器打开可切换 A/B/C 方案与详细信息/查询/设置/敌人四页）、`docs/ui-redesign/rewrite-kit/references/redesign/*.png`。**待实机补 5 张**：详细信息、敌人/队友标记、查询结果态、查询设置、新建配置或颜色弹窗 |
| 清单逐项结果 | 通过 | 本报告 §5 |
| 未完成项、风险与待确认问题 | 通过 | 本报告 §6 |

---

## 6. 未完成项、风险与待确认问题

### 6.1 未完成 / 简化实现

1. **实机验证与截图**：未启动游戏，所有布局/焦点/输入/观感尚未在客户端中确认；5 张关键截图待补。
2. **键盘 Tab 焦点链**：未自建焦点顺序，依赖 IMGUI 默认 Tab 导航（查询窗口内搜索框可用 Enter/Esc/方向键/Space；设置窗口内下拉与开关仅鼠标操作，未做下拉键盘选择）。
3. **颜色弹窗「最近使用颜色」**：交接规范提到的最近使用色未实现；色板为固定 10×4。
4. **颜色弹窗无独立「保存/取消」**：保持旧版即时生效语义（点击面板外或 X 关闭即保留更改，可用撤销回退），与规范中的「保存后更新」表述不同但行为等价（预览同帧更新）。
5. **reduced motion**：`04_DESIGN_TOKENS.json` 的 `motion.reducedMotion` 未处理；仅开关滑块有 0.12–0.18s 过渡，弹窗/页面无入场动画，无额外动效负担。
6. **位置编辑器吸附**：仅有 5% 安全区参考线，未实现边缘/中线吸附。
7. **不可用物品类别原因文案**：只显示「暂不可用」，不展示逐类别原因（目前 6 类全部可用）。
8. **高级设置折叠形式**：用标签页 + 摘要替代手风琴折叠。
9. **B/C 主题与紧凑模式**：按交接包要求未实现。
10. **局部旧样式辅助**：`AddItem` 弹窗左栏标签/底部搜索框、`DrawColorPreview`、位置编辑器浮动条仍用旧 `Style`/`RoundedColor`（圆角已是连续曲率 n=4）；未完全走 `Ds*` 令牌。
11. **0.4.3.0 尚未打包发布 / VT 检查**：`dist/` 最新仍为 0.4.2.x 之前的包；如需要再执行 `package-release.ps1 -Tags SPT5` 与 VirusTotal。
12. **SPT41（Mono）工程**仍停留在 0.3.0A+build.24，未同步本轮改动。

### 6.2 风险

1. **浮层遮罩下的点击穿透**：查询窗口、颜色弹窗、新建弹窗的遮罩为纯绘制，无独立拦截按钮；已通过 `_inputBlocked` 禁用页面按钮/开关/下拉/搜索框，但页面中仍可能有未走守卫的原生 `GUI.Button`/`GUI.TextField`（例如旧辅助绘制的小控件、`NumberInput` 内部输入框）。实机需检查「弹窗打开时点击遮罩区域是否误触底层」。
2. **多语言首次查询的耗时**：每个 Unity 帧解析 1 个约 3 MB 的 locale 文件（共 19 个）。离线实测累计约 373 ms（约 20 ms/帧，19 帧完成），全部在主线程（`ItemQueryCatalog`），在 60 FPS 下每帧可能多占约 1–2 ms 的主线程时间；已按帧限流并缓存 `OtherNames`，后续多语言查询约 8 ms。若实机出现可感知的掉帧，可改为后台线程解析 + 主线程合并。
3. **查询结果截断**：最多 200 条且 ID 段按序取前若干，宽泛查询（如 ID 含 `0`）会命中大量物品；footer 已标注「显示前 200 条」，但用户可能误以为只有 200 条命中（footer 同时显示总数 `LastTotal`）。
4. **TextFaint 对比度**：`#68737E` 对 `#13181D` 为 3.69:1，低于 4.5:1；仅用于占位符、禁用态、极次要说明。如要求所有文字均 ≥ 4.5:1，可改为 `#7C8894`（4.94:1 / 对 Surface2 4.59:1）。
5. **顶栏与查询行高微调**：为对齐令牌将 `DsHeaderH` 由 62 改为 64、查询行高 47→48，页面底部可用高度相应减少 2px；各页以 `_window.yMax - …` 计算底部，静态核对无溢出，但需实机确认敌人页 7 行矩阵（26px 行 + 2px 间距）仍完整显示。
6. **`DsIconButton` tooltip 依赖窗口内 `_window` 夹紧**：若按钮位于屏幕边缘而窗口已贴边，tooltip 会贴在窗口内侧显示，属预期。
7. **贴图缓存无淘汰**：固定分辨率下键集合有界；若用户频繁改变游戏分辨率/窗口尺寸导致 `_scale` 变化，会为每个像素尺寸生成一套贴图并常驻（每套约数百 KB），极端情况下内存缓慢上升。可在后续加「分辨率变化时清空 `sqc:` 前缀缓存」。
8. **即时搜索的触发时机**：失焦触发依赖 IMGUI 焦点名变化；若用户点击的是禁用按钮/空白处（不抢焦点），不会触发失焦查询，需要按 Enter 或再次点击空白区域。实机确认体验是否符合预期。

### 6.3 待确认问题

1. 颜色弹窗是否需要改为「确定/取消」两段式（当前即时生效 + 撤销）？
2. 是否需要「最近使用颜色」与下拉框键盘选择？
3. 是否需要为 B/C 方案或紧凑模式预留切换开关？
4. 查询结果是否需要分页或「加载更多」，而非固定 200 条？
5. TextFaint 是否上调到满足 4.5:1？

### 6.4 实机验证步骤（建议）

1. 用 SPT 启动器启动游戏并进入藏身处，按配置热键打开配置页。
2. 依次查看：详细信息（顺序/摘要条 tooltip）→ 敌人/队友标记（常规矩阵 7 行、刷新页联动置灰、高级摘要）→ 地点 → 物品 → 健康状态 → 自定义物品 → 新建配置弹窗 → 颜色弹窗 → 位置编辑器。
3. 详细信息页点击「查询」：确认焦点在搜索框；输入 `电池` 回车；检查结果、等宽 ID、点击 ⓘ 展开/再点关闭、滚轮、点击行复制；点击齿轮打开设置，切换「多语言」后查询 `battery`（观察骨架加载与结果）；开启「即时搜索」后确认搜索键禁用、输入后点击其他区域自动查询；Esc 逐级关闭。
4. 查看 `D:/01Programs/03Games/09SPT/SPT5/BepInEx/LogOutput.log`，检索 `[物品查询]`（加载索引条数、提交查询、名称查询范围）与 `[界面]`（绘制失败异常），以及 `D:/01Programs/03Games/09SPT/SPT5/CAS_Data/VisionHelper/setup/query.json` 是否生成并保存。

---

## 7. 关联文件

- 更新日志：`CHANGELOG-0.4.3.md`
- 交接包：`docs/ui-redesign/rewrite-kit/`
- 既有示意图：`docs/ui-redesign/current/`（12 张旧 UI）、`docs/ui-redesign/redesign/`（V1/V2 各 4 张）、`docs/ui-redesign/CAS-VisionHelper-UI-Mockups.zip`
- 设计板截图：`docs/ui-redesign/design-board-A.png`
