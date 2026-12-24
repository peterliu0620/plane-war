using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 屏幕震动（Phase 6）：给爆炸、破阵、BOSS 死亡这些「重」时刻加手感。
    ///
    /// 做法：维护一个 0..1 的 trauma（创伤值），Add() 往里加、每帧自然衰减；
    /// 位移量 = trauma² × 最大幅度 × 随机方向，平方让「轻伤微抖、重伤猛晃」。
    /// 用「增量偏移」实现：每帧只把相机从上一帧的震位挪到这一帧的震位，
    /// 不碰相机基础位置，因此与 SpaceShiftManager 的正交↔透视相机过渡互不干扰。
    /// </summary>
    public class ScreenShake : MonoBehaviour
    {
        public float MaxShake = 0.28f;   // trauma=1 时的最大单轴位移（世界单位）
        public float Decay = 1.8f;       // 每秒衰减速率

        private Camera cam;
        private float trauma;
        private Vector3 lastOffset;

        public void Init(Camera camera)
        {
            cam = camera;
        }

        /// <summary>叠加震动。amount 建议 0.2（轻）～ 0.6（重），内部封顶到 1。</summary>
        public void Add(float amount)
        {
            trauma = Mathf.Min(1f, trauma + amount);
        }

        private void LateUpdate()
        {
            if (cam == null) return;

            Vector3 newOffset = Vector3.zero;
            if (trauma > 0.001f)
            {
                float shake = trauma * trauma;
                float t = Time.unscaledTime * 42f;   // 非缩放时间：时间冻结时也在抖
                newOffset = new Vector3(
                    (Mathf.PerlinNoise(t, 0.7f) - 0.5f) * 2f,
                    (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f,
                    0f) * shake * MaxShake;

                trauma = Mathf.Max(0f, trauma - Decay * Time.unscaledDeltaTime);
            }

            // 增量式位移：与任何设置相机绝对位置的代码解耦
            cam.transform.position += (newOffset - lastOffset);
            lastOffset = newOffset;
        }

        /// <summary>回到菜单等需要稳定画面时，清空震动并回正。</summary>
        public void ResetShake()
        {
            trauma = 0f;
            if (cam != null && lastOffset != Vector3.zero)
            {
                cam.transform.position -= lastOffset;
                lastOffset = Vector3.zero;
            }
        }
    }
}
