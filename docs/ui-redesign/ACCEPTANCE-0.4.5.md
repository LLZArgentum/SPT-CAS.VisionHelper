# 0.4.5.3 验收记录（0.4.5 系列）

版本：`0.4.5.3`（DLL 448,000 字节，SHA256 `f67fffc8101ec2bfa2525ab4524ca1408e0351a010006269248ba01887b7f0ce`，Release 0 警告 0 错误；0.4.5.0 起依次追加：物品管理器结果行物品图标与名称分类配色 → 任务物品拆分 + [任务]/[技术] 前缀 + 非战局点击穿透修复 → [剧情] 前缀 + 任务物品改为紫色 + 第四位构建号按轮次进位）

本版本包含三项新功能（另含 0.4.4.0 的「任务管理」）：

1. **标记含目标物品的容器**（支线任务需求物品 + 自定义物品）
2. **「风火轮」只标记有效地点**
3. **「物品ID查询工具」→「物品管理器」**：复制 ID / 生成（邮件 / 战局内掉落）

---

## 一、标记含目标物品的容器

| 项 | 实现 |
|---|---|
| 开关位置 | 任务管理每行：主开关左侧的箱子图标按钮（`box.png`，tooltip「标记含目标物品的容器（箱子）」）；自定义物品配置每行：颜色块与显示开关之间的箱子图标按钮 |
| 默认值 | 全部关闭：`required_quests.json` 新增 `ContainerEnabled`（默认空）；`custom_items.json` 每个物品新增 `ContainerVisible`（默认 `false`） |
| 依赖关系 | 需先打开该任务的主标记开关 / 该自定义物品的显示开关；主开关关闭时箱子按钮置灰不可点 |
| 标记 | 命中容器时**只标记容器本身**：图标强制 `box.png`（不受简单/标准样式影响）；支线任务容器沿用「任务需求物品」配色与「任务名 / 物品名」两行标签，多个任务要求同一物品时任务名用 ` / ` 合并；自定义物品沿用自定义配色与名称 |
| 性能 | 每局只调用一次 `FindObjectsOfType<LootableContainer>(true)` 建立索引（实测 169 个容器，87.9–167ms，仅开关开启时执行）；之后每 0.2 秒刷新节拍只在 24 个/拍的预算内重读玩家附近容器（近 0.9s / 远 2.2s 重扫，超出距离直接清空缓存）；开关全关时不索引、不扫描 |
| 遮挡 | `Occlusion.HasLineOfSight(camPos, point, ignoreRoot)`：忽略容器自身及其子物体的碰撞体，避免射线停在容器外壳上被误判为遮挡 |

**实机验证（工厂，`LogOutput.1.log`）**

```
[容器标记] 已索引场景容器 169 个（耗时 167.0ms）
[VisionHelper] [容器标记] 命中 1 个容器（已扫描 24/169，有物品 22，上限 400m）；支线任务需求物品 27 种 / 自定义物品 2 种。
[VisionHelper] [容器标记] 命中 3 个容器（已扫描 48/169，有物品 41，上限 400m）；...
```

- 24 个容器中 22 个读到物品，说明 `ItemOwner.RootItem → Containers → IContainer.Items` 递归读取有效；
- 开关 UI 持久化验证：任务管理点击箱子开关 → `required_quests.json` 写入 `"ContainerEnabled": ["59675d6c86f7740a842fc482"]`；自定义物品点击 → `custom_items.json` 写入 `"ContainerVisible": true`；
- 实机截图：`evidence-0.4.5/03_task_manager_container_toggle.png`、`04_custom_item_container_toggle.png`、`07_container_markers_raid_crop.png`（青蓝色立方体 +「任务名 / 物品名」的两行标记）。

## 二、「风火轮」只标记有效地点

- `QuestLocationResolver` 新增 `CollectFailLeaveZones(template)`：读取任务模板 `Conditions[EQuestStatus.Fail]` 中的 `LeaveItemAtLocation` / `PlaceBeacon` 的 `zoneIds`；
- 进行中条件收集完成后，剔除 zoneId 命中 Fail 区域集合的 `RawTask`（并同步扣减 `zoneConditionCount`），每局每任务只记录一次日志；
- 「风火轮」（`673f4e956f1b89c7bc0f56ef`）的 `AvailableForFinish` 中 `Wrong_wheels` 被剔除，只保留 `Btr_wheels`；续篇「风火轮 - 再次出发」本身只有 `Btr_wheels`。

