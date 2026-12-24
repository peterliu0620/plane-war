# Phase 6 执行记录：音效音乐 + 特效整合

> 时间：2026-12-05 · 引擎：团结 1.6.12 · 状态：✅ 完成，编译零 error

## 一、本次目标

按计划书 Phase 6：把「能玩」升级成「有手感的完整游戏」——

- 各场景有 BGM（菜单 / 战斗 / BOSS / 3D 四段分轨）；
- 战斗音效补齐（护盾、时空切换、通关、BOSS 低鸣等）；
- 特效整合到位（震屏、软光粒子、火花、拖尾、炮口闪光）。

验收：`战斗有音效、各场景有 BGM、特效到位`。

## 二、核心设计

### 1. BGM 四段分轨（AudioDirector + AudioSynth）
一根 BGM 轨道，按游戏状态自动切换，切换走「淡出 → 换曲 → 淡入」，不硬切：

| 轨道 | 场景 | 音乐风格（程序化合成参数） | 触发点 |
|---|---|---|---|
| Menu | 主菜单 / 结算 | 舒缓琶音（bpm 72，正弦，几乎无鼓） | ShowMenu / EndGame |
| Battle | 2D 战斗 | 快节奏 + 鼓点（bpm 140，方波） | StartGame / Tab 切回 2D |
| Boss | BOSS 战 | 半音下行 + 低音脉冲（bpm 150） | BOSS 出场 / 转阶段 |
| Space | 3D 时空段 | 空灵五声音阶（bpm 60，三角波） | Tab 手动切 3D |

**四条腿走路**：AudioDirector 优先 `Resources.Load("Audio/bgm_xxx")` 加载真实降采样音频（管弦乐/民乐接入点），否则回退 AudioSynth 程序化合成——资源缺失也能跑。

### 2. 屏幕震动（ScreenShake）
trauma 创伤值模型：`位移 = trauma² × 幅度 × PerlinNoise 随机`，平方让「轻伤微抖、重伤猛晃」。用**增量偏移**实现，与 SpaceShiftManager 的正交↔透视相机过渡互不干扰。震动分层：

| 事件 | 强度 |
|---|---|
| 杂兵死亡 | 不震（只放粒子） |
| 精英 / 次元破坏者死亡 | 0.15 |
| 护盾格挡 / 时空切换 | 0.18 / 0.30 |
| 玩家中弹 | 0.35 |
| BOSS 转阶段 / 出场 | 0.4 / 0.3 |
| 破阵爆发 | 0.45 |
| 通关 / 玩家坠机 | 0.5 / 0.55 |
| BOSS 死亡 | 0.6 |

### 3. 软光粒子（Fx 扩展）
粒子贴图从「2×2 硬方块」升级为程序化软光斑：`glow` 径向渐变光晕、`spark` 十字星火花、`smoke` 柔和烟雾。运行时生成、纯白 + tint 着色，仍零外部依赖。**WarFX 真实贴图优先**（见下），加载不到回退程序化。

### 4. 特效整合落点
- 炮口闪光：玩家每发子弹炮口一个短命光斑；
- 子弹拖尾：玩家弹蓝光、追踪弹紫光，每 0.05s 一粒；
- 命中火花：擦弹、破阵清弹、射线点选都用星形 spark；
- 拾取 / 护盾 / 死亡各有专属粒子。

## 三、文件改动

