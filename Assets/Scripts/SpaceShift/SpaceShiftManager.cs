using System.Collections;
using UnityEngine;

namespace PlaneWar
{
    public enum SpaceMode { TwoD, ThreeD }

    /// <summary>
    /// 时空切换协调器（Phase 2 招牌机制，本次大改版：从「第一人称探索」改为「3D 实时战斗」）：
    ///   平时是 2D 弹幕空域（正交相机 + 星空卷轴）；触发后平滑切成 3D 纵深战场
    ///   （透视相机 + 森林走廊 + 天空盒 + 雾效），并且**战斗不冻结**——玩家、敌人、子弹
    ///   照常移动与攻击，只是战场从平面弹幕变成了有纵深的 3D 弹幕。
    ///
    /// 与旧「探索」版的区别：
    ///   ① 不再锁定鼠标、不再 WASD 走第一人称，只把相机切成透视俯视；
    ///   ② 3D 环境每帧向前滚动（SpaceEnvironment3D.Scroll），模拟飞机突进穿过森林；
    ///   ③ 3D 态击杀敌人会累积「裂隙能量」，可掉落「时空结晶」稀有奖励（联动奖励系统）。
    ///
    /// 触发入口：
    ///   Tab 键手动切换；
    ///   Phase 4 BOSS 转阶段、Phase 7 强制 3D 波也会调用 ShiftTo3D()（特殊事件强制切换）。
    /// </summary>
    public class SpaceShiftManager : MonoBehaviour
    {
        public bool Is3D { get { return mode == SpaceMode.ThreeD; } }
        public bool InTransition { get { return transitioning; } }
        public SpaceMode Mode { get { return mode; } }

        private static readonly Vector3 CamPos2D = new Vector3(0f, 0f, -10f);
        private const float CamZ3D = -8f;          // 3D 尾随相机 z（玩家后方，看向前方纵深战场，可容纳上下移动与敌人高度分布）
        private const float OrthoSize2D = 6f;
        private const float OrthoSizeWide = 20f;   // 正交→透视的中转「拉远」尺寸
        private const float FovWide = 90f;         // 透视侧的中转广角
        private const float Fov3D = 60f;           // 3D 座舱视野 FOV

        private GameRoot root;
        private Camera cam;
        private SpaceEnvironment3D env;
        private SpaceRift rift;         // 3D 纵深战场的空间裂缝机制（Phase 9）
        private ScreenCrack crack;
        private Transform starLayer;

        private SpaceMode mode = SpaceMode.TwoD;
        private bool transitioning;

        /// <summary>Phase 5：切换定格时长加成（天赋树「时间掌控」），开局由 GameRoot 注入。</summary>
        public float FreezeBonus;

        /// <summary>由 GameRoot 在 Awake 里调用一次，完成依赖注入。</summary>
        public void Init(GameRoot root, Camera cam, Transform starLayer)
        {
            this.root = root;
            this.cam = cam;
            this.starLayer = starLayer;

            env = new SpaceEnvironment3D();
            env.Build(transform);

            rift = new SpaceRift(root, transform);   // 空间裂缝机制

            crack = gameObject.AddComponent<ScreenCrack>();
            crack.Build();

            ApplyVisibility();
        }

        /// <summary>World 每局重建后，星空层是新的，需要重新绑定并同步可见性。</summary>
        public void BindStarLayer(Transform layer)
        {
            starLayer = layer;
            ApplyVisibility();
        }

        public void Toggle()
        {
            if (transitioning) return;
            if (mode == SpaceMode.TwoD) ShiftTo3D();
            else ShiftTo2D();
        }

        public void ShiftTo3D()
        {
            if (!transitioning && mode == SpaceMode.TwoD)
                StartCoroutine(DoShift(true));
        }

        public void ShiftTo2D()
        {
            if (!transitioning && mode == SpaceMode.ThreeD)
                StartCoroutine(DoShift(false));
        }

        /// <summary>回到主菜单时强制复位到 2D，保证菜单背景干净。</summary>
        public void ResetTo2D()
        {
            StopAllCoroutines();
            transitioning = false;
            mode = SpaceMode.TwoD;
            Time.timeScale = 1f;
            SetCamera(1f, false);             // 复位为正交相机
            ApplyVisibility();
        }

        // ---------- 切换核心 ----------

        private IEnumerator DoShift(bool to3D)
        {
            transitioning = true;
            mode = to3D ? SpaceMode.ThreeD : SpaceMode.TwoD;

            // 1) 时间冻结：先用极慢速定格，制造「撕裂前」的悬停
            Time.timeScale = BalanceConfig.ShiftTimeScale;
            crack.Pulse(BalanceConfig.ShiftCrackTime);
            if (root != null)
            {
                root.Hud.Flash();
                root.Sfx("shift", 0.85f);   // Phase 6：时空撕裂专用音效
                root.Shake(0.3f);           // Phase 6：切换震屏
            }
            ApplyVisibility();

            // 定格持续一小段「真实时间」（不受 timeScale 影响）
            yield return new WaitForSecondsRealtime(BalanceConfig.ShiftFreezeTime + FreezeBonus);

            // 2) 相机正交↔透视过渡（用非缩放时间推进，冻结期间也平滑）
            float dur = Mathf.Max(0.05f, BalanceConfig.ShiftTransitionTime);
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                SetCamera(k, to3D);
                yield return null;
            }