**实机验证（进入工厂战局时，任务已在进行中）**

```
[任务地点] 已剔除会导致任务失败的无效区域：风火轮（673f4e956f1b89c7bc0f56ef） zone=Wrong_wheels
```

## 三、物品管理器

- 标题 / 副标题 / 详细信息页第三行 / 快捷入口统一改名「物品管理器」；日志前缀 `[物品管理器]`；
- 结果行布局：`物品名称 | 物品 ID | 数量输入框 | 生成（plus.png） | 复制 ID（file.png） | 描述（info.png）`；
- 行点击只选中 / 收拢 tooltip，**不再复制 ID**；只有「复制 ID」按钮写入剪贴板；
- 数量输入框：只保留数字、限制 4 位（1–9999）、去前导 0；为空 / 0 时失焦自动回退为 1；
- **非战局**（主菜单 / 藏身处）：`TryPrepareMail` 在主线程读取 `TarkovApplication.Session.GetPhpSessionId()`、`_backendUrl` 与 `core.json` 的 Commando 配置，随后在独立后台线程用 `SPTushonka.Common.Http.Client.PostAsync("/client/mail/msg/send", …)` 发送 `spt give <模板ID> <数量>`；窗口每帧轮询任务结果并显示 toast；
  - 修复：直接在 Unity 主线程 `.GetAwaiter().GetResult()` 等待 SPTushonka 的 `PostAsync` 会因同步上下文死锁卡死界面，改为纯 .NET 独立线程后正常；
  - 实机验证（主菜单）：搜索无菌绷带 → 生成 ×1 → toast「已通过 spt give 发放到邮箱：无菌绷带 ×1」，日志 `err=0 响应={"err":0,"errmsg":null,"data":"6723fd51c5924c57ce0ca01e"}`（截图 `05_give_mail_toast.png`）；另测试 GP币 ×150 同样返回 err=0；
- **战局内**：`ItemFactory.CreateItem(NextId, templateId, null)` 创建物品并按 `StackMaxSize` 拆组；先 `ObjectsFactory.LoadBundlesAndCreatePools(PoolsCategory.Raid, AssemblyType.Local, [Prefab, UsePrefab], JobYieldPriority.Immediate, null, CancellationToken.None)` 加载模型 bundle（异步挂起 + `TickPendingRaidSpawn` 每帧推进），完成后 `GameWorld.ThrowItem(item, player, pos, Quaternion.identity, zero, zero, true, true, 0f)` 在玩家位置上方 1.0m 处生成；
  - 兜底：战局内 `ClientBackendSession._profileUpdaters` 为空（`count=0`），此时用 `ObjectsFactory.CurrentItemTemplates` 直接构造 `new ItemFactory(templates)`；
  - 上限：单次最多 200 个物品对象（非堆叠物品按数量、可堆叠按组数计算），超出提示减少数量分批；
  - 实机验证 1（可堆叠）：GP币（`StackMaxSize=100`）×150 → 拆 2 组（100 + 50）→ `已在战局内生成 GP币 ×150（2 组，堆叠上限 100）`，`ThrowItem` 全部返回非空（截图 `06_raid_spawn_gpcoins.png`）；
  - 实机验证 2（不可堆叠）：无菌绷带 ×3 → 3 组 ×1 → `已在战局内生成 无菌绷带 ×3（3 组，堆叠上限 1）`。

## 四、单元测试要点（兼容旧配置）

- 旧 `custom_items.json` 缺少 `ContainerVisible` 时反序列化为 `false`；
- 旧 `required_quests.json`（`Version: 1` 只有 `Disabled`）加载时自动补 `ContainerEnabled: []` 并写回 `Version: 2`；
- 测试期间临时改动的 `required_quests.json` / `custom_items.json` 已恢复为用户原状态（无任何容器开关开启）。

## 五、证据文件

`docs/ui-redesign/evidence-0.4.5/`

