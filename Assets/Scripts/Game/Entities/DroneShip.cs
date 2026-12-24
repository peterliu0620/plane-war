using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 无人机僚机（本次大改版新增「小飞机战斗」概念）：
    /// 由天赋树解锁（DroneCount），开局由 GameRoot 按数量生成，环绕在玩家周围，
    /// 自动锁定最近的敌机开火。伤害 / 射速由天赋（DroneDamage / DroneFireRate）决定。
    ///
    /// 设计取舍：无人机是纯辅助火力，不吃玩家的弹道 / 穿透 / 元素，只吃「僚机伤害 / 射速」，
    /// 这样天赋树里「无人机」这一枝有自己独立的成长曲线，和「火力」枝形成流派区分。
    /// </summary>
    public class DroneShip : MonoBehaviour
    {
        private Vector3 offset;        // 相对玩家的固定偏移（环绕位置）
        private int damage;            // 单发伤害
        private float fireInterval;    // 射击间隔
        private float fireTimer;
        private SpriteRenderer sr;

        /// <summary>由 GameRoot 生成时调用：设定环绕偏移、伤害、射速。</summary>
        public void Init(Vector3 offset, int damage, float fireInterval)
        {
            this.offset = offset;
            this.damage = damage;
            this.fireInterval = fireInterval;

            sr = GetComponentInChildren<SpriteRenderer>();   // 精灵在 Visual 子物体（3D 座舱纵深投影）
            if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();   // 兜底
            sr.sprite = ArtFactory.Get("drone");
            sr.sortingOrder = 9;   // 玩家(10)之下，敌机(6)之上
            fireTimer = Random.Range(0.05f, fireInterval);
        }

        private void Update()
        {
            if (!GameRoot.I.IsPlaying || GameRoot.I.CombatFrozen) return;
            PlayerShip player = GameRoot.I.Player;
            if (player == null) return;

            // 跟随玩家（保持相对偏移，玩家怎么动，僚机就怎么跟）
            transform.position = player.transform.position + offset;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 5f + offset.x) * 8f);

            // 锁定最近敌机
            EnemyShip target = null;
            float best = float.MaxValue;
            var enemies = GameRoot.I.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyShip e = enemies[i];
                if (e == null || e.Dead) continue;
                float d = (e.transform.position - transform.position).sqrMagnitude;
                if (d < best) { best = d; target = e; }
            }

            fireTimer -= Time.deltaTime;
            if (target != null && fireTimer <= 0f)
            {
                fireTimer = fireInterval;
                FireAt(target);
            }
        }

        private void FireAt(EnemyShip target)
        {
            Vector3 p = transform.position;
            Vector2 dir = (Vector2)(target.transform.position - p);
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.up;
            dir.Normalize();
            // 僚机弹道：基础弹速 ×0.9，伤害走天赋，无穿透、无元素（辅助定位）
            GameRoot.I.SpawnBullet(p, dir * (BalanceConfig.PlayerBulletSpeed * 0.9f),
                true, damage, "bullet_drone", 0.15f);
        }
    }
}
