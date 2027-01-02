# 海关 / 街区 低帧率调查（2027-01-02）

调查对象：SPT 5.0.1 客户端（1.3.5.1.48982），本机 i5-12450H（4P+4E / 12 线程）+ 16 GB 内存 + RTX 3050 Laptop 4 GB。
用户现象：海关平均约 30 帧，但会成段掉到约 10 帧，同时 LSFG（Lossless Scaling 帧生成）失效、CPU 看起来占满；街区平均也只有约 30 帧。
说明：**本次调查只做只读采样，没有改动任何游戏 / 模组 / 系统配置**。

## 一、采样对象

- 对局：海关（服务端日志 `已生成地点bigmap`），本地时间约 09:20:37 进图、09:48:59 结束，共约 28 分钟；期间游戏一直由用户正常运行，未中断。
- 数据来源：
  1. 模组 0.4.3.2 的 `[性能]` 日志（每 10 秒：帧数、Update 耗时、候选 / 遮挡 / OnGUI 耗时、目标数、射线数）→ 164 个对局窗口；
  2. 6 分钟逐秒采样（`docs/perf-2027-01-02/customs-samples-6min.csv`）：总 CPU、逐核峰值、EFT / LosslessScaling CPU、可用内存、交换区使用、EFT 工作集 / 私有提交、GPU 利用率 / 显存 / 温度 / 功耗 / 频率、各进程 CPU；
  3. 75 秒 CPU 性能计数器（`% Processor Performance`、处理器频率）；
  4. Windows 系统 / 应用事件日志、SPT 服务端日志、BepInEx / EFT 客户端日志、各模组配置；
  5. GPU 进程内存计数器（专用 / 共享显存）。

## 二、对局帧率概况（海关）

| 指标 | 数值 |
|---|---|
| 10 秒窗口数 | 164（约 27 分钟） |
| 平均 / 中位帧率 | 24.6 / 25.1 fps |
| 最高（窗口均值） | 42.5 fps |
| ≥ 30 fps 的窗口 | 64 / 164（39%） |
| < 20 fps 的窗口 | 54 / 164（33%） |
| ≤ 16 fps 的窗口 | 41 / 164（25%） |

帧率不是均匀的 30，而是**成段的 30–42 与成段的 10–16 交替**（例：第 26–40 窗口连续约 150 秒只有 8–15 帧；第 51–81 窗口连续约 5 分钟维持 30–41 帧；第 83–100 窗口再次连续约 3 分钟 9–16 帧）。街区同样出现平均约 30 的情况，符合“同一机制在不同地图上的表现”。

## 三、关键发现

### 1. 游戏工作集每 61–64 秒被整体清空一次（最主要线索）

6 分钟逐秒采样中，EFT 工作集（WS）出现 5 次断崖式下降，间隔高度规律：

| 时刻 | 清空前 WS | 清空后 WS | 当时可用内存 |
|---|---|---|---|
| 09:42:20 | 1,823 MB | 678 MB | 1,294 → 1,965 MB |
| 09:43:21 | 2,733 MB | 633 MB | 607 → 766 MB |
| 09:44:25 | 1,646 MB | 654 MB | 2,007 → 2,367 MB |
| 09:45:25 | 1,809 MB | 368 MB | 2,102 → 2,276 MB |
| 09:46:28 | 1,706 MB | 507 MB | 2,110 → 2,371 MB |

- 间隔分别为 61 / 64 / 60 / 63 秒；清空后 EFT 工作集只剩 0.37–0.68 GB（对一个正在跑 3D 战局的游戏来说极低），随后再缓慢涨回 1.6–2.7 GB，接着再次被清空。
- **私有提交并不下降**：整个采样期 EFT 私有提交稳定在 **18,322–18,658 MB**（16 GB 物理内存装不下），说明清掉的只是物理工作集，页面被赶回分页文件 / 压缩内存，随后需要重新换入。
- 可用物理内存全程在 **467–2,766 MB** 之间大幅波动。清空发生时常常正是可用内存较低的时候（例如 09:43:21 清空时可用仅 766 MB，前几秒只有约 525 MB）。
- 早期另外测到 **缺页 24,970 次/秒、页输出 2,560 页/秒、页读入 229 页/秒** —— 系统在持续换页。
- 低帧窗口与这套循环高度对应：当可用内存低时，工作集被清空后的“重新换入”需要几十秒，期间帧率长期停在 10–20；当清空后可用内存较充裕（如 09:44:25 清空后升到 2.3 GB 以上）或工作集刚被重建起来时，帧率会回到 30–40 fps。
- **谁在清空？** 见第六节：确认是 **Process Lasso 15.0.2.18 的「智能内存整理（SmartTrim）」**。它的日志 `C://ProgramData//ProcessLasso//logs//processlasso.log` 中每条 `EscapeFromTarkov.exe [80] 整理` 的时间戳（09:42:18、09:43:21、09:44:23、09:45:25、09:46:28…）与上表的工作集断崖逐秒对应；配置 `SmartTrimIntervalMins=1` 让整理约每 62 秒运行一次。所有客户端插件 DLL 均不含 `EmptyWorkingSet` / `SetProcessWorkingSetSize` 调用。先前猜测的游戏内 `AutoEmptyWorkingSet`（`Game.ini` 中仍为 `true`）不是这些每分钟清空的执行者。

