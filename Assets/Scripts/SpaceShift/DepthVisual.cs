using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 3D 座舱纵深投影（Phase 9）：把 2D 精灵的「渲染」与「2D 碰撞物理」解耦。
    ///
    /// 为什么需要它：
    ///   2D 弹幕里玩家在底部、敌人在顶部（纵版 Y 轴），2D 碰撞体（Collider2D）在 XY 平面判定。
    ///   要做「飞机驾驶员第一人称座舱」，视觉上必须把「纵版上下」变成「纵深前后」——
    ///   即敌人从前方飞来、子弹向前射、两侧景物向后掠。
    ///   但直接改实体的 Y/Z 会破坏 2D 碰撞（Collider2D 只看 XY）。
    ///
    /// 解决：逻辑与渲染分离。
    ///   - 根物体保持 (x, y, 0)：逻辑移动 + Collider2D 碰撞照常（完全不变）；
    ///   - Visual 子物体承载 SpriteRenderer：3D 态把逻辑 Y 投影成纵深 Z，Y 压平到统一高度。
    ///   2D 态 Visual.localPosition = 0（精灵贴在根物体上，正常 2D）。
    /// </summary>
    public static class DepthVisual
    {
        public static bool Active;     // 3D 纵深态开关（由 SpaceShiftManager 控制）
        public static float BaseY = -4.2f;   // 纵深基准（玩家初始逻辑 Y，固定；玩家子弹从 z=0 出发，前方为正）
        public static float PlayerYScale = 0.5f;   // 玩家渲染 y 缩放（3D 态上下移动在屏幕里的幅度）
        public static float PlayerYCenter = 3.95f; // (逻辑y - BaseY) 的中心，让玩家上下移动围绕屏幕中心对称

        // ---- Phase 12：3D 态纵深动态排序（消除精灵互相穿模）----
        public static float MaxDepth = 30f;      // 最大纵深（环境回收距离，z 上限）
        public static float OrderPerUnit = 10f;  // 每单位纵深映射的 sortingOrder（近的画在上）

        // 战斗实体共享材质：ZTest Always，让精灵永远画在 3D 环境前面，不被 Opaque 物体深度遮挡。
        private static Material combatMat;

        private static Material GetCombatMaterial()
        {
            if (combatMat != null) return combatMat;
            Shader sh = Shader.Find("PlaneWar/SpriteDepthAlways");
            combatMat = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
            return combatMat;
        }

        /// <summary>在 root 下确保存在 Visual 子物体并返回其 SpriteRenderer（精灵迁到子物体）。</summary>
        public static SpriteRenderer Ensure(GameObject root, string shape, float worldSize, int order)
        {
            // 移除根物体可能残留的 SpriteRenderer（来自 prefab 或旧代码），精灵统一迁到 Visual 子物体
            var rootSr = root.GetComponent<SpriteRenderer>();
            if (rootSr != null) Object.Destroy(rootSr);

            Transform visual = root.transform.Find("Visual");
            if (visual == null)
            {
                var vgo = new GameObject("Visual");
                vgo.transform.SetParent(root.transform, false);
                visual = vgo.transform;
            }

            var sr = visual.GetComponent<SpriteRenderer>();
            if (sr == null) sr = visual.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = ArtFactory.Get(shape);
            sr.sortingOrder = order;
            sr.color = Color.white;
            sr.sharedMaterial = GetCombatMaterial();   // 战斗实体统一用 ZTest Always 材质，避免被 3D 环境遮挡

            Rescale(visual, sr, worldSize);

            // 关键修复：DepthVisualUpdater 可能在 Ensure 之前就被 AddComponent，
            // 那时 Visual 子物体还不存在，Awake 会缓存成 null 导致 3D 投影永久失效。
            // 这里创建/确认 Visual 后主动刷新投影器的引用，覆盖「先加组件后建子物体」的调用顺序。
            var updater = root.GetComponent<DepthVisualUpdater>();
            if (updater != null)
            {
                updater.BaseOrder = order;   // 记录 2D 态基础排序，3D 态用于纵深动态排序
                updater.Refresh();
            }

            return sr;
        }

        /// <summary>按世界宽度重算 Visual 缩放（供精灵尺寸变化后调用，如野猪换 PNG 帧）。</summary>
        public static void Rescale(Transform visual, SpriteRenderer sr, float worldSize)
        {
            if (visual == null || sr == null || sr.sprite == null) return;
            float s = worldSize / Mathf.Max(0.0001f, sr.sprite.bounds.size.x);
            visual.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>玩家逻辑 y → 3D 渲染 y（上下移动，缩放后围绕屏幕中心）。</summary>
        public static float PlayerRenderY(float logicalY)
        {
            return (logicalY - BaseY - PlayerYCenter) * PlayerYScale;
        }

        /// <summary>每帧投影：把 root 逻辑位置映射到 Visual 子物体的 3D 纵深位置。</summary>
        /// <param name="yFollow">玩家为 true：渲染 y 跟随逻辑 y（上下移动）；敌人/子弹为 false：渲染 y 用固定 yBias（上下分布）。</param>
        public static void Apply(Transform root, Transform visual, bool yFollow, float yBias)
        {
            if (root == null || visual == null) return;
            if (!Active)
            {
                visual.localPosition = Vector3.zero;
                visual.localRotation = Quaternion.identity;
                return;
            }
            Vector3 lp = root.position;
            // 逻辑 Y（纵版上下）→ 渲染 Z（纵深前后）；
            // 渲染 Y：玩家跟随逻辑 y（上下移动），敌人/子弹用固定 yBias（在屏幕上下分布，形成「不同高度平面」）
            float y = yFollow ? PlayerRenderY(lp.y) : yBias;
            Vector3 target = new Vector3(lp.x, y, lp.y - BaseY);
            // 直接设世界坐标与朝向：3D 态精灵压到纵深平面，并始终正面朝向相机（不跟随根物体旋转）
            visual.SetPositionAndRotation(target, Quaternion.identity);
        }
    }

    /// <summary>挂到每个战斗实体上，LateUpdate 自动驱动纵深投影（实体类无需手动调用）。</summary>
    public class DepthVisualUpdater : MonoBehaviour
    {
        public bool YFollow;    // 玩家为 true：渲染 y 跟随逻辑 y（上下移动）
        public float YBias;     // 敌人/子弹：渲染 y 固定偏移（3D 态上下分布，spawn 时随机）
        public int BaseOrder = 6;   // 2D 态基础排序（Ensure 时写入；3D 态用于纵深动态排序的类别偏移）

        private Transform visual;
        private SpriteRenderer sr;

        /// <summary>重新查找 Visual 子物体（Ensure 可能在 AddComponent 之后才创建 Visual）。</summary>
        public void Refresh()
        {
            visual = transform.Find("Visual");
            sr = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
        }

        private void Awake() { Refresh(); }

        private void LateUpdate()
        {
            if (visual == null) Refresh();   // 兜底：防止 Awake 时 Visual 尚未创建导致引用丢失
            if (visual == null) return;
            DepthVisual.Apply(transform, visual, YFollow, YBias);
            UpdateSorting();
        }

        /// <summary>
        /// 纵深排序（Phase 12）：3D 态按渲染 z 动态设 sortingOrder，近的精灵画在上，
        /// 让敌人/子弹之间形成正确的「近挡远」纵深遮挡，消除互相穿模。
        /// 类别用 BaseOrder×1000 保证玩家(10) &gt; 子弹(8/7) &gt; 敌人(6) 大类永不冲突；
        /// 2D 态恢复原始 sortingOrder，表现完全不变。
        /// </summary>
        private void UpdateSorting()
        {
            if (sr == null) return;
            if (DepthVisual.Active)
            {
                float z = transform.position.y - DepthVisual.BaseY;   // 渲染纵深（近=z小）
                int depthOrder = Mathf.RoundToInt((DepthVisual.MaxDepth - z) * DepthVisual.OrderPerUnit);
                int maxOrder = Mathf.RoundToInt(DepthVisual.MaxDepth * DepthVisual.OrderPerUnit);
                sr.sortingOrder = BaseOrder * 1000 + Mathf.Clamp(depthOrder, 0, maxOrder);
            }
            else
            {
                sr.sortingOrder = BaseOrder;
            }
        }
    }
}
