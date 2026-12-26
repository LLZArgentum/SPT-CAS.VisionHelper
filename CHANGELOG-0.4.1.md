# CAS 视觉辅助 0.4.1 更新日志

适用环境：**SPT 5.0.0 / 客户端 1.3.5.1.48982**（Unity 6000.5.7f1 / BepInEx 6 IL2CPP / .NET 10）

统计范围：自 `0.4.1.0`（2026-12-20）至发布版本 **`0.4.1.4`**。

> 版本号说明：0.4.1.x 版本次位固定为 `0.4.1`，第四位随构建递增（`0.4.1.0` → `0.4.1.4`），发布包版本号为 **`0.4.1.4`**。

![0.4.1 实机效果：森林中的主线剧情 / 支线任务地点标记](assets/changelog-0.4.1.jpg)

> 实机截图（森林）：任务地点标记按主线剧情 / 支线任务分别配色，显示「章节名 / 任务名 + 目标条目」两行信息与距离。

---

## 一、新增功能

### 1. 任务地点追踪重写（0.4.1.0）

- **解锁「任务地点」开关**：从固定关闭改为默认开启（`QuestEnabled` 默认 `true`，移除读取配置时的强制关闭）；「路径点」仍锁定关闭。
- 任务地点不再依赖不可靠的 `QuestLocationObjectsController`，改由新的 **`QuestLocationResolver`** 读取玩家 `QuestBook` 中状态为 `Started` 的任务及其条件：
  - **到达 / 操作地点**：`ConditionVisitPlace`、`ConditionLocationTrigger`；
  - **埋放物品 / 放置信标**：`ConditionLeaveItemAtLocation`、`ConditionPlaceBeacon`；
  - **指定区域内击杀等动作**：`ConditionInZone`（通常与 `Kills` 等同属一个 `ConditionCounterCreator`，取父条件描述）；
  - 同时递归处理 `ConditionCounterCreator.Conditions` 与 `Condition.ChildConditions` 内嵌子条件。
- 场景锚点匹配：
  - 按 `zoneId` / `target` 匹配 `EFT.Interactive.TriggerWithId`（`QuestTrigger` / `PlaceItemTrigger`）；
  - 同时索引 `EFT.Quests.QuestLocationObject`（按 ID 以及 `cond:<ConditionId>` 兜底）；
  - 触发器索引每个战局只扫描一次，任务地点结果每 0.75 秒重建。
- 新增 `[任务地点]` 诊断日志，输出进行中任务数、剧情任务数、章节数、模板数、条件数、区域/触发器/任务对象/标记数、条件键与未匹配项。
- 地点标记预览示例改为任务地点真实目标示例。

### 2. 任务条件读取修复与任务物品归属（0.4.1.1 ~ 0.4.1.4）

- **修复任务条件读取**：旧逻辑读取 `quest.Conditions[Started]` 对进行中任务恒为空（0 条条件）；改为从 `quest.Template.Conditions`（`ConditionsDict`）按状态段读取（`Started` / `AvailableForFinish` 等），并保留运行时条件表兜底。
- 从 `FindItem` / `HandoverItem` / `CompletableItem` 等物品条件建立 **物品模板 ID → 归属任务** 映射，任务物品标记在物品名上方新增一行归属信息。
- 任务物品改由每局从全部任务模板构建的 **全局物品映射** 判定归属（扫描所有状态段，包括 `AutoStart` / `AvailableForStart`），剧情章节尚未开始时剧情物品也会正确归入主线剧情。
- 物品标记统一为两行：
  - 第一行：**归属名**（主线剧情为章节名，支线任务为任务名）；
  - 第二行：**物品名**。
- 同一物品被多个任务需要时，优先显示具体章节名 / 任务名，避免被泛化的“主线剧情 / 支线任务”覆盖；最多合并两个归属名。
- 未匹配到归属的任务物品会输出 `[任务物品] 未匹配归属：名称 template=…`（每局最多 6 条）便于排查。

### 3. 主线剧情 / 支线任务分类（0.4.1.2 ~ 0.4.1.4）

#### 主线剧情识别

- 章节任务通过 `QuestChapter` / 子任务 `MainQuest` 识别，并叠加完整模板映射：
  - 直接读取 `ConditionalTemplatesStorage.GlobalQuestTemplates` 与 `_profileQuestTemplates` 各自集合的 `_templates`，枚举全部任务模板（不再依赖返回不全的 `GetAllQuestTemplates()` 接口，同时保留 API 兜底）；
  - 章节模板判定放宽为 `IsMainQuest` 或 `IconURL` 含 `chapters_icon`，结合本地化名与条件形状（条件段仅 `ConditionQuest` / `Level` / `CompletableItem` 且至少一条 `Quest`）；
  - 通过 `ConditionQuest.target` 递归建立「章节 → 子任务」映射，并叠加运行时 `QuestChapter.GetSubQuests`；
  - 补充剧情专用商人 `67f7af56c117b6140af2a607` 发布的任务一律视为主线剧情。
