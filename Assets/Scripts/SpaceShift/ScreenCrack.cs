using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace PlaneWar
{
    /// <summary>
    /// 屏幕裂纹特效（Phase 2）：时空切换瞬间的全屏「裂纹闪光」。
    ///
    /// 做法：运行时程序化生成一张 512×512 的裂纹贴图（随机折线 + 发光青白色），
    /// 挂到一张独立的全屏 Image 上；切换时用非缩放时间做一次 alpha 正弦脉冲，
    /// 让玩家看到「时空撕裂」的一瞬间——不依赖任何外部贴图，与工程零素材原则一致。
    /// </summary>
    public class ScreenCrack : MonoBehaviour
    {
        private Image img;
        private RectTransform rt;

        public void Build()
        {
            var go = new GameObject("ScreenCrackLayer", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;   // 盖在 HUD(100) 之上
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var imgGo = new GameObject("CrackImage", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(go.transform, false);
            rt = imgGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            img = imgGo.GetComponent<Image>();
            img.sprite = MakeCrackSprite();
            img.color = new Color(1f, 1f, 1f, 0f);
            img.raycastTarget = false;
        }

        /// <summary>裂纹闪一次（时长秒，用非缩放时间，时间冻结时也照常播放）。</summary>
        public void Pulse(float duration)
        {
            if (!gameObject.activeInHierarchy) return;
            StopAllCoroutines();
            StartCoroutine(DoPulse(duration));
        }

        private IEnumerator DoPulse(float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                float wave = Mathf.Sin(k * Mathf.PI);   // 0 → 1 → 0
                Color c = img.color;
                c.a = Mathf.Clamp01(wave * 0.9f);
                img.color = c;
                float s = 1f + 0.07f * wave;
                rt.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            Color c2 = img.color;
            c2.a = 0f;
            img.color = c2;
            rt.localScale = Vector3.one;
        }

        // ---------- 程序化裂纹贴图 ----------

        private static Sprite MakeCrackSprite()
        {
            const int S = 512;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "CrackOverlay";
            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int x = 0; x < S; x++)
                for (int y = 0; y < S; y++)
                    tex.SetPixel(x, y, clear);

            var rng = new System.Random(20261205);
            for (int n = 0; n < 18; n++)
            {
                int cx = rng.Next(0, S);
                int cy = rng.Next(0, S);
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                int steps = rng.Next(4, 9);
                for (int i = 0; i < steps; i++)
                {
                    ang += ((float)rng.NextDouble() - 0.5f) * 1.4f;
                    int len = rng.Next(20, 70);
                    int nx = Mathf.Clamp(cx + (int)(Mathf.Cos(ang) * len), 0, S - 1);
                    int ny = Mathf.Clamp(cy + (int)(Mathf.Sin(ang) * len), 0, S - 1);
                    DrawLine(tex, cx, cy, nx, ny);
                    cx = nx;
                    cy = ny;
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void DrawLine(Texture2D tex, int x0, int y0, int x1, int y1)
        {
            int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            if (steps == 0) return;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                int y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                Stamp(tex, x, y);
            }
        }

        private static void Stamp(Texture2D tex, int cx, int cy)
        {
            const int r = 1;
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (x < 0 || y < 0 || x >= tex.width || y >= tex.height) continue;
                    Color c = tex.GetPixel(x, y);
                    Color crack = new Color(0.65f, 0.95f, 1f, 1f);   // 发光青白色
                    c = Color.Lerp(c, crack, 0.9f);
                    tex.SetPixel(x, y, c);
                }
            }
        }
    }
}
