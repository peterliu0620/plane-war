# Phase 2 执行记录：时空切换（2D ↔ 3D）

## 一句话成果
招牌机制「时空切换」落地：平时是 2D 正交弹幕空域，按 **Tab**（或代码触发）后平滑切成 3D 透视纵深战场（森林走廊 + 天空盒 + 雾效 + 篝火 + 空气墙），切换瞬间叠加「时间冻结 + 屏幕裂纹」。玩家与敌人仍留在同一 XY 平面作战，**战斗逻辑与 2D 物理完全不变**——只换世界与相机，不换玩法。

## 交付内容

### 新增脚本（`Assets/Scripts/SpaceShift/`）
| 文件 | 职责 |
|---|---|
| `SpaceShiftManager.cs` | 协调器（MonoBehaviour）：状态 `TwoD/ThreeD`、`Toggle()`、`ShiftTo3D/2D()`、`ResetTo2D()`；切换协程 = 时间冻结 + 相机正交↔透视过渡 + 裂纹 |
| `SpaceEnvironment3D.cs` | 3D 环境：从 `Resources/Starfall3D` 加载资源包 prefab，搭地面/树墙/岩石/远山/篝火/空气墙，设天空盒+雾，每帧向前滚动模拟「穿越森林」 |
| `ScreenCrack.cs` | 屏幕裂纹：运行时程序化生成 512×512 裂纹贴图 + 全屏 Image，非缩放时间做 alpha 脉冲 |

### 编辑器工具（`Assets/Editor/SpaceShiftSetup.cs`）
- `CopyEnvPrefabs`：把 10 个环境 prefab + 1 个天空盒材质复制进 `Assets/Resources/Starfall3D/`
- `Verify`：`Resources.Load` 逐项确认路径与 GUID 解析

### 改动
- `GameRoot.cs`：注入 `SpaceShiftManager`；`Tab` 键切换；`BuildWorld` 后重绑星空层；`ShowMenu` 强制复位 2D
- `WorldBuilder.cs`：星星归入 `StarLayer` 子节点，供整层显隐
- `BalanceConfig.cs` + `balance.txt`：新增 7 个时空切换参数
- `HUD.cs`：菜单帮助文本加「时空切换 Tab」

## 14 资源包在 Phase 2 的落点
用进 3D 环境的包：**PurePoly 低模自然**（树/山/岩石）、**针叶林**（松树）、**低模篝火**（Yellow-FireWood）、**冰橙天空**（天空盒材质）。空气墙用碰撞体实现（**ZHIZ/AirWall 是 DLL 插件，未引入，改用自己的 BoxCollider**，避免拖进无源码 DLL）。

## 关键技术决策（答辩可讲）
1. **不切场景**：用「单场景双世界」——2D 星空层与 3D 环境层并存，切换只是隐藏一层、显示一层 + 换相机，避免场景切换丢状态/重加载。
2. **玩法不重写**：3D 段玩家/敌人/子弹仍是 Sprite + 2D 物理，只把相机换透视、把背景换成带景深的走廊，所以「2D 可射击、3D 也可射击」零额外成本。
3. **相机过渡**：正交 size 6 → 拉远到 20 → 换透视 90°FOV → 收窄到 55°，实现「拉远—换装—拉近」的连续无跳变过渡。
4. **材质兜底**：资源包的 Nature/Standard 着色器在 URP 下会花屏，运行时检测后统一换成 URP Lit（保留原贴图与主色）。
5. **3D 只做装饰不碰物理**：实例化后统一剥掉 Collider/Rigidbody，避免 3D 物理和 2D 物理相互干扰。

## 验证结果
```
SPACESHIFT_ASSETS_OK copied=11 missing=0          # 10 prefab + 1 天空盒材质
PLANEWAR_COMPILE_OK scenes=1 waves=6 evidence=10 prefabs=3 controllers=2 resLoadPrefabs=3 resLoadCtrl=2
SPACESHIFT_VERIFY_OK resPrefabs=10/10 sky=1 miss=0
```
另抽样确认：复制进 Resources 的 `PP_Tree_02.prefab` 的 `m_Mesh` GUID 正确指向原 `Meshes/PP_Tree_02.fbx.meta`，GUID 解析无误。

## 踩坑与修复
- `Material.mainColor` 不是 Unity API（应为 `Material.color`），导致整个程序集编译失败并连累报「SpaceShiftManager 找不到」——已改。
- `ResetTo2D` 里相机复位写错方向（`SetCamera(1f, true)` 会切成透视），已改为 `false`。

## 已知留待后续 Phase
- **篝火火焰粒子、天空盒 Panoramic 材质**在 URP 下的最终呈现，留到 Phase 6 特效/材质整合统一处理。
- 3D 环境是「触发式切换」，暂用手动 Tab 触发；Phase 4 会在 BOSS 转阶段时自动调 `ShiftTo3D()`。
- 时空切换本身可写进「一处属于作者」的答辩叙事，等 Phase 7 报告阶段再补 CourseEvidence。

## 手动试玩指引（你在编辑器里做）
1. 用团结 1.6.12 打开 `飞机大战_重构版/Unity工程`，点 Play。
2. 开始游戏后按 **Tab**：应看到屏幕裂纹闪光 → 相机从 2D 星空过渡到 3D 森林走廊（两侧树向后飞驰、远处有山、中间有篝火、有雾、天空变了）。
3. 再按 Tab 切回 2D 星空。
4. 若树呈粉红色/材质异常，说明该 prefab 的 Nature 材质未被兜底替换，截图发我（Phase 6 统一修）。