### 2. 后台内存占用把 16 GB 挤满

采样时各进程私有提交（MB）：

| 进程 | 私有提交 | 备注 |
|---|---|---|
| EscapeFromTarkov.exe | 18,366 | 工作集仅 0.5–2.7 GB（其余被换出） |
| WorkBuddy-app.exe × 8 | 3,504 | 助手本体 |
| SPT.Server.exe | 842 | 服务端 |
| cloudmusic.exe × 3 | 752 | 网易云音乐 |
| HipsDaemon.exe | 419 | 火绒安全 |
| LosslessScaling.exe | 413 | 帧生成 |
| NVIDIA Overlay.exe × 5 | 403 | NVIDIA 叠加层 |
| dwm.exe | 372 | 桌面窗口管理器 |
| wallpaper64.exe | 267 | 壁纸引擎 |
| explorer / 其他 | ~269 | |

16 GB 物理内存里，EFT 之外的开销合计约 6–7 GB（含系统 / 内核），EFT 自身私有提交 18 GB+，可用内存只剩 0.5–2.7 GB，这是每次清理后换入代价高、低帧持续时间长的直接原因。

### 3. 4 GB 显存已经被 EFT + Lossless Scaling 占满

- 对局期间显存（nvidia-smi `memory.used`）：**3,297–3,418 MiB / 4,096 MiB**（80–83%），整个对局还在缓慢上涨（3,306 → 3,418 MB）。
- GPU 利用率与功耗：
  - 30–40 fps 窗口：GPU 80–98%，功耗 55–69 W → **好阶段 GPU 已接近满载**（其中包含 LSFG 生成帧的开销）；
  - 10–20 fps 窗口：GPU 52–73%，功耗 36–56 W → 显卡在“等”，不是算力不够。
- 显存计数器（主菜单时读取）：Lossless Scaling 占 **305 MB 专用显存**（另有 35–46 MB 共享）；EFT 专用 ≈ 2.8 GB，并且已经使用 **272 MB 共享系统内存**作为显存后备（还有 19 MB 挂在核显 LUID 上）。对局中显存更高时，这种“显存溢出到内存”只会更多——等于在本来就紧张的 16 GB 内存上再压一块。
- 6 分钟采样里，LSFG 进程 CPU 平时占 0.2–0.5 核，但内存低谷时（09:42:58，可用内存 661 MB）跳到 **88%** 单核，同时帧数跌至 12 → 与用户看到的“LSFG 失效、CPU 有一核/整体飙高”一致：是内存 / 显存压力把 LSFG 的抓取与生成拖垮，而不是 LSFG 单独导致游戏变慢。
- GPU 温度 65–75 °C，GPU 频率 1,912–2,010 MHz，未出现降频或驱动复位；Windows 系统事件日志无 nvlddmkm 错误 / 过热降频 / 资源耗尽记录。

### 4. CPU 不是持续瓶颈，但清理瞬间会冲高

- 6 分钟采样中总 CPU 平均 32–76%，EFT 占 220–390%（即 2.2–3.9 个线程），好 / 坏窗口的平均值几乎一样（好 285% / 坏 271%），逐核峰值平均 72–74%。单核瞬时最高到 88–95%，总 CPU 瞬时最高到约 84–95%（例如清理 / 回收瞬间），这解释了任务管理器里看到的“CPU 占满”，但它不是整段低帧的持续瓶颈。
- 75 秒 CPU 性能计数器：`% Processor Performance` 111–134%，处理器频率 2,177–2,291 MHz，没有与掉帧同步的明显降频；电源计划为「高性能」，12 线程全部可用，进程优先级 Normal。

### 5. 与模组 / 刷怪无关的部分

