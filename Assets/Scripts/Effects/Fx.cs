using System.Collections.Generic;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 动画（脚本补间）：爆炸粒子由代码驱动位置、缩放、透明度。
    ///
    /// Phase 6 扩展：粒子贴图从「2×2 硬方块」升级为程序化软光斑——
    ///   glow   径向渐变光晕（爆炸、破阵、光斑，中心亮、边缘淡）
    ///   spark  十字星火花（擦弹、命中、点选）
    ///   smoke  柔和烟雾（BOSS 死亡余烬）
    /// 贴图运行时生成、纯白 + 调用方 tint 着色，仍不依赖任何外部 .png。
    ///
    /// 注意这里体现的是 L08 的**另一条路**：
    ///   「不写代码物体也能动」——交给 Animator 关键帧，见 HUD 里的标题与结算标题；
    ///   「用代码算每一帧」——就是本类，因为粒子的初速、衰减都要随机，做关键帧不划算。
    /// 两条路都在工程里，答辩时按这个对比讲即可。
    /// </summary>
    public class Fx : MonoBehaviour
    {
        private class Bit
        {
            public Transform T;
            public SpriteRenderer Sr;
            public Vector2 V;
            public float Age;
            public float Life;
            public Color C;
        }

        private readonly List<Bit> bits = new List<Bit>();
        private Transform world;

        // ---- Phase 7：粒子对象池 ----
        // 爆炸粒子是全游戏生成最频繁的对象（每只敌机死亡 12~40 颗，BOSS 更多），
        // 若每颗都 Instantiate + Destroy，密集弹幕时每帧产生大量托管堆垃圾、周期性触发 GC。
        // 池化后实例总数稳定，之后全部复用，与子弹对象池同理。
        private readonly Stack<GameObject> pool = new Stack<GameObject>();
        private const int MaxPooled = 240;

        // ---- 程序化粒子贴图缓存 ----
        private static Sprite glow;
        private static Sprite spark;
        private static Sprite smoke;
        private static Sprite nuke;   // WarFX 核爆火焰贴图（BOSS 大爆炸）

        public void SetWorld(Transform w) { world = w; }

        /// <summary>默认爆炸/光斑：软光晕。</summary>
        public void Burst(Vector3 pos, Color color, int count, float speed, float size)
        {
            Burst(pos, color, count, speed, size, "glow");
        }

        /// <summary>按 shape 发射一簇粒子。shape：glow / spark / smoke。</summary>
        public void Burst(Vector3 pos, Color color, int count, float speed, float size, string shape)
        {
            if (world == null) return;
            CourseEvidence.TweenBursts++;
            Sprite sp = ResolveShape(shape);
            for (int i = 0; i < count; i++)
            {
                var go = Acquire(pos, sp, size, color);
                var sr = go.GetComponent<SpriteRenderer>();

                float angle = Random.Range(0f, 6.28318f);
                float spd = Random.Range(speed * 0.35f, speed);

                bits.Add(new Bit
                {
                    T = go.transform,
                    Sr = sr,
                    V = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * spd,
                    Age = 0f,
                    Life = Random.Range(0.25f, 0.55f),
                    C = color
                });
            }
        }

        /// <summary>Phase 7：从池取一个粒子对象，池空才新建；取用时重设位置/贴图/颜色/缩放。</summary>
        private GameObject Acquire(Vector3 pos, Sprite sp, float size, Color color)
        {
            GameObject go = null;
            while (pool.Count > 0)
            {
                var g = pool.Pop();
                if (g != null) { go = g; break; }
            }

            if (go == null)
            {
                go = new GameObject("fx_particle");
                go.AddComponent<SpriteRenderer>();
            }

            go.transform.SetParent(world, false);
            go.SetActive(true);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.identity;

            var sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.color = color;
            sr.sortingOrder = 20;

            float s = size / Mathf.Max(0.0001f, sp.bounds.size.x);
            go.transform.localScale = new Vector3(s, s, 1f);
            return go;
        }

        /// <summary>Phase 7：粒子寿命结束还回池；池满则直接销毁。</summary>
        private void Release(GameObject go)
        {
            if (go == null) return;
            if (pool.Count < MaxPooled)
            {
                go.SetActive(false);
                go.transform.SetParent(transform, false);   // 挂回 Fx 自身，跨局存活（World 重建时不连带销毁）
                pool.Push(go);
            }
            else
            {
                Destroy(go);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                Bit b = bits[i];
                if (b.T == null) { bits.RemoveAt(i); continue; }

                b.Age += dt;
                float k = b.Age / b.Life;
                if (k >= 1f)
                {
                    Release(b.T.gameObject);   // Phase 7：还回池，而非 Destroy
                    bits.RemoveAt(i);
                    continue;
                }

                Vector2 d = b.V * dt;
                b.T.position += new Vector3(d.x, d.y, 0f);
                b.V *= Mathf.Clamp01(1f - 2f * dt);
                b.T.localScale *= Mathf.Clamp01(1f - 1.2f * dt);

                Color c = b.C;
                c.a = 1f - k;
                b.Sr.color = c;
            }
        }

        // ---------- 程序化软粒子贴图 ----------

        private static Sprite ResolveShape(string shape)
        {
            switch (shape)
            {
                case "smoke":
                    if (smoke == null)
                    {
                        // WarFX 真实烟雾贴图优先（资源包接入），加载不到回退程序化软斑
                        smoke = Resources.Load<Sprite>("WarFX/smoke");
                        if (smoke == null) smoke = MakeRadial(64, 2.4f);
                    }
                    return smoke;
                case "nuke":
                    if (nuke == null)
                    {
                        // WarFX 核爆火焰贴图（资源包接入），用于 BOSS 死亡大爆炸，加载不到回退径向光晕
                        nuke = Resources.Load<Sprite>("WarFX/nuke");
                        if (nuke == null) nuke = MakeRadial(64, 2.0f);
                    }
                    return nuke;
                case "spark":
                    if (spark == null) spark = MakeStar();
                    return spark;
                default:
                    if (glow == null)
                    {
                        glow = Resources.Load<Sprite>("WarFX/flame");
                        if (glow == null) glow = MakeRadial(32, 1.8f);
                    }
                    return glow;
            }
        }

        /// <summary>径向渐变光晕：中心亮、边缘按 (1-d)^falloff 衰减，做软光斑。</summary>
        private static Sprite MakeRadial(int size, float falloff)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "FxRadial" + size;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), falloff);
                    byte b = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, b);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 32f);
        }

        /// <summary>十字星火花：横竖 + 对角共 4 条短亮线，快速闪过像「星芒」。</summary>
        private static Sprite MakeStar()
        {
            const int S = 24;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "FxStar";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var px = new Color32[S * S];
            float c = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float fx = x - c, fy = y - c;
                    // 到两条轴 + 两条对角线的距离，取最近者做亮度
                    float dAxis = Mathf.Min(Mathf.Abs(fx), Mathf.Abs(fy));
                    float dDiag = Mathf.Abs(Mathf.Abs(fx) - Mathf.Abs(fy)) * 0.7071f;
                    float d = Mathf.Min(dAxis, dDiag);
                    float a = Mathf.Clamp01(1f - d / 2.2f);
                    byte b = (byte)Mathf.RoundToInt(a * a * 255f);
                    px[y * S + x] = new Color32(255, 255, 255, b);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 32f);
        }
    }
}
