using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 敌人子弹「发光能量弹」外观（Phase 10）。
    ///
    /// 为什么要有它：
    ///   旧的敌人子弹是 ArtFactory 的 3×3 字符画小点（bullet_enemy/boss/homing/elite），
    ///   在深色星空 / 森林背景上又小又暗，玩家经常「看不出敌弹在哪」。
    ///   这里把敌人子弹换成「导入的 Vefects 光晕贴图 + 加色发光材质」——
    ///   中心亮、边缘淡的一团光，配合按弹种区分的颜色，弹幕一目了然。
    ///
    /// 设计要点：
    ///   - 光晕只是「视觉装饰」，碰撞判定仍按原来的 coreSize（弹核尺寸），
    ///     所以子弹看起来大一圈、更好躲，但判定尺度不变，手感不受影响。
    ///   - 贴图优先加载导入资源 Resources/WarFX/glow.tga（Vefects T_VFX_Glow_01），
    ///     加载不到就回退程序化径向光斑，工程永远不会因为缺贴图而报错。
    /// </summary>
    public static class EnemyBulletStyle
    {
        private static Sprite glow;
        private static Material additiveMat;

        /// <summary>光晕视觉放大倍数（相对弹核尺寸）。碰撞仍按弹核，光晕只是更好看。Phase 12：3.2→2.6，光晕收敛、降低满屏发光杂乱感。</summary>
        public const float GlowScale = 2.6f;

        /// <summary>判断一个 shape 是否属于敌人子弹（需要发光外观）。</summary>
        public static bool IsEnemyBullet(string shape)
        {
            return shape == "bullet_enemy" || shape == "bullet_boss"
                || shape == "bullet_homing" || shape == "bullet_elite";
        }

        /// <summary>按弹种返回颜色：普通红 / BOSS 金黄 / 追踪紫 / 精英橙。</summary>
        public static Color ColorFor(string shape)
        {
            switch (shape)
            {
                case "bullet_boss":   return new Color(1.00f, 0.78f, 0.25f);
                case "bullet_homing": return new Color(0.85f, 0.45f, 1.00f);
                case "bullet_elite":  return new Color(1.00f, 0.55f, 0.18f);
                default:              return new Color(1.00f, 0.32f, 0.28f);
            }
        }

        /// <summary>给敌人子弹的 SpriteRenderer 应用发光外观（光晕贴图 + 加色材质 + 弹种色 + 放大）。</summary>
        public static void Apply(SpriteRenderer sr, string shape, float coreSize)
        {
            if (sr == null) return;
            sr.sprite = Glow();
            sr.sharedMaterial = Additive();
            sr.color = ColorFor(shape);

            // 光晕大一圈（视觉醒目），碰撞判定仍按 coreSize
            float worldSize = coreSize * GlowScale;
            float s = worldSize / Mathf.Max(0.0001f, sr.sprite.bounds.size.x);
            sr.transform.localScale = new Vector3(s, s, 1f);
        }

        private static Sprite Glow()
        {
            if (glow != null) return glow;
            glow = Resources.Load<Sprite>("WarFX/glow");   // 导入的 Vefects 光晕贴图
            if (glow == null) glow = MakeFallback();
            return glow;
        }

        private static Material Additive()
        {
            if (additiveMat != null) return additiveMat;
            Shader sh = Shader.Find("PlaneWar/SpriteAdditive");
            additiveMat = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
            return additiveMat;
        }

        /// <summary>兜底：程序化径向光斑（导入贴图加载失败时也能发光）。</summary>
        private static Sprite MakeFallback()
        {
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "EnemyBulletGlow";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var px = new Color32[S * S];
            float half = S * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                    byte b = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * S + x] = new Color32(255, 255, 255, b);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 32f);
        }
    }
}
