using System.Collections.Generic;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>技能标识：9 种可选强化，对应「主角在关卡中变强」的 9 条成长线。</summary>
    public enum SkillId
    {
        Damage,       // 火力强化：子弹伤害 +1
        MultiShot,    // 多重弹道：弹道 +2
        RapidFire,    // 急速射击：射击间隔 ×0.85
        BulletSpeed,  // 高速弹药：子弹速度 ×1.25
        MoveSpeed,    // 灵动推进：移动速度 ×1.12
        Pierce,       // 穿透弹：穿透 +1
        Shield,       // 能量护盾：立即获得限时护盾
        Heal,         // 战地修复：回复 1 条命
        EnergyBoost   // 蓄能增幅：擦弹能量获取 ×1.4
    }

    /// <summary>
    /// 单个技能的展示定义：名称、描述、图标形状（复用 ArtFactory 像素形状）、主题色。
    /// 名称/描述是「显示层」数据，效果数值在 SkillSystem.Apply 里实现。
    /// </summary>
    public class SkillDef
    {
        public SkillId Id;
        public string Name;
        public string Desc;
        public string Icon;     // ArtFactory 里的形状名，如 "pickup_fire"
        public Color Color;
        public int Weight = 3;  // Phase 15：稀有度权重（越大越常见，1=稀有，3=常见）
    }

    /// <summary>技能目录：9 种技能的静态清单，三选一从这里抽。</summary>
    public static class SkillCatalog
    {
        public static readonly List<SkillDef> All = new List<SkillDef>
        {
            // Phase 15：Weight 为稀有度权重（越大越常见）。成长强词条稀有(1)、中等(2)、保命/机动常见(3)。
            new SkillDef { Id = SkillId.Damage,      Name = "火力强化", Desc = "子弹伤害 +1",           Icon = "pickup_fire",   Color = new Color(1f, 0.62f, 0.30f), Weight = 2 },
            new SkillDef { Id = SkillId.MultiShot,   Name = "多重弹道", Desc = "弹道 +1（横向散射）",     Icon = "spark",         Color = new Color(1f, 0.85f, 0.40f), Weight = 1 },
            new SkillDef { Id = SkillId.RapidFire,   Name = "急速射击", Desc = "射击间隔 -8%",           Icon = "star",          Color = new Color(0.45f, 0.90f, 1f), Weight = 1 },
            new SkillDef { Id = SkillId.BulletSpeed, Name = "高速弹药", Desc = "子弹速度 +15%",          Icon = "bullet_player", Color = new Color(0.55f, 1f, 0.75f), Weight = 2 },
            new SkillDef { Id = SkillId.MoveSpeed,   Name = "灵动推进", Desc = "移动速度 +8%",           Icon = "shield_ring",   Color = new Color(0.70f, 0.90f, 1f), Weight = 3 },
            new SkillDef { Id = SkillId.Pierce,      Name = "穿透弹",   Desc = "子弹可穿透 1 个敌人",     Icon = "bullet_boss",   Color = new Color(1f, 0.55f, 0.92f), Weight = 1 },
            new SkillDef { Id = SkillId.Shield,      Name = "能量护盾", Desc = "立即获得护盾",           Icon = "pickup_shield", Color = new Color(0.40f, 0.95f, 1f), Weight = 3 },
            new SkillDef { Id = SkillId.Heal,        Name = "战地修复", Desc = "回复 1 条命（不超上限）",  Icon = "pickup_hp",     Color = new Color(1f, 0.50f, 0.50f), Weight = 3 },
            new SkillDef { Id = SkillId.EnergyBoost, Name = "蓄能增幅", Desc = "擦弹能量获取 +25%",       Icon = "pickup_xp",     Color = new Color(0.40f, 1f, 0.60f), Weight = 2 },
        };
    }

    /// <summary>
    /// 技能系统（Phase 3 核心）：经验累积 → 升级 → 三选一强化。
    ///
    /// 流程：击杀敌人掉经验球 → 玩家拾取 → AddXP 累积经验 → 攒满 XpNext 升级 →
    /// 主控进入「升级中」暂停态、弹出三选一 → 玩家选一张 → Apply 写入 PlayerStats。
    ///
    /// 不是 MonoBehaviour：与 WaveDirector / DebrisSystem 一样，由 GameRoot 持有并驱动，
    /// 保持「逻辑与宿主分离」的同一套分层约定。
    /// </summary>
    public class SkillSystem
    {
        public readonly PlayerStats Stats = new PlayerStats();

        private readonly GameRoot root;

        public int Level = 1;   // 当前等级（1 起）
        public int Xp = 0;      // 当前等级内已累积经验
        public int XpNext;      // 升到下一级所需经验

        public SkillSystem(GameRoot root)
        {
            this.root = root;
            XpNext = BalanceConfig.XpNextBase;
        }

        /// <summary>每局开始：等级、经验、成长属性全部归零。</summary>
        public void Reset()
        {
            Level = 1;
            Xp = 0;
            XpNext = BalanceConfig.XpNextBase;
            Stats.Reset();
        }

        /// <summary>
        /// 经验累积入口。一次只结算一级：若经验溢出到下一级，剩余经验保留，
        /// 由下一次拾取继续触发，避免「一次捡球连跳多级却只弹一次窗」的选择丢失。
        /// </summary>
        public void AddXP(int amount)
        {
            if (amount <= 0 || root.State != GameState.Playing) return;

            Xp += amount;
            if (Xp >= XpNext)
            {
                Xp -= XpNext;
                Level++;
                XpNext = BalanceConfig.XpNextBase + (Level - 1) * BalanceConfig.XpNextGrowth;
                root.EnterLevelUp();
            }

            if (root.Hud != null) root.Hud.SetXp(Level, Xp, XpNext);
        }

        /// <summary>
        /// 三选一抽取（Phase 15 加权）：从 9 种技能里按 Weight 加权随机取 3 种不重复。
        /// 稀有词条（Weight=1）出现概率低、常见词条（Weight=3）更容易刷到——让「拿到强属性」变难。
        /// </summary>
        public List<SkillDef> RollChoices()
        {
            var pool = new List<SkillDef>(SkillCatalog.All);
            var picks = new List<SkillDef>();
            for (int i = 0; i < 3 && pool.Count > 0; i++)
            {
                int total = 0;
                for (int j = 0; j < pool.Count; j++) total += Mathf.Max(1, pool[j].Weight);

                int roll = Random.Range(0, total);
                int acc = 0;
                int chosen = 0;
                for (int j = 0; j < pool.Count; j++)
                {
                    acc += Mathf.Max(1, pool[j].Weight);
                    if (roll < acc) { chosen = j; break; }
                }
                picks.Add(pool[chosen]);
                pool.RemoveAt(chosen);
            }
            return picks;
        }

        /// <summary>把选中的技能效果写入 PlayerStats（或触发即时效果）。</summary>
        public void Apply(SkillDef def)
        {
            switch (def.Id)
            {
                // Phase 15：词条数值整体调弱（成长曲线更平缓，配合升级经验提高一起拉长变强节奏）
                case SkillId.Damage:       Stats.DamageBonus += 1; break;
                case SkillId.MultiShot:    Stats.ExtraBullets += 1; break;         // +2 → +1
                case SkillId.RapidFire:    Stats.FireIntervalMult *= 0.92f; break; // 0.85 → 0.92（-8%）
                case SkillId.BulletSpeed:  Stats.BulletSpeedMult *= 1.15f; break;  // 1.25 → 1.15
                case SkillId.MoveSpeed:    Stats.MoveSpeedMult *= 1.08f; break;    // 1.12 → 1.08
                case SkillId.Pierce:       Stats.Pierce += 1; break;
                case SkillId.Shield:
                    if (root.Player != null) root.Player.GrantShield();
                    break;
                case SkillId.Heal:         root.HealOneLife(); break;
                case SkillId.EnergyBoost:  Stats.EnergyGainMult *= 1.25f; break;   // 1.4 → 1.25
            }
        }

        /// <summary>升级弹窗底部的属性摘要，让玩家一眼看到「我变强了多少」。</summary>
        public string Summary()
        {
            return "伤害 " + (BalanceConfig.PlayerBulletDamage + Stats.DamageBonus)
                 + " · 弹道 " + (1 + Stats.ExtraBullets)
                 + " · 射速 x" + Stats.FireIntervalMult.ToString("0.00")
                 + " · 移速 x" + Stats.MoveSpeedMult.ToString("0.00")
                 + " · 穿透 " + Stats.Pierce;
        }
    }
}
