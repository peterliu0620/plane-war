using System.Collections.Generic;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 世界构建（Phase 1 从 GameRoot 拆出）：只负责「星空背景」的生成与滚动动画，
    /// 不碰任何游戏逻辑。拆出后 GameRoot 不再管星星细节，后续 Phase 2 切 3D 时
    /// 可以在这里无缝替换成 3D 场景，而主控逻辑不变。
    /// </summary>
    public class WorldBuilder
    {
        private readonly List<Transform> stars = new List<Transform>();

        /// <summary>星空层根节点：切 3D 时整层隐藏，切回 2D 时整层显示（Phase 2 时空切换用）。</summary>
        public Transform StarLayer { get; private set; }

        /// <summary>向指定 World 填充 70 颗随机星星（用于卷轴式星空背景）。</summary>
        public void Fill(Transform world)
        {
            stars.Clear();
            var layerGo = new GameObject("StarLayer");
            layerGo.transform.SetParent(world, false);
            StarLayer = layerGo.transform;

            BuildBackdrop(layerGo.transform);   // Phase 10：BluBlu 暗黑洞穴背景铺最底层

            for (int i = 0; i < 70; i++)
            {
                var s = ArtFactory.Create("star", "star", Random.Range(0.03f, 0.09f), StarLayer, -5);
                s.transform.position = new Vector3(Random.Range(-5.5f, 5.5f), Random.Range(-6.5f, 6.5f), 0f);
                var sr = s.GetComponent<SpriteRenderer>();
                sr.color = new Color(0.7f, 0.85f, 1f, Random.Range(0.25f, 0.8f));
                stars.Add(s.transform);
            }
        }

        /// <summary>
        /// Phase 10：加载 BluBlu Games 资源包的暗黑洞穴背景，铺在星空最底层（sortingOrder -10）。
        /// Phase 14 修复「天空不够亮」：洞穴图是「不透明深色图」，铺在任何关卡都会把月花天空盒
        /// 压暗一层。现改为**只在「幽暗洞窟」关卡加载**，其余关卡（近地空域 / 次元裂隙 / 深空决战 /
        /// 熔火炼狱）完全不加载洞穴图，让天空盒以完整亮度透出。
        /// 加载不到（资源缺失）就退回纯星空，工程永不因缺图而报错。
        /// </summary>
        private void BuildBackdrop(Transform layer)
        {
            if (!IsCaveLevel()) return;   // 非幽暗洞窟关卡：纯天空盒，不铺洞穴图

            Sprite bg = Resources.Load<Sprite>("BluBlu/background");
            if (bg == null) return;

            var go = new GameObject("BluBlu_Backdrop");
            go.transform.SetParent(layer, false);
            go.transform.position = Vector3.zero;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = bg;
            sr.sortingOrder = -10;   // 星星(-5) 之下，天空盒(相机 clear) 之上

            // 等比铺满 2D 正交视野高度（orthoSize=6 → 高 12 单位）；横版图(宽高比≈2.1)宽度溢出由相机自然裁剪
            float worldH = 13f;
            float s = worldH / Mathf.Max(0.0001f, bg.bounds.size.y);
            go.transform.localScale = new Vector3(s, s, 1f);
            // 幽暗洞窟专属：洞穴氛围可以更浓一点（0.45），强化「幽暗」关卡主题；
            // 想调淡把 0.45 改小即可（0 = 完全消失）
            sr.color = new Color(1f, 1f, 1f, 0.45f);
        }

        /// <summary>
        /// 判断当前关卡是否为「幽暗洞窟」（洞穴氛围图专属关卡）。
        /// 按关卡名含「洞窟」判断，兼顾未来调换关卡顺序；GetLevel 返回空时回退到 Id==4。
        /// </summary>
        private bool IsCaveLevel()
        {
            LevelConfig lv = GameConfig.GetLevel(GameConfig.CurrentLevel);
            if (lv == null) return GameConfig.CurrentLevel == 4;
            return lv.Id == 4 || lv.Name.Contains("洞窟");
        }

        /// <summary>每帧让星星向下滚动，出界后回到顶部，形成无尽星空。</summary>
        public void Animate()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < stars.Count; i++)
            {
                Transform t = stars[i];
                if (t == null) continue;
                Vector3 p = t.position;
                p.y -= (0.6f + (i % 5) * 0.18f) * dt;
                if (p.y < -6.5f)
                {
                    p.y = 6.5f;
                    p.x = Random.Range(-5.5f, 5.5f);
                }
                t.position = p;
            }
        }

        public void Clear() { stars.Clear(); }
    }
}
