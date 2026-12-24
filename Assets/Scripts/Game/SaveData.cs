using UnityEngine;

namespace PlaneWar
{
    /// <summary>存档：用 PlayerPrefs 持久化历史最高分、最远波次、静音偏好、星尘与天赋树。</summary>
    public static class SaveData
    {
        private const string BestScoreKey = "pw_best_score";
        private const string BestWaveKey = "pw_best_wave";
        private const string MuteKey = "pw_mute";
        private const string StardustKey = "pw_stardust";        // Phase 5：局外星尘
        private const string TalentMaskKey = "pw_talent_mask";  // 旧版：16 节点 int 位掩码（迁移用）
        private const string TalentBitsKey = "pw_talent_bits";  // 新版：100 节点字符串位掩码（'0'/'1'）
        private const string MaxClearedKey = "pw_max_cleared";  // Phase 7：已通关的最高关卡号（解锁后续关卡）

        public static int BestScore
        {
            get { return PlayerPrefs.GetInt(BestScoreKey, 0); }
            set { PlayerPrefs.SetInt(BestScoreKey, value); PlayerPrefs.Save(); }
        }

        public static int BestWave
        {
            get { return PlayerPrefs.GetInt(BestWaveKey, 0); }
            set { PlayerPrefs.SetInt(BestWaveKey, value); PlayerPrefs.Save(); }
        }

        public static int Mute
        {
            get { return PlayerPrefs.GetInt(MuteKey, 0); }
            set { PlayerPrefs.SetInt(MuteKey, value); PlayerPrefs.Save(); }
        }

        public static int Stardust
        {
            get { return PlayerPrefs.GetInt(StardustKey, 0); }
            set { PlayerPrefs.SetInt(StardustKey, value); PlayerPrefs.Save(); }
        }

        /// <summary>旧版 16 节点 int 位掩码：仅用于向新版字符串掩码迁移。</summary>
        public static int TalentMask
        {
            get { return PlayerPrefs.GetInt(TalentMaskKey, 0); }
            set { PlayerPrefs.SetInt(TalentMaskKey, value); PlayerPrefs.Save(); }
        }

        /// <summary>
        /// 新版 100 节点字符串位掩码（每位 '0' 未解锁 / '1' 已解锁，根节点恒视为已解锁）。
        /// 用字符串承载，避免 int 只有 32 位装不下 100 节点。
        /// </summary>
        public static string TalentBits
        {
            get { return PlayerPrefs.GetString(TalentBitsKey, ""); }
            set { PlayerPrefs.SetString(TalentBitsKey, value); PlayerPrefs.Save(); }
        }

        /// <summary>Phase 7：已通关的最高关卡号（0=未通关任何关）。</summary>
        public static int MaxCleared
        {
            get { return PlayerPrefs.GetInt(MaxClearedKey, 0); }
            set { PlayerPrefs.SetInt(MaxClearedKey, value); PlayerPrefs.Save(); }
        }
    }
}
