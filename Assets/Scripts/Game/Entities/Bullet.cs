using UnityEngine;

namespace PlaneWar
{
    /// <summary>子弹可携带的元素类型（本次大改版新增：火/冰/雷/毒四元素）。</summary>
    public enum Element { None, Fire, Frost, Lightning, Poison }

    /// <summary>子弹：用 Rigidbody2D.MovePosition 驱动，Collider2D 做 Trigger 判定（物理维度）。</summary>
    public class Bullet : MonoBehaviour
    {
        public Vector2 Velocity;
        public bool FromPlayer;
        public int Damage = 1;
        public float Life = 7f;
        public bool Grazed;          // 敌弹是否已被"擦"过，防止同一颗反复加能量
        public int Pierce;           // 穿透次数（Phase 3 技能）：>0 时命中敌人不消失、可继续飞
        public bool Homing;          // 追踪弹（Phase 4）：每帧朝玩家转向
        public float HomingTurnRate; // 每秒最大转向角（度）

        // ---- 大改版新增：暴击 + 元素 ----
        public bool Crit;            // 本发是否暴击（由 PlayerShip.Fire 按天赋暴击率掷出）
        public Element Element;      // 本发携带的元素（None = 无）
        public int ElementLevel;     // 元素等级（决定灼烧/减速/连锁/中毒强度）

        // ---- Phase 10：敌弹拖尾颜色（按弹种着色，让弹道更清晰）----
        public Color TrailTint = Color.white;

        private Rigidbody2D rb;
        private bool dead;
        private float trailTimer;   // Phase 6：拖尾计时

        public void Init(Vector2 velocity, bool fromPlayer, int damage, float life = 7f, int pierce = 0, float homingTurn = 0f)
        {
            Velocity = velocity;
            FromPlayer = fromPlayer;
            Damage = damage;
            Life = life;
            Grazed = false;
            Pierce = pierce;
            Homing = homingTurn > 0f;
            HomingTurnRate = homingTurn;
            Crit = false;          // 每次从池取出都复位，避免串味
            Element = Element.None;
            ElementLevel = 0;
            TrailTint = Color.white;   // 每次取出复位拖尾色，避免串味

            // 对象池复用：上一轮撞过敌机时 dead 已被置 true，不清掉会「复活即死亡」
            dead = false;

            rb = GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.velocity = Vector2.zero;     // 清掉残留速度，避免取出瞬间被物理推一下
                rb.position = new Vector2(transform.position.x, transform.position.y);
            }
        }

        private void FixedUpdate()
        {
            if (rb == null) rb = GetComponent<Rigidbody2D>();
            if (!GameRoot.I.IsPlaying || GameRoot.I.CombatFrozen || rb == null) return;

            // 追踪弹：每帧朝玩家方向平滑转向，形成「甩尾」的追踪弹道
            if (Homing && !FromPlayer && GameRoot.I != null)
            {
                Vector2 toPlayer = (Vector2)(GameRoot.I.PlayerPos - transform.position);
                if (toPlayer.sqrMagnitude > 0.01f)
                {
                    float cur = Vector2.SignedAngle(Vector2.up, Velocity.normalized);
                    float target = Vector2.SignedAngle(Vector2.up, toPlayer.normalized);
                    float step = Mathf.Clamp(target - cur, -HomingTurnRate * Time.fixedDeltaTime, HomingTurnRate * Time.fixedDeltaTime);
                    float speed = Velocity.magnitude;
                    Velocity = (Vector2)(Quaternion.Euler(0f, 0f, cur + step) * Vector2.up) * speed;
                }
            }

            rb.MovePosition(rb.position + Velocity * Time.fixedDeltaTime);
        }

        private void Update()
        {
            if (!GameRoot.I.IsPlaying || GameRoot.I.CombatFrozen) return;
            Life -= Time.deltaTime;
            Vector3 p = transform.position;
            if (Life <= 0f || Mathf.Abs(p.y) > 8.5f || Mathf.Abs(p.x) > 6.5f) { Kill(); return; }

            // Phase 12：拖尾间隔 0.05→0.09，降低满屏粒子密度（尤其 3D 态敌人密集时）
            trailTimer -= Time.deltaTime;
            if (trailTimer <= 0f)
            {
                trailTimer = 0.09f;
                GameRoot.I.FxBurst(p,
                    FromPlayer ? TrailColor() : TrailTint,
                    1, 0.3f, 0.06f, "glow");
            }
        }

        /// <summary>玩家弹拖尾颜色随元素变化，让元素效果在弹道上肉眼可见。</summary>
        private Color TrailColor()
        {
            switch (Element)
            {
                case Element.Fire:      return new Color(1f, 0.62f, 0.25f);
                case Element.Frost:     return new Color(0.7f, 0.9f, 1f);
                case Element.Lightning: return new Color(1f, 0.9f, 0.35f);
                case Element.Poison:    return new Color(0.55f, 1f, 0.6f);
                default:                return new Color(0.5f, 0.9f, 1f);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (dead || !GameRoot.I.IsPlaying || GameRoot.I.CombatFrozen) return;

            if (FromPlayer)
            {
                var enemy = other.GetComponent<EnemyShip>();
                if (enemy != null)
                {
                    // 暴击：伤害按（基础 1.5 + 天赋暴击伤害加成）翻倍
                    int dmg = Damage;
                    if (Crit) dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * (BalanceConfig.CritBaseMult + GameRoot.I.Stats.CritDamageBonus)));
                    enemy.TakeDamage(dmg);

                    // 元素：命中后施加灼烧 / 减速 / 连锁 / 中毒
                    if (Element != Element.None) enemy.ApplyElement(Element, ElementLevel);

                    // 穿透弹：命中后不销毁，穿透次数 -1，继续向前穿下一个敌人
                    if (Pierce > 0) Pierce--;
                    else Kill();
                }
            }
            else
            {
                var player = other.GetComponent<PlayerShip>();
                if (player != null) { player.TakeDamage(Damage); Kill(); }
            }
        }

        /// <summary>
        /// 销毁改成「归还对象池」：不再 Destroy，而是停用后交回池里等下次复用。
        /// 这是题目 6「对象池」这一项真正落在代码上的地方。
        /// </summary>
        public void Kill()
        {
            if (dead) return;
            dead = true;
            gameObject.SetActive(false);   // 立刻退出物理与遍历，避免同一帧被重复结算

            if (GameRoot.I != null) GameRoot.I.ReleaseBullet(this);
            else Destroy(gameObject);      // 极少数场景（没有 GameRoot）退化为直接销毁
        }
    }
}
