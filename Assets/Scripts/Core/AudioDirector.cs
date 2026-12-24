using System.Collections;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>BGM 场景轨道。</summary>
    public enum BgmTrack { Menu, Battle, Boss, Space }

    /// <summary>
    /// 音频控制器（Phase 6）：负责 BGM 按场景切换 + 淡入淡出。
    ///
    /// 设计：BGM 只有一根「轨道」，切换时不是硬切，而是先淡出旧曲、再淡入新曲，
    /// 避免「菜单 → 战斗 → BOSS → 3D」时音乐突然断裂。四首 BGM 由 AudioSynth 程序化合成
    /// （零外部素材），若 Resources/Audio 下放了真实降采样音频则优先加载（资源包接入点）。
    ///
    /// 音效仍走 GameRoot.Sfx（PlayOneShot），这里只接管 BGM。
    /// </summary>
    public class AudioDirector : MonoBehaviour
    {
        private AudioSource bgm;
        private BgmTrack current = BgmTrack.Menu;
        private Coroutine fade;
        private float targetVolume = 0.30f;
        private bool muted;

        private static readonly string[] TrackKeys =
            { "bgm_menu", "bgm_battle", "bgm_boss", "bgm_space" };

        public void Init(AudioSource source, bool startMuted)
        {
            bgm = source;
            muted = startMuted;
            if (bgm != null)
            {
                bgm.loop = true;
                bgm.playOnAwake = false;
                bgm.clip = ResolveClip(BgmTrack.Menu);
                bgm.volume = 0f;
                // 不在这里 Play：等 GameRoot.ShowMenu 调 Play(Menu) 触发首次淡入，
                // 避免「已 Play 但音量 0」导致首次切换被忽略、BGM 一直无声。
            }
        }

        public void SetMute(bool m)
        {
            muted = m;
            if (bgm != null) bgm.mute = m;
        }

        /// <summary>请求切换到指定轨道；若已在播同一首则忽略。</summary>
        public void Play(BgmTrack track)
        {
            if (track == current && (bgm == null || bgm.isPlaying)) return;
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(Crossfade(track));
        }

        private IEnumerator Crossfade(BgmTrack track)
        {
            current = track;

            // 1) 淡出
            if (bgm != null)
            {
                while (bgm.volume > 0.02f)
                {
                    bgm.volume = Mathf.Max(0f, bgm.volume - Time.unscaledDeltaTime * 0.9f);
                    yield return null;
                }
                bgm.volume = 0f;
                bgm.Stop();
            }

            // 2) 换曲并淡入
            if (bgm != null)
            {
                bgm.clip = ResolveClip(track);
                bgm.volume = 0f;
                if (muted) { fade = null; yield break; }   // 静音时不播放、不淡入
                bgm.Play();
                while (bgm.volume < targetVolume)
                {
                    bgm.volume = Mathf.Min(targetVolume, bgm.volume + Time.unscaledDeltaTime * 0.7f);
                    yield return null;
                }
                bgm.volume = targetVolume;
            }

            fade = null;
        }

        /// <summary>
        /// 真实 BGM 优先：Resources/Audio/bgm_menu.wav 等若存在（把管弦乐/民乐降采样后放入），
        /// 就用真实音频；否则回退程序化合成。两条腿走路，资源缺失也能跑。
        /// </summary>
        private static AudioClip ResolveClip(BgmTrack track)
        {
            string key = TrackKeys[(int)track];   // "bgm_menu" 等
            AudioClip real = Resources.Load<AudioClip>("Audio/" + key);
            if (real != null) return real;
            return AudioSynth.Clip(key);
        }
    }
}
