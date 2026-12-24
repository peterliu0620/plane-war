using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 玩家：输入、移动、连射、火力等级、无敌帧、护盾、倾斜/尾焰动画。
    ///
    /// 继承自 Actor2D（第 5 周）。这里有一个值得答辩时讲的设计取舍：
    /// 玩家虽然也是 Actor2D，但**完全覆盖**了 TakeDamage，一步都没走基类实现——
    /// 因为玩家掉一次命不等于死亡，还要进无敌帧、掉火力、扣 GameRoot 的命数。
    /// 「继承不等于必须复用基类实现」，这正是虚拟方法存在的意义。
    ///
    /// 炮口 Muzzle 是飞机的**子物体**（第 9 周 localPosition）：
    /// 机身倾斜时炮口跟着转，子弹从炮口出，而不是从写死的世界坐标出。
    /// </summary>
    public class PlayerShip : Actor2D
    {
        public float Invulnerable = 0f;
        public float ShieldTime = 0f;

        private Rigidbody2D rb;
        private SpriteRenderer sr;
        private Sprite normalSprite;
        private Sprite hitSprite;
        private Transform flame;
        private Transform shieldRing;
        private Transform muzzle;
        private Vector3 flameScale;
        private Vector3 ringScale;
        private Vector2 move;
        private float fireTimer;
        private bool cockpitMode;   // 3D 座舱态：隐藏自己的飞机视觉（尾焰/护盾随动）

        public void Init()
        {
            SetupHP(BalanceConfig.StartLives);   // 与本局命数同步，掉一次命 HP 减 1
            normalSprite = ArtFactory.Get("player");
            hitSprite = ArtFactory.Get("player_hit");
            sr = GetComponentInChildren<SpriteRenderer>();   // 精灵在 Visual 子物体（3D 座舱纵深投影）
            if (sr == null) sr = GetComponent<SpriteRenderer>();   // 兜底
            sr.sprite = normalSprite;
            sr.sortingOrder = 10;

            rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = gameObject.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            // Collider 的 radius 是世界单位（根物体不再缩放，精灵缩放已移到 Visual 子物体）
            col.radius = 0.24f;

            // 第 9 周：炮口作为子物体，用 localPosition 定位（这样才会跟着机身倾斜一起转）
            var mz = new GameObject("Muzzle");
            mz.transform.SetParent(transform, false);
            float sy = Mathf.Max(0.0001f, transform.localScale.y);
            mz.transform.localPosition = new Vector3(0f, 0.45f / sy, 0f);
            muzzle = mz.transform;

            flame = ArtFactory.Create("engine_flame", "spark", 0.26f, GameRoot.I.World, 9).transform;
            flame.GetComponent<SpriteRenderer>().color = new Color(0.45f, 0.9f, 1f, 0.95f);
            flameScale = flame.localScale;

            shieldRing = ArtFactory.Create("shield_ring", "shield_ring", 1.5f, GameRoot.I.World, 12).transform;
            ringScale = shieldRing.localScale;
            shieldRing.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!GameRoot.I.IsPlaying || GameRoot.I.CombatFrozen) return;   // 3D 第一人称段：战斗冻结
            float dt = Time.deltaTime;

            move = Vector2.zero;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) move.x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move.x += 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) move.y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) move.y -= 1f;
            if (move.sqrMagnitude > 1f) move.Normalize();

            bool firing = Input.GetKey(KeyCode.J) || Input.GetKey(KeyCode.Space) || Input.GetMouseButton(0);
            if (firing)
            {
                fireTimer -= dt;
                if (fireTimer <= 0f) { Fire(); fireTimer = BalanceConfig.PlayerFireInterval * GameRoot.I.Stats.FireIntervalMult; }
            }
            else fireTimer = 0f;

            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift) || Input.GetKeyDown(KeyCode.K))
                GameRoot.I.TryBurst();

            Invulnerable = Mathf.Max(0f, Invulnerable - dt);
            ShieldTime = Mathf.Max(0f, ShieldTime - dt);

            // 动画：机身倾斜 + 受击闪白 + 尾焰脉动 + 护盾环旋转
            transform.rotation = Quaternion.Lerp(transform.rotation,
                Quaternion.Euler(0f, 0f, -move.x * 14f), Mathf.Clamp01(10f * dt));

            bool blink = Invulnerable > 0f && Mathf.FloorToInt(Invulnerable * 12f) % 2 == 0;
            sr.sprite = blink ? hitSprite : normalSprite;
            Color c = blink ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
            sr.color = c;

            if (flame != null)
            {
                flame.gameObject.SetActive(!cockpitMode);
                flame.position = transform.position + new Vector3(0f, -0.42f, 0f);
                flame.localScale = flameScale * (0.85f + Mathf.Sin(Time.time * 24f) * 0.25f);
            }
            if (shieldRing != null)
            {
                bool on = ShieldTime > 0f && !cockpitMode;
                shieldRing.gameObject.SetActive(on);
                if (on)
                {
                    shieldRing.position = transform.position;
                    shieldRing.Rotate(0f, 0f, 90f * dt);
                    shieldRing.localScale = ringScale * (1f + Mathf.Sin(Time.time * 6f) * 0.06f);
                }
            }
        }

        private void FixedUpdate()
        {
            if (rb == null) rb = GetComponent<Rigidbody2D>();
            if (!GameRoot.I.IsPlaying || GameRoot.I.CombatFrozen || rb == null) return;

            Vector2 target = rb.position + move * (BalanceConfig.PlayerSpeed * GameRoot.I.Stats.MoveSpeedMult * Time.fixedDeltaTime);
            target.x = Mathf.Clamp(target.x, -3.7f, 3.7f);
            target.y = Mathf.Clamp(target.y, -5.1f, 4.6f);
            rb.MovePosition(target);
        }

        private void Fire()
        {
            // 从子物体炮口出弹：炮口跟着机身倾斜转，所以侧倾时弹道也微微跟着偏
            Vector3 p = muzzle != null ? muzzle.position : transform.position + new Vector3(0f, 0.45f, 0f);
            GameRoot.I.Sfx("shoot", 0.45f);
            // Phase 6：炮口闪光（每发一个短命光斑）
            GameRoot.I.FxBurst(p, new Color(0.55f, 0.95f, 1f), 1, 0.6f, 0.10f, "glow");

            // Phase 3 局内成长：伤害、弹道数、弹速、穿透全部来自技能系统写入的 Stats
            PlayerStats s = GameRoot.I.Stats;
            float speed = BalanceConfig.PlayerBulletSpeed * s.BulletSpeedMult;
            int dmg = BalanceConfig.PlayerBulletDamage + s.DamageBonus;
            int pierce = s.Pierce;
            int n = 1 + s.ExtraBullets;   // 弹道数：基础 1 发 + 额外

            if (n <= 1)
            {
                Bullet b = GameRoot.I.SpawnBullet(p, new Vector2(0f, speed), true, dmg, "bullet_player", 0.18f, pierce);
                ApplyBulletTraits(b);
                return;
            }

            // 多弹道：中间直射 + 两侧对称散射（横向速度分量拉开扇面，弹越多扇面越宽）
            float step = 0.55f;
            for (int i = 0; i < n; i++)
            {
                float off = (i - (n - 1) * 0.5f) * step;
                Bullet b = GameRoot.I.SpawnBullet(p, new Vector2(off, speed), true, dmg, "bullet_player", 0.18f, pierce);
                ApplyBulletTraits(b);
            }
        }

        /// <summary>
        /// 大改版新增：给玩家子弹附加暴击与元素。
        ///   暴击：按天赋暴击率掷出；
        ///   元素：取玩家四元素中等级最高的那种，附到子弹上（命中后由 EnemyShip 结算灼烧/减速/连锁/中毒），
        ///        子弹外观与拖尾也随之换色，肉眼可辨。
        /// </summary>
        private void ApplyBulletTraits(Bullet b)
        {
            if (b == null) return;
            PlayerStats s = GameRoot.I.Stats;

            // 暴击
            if (s.CritChance > 0f && Random.value < s.CritChance)
            {
                b.Crit = true;
                b.Element = Element.None;
            }

            // 元素：选等级最高的那种
            int fire = s.FireLevel, frost = s.FrostLevel, light = s.LightningLevel, poison = s.PoisonLevel;
            int best = Mathf.Max(fire, Mathf.Max(frost, Mathf.Max(light, poison)));
            if (best <= 0) return;

            Element element;
            string shape;
            if (fire == best)      { element = Element.Fire;      shape = "bullet_fire"; }
            else if (frost == best){ element = Element.Frost;     shape = "bullet_frost"; }
            else if (light == best){ element = Element.Lightning; shape = "bullet_lightning"; }
            else                   { element = Element.Poison;    shape = "bullet_poison"; }

            b.Element = element;
            b.ElementLevel = best;

            // 换弹体颜色（换 Sprite 形状更直观）
            var sr = b.GetComponentInChildren<SpriteRenderer>();   // 精灵在 Visual 子物体
            if (sr == null) sr = b.GetComponent<SpriteRenderer>();
            if (sr != null) sr.sprite = ArtFactory.Get(shape);
        }

        /// <summary>
        /// 覆盖基类：玩家受伤要先过无敌帧和护盾两道关，再扣命。
        /// 这里刻意不调 base.TakeDamage——玩家掉一命不等于死亡，语义和敌机不同。
        /// </summary>
        public override void TakeDamage(int damage)
        {
            if (Invulnerable > 0f || !GameRoot.I.IsPlaying) return;

            // 大改版新增：减伤天赋折算成「闪避概率」，先于护盾判定（闪避时不消耗护盾）
            float resist = GameRoot.I.Stats != null ? GameRoot.I.Stats.DamageResistMult : 1f;
            float dodgeChance = Mathf.Clamp01(1f - resist);
            if (dodgeChance > 0f && Random.value < dodgeChance)
            {
                GameRoot.I.Sfx("graze", 0.5f);
                GameRoot.I.FxBurst(transform.position, new Color(0.7f, 0.95f, 1f), 8, 2f, 0.10f, "glow");
                return;   // 闪避成功，不扣命
            }

            if (ShieldTime > 0f)
            {
                ShieldTime = 0f;
                Invulnerable = 0.8f;
                GameRoot.I.Sfx("hit", 0.8f);
                GameRoot.I.FxBurst(transform.position, new Color(0.4f, 0.9f, 1f), 12, 2.4f, 0.12f);
                GameRoot.I.Shake(0.18f);   // Phase 6：护盾格挡轻震
                return;
            }

            HP = Mathf.Max(0, HP - 1);
            Dead = HP <= 0;
            GameRoot.I.OnPlayerHit();
            GameRoot.I.Sfx("explosion", 0.8f);
            GameRoot.I.FxBurst(transform.position, new Color(1f, 0.6f, 0.3f), 18, 3.2f, 0.14f);
            GameRoot.I.Shake(0.35f);       // Phase 6：中弹重震

            if (Dead) OnDeath();
            else Invulnerable = 1.5f;
        }

        /// <summary>命数归零：只做本体特效，结算由 GameRoot 接管。</summary>
        protected override void OnDeath()
        {
            GameRoot.I.FxBurst(transform.position, new Color(1f, 0.85f, 0.4f), 34, 4.2f, 0.16f);
            GameRoot.I.FxBurst(transform.position, new Color(0.6f, 0.6f, 0.7f), 8, 1.5f, 0.22f, "smoke");
            GameRoot.I.Shake(0.55f);   // Phase 6：坠机重震
        }

        /// <summary>3D 座舱态开关：隐藏自己的飞机视觉（尾焰/护盾随动）。</summary>
        public void SetCockpitMode(bool on)
        {
            cockpitMode = on;
            if (flame != null) flame.gameObject.SetActive(!on);
        }

        /// <summary>回血道具用：命数 +1 时同步内部 HP，保证两边一致。</summary>
        public void HealOne()
        {
            HP = Mathf.Min(MaxHP, HP + 1);
            Dead = false;
        }

        /// <summary>
        /// 统一护盾发放入口：道具、技能、天赋树都走这里，保证「护盾精通」加成对每一处生效。
        /// </summary>
        public void GrantShield()
        {
            ShieldTime = BalanceConfig.ShieldTime + GameRoot.I.Meta.ShieldBonus;
            GameRoot.I.Sfx("shield", 0.7f);   // Phase 6：护盾升起音效
            GameRoot.I.FxBurst(transform.position, new Color(0.4f, 0.9f, 1f), 10, 2f, 0.12f, "glow");
        }

        private void OnDestroy()
        {
            if (flame != null) Destroy(flame.gameObject);
            if (shieldRing != null) Destroy(shieldRing.gameObject);
        }
    }
}
