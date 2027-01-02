# 0.4.5.0 验收记录

版本：`0.4.5.0`（DLL 439,296 字节，SHA256 `bb055d4eb077176101f689946e4ac67a2020b97eb88589768ce3e4050f28a30a`，Release 0 警告 0 错误）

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
