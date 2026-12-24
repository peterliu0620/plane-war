using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 平衡数值表（Phase 1 数据驱动核心）。
    ///
    /// 设计动机：重构前，伤害、速度、能量、血量这些「平衡数值」散落在 GameRoot / PlayerShip /
    /// EnemyShip 各处，改一个数值要翻三四个文件，还容易漏。现在统一收敛到这里，
    /// 从 Resources/Config/balance.txt 读取，键缺失或文件缺失时回退到内置默认值，
    /// 保证「能跑」这一条永远成立。
    ///
    /// 改表后重新开局即生效，无需改代码、无需重新编译——这就是数据驱动的意义。
    /// 后续 Phase 3/4 加技能、加敌人，只需往表里加键，不必再碰逻辑代码。
    /// </summary>
    public static class BalanceConfig
    {
        // ---- 擦弹蓄能 / 破阵机制 ----
        public static int EnergyMax = 100;
        public static float GrazeRadius = 1.05f;
        public static float GrazeInnerRadius = 0.30f;
        public static int GrazeEnergy = 7;
        public static int GrazeScore = 5;
        public static int BurstDamage = 20;
        public static float BurstInvuln = 1.6f;
        public static int BurstBulletScore = 10;

        // ---- 玩家 ----
        public static int StartLives = 3;
        public static int MaxLives = 5;
        public static float PlayerSpeed = 5.4f;
        public static float PlayerFireInterval = 0.15f;
        public static int PlayerBulletDamage = 1;
        public static float PlayerBulletSpeed = 10.5f;
        public static int MaxFireLevel = 3;
        public static float ShieldTime = 8f;

        // ---- 敌机基础数值 ----
        public static int SmallHP = 3;      public static int SmallScore = 100;   public static float SmallSize = 0.85f;
        public static int WeaverHP = 4;     public static int WeaverScore = 150;  public static float WeaverSize = 0.95f;
        public static int GunnerHP = 7;     public static int GunnerScore = 220;  public static float GunnerSize = 1.05f;
        public static int BossScore = 2000; public static float BossSize = 2.6f;

        // ---- 新敌人（Phase 4）----
        public static int SkullHP = 8;   public static int SkullScore = 320;  public static float SkullSize = 1.05f;
        public static int BoarHP = 7;    public static int BoarScore = 280;   public static float BoarSize = 1.35f;
        public static int EliteHP = 16;  public static int EliteScore = 600;  public static float EliteSize = 1.25f;
        public static int VoidHP = 11;   public static int VoidScore = 500;   public static float VoidSize = 1.0f;

        // ---- 敌弹速度 ----
        public static float EnemyBulletSpeedBase = 4.2f;
        public static float EnemyBulletSpeedPerWave = 0.18f;
        public static float BossBulletSpeedBase = 5.0f;
        public static float BossBulletSpeedPerWave = 0.22f;

        // ---- 追踪弹 / 扩散弹（Phase 4）----
        public static float HomingBulletSpeed = 3.0f;
        public static float HomingTurnRate = 2.4f;
        public static float EliteBulletSpeed = 5.4f;
        public static float VoidSpreadAngle = 0.34f;

        // ---- 元素 / 暴击（大改版新增）----
        public static float CritBaseMult = 1.5f;           // 暴击基础伤害倍率（天赋暴击伤害再往上加）
        public static float ElementBurnTime = 2.0f;        // 灼烧持续时长
        public static float ElementFireDpsPerLevel = 1.0f; // 灼烧每级每秒伤害（基础 1 + 等级×此值）
        public static float ElementPoisonTime = 3.0f;      // 中毒持续时长（比灼烧久）
        public static float ElementPoisonDpsPerLevel = 0.6f;
        public static float ElementSlowTime = 1.5f;        // 冰霜减速持续时长
        public static float ElementSlowPerLevel = 0.15f;   // 每级减速幅度（1 级 -15%，多级叠减，下限 0.35）
        public static float ElementChainRadius = 2.2f;     // 雷连锁溅射半径

        // ---- 掉落磁吸（大改版新增）----
        public static float MagnetBaseRadius = 1.6f;       // 基础磁吸半径（天赋磁吸在此之上叠加）

        // ---- 3D 稀有奖励（大改版新增）----
        public static int RiftKillsPerReward = 5;          // 3D 态每击杀 N 只敌机掉落一次「时空结晶」稀有奖励

        // ---- 掉落 / 连击 / 射线点选 ----
        public static float PickupChance = 0.14f;
        public static int PickupScore = 50;
        public static float ComboWindow = 2.2f;
        public static int MaxCombo = 9;
        public static int ClickDamage = 2;

        // ---- 技能系统 / 经验（Phase 3）----
        public static int XpSmall = 1;         // 小敌机经验球
        public static int XpWeaver = 2;        // 蛇形机经验球
        public static int XpGunner = 3;        // 炮手机经验球
        public static int XpBoss = 24;         // BOSS 总经验（散成 6 颗）
        public static int XpSkull = 4;         // 骷髅兵经验
        public static int XpBoar = 4;          // 野猪兵经验
        public static int XpElite = 8;         // 精英炮舰经验
        public static int XpVoid = 7;          // 次元破坏者经验
        public static int XpNextBase = 10;     // 升第 1 级所需经验（Phase 15 调高：升级更慢）
        public static int XpNextGrowth = 7;    // 之后每级递增（Phase 15 调高：升级更慢）

        // ---- 时空切换（Phase 2）----
        public static float ShiftFreezeTime = 0.28f;      // 切换定格时长（真实秒）
        public static float ShiftTimeScale = 0.15f;       // 定格期间的时间流速
        public static float ShiftTransitionTime = 0.9f;   // 相机过渡时长
        public static float ShiftCrackTime = 0.6f;        // 裂纹闪光时长
        public static float ShiftFov = 55f;               // 3D 态透视 FOV
        public static float ShiftScrollSpeed = 7f;        // 3D 环境向前滚动速度
        public static float ShiftEnvDepth = 30f;          // 3D 环境纵深（回收距离）

        // ---- 局外货币 / 天赋树（Phase 5）----
        public static int TalentNodeCost = 100;           // 单个天赋节点成本（星尘）
        public static int CurrencyPer100Score = 1;        // 得分每 100 兑换星尘
        public static int CurrencyPerWave = 20;           // 每到达一波奖励星尘
        public static int CurrencyWinBonus = 150;         // 通关额外奖励星尘

        static BalanceConfig() { Load(); }

        /// <summary>重新读表；键缺失时保留/回退默认值。</summary>
        public static void Load()
        {
            var map = new Dictionary<string, string>();
            TextAsset asset = Resources.Load<TextAsset>("Config/balance");
            if (asset != null)
            {
                string[] lines = asset.text.Replace("\r", "").Split('\n');
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    if (key.Length > 0 && !map.ContainsKey(key)) map[key] = val;
                }
            }

            EnergyMax              = GetInt(map, "energy_max", 100);
            GrazeRadius            = GetFloat(map, "graze_radius", 1.05f);
            GrazeInnerRadius       = GetFloat(map, "graze_inner_radius", 0.30f);
            GrazeEnergy            = GetInt(map, "graze_energy", 7);
            GrazeScore             = GetInt(map, "graze_score", 5);
            BurstDamage            = GetInt(map, "burst_damage", 20);
            BurstInvuln            = GetFloat(map, "burst_invuln", 1.6f);
            BurstBulletScore       = GetInt(map, "burst_bullet_score", 10);

            StartLives             = GetInt(map, "start_lives", 3);
            MaxLives               = GetInt(map, "max_lives", 5);
            PlayerSpeed            = GetFloat(map, "player_speed", 5.4f);
            PlayerFireInterval     = GetFloat(map, "player_fire_interval", 0.15f);
            PlayerBulletDamage     = GetInt(map, "player_bullet_damage", 1);
            PlayerBulletSpeed      = GetFloat(map, "player_bullet_speed", 10.5f);
            MaxFireLevel           = GetInt(map, "max_fire_level", 3);
            ShieldTime             = GetFloat(map, "shield_time", 8f);

            SmallHP                = GetInt(map, "small_hp", 3);
            SmallScore             = GetInt(map, "small_score", 100);
            SmallSize              = GetFloat(map, "small_size", 0.85f);
            WeaverHP               = GetInt(map, "weaver_hp", 4);
            WeaverScore            = GetInt(map, "weaver_score", 150);
            WeaverSize             = GetFloat(map, "weaver_size", 0.95f);
            GunnerHP               = GetInt(map, "gunner_hp", 7);
            GunnerScore            = GetInt(map, "gunner_score", 220);
            GunnerSize             = GetFloat(map, "gunner_size", 1.05f);
            BossScore              = GetInt(map, "boss_score", 2000);
            BossSize               = GetFloat(map, "boss_size", 2.6f);

            SkullHP                = GetInt(map, "skull_hp", 8);
            SkullScore             = GetInt(map, "skull_score", 320);
            SkullSize              = GetFloat(map, "skull_size", 1.05f);
            BoarHP                 = GetInt(map, "boar_hp", 7);
            BoarScore              = GetInt(map, "boar_score", 280);
            BoarSize               = GetFloat(map, "boar_size", 1.35f);
            EliteHP                = GetInt(map, "elite_hp", 16);
            EliteScore             = GetInt(map, "elite_score", 600);
            EliteSize              = GetFloat(map, "elite_size", 1.25f);
            VoidHP                 = GetInt(map, "void_hp", 11);
            VoidScore              = GetInt(map, "void_score", 500);
            VoidSize               = GetFloat(map, "void_size", 1.0f);

            EnemyBulletSpeedBase   = GetFloat(map, "enemy_bullet_speed_base", 4.2f);
            EnemyBulletSpeedPerWave = GetFloat(map, "enemy_bullet_speed_per_wave", 0.18f);
            BossBulletSpeedBase    = GetFloat(map, "boss_bullet_speed_base", 5.0f);
            BossBulletSpeedPerWave = GetFloat(map, "boss_bullet_speed_per_wave", 0.22f);

            HomingBulletSpeed      = GetFloat(map, "homing_bullet_speed", 3.0f);
            HomingTurnRate         = GetFloat(map, "homing_turn_rate", 2.4f);
            EliteBulletSpeed       = GetFloat(map, "elite_bullet_speed", 5.4f);
            VoidSpreadAngle        = GetFloat(map, "void_spread_angle", 0.34f);

            CritBaseMult           = GetFloat(map, "crit_base_mult", 1.5f);
            ElementBurnTime        = GetFloat(map, "element_burn_time", 2.0f);
            ElementFireDpsPerLevel = GetFloat(map, "element_fire_dps_per_level", 1.0f);
            ElementPoisonTime      = GetFloat(map, "element_poison_time", 3.0f);
            ElementPoisonDpsPerLevel = GetFloat(map, "element_poison_dps_per_level", 0.6f);
            ElementSlowTime        = GetFloat(map, "element_slow_time", 1.5f);
            ElementSlowPerLevel    = GetFloat(map, "element_slow_per_level", 0.15f);
            ElementChainRadius     = GetFloat(map, "element_chain_radius", 2.2f);
            MagnetBaseRadius       = GetFloat(map, "magnet_base_radius", 1.6f);
            RiftKillsPerReward     = GetInt(map, "rift_kills_per_reward", 5);

            PickupChance           = GetFloat(map, "pickup_chance", 0.14f);
            PickupScore            = GetInt(map, "pickup_score", 50);
            ComboWindow            = GetFloat(map, "combo_window", 2.2f);
            MaxCombo               = GetInt(map, "max_combo", 9);
            ClickDamage            = GetInt(map, "click_damage", 2);

            XpSmall                = GetInt(map, "xp_small", 1);
            XpWeaver               = GetInt(map, "xp_weaver", 2);
            XpGunner               = GetInt(map, "xp_gunner", 3);
            XpBoss                 = GetInt(map, "xp_boss", 24);
            XpSkull                = GetInt(map, "xp_skull", 4);
            XpBoar                 = GetInt(map, "xp_boar", 4);
            XpElite                = GetInt(map, "xp_elite", 8);
            XpVoid                 = GetInt(map, "xp_void", 7);
            XpNextBase             = GetInt(map, "xp_next_base", 10);
            XpNextGrowth           = GetInt(map, "xp_next_growth", 7);

            ShiftFreezeTime        = GetFloat(map, "shift_freeze_time", 0.28f);
            ShiftTimeScale         = GetFloat(map, "shift_time_scale", 0.15f);
            ShiftTransitionTime    = GetFloat(map, "shift_transition_time", 0.9f);
            ShiftCrackTime         = GetFloat(map, "shift_crack_time", 0.6f);
            ShiftFov               = GetFloat(map, "shift_fov", 55f);
            ShiftScrollSpeed       = GetFloat(map, "shift_scroll_speed", 7f);
            ShiftEnvDepth          = GetFloat(map, "shift_env_depth", 30f);

            TalentNodeCost         = GetInt(map, "talent_node_cost", 100);
            CurrencyPer100Score    = GetInt(map, "currency_per_100_score", 1);
            CurrencyPerWave        = GetInt(map, "currency_per_wave", 20);
            CurrencyWinBonus       = GetInt(map, "currency_win_bonus", 150);
        }

        private static int GetInt(Dictionary<string, string> m, string k, int def)
        {
            string s;
            if (m.TryGetValue(k, out s))
            {
                int v;
                if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
            }
            return def;
        }

        private static float GetFloat(Dictionary<string, string> m, string k, float def)
        {
            string s;
            if (m.TryGetValue(k, out s))
            {
                float v;
                if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            }
            return def;
        }
    }
}
