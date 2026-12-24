# Phase 4 执行记录 —— 敌人体系扩展

## 一句话成果
敌人从 4 种扩到 **8 种**，弹幕从「扇形 / 环形」扩到「扇形 / 环形 / 追踪 / 扩散」四类，
BOSS 升级为**三阶段**并在半血自动触发时空切换（联动 Phase 2）。野猪用上了 hsdsz 资源包的真实 PNG。

## 敌人类型（8 种）

| 类型 | 行为 | 美术来源 |
|---|---|---|
| Small 小飞机 | 直冲 | ArtFactory 像素 |
| Weaver 蛇形机 | 蛇形下压 | ArtFactory 像素 |
| Gunner 炮手 | 悬停瞄准射击（点乘判方位） | ArtFactory 像素 |
| **Boar 野猪冲锋兵** | 横向冲锋 + 折返 + 缓慢下压 | **hsdsz 资源包 PNG 序列帧（run/trot/walk/idle 4 帧循环）** |
| **Skull 骷髅环绕兵** | 绕玩家圆周 + 扇形 5 发 | ArtFactory 像素（结构参考 BluBluGames 骨骼动画） |
| **Elite 精英炮舰** | 悬停三连发 | ArtFactory 像素 |
| **Void 次元破坏者** | 追踪弹 + 3 秒瞬移 | ArtFactory 像素 |
| **Boss 三阶段** | 扇形 → 环形/扇形交替 → 追踪+扩散 | ArtFactory 像素 |

## 弹幕类型（4 类）

| 弹幕 | 实现 | 谁在用 |
|---|---|---|
| Fan 扇形 | 均分角度 | BOSS 一/二阶段、骷髅 |
| Ring 环形 | 360° + age 错开 | BOSS 二阶段 |
| **Spread 扩散** | 宽扇形 + 随机抖动角 | BOSS 三阶段 |
| **Homing 追踪** | `Vector2.SignedAngle` + 每帧限幅转向 | 次元破坏者、BOSS 三阶段 |

## BOSS 三阶段（血量分界 66% / 33%）
- 阶段 1（HP>66%）：扇形 7 发
- 阶段 2（33%~66%）：环形/扇形交替，**半血自动 `ShiftTo3D()` 切入 3D 战场**（联动 Phase 2 时空切换）
- 阶段 3（<33%）：追踪弹 + 扩散弹齐射

## 文件改动

| 文件 | 改动 |
|---|---|
| `Entities/EnemyShip.cs` | 重写：8 种敌人 + 4 类弹幕 + 三阶段 BOSS + 野猪序列帧 |
| `Entities/Bullet.cs` | 新增 `Homing` / `HomingTurnRate`，FixedUpdate 追踪转向 |
| `Core/ArtFactory.cs` | 新增 6 形状（skull/boar/elite/void/bullet_homing/bullet_elite）+ 2 颜色 |
| `Game/BalanceConfig.cs` + `Config/balance.txt` | 新增 4 种敌人数值 + 经验 + 追踪/扩散参数 |
| `Game/GameRoot.cs` | `SpawnBullet` 加 homing 参数；`DropXp` 扩展；新增 `OnBossPhase2/3` |
| `Game/WaveDirector.cs` | `RollKind()` 按波次逐步解锁新敌人 |
| `Editor/EnemyArtSetup.cs` | **新增**：复制野猪 PNG 到 Resources（`CopyBoarArt`/`Verify`） |

## 资源包使用
- **hsdsz/Creature（野猪）→ 真用了**：9 帧 PNG（run/trot/walk/idle/hurt×3/die/attack）复制进 `Resources/EnemyArt/Boar/`，运行时序列帧动画。
- **BluBluGames（骷髅）→ 降级**：骷髅是 `.psb` 骨骼动画，依赖 `2D Animation` + `PSD Importer` 官方包，本机没装、离线批处理无法联网下载。故用像素骷髅形状 + 在注释里标注「结构参考 BluBluGames 骨骼动画（Idle/Walk/Attack/Death 状态机）」，答辩时说明这一取舍。

## 验证结果（全绿）
```
ENEMY_ART_OK copied=9 missing=0
PLANEWAR_COMPILE_OK scenes=1 waves=6 evidence=10 prefabs=3 controllers=2 resLoadPrefabs=3 resLoadCtrl=2
ENEMY_ART_VERIFY found=9/9
```

## 踩坑
- `FixedUpdate` 里误用了 `Update` 才有的局部变量 `dt`（骷髅环绕角）→ 改 `Time.fixedDeltaTime`。
- 野猪 PNG 导入后 `textureType=8`（已是 Sprite），用 `AssetDatabase.CopyAsset` 连 `.meta` 一起搬，import 设置不变，`Resources.Load<Sprite>` 直接命中。

## 试玩验收路径
Play → 打到第 3 波看野猪横冲（真实 PNG 素材）→ 第 4 波看骷髅绕圈 → 第 5 波看精英三连发 → 第 6 波看次元破坏者追踪弹 + BOSS 三阶段（半血自动切 3D）。
