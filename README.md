# 星渊战线 · 飞机大战（Plane War: Starfall Frontline）

一款用 Unity 独立开发的纵版飞行射击游戏，是课程作业《飞机大战》的重构升级版：**2D 弹幕射击 ⇄ 3D 纵深战场**、5 大关卡 47 波、8 类敌人与三阶段 BOSS、100 节点天赋树、9 种局内三选一强化、元素 / 暴击 / 无人机僚机、对象池与程序化音效。

- 引擎：Unity 2022.3.62f3c1（团结引擎 1.6.12）｜URP 14.0.12｜UGUI｜C#
- 平台：Windows x64（构建产物见 Releases）
- 开发时间：2026-12（重构版 8 个 Phase，见 `docs/`）

## 特色

- **2D ↔ 3D 时空切换（招牌机制）**：`Tab` 手动切换，第 2、3 关第 4 波与 BOSS 半血强制触发；切换瞬间时间冻结 + 屏幕裂纹 + 相机从正交过渡到透视；进入 3D 后战斗照常进行，3D 森林走廊 / 天空盒 / 雾 / 篝火 / 空气墙每帧向前滚动，每击杀 5 只敌机掉落「时空结晶」随机强化。
- **5 关卡 47 波**：近地空域（6 波）→ 次元裂隙（8 波）→ 深空决战（10 波）→ 幽暗洞窟（11 波）→ 熔火炼狱（12 波），难度系数 1.30 → 3.20，BOSS 血量 260 → 1900，逐关解锁。
- **敌人 8 种、弹幕 4 类**：小飞机、蛇形机、炮手、野猪冲锋兵、骷髅环绕兵、精英炮舰、次元破坏者、三阶段 BOSS；扇形 / 环形 / 追踪 / 扩散弹幕。
- **双层成长**：局内击杀升级「三选一」9 种强化（伤害、多重弹道、射速、弹速、穿透、移速、护盾等）；局外用星尘点亮 **100 节点天赋树**——火力 17 / 元素 17 / 无人机 16 / 生存 17 / 机动 16 / 财富 16 + 根节点，覆盖 28 种属性（暴击、火冰雷毒元素、无人机僚机、吸血、磁吸、星尘加成…），本地存档跨局保留。
- **战斗系统**：擦弹蓄能 → 破阵爆发（清屏 + 全屏伤害 + 无敌）、护盾、冲刺、僚机、元素状态（灼烧 / 减速 / 连锁 / 中毒）、掉落回血 / 火力 / 护盾，以及震屏、命中停顿、拖尾与元素换色。
- **工程与性能**：运行时自举（场景为空，`Bootstrap` 用 `[RuntimeInitializeOnLoadMethod]` 创建全部对象）；子弹 / 粒子 / 敌人对象池；数据驱动（`balance.txt` / `waves.txt` / `levels.txt` 改表即生效）；四套 UGUI 界面 + 可滚动天赋树；9 种程序化音效 + 4 段 BGM（菜单 / 战斗 / BOSS / 3D）。

## 操作

| 操作 | 按键 |
| --- | --- |
| 移动 | `WASD` / 方向键（3D 态额外支持上下移动与纵深飞行） |
| 射击 | `J` / `空格` / 鼠标左键（按住连发） |
| 射线点选集火 | 鼠标左键点敌机 |
| 破阵爆发 | 左 `Shift` / `K`（擦弹蓄满能量后） |
| 切换 2D / 3D | `Tab` |
| 主菜单选关 | 数字键 `1`–`5` |
| 暂停 / 继续 | `P` / `Esc` |
| 静音 | `M` |
| 开始 / 重开 | `Enter` |

## 验证结果

| 项 | 结果 |
| --- | --- |
| 批处理编译自检 | `PLANEWAR_COMPILE_OK scenes=1 waves=6 evidence=10 prefabs=3 controllers=2 resLoadPrefabs=3 resLoadCtrl=2 audio=9/9 warfx=1 levels=5 levelWaves=47` |
| Windows x64 构建 | `Build Finished, Result: Success`（Unity 2022.3.62f3c1，build_v21） |
| 内容规模 | 5 关卡 / 47 波 / 8 类敌人 / 4 类弹幕 / 9 种局内技能 / 100 天赋节点 / 4 段 BGM + 9 种音效 |
| 代码规模 | 40 个 C# 文件（32 运行时 + 8 编辑器工具），约 8,270 行 |

