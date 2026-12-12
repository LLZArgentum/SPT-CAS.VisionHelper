# CAS 视觉辅助 (CAS VisionHelper) — SPT 4.1.6 版

面向 **SPT 4.1.6（客户端 0.16.9.40743，Mono / BepInEx 5）** 的纯客户端视觉辅助模组。
本分支只包含 SPT 4.1.6 版本源码；SPT 5.0.0（IL2CPP）版本见 `main` / `spt5` 分支。

- 插件 GUID：`com.cas.visionhelper`
- 版本：`0.3.0A+build.24`
- 作者：CansolAqr_
- 目标客户端：SPT 4.1.6（0.16.9.40743）

---

## 功能

- **敌人 / 队友标记**：阵营配色、名称 + 距离、可选精确圆点、遮挡剔除、刷新策略（始终 / 周期 / 从不）、标记样式（三角 / 类型图标）；
- **物品标记**：任务物品与自定义物品列表，按类别预设显示与配色，独立遮挡开关与刷新策略；
- **配置界面**：游戏内 F9 打开（可改热键），完全自绘 UI，支持实时预览、颜色弹窗、撤销；
- 所有配置即时生效，写入 `BepInEx/config/com.cas.visionhelper.cfg` 与 `CAS_Data/VisionHelper/setup/*.json`。

> 注：SPT 4.1.6 的客户端 API 中没有任务地点 / 撤离点 / 转移点对象，地点标记页在本分支为占位实现。

---

## 安装

1. 安装 **BepInEx 5 (x64)** 到游戏根目录；
2. 解压发布包，使目录结构为：

```
<游戏根目录>/BepInEx/plugins/CAS.VisionHelper/CAS.VisionHelper.Client.dll
<游戏根目录>/BepInEx/plugins/CAS.VisionHelper/fonts/*.ttf
```

3. 启动游戏，按 `F9` 打开配置界面。

---

## 构建

需要 .NET Framework 4.7.2 目标包与游戏目录下的托管程序集。

```powershell
# 构建 + 部署（默认 D:\01Programs\03Games\09SPT\SPT41）
.\build-spt41.ps1

# 仅构建
.\build-spt41.ps1 -NoDeploy
```

发布打包：

```powershell
.\package-release.ps1            # 生成 dist\CAS.VisionHelper-<版本>-SPT41.zip
```

---

## 目录结构

```
├─ src/CAS.VisionHelper.Client.Mono/   SPT 4.1.6 客户端插件源码（Mono / net472）
├─ assets/                             UI 图标与字体（HarmonyOS Sans）
├─ packaging/                          随发布包分发的安装说明
├─ build-spt41.ps1                     构建 + 部署
└─ docs/                               开发与升级记录
```

---

## 许可

本项目采用 **Apache License 2.0**，完整协议见 [LICENSE](LICENSE)。

第三方资源：

- HarmonyOS Sans 字体：版权归华为所有，使用条款见 `assets/fonts/LICENSE.txt`。

---

## 免责声明

- 本项目仅用于 **单机 / 离线** 的 SPT 环境，**禁止**用于任何官方或在线服务器；
- 使用本模组可能违反部分服务器的规则，产生的一切后果由使用者自行承担；
- 本项目与 Battlestate Games、SPT 团队无任何关联。
