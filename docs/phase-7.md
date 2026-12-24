# Phase 7 执行记录 · 关卡编排 + 平衡 + 性能 + 打包

> 日期：2026-12-05　|　引擎：团结引擎 1.6.12（Unity 2022.3.62f3c1）
> 状态：完成，编译零 error，Windows x64 打包成功（70MB）

---

## 一、本 Phase 目标

| 项 | 计划 | 落地结果 |
|---|---|---|
| 多关卡 | 1–3 关可选、逐关解锁 | ✅ levels.txt 三关 + 主菜单选关 + 键盘 1/2/3 |
| 难度曲线 | 逐关变难 | ✅ 难度系数缩放敌人数/血量/速度/弹速 |
| 数值平衡 | 数据驱动、改表即生效 | ✅ 关卡表 + 波次表全外置 |
| 性能优化 | 对象池/剔除/降采样 | ✅ 粒子池 + 敌人池（子弹池 Phase 1 已有） |
| 打包 | Windows 可执行 + 冒烟 | ✅ PlaneWar.exe + Data，70MB |

---

## 二、多关卡数据驱动

### 新增 `Resources/Config/levels.txt`
三关定义（列：关卡号,名称,波次数,难度系数,BOSS血量,强制3D波,解锁前置）：

```
1,近地空域,6,1.00,120,0,0
2,次元裂隙,8,1.45,260,4,1
3,深空决战,10,1.90,450,4,2
```

- **第 1 关**：复用 waves.txt 基线（精确 6 波，保留逐波控制能力）
- **第 2/3 关**：以基线为模板，按难度系数缩放数量/速度/开火间隔，扩展波数，最后一波替换为 BOSS 波
- **强制 3D 波**：第 2/3 关在第 4 波主动切 3D（与 BOSS 半血被动切形成双入口）

### 代码改动
- `GameConfig.cs`：新增 `LevelConfig`、`Levels`、`WavesForLevel(level)`、`CurrentLevel`、`MaxClearedLevel`
- `SaveData.cs`：新增 `MaxCleared`（已通关最高关卡，PlayerPrefs 持久化）
- `WaveDirector.cs`：`Flow()` 遍历当前关卡波次；`RollKind()` 改为 `波次 + (关卡-1)×2` 提前解锁强敌
- `GameRoot.cs`：`StartLevel(level)`（选关入口）、`OnLevelForce3D(n)`（强制 3D 波）、通关解锁下一关
- `HUD.cs`：主菜单三关按钮（`Button.interactable` 控制解锁/灰显）+ `RefreshLevelButtons()` 回菜单刷新

---

## 三、难度曲线与平衡

难度系数接入点（`EnemyShip`）：

- **HP**：`Stats()` 里普通敌人 `hp × cfg.Difficulty`（BOSS 血量已在关卡表定死，不重复缩放）
- **弹速**：新增 `DifficultyScale()`，敌弹速度 × Lerp(1, 1.25, 难度)，覆盖普通弹/三连发/扇形/追踪/扩散/BOSS 全弹幕
- **下落速度 / 开火间隔 / 生成间隔**：在 `WavesForLevel` 生成波次时按难度缩放
- **敌人数量**：`count × Lerp(1, 1.4, 难度)`

验证：`levels=3 levelWaves=24`（6+8+10 波全部生成成功）。

---

## 四、性能优化（对象池三件套）

| 对象池 | 位置 | 说明 |
|---|---|---|
| 子弹池 | `BulletPool`（Phase 1） | 全场最高频，已有 |
| **粒子池**（新） | `Fx.cs` | `Stack<GameObject>`，`Acquire/Release`，池上限 240，爆炸/光斑复用 |
| **敌人池**（新） | `GameRoot` + `EnemyShip` | `AcquireEnemy/ReleaseEnemy`，池上限 64，死亡/离场还池而非 Destroy |

关键修复：`UpdatePlaying` 里把 `RemoveAll(Dead)` 移到 `TickSpawning` **之前**，避免「死亡敌人复用后同一实例在 enemies 列表重复入列」。

---

## 五、Windows 打包

### 新增 `Assets/Editor/BuildWindows.cs`
- 菜单 `PlaneWar/打包 Windows x64`，批处理 `-executeMethod PlaneWar.BuildWindows.Build`
- 自动把主场景加入 Build Settings，输出 `Builds/Windows/PlaneWar.exe`
- 产物自检：exe 存在 + 非空 + Data 目录存在 → `PLANEWAR_BUILD_OK`

### 结果
```
PLANEWAR_BUILD_OK exe=True data=True sizeMB=70
```
产物：`PlaneWar.exe` + `PlaneWar_Data/` + `UnityPlayer.dll` 等，共 70MB（包体可控）。

---

## 六、踩坑记录

1. **AirWall 资源包坏 DLL 导致打包失败**（最典型）：
   - 报错 `The Assembly UnityEditor.CoreModule is referenced by AirWall.Runtime`
   - 原因：ZHIZ AirWall 资源包自带的 `AirWall.Runtime.dll` 误引用了 Editor-only 程序集，且 PluginImporter 设为所有平台包含
   - 解决：我们的 3D 空气墙是 `SpaceEnvironment3D.BuildAirWalls()` 自己程序化生成的，根本没用该 DLL；把 `AirWall.Runtime.dll` 和 `AirWall.Editor.dll`（+ meta）移到 `资源包_未导入/ZHIZ/AirWall坏DLL_引用Editor程序集/` 留档
2. **BuildPlayerOptions.scenes 类型**：是 `string[]`（场景路径），不是 `EditorBuildSettingsScene[]`，需手动提取路径
3. **敌人池复用残留状态**：池化后 Spawn 必须重置 `age/flash/boarFrameTimer/volley/shotLogs/dotLogTimer` 等瞬态字段，否则复用对象带旧状态

---

## 七、试玩验收路径

1. 主菜单：三关按钮，第 2/3 关初始灰显
2. 键盘 1/2/3 快速选关；Enter 开始当前关
3. 第 2 关第 4 波自动切 3D（强制 3D 波）；BOSS 半血再次切 3D
4. 通关后「已解锁第 X+1 关」，回菜单按钮变亮
5. 高难关敌人更肉、弹更快（难度系数生效）
6. 运行 `Builds/Windows/PlaneWar.exe` 可直接游玩

---

## 八、文件改动汇总

**新增**：`levels.txt`、`BuildWindows.cs`、本记录
**修改**：`GameConfig.cs`、`SaveData.cs`、`WaveDirector.cs`、`GameRoot.cs`、`HUD.cs`、`EnemyShip.cs`、`Fx.cs`、`PlaneWarSceneSetup.cs`
**资源调整**：AirWall 两个坏 DLL 移出 Assets（留档于 资源包_未导入）
