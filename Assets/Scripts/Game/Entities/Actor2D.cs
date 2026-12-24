using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 第 5 周「基类与子类」的落地：玩家与敌机共同的契约。
    ///
    /// 设计思路（答辩可讲）：
    ///   受伤是两类实体唯一完全相同的动作，但"怎么死"完全不同——
    ///   敌机死了要爆炸计分，玩家死了要扣命并进入无敌帧。
    ///   所以基类只固定"受伤入口 + 血量归零触发 OnDeath"，
    ///   OnDeath 留给子类各自实现，这正是抽象方法要解决的问题。
    /// </summary>
    public abstract class Actor2D : MonoBehaviour
    {
        public int HP;
        public int MaxHP;
        public bool Dead;

        /// <summary>初始化血量。子类构造好参数后调用一次。</summary>
        public void SetupHP(int hp)
        {
            HP = MaxHP = Mathf.Max(1, hp);
            Dead = false;
        }

        /// <summary>
        /// 通用受伤：扣血，扣到 0 触发 OnDeath。
        /// 子类可覆盖它来插入自己的规则（玩家就覆盖了，为了加无敌帧与护盾判定）。
        /// </summary>
        public virtual void TakeDamage(int damage)
        {
            if (Dead) return;
            HP -= damage;
            if (HP > 0) return;
            HP = 0;
            Dead = true;
            OnDeath();
        }

        /// <summary>血量归零时做什么。敌机爆炸计分、玩家扣命无敌——由子类决定。</summary>
        protected abstract void OnDeath();
    }
}