| 文件 | 内容 |
|---|---|
| `01_item_manager.png` | 物品管理器窗口（改名 + 新列布局） |
| `02_item_manager_row_zoom.png` | 结果行放大：数量 / + / 文件图标 / ⓘ |
| `03_task_manager_container_toggle.png` | 任务管理箱子开关开启态 + tooltip |
| `04_custom_item_container_toggle.png` | 自定义物品配置的箱子开关（关闭行置灰） |
| `05_give_mail_toast.png` | 非战局 spt give 成功 toast |
| `06_raid_spawn_gpcoins.png` | 战局内 GP币 ×150 生成成功 toast（2 组） |
| `07_container_markers_raid_crop.png` | 战局内容器标记（箱子图标 + 两行标签） |
| `08_item_manager_icons_story.png` | 物品管理器搜索「文件」：金色剧情及任务物品 + 游戏物品图标 |
| `09_item_manager_story_zoom.png` | 「文件」结果行放大：图标、金色名称 |
| `10_item_manager_tech_blue.png` | 搜索「反光太阳镜」：蓝色技术物品 + 图标 |
| `11_item_manager_tech_zoom.png` | 技术物品结果行放大 |
| `12_item_manager_general_white.png` | 搜索「绷带」：白色一般物品 + 图标 |
| `13_item_manager_keys_many_icons.png` | 搜索「钥匙」（276 条 / 显示前 200 条）：图标按需加载、金/蓝混排 |
| `14_item_manager_raid_icon.png` | 工厂战局内物品管理器：GP币图标正常显示 |
| `15_item_manager_story_and_task.png` | 搜索「文件」：剧情物品金色（#1156 项目规格文件），任务物品白色 + `[任务]` 前缀（保险文件夹等） |
| `16_item_manager_tech_and_task_zoom.png` | 搜索「钥匙」放大：`[技术] 钥匙`（蓝）与 `[任务] 14-4 KORD 站点 K.Arshavin 钥匙卡 (受损)`（白） |
| `17_config_ui_blocks_main_menu_click.png` | 主菜单打开配置页后点击「逃离塔科夫」按钮位置，背景主菜单未被触发 |
| `18_item_manager_story_prefix_quest_purple_zoom.png` | 搜索「文件」放大：`[剧情] #1156 项目规格文件`（金）与 `[任务] 0013/0022/0031 号保险文件夹`（紫） |
| `19_item_manager_purple_quest_blue_tech.png` | 搜索「钥匙」：`[技术] 钥匙`（蓝）与 `[任务] 14-4 KORD 站点 K.Arshavin 钥匙卡 (受损)`（紫） |
| `20_version_0.4.5.3.png` | 详细信息页版本摘要条：模组版本 `v0.4.5.3`、打包时间 `2027/01/02-15:00:00` |

## 六、结果行物品图标与名称分类配色（0.4.5 补充，不进位）

### 1. 物品图标（物品名左侧）

- 参考 Oracle 物品实例管理器（`ItemViewFactory.LoadItemIcon(item, 1, false)` → `icon.Sprite.texture`，按 `TemplateId` 缓存 `Texture2D`）；
- 本模组只有模板 ID：`ItemSpawner.CreateTemplateItem` 用 `ItemFactory.CreateItem(NextId, templateId, null)` 创建只读 `Item`（不进入背包 / 世界，不写玩家数据）；战局内 `_profileUpdaters` 为空时用 `ObjectsFactory.CurrentItemTemplates` 兜底构造 `ItemFactory`；
- 加载顺序：先 `LoadItemIcon(item, 1, false)` 同步取缓存图标；为空则调用 `GetItemSpriteAsync(item, 1)` 异步加载 / 生成（`ItemIconProvider` 只在 OnGUI `Repaint` 事件推进，每帧最多推进一步）；异步失败再尝试一次 `LoadItemIcon(item, 1, true)` 强制生成；仍失败则记录一次警告并显示箱子占位图标；
- 只缓存 `Texture2D` + 精灵 UV（不长期持有 `ItemIcon` / `Sprite`），贴图被卸载（伪 null）时自动重建；结果表行高不变，行首新增 34 设计单位圆角图标底板；
- 实机（主菜单）：搜索「文件」异步生成 64×64、64×127 图标正常绘制；搜索「钥匙」时 276 条（显示前 200 条）逐行异步加载，4 秒内当前可见行全部出图，滚动到的新行按需加载；同步命中日志：`物品图标同步命中：543be5e94bdc2df1348b4568（64×64，耗时 3.0ms）`；
- 实机（工厂战局）：搜索 GP币（`5d235b4d86f7742e017bc88a`）图标正常显示（截图 `14_item_manager_raid_icon.png`）。

### 2. 物品名称分类配色（含后续修正）

`ItemQueryCatalog` 加载时流式捕获 `items.json` 的 `_props.QuestItem`，并读取 `handbook.json`（Categories 父子关系 + Items 收录与所属分类）建立根分类映射。