| 文件 | 动作 | 说明 |
|---|---|---|
| `Core/AudioSynth.cs` | 改 | 4 首 BGM 合成器（参数化：音符序列/BPM/音色/鼓点）+ 5 个新音效 |
| `Core/AudioDirector.cs` | 新增 | BGM 状态机 + 淡入淡出 + 真实音频优先加载 |
| `Effects/ScreenShake.cs` | 新增 | 相机震屏（trauma 衰减 + 增量偏移） |
| `Effects/Fx.cs` | 改 | 软光粒子贴图（glow/spark/smoke）+ WarFX 贴图优先加载 |
| `Editor/WarFxTextureSetup.cs` | 新增 | 复制 WarFX 彩色贴图到 Resources 并转 Sprite |
| `Editor/AudioImportSetup.cs` | 新增 | 真实 BGM 音频接入检查器（含 ffmpeg 降采样指引） |
| `Game/GameRoot.cs` | 改 | 接入 AudioDirector + ScreenShake，BGM 状态切换、Shake/PlayBgm 入口、胜利/BOSS 音效 |
| `Game/CombatSystem.cs` | 改 | 破阵震屏 + 擦弹/清弹火花 |
| `Game/Entities/PlayerShip.cs` | 改 | 炮口闪光、受击/坠机震屏、护盾音效 |
| `Game/Entities/EnemyShip.cs` | 改 | 死亡震屏分层（BOSS 重震 + 烟雾） |
| `Game/Entities/Bullet.cs` | 改 | 玩家弹/追踪弹拖尾 |
| `SpaceShift/SpaceShiftManager.cs` | 改 | shift 切换音效 + 震屏 |
| `Editor/PlaneWarSceneSetup.cs` | 改 | VerifyBuild 加 audio / warfx 自检项 |

## 四、关键决策（答辩可讲）

1. **音乐也是「数据驱动」**：4 首 BGM 用同一套合成器，只换「音符序列 / BPM / 音色 / 鼓点强度」四个参数，跟 balance.txt 换数值不改代码是同一思想。
2. **BGM 只一根轨道、淡入淡出**：不搞多音源同时播，切换时淡出旧曲再淡入新曲，逻辑简单、不炸音、不断裂。
3. **震屏用增量偏移**：不碰相机基础位置，因此和 SpaceShift 的相机过渡完全解耦，谁先谁后都不会打架。
4. **特效「两条腿走路」**：WarFX 真实贴图优先、程序化软光斑兜底——外部资源包真正接入，但删了资源包工程照样能跑（延续全工程「零外部依赖」原则）。
5. **WarFX 只挑彩色贴图**：WarFX 绝大多数贴图是 A8 单通道 alpha（给 ParticleSystem 的 Add 材质用），SpriteRenderer 直接用会显示成灰块，所以只复制 FlamesBig / NukeFlames / SmokeNoise 这类 RGBA 彩色贴图。
6. **震动强度分层**：杂兵不震、精英轻震、BOSS 重震——避免「满屏都在震」的手感污染，重时刻才有重反馈。

## 五、验证结果

```
WARFX_TEX_OK copied=3/3
WARFX_TEX_VERIFY found=3/3
PLANEWAR_COMPILE_OK scenes=1 waves=6 evidence=10 prefabs=3 controllers=2
  resLoadPrefabs=3 resLoadCtrl=2 audio=9/9 warfx=1
```

零 error CS，4 首 BGM + 5 新音效合成全部成功（9/9），WarFX 贴图就位（1/1）。

## 六、踩坑

- **BGM 无声 bug**：AudioDirector.Init 里先 `Play()` 再等 ShowMenu 切换，导致「已播放但音量 0」、首次切换被忽略、BGM 一直静音。已改为 Init 只挂 clip 不 Play，交给首次 `Play(Menu)` 触发淡入。
- **音频加载路径不一致**：AudioDirector 用 `Audio/menu`、AudioImportSetup 用 `Audio/bgm_menu`，对不上。统一为 `Audio/bgm_xxx`。
- **Bullet.Kill() 后不 return**：拖尾逻辑若加在 Kill 检查之后，死亡当帧仍会撒粒子。已改成 `Kill(); return;` 提前退出。

## 七、试玩验收路径

1. 主菜单 → 开始游戏：听「舒缓琶音」切到「快节奏鼓点」。
2. 按住 J 连射：看炮口闪光 + 子弹蓝光拖尾；被击中屏幕震动。
3. 攒满能量按 Shift 破阵：重震 + 蓝光大爆发。
4. 打到 BOSS：听「低音轰鸣」出场、BGM 变紧张；转阶段自动切 3D + 震屏。
5. 按 Tab 手动切 2D↔3D：BGM 在「空灵」与「战斗」间切换，听得到明显区别。
6. 捡道具 / 吃护盾：pickup / shield 音效；M 键全局静音生效。
