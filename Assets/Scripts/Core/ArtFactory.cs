using System.Collections.Generic;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 程序化像素美术：字符画 -> Texture2D -> Sprite。
    /// 全工程不需要任何外部 .png，避免资源丢失导致工程跑不起来。
    /// </summary>
    public static class ArtFactory
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        private static readonly Dictionary<char, Color32> Palette = new Dictionary<char, Color32>
        {
            { 'W', new Color32(226, 240, 255, 255) },
            { 'C', new Color32(70, 220, 255, 255) },
            { 'B', new Color32(60, 120, 235, 255) },
            { 'R', new Color32(255, 90, 90, 255) },
            { 'O', new Color32(255, 165, 60, 255) },
            { 'Y', new Color32(255, 225, 80, 255) },
            { 'G', new Color32(130, 145, 170, 255) },
            { 'D', new Color32(55, 70, 100, 255) },
            { 'K', new Color32(12, 18, 34, 255) },
            { 'P', new Color32(190, 110, 255, 255) },
            { 'E', new Color32(70, 235, 130, 255) },
            { 'N', new Color32(150, 100, 60, 255) },
            { 'L', new Color32(255, 210, 90, 255) },
            { '.', new Color32(0, 0, 0, 0) }
        };

        private static readonly Dictionary<string, string[]> Shapes = new Dictionary<string, string[]>
        {
            { "player",         new[] { "...C...", "..WCW..", ".WWCWW.", "WCCCCCW", "WWCCCWW", "W.WCW.W", "..W.W.." } },
            { "player_hit",     new[] { "...Y...", "..YYY..", ".YYYYY.", "YYYYYYY", "YYYYYYY", "Y.YYY.Y", "..Y.Y.." } },
            { "small",          new[] { "..R..", ".RRR.", "RRRRR", ".R.R.", "R...R" } },
            { "weaver",         new[] { "..P..", ".PPP.", "PPPPP", ".P.P.", "P...P" } },
            { "gunner",         new[] { "..O..", ".OOO.", "OOOOO", "OOOOO", ".O.O." } },
            { "boss",           new[] { "..RRRRR..", ".RYYYYYR.", "RRYYYYYRR", "RRRYYYRRR", "RRRRRRRRR", ".RR.R.RR.", "R..R.R..R" } },
            { "bullet_player",  new[] { ".C.", "WCW", "WCW", ".C." } },
            { "bullet_enemy",   new[] { ".R.", "ROR", ".R." } },
            { "bullet_boss",    new[] { ".Y.", "YOY", ".Y." } },
            { "pickup_hp",      new[] { ".R.R.", "RRRRR", "RRRRR", ".RRR.", "..R.." } },
            { "pickup_fire",    new[] { "..Y..", ".YYY.", "YYYYY", ".YYY.", "..Y.." } },
            { "pickup_shield",  new[] { ".CCC.", "C...C", "C...C", "C...C", ".CCC." } },
            { "pickup_xp",      new[] { "..E..", ".EEE.", "EEEEE", ".EEE.", "..E.." } },
            { "star",           new[] { "W" } },
            { "spark",          new[] { "WW", "WW" } },
            { "shield_ring",    new[] { "..CCC..", ".C...C.", "C.....C", "C.....C", "C.....C", ".C...C.", "..CCC.." } },
            // ---- Phase 4：新敌人（骷髅/野猪/精英/次元破坏者）与追踪弹 ----
            { "skull",          new[] { ".WWW.", "WWWWW", "WK.KW", "WWWWW", ".W.W.", "W...W" } },
            { "boar",           new[] { "..NN..", ".NNNN.", "NNNNNN", "N.NNNN", ".N..N." } },
            { "elite",          new[] { "..YY..", ".YYYY.", "YYYYYY", "YYWWYY", ".Y..Y." } },
            { "void",           new[] { "..PP..", ".PPPP.", "PPPPPP", ".PPPP.", "..PP.." } },
            { "bullet_homing",  new[] { ".P.", "PPP", ".P." } },
            { "bullet_elite",   new[] { ".Y.", "YOY", ".Y." } },
            // ---- 大改版新增：无人机僚机 / 无人机弹 / 元素弹 ----
            { "drone",          new[] { ".WW.", "WWWW", ".WW." } },
            { "bullet_drone",   new[] { ".C.", "CWC", ".C." } },
            { "bullet_fire",    new[] { ".O.", "OYO", ".O." } },
            { "bullet_frost",   new[] { ".W.", "WCW", ".W." } },
            { "bullet_lightning", new[] { ".Y.", "YWY", ".Y." } },
            { "bullet_poison",  new[] { ".E.", "EGE", ".E." } }
        };

        public static Sprite Get(string key)
        {
            Sprite sprite;
            if (Cache.TryGetValue(key, out sprite)) return sprite;

            string[] rows;
            if (!Shapes.TryGetValue(key, out rows)) rows = Shapes["star"];
            sprite = Build(rows);
            Cache[key] = sprite;
            return sprite;
        }

        // ---------- 第 12 周：九宫格（Sliced）底图 ----------

        private static Sprite slicedButton;

        /// <summary>
        /// 生成一张带 border 的圆角矩形，供 Image 用 Sliced 模式拉伸。
        ///
        /// 九宫格的要点：四角保持原样不拉伸，只有中间区域被拉长，
        /// 所以按钮从 200 宽拉到 600 宽时圆角依然是圆的——这就是 L12
        /// 「拉宽按钮，圆角不变形」那条验收标准的实现方式。
        /// border 的单位是像素（left, bottom, right, top）。
        /// </summary>
        public static Sprite GetRoundRect()
        {
            if (slicedButton != null) return slicedButton;

            const int size = 64;      // 贴图边长
            const int radius = 18;    // 圆角半径（像素）
            const int border = 20;    // 九宫格边界（像素），必须 ≥ radius

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var px = new Color32[size * size];
            var white = new Color32(255, 255, 255, 255);
            var clear = new Color32(255, 255, 255, 0);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    px[y * size + x] = InsideRoundRect(x, y, size, radius) ? white : clear;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();

            // pixelsPerUnit = 1：让 border 的像素值直接等于 UI 单位，边角大小好控制
            slicedButton = Sprite.Create(tex, new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            return slicedButton;
        }

        /// <summary>圆角矩形内部判定：把点投影到四个角的圆心，距离小于半径即在内部。</summary>
        private static bool InsideRoundRect(int x, int y, int size, int r)
        {
            float px = x + 0.5f;
            float py = y + 0.5f;
            float cx = Mathf.Clamp(px, r, size - r);
            float cy = Mathf.Clamp(py, r, size - r);
            float dx = px - cx;
            float dy = py - cy;
            return dx * dx + dy * dy <= (float)r * r;
        }

        private static Sprite Build(string[] rows)
        {
            const int scale = 8;   // 每个字符放大成 8x8 像素块，保留像素风
            int cols = 0;
            for (int i = 0; i < rows.Length; i++) cols = Mathf.Max(cols, rows[i].Length);

            int w = cols * scale;
            int h = rows.Length * scale;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color32[w * h];   // 默认全 0，即透明
            for (int r = 0; r < rows.Length; r++)
            {
                string row = rows[r];
                // rows[0] 是图案顶端，而 Texture2D 的 y=0 在底部，所以要上下翻转
                int y0 = (rows.Length - 1 - r) * scale;
                for (int c = 0; c < row.Length; c++)
                {
                    Color32 color;
                    if (!Palette.TryGetValue(row[c], out color)) color = Palette['.'];
                    for (int sy = 0; sy < scale; sy++)
                        for (int sx = 0; sx < scale; sx++)
                            pixels[(y0 + sy) * w + c * scale + sx] = color;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 32f);
        }

        /// <summary>创建 SpriteRenderer 对象，worldSize 是它在世界坐标下的宽度。</summary>
        public static GameObject Create(string name, string shape, float worldSize, Transform parent, int order = 0)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Get(shape);
            sr.sortingOrder = order;

            float s = worldSize / sr.sprite.bounds.size.x;
            go.transform.localScale = new Vector3(s, s, 1f);
            return go;
        }
    }
}