- 新增区域 / 条件 ID → 章节 反查表：用于触发章节开始的辅助任务（如 `achiv_plane`、`chapter_labyrinth_start_visit`）显示真实章节名，而不再统一显示泛化的“主线剧情”。

#### 地点标记信息

- **主线剧情任务地点**：第一行章节名，第二行剧情目标；
- **支线任务地点**：第一行任务名，第二行对应任务条件条目；
- 条件文本优先读取 `QuestTemplate.Localization`（按当前语言 / `ch` / `en` 候选查找），过滤 MongoID、条件目标原值、`xxx_yyy` 内部 ID 与键名；没有可用本地化时该行**置空**，不显示原始 ID；
- 无法解析出名称时回退标题为“主线剧情” / “支线任务”（不再是“任务地点”）。

#### 主线 / 支线独立开关与配色

- **地点预设拆分**：
  - 新增「主线剧情任务地点」：`StoryQuestEnabled` / `StoryQuestColor`，默认颜色 `#FFB347`；
  - 「支线任务地点」：沿用 `QuestEnabled` / `QuestColor`，默认颜色 `#B070FF`；
  - 两类地点标记使用各自颜色绘制，可分别开关；`place.json` 读取时自动补齐新字段。
- **物品预设拆分**：
  - 原 `RaidQuestItem` 拆为「主线剧情任务物品」`StoryQuestItem`（默认 `#FFB347`）与「支线任务物品」`SideQuestItem`（默认 `#66E0FF`），各自独立开关与颜色；
  - 标记颜色按物品归属自动选用主线 / 支线类别颜色；
  - `ItemPresetVersion` 升级至 3：旧 `RaidQuestItem` 的开关与颜色迁移给支线任务物品，主线任务物品默认开启并使用默认色，旧键随后移除；其余 `FindInRaid` / `Wishlist` / `Kappa` 类别保持置灰不可用。
- 地点页预设行由 5 行调整为 6 行，预设分组高度同步调整。

---

## 二、改动与优化

### 配置与迁移

- 版本号进入 `0.4.1.x`：`csproj` 的 `Version` / `InformationalVersion` 与 `Plugin.PluginVersion` 同步递增至 `0.4.1.4`。
- `place.json` 新增 `StoryQuestEnabled`、`StoryQuestColor` 字段；旧 `QuestEnabled` / `QuestColor` 作为支线任务地点配置继续使用。
- `item.json` 新增 `StoryQuestItem` / `SideQuestItem` 类别预设并自动完成 v3 迁移。
- 地点标记开关“任务地点”已解锁；路径点仍在读取配置时强制关闭。
- README 与打包内 README 同步更新任务地点、任务物品分类说明与排错条目。

### 诊断与日志

- `[任务地点]` 日志新增 `剧情任务=`、`章节=`、`模板=`、`物品映射=`、`条件键=` 等字段，并在 `未匹配=` 中列出未能匹配到场景锚点的区域/条件与归属名。
- 任务物品未匹配归属时输出 `[任务物品] 未匹配归属：…`。

---

## 三、修复

- 修复进行中任务的地点条件始终读取为空，导致任务地点无标记的问题（改读 `Quest.Template.Conditions`）。
- 修复任务地点 / 任务物品标记第一行直接显示“任务地点”、任务物品不显示所属任务的问题。
- 修复未开始章节的子任务无法映射章节名，导致剧情地点 / 物品被误判为支线的问题（全模板章节映射 + 每局全局物品映射）。
- 修复章节触发地点（如 `achiv_plane`、`chapter_labyrinth_start_visit`）只显示泛化“主线剧情”的问题（区域 / 条件反查章节）。
- 修复剧情物品在章节未开始时被当作支线任务物品、章节开始后才变为主线的问题（改为按全部任务模板构建全局归属映射）。
- 修复同一物品多任务归属时被泛化名称覆盖的问题（具体章节名 / 任务名优先）。
- 修复任务地点预览示例与说明仍为旧任务物品内容的问题。

---

## 四、版本记录

| 版本 | 主要变化 |
|---|---|
| `0.4.1.0` | 解锁任务地点开关；重写任务地点追踪（QuestBook 条件解析）；任务地点示例与文档更新 |
| `0.4.1.1` | 修复任务条件读取（`Quest.Template.Conditions`）；任务物品标记显示所属任务；`QuestLocationObject` 条件 ID 兜底 |
| `0.4.1.2` | 主线剧情 / 支线任务分类；主线显示章节名 + 剧情目标；任务物品拆为主 / 支线独立开关与配色；物品两行显示归属与物品名 |
| `0.4.1.3` | 全模板章节映射、剧情商人判定、全状态段物品映射、回退标题调整、未匹配诊断 |
| `0.4.1.4` | 直接读取 `ConditionalTemplatesStorage` 全量模板；章节触发点反查真实章节；每局全局物品映射；地点预设拆分为主线 / 支线任务地点独立开关与配色 |
