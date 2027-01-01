# 森林（Woods）低帧率调查与优化建议（2027-01-01）

> 调查时用户正在森林对局中（21:37 开战，22:00 左右仍在局内），以下数据均为对局进行中实时采样，未打断游戏。

## 一、机器与当前设置

| 项 | 实测值 |
| --- | --- |
| CPU | Intel Core i5-12450H（4 性能核 8 线程 + 4 能效核，8 核 12 线程，H 系列 45W 移动版） |
| 内存 | 16 GB（2×8 GB DDR4-3200 双通道），Windows 11 LTSC 26100 |
| 显卡 | NVIDIA RTX 3050 Laptop 4 GB（驱动 32.0.16.1062）+ Intel UHD 核显（Optimus） |
| 磁盘 | C/E：三星 MZVL2512HCJQ 512G NVMe；D：金百达 KP230 Pro 1T NVMe（全 SSD，游戏在 D 盘） |
| 电源 | 高性能方案；`GameDVR_Enabled=1`（Xbox 后台录制开着）；HAGS 未显式开启；Defender 实时保护关闭；当前会话非管理员 |
| 分页文件 | C 16 GB + D 2.9 GB + E 10 GB（提交上限 47 GB） |

当前画质配置（`SPT_Runtime/user/sptSettings/Graphics.ini`）**已基本是性能最低档**：1920×1080 全屏、阴影/贴图低、云低、可见度 400、LOD 2、SSAO 最快、SSR 关、AA 关、超采样关、垂直同步关、高雾/草阴影/DLSS/FSR/Reflex 全关、帧率上限 85。`Game.ini`：FOV 50、`AutoEmptyWorkingSet=true`、`EnableHideoutPreload=true`。

## 二、对局中实时采样

| 指标 | 实测 | 解读 |
| --- | --- | --- |
| 帧数（CAS 模组 10 秒统计） | 152–557 帧 / 10 秒 ≈ **15–55 fps**，波次刷新后最差（150–250），后期部分窗口 400–550 | 「均帧不到 20」主要出现在进图/刷怪阶段，波动很大 |
| GPU 利用率 / 显存 | 22%–65%，显存 3006 / 4096 MiB，65–70°C，38–53 W | **显卡不是瓶颈**（还有余量，但 4 GB 显存已用 3 GB） |
| 总 CPU 负载 | 40%–50%（各核心 17%–76% 不均） | 不是全核吃满；塔科夫主线程 + 内存抖动型瓶颈 |
| 物理内存 | 可用仅 **422–800 MB** / 16 GB；`EscapeFromTarkov` 私有提交 **16.0–16.2 GB** | 严重内存不足 |
| 缺页 / 磁盘读 | **27,239 次/秒** 缺页、**1,242 pages/s 读入**（≈5 MB/s） | 玩的时候系统一直在把内存页换进换出 → 卡顿与 CPU 开销 |
| 磁盘占用 | 空闲 98% | 不是因为磁盘本身慢，而是内存不够导致换页 |

后台内存大户（对局时）：WorkBuddy-app 9 个进程合计 **4.3 GB**、DeepSeek Harness 1.0 GB、WeChatAppEx 0.8 GB、哔哩哔哩 0.8 GB、cloudmusic 0.6 GB、NVIDIA Overlay 0.4 GB、Steam++ 0.4 GB、node 0.4 GB、HipsDaemon(火绒) 0.4 GB、wallpaper64 等。

## 三、发现的根因（按影响排序）

### 1. CAS 视觉辅助自身：每 3 秒一次全场景扫描导致 170–260 ms 卡顿尖峰

性能日志（`性能日志=true`）中每个 10 秒窗口都有：

```
帧=168~333 帧时/峰=1.2~4.9 / 170~260 ms  候选=55~76 ms/s  遮挡=0.4~8 ms/s  OnGUI=8~29 ms/s  目标=19~28
```

- `帧时/峰` 是本模组 `Update()` 的每帧平均/单帧峰值耗时。峰值 **170–260 ms 每 10 秒窗口必现**。
- 来源：`MarkerBehaviour.RefreshTransitPoints()` 每 3 秒调用
  `Object.FindObjectsOfType<EFT.Interactive.TransitPoint>(true)` 遍历整个场景（含未激活对象），
  森林这种大地图一次约 150–250 ms，3 次/10 秒 ≈ 450–750 ms → 正好对应「候选 55–76 ms/s」与「峰值 170–260 ms」。
- 其余时间 `Update()` 平均 1.2–4.9 ms/帧（20–50 fps 下相当于 3–8% 帧时间），`OnGUI` 8–29 ms/s。

**修复（0.4.3.2）**：转移点改为每局只扫描一次并缓存对象引用（可用性仍读实时状态），首次为空时最多补扫 3 次、间隔 20 秒；`QuestLocationResolver` 重建间隔 0.75 s → 1.5 s 降低 GC 压力。预计把「候选」从 ~60–75 ms/s 降到 <15 ms/s，并消除 170–260 ms 的周期性长卡顿。

