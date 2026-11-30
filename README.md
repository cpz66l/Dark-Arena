# Dark Arena

Dark Arena 是一个用 Unity 制作的 Windows 2D 俯视角战斗 Demo，也是一次历时五天的独立 Agent 协作项目。用鼠标转动手电与枪口，在黑暗的竞技场中利用掩体和翻滚应对近战与远程敌人，拾取补给并清完三波。生命或电量耗尽会结束对局。

## 运行

1. 在 Unity Hub 中添加本仓库目录，使用 **Unity 2022.3.62f3c1** 打开。项目采用 C#、URP 2D 和 Unity Input System，目标平台为 Windows x86_64。
2. 打开 [MainMenu.unity](Assets/Game/Scenes/MainMenu.unity) 并进入 Play Mode。主菜单可以开始普通对局、继续已保存的对局或进入压力测试。
3. 如需导出 Windows 客户端，在 Build Settings 选择 Windows x86_64，启用并依次排列 `MainMenu`、`Arena`、`StressArena`。

| 操作 | 输入 |
| --- | --- |
| 移动 | WASD 或方向键 |
| 瞄准、转动手电 | 鼠标移动 |
| 射击 | 鼠标左键单击，消耗背包中的步枪弹药 |
| 翻滚 | 空格。有移动输入时沿移动方向翻滚，原地时沿瞄准方向翻滚 |
| 打开或关闭背包 | Tab |
| 更换电池 | 低电量时按 E，消耗背包中的一枚电池 |
| 暂停或恢复 | Esc |
| 拾取 | 接触掉落物或补给 |

## 2026 年 11 月五天开发历程

| 日期 | 实际完成 |
| --- | --- |
| 11 月 26 日 | 搭建 2D 工程和竞技场，接入移动、鼠标瞄准、翻滚与角色动画，在射击动画的出弹帧发射弹丸。 |
| 11 月 27 日 | 接入统一伤害、受击反馈和弹丸对象池，完成近战、远程敌人与随机波次，扩展迷宫并限制镜头范围。 |
| 11 月 28 日 | 建立 Excel 物品与掉落配置，接入 30 格背包、堆叠和敌人掉落，实现手电耗电、换电及耗尽结算。 |
| 11 月 29 日 | 完善 HUD、弹药消耗与地图补给，连接主菜单、暂停和结算，使用 SQLite 保存和继续普通对局。 |
| 11 月 30 日 | 增加满包拾取提示和 100／500／1000 压测档位，实测逐怪 A* 与共享反向寻路。完成压测菜单、主菜单音乐、固定窗口的 Windows Release、演示录制与交付。 |

弹药最终统一由背包管理。射击动画到了出弹帧才实际扣弹，HUD 直接读取背包数量。掉落物按真实入包数量扣减，装不下的余量留在场地。

压测初版在千敌聚集时，玩家会被怪群挡住。为让玩家能沿路线跑动，压测场景给玩家的碰撞器排除了敌人实体层。墙体阻挡和攻击判定继续生效。

## 配置、存档与源码

- [物品与掉落配置源表](ConfigSource/DarkArena物品与掉落配置.xlsx) 包含 `Items` 和 `Loot`。修改后，在 Unity 通过 **Tools → Dark Arena → 导入物品与掉落配置** 更新运行时的 [ItemLootCatalog.asset](Assets/Game/Configs/ItemLootCatalog.asset)。
- 从进行中的普通局通过暂停菜单返回主菜单或退出游戏时，SQLite 保存单局快照。重启后选「继续游戏」可恢复位置、波次、背包格子和数量等状态。开始游戏或重开会开启一局新对局。
- Windows 存档位置为 `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Dark Arena\arena_run.db`。`run_save` 表记录单槽、版本、对局 ID 和 JSON 快照。Windows x64 的 [SQLite 原生库](Assets/Plugins/x86_64) 随项目打包。

| 功能 | 源码入口 |
| --- | --- |
| 对局和场景切换 | [ArenaRun](Assets/Game/Scripts/ArenaRun.cs)、[SceneMenuActions](Assets/Game/Scripts/SceneMenuActions.cs) |
| 角色、输入与弹丸 | [InputReader](Assets/Game/Scripts/Player/InputReader.cs)、[ArenaPlayerController](Assets/Game/Scripts/Player/ArenaPlayerController.cs)、[PlayerProjectile](Assets/Game/Scripts/Combat/PlayerProjectile.cs) |
| 敌人与波次 | [ArenaEnemy](Assets/Game/Scripts/Enemise/ArenaEnemy.cs)、[ArenaWaveDirector](Assets/Game/Scripts/Enemise/ArenaWaveDirector.cs) |
| 背包与 SQLite | [PlayerInventory](Assets/Game/Scripts/Inventory/PlayerInventory.cs)、[RunSaveStore](Assets/Game/Scripts/Persistence/RunSaveStore.cs) |
| 压测和共享路径 | [ArenaStressRun](Assets/Game/Scripts/Performance/ArenaStressRun.cs)、[SharedEnemyPaths](Assets/Game/Scripts/Performance/SharedEnemyPaths.cs)、[ArenaStressMetrics](Assets/Game/Scripts/Performance/ArenaStressMetrics.cs) |

## 压力测试

从主菜单选「压力测试」，选择敌人数、帧率上限和算法。A 为逐怪 A*，B 从玩家所在网格反向生成共享路径。达到目标活跃数后预热 5 秒，采样 30 秒，CSV 写入存档目录下的 `StressReports/`。

11 月 30 日转圈主样本使用 **Windows Development Build、1325 × 746、关闭 VSync、不限帧**，硬件为 Core Ultra 9 185H 和 RTX 4060 Laptop。每档每种算法各跑一轮，采样中各档保持目标活跃数。下表的 P95 为帧时间第 95 百分位，单位毫秒。

| 同时活跃敌人 | A 逐怪 A* P95 | B 共享反向寻路 P95 |
| ---: | ---: | ---: |
| 100 | 6.762 | 6.953 |
| 500 | 21.976 | 20.598 |
| 1000 | 122.280 | 98.137 |

转圈主样本千敌档的 B 组 P95 下降 **19.7%**，超过 100 ms 的长帧从 53 帧降到 30 帧，B 组最长帧仍为 196.291 ms。较早一轮在 1524 × 858 下，千敌档 P95 从 128.244 ms 上升到 160.408 ms。采样中的出手次数也有差异，这些数据应结合各自条件解读。复跑时固定分辨率、画质、构建类型和操作路线。正式 Release 的默认窗口为 976 × 549，上表使用前述 Development Build 的采样条件。

## 素材

第三方字体、音频和其他素材的来源与使用说明见 [ThirdParty/README.md](ThirdParty/README.md)。
