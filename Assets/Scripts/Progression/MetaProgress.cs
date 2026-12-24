using System.Collections.Generic;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 天赋节点对应的效果类型（本次大改版：16 节点 → 100 节点，类型从 12 种扩到 28 种）。
    /// 每个节点只挂一种效果 + 一个数值，效果叠加时再汇总。
    /// 新引入概念：暴击 / 四元素（火冰雷毒）/ 无人机僚机 / 减伤闪避 / 吸血 / 奖励提升（星尘·经验·磁吸·掉落·通关红利）。
    /// </summary>
    public enum TalentStat
    {
        None,          // 根节点：无效果

        // ---- 火力 ----
        Damage,        // int 加：子弹伤害
        Bullets,       // int 加：额外弹道
        FireInterval,  // float 乘：射击间隔倍率（越小越快）
        BulletSpeed,   // float 乘：子弹速度倍率
        Pierce,        // int 加：子弹穿透次数
        CritChance,    // float 加：暴击概率
        CritDamage,    // float 加：暴击伤害额外倍率

        // ---- 元素（新）----
        Fire,          // int 加：火焰灼烧等级
        Frost,         // int 加：冰霜减速等级
        Lightning,     // int 加：闪电连锁等级
        Poison,        // int 加：剧毒等级
        AllElement,    // int 加：全元素等级 +1（四元素各 +1）

        // ---- 无人机僚机（新）----
        DroneCount,    // int 加：无人机数量
        DroneDamage,   // int 加：无人机子弹伤害
        DroneFireRate, // float 乘：无人机射速倍率（越小越快）

        // ---- 生存 ----
        ExtraLives,    // int 加：起始生命
        MaxLives,      // int 加：生命上限
        StartShield,   // float 加：开局护盾秒数
        ShieldBonus,   // float 加：所有护盾时长加成秒数
        DamageResist,  // float 乘：受击减伤倍率（折算成闪避概率）
        Lifesteal,     // int 加：击杀回复 1 命概率（百分比）

        // ---- 机动 / 蓄能 ----
        MoveSpeed,     // float 乘：移动速度倍率
        EnergyGain,    // float 乘：擦弹能量倍率
        BurstDamage,   // int 加：破阵伤害
        FreezeBonus,   // float 加：时空切换冻结时长加成秒数

        // ---- 奖励提升（新）----
        StardustGain,  // float 乘：星尘获取倍率
        XpGain,        // float 乘：经验获取倍率
        MagnetRange,   // float 加：拾取磁吸范围（世界单位）
        PickupChance,  // float 加：道具掉落率
        WinBonus,      // int 加：通关额外星尘
    }

    /// <summary>
    /// 单个天赋节点。相比 Phase 5 的「三线平铺」，升级成「6 大枝干树状向上延伸」：
    ///   每个节点有 Parent（父节点 index，根为 -1）、Layer（枝干内层号）、Pos（UI 布局坐标）、
    ///   Stat（效果类型）、Value（数值）、Cost（成本，根免费）。
    /// 每个节点提升都很小，靠「多节点累加」变强，符合「养成」的节奏感。
    /// </summary>
    public class TalentNode
    {
        public int Index;
        public string Name;
        public string Desc;      // 效果描述（显示在节点卡里）
        public int Parent;       // 父节点 index，根 = -1
        public int Layer;        // 枝干内层号：根=0，越大越靠上
        public TalentStat Stat;  // 效果类型
        public float Value;      // 效果数值
        public int Cost;         // 星尘成本（根 = 0）
        public Color Tint;       // 节点配色（六大枝干 + 根）
        public Vector2 Pos;      // UI 布局坐标（1920×1080 基准，中心原点，y 向上）
    }

    /// <summary>
    /// 天赋树静态目录（100 节点，树状向上延伸）。
    /// 结构：根节点 0「觉醒核心」免费自动点亮，向上分 6 大枝干——
    ///   火力（红橙）/ 元素（紫）/ 无人机（青）/ 生存（绿）/ 机动（蓝）/ 财富（金）。
    /// 每枝是一条向上延伸的链，父子连线贯穿整枝；从根发散出 6 条枝干即「树状」形态。
    /// 数据由 static 构造函数程序化生成，避免手写 100 个 new 出错。
    /// </summary>
    public static class TalentCatalog
    {
        public static readonly Color FireCol    = new Color(1f, 0.62f, 0.42f);
        public static readonly Color ElementCol = new Color(0.85f, 0.55f, 1f);
        public static readonly Color DroneCol   = new Color(0.45f, 0.95f, 1f);
        public static readonly Color SurvCol    = new Color(0.52f, 1f, 0.70f);
        public static readonly Color MobilityCol= new Color(0.55f, 0.72f, 1f);
        public static readonly Color WealthCol  = new Color(1f, 0.85f, 0.40f);
        public static readonly Color RootCol    = new Color(1f, 0.86f, 0.45f);

        public static readonly TalentNode[] Nodes;

        static TalentCatalog()
        {
            var list = new List<TalentNode>();
            list.Add(new TalentNode { Index = 0, Name = "觉醒核心", Desc = "解锁天赋树", Parent = -1, Layer = 0,
                                      Stat = TalentStat.None, Value = 0, Cost = 0, Tint = RootCol,
                                      Pos = new Vector2(0f, -520f) });

            Branch(list, FireCol, -700f, "火力", new Spec[]
            {
                new Spec(TalentStat.Damage,        1,    60,  "弹头强化 I",  "子弹伤害 +1"),
                new Spec(TalentStat.Damage,        1,    70,  "弹头强化 II", "子弹伤害 +1"),
                new Spec(TalentStat.Damage,        1,    80,  "弹头强化 III","子弹伤害 +1"),
                new Spec(TalentStat.Bullets,       1,    90,  "多管并联 I",  "弹道 +1（横向散射）"),
                new Spec(TalentStat.Bullets,       1,   100,  "多管并联 II", "弹道 +1"),
                new Spec(TalentStat.FireInterval,  0.97f,80,  "急速射击 I",  "射击间隔 -3%"),
                new Spec(TalentStat.FireInterval,  0.97f,90,  "急速射击 II", "射击间隔 -3%"),
                new Spec(TalentStat.BulletSpeed,   1.06f,70,  "高速弹药 I",  "子弹速度 +6%"),
                new Spec(TalentStat.BulletSpeed,   1.06f,80,  "高速弹药 II", "子弹速度 +6%"),
                new Spec(TalentStat.Pierce,        1,    90,  "穿甲弹头 I",  "子弹穿透 +1"),
                new Spec(TalentStat.Pierce,        1,   100,  "穿甲弹头 II", "子弹穿透 +1"),
                new Spec(TalentStat.CritChance,    0.05f,80,  "致命打击 I",  "暴击率 +5%"),
                new Spec(TalentStat.CritChance,    0.05f,90,  "致命打击 II", "暴击率 +5%"),
                new Spec(TalentStat.CritDamage,    0.30f,80,  "暴击强化 I",  "暴击伤害 +30%"),
                new Spec(TalentStat.CritDamage,    0.30f,90,  "暴击强化 II", "暴击伤害 +30%"),
                new Spec(TalentStat.Damage,        2,   150,  "火力全开",    "子弹伤害 +2"),
                new Spec(TalentStat.Bullets,       1,   160,  "弹幕大师",    "弹道 +1"),
            });

            Branch(list, ElementCol, -420f, "元素", new Spec[]
            {
                new Spec(TalentStat.Fire,         1,    60,  "烈焰 I",   "子弹附带灼烧 · 等级 +1"),
                new Spec(TalentStat.Fire,         1,    80,  "烈焰 II",  "灼烧等级 +1"),
                new Spec(TalentStat.Fire,         1,   100,  "烈焰 III", "灼烧等级 +1"),
                new Spec(TalentStat.Frost,        1,    60,  "寒霜 I",   "子弹附带冰霜 · 减速 · 等级 +1"),
                new Spec(TalentStat.Frost,        1,    80,  "寒霜 II",  "冰霜等级 +1"),
                new Spec(TalentStat.Frost,        1,   100,  "寒霜 III", "冰霜等级 +1"),
                new Spec(TalentStat.Lightning,    1,    60,  "雷霆 I",   "子弹附带闪电 · 连锁 · 等级 +1"),
                new Spec(TalentStat.Lightning,    1,    80,  "雷霆 II",  "闪电等级 +1"),
                new Spec(TalentStat.Lightning,    1,   100,  "雷霆 III", "闪电等级 +1"),
                new Spec(TalentStat.Poison,       1,    60,  "剧毒 I",   "子弹附带剧毒 · 等级 +1"),
                new Spec(TalentStat.Poison,       1,    80,  "剧毒 II",  "剧毒等级 +1"),
                new Spec(TalentStat.Poison,       1,   100,  "剧毒 III", "剧毒等级 +1"),
                new Spec(TalentStat.AllElement,   1,   120,  "元素精通 I", "全元素等级 +1"),
                new Spec(TalentStat.AllElement,   1,   140,  "元素精通 II","全元素等级 +1"),
                new Spec(TalentStat.Fire,         1,   120,  "灼烧强化",  "灼烧等级 +1"),
                new Spec(TalentStat.Lightning,    1,   120,  "连锁强化",  "闪电连锁等级 +1"),
                new Spec(TalentStat.AllElement,   1,   180,  "元素主宰",  "全元素等级 +1"),
            });

            Branch(list, DroneCol, -140f, "无人机", new Spec[]
            {
                new Spec(TalentStat.DroneCount,   1,   100,  "无人机原型 I",  "僚机 +1（自动射击）"),
                new Spec(TalentStat.DroneCount,   1,   120,  "无人机原型 II", "僚机 +1"),
                new Spec(TalentStat.DroneDamage,  1,    60,  "机炮强化 I",    "僚机伤害 +1"),
                new Spec(TalentStat.DroneDamage,  1,    70,  "机炮强化 II",   "僚机伤害 +1"),
                new Spec(TalentStat.DroneDamage,  1,    80,  "机炮强化 III",  "僚机伤害 +1"),
                new Spec(TalentStat.DroneFireRate,0.95f,70,  "急速机炮 I",    "僚机射速 +5%"),
                new Spec(TalentStat.DroneFireRate,0.95f,80,  "急速机炮 II",   "僚机射速 +5%"),
                new Spec(TalentStat.DroneCount,   1,   140,  "无人机原型 III","僚机 +1"),
                new Spec(TalentStat.DroneDamage,  1,    90,  "机炮强化 IV",   "僚机伤害 +1"),
                new Spec(TalentStat.DroneCount,   1,   160,  "无人机原型 IV", "僚机 +1"),
                new Spec(TalentStat.DroneFireRate,0.93f,90,  "急速机炮 III",  "僚机射速 +7%"),
                new Spec(TalentStat.DroneDamage,  2,   110,  "机炮强化 V",    "僚机伤害 +2"),
                new Spec(TalentStat.DroneCount,   1,   180,  "无人机原型 V",  "僚机 +1"),
                new Spec(TalentStat.DroneCount,   1,   200,  "无人机大队",    "僚机 +1"),
                new Spec(TalentStat.DroneDamage,  2,   130,  "机炮强化 VI",   "僚机伤害 +2"),
                new Spec(TalentStat.DroneCount,   2,   250,  "无人机王",      "僚机 +2"),
            });

            Branch(list, SurvCol, 140f, "生存", new Spec[]
            {
                new Spec(TalentStat.ExtraLives,   1,    60,  "生命强化 I",  "起始生命 +1"),
                new Spec(TalentStat.ExtraLives,   1,    70,  "生命强化 II", "起始生命 +1"),
                new Spec(TalentStat.MaxLives,     1,    70,  "生命上限 I",  "生命上限 +1"),
                new Spec(TalentStat.StartShield,  2,    60,  "护盾初启 I",  "开局护盾 +2 秒"),
                new Spec(TalentStat.StartShield,  2,    70,  "护盾初启 II", "开局护盾 +2 秒"),
                new Spec(TalentStat.ShieldBonus,  1,    60,  "护盾精通 I",  "护盾时长 +1 秒"),
                new Spec(TalentStat.ShieldBonus,  1,    70,  "护盾精通 II", "护盾时长 +1 秒"),
                new Spec(TalentStat.DamageResist, 0.95f,80,  "减伤 I",      "受击闪避 +5%"),
                new Spec(TalentStat.DamageResist, 0.95f,90,  "减伤 II",     "受击闪避 +5%"),
                new Spec(TalentStat.DamageResist, 0.94f,100, "减伤 III",    "受击闪避 +6%"),
                new Spec(TalentStat.ExtraLives,   1,    80,  "生命强化 III","起始生命 +1"),
                new Spec(TalentStat.MaxLives,     1,    80,  "生命上限 II", "生命上限 +1"),
                new Spec(TalentStat.ShieldBonus,  1,    80,  "护盾精通 III","护盾时长 +1 秒"),
                new Spec(TalentStat.Lifesteal,    10,   70,  "吸血 I",      "击杀回复 1 命概率 +10%"),
                new Spec(TalentStat.Lifesteal,    10,   80,  "吸血 II",     "击杀回复概率 +10%"),
                new Spec(TalentStat.DamageResist, 0.93f,120, "减伤 IV",     "受击闪避 +7%"),
                new Spec(TalentStat.ExtraLives,   1,   150,  "不灭",        "起始生命 +1"),
            });

            Branch(list, MobilityCol, 420f, "机动", new Spec[]
            {
                new Spec(TalentStat.MoveSpeed,    1.05f,50,  "灵动推进 I",  "移动速度 +5%"),
                new Spec(TalentStat.MoveSpeed,    1.05f,60,  "灵动推进 II", "移动速度 +5%"),
                new Spec(TalentStat.MoveSpeed,    1.05f,70,  "灵动推进 III","移动速度 +5%"),
                new Spec(TalentStat.EnergyGain,   1.08f,60,  "蓄能增幅 I",  "擦弹能量 +8%"),
                new Spec(TalentStat.EnergyGain,   1.08f,70,  "蓄能增幅 II", "擦弹能量 +8%"),
                new Spec(TalentStat.BurstDamage,  5,    60,  "破阵强化 I",  "破阵伤害 +5"),
                new Spec(TalentStat.BurstDamage,  5,    70,  "破阵强化 II", "破阵伤害 +5"),
                new Spec(TalentStat.FreezeBonus,  0.15f,60,  "时间掌控 I",  "切换冻结 +0.15 秒"),
                new Spec(TalentStat.FreezeBonus,  0.15f,70,  "时间掌控 II", "切换冻结 +0.15 秒"),
                new Spec(TalentStat.MoveSpeed,    1.05f,80,  "灵动推进 IV", "移动速度 +5%"),
                new Spec(TalentStat.EnergyGain,   1.08f,80,  "蓄能增幅 III","擦弹能量 +8%"),
                new Spec(TalentStat.BurstDamage,  5,    80,  "破阵强化 III","破阵伤害 +5"),
                new Spec(TalentStat.MoveSpeed,    1.04f,90,  "灵动推进 V",  "移动速度 +4%"),
                new Spec(TalentStat.EnergyGain,   1.06f,90,  "蓄能增幅 IV", "擦弹能量 +6%"),
                new Spec(TalentStat.BurstDamage,  10,   100, "破阵强化 IV", "破阵伤害 +10"),
                new Spec(TalentStat.FreezeBonus,  0.20f,90,  "时间掌控 III","切换冻结 +0.2 秒"),
            });

            Branch(list, WealthCol, 700f, "财富", new Spec[]
            {
                new Spec(TalentStat.StardustGain, 1.10f,60,  "星尘共鸣 I",  "星尘获取 +10%"),
                new Spec(TalentStat.StardustGain, 1.10f,70,  "星尘共鸣 II", "星尘获取 +10%"),
                new Spec(TalentStat.XpGain,       1.10f,50,  "经验汲取 I",  "经验获取 +10%"),
                new Spec(TalentStat.XpGain,       1.10f,60,  "经验汲取 II", "经验获取 +10%"),
                new Spec(TalentStat.MagnetRange,  1.5f, 50,  "磁力核心 I",  "拾取磁吸范围 +1.5"),
                new Spec(TalentStat.MagnetRange,  1.5f, 60,  "磁力核心 II", "拾取磁吸范围 +1.5"),
                new Spec(TalentStat.MagnetRange,  1.5f, 70,  "磁力核心 III","拾取磁吸范围 +1.5"),
                new Spec(TalentStat.PickupChance, 0.02f,60,  "幸运掉落 I",  "道具掉落率 +2%"),
                new Spec(TalentStat.PickupChance, 0.02f,70,  "幸运掉落 II", "道具掉落率 +2%"),
                new Spec(TalentStat.StardustGain, 1.10f,80,  "星尘共鸣 III","星尘获取 +10%"),
                new Spec(TalentStat.XpGain,       1.10f,70,  "经验汲取 III","经验获取 +10%"),
                new Spec(TalentStat.MagnetRange,  1.5f, 80,  "磁力核心 IV", "拾取磁吸范围 +1.5"),
                new Spec(TalentStat.PickupChance, 0.03f,80,  "幸运掉落 III","道具掉落率 +3%"),
                new Spec(TalentStat.WinBonus,     50,   90,  "通关红利 I",  "通关额外星尘 +50"),
                new Spec(TalentStat.WinBonus,     50,   100, "通关红利 II", "通关额外星尘 +50"),
                new Spec(TalentStat.StardustGain, 1.20f,150, "财富王",      "星尘获取 +20%"),
            });

            Nodes = list.ToArray();
        }

        /// <summary>枝干内节点序列的紧凑描述（生成器用）。</summary>
        private struct Spec
        {
            public TalentStat Stat; public float Value; public int Cost; public string Name; public string Desc;
            public Spec(TalentStat s, float v, int c, string n, string d)
            { Stat = s; Value = v; Cost = c; Name = n; Desc = d; }
        }

        /// <summary>把一条「枝干」展开成向上延伸的链：第一个节点挂根，其余链式父子相连。</summary>
        private static void Branch(List<TalentNode> list, Color tint, float x, string lineName, Spec[] specs)
        {
            float y = -330f;      // 枝干起点（在根上方）
            const float step = 125f;
            int parent = 0;       // 第一节点父 = 根
            for (int i = 0; i < specs.Length; i++)
            {
                Spec s = specs[i];
                var node = new TalentNode
                {
                    Index = list.Count,
                    Name = s.Name,
                    Desc = s.Desc,
                    Parent = parent,
                    Layer = i + 1,
                    Stat = s.Stat,
                    Value = s.Value,
                    Cost = s.Cost,
                    Tint = tint,
                    Pos = new Vector2(x, y)
                };
                list.Add(node);
                parent = node.Index;   // 链式：下一个节点的父 = 当前节点
                y += step;
            }
        }
    }

    /// <summary>
    /// 局外养成核心（Phase 5 建立，本次大改版升级为「100 节点树状天赋」）：货币 + 天赋树。
    ///
    /// 与 Phase 3 的「局内成长（SkillSystem/PlayerStats）」形成内外两层：
    ///   局内：一局之内击杀升级，重开归零；
    ///   局外：通关攒星尘点天赋，永久生效、跨局保留。
    ///
    /// 天赋效果不直接改 BalanceConfig，而是开局时由 GameRoot 读汇总值叠加到本局
    /// PlayerStats / 命数 / 护盾 / 破阵 / 冻结时长上，与局内成长共用同一套 PlayerStats。
    ///
    /// 持久化：星尘走 PlayerPrefs（SaveData）；天赋解锁状态用「字符串位掩码」（每位 '0'/'1'）
    /// 存 100 节点，根节点（Index 0）始终视为已解锁、不占位、不收费。
    /// </summary>
    public class MetaProgress
    {
        private string bits;

        public int Stardust { get { return SaveData.Stardust; } }

        public int UnlockedCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < TalentCatalog.Nodes.Length; i++) if (IsUnlocked(i)) n++;
                return n;
            }
        }

        public int TotalCount { get { return TalentCatalog.Nodes.Length; } }

        /// <summary>
        /// 超前模式：本局临时把「全部天赋节点」计入加成汇总（不写存档、不改解锁状态）。
        /// 仅参与 SumInt/SumFloat/Mul 的统计；IsUnlocked/Buy/天赋树面板显示都不受影响。
        /// </summary>
        public bool TrialAllTalent;

        public MetaProgress()
        {
            bits = SaveData.TalentBits;
            // 树结构从 16 节点升级到 100 节点，旧版 int 掩码语义已对不上，天赋点从零开始；
            // 星尘保留（星尘是货币，不受树结构变化影响）。
            if (string.IsNullOrEmpty(bits)) bits = new string('0', TalentCatalog.Nodes.Length);
        }

        /// <summary>根节点始终点亮；其余节点看字符串位掩码。</summary>
        public bool IsUnlocked(int index)
        {
            if (index == 0) return true;
            if (index < 0 || index >= TalentCatalog.Nodes.Length) return false;
            return index < bits.Length && bits[index] == '1';
        }

        /// <summary>能否购买：未点亮 + 父节点已点亮 + 星尘足够。</summary>
        public bool CanBuy(int index)
        {
            if (index <= 0 || index >= TalentCatalog.Nodes.Length) return false;
            if (IsUnlocked(index)) return false;
            TalentNode node = TalentCatalog.Nodes[index];
            if (node.Parent >= 0 && !IsUnlocked(node.Parent)) return false;
            return Stardust >= node.Cost;
        }

        /// <summary>购买天赋节点：扣星尘 + 置位掩码 + 落盘。成功返回 true。</summary>
        public bool Buy(int index)
        {
            if (!CanBuy(index)) return false;
            SaveData.Stardust -= TalentCatalog.Nodes[index].Cost;
            SetBit(index, true);
            SaveData.TalentBits = bits;
            return true;
        }

        public void AddStardust(int amount)
        {
            if (amount <= 0) return;
            SaveData.Stardust += amount;
        }

        /// <summary>
        /// 清空天赋树进度：所有节点回到未点亮（根节点仍自动点亮），并立即落盘。
        /// 星尘余额保留不动。
        /// </summary>
        public void ResetTalents()
        {
            bits = new string('0', TalentCatalog.Nodes.Length);
            SaveData.TalentBits = bits;
            SaveData.TalentMask = 0;
        }

        private void SetBit(int index, bool on)
        {
            var arr = bits.ToCharArray();
            if (index < arr.Length) arr[index] = on ? '1' : '0';
            bits = new string(arr);
        }

        // ---------- 天赋加成汇总（遍历已解锁节点累加/累乘） ----------

        /// <summary>该节点是否计入本局属性汇总：正常看解锁，超前模式则全算。</summary>
        private bool Counts(int index)
        {
            return TrialAllTalent || IsUnlocked(index);
        }

        private int SumInt(TalentStat stat)
        {
            int s = 0;
            for (int i = 0; i < TalentCatalog.Nodes.Length; i++)
                if (Counts(i) && TalentCatalog.Nodes[i].Stat == stat)
                    s += Mathf.RoundToInt(TalentCatalog.Nodes[i].Value);
            return s;
        }

        private float SumFloat(TalentStat stat)
        {
            float s = 0f;
            for (int i = 0; i < TalentCatalog.Nodes.Length; i++)
                if (Counts(i) && TalentCatalog.Nodes[i].Stat == stat)
                    s += TalentCatalog.Nodes[i].Value;
            return s;
        }

        private float Mul(TalentStat stat)
        {
            float m = 1f;
            for (int i = 0; i < TalentCatalog.Nodes.Length; i++)
                if (Counts(i) && TalentCatalog.Nodes[i].Stat == stat)
                    m *= TalentCatalog.Nodes[i].Value;
            return m;
        }

        // 火力
        public int   ExtraDamage      { get { return SumInt(TalentStat.Damage); } }
        public int   ExtraBullets     { get { return SumInt(TalentStat.Bullets); } }
        public float FireIntervalMult { get { return Mul(TalentStat.FireInterval); } }
        public float BulletSpeedMult  { get { return Mul(TalentStat.BulletSpeed); } }
        public int   Pierce           { get { return SumInt(TalentStat.Pierce); } }
        public float CritChance       { get { return Mathf.Min(0.6f, SumFloat(TalentStat.CritChance)); } }
        public float CritDamageBonus  { get { return SumFloat(TalentStat.CritDamage); } }

        // 元素（AllElement 给四元素各 +1）
        public int FireLevel      { get { return SumInt(TalentStat.Fire) + SumInt(TalentStat.AllElement); } }
        public int FrostLevel     { get { return SumInt(TalentStat.Frost) + SumInt(TalentStat.AllElement); } }
        public int LightningLevel { get { return SumInt(TalentStat.Lightning) + SumInt(TalentStat.AllElement); } }
        public int PoisonLevel    { get { return SumInt(TalentStat.Poison) + SumInt(TalentStat.AllElement); } }

        // 无人机
        public int   DroneCount       { get { return SumInt(TalentStat.DroneCount); } }
        public int   DroneDamage      { get { return SumInt(TalentStat.DroneDamage); } }
        public float DroneFireRateMult{ get { return Mul(TalentStat.DroneFireRate); } }

        // 生存
        public int   ExtraLives      { get { return SumInt(TalentStat.ExtraLives); } }
        public int   MaxLivesBonus   { get { return SumInt(TalentStat.MaxLives); } }
        public float StartShield     { get { return SumFloat(TalentStat.StartShield); } }
        public float ShieldBonus     { get { return SumFloat(TalentStat.ShieldBonus); } }
        public float DamageResistMult{ get { return Mul(TalentStat.DamageResist); } }
        public int   Lifesteal       { get { return SumInt(TalentStat.Lifesteal); } }

        // 机动 / 蓄能
        public float MoveSpeedMult   { get { return Mul(TalentStat.MoveSpeed); } }
        public float EnergyGainMult  { get { return Mul(TalentStat.EnergyGain); } }
        public int   BurstBonus      { get { return SumInt(TalentStat.BurstDamage); } }
        public float FreezeBonus     { get { return SumFloat(TalentStat.FreezeBonus); } }

        // 奖励提升
        public float StardustGainMult { get { return Mul(TalentStat.StardustGain); } }
        public float XpGainMult       { get { return Mul(TalentStat.XpGain); } }
        public float MagnetRangeBonus { get { return SumFloat(TalentStat.MagnetRange); } }
        public float PickupChanceBonus{ get { return SumFloat(TalentStat.PickupChance); } }
        public int   WinBonus         { get { return SumInt(TalentStat.WinBonus); } }
    }
}