### 2. 16 GB 内存被游戏 + 后台程序挤爆

游戏私有提交 16 GB，其余程序（WorkBuddy 4.3 GB、浏览器/微信/B 站/云音乐等）把物理内存占满，可用内存长期 <0.8 GB，对局中每秒 2.7 万次缺页、1,240 页换入 → 这是平均帧低、1% low 差和卡顿的基础原因。

**做法**：玩游戏时关闭 WorkBuddy（或至少退出工作区窗口）、浏览器（B 站/TapTap/Edge）、微信/WeChatAppEx、网易云音乐、Steam++、NVIDIA 叠加层、壁纸引擎 wallpaper64、PowerToys 等，目标留出 ≥4 GB 可用内存；并把游戏窗口/系统调整到不常切出（切出会触发 `AutoEmptyWorkingSet` 后重新加载纹理）。分页文件保持系统管理即可（C 盘 16 GB 已经在 NVMe 上）。

### 3. 缩略图缓存宿主（dllhost.exe）持续吃掉 1.28 个核心

`PID 21480 DllHost.exe /Processid:{AB8902B4-...}`（缩略图缓存宿主，CLSID = Thumbnail Cache Class Factory），加载了 `PowerToys.SvgThumbnailProviderCpp.dll`、`PhotoMetadataHandler.dll`，采样时持续占用 **8.4%–10.7% 总 CPU（≈1.0–1.3 个核心）**，累计 CPU 时间 9,300+ 秒，还伴随每秒数百次磁盘读。通常由资源管理器打开包含大量 SVG/图片的文件夹触发（如 `docs/ui-redesign`、`is_exp` 等）。

**处理**：已结束该进程（之后未自动重生）。若再次出现：`任务管理器 → 结束 "COM Surrogate(dllhost.exe)"`，或关闭资源管理器里的图片文件夹、PowerToys 里关闭 SVG 缩略图、把大图片目录设为"不生成缩略图"。

### 4. 服务端在森林刷了更多 bot（主要 CPU 压力来源）

本次森林开局日志（`SPT_Runtime/user/logs/spt/spt20270101.log`）：

- `BD-AllMaps woods：恢复原版刷新基线 BotMax 23→35、+6 个 Season01 刷新点、+3 波 pmcBotBlackDivSeason（escort 1,1,2,2,3，delays 25/450/1200 s）`，`IgnoreMaxBots=true`；
- `KORD BREACH bot.json: maxBotCap.woods=23`，被 BD-AllMaps 提到 35，外加最多 9 个 BlackDivision 精英（带 `BDPatrolFallback` 的巡逻合成逻辑，单位越多 AI 开销越大）；
- 对局日志里 `/client/game/bot/generate` 每隔约 1 分钟就有一次（波次持续注入）。

每个 bot 的 AI/动画/渲染都会压在主线程上，减少刷怪人数是提高森林帧数**最直接**的非画质手段（改完需重启 SPT 服务端才生效）：

| 方案 | 改法（先备份） | 代价 |
| --- | --- | --- |
| A. 森林关闭 BD 精英波次 | `SPT_Runtime/user/mods/BlackDivisionAllMaps/config/woods.json` → `"Enabled": false`（森林回到 KORD 的 BotMax 23，不再有 3 波精英） | 森林里不再有黑团精英小队 |
| B. 降低 bot 上限 | `SPT_Runtime/user/mods/KORD BREACH/db/configs/bot.json` → `maxBotCap.woods` 由 `23` 改为 `16~18`（需先做 A，否则会被 BD 恢复为 35） | 森林敌人变少 |
| C. 只减波次/护卫 | 在 A 之外把 `woods.json` 的 `Waves`、`EscortAmount` 调小（保留 BD 但少刷） | 保留 BD 但数量减少 |

### 5. 非画质类系统/驱动优化

