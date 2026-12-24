namespace PlaneWar
{
    /// <summary>
    /// 玩家局内成长属性（Phase 3 技能系统建立，本次大改版扩展为「技能 + 天赋」共用载体）。
    ///
    /// 职责分工：技能系统（SkillSystem）与天赋树（MetaProgress → GameRoot.ApplyTalents）
    /// 负责「写入」，玩家（PlayerShip）、战斗系统（CombatSystem）、无人机（DroneShip）、
    /// 子弹（Bullet）负责「读取」。
    ///
    /// 两类来源写入同一套字段：
    ///   局内成长（每局 Reset 归零）——击杀升级三选一；
    ///   局外天赋（每局由 ApplyTalents 叠加）——永久生效、跨局保留。
    /// 两者天然累加，共用一套「变强」的具象化数值。
    ///
    /// 本次大改版新增的概念：
    ///   小飞机战斗 → DroneCount / DroneDamage / DroneFireRateMult（无人机僚机）
    ///   元素        → Fire/Frost/Lightning/Poison 四级元素（灼烧/减速/连锁/中毒）
    ///   暴击        → CritChance / CritDamageBonus
    ///   减伤        → DamageResistMult（折算成闪避概率）
    ///   吸血        → Lifesteal（击杀回血概率）
    ///   奖励提升    → XpGainMult / StardustGainMult / MagnetRangeBonus / PickupChanceBonus
    /// </summary>
    public class PlayerStats
    {
        // ---- 火力（Phase 3 已有）----
        public int DamageBonus;               // 子弹额外伤害（叠在基础伤害上）
        public int ExtraBullets;              // 额外弹道数：0=单发，1=双发，2=三发…
        public float FireIntervalMult = 1f;   // 射击间隔倍率（乘在射击间隔上，越小越快）
        public float BulletSpeedMult = 1f;    // 子弹速度倍率
        public int Pierce;                    // 子弹穿透次数（命中敌人后不消失、可继续飞）

        // ---- 暴击（新）----
        public float CritChance;              // 暴击概率 0~1（上限 0.6）
        public float CritDamageBonus;         // 暴击伤害额外倍率（基础 1.5 倍，此值累加）

        // ---- 元素（新）四级，等级越高伤害/效果越强 ----
        public int FireLevel;                 // 火：灼烧持续伤害
        public int FrostLevel;                // 冰：减速
        public int LightningLevel;            // 雷：连锁溅射
        public int PoisonLevel;               // 毒：中毒持续伤害

        // ---- 无人机僚机（新）----
        public int DroneCount;                // 无人机数量（0=无）
        public int DroneDamage;               // 无人机子弹伤害
        public float DroneFireRateMult = 1f;  // 无人机射速倍率（越小越快）

        // ---- 生存（新）----
        public float DamageResistMult = 1f;   // 减伤倍率（<1 减伤，折算成闪避概率 1-此值）
        public int Lifesteal;                 // 击杀回血概率（0~100，百分比）

        // ---- 机动 / 蓄能（Phase 3 已有 + 新）----
        public float MoveSpeedMult = 1f;      // 移动速度倍率
        public float EnergyGainMult = 1f;     // 擦弹能量获取倍率

        // ---- 奖励提升（新）----
        public float XpGainMult = 1f;         // 经验获取倍率
        public float StardustGainMult = 1f;   // 星尘获取倍率
        public float MagnetRangeBonus;        // 磁吸范围加成（世界单位，加到基础磁吸圈上）
        public float PickupChanceBonus;       // 掉落率加成（加到基础掉落率上）

        /// <summary>每局开始复位，保证局内成长只在本局生效。</summary>
        public void Reset()
        {
            DamageBonus = 0;
            ExtraBullets = 0;
            FireIntervalMult = 1f;
            BulletSpeedMult = 1f;
            Pierce = 0;
            CritChance = 0f;
            CritDamageBonus = 0f;
            FireLevel = 0;
            FrostLevel = 0;
            LightningLevel = 0;
            PoisonLevel = 0;
            DroneCount = 0;
            DroneDamage = 0;
            DroneFireRateMult = 1f;
            DamageResistMult = 1f;
            Lifesteal = 0;
            MoveSpeedMult = 1f;
            EnergyGainMult = 1f;
            XpGainMult = 1f;
            StardustGainMult = 1f;
            MagnetRangeBonus = 0f;
            PickupChanceBonus = 0f;
        }
    }
}