- **CAS 视觉辅助不是原因**：本局 164 个窗口里 Update 平均 **0.61 ms/帧**（最大窗口均值 2.79 ms）；6 分钟采样 36 个窗口中，候选平均约 7 ms/s（正常窗口 5.0–10.4 ms/s，仅 09:47:25 那一个与 507 ms 全局卡顿同帧的异常窗口为 57.4）、遮挡 0.7–11.7 ms/s、OnGUI 10.4–52.8 ms/s，合计不足 0.03 核；低帧窗口的开销反而更低（候选 6.7 vs 好窗口 7.3 ms/s）。唯一一次 507 ms 的 Update 峰值出现在系统整体抖动的那一帧，属于受害者。
- **Black Division（BD）相关不是掉帧触发者**：`BDPatrolFallback` 日志在对局内约 296 行，但 BD 小队活跃的窗口（SquadChase/SquadFollow 等大量日志）帧率普遍 30–41；日志活动与帧率相关系数 +0.24，低帧窗口反而几乎没有 BD 决策日志（世界变慢 → AI tick 与日志都变少）。
- 其他日志：EternalCycleClient 的 `[ECC]` 放置区进出日志约 304 行 / 局、DynamicMaps 仅打开地图界面时加载、Oracle 叠加层只在焦点切换时输出，均无与掉帧同步的活动峰值。
- 没有安装中的模组调用 `EmptyWorkingSet`；`Smoothie5`（性能优化 v0.1.1）只做主循环节流 / 动画降频等优化，本次未发现它导致该问题的证据（可留作后续 A/B 项）。

### 6. 街道（街区）为什么也约 30 帧

- 街区本身是 SPT 地图中物体 / 战利品 / AI / 寻路负载最重的一张图，且本机是 16 GB 内存 + 4 GB 显存，属于该图的低配下限。
- 本局服务端配置：`BlackDivisionAllMaps/config/tarkovstreets.json` → `Enabled=true`、`Waves=4`、`EscortAmount="4,4,5"`、`IgnoreMaxBots=true`、`RestoreVanillaSpawn=true`；`KORD BREACH/db/configs/bot.json` → `maxBotCap.tarkovstreets = 24`、`bigmap = 26`（海关另加 BD 3 波、2–3 人护卫）。这些额外 AI 增加 CPU / 内存压力，但按上面的日志相关性，它们不是“掉到 10 帧”的触发原因。
- 街区的地图 / 纹理体量更大，显存与内存更容易触发同样的“清理 → 换入”循环；所以平均 30 帧属于此硬件下可解释的表现，而偶发 10 帧更可能与内存清理 / LSFG + 显存溢出有关。

## 四、建议（按性价比排序）

1. **在 Process Lasso 中关闭「智能内存整理」，或至少把游戏 / LSFG / SPT.Server 加入其排除项**（详见第六节）。这是每分钟清空游戏工作集的直接执行者；也可以在游戏内关闭「自动清理内存」作为额外保险，但目前没有证据表明它在战局内起作用。改完进海关后看 `BepInEx/LogOutput.log` 的 `[性能]` 帧数是否不再出现成段 10–16，以及任务管理器里 EFT 工作集是否不再每分钟掉到 0.5 GB 以下。
2. **进图前释放内存（目标可用 ≥ 4 GB）**：退出 WorkBuddy（本体约 3.5 GB，关闭会结束当前助手会话）、网易云音乐（约 0.75 GB）、壁纸引擎、NVIDIA 叠加层（约 0.4 GB）以及多余浏览器 / 后台程序；长期最彻底的办法是把内存升到 32 GB。
3. **处理 4 GB 显存超卖**：先**关闭 Lossless Scaling 帧生成**做一次对照（4 GB 卡上 EFT 已占 3.3–3.4 GB，LSFG 还要再占约 0.3 GB，主菜单就已出现 272 MB 共享显存溢出）。若仍想用 LSFG，可降低分辨率（1600×900 或 1280×720）或降低显存占用后再开；它在当前配置下正是最先被内存 / 显存压力打失效的一环。
4. **（可选，之后再做）降低刷怪压力**：把 `BlackDivisionAllMaps` 的海关 / 街区 `Waves` 或 `EscortAmount` 调小 / 关闭，`KORD` 的 `maxBotCap.bigmap` / `tarkovstreets` 适当下调；可减少 CPU 与内存基线，但按本次数据它不是 10 帧掉帧的主因。
5. **若按 1–3 处理后仍有低帧**：再 A/B 关闭 `Lossless Scaling` 的 WGC 抓取 / 换用其他捕获 API、在 `Smoothie5` 里打开「记录性能统计」抓长帧、或临时移出 `BDPatrolFallback`（beta）做对照。

