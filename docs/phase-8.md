# Phase 8 执行记录 — 大改版：100 节点天赋树 + 3D 实时战斗 + 天空盒

> 需求来自用户三条：
> 1. 天赋树 16 节点太少 → 做 100 节点，引入小飞机战斗、元素、移速、奖励获得提升等新概念（可上网查资料）；
> 2. 3D 场景不是探索、而是继续战斗，需编写 3D 战斗逻辑；3D 态保留 Tab 切换（演示用），特殊事件强制切换，完成 3D 战斗后获得稀有属性奖励；
> 3. 冰橙/天空 17MB 天空盒材质 + 贴图为什么没用上（可当背景图）。

---

## 一、天赋树 16 → 100 节点

### 数据层
- **重写 `MetaProgress.cs`**：
  - `TalentStat` 枚举从 12 种扩到 **28 种**，新增概念：
    - 暴击：`CritChance`（概率）、`CritDamage`（暴击伤害倍率）
    - 元素：`Fire / Frost / Lightning / Poison`（火冰雷毒）+ `AllElement`（全元素+1）
    - 无人机：`DroneCount / DroneDamage / DroneFireRate`
    - 生存：`MaxLives`（生命上限）、`DamageResist`（减伤→闪避）、`Lifesteal`（吸血）
    - 奖励提升：`StardustGain / XpGain / MagnetRange / PickupChance / WinBonus`
  - `TalentCatalog` 改为 **static 构造函数程序化生成 100 节点**，六大枝干树状向上延伸：
    火力（红橙 17）/ 元素（紫 17）/ 无人机（青 16）/ 生存（绿 17）/ 机动（蓝 16）/ 财富（金 16）= 99 + 根节点 = **100**。
    每枝是一条向上延伸的链，父子连线贯穿，从根「觉醒核心」发散 6 条枝干即树状形态。
  - `MetaProgress` 位掩码从 `int`（32 位）改为 **字符串**（每节点一位 '0'/'1'），100 节点装得下。
  - 汇总新增 `FireLevel/FrostLevel/LightningLevel/PoisonLevel`（AllElement 四元素各+1）、
    `DroneCount/DroneDamage/DroneFireRateMult`、`CritChance/CritDamageBonus`、
    `DamageResistMult/Lifesteal/MaxLivesBonus`、`StardustGainMult/XpGainMult/MagnetRangeBonus/PickupChanceBonus/WinBonus`。

- **`SaveData.cs`**：加 `TalentBits`（字符串位掩码持久化），保留旧 `TalentMask` 仅作注释说明（16→100 树结构变了，旧 int 掩码语义对不上，天赋点从零开始、星尘保留）。

- **`PlayerStats.cs`**：`Reset()` 与字段扩展到承载全部新属性（暴击/元素/无人机/减伤/吸血/奖励提升）。

### 机制层（每个新天赋都真正改变玩法）
- **`DroneShip.cs`（新）**：无人机僚机。跟随玩家、锁定最近敌机自动开火；伤害/射速走天赋，独立于玩家火力（流派区分）。
- **`Bullet.cs`**：加 `Element` 枚举 + `Crit` + `ElementLevel`；命中敌人时暴击翻倍、按元素施加效果；拖尾随元素换色。
- **`EnemyShip.cs`**：加 `ApplyElement()` + `TickElements()`——火=灼烧持续掉血、冰=减速、雷=连锁溅射、毒=中毒持续掉血（小数累积凑满 1 点再扣，避免每帧至少扣 1）；移动接入 `slowFactor`。
- **`PlayerShip.cs`**：`Fire` 改为返回子弹并 `ApplyBulletTraits()`（按天赋暴击率掷出、取最高等级元素附到子弹）；`TakeDamage` 加入减伤→闪避判定（先于护盾）。
- **`Pickup.cs`**：加磁吸（基础磁吸半径 + 天赋加成，越近吸得越快）。
- **`GameRoot.cs`**：
  - `ApplyTalents()` 扩展写入全部新字段；
  - `SpawnDrones()` 按天赋数量生成僚机编队（V 字护航）；
  - 生命上限 = `BalanceConfig.MaxLives + 天赋 MaxLivesBonus`；
  - 掉落率、吸血、经验倍率、星尘倍率 + 通关红利全部接入。

