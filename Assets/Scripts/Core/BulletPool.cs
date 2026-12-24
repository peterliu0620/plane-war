using System.Collections.Generic;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 对象池（对应考查方案 §一 题目 6「可用课内内容：物理、对象池、UI」中的对象池）。
    ///
    /// 为什么这里确实需要它：子弹是全场生成最频繁的对象。玩家满级每秒打出十余发，
    /// BOSS 一轮扇形 7 发，一局下来上千颗。如果每颗都 Instantiate + Destroy，
    /// 每帧都在产生托管堆垃圾，并周期性触发 GC，表现为帧率锯齿（弹幕密集时最明显）。
    /// 改成「取出 → 用完还回」之后，实例总数稳定在一个很小的值上，之后全部复用。
    ///
    /// 复用时的三个关键点：
    ///   1. SetActive(false) 之后 Update 不再执行，对象既不会继续飞、也不参与物理；
    ///   2. 还回池时把父节点从 World 挪到池根，这样重开一局销毁 World 时它不会被连带销毁；
    ///   3. 取出来时必须把上一轮的状态清干净（死亡标记、速度、擦弹标记），否则会带着旧状态复活。
    /// </summary>
    public class BulletPool
    {
        private readonly Stack<Bullet> free = new Stack<Bullet>();
        private readonly Transform root;

        /// <summary>累计新建实例数。第一次取用时才新建，之后只复用。</summary>
        public int Created;

        /// <summary>累计复用次数。一局内这个数字会远大于 Created，这就是「池真的在工作」的证据。</summary>
        public int Reused;

        /// <summary>当前池中空闲数量（屏幕上不显示，调试时可看）。</summary>
        public int FreeCount { get { return free.Count; } }

        public BulletPool(Transform poolRoot)
        {
            root = poolRoot;
        }

        /// <summary>取一颗子弹；池空时返回 null，由调用方负责新建。</summary>
        public Bullet Get(Transform parent)
        {
            while (free.Count > 0)
            {
                Bullet b = free.Pop();
                if (b == null) continue;      // 场景切换后栈里可能留着已被销毁的引用，跳过
                b.transform.SetParent(parent, false);
                b.gameObject.SetActive(true);
                Reused++;
                return b;
            }
            return null;
        }

        /// <summary>还回一颗子弹：停用、挂回池根、压栈等下次取用。</summary>
        public void Release(Bullet b)
        {
            if (b == null) return;
            b.gameObject.SetActive(false);
            if (root != null) b.transform.SetParent(root, false);
            free.Push(b);
        }
    }
}