## 五、尚未做的验证

- 尚未改动任何设置（截至 2027-01-02 10:00，Process Lasso 的智能内存整理仍在每约 62 秒整理一次，包括停在主菜单的 EscapeFromTarkov.exe）；「关闭智能内存整理后工作集是否停止每分钟清空、帧率是否回升」需修改配置后进一局海关实测。采样器可复用（`C:/Users/LLZ_Argentum/AppData/Local/Temp/perfmon/mon.py`，参数为采样秒数）。

## 六、2027-01-02 10:00 追查结果：元凶是 Process Lasso 的智能内存整理

用户提示本机装有 Process Lasso。检查确认正在运行 Process Lasso 15.0.2.18（Pro，安装于 `D://01Programs//01Tools//23ProcessLasso//Process Lasso`，核心服务 `ProcessGovernor` 常驻，安装时间 2027-01-01 22:33:57），数据目录 `C://ProgramData//ProcessLasso`（配置 `config\prolasso.ini`、日志 `logs\processlasso.log`）。

### 6.1 直接证据：日志时间戳与工作集断崖逐秒吻合

Process Lasso 日志中的「智能内存整理」记录与 6 分钟逐秒采样对照：

| Process Lasso 日志（`EscapeFromTarkov.exe` 整理） | 采样中的 EFT 工作集（MB） |
|---|---|
| 09:42:18 已恢复 1,326 MB，工作组原为 1,825 MB → 现在 499 MB | 09:42:16=1,813 → 09:42:18=1,823 → 09:42:20=678 |
| 09:43:21 已恢复 2,017 MB，2,740 → 723 MB | 09:43:19=2,733 → 09:43:21=633 → 09:43:23=860 |
| 09:44:23 已恢复 1,394 MB，1,888 → 493 MB | 09:44:12=1,700–1,772 → 09:44:24=654–1,882 |
| 09:45:25 已恢复 1,404 MB，1,819 → 414 MB | 09:45:24=1,809 → 09:45:25=368 → 09:45:27=518 |
| 09:46:28 已恢复 1,344 MB，1,766 → 422 MB | 09:46:27=1,706 → 09:46:28=507 → 09:46:30=582 |

- 该日志文件从 2027-01-01 22:33:58（安装）开始记录，至 2027-01-02 09:57:54 已累计整理 `EscapeFromTarkov.exe` **205 次**；整理事件间隔中位数 **61–62 秒**（范围 57–66 秒），与采样到的 61/64/60/63 秒完全一致。
- 每次整理都发生在 `processgovernor.exe` 的「智能内存整理完成」事件之前，同一次通常还整理了 `WorkBuddy-app.exe`、`SPT.Server.exe`、`QwenWorkCN.exe` 等 WSS 超过 196 MB 的进程。
- 对局窗口 09:20:42–09:49:36 内，**29 次智能内存整理全部执行了动作，每轮都整理了 EFT**：单次回收 648–5,570 MB（中位 1,823 MB），累计 **58.5 GB**；整理前 EFT 工作集中位 2,423 MB，整理后中位仅 493 MB。进图那一刻（09:20:42）一次回收 5,570 MB（6,565 → 994 MB）。
- 即使现在停在主菜单，EFT（PID 2520）仍被每分钟整理一次：09:51:41 1,888→184 MB、09:52:43 1,748→474 MB、09:57:54 1,409→409 MB。

### 6.2 相关配置（`C://ProgramData//ProcessLasso//config//prolasso.ini`）

```ini
[MemoryManagement]
SmartTrimIsEnabled=true          ; 启用智能内存整理
SmartTrimWorkingSetTrims=true    ; 整理工作集
SmartTrimClearStandbyList=false
SmartTrimClearFileCache=false
SmartTrimExclusions=             ; 排除列表为空（游戏未被排除）
SmartTrimAutoMinimumRAMLoad=65   ; 内存负载达到 65% 才自动触发 —— 战局里长期高于此值
MinimumProcessWSSInMb=196        ; WSS 超过 196 MB 的进程都会被整理
SmartTrimIntervalMins=1          ; 每 1 分钟执行一次
```

### 6.3 Process Lasso 的其他行为（均非本次掉帧主因）

