# CAS 视觉辅助 (CAS VisionHelper)

面向 **SP-Tushonka 5.0.0** 的纯客户端视觉辅助模组，使用 BepInEx 6（IL2CPP / .NET 10）加载。
所有标记都绘制在屏幕叠加层上，不改动游戏资源与服务端数据。

- 插件 GUID：`com.cas.visionhelper`
- 版本：`0.4.2.5`
- 作者：CansolAqr_
- 目标客户端：SP-Tushonka 5.0.0（1.3.5.1.48982）

> English: A client-side HUD marker mod for SPT 5.0.0 (BepInEx 6 / IL2CPP). It draws on-screen
> markers for enemies, quest items and locations (quest zones, exfils, transits, waypoints),
> with configurable colors, distance limits, occlusion culling and refresh rules.

---

## 功能

### 敌人 / 队友标记

- 阵营配色（USEC / BEAR / SCAV / RAIDER / ROGUE / BOSS / GUARD / CULTIST / SNIPER / BTR / INFECTED 等），可在页内直接改颜色与显示开关；标记上的阵营名称按 SPT 中文数据（ch.json）的标准译名显示，只写中文（如「拾荒者」「掠夺者」「游荡者」「保镖」「守军」「俄军」「黑色军团」），USEC / BEAR 保留原缩写；
- 名称 + 距离，可选「精确标记」在目标位置画圆点；
- 遮挡剔除：被不透明墙体/地形挡住的目标默认不显示，可单独关闭；
- 标记刷新配置：始终 / 周期 / 从不，支持强制刷新热键、刷新周期与渐隐；
- 标记样式：三角或类型图标（人形/立方体）。
- **显示目标尸体**：可折叠抽屉，总开关独立控制；抽屉内按阵营分别配置显示开关（I/O，控制该阵营尸体标记显示/隐藏）；尸体标记统一使用灰色骷髅头图标（不受标记样式影响），始终参与遮挡判定。

### 物品标记

- **任务物品**：读取进行中任务的条件，自动标记任务所需物品，并按 **主线剧情任务物品 / 支线任务物品** 分类（独立开关与配色，默认 `#FFB347` / `#66E0FF`）；标记分两行显示「归属名 + 物品名」（主线为章节名、支线为任务名）；
- **主线剧情需求物品 / 任务需求物品**：标记虽不是专有任务物品、但被进行中任务要求上交或寻找的普通战利品（如剧情「陨落星辰」的印制电路板、工具、可充电电池，或「燃料短缺」等任务要求的易燃物品）；与任务物品一样按主线剧情与普通任务分成两类，分别拥有独立开关与配色（主线剧情需求默认 `#FFC46B`，任务需求默认 `#7FE08A`）；分两行显示「主线章节名 / 任务名 + 物品名」，多个任务同时要求同一物品时任务名用 ` / ` 连接（主线与支线同时要求也一并列出，颜色取主线剧情类别）；仅匹配未完成的任务条件，不标记货币与专有任务物品；
- **自定义物品**：按物品 ID 添加任意物品标记（支持搜索、颜色、排序）；
- 按类别预设显示与配色，页内直接配置（当前开放主线剧情任务物品、支线任务物品、主线剧情需求物品与任务需求物品，其余类别置灰）；
- 独立的遮挡开关、距离上限、刷新策略与精确标记。

### 地点标记（0.4.0 新增）

- **任务地点**：读取进行中任务的条件，标记要求到达或执行操作（埋放物品、放置信标、指定区域内击杀等）的指定地点；分 **主线剧情任务地点 / 支线任务地点** 两类独立开关与配色（默认 `#FFB347` / `#B070FF`）。主线任务地点显示「章节名 + 剧情目标」，支线任务地点显示「任务名 + 条件条目」；目标条目缺少本地化时该行置空；
- **撤离点**：可用 / 不可用状态各自独立的开关与配色，使用安全出口图标与本地化名称；
- **转移点**：可用 / 不可用状态各自独立的开关与配色，名称读取目的描述（如“前往海关”）；
- **临时路径点**：按热键在脚下记录，再按一次覆盖，只保留最新一个；
- **路径点**：暂未开放，开关锁定关闭；
- 每类地点独立的显示开关与配色，页内预设分组可折叠；
- 同样的距离上限、遮挡剔除、刷新策略、精确标记。

### 辅助 HUD

- **健康状态显示**：左上角“止疼药生效中”倒计时（剩余不足 30 秒数字变红）；
- 可折叠“健康状态预设”：止疼药生效中（镇静）独立开关、显示样式（文字 / 药丸图标，默认图标）；
- 支持拖动配置 HUD 显示位置（淡白色阴影示例 + 顶部取消/完成/撤销浮动条）。

### 配置界面

- 游戏内按 **F9** 打开（可在详细页修改热键），完全自绘 UI，支持实时预览；
- 撤销/返回/关闭侧栏按钮，颜色弹窗带 36 色预设与撤销；
- 所有配置即时生效，无需重启。

---

## 安装

1. 安装 **BepInEx 6 (IL2CPP, x64)** 到游戏根目录；
2. 解压发布包，使目录结构为：

```
<游戏根目录>/BepInEx/plugins/CAS.VisionHelper/CAS.VisionHelper.Client.dll
<游戏根目录>/BepInEx/plugins/CAS.VisionHelper/fonts/*.ttf
```

3. 启动游戏，按 `F9` 打开配置界面。

首次运行会生成 `BepInEx/config/com.cas.visionhelper.cfg`；
界面相关配置（热键、预设、颜色）保存在 `CAS_Data/VisionHelper/setup/*.json`。

---

## 构建

需要 .NET 10 SDK 与 BepInEx 6 的 interop 程序集（放在游戏目录下）。

```powershell
# 构建 + 部署到本机游戏目录（默认 D:\01Programs\03Games\09SPT\SPT5）
.\build.ps1

# 仅构建
.\build.ps1 -NoDeploy
```

发布打包：

```powershell
.\package-release.ps1            # 生成 dist\CAS.VisionHelper-<版本>-SPT5.zip
```

---

## 目录结构

```
├─ src/CAS.VisionHelper.Client/   客户端插件源码（BepInEx 6 / IL2CPP / net10.0）
│  ├─ VisionHelperUi*.cs          配置界面（主界面 / 敌人 / 物品 / 地点 / 预设）
│  ├─ MarkerBehaviour.cs          标记刷新与绘制调度
│  ├─ MarkerPainter.cs            屏幕标记绘制（UI 预览与实战共用）
│  └─ ...
├─ assets/                        UI 图标与字体（HarmonyOS Sans）
├─ packaging/                     随发布包分发的安装说明
├─ build.ps1 / package-release.ps1
└─ docs/                          开发与升级记录
```

---

## 许可

本项目采用 **Apache License 2.0**，完整协议见 [LICENSE](LICENSE)。

第三方资源：

- HarmonyOS Sans 字体：版权归华为所有，使用条款见 `assets/fonts/LICENSE.txt`。

---

## 免责声明

- 本项目仅用于 **单机 / 离线** 的 SPT（Single Player Tarkov）环境，**禁止**用于任何官方或在线服务器；
- 使用本模组可能违反部分服务器的规则，产生的一切后果由使用者自行承担；
- 本项目与 Battlestate Games、SPT 团队无任何关联。