- **DLSS / FSR 性能档**：现在全关、原生 1080p 渲染（GPU 只用 20%–65%，但显存 3.0/4.1 GB 偏紧、GPU 尖峰会拉高帧时间）。不追画质可直接开 DLSS「性能」或「超性能」（内部分辨率 960×540 / 853×480），能降显存与 GPU 尖峰；或干脆 1600×900 / 1280×720 全屏。
- **NVIDIA Reflex**：`Graphics.ini` 里 `NVidiaReflex=Off`，建议改 On（降低输入延迟，几乎不耗性能）。
- **NVIDIA 控制面板**（针对 `EscapeFromTarkov.exe`）：电源管理模式=最高性能优先；低延迟模式=开（或超高）；纹理过滤质量=高性能；线程优化=开；垂直同步=关。
- **Windows**：设置 → 系统 → 屏幕 → 显示卡 → 默认图形设置，开启「硬件加速 GPU 计划」（需重启）；关闭「Xbox Game Bar / 捕获后台录制」（当前 `GameDVR_Enabled=1`）；系统 → 系统 → 电源，把电源模式拉到「最佳性能」。
- **CPU 亲和性（已实测）**：i5-12450H 是 4P+4E。把 `EscapeFromTarkov.exe` 的亲和性限制在 P 核（`ProcessorAffinity=0xFF`，线程 0–7）后，随后几个 10 秒窗口为 411/386/557/525 帧，改前为 321–426 帧，未变差（样本受对局进程影响，仅供参考）。可用 `任务管理器 → 详细信息 → 设置相关性` 或 Process Lasso 固化；对局中已临时设置，重启游戏后失效。
- **减少标记开销**（可选）：如果你的标记不需要全部显示，可在配置页关掉暂时用不到的类别（例如「任务需求物品」两类、自定义物品），减少扫描目标数；`性能日志` 在不需要排查时保持开启也只会每 10 秒写一行日志，不影响帧数。

### 6. 其他模组观察（非主要瓶颈，按需处理）

- **Oracle 5.0**：`启用绘制=false`（绘制总开关关闭）；战利品/尸体/绊雷/愿望单扫描协程常驻，但只在绘制开启时才会大量输出，当前影响小；不用时建议用配置关闭。
- **AmandsSense（Sense）**：`启用感知=OnText`、`常开模式=false`，按 F 才触发感知，平时开销低。
- **DynamicMaps**：仅打开地图界面时渲染，平时影响小。
- **Font Replacer**：本次启动产生 **6,102 条** Unity 警告 `Unable to add characters to font asset [DON'T USE! SimSun-Chinese SDF] because the provided character list is Null or Empty`（刷屏、写日志），不影响帧率；如嫌日志大可以换字体包或关闭该插件的某个字体槽。
- **SkipperExtendedFix** 已生效（每帧 FindObjectsOfType 已关闭）。

## 四、本次已执行 / 待生效

| 项 | 状态 |
| --- | --- |
| 结束缩略图缓存 dllhost 21480（占 1.3 核） | 已执行，未重生 |
| `EscapeFromTarkov.exe` 亲和性限制到 P 核 0xFF | 已临时设置（当前对局生效，重启失效） |
| CAS 视觉辅助 0.4.3.2（转移点扫描每局一次 + 任务重建 1.5 s） | 已编译并后台等待：当前对局退出后自动替换插件 DLL，下次启动生效 |
| 森林刷怪配置（方案 A/B/C） | 待确认（需重启服务端） |
| DLSS/Reflex/GameDVR/HAGS/后台程序 | 建议项，见上 |

## 五、复测方法

重启游戏后进入森林，查看 `BepInEx/LogOutput.log` 中的 `[性能]` 行，预期：
- `帧时/峰` 峰值从 170–260 ms 降到几十 ms 内；
- `候选` 从 55–76 ms/s 降到 15 ms/s 以下；
- 同时用 `nvidia-smi --query-gpu=utilization.gpu,memory.used --format=csv` 观察 GPU 占用；用任务管理器看可用内存与缺页。

## 六、2027-01-01 22:20 已应用的设置（DLSS / Reflex）

按用户决定：森林刷怪配置不改；DLSS、Reflex 已通过游戏内设置界面实际修改并保存（备份 `SPT_Runtime/user/sptSettings/Graphics.ini.bak-20270101-before-dlss-reflex`）。

`Graphics.ini` 最终差异（仅 3 项）：

| 键 | 修改前 | 修改后 |
| --- | --- | --- |
| `NVidiaReflex` | `Off` | `On`（游戏内显示「开启」） |
| `DLSSMode` | `Off` | `Balanced`（游戏内显示「均衡」） |
| `DLSSEnabled` | `false` | `true` |

- 说明：先按 `Performance` 手写 INI 时被游戏归一化为「均衡」；在游戏「设置 → 图像」中确认「性能」「极致性能」两档在 1920×1080 下为灰显不可选，可选最高性能档为「均衡」（内部渲染 1280×720，再超分到 1920×1080）。DLSS 预设保持 `M`，抗锯齿随 DLSS 自动锁定为关闭（灰显）。
- 截图：`docs/perf-2027-01-01/graphics-dlss-reflex.png`（图像设置页：NVIDIA DLSS 均衡、DLSS 预设 M、NVIDIA Reflex 低延迟 开启）。
- 其余画质项未动（垂直同步关、整体可见度 400、LOD 2、纹理/阴影低、体积光关、SSR 关、HBAO 最佳性能、各向异性过滤关、锐化 0、帧上限 85 未取消限制）。
- 系统项（HAGS、GameDVR、NVIDIA 控制面板、后台程序）未由脚本修改，操作位置见交付说明。