            // 3) 定格结束，恢复正常时间流速（3D 态战斗照常进行，不冻结）
            SetCamera(1f, to3D);
            Time.timeScale = 1f;
            transitioning = false;

            if (root != null)
                root.Hud.ShowBanner(to3D ? "时空裂隙 → 3D 纵深战场（战斗继续 · Tab 返回）" : "回到 2D 弹幕空域", 1.8f);
        }

        /// <summary>3D 态每帧向前滚动环境，营造「飞机突进穿过森林」的纵深流动感。</summary>
        private void Update()
        {
            if (mode == SpaceMode.ThreeD && !transitioning)
            {
                if (env != null) env.Scroll(Time.deltaTime);
                if (rift != null) rift.Tick(Time.deltaTime);   // 空间裂缝：逼近 + 加速 + 碰撞判定
                // 座舱相机跟随玩家 x + 高度（玩家上下移动 = 座舱爬升/俯冲），看向前方纵深
                if (cam != null) cam.transform.position = new Vector3(PlayerX(), CamY3D(), CamZ3D);
            }
        }

        /// <summary>按进度 k 设置相机：正交↔透视的「拉远—换装—拉近」连续过渡，位置在 2D 与 3D 之间插值。</summary>
        private void SetCamera(float k, bool to3D)
        {
            if (cam == null) return;

            float posK = to3D ? SmoothStep(k) : 1f - SmoothStep(k);
            Vector3 p3D = new Vector3(PlayerX(), CamY3D(), CamZ3D);   // 尾随相机：跟随玩家 x，y 半跟随（主体保留净位移）
            cam.transform.position = Vector3.Lerp(CamPos2D, p3D, posK);
            cam.transform.rotation = Quaternion.identity;   // 看向 +z（前方纵深），与 2D 同向，过渡无需旋转插值

            if (to3D)
            {
                if (k < 0.5f)
                {
                    cam.orthographic = true;
                    cam.orthographicSize = Mathf.Lerp(OrthoSize2D, OrthoSizeWide, k * 2f);
                }
                else
                {
                    cam.orthographic = false;
                    cam.fieldOfView = Mathf.Lerp(FovWide, Fov3D, (k - 0.5f) * 2f);
                }
            }
            else
            {
                if (k < 0.5f)
                {
                    cam.orthographic = false;
                    cam.fieldOfView = Mathf.Lerp(Fov3D, FovWide, k * 2f);
                }
                else
                {
                    cam.orthographic = true;
                    cam.orthographicSize = Mathf.Lerp(OrthoSizeWide, OrthoSize2D, (k - 0.5f) * 2f);
                }
            }
        }

        private void ApplyVisibility()
        {
            bool show3D = mode == SpaceMode.ThreeD;
            if (starLayer != null) starLayer.gameObject.SetActive(!show3D);
            if (env != null) env.SetVisible(show3D);
            if (rift != null)
            {
                rift.Reset();                 // 每次切换都重新计时，避免裂缝状态串场
                rift.SetVisible(show3D);
            }
            RenderSettings.fog = show3D;

            // 纵深投影开关 + 座舱视角下隐藏自己的飞机（从机舱里看不到机身）
            DepthVisual.Active = show3D;
            if (root != null && root.Player != null)
            {
                // 尾随视角：显示玩家机身（能看到自己），尾焰/护盾未做纵深投影故仍隐藏避免错位
                root.Player.SetCockpitMode(show3D);
            }

            // 天空盒：2D 与 3D 态都用天空盒（扩展包 17MB 月花天空作为背景）。
            // 2D 态的星空星点（sortingOrder -5）会自然叠加在天空盒之上，背景更丰富。
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
            }
        }

        private static float SmoothStep(float k)
        {
            k = Mathf.Clamp01(k);
            return k * k * (3f - 2f * k);
        }

        private float PlayerX()
        {
            return root != null && root.Player != null ? root.Player.transform.position.x : 0f;
        }

        private float PlayerY()
        {
            return root != null && root.Player != null ? root.Player.transform.position.y : -4.2f;
        }

        /// <summary>3D 态相机 y：半跟随玩家渲染 y（保留爬升俯冲感，同时让玩家主体在屏幕里有净位移）。</summary>
        private float CamY3D()
        {
            return DepthVisual.PlayerRenderY(PlayerY()) * 0.5f;
        }
    }
}