- **ProBalance**：对 `EscapeFromTarkov.exe` 共触发 3 次临时降优先级（`[44] ProBalance 暂时降低了进程优先级`）：2027-01-01 22:39:45→22:39:56（11 秒）、22:40:07→22:48:18（8 分 11 秒，进程转入前台后结束）、2027-01-02 09:25:52→09:25:54（2 秒）。本次海关对局中仅 09:25:52 的两秒，不在 6 分钟采样的低谷时段；但切到后台时游戏可能被降为低于正常优先级，建议一并排除。另 `spt.server.exe`（08:31:59–08:32:02）与 `qwenworkcn.exe` 也被短暂抑制过。
- **电源计划**：`[GamingMode] GamingModeEnabled=false`；仅 2027-01-01 22:39 因 Epic Online Services（`eosbootstrapper.exe` / `eosoverlayrenderer-win64-shipping.exe`）的默认请求短暂切到 Bitsum Highest Performance 又切回高性能。当前活动方案为「高性能」，本次对局期间没有电源计划切换。
- **CPU 亲和性 / 优先级 / 限制规则**：`[ProcessDefaults]` 的 `NamedAffinities`、`DefaultPriorities`、`DefaultAffinitiesEx`、`CPUThrottles`、`CPULimitRules`、`WatchdogRules2` 均为空。当前 EFT 优先级 Normal、亲和性 `0xFFF`（全部 12 线程）。没有发现 Process Lasso 限制游戏 CPU 的证据。
- **LosslessScaling.exe 也被整理过 3 次**：22:42:06（314→13 MB）、23:12:06（201→14 MB）、08:27:05（276→14 MB）—— 帧生成进程的工作集被清空同样可能导致瞬时抓帧卡顿 / 失效，应一并排除。

### 6.4 处理方案

- **方案 A（推荐）**：关闭 Process Lasso 的智能内存整理。GUI：Process Lasso 主界面 →「选项」→「智能内存整理」→ 取消「启用智能内存整理」（或进入「智能内存整理选项...」取消勾选「启用智能内存整理」/「清理工作集」并确定）。也可直接改配置：把 `[MemoryManagement]` 的 `SmartTrimIsEnabled=true` 改为 `false`，然后重启 `ProcessGovernor` 服务（或重启 Process Lasso）。
- **方案 B（保留 SmartTrim，只排除游戏相关进程）**：调用同一处「智能内存整理选项...」→「配置排除项...」（或主界面右键进程 →「从智能内存整理中排除」），加入 `EscapeFromTarkov.exe`、`LosslessScaling.exe`、`SPT.Server.exe`（如不希望助手被打断，再加 `WorkBuddy-app.exe`）。
- **不推荐仅调阈值**：把 `SmartTrimIntervalMins` 调大只能降低整理频率（卡顿依旧、间隔变长）；调高 `SmartTrimAutoMinimumRAMLoad` 在 16 GB 机器跑 EFT 时基本仍会触发（内存负载长期高于 65%）。
- **ProBalance**：建议在「选项 → ProBalance → 配置排除项」中加入 `EscapeFromTarkov.exe`（以及 `LosslessScaling.exe`），避免切后台时被降优先级；即便不改，其影响也远小于 SmartTrim。
- **预期**：关闭后 EFT 工作集将不再每分钟从 1.5–6.5 GB 跌到 0.4–0.7 GB，省去每分钟一次的大规模换页与重新换入；但由于 16 GB 物理内存对 EFT 的 15–18 GB 提交仍然吃紧，释放后台内存（WorkBuddy / 云音乐 / 壁纸引擎 / NVIDIA 叠加层）与 4 GB 显存压力（LSFG）仍是配套项。

## 七、2027-01-02 11:29 商人访问场景 5 fps 事件（SmartTrim 排除项漏掉 EscapeFromTarkov.exe）

用户报告在「商人访问场景」内帧率仅 5、LSFG 不工作。11:31–11:37 只读取证：

