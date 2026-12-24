# Phase 5 执行记录：局外货币 + 天赋树

> 时间：2026-12-05 · 引擎：团结 1.6.12 · 状态：✅ 完成，编译零 error

## 一、本次目标

把「过关作业」升级为「可重复游玩的养成游戏」的关键一步——在关卡之外，用货币点亮天赋树永久强化主角：

- 局外货币「星尘」，通关结算获得；
- 天赋树三条线 9 节点，点亮永久生效、跨局保留；
- 天赋效果真实落到本局战斗，与 Phase 3 局内成长形成「内外两层养成」。

## 二、核心设计

### 1. 货币：星尘
单一货币，避免双货币复杂度。结算公式（`GameRoot.EndGame`）：

```
星尘 = 得分/100（向下取整）× 1 + 到达波次 × 20 + 通关 +150（失败也给波次奖励）
```

鼓励「打得越远拿得越多」，失败也有保底，不挫败。

### 2. 天赋树：3 线 × 3 节点
| 线 | 节点 | 效果 | 落到哪 |
|---|---|---|---|
| 火力(红) | 火力强化 | 子弹伤害 +1 | PlayerStats.DamageBonus |
| | 多重弹道 | 弹道 +1 | PlayerStats.ExtraBullets |
| | 急速射击 | 射击间隔 -8% | PlayerStats.FireIntervalMult |
| 生存(绿) | 生命强化 | 起始生命 +1 | GameRoot.lives |
| | 护盾初启 | 开局 4 秒护盾 | PlayerShip.ShieldTime |
| | 护盾精通 | 所有护盾 +2 秒 | PlayerShip.GrantShield |
| 时空(蓝) | 蓄能增幅 | 擦弹能量 +30% | PlayerStats.EnergyGainMult |
| | 破阵强化 | 破阵伤害 +10 | CombatSystem.BurstDamageBonus |
| | 时间掌控 | 切换冻结 +0.2 秒 | SpaceShiftManager.FreezeBonus |

### 3. 内外两层养成的衔接
局内成长（Phase 3）→ PlayerStats，局外天赋（Phase 5）→ 开局叠加到同一个 PlayerStats。**先局内 Reset，再叠局外**，二者天然叠加、互不覆盖，不用改 PlayerShip 的任何逻辑。

## 三、文件改动

| 文件 | 动作 | 说明 |
|---|---|---|
| `Scripts/Progression/MetaProgress.cs` | 新增 | 货币 + 天赋树核心（TalentLine/TalentNode/TalentCatalog/MetaProgress） |
| `Scripts/Game/SaveData.cs` | 改 | 加 Stardust + TalentMask 两个 PlayerPrefs 键 |
| `Scripts/Game/BalanceConfig.cs` + `balance.txt` | 改 | 加 talent_node_cost / currency_* 4 键 |
| `Scripts/Game/GameRoot.cs` | 改 | Meta 持有 + StartGame 应用天赋 + EndGame 结算 + OpenTalent/CloseTalent/BuyTalent/ApplyTalents + inTalent 防误触 |
| `Scripts/Game/CombatSystem.cs` | 改 | 加 BurstDamageBonus，TryBurst 用叠加伤害 |
| `Scripts/SpaceShift/SpaceShiftManager.cs` | 改 | 加 FreezeBonus，冻结时长叠加 |
| `Scripts/Game/Entities/PlayerShip.cs` | 改 | 加 GrantShield() 统一护盾发放 |
| `Scripts/Skills/SkillSystem.cs` | 改 | 护盾技能改走 GrantShield |
| `Scripts/UI/HUD.cs` | 改 | 天赋树面板 + 主菜单按钮 + 结算货币 |
| `Editor/TalentIconSetup.cs` | 新增 | 复制 LAYERLAB 剑图标到 Resources/TalentIcons |

## 四、关键决策（答辩可讲）

1. **天赋不直接改 BalanceConfig**（全局静态表），而是开局叠加到本局 PlayerStats——避免污染全局配置，也让天赋与局内成长共用一套属性、天然叠加。
2. **护盾统一入口** PlayerShip.GrantShield()：道具、技能、天赋三处护盾都走这里，「护盾精通」加成对每一处生效，不散落。
3. **破阵/冻结加成用实例字段**（CombatSystem.BurstDamageBonus / SpaceShiftManager.FreezeBonus），开局注入、本局有效，不改 BalanceConfig。
4. **图标两条腿走路**：火力线用 LAYERLAB 剑图标（真用上外部资源包），生存/时空线用 ArtFactory 像素形状（零依赖兜底），资源缺失也能显示。
5. **一个 int 位掩码存 9 个天赋**：`mask & (1<<i)`，极简持久化，PlayerPrefs 一条键搞定。

## 五、验证结果

```
TALENT_ICON_OK copied=3/3
TALENT_ICON_VERIFY found=3/3
PLANEWAR_COMPILE_OK scenes=1 waves=6 evidence=10 prefabs=3 controllers=2 resLoadPrefabs=3 resLoadCtrl=2
```
零 error CS。

## 六、踩坑

- `TalentNode.Cost` 改成只读属性后，数组初始化里残留的「Cost = 100」（多空格对齐）对象初始化赋值会编译报错（只读属性不可赋初值）——已重写文件去掉所有 `Cost = 100`。

## 七、试玩验收路径

1. 主菜单按 **T** 或点「天赋树」→ 看三列节点 + 星尘余额（初始 0）。
2. 打一局（失败也有保底星尘）→ 结算界面看「本局获得星尘」。
3. 回主菜单 → 天赋树 → 点亮「火力强化」→ 再开局，子弹伤害 1→2。
4. 点「蓄能增幅」→ 擦弹能量 +7→+9（×1.3 后 9）。