### UI 层
- **`HUD.cs`**：天赋树改 **ScrollRect 纵向滚动**（viewport + RectMask2D + content 高 2400），100 节点按 TalentCatalog.Pos 树状向上布局，父子连线、六大枝干配色；`talentNode/talentBar/talentLine` 等数组动态按节点数分配。
- 修一个顺序 bug：`MakeTalentLine` 原本在 `talentLine` 数组分配前被调用会空引用，已把数组分配提前。

---

## 二、3D 状态：探索 → 实时战斗

- **删除 `FirstPersonView.cs`**（不再第一人称环视/WASD/锁鼠标）。
- **重写 `SpaceShiftManager.cs`**：
  - 3D 态 = 透视相机后退（z=-16）+ FOV 58，**战斗不冻结**，玩家/敌人/子弹照常；
  - 新增 `Update()` 每帧调用 `env.Scroll()`（此前 3D 环境滚动从未被接线，现在补上「飞机突进穿过森林」的纵深流动）；
  - 相机 clearFlags 3D 态切 Skybox、2D 态回纯色。
- **`GameRoot.CombatFrozen`**：从「3D 时冻结」改为「仅时空切换过渡期间冻结」——过渡定格时主角敌人暂停，定格结束即恢复战斗，3D 态可打。
- **3D 稀有奖励**：`GameRoot` 加 `riftKills`，3D 态每击杀 N 只敌机（`RiftKillsPerReward=5`）掉落「时空结晶」稀有奖励，随机一项强力本局属性（伤害+3 / 弹道+2 / 暴击+15% / 全元素+1 / 移速+20% / 射速+18%）。
- 保留 Tab 手动切换（演示）；特殊事件强制切换（BOSS 半血 `OnBossPhase2`、强制 3D 波 `OnLevelForce3D`）不变。

---

## 三、天空盒接入（冰橙/天空 17MB）

**根因**：天空盒材质 `M_Sky_MoonFlowersSky.mat` 早已复制进 `Resources/Starfall3D` 且正确引用 17MB 贴图（GUID 一致），但 **相机 `clearFlags` 一直是 `SolidColor`**，从没切到 `Skybox`，所以 `RenderSettings.skybox` 设了也看不到。

**修复**：
- `SpaceShiftManager.ApplyVisibility()` 里，3D 态相机 `clearFlags = Skybox`，2D 态回 `SolidColor`；
- `SpaceEnvironment3D.ApplySkybox()` 加兜底：材质 shader 失效时用 `Skybox/Panoramic` + 全景贴图现场重建。
- 贴图保持原位置（`Assets/M_MoonFlowersSky/Te_MoonFlowersSky.png`），由 Resources 材质按 GUID 引用、打包时自动包含（避免复制到 Resources 造成 GUID 冲突）。

---

## 四、配置
- `balance.txt` 新增：`crit_base_mult`、`element_*`（burn/poison/slow/chain 各参数）、`magnet_base_radius`、`rift_kills_per_reward`。
- `BalanceConfig.cs` 同步加字段与 Load。

## 五、改动文件清单
- 新增：`DroneShip.cs`
- 删除：`FirstPersonView.cs`
- 重写：`MetaProgress.cs`、`SpaceShiftManager.cs`、`Bullet.cs`、`PlayerStats.cs`、`SaveData.cs`
- 修改：`GameRoot.cs`、`HUD.cs`、`EnemyShip.cs`、`PlayerShip.cs`、`Pickup.cs`、`ArtFactory.cs`（drone/元素弹形状）、`BalanceConfig.cs`、`SpaceEnvironment3D.cs`、`balance.txt`

## 六、验证
- 批处理编译验证因团结引擎编辑器正占用项目（多实例锁）未执行，待用户关闭编辑器后跑 `VerifyBuild` 确认零 error，再 `BuildWindows` 重新打包。