> 首次实现时把图鉴「任务物品」整类与 `QuestItem` 标记都算作金色，导致 261 个旧任务物品全部金色；按用户反馈修正为：金色只保留给剧情文件 / 磁带类（笔记 / 录音带 / Battle Pass 文件 / 隐藏撤离点物品），旧任务物品改为白色并以 `[任务]` 标注，技术物品保持蓝色并加 `[技术]` 标注。

| 分类 | 判定 | 颜色 / 前缀 |
|---|---|---|
| 一般物品 | 图鉴收录且不属于剧情 / 任务类的物品 | 白色 `#F2F5F7`，无前缀 |
| 剧情物品（文件、磁带等） | 图鉴根分类为 笔记 / 录音带 / [!] Battle Pass 文件 / 隐藏撤离点物品 | 金色 `#FFCC5C`，名称前加 `[剧情] ` |
| 任务物品 | 图鉴根分类为「任务物品」，或其余 `_props.QuestItem = true` 的物品（旧任务道具，未收录进图鉴的 QuestItem 也归入此类） | 紫色 `#C792EA`，名称前加 `[任务] ` |
| 技术物品 | 未被 `handbook.json` `Items` 收录的模板（内衬、破片、容器模板等，含 158 个 Node 条目） | 蓝色 `#66B8FF`，名称前加 `[技术] ` |

- 加载统计日志：`已加载物品索引 6060 条（一般 4963 / 剧情 121 / 任务 264 / 技术 712）`；
- 实机验证：
  - 搜索「文件」→ 第 1 行「[剧情] #1156 项目规格文件」金色带 `[剧情]` 前缀（剧情·笔记），第 2–5 行「[任务] 0013 / 0022 / 0031 / 0048 号保险文件夹」紫色带 `[任务]` 前缀（图鉴「任务物品」）；
  - 搜索「反光太阳镜」→ `[技术] 反光太阳镜 (白色 / 绿色 / 蓝色)` 蓝色带 `[技术]` 前缀；
  - 搜索「绷带」→ 军用绷带、无菌绷带白色无前缀；
  - 搜索「钥匙」→ `[技术] 钥匙`（蓝，未收录进图鉴）与 `[任务] 14-4 KORD 站点 K.Arshavin 钥匙卡 (受损)`（紫，QuestItem 标记）同屏；其余普通钥匙白色无前缀；
  - 版本号：`0.4.5.3`（0.4.5 系列的第四位构建位按轮次递增；面板版本摘要条显示 `v0.4.5.3`，日志 `CAS 视觉辅助 v0.4.5.3 … 已加载`）。

## 七、修复：非战局中配置页点击穿透到游戏 UI

- 原因：配置界面是 IMGUI（`OnGUI`）绘制，自身消费事件并不会阻止 uGUI 的 `EventSystem + StandaloneInputModule` 把同一次鼠标点击继续派发给后面的游戏界面；原有 `InputManager.Update / FixedUpdate` 拦截只冻结战局内游戏输入，主菜单 / 大厅等非战局界面的 uGUI 点击不受影响；
- 修复：新增 Harmony 前缀补丁 `UiInputBlockPointerPatch`（`UiInputBlockPatch.cs`），在 `UnityEngine.EventSystems.StandaloneInputModule.Process` 执行前判断 `VisionHelperUi.IsOpen`，界面打开期间直接跳过输入派发；`Plugin.InstallGameStartPatch` 通过 `AccessTools.Method` 单独安装并记录失败日志；关闭配置界面后自动恢复；
- 兼容：配置界面纯 IMGUI，不依赖 EventSystem，因此自身按钮、搜索框、滚轮、键盘输入不受影响；需在 csproj 增加 `UnityEngine.UI.dll`（interop，`Private=false`）引用；
- 实机验证（主菜单）：
  - 日志：`战局入口补丁已安装：GameWorld.OnGameStarted；界面输入拦截已安装（InputManager + StandaloneInputModule）`（无安装失败警告）；
  - F9 打开配置页（详细信息页），点击坐标 (958, 595)——该位置正是主菜单「逃离塔科夫」按钮所在，背景主菜单保持不动（截图 `17_config_ui_blocks_main_menu_click.png`），配置页内「查询」按钮等点击正常；
  - F9 关闭配置页后再次点击 (958, 595)，正常进入角色选择界面，说明输入派发已恢复。
