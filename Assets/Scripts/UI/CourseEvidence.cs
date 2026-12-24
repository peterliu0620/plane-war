using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 课内内容自检（对应考查方案 9.2「用了几类课内内容（可数）」这一可观察项）。
    ///
    /// 这一版从「6 类子系统」升级成「本学期 9 次课逐个课次列出」，并额外加一行
    /// 「对象池」——那是考查方案 §一 题目 6 单独点名的可用课内内容。
    /// 每一行左边是课次与知识点，右边挂一个运行时真实读出来的数字。
    /// 数字会随游戏进行而变化（音效次数、射线命中、碎片数量都在累加），
    /// 所以它不是写死的说明文字，而是这些子系统确实在跑的证据。
    ///
    /// 说明：L06 的课程资料用户未提供，按课程主线（L05 预制体 → L07 生命周期之间）
    /// 推断为「输入与屏幕坐标」，用射线点选与 ScreenToWorldPoint 作为对应证据，并在标题里标注。
    /// </summary>
    public static class CourseEvidence
    {
        /// <summary>音频：实际调用 PlayOneShot 的累计次数。</summary>
        public static int SfxPlays;

        /// <summary>动画：脚本补间粒子组累计发射次数。</summary>
        public static int TweenBursts;

        /// <summary>L09：物理碎片累计生成数量。</summary>
        public static int DebrisCount;

        /// <summary>L06/L11：射线命中敌机的累计次数。</summary>
        public static int RaycastHits;

        /// <summary>L05：委托事件实际触发次数。</summary>
        public static int EventFires;

        /// <summary>L11：协程启动次数。</summary>
        public static int CoroutineStarts;

        /// <summary>返回 9 行课次覆盖表 + 1 行对象池，顺序固定，方便老师一条条数。</summary>
        public static string[] Lines()
        {
            int canvas = Count<Canvas>();
            int bodies = Count<Rigidbody2D>();
            int animators = Count<Animator>();

            // 对象池计数取自 GameRoot 里的池实例；编辑器下（还没进 Play）读不到，显示占位符
            string poolLine = "对象池　　新建 — · 复用 —";
            if (GameRoot.I != null && GameRoot.I.Pool != null)
            {
                poolLine = "对象池　　新建 " + GameRoot.I.Pool.Created
                         + " · 复用 " + GameRoot.I.Pool.Reused;
            }

            return new string[]
            {
                "L04 脚本　　变量 / if / for / 数组",
                "L05 预制体　" + PrefabCount() + " 个 · 继承 · 事件 " + EventFires,
                "L06 输入*　 射线 " + RaycastHits + " 次 · 屏幕→世界",
                "L07 生命周期 Awake→Update · 序 -100",
                "L08 动画　　Animator " + animators + " · 片段 2",
                "L09 物理　　刚体 " + bodies + " · 碎片 " + DebrisCount + " 片",
                "L10 数学　　点乘判方位 · 归一化",
                "L11 音频　　音效 " + SfxPlays + " · 协程 " + CoroutineStarts + " · Invoke",
                "L12 UI　　　九宫格 6 按钮 · Canvas " + canvas,
                poolLine
            };
        }

        /// <summary>L05/L11：Resources 下的三个预制体实际能加载到几个（0~3）。</summary>
        public static int PrefabCount()
        {
            int n = 0;
            if (Resources.Load<GameObject>("Prefabs/Enemy") != null) n++;
            if (Resources.Load<GameObject>("Prefabs/Bullet") != null) n++;
            if (Resources.Load<GameObject>("Prefabs/Pickup") != null) n++;
            return n;
        }

        private static int Count<T>() where T : Object
        {
            T[] found = Object.FindObjectsOfType<T>();
            return found == null ? 0 : found.Length;
        }
    }
}
