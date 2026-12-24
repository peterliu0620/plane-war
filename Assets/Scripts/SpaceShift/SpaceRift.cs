using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 3D 纵深战场的「空间裂缝」机制（Phase 9 新增，本轮增强）。
    ///
    /// 玩法：进入 3D 座舱战场后，远处会周期性生成一片半透明紫色裂隙墙，向飞机高速袭来，
    ///       且速度越来越快（单条裂缝内加速 + 全局随 3D 时间加速）。玩家需要上下左右移动
    ///       躲避裂缝，碰到掉 1 命。
    ///
    /// 本轮增强：
    ///   - 裂缝方向随机：竖墙（0°，躲左右）/ 横墙（90°，躲上下）/ 斜墙（±45°，斜向躲），
    ///     不再是清一色竖墙；
    ///   - 全局加速：随 3D 时间推移，后续裂缝的基础速度不断提高。
    ///
    /// 判定：裂缝墙是一条在 (x, y) 屏幕平面内的线段带，沿纵深 z 逼近玩家。
    ///       当墙的纵深 z 追上玩家纵深时，用「玩家到墙线段的法向距离」判定是否命中，
    ///       从而统一竖/横/斜三种方向（竖躲 x、横躲 y、斜躲斜向）。
    /// </summary>
    public class SpaceRift
    {
        // ---- 可调参数 ----
        private const float SpawnZ = 30f;          // 裂缝生成纵深（远处）
        private const float BaseSpeed = 10f;       // 裂缝基础逼近速度（单位/秒）
        private const float Accel = 7f;            // 单条裂缝逼近加速度（越来越快）
        private const float RampPerSec = 1.5f;     // 全局加速：随 3D 时间推移，后续裂缝基础速度越来越快
        private const float MapHalf = 3.7f;        // 横向活动半宽（与 PlayerShip 移动 clamp ±3.7 一致）
        private const float HalfWidth = 1.6f;      // 裂缝墙半厚（墙总厚 3.2，玩家可躲开）
        private const float HalfLen = 8f;          // 裂缝墙半长（覆盖视野，保证只能通过法向躲避）
        private const float IntervalMin = 2.0f;    // 两次裂缝最短间隔（秒）
        private const float IntervalMax = 3.6f;    // 两次裂缝最长间隔（秒）
        private const float FirstDelay = 1.8f;     // 进入 3D 后首次裂缝延迟（秒）

        private readonly GameRoot root;
        private Transform wall;          // 核心墙（= 判定区域，半透明紫）
        private Transform border;        // 发光外框（略大一圈，亮紫 Additive，标示判定边界）
        private Material wallMat;
        private Material borderMat;

        private bool active;
        private bool firstSpawn = true;
        private float life;          // 3D 态累计秒数
        private float z;             // 当前裂缝纵深
        private float speed;         // 当前逼近速度
        private float angle;         // 裂缝方向（0=竖 / 90=横 / ±45=斜）
        private float cx;            // 裂缝中心 x
        private float halfW;         // 本次裂缝半厚
        private float nextSpawnAt;   // 下次生成时间点
        private float particleTimer; // 边缘粒子计时

        public SpaceRift(GameRoot root, Transform host)
        {
            this.root = root;
            BuildWall(host);
            Reset();
        }

        private void BuildWall(Transform host)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "SpaceRift_Wall";
            Object.Destroy(go.GetComponent<Collider>());   // 纯视觉 + 数学判定，不需要 3D 碰撞体
            go.transform.SetParent(host, false);
            go.transform.rotation = Quaternion.identity;
            wall = go.transform;

            // 复用战斗精灵 shader（ZTest Always）：裂缝墙永远可见，不被 3D 环境 Opaque 物件遮挡
            Shader sh = Shader.Find("PlaneWar/SpriteDepthAlways");
            if (sh == null) sh = Shader.Find("Unlit/Transparent");
            wallMat = new Material(sh);
            wallMat.color = new Color(0.58f, 0.22f, 0.95f, 0.55f);   // Phase 12：alpha 0.5→0.55，核心更实
            go.GetComponent<Renderer>().sharedMaterial = wallMat;

            // Phase 12：发光外框——略大一圈的亮紫 Quad，作为判定边界的可视化，
            // 解决「半透明墙边界模糊、玩家看不清该躲到哪、判定显得不精确」的问题。
            // 作为 wall 子物体，自动跟随核心墙的位置/旋转，只需设相对缩放与轻微靠后。
            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = "SpaceRift_Border";
            Object.Destroy(bg.GetComponent<Collider>());
            bg.transform.SetParent(wall, false);
            bg.transform.localPosition = new Vector3(0f, 0f, -0.06f);   // 略靠后，避免与核心墙 z-fighting
            border = bg.transform;

            Shader addSh = Shader.Find("PlaneWar/SpriteAdditive");
            if (addSh == null) addSh = Shader.Find("PlaneWar/SpriteDepthAlways");
            borderMat = new Material(addSh);
            borderMat.color = new Color(0.85f, 0.45f, 1f, 0.65f);      // 亮紫发光边框
            bg.GetComponent<Renderer>().sharedMaterial = borderMat;

            go.SetActive(false);
        }

        /// <summary>进入 3D / 重开局时复位。</summary>
        public void Reset()
        {
            life = 0f;
            active = false;
            firstSpawn = true;
            speed = BaseSpeed;
            z = SpawnZ;
            nextSpawnAt = FirstDelay;
            particleTimer = 0f;
            if (wall != null) wall.gameObject.SetActive(false);
        }

        /// <summary>3D 态每帧驱动（由 SpaceShiftManager 调用）。</summary>
        public void Tick(float dt)
        {
            life += dt;

            if (!active)
            {
                if (life >= nextSpawnAt) Spawn();
                return;
            }

            // 逼近 + 加速（越来越快）
            speed += Accel * dt;
            z -= speed * dt;

            float playerZ = PlayerZ();
            float t = Mathf.Clamp01(1f - (z - playerZ) / (SpawnZ - playerZ));
            // Phase 12：核心 alpha 0.45~0.75（更实，边界清晰），边框越近越亮
            wallMat.color = new Color(0.58f, 0.22f, 0.95f, 0.45f + 0.30f * t);
            if (borderMat != null) borderMat.color = new Color(0.85f, 0.45f, 1f, 0.45f + 0.35f * t);
            // 墙中心 y=0（屏幕中心），绕 z 轴旋转 angle → 竖/横/斜
            wall.SetPositionAndRotation(new Vector3(cx, 0f, z), Quaternion.Euler(0f, 0f, angle));

            // 边缘粒子：让裂缝有「撕裂能量」的闪烁感（Phase 12：间隔 0.12→0.25，降低粒子密度）
            particleTimer -= dt;
            if (particleTimer <= 0f)
            {
                particleTimer = 0.25f;
                float rad = angle * Mathf.Deg2Rad;
                float side = (Random.value < 0.5f ? -halfW : halfW);
                // 粒子沿墙法向偏移，体现墙的方向
                float edgeX = cx + side * Mathf.Cos(rad);
                float edgeY = side * (-Mathf.Sin(rad));
                root.FxBurst(new Vector3(edgeX, edgeY, z),
                    new Color(0.7f, 0.35f, 1f), 1, 1.5f, 0.08f, "glow");
            }

            // 裂缝追上玩家纵深：判定一次（随后回收）
            if (z <= playerZ)
            {
                if (HitPlayer())
                {
                    if (root.Player != null) root.Player.TakeDamage(1);
                    root.Shake(0.4f);
                    root.Sfx("hit", 0.8f);
                    root.FxBurst(new Vector3(PlayerX(), PlayerRenderY(), playerZ),
                        new Color(0.7f, 0.3f, 1f), 22, 3.5f, 0.16f, "glow");
                }
                Recycle();
            }
        }

        /// <summary>玩家是否命中当前裂缝：算玩家到墙线段的法向距离（竖躲 x、横躲 y、斜躲斜向）。</summary>
        private bool HitPlayer()
        {
            float px = PlayerX();
            float py = PlayerRenderY();
            float rad = angle * Mathf.Deg2Rad;
            float dx = px - cx;
            float dy = py - 0f;   // 墙中心 y=0

            // 法向投影（垂直于墙长轴，决定是否落在墙的厚度带内）
            float n = dx * Mathf.Cos(rad) - dy * Mathf.Sin(rad);
            // 切向投影（沿墙长轴，需在线段半长内；活动范围远小于半长，恒满足）
            float tang = dx * Mathf.Sin(rad) + dy * Mathf.Cos(rad);
            return Mathf.Abs(n) <= halfW && Mathf.Abs(tang) <= HalfLen;
        }

        private void Spawn()
        {
            halfW = HalfWidth;

            // 方向随机：竖（0°）/ 横（90°）/ 斜（±45°），不再是清一色竖墙
            float r = Random.value;
            if (r < 0.4f) angle = 0f;
            else if (r < 0.7f) angle = 90f;
            else angle = (Random.value < 0.5f ? 45f : -45f);

            // 中心 x 随机（横墙躲 y 时中心 x 意义较弱，但保持通用）
            float maxCenter = Mathf.Max(0.2f, MapHalf - halfW);
            cx = Random.Range(-maxCenter, maxCenter);

            z = SpawnZ;
            speed = BaseSpeed + RampPerSec * life;   // 全局加速：越到后面裂缝基础速度越快
            active = true;
            wall.gameObject.SetActive(true);
            // Quad：薄 x、长 y，绕 z 旋转 angle → 竖/横/斜
            wall.localScale = new Vector3(halfW * 2f, HalfLen * 2f, 1f);
            // 发光外框：每边比核心墙多 0.15 单位，勾出判定边界（随 wall 旋转）
            if (border != null)
                border.localScale = new Vector3((halfW * 2f + 0.3f) / (halfW * 2f), (HalfLen * 2f + 0.3f) / (HalfLen * 2f), 1f);
            wall.SetPositionAndRotation(new Vector3(cx, 0f, z), Quaternion.Euler(0f, 0f, angle));

            if (firstSpawn)
            {
                firstSpawn = false;
                root.Hud.ShowBanner("空间裂缝来袭！上下左右移动躲避（有横有斜）", 2.4f);
                root.Sfx("power", 0.8f);
            }
        }

        private void Recycle()
        {
            active = false;
            wall.gameObject.SetActive(false);
            nextSpawnAt = life + Random.Range(IntervalMin, IntervalMax);
        }

        /// <summary>同步可见性：2D 态隐藏，3D 态按 active 显示。</summary>
        public void SetVisible(bool v)
        {
            if (wall != null) wall.gameObject.SetActive(active && v);
        }

        /// <summary>玩家当前纵深（与 DepthVisual 投影一致：逻辑 Y → 渲染 Z）。</summary>
        private float PlayerZ()
        {
            return root.Player != null ? root.Player.transform.position.y - DepthVisual.BaseY : 0f;
        }

        private float PlayerX()
        {
            return root.Player != null ? root.Player.transform.position.x : 0f;
        }

        private float PlayerRenderY()
        {
            return root.Player != null ? DepthVisual.PlayerRenderY(root.Player.transform.position.y) : 0f;
        }
    }
}
