# Phase 1 执行记录：核心重构（2D 射击底座）

## 目标
把 `GameRoot / Enemy / Player / Bullet` 拆进分层模块，MVC 化 + 数据驱动化；保留对象池、波次、BOSS、弹幕、能量/破阵。验收：**功能与现版本持平，数值外置**。

## 做了什么

### 1. 数据驱动（核心交付）
- 新增 `Assets/Scripts/Game/BalanceConfig.cs`：把散落在 GameRoot / PlayerShip / EnemyShip 的硬编码数值全部收敛到一处。
- 新增 `Assets/Resources/Config/balance.txt`：`key=value` 格式，改表即生效，无需改代码、无需重编译。
- 覆盖：能量/擦弹半径/破阵伤害、玩家速度/伤害/射击间隔、敌机 HP/分值/尺寸、敌弹速度、掉落概率、连击窗口、射线点选伤害等 30+ 项。

### 2. 职责拆分（GameRoot 从 ~780 行瘦身到 ~430 行）
| 新类 | 职责 | 原 GameRoot 里的部分 |
|---|---|---|
| `WorldBuilder` | 星空背景生成 + 滚动 | BuildWorld 的星星 + AnimateStars |
| `WaveDirector` | 波次推进 / 敌人生成 / BOSS 延迟出场（协程 + Invoke） | WaveFlow / StartWave / SpawnEnemy / SpawnBossNow / WaveCleared |
| `DebrisSystem` | 碎片物理（L09 受力 + 弹性材质） | SpawnDebris / DebrisLife / BouncyMaterial / EnsureGround |
| `CombatSystem` | 擦弹蓄能 + 破阵爆发（原创机制） | UpdateGraze / TryBurst + energy / grazeCount / burstCount |

主控 `GameRoot` 保留：状态机、主循环、对象池、计分事件（L05）、射线点选（L10）、对外 API。

### 3. 目录分层
```
Scripts/
├── Core/        Bootstrap, ArtFactory, AudioSynth, BulletPool
├── Game/        GameRoot, GameConfig, BalanceConfig, SaveData,
│                WorldBuilder, WaveDirector, DebrisSystem, CombatSystem
│   └── Entities/  Actor2D, PlayerShip, EnemyShip, Bullet, Pickup
├── Effects/     Fx
├── UI/          HUD, CourseEvidence
├── SpaceShift / Skills / Progression / Meta   (Phase 2–5 占位，空目录)
```

### 4. 命名空间与引用安全
- 保留 `namespace PlaneWar` 不变（不破坏 prefab 引用与编辑器脚本）。
- 所有 `.cs` 与 `.meta` 一起移动，GUID 不变。

## 验证结果
- 第一次：`PLANEWAR_COMPILE_OK`，但日志含 CS2001「找不到旧路径源文件」——csproj 缓存了移动前路径，Unity 自动重生成工程文件后二次编译成功（纯噪音）。
- 第二次（干净）：`PLANEWAR_COMPILE_OK scenes=1 waves=6 evidence=10 prefabs=3 controllers=2 resLoadPrefabs=3 resLoadCtrl=2`，**零 error**。
- GUID 核对：Bullet / Enemy / Pickup prefab 的 `m_Script` GUID 与移动后 `.meta` 完全一致（`35908825…` / `b26fff09…` / `2b19747d…`）。

## 关键决策
1. **不引入 BxB 框架做 MVC**，改用自写轻量「Controller 门面 + 子系统」分层，避免拖入 ECS 生态。
2. **子系统间用 internal 访问**（工程无自定义 asmdef，全部在 Assembly-CSharp 单程序集），不引入接口抽象，保持「答辩能讲清楚」的简洁度。
3. **弹道 spread 角度、弹幕发数等「弹幕设计」暂不外置**，留到 Phase 3/4 技能与弹幕系统统一处理；Phase 1 只外置「平衡数值」。

## 下一步
- **Phase 2：时空切换（2D↔3D）**——SpaceShift 模块，相机正交↔透视、时间缩放、3D 段场景用 PurePoly/针叶林/空气墙/篝火/天空盒。
