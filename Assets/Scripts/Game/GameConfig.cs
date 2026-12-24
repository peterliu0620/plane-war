using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace PlaneWar
{
    public class WaveConfig
    {
        public int Wave;
        public int Count;
        public float Speed;
        public float SpawnInterval;
        public float FireInterval;
        public int BossHP;
        public float Difficulty = 1f;   // Phase 7：所属关卡的难度系数（缩放敌人血量/弹速）
        public bool IsBoss { get { return BossHP > 0; } }
    }

    /// <summary>
    /// 关卡定义（Phase 7 多关卡）。一关 = 名字 + 波次数 + 难度系数 + BOSS 血量 + 强制 3D 波 + 解锁前置。
    /// 数据来自 Assets/Resources/Config/levels.txt，缺失时回退到内置 3 关。
    /// </summary>
    public class LevelConfig
    {
        public int Id;
        public string Name;
        public int WavesCount;      // 波次数量（最后一波为 BOSS 波）
        public float Difficulty;    // 难度系数：缩放敌人数/血量/速度/弹速
        public int BossHP;          // 最终 BOSS 血量
        public int Force3DWave;     // 强制切 3D 的波次（0 = 仅在 BOSS 半血切换）
        public int UnlockReq;       // 解锁前置：需先通关第几关（0 = 默认解锁）

        public bool IsUnlocked(int maxCleared) { return UnlockReq <= maxCleared; }
    }

    /// <summary>
    /// 资源加载 + 数据驱动：从 Assets/Resources/Config/ 读取 TextAsset 并解析。
    ///   waves.txt  → 第 1 关波次基线（数据驱动示例，逐波精确控制）
    ///   levels.txt → 关卡元信息（多关、难度、强制 3D、解锁）
    /// 配置缺失或写错格式时自动回退到内置默认值，保证"能跑"这一条永远成立。
    /// </summary>
    public static class GameConfig
    {
        /// <summary>第 1 关的波次基线（waves.txt，保留逐波精确控制能力）。</summary>
        public static readonly List<WaveConfig> Waves = new List<WaveConfig>();

        /// <summary>全部关卡（levels.txt）。</summary>
        public static readonly List<LevelConfig> Levels = new List<LevelConfig>();

        /// <summary>当前正在游玩 / 选中的关卡号（从 1 开始）。</summary>
        public static int CurrentLevel = 1;

        /// <summary>已通关的最高关卡号（0 = 只解锁第 1 关），由 SaveData 持久化。</summary>
        public static int MaxClearedLevel = 0;

        static GameConfig() { Load(); }

        public static void Load()
        {
            Waves.Clear();
            Levels.Clear();

            TextAsset waveAsset = Resources.Load<TextAsset>("Config/waves");
            if (waveAsset != null) ParseWaves(waveAsset.text);
            if (Waves.Count == 0) DefaultWaves();

            TextAsset levelAsset = Resources.Load<TextAsset>("Config/levels");
            if (levelAsset != null) ParseLevels(levelAsset.text);
            if (Levels.Count == 0) DefaultLevels();
        }

        // ---------- 关卡解析 ----------

        private static void ParseLevels(string text)
        {
            string[] lines = text.Replace("\r", "").Split('\n');
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;

                string[] p = line.Split(',');
                if (p.Length < 7) continue;

                int id, waves, bossHp, force3d, unlockReq;
                float difficulty;
                if (!int.TryParse(p[0].Trim(), out id)) continue;
                if (!int.TryParse(p[2].Trim(), out waves)) continue;
                if (!TryFloat(p[3], out difficulty)) continue;
                if (!int.TryParse(p[4].Trim(), out bossHp)) continue;
                if (!int.TryParse(p[5].Trim(), out force3d)) continue;
                if (!int.TryParse(p[6].Trim(), out unlockReq)) continue;

                Levels.Add(new LevelConfig
                {
                    Id = id,
                    Name = p[1].Trim(),
                    WavesCount = waves,
                    Difficulty = Mathf.Max(0.5f, difficulty),
                    BossHP = bossHp,
                    Force3DWave = force3d,
                    UnlockReq = unlockReq
                });
            }
        }

        private static void DefaultLevels()
        {
            Levels.Add(new LevelConfig { Id = 1, Name = "近地空域", WavesCount = 6,  Difficulty = 1.00f, BossHP = 120, Force3DWave = 0, UnlockReq = 0 });
            Levels.Add(new LevelConfig { Id = 2, Name = "次元裂隙", WavesCount = 8,  Difficulty = 1.45f, BossHP = 260, Force3DWave = 4, UnlockReq = 1 });
            Levels.Add(new LevelConfig { Id = 3, Name = "深空决战", WavesCount = 10, Difficulty = 1.90f, BossHP = 450, Force3DWave = 4, UnlockReq = 2 });
        }

        // ---------- 波次解析（第 1 关基线） ----------

        private static void ParseWaves(string text)
        {
            string[] lines = text.Replace("\r", "").Split('\n');
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;

                string[] p = line.Split(',');
                if (p.Length < 6) continue;

                int wave, count, hp;
                float speed, interval, fire;
                if (!int.TryParse(p[0], out wave)) continue;
                if (!int.TryParse(p[1], out count)) continue;
                if (!TryFloat(p[2], out speed)) continue;
                if (!TryFloat(p[3], out interval)) continue;
                if (!TryFloat(p[4], out fire)) continue;
                if (!int.TryParse(p[5], out hp)) continue;

                Waves.Add(new WaveConfig
                {
                    Wave = wave,
                    Count = count,
                    Speed = speed,
                    SpawnInterval = interval,
                    FireInterval = fire,
                    BossHP = hp
                });
            }
        }

        private static void DefaultWaves()
        {
            for (int i = 1; i <= 5; i++)
            {
                Waves.Add(new WaveConfig
                {
                    Wave = i,
                    Count = 5 + i,
                    Speed = 1.9f + i * 0.18f,
                    SpawnInterval = 1.0f - i * 0.06f,
                    FireInterval = 2.4f - i * 0.15f,
                    BossHP = 0
                });
            }
            Waves.Add(new WaveConfig
            {
                Wave = 6, Count = 1, Speed = 1.4f,
                SpawnInterval = 0.1f, FireInterval = 1.5f, BossHP = 120
            });
        }

        // ---------- 关卡查询 ----------

        /// <summary>按关卡号取关卡（越界回退到第 1 关）。</summary>
        public static LevelConfig GetLevel(int id)
        {
            foreach (var lv in Levels)
                if (lv.Id == id) return lv;
            return Levels.Count > 0 ? Levels[0] : null;
        }

        /// <summary>
        /// 生成某关卡的波次列表（Phase 7 多关卡编排核心）。
        ///   第 1 关：直接复用 waves.txt 基线（精确 6 波），只补难度标记；
        ///   第 2 关起：以基线为模板，按难度系数缩放数量/速度/开火间隔，
        ///             并扩展波数到该关要求，最后一波替换为 BOSS 波。
        /// </summary>
        public static List<WaveConfig> WavesForLevel(LevelConfig lv)
        {
            var list = new List<WaveConfig>();
            if (lv == null) lv = GetLevel(1);

            int waves = Mathf.Max(1, lv.WavesCount);
            float diff = lv.Difficulty;

            for (int i = 1; i <= waves; i++)
            {
                bool isBoss = (i == waves);

                if (isBoss)
                {
                    list.Add(new WaveConfig
                    {
                        Wave = i, Count = 1, Speed = 1.4f,
                        SpawnInterval = 0.1f, FireInterval = 1.5f,
                        BossHP = lv.BossHP, Difficulty = diff
                    });
                    continue;
                }

                // 优先取基线第 i 波做模板（超出基线则用最后一普通波外推）
                WaveConfig baseW = null;
                if (Waves.Count > 0)
                {
                    int idx = Mathf.Clamp(i - 1, 0, Waves.Count - 1);
                    baseW = Waves[idx];
                    if (baseW.IsBoss) baseW = Waves[Mathf.Max(0, Waves.Count - 2)];   // 基线最后是 BOSS，普通波取倒数第二
                }

                int baseCount = baseW != null ? baseW.Count : (5 + i);
                float baseSpeed = baseW != null ? baseW.Speed : (1.9f + i * 0.18f);
                float baseSpawn = baseW != null ? baseW.SpawnInterval : Mathf.Max(0.4f, 1.0f - i * 0.06f);
                float baseFire = baseW != null ? baseW.FireInterval : Mathf.Max(1.2f, 2.4f - i * 0.15f);

                // 难度缩放：数量/速度随难度提升，开火间隔缩短，生成更快
                float hard = Mathf.Clamp(diff, 0.5f, 2.5f);
                int count = Mathf.Max(3, Mathf.RoundToInt(baseCount * Mathf.Lerp(1f, 1.4f, (hard - 1f) / 1.5f)));
                float speed = baseSpeed * Mathf.Lerp(1f, 1.3f, (hard - 1f) / 1.5f);
                float spawn = Mathf.Max(0.30f, baseSpawn * Mathf.Lerp(1f, 0.78f, (hard - 1f) / 1.5f));
                float fire = Mathf.Max(1.1f, baseFire * Mathf.Lerp(1f, 0.82f, (hard - 1f) / 1.5f));

                list.Add(new WaveConfig
                {
                    Wave = i, Count = count, Speed = speed,
                    SpawnInterval = spawn, FireInterval = fire,
                    BossHP = 0, Difficulty = diff
                });
            }
            return list;
        }

        private static bool TryFloat(string s, out float value)
        {
            return float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
    }
}