- **帧率**：模组 `[性能]` 窗口（按每行时长反推时刻）：11:27:40 仍 75.5 fps → 11:27:50 起进入商人场景后 42–53 fps → 11:28:50 25.4 → **11:29:00 起持续 4.1–5.8 fps（约 5.1）**；12:34 把游戏切到前台实测 26 秒仍为 4.6–5.2 fps，说明不是后台降频（当前前台已恢复为 WorkBuddy）。
- **Process Lasso 配置（11:30 读取）**：`SmartTrimExclusions=workbuddy-app.exe,spt.server.exe,losslessscaling.exe` —— **唯独没有 escapefromtarkov.exe**。用户 10:14 手动修改配置时同时加入了 `DefaultPriorities=escapefromtarkov.exe,high`、`DefaultAffinitiesEx=escapefromtarkov.exe,0,0-7`、`AutomaticGamingModeProcessPaths=escapefromtarkov.exe`；当前 EFT 优先级 High、亲和性 0xFF（8 个 P 核线程）。
- **SmartTrim 仍在只整理 EFT**：10:07–11:36 共整理 EFT 80 余次（每 ~61 s 一次）；商人场景期间 11:28:21（3,206→281 MB）、11:29:23（2,662→157 MB）、11:30:24（957→141 MB）、11:31:26（340→140 MB）、11:32:27（344→133 MB）、11:33:29（328→142 MB）、11:34:30（677→434 MB，部分回收）、11:35:32、11:36:33……每次「已整理 1 个进程」，即只有 EFT 一个进程被整理。
- **内存**：EFT 私有提交 20,996 MB（21 GB，16 GB 物理内存装不下），工作集仅 140–800 MB；逐秒采样（`docs/perf-2027-01-02/trader-scene-samples.csv`，11:31:36–11:32:16）WS 246→331 MB 缓慢回升（约 2.4 MB/s），可用内存 2.6–3.0 GB。11:28:21 的整理（WS 3.2 GB→281 MB）发生在进入商人场景的加载过程中，随后 11:28:50 帧率 25、11:29:00 起跌到 5 fps；此后每分钟整理让 WS 无法重建到场景所需规模。
- **CPU 并非整机占满**：总 CPU 32–55%（12 线程），P 核 0–7 负载约 70/50/60/21/66/6/63/5%，E 核 8–11 仅 20–28%。EFT 占约 185–215%（≈1.9 核），集中在两个线程：tid 24724（无名、AboveNormal、开机即存在、约 88% 单核）与 tid 25112 `UnityGfxDeviceWorker`（约 84%）；`Unity Main Thread`（tid 5796）仅 4.7% 且处于等待；tid 22044（Highest，11:13 创建）8%。
- **GPU / 磁盘**：nvidia-smi 报 51–68% / 27 W / 2,032 MHz / 2,538 MB（Good 阶段为 55–69 W），但 Windows `GPU Engine` 计数 EFT 3D 引擎仅约 7%，磁盘读 53 KB/s、Pages Input 13/s（软缺页 26.8k/s）——显卡与磁盘均在等待，瓶颈在 EFT 的 CPU 侧渲染线程。
- **LSFG**：LosslessScaling.exe（PID 21204）运行中，但在游戏于前台的 26 秒采样里 CPU 恒为 0.0%（未在生成帧）；它未被 SmartTrim 整理（已在排除列表）。停止出帧与基础帧率仅 5 的时点一致。
- **日志**：5 fps 期间（11:30 之后）客户端除 CAS `[性能]` 外几乎无任何行；无 mod 报错/刷屏；CAS 帧时 0.00–0.06 ms/帧、OnGUI 0.0–0.2 ms/s，非本模组。进入商人场景时（window 1166/1172）有 `assortment updated`、`sceneLoaded`、AnimSeqPlayer 字幕/口型动画日志；`VendorScenePresets` 相关 NullReference 仅出现在 window 130/866/1107（更早的商人场景尝试），本次 11:29 前后没有出现。11:27:50 帧率从 75 降到 42–53 与进入场景/播放对话吻合，但对话日志 11:29:51 后已停止，5 fps 持续存在。
- **结论**：最直接且已确证的异常是 Process Lasso SmartTrim 排除列表漏掉了 EscapeFromTarkov.exe，导致进入内存需求更高的商人场景时 EFT 工作集被每分钟清空到 140–430 MB（私有提交 21 GB），游戏陷入换页/重建工作集的停滞；这与海关一局的根因相同且更极端（本轮只整理 EFT 一个进程）。需用户把 `escapefromtarkov.exe` 加入 SmartTrim 排除项（或关闭 SmartTrim）后退出/重进商人场景验证；若排除生效、工作集恢复至数 GB 后仍为 5 fps，则再排查商人场景本身（UnityGfxDeviceWorker / 无名的 AboveNormal 线程自旋）及模组因素。`DefaultPriorities=escapefromtarkov.exe,high` 与 `DefaultAffinitiesEx=escapefromtarkov.exe,0,0-7` 施加的 High 优先级与 8 线程亲和性目前看不是原因（当时核心并未满载、E 核闲置）。