## 工程结构

```text
Assets/
├── Scripts/
│   ├── Core/           # Bootstrap 运行时自举、BulletPool、AudioSynth、AudioDirector
│   ├── Game/           # GameRoot、WaveDirector、WorldBuilder、CombatSystem、DebrisSystem、BalanceConfig、GameConfig、SaveData
│   │   └── Entities/   # PlayerShip、EnemyShip、Bullet、Pickup、DroneShip、Actor2D
│   ├── SpaceShift/     # SpaceShiftManager（2D↔3D）、SpaceEnvironment3D、SpaceRift、ScreenCrack、DepthVisual
│   ├── Skills/         # PlayerStats、SkillSystem
│   ├── Progression/    # MetaProgress（100 节点天赋树）
│   ├── Effects/        # Fx、EnemyBulletStyle、ScreenShake
│   └── UI/             # HUD、CourseEvidence
├── Editor/             # BuildWindows、PlaneWarSceneSetup、SpaceShiftSetup 等编辑器工具
├── Resources/
│   ├── Config/         # balance.txt / waves.txt / levels.txt（数据驱动配置）
│   ├── Prefabs/        # Bullet / Enemy / Pickup 预制体
│   └── Starfall3D/     # 3D 环境预制体与天空盒材质引用
├── Scenes/PlaneWar.unity   # 空场景，游戏对象运行时由代码创建
├── Settings/  Shaders/
Packages/  ProjectSettings/
docs/                   # 设计文档、重构记录、Phase 0–8 执行记录
```

## 运行

1. **直接体验**：在 [Releases](https://github.com/peterliu0620/plane-war/releases/tag/v1.0.0) 下载 `PlaneWar-Windows-x64.zip`（约 64 MB），解压后运行 `PlaneWar.exe`。
2. **从源码打开**：用 Unity 2022.3.62f3c1（团结引擎 1.6.12）打开仓库根目录，打开 `Assets/Scenes/PlaneWar.unity`，点击 Play。场景在编辑状态下是空的，进入 Play 后由 `Bootstrap` 自举生成对象，按 `Enter` 开始。
3. **调数值**：修改 `Assets/Resources/Config/` 下的 txt 配置表即可，不需要改代码。

### 仓库裁剪说明

为控制仓库体积并尊重第三方素材授权，本仓库**不包含**：

- `Library/`、`Builds/`、`Logs/` 等缓存与构建产物
- 14 个第三方美术 / 音频资源包（约 900 MB：Pure Poly、Vefects、WarFX Assets、BluBlu Games、Creature、Layer Lab、Free Fantasy Music Pack、Xiaoyi Traditional Music Pack、coniferous_forest、M_MoonFlowersSky、AirWall 等）
- `Assets/Resources/Audio/` 下 4 首未压缩 BGM（约 150 MB）

因此在编辑器中直接 Play 时：2D 玩法、程序化美术与程序化合成音效可完整运行；3D 场景依赖的模型 / 材质与真实 BGM 会缺失（走兜底逻辑）。完整体验请使用 Releases 中的 Windows 构建。

## 文档

- [`docs/design.md`](docs/design.md)：重构项目计划书（玩法、架构与技术决策）
- [`docs/refactor-notes.md`](docs/refactor-notes.md)：目录、命名与架构约定
- [`docs/phase-0.md`](docs/phase-0.md) … [`docs/phase-8.md`](docs/phase-8.md)：各阶段执行记录与验收
- [`docs/course-version.md`](docs/course-version.md)：课程提交版《飞机大战》项目文档（对照）

## 说明

- 本仓库代码与文档由作者独立编写（AI 辅助），未使用任何未经授权的第三方代码。
- 第三方资源包版权归原作者所有，未随仓库分发。
- 仓库暂未附开源许可证；未经作者许可，请勿复制、分发或用于商业项目。
