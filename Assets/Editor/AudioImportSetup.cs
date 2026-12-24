using System.IO;
using UnityEditor;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// Phase 6：音频资源包接入检查器。
    ///
    /// 音频（DonatBaracsi 管弦乐 / 小逸Eiyue 民乐）单曲 18–98 MB，直接进包会撑爆体积，
    /// 且 .unitypackage 尚未解压。工程默认用 AudioSynth 程序化合成 4 首 BGM，零依赖可跑。
    /// 本工具负责：把降采样后的真实音频放到 Resources/Audio 后，检查它们是否就位——
    /// AudioDirector 会优先加载真实音频、否则回退程序化（两条腿走路）。
    ///
    /// 想用真实 BGM 的步骤（可选）：
    ///   1. 用 Audacity / ffmpeg 把一首管弦乐降采样到 22 kHz 单声道、压到 2 MB 内：
    ///      ffmpeg -i "Living forest.wav" -ar 22050 -ac 1 -b:a 96k bgm_battle.wav
    ///   2. 拖进 Assets/Resources/Audio/，命名成 bgm_menu / bgm_battle / bgm_boss / bgm_space.wav
    ///   3. 运行本菜单，确认 4 首都被识别。
    ///
    /// 菜单：Tools → Starfall → 检查 BGM 音频资源
    /// 命令行：-executeMethod PlaneWar.AudioImportSetup.CheckAudio
    /// </summary>
    public static class AudioImportSetup
    {
        private static readonly string[] Tracks =
            { "bgm_menu", "bgm_battle", "bgm_boss", "bgm_space" };

        [MenuItem("Tools/Starfall/检查 BGM 音频资源")]
        public static void CheckAudio()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources/Audio"))
                AssetDatabase.CreateFolder("Assets/Resources", "Audio");

            int real = 0;
            foreach (string t in Tracks)
            {
                if (Resources.Load<AudioClip>("Audio/" + t) != null)
                {
                    real++;
                    Debug.Log("[Audio] 真实 BGM 已就位：" + t);
                }
                else
                {
                    Debug.Log("[Audio] " + t + " → 程序化合成（可放入同名 .wav 覆盖）");
                }
            }

            Debug.Log("AUDIO_CHECK real=" + real + "/" + Tracks.Length
                      + " procedural=" + (Tracks.Length - real)
                      + "（AudioDirector 会自动选择）");
        }
    }
}
