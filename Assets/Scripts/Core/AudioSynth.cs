using System.Collections.Generic;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 程序化音效与音乐：按公式生成波形数组 -> AudioClip.SetData。
    /// 不引入 .wav/.mp3，工程可以脱离素材直接运行；也便于在答辩时解释"音频"这一类怎么用的。
    ///
    /// Phase 6 扩展：从「一首 bgm + 8 个音效」升级为「4 首场景 BGM + 13 个音效」。
    ///   bgm_menu   主菜单（舒缓琶音）
    ///   bgm_battle 2D 战斗（快节奏 + 鼓点）
    ///   bgm_boss   BOSS 战（半音下行 + 低音脉冲）
    ///   bgm_space  3D 时空段（空灵五声音阶）
    /// 每首 BGM 用同一套合成器、只换「音符序列 / BPM / 音色 / 鼓点强度」四个参数，
    /// 正好对应"数据驱动"的思路——音乐也是"数据"。
    /// </summary>
    public static class AudioSynth
    {
        private const int Rate = 22050;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip Clip(string key)
        {
            AudioClip clip;
            if (Cache.TryGetValue(key, out clip)) return clip;
            clip = Build(key);
            Cache[key] = clip;
            return clip;
        }

        private static AudioClip Build(string key)
        {
            if (key.StartsWith("bgm_")) return BuildBgm(key);
            return BuildSfx(key);
        }

        // ============================================================
        // 音效（短，一次性播放）
        // ============================================================

        private static AudioClip BuildSfx(string key)
        {
            float duration;
            switch (key)
            {
                case "explosion": duration = 0.50f; break;
                case "power":     duration = 0.70f; break;
                case "gameover":  duration = 0.90f; break;
                case "pickup":    duration = 0.24f; break;
                case "hit":       duration = 0.12f; break;
                case "shield":    duration = 0.35f; break;   // Phase 6：护盾获得
                case "shift":     duration = 0.55f; break;   // Phase 6：时空切换
                case "victory":   duration = 0.95f; break;   // Phase 6：通关
                case "click":     duration = 0.06f; break;   // Phase 6：UI 点选
                case "boss":      duration = 1.20f; break;   // Phase 6：BOSS 出场低鸣
                default:          duration = 0.09f; break;   // shoot / graze
            }

            int n = Mathf.CeilToInt(duration * Rate);
            var data = new float[n];
            var rnd = new System.Random(key.Length * 7919 + 13);

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float p = t / duration;                  // 0..1 播放进度
                float env = Mathf.Clamp01(1f - p);       // 线性衰减包络，避免爆音
                float v = 0f;

                switch (key)
                {
                    case "shoot":
                        v = Mathf.Sin(6.28318f * (980f - 620f * p) * t) * 0.22f * env;
                        break;
                    case "graze":
                        v = Mathf.Sin(6.28318f * 1500f * t) * 0.10f * env;
                        break;
                    case "hit":
                        v = (float)(rnd.NextDouble() * 2 - 1) * 0.30f * env;
                        break;
                    case "explosion":
                        v = ((float)(rnd.NextDouble() * 2 - 1) * 0.55f
                             + Mathf.Sin(6.28318f * 90f * t) * 0.25f) * env * env;
                        break;
                    case "pickup":
                        v = Mathf.Sin(6.28318f * (660f + 900f * p) * t) * 0.22f * env;
                        break;
                    case "power":
                        v = (Mathf.Sin(6.28318f * (220f + 880f * p) * t)
                             + Mathf.Sin(6.28318f * 440f * t) * 0.4f) * 0.20f * env;
                        break;
                    case "gameover":
                        v = Mathf.Sin(6.28318f * (440f - 300f * p) * t) * 0.22f * env;
                        break;
                    case "shield":
                        // 上行琶音（C-E-G），护盾升起的「点亮感」
                        v = (Mathf.Sin(6.28318f * (523f + 700f * p) * t)
                             + Mathf.Sin(6.28318f * 659f * t) * 0.5f) * 0.20f * env;
                        break;
                    case "shift":
                        // 下滑 + 颤动，制造「时空撕裂」的下坠空灵感
                        v = Mathf.Sin(6.28318f * (1400f - 1000f * p) * t
                             + 1.5f * Mathf.Sin(6.28318f * 22f * t)) * 0.22f * env;
                        break;
                    case "victory":
                        // 明亮上行琶音 C-E-G-C'，通关的胜利号角
                        {
                            float f = p < 0.25f ? 523f : p < 0.5f ? 659f : p < 0.75f ? 784f : 1046f;
                            v = (Mathf.Sin(6.28318f * f * t)
                                 + Mathf.Sin(6.28318f * f * 2f * t) * 0.3f) * 0.20f * env;
                        }
                        break;
                    case "click":
                        v = Mathf.Sin(6.28318f * 1800f * t) * 0.16f * env;
                        break;
                    case "boss":
                        // 低音轰鸣 + 缓慢颤动，BOSS 出场的压迫感
                        v = (Mathf.Sin(6.28318f * (70f - 15f * p) * t) * 0.30f
                             + Mathf.Sin(6.28318f * 55f * t) * 0.18f
                             + (float)(rnd.NextDouble() * 2 - 1) * 0.06f) * env;
                        break;
                }
                data[i] = Mathf.Clamp(v, -0.85f, 0.85f);
            }

            var clip = AudioClip.Create("pw_" + key, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ============================================================
        // BGM（8 秒循环，4 首只换参数）
        // ============================================================

        private static AudioClip BuildBgm(string key)
        {
            const int seconds = 8;
            int n = seconds * Rate;
            var data = new float[n];
            var rnd = new System.Random(key.Length * 104729 + 7);

            float bpm;          // 每分钟拍数
            float[] melody;     // 主旋律音符频率（每拍一个，循环取模）
            float[] bass;       // 低音音符（每 2 拍一个）
            int tone;           // 0=正弦 1=方波 2=三角波
            float beatGate;     // 每拍内发音占空比（越大音越连绵）
            float drumAmp;      // 鼓点强度

            switch (key)
            {
                case "bgm_battle":
                    bpm = 140f;
                    melody = new[] { 440f, 440f, 523.25f, 440f, 587.33f, 523.25f, 440f, 392f };
                    bass = new[] { 110f, 110f, 130.81f, 98f };
                    tone = 1; beatGate = 0.62f; drumAmp = 0.11f;
                    break;
                case "bgm_boss":
                    bpm = 150f;
                    melody = new[] { 311.13f, 293.66f, 311.13f, 349.23f, 311.13f, 293.66f, 277.18f, 261.63f };
                    bass = new[] { 103.83f, 103.83f, 98f, 92.5f };
                    tone = 1; beatGate = 0.50f; drumAmp = 0.13f;
                    break;
                case "bgm_space":
                    bpm = 60f;
                    melody = new[] { 523.25f, 587.33f, 659.25f, 783.99f, 659.25f, 587.33f, 523.25f, 440f };
                    bass = new[] { 196f, 174.61f, 196f, 146.83f };
                    tone = 2; beatGate = 0.95f; drumAmp = 0f;
                    break;
                default: // bgm_menu
                    bpm = 72f;
                    melody = new[] { 261.63f, 329.63f, 392f, 523.25f, 392f, 329.63f, 293.66f, 261.63f };
                    bass = new[] { 130.81f, 130.81f, 98f, 98f };
                    tone = 0; beatGate = 0.90f; drumAmp = 0.02f;
                    break;
            }

            float beatDur = 60f / bpm;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float v = 0f;

                int beatIdx = Mathf.FloorToInt(t / beatDur);
                float local = (t / beatDur) % 1f;      // 拍内进度 0..1

                // 主旋律
                float mel = melody[beatIdx % melody.Length];
                v += Tone(mel, t, tone) * 0.12f * Mathf.Clamp01(1f - local / beatGate);

                // 低音（每 2 拍换一个，慢一点）
                int bassIdx = beatIdx / 2;
                float bas = bass[bassIdx % bass.Length];
                v += Tone(bas, t, 0) * 0.09f * Mathf.Clamp01(1f - local * 0.5f);

                // 鼓点（每半拍一个噪声脉冲）
                if (drumAmp > 0f)
                {
                    float dLocal = (t / (beatDur * 0.5f)) % 1f;
                    if (dLocal < 0.05f)
                        v += (float)(rnd.NextDouble() * 2 - 1) * drumAmp * (1f - dLocal / 0.05f);
                }

                data[i] = Mathf.Clamp(v, -0.85f, 0.85f);
            }

            var clip = AudioClip.Create("pw_" + key, n, 1, Rate, true);   // loop=true
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>三种波形：正弦（圆润）、方波（锐利）、三角波（柔和空灵）。</summary>
        private static float Tone(float freq, float t, int type)
        {
            float ph = 6.28318f * freq * t;
            switch (type)
            {
                case 1: return Mathf.Sign(Mathf.Sin(ph)) * 0.55f;              // 方波
                case 2: return Mathf.Asin(Mathf.Sin(ph)) * (2f / Mathf.PI);   // 三角波
                default: return Mathf.Sin(ph);                                 // 正弦
            }
        }
    }
}
