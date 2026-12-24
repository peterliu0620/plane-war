using UnityEngine;

namespace PlaneWar
{
    public enum EnemyKind { Small, Weaver, Gunner, Boar, Skull, Elite, Void, Boss }

    /// <summary>
    /// 敌机（Phase 4 扩展为 8 种）：
    ///   Small   直冲小飞机      Weaver   蛇形机
    ///   Gunner  悬停炮手        Boar     野猪冲锋兵（hsdsz 资源包 PNG 序列帧）
    ///   Skull   骷髅环绕兵      Elite    精英炮舰（三连发）
    ///   Void    次元破坏者（追踪弹+瞬移）   Boss     三阶段 BOSS
    ///
    /// 继承 Actor2D（第 5 周「基类与子类」）：血量/死亡流程走基类契约，
    /// 本类只负责「敌机特有的行为与死法」。生成走 Resources.Load 预制体（第 11 周），
    /// 取不到时退回运行时构建，保证能跑。
    ///
    /// Phase 4 教学落点：
    ///   - 追踪弹：Bullet.Homing + 每帧 SignedAngle 转向（三角函数/向量旋转）；
    ///   - 扩散弹：扇形 + 随机抖动角；
    ///   - 三阶段 BOSS：血量 66% / 33% 两条分界，半血触发时空切换（联动 Phase 2）。
    /// </summary>
    public class EnemyShip : Actor2D
    {
        public EnemyKind Kind;
        public int ScoreValue;
        public float Speed;
        public float FireInterval;

        private Rigidbody2D rb;
        private SpriteRenderer sr;
        private Vector3 baseScale;
        private float age;
        private float fireTimer;
        private float flash;
        private float baseX;
        private float stopY;
        private float dotLogTimer;
        private int volley;          // BOSS 第几轮弹幕，用来让环形与扇形交替
        private int shotLogs;        // 弹幕日志条数上限，避免刷屏

        // ---- Phase 4 新敌人状态 ----
        private int phase = 1;       // BOSS 阶段 1/2/3
        private float skullAngle;    // 骷髅环绕角
        private float voidTimer;     // 次元破坏者瞬移计时
        private float boarFrameTimer;
        private int boarFrameIndex;
        private int boarDir = 1;     // 野猪横向冲锋方向（+1 右 / -1 左）
        private float difficulty = 1f;   // Phase 7：所属关卡难度系数（缩放血量/弹速）
        public float YBias;              // 3D 态上下高度（spawn 随机，让不同敌机在不同高度平面飞来）

        // ---- 大改版新增：元素状态（灼烧/减速/中毒）----
        private float burnTimer;   // 灼烧剩余时间（>0 时持续掉血）
        private float burnDps;     // 灼烧每秒伤害
        private float poisonTimer; // 中毒剩余时间
        private float poisonDps;   // 中毒每秒伤害
        private float slowTimer;   // 减速剩余时间（>0 时移动变慢）
        private float slowFactor;  // 减速后的速度系数
        private float dotAccum;    // 灼烧/中毒的累计伤害小数（凑满 1 点才扣血，避免每帧至少扣 1）

        // 野猪序列帧缓存（静态，只加载一次）
        private static Sprite[] boarFrames;
        private static Sprite boarHurt;

        /// <summary>第 11 周：Resources 下的预制体，只加载一次。</summary>
        private static GameObject prefab;

        private static GameObject GetPrefab()
        {
            if (prefab != null) return prefab;
            prefab = Resources.Load<GameObject>("Prefabs/Enemy");
            if (prefab == null)
                Debug.LogWarning("[Resources] 未找到 Prefabs/Enemy，已退回运行时构建（检查路径大小写）");
            return prefab;
        }

        /// <summary>野猪序列帧：跑步循环 4 帧 + 受击 1 帧，加载不到退回 null（用像素形状兜底）。</summary>
        private static void EnsureBoarSprites()
        {
            if (boarFrames != null) return;
            boarFrames = new Sprite[4];
            boarFrames[0] = Resources.Load<Sprite>("EnemyArt/Boar/run");
            boarFrames[1] = Resources.Load<Sprite>("EnemyArt/Boar/trot");
            boarFrames[2] = Resources.Load<Sprite>("EnemyArt/Boar/walk");
            boarFrames[3] = Resources.Load<Sprite>("EnemyArt/Boar/idle");
            boarHurt = Resources.Load<Sprite>("EnemyArt/Boar/hurt1");
            if (boarFrames[0] == null)
                Debug.Log("[Phase4] 未加载到野猪序列帧，已退回像素形状（Resources/EnemyArt/Boar）");
        }

        /// <summary>按种类返回形状名与尺寸（野猪用 PNG，但 fallback 形状也登记）。</summary>
        private static void Visual(EnemyKind kind, out string shape, out float size)
        {
            switch (kind)
            {
                case EnemyKind.Weaver: shape = "weaver"; size = BalanceConfig.WeaverSize; break;
                case EnemyKind.Gunner: shape = "gunner"; size = BalanceConfig.GunnerSize; break;
                case EnemyKind.Boar:   shape = "boar";   size = BalanceConfig.BoarSize;   break;
                case EnemyKind.Skull:  shape = "skull";  size = BalanceConfig.SkullSize;  break;
                case EnemyKind.Elite:  shape = "elite";  size = BalanceConfig.EliteSize;  break;
                case EnemyKind.Void:   shape = "void";   size = BalanceConfig.VoidSize;   break;
                case EnemyKind.Boss:   shape = "boss";   size = BalanceConfig.BossSize;   break;
                default:               shape = "small";  size = BalanceConfig.SmallSize;  break;
            }
        }

        /// <summary>按种类返回 HP 与分值（Phase 7：普通敌人 HP 随关卡难度缩放，BOSS 血量在关卡表已定死，不重复缩放）。</summary>
        private static void Stats(EnemyKind kind, WaveConfig cfg, out int hp, out int score)
        {
            switch (kind)
            {
                case EnemyKind.Weaver: hp = BalanceConfig.WeaverHP; score = BalanceConfig.WeaverScore; break;
                case EnemyKind.Gunner: hp = BalanceConfig.GunnerHP; score = BalanceConfig.GunnerScore; break;
                case EnemyKind.Boar:   hp = BalanceConfig.BoarHP;   score = BalanceConfig.BoarScore;   break;
                case EnemyKind.Skull:  hp = BalanceConfig.SkullHP;  score = BalanceConfig.SkullScore;  break;
                case EnemyKind.Elite:  hp = BalanceConfig.EliteHP;  score = BalanceConfig.EliteScore;  break;
                case EnemyKind.Void:   hp = BalanceConfig.VoidHP;   score = BalanceConfig.VoidScore;   break;
                case EnemyKind.Boss:   hp = cfg.BossHP;             score = BalanceConfig.BossScore;   break;
                default:               hp = BalanceConfig.SmallHP;  score = BalanceConfig.SmallScore;  break;
            }

            if (kind != EnemyKind.Boss && cfg != null)
                hp = Mathf.Max(1, Mathf.RoundToInt(hp * cfg.Difficulty));
        }

        public static EnemyShip Spawn(EnemyKind kind, WaveConfig cfg, float x, Transform parent)
        {
            string shape; float size;
            Visual(kind, out shape, out size);
            int hp, score;
            Stats(kind, cfg, out hp, out score);

            EnsureBoarSprites();

            // Phase 7：优先从对象池取（复用 GameObject），池空才新建
            EnemyShip e = GameRoot.I.AcquireEnemy();
            GameObject go;
            if (e != null)
            {
                go = e.gameObject;
                go.SetActive(true);
                go.transform.SetParent(parent, false);
                go.transform.rotation = Quaternion.identity;
            }
            else
            {
                GameObject p = GetPrefab();
                if (p != null) go = Object.Instantiate(p, parent);
                else
                {
                    go = new GameObject("enemy_" + kind);
                    go.transform.SetParent(parent, false);
                }
                e = go.GetComponent<EnemyShip>();
                if (e == null) e = go.AddComponent<EnemyShip>();
            }
            go.name = "enemy_" + kind;

            // 每次生成都重设外观（池里的实例上一轮可能是别的种类/尺寸）
            // 精灵迁到 Visual 子物体（3D 座舱纵深投影），根物体承载 2D 碰撞物理
            if (go.GetComponent<DepthVisualUpdater>() == null) go.AddComponent<DepthVisualUpdater>();
            var sr = DepthVisual.Ensure(go, shape, size, 6);
            // 3D 态上下高度：随机分布，让敌机在不同高度平面飞来（而非全挤在 y=0）
            e.YBias = Random.Range(-2.2f, 2.2f);
            var eUpd = go.GetComponent<DepthVisualUpdater>();
            if (eUpd != null) eUpd.YBias = e.YBias;
            if (kind == EnemyKind.Boar && boarFrames != null && boarFrames[0] != null)
            {
                sr.sprite = boarFrames[0];       // 野猪优先用真实 PNG 素材（资源包 hsdsz/Creature）
                DepthVisual.Rescale(sr.transform, sr, size);   // 换 PNG 后按实际尺寸重算缩放
            }
            sr.sortingOrder = 6;
            sr.color = Color.white;
            go.transform.localScale = Vector3.one;
            go.transform.position = new Vector3(x, 7f, 0f);

            e.Kind = kind;
            e.SetupHP(hp);                       // 基类方法
            e.ScoreValue = score;
            e.Speed = cfg.Speed;
            e.FireInterval = cfg.FireInterval;
            e.difficulty = cfg != null ? cfg.Difficulty : 1f;   // Phase 7：关卡难度系数
            e.baseX = x;
            e.stopY = kind == EnemyKind.Boss ? 3.2f : 3.3f;
            e.sr = sr;
            e.baseScale = sr.transform.localScale;   // Visual 子物体缩放（闪白放大精灵用）
            e.fireTimer = Random.Range(0.6f, Mathf.Max(0.7f, cfg.FireInterval));
            e.phase = 1;
            e.skullAngle = Random.Range(0f, Mathf.PI * 2f);
            e.voidTimer = 2.5f;
            e.boarDir = Random.value < 0.5f ? 1 : -1;
            // Phase 7：重置池复用可能残留的瞬态状态（age/flash/弹幕计数等）
            e.age = 0f;
            e.flash = 0f;
            e.boarFrameTimer = 0f;
            e.boarFrameIndex = 0;
            e.volley = 0;
            e.shotLogs = 0;
            e.dotLogTimer = 0f;
            // 元素状态重置，防止池复用时残留上一条命的灼烧/减速/中毒
            e.burnTimer = 0f; e.burnDps = 0f;
            e.poisonTimer = 0f; e.poisonDps = 0f;
            e.slowTimer = 0f; e.slowFactor = 1f;
            e.dotAccum = 0f;

            e.rb = go.GetComponent<Rigidbody2D>();
            if (e.rb == null) e.rb = go.AddComponent<Rigidbody2D>();
            e.rb.bodyType = RigidbodyType2D.Dynamic;
            e.rb.gravityScale = 0f;
            e.rb.freezeRotation = true;
            e.rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = go.GetComponent<CircleCollider2D>();
            if (col == null) col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = size * 0.36f;
            return e;
        }

        private void Update()
        {
            if (!GameRoot.I.IsPlaying || GameRoot.I.CombatFrozen || Dead) return;   // 3D 段：战斗冻结
            float dt = Time.deltaTime;
            age += dt;

            TickElements(dt);

            flash = Mathf.Max(0f, flash - dt);
            if (sr != null)
            {
                // 闪白：缩放 Visual 子物体（精灵），不缩放根物体（碰撞体）
                sr.transform.localScale = baseScale * (flash > 0f ? 1.10f : 1f);
                sr.color = flash > 0f ? new Color(1f, 0.75f, 0.75f) : Color.white;
            }

            AnimateBoar();

            // 悬停类敌人旋转摆尾（冲锋的野猪不转，保持横向姿态）
            if (Kind != EnemyKind.Boar)
                transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(age * 3f + baseX) * 6f);

            // 会射击的敌人：在进入射程后按间隔开火
            if ((Kind == EnemyKind.Gunner || Kind == EnemyKind.Elite || Kind == EnemyKind.Skull || Kind == EnemyKind.Void || Kind == EnemyKind.Boss)
                && transform.position.y < 6f)
            {
                fireTimer -= dt;
                if (fireTimer <= 0f)
                {
                    Shoot();
                    fireTimer = FireInterval * Random.Range(0.85f, 1.15f);
                }
            }

            if (transform.position.y < -7.5f)
            {
                // 修复「不出怪」：漏场归还前必须先标记 Dead，否则该敌机会残留在 enemies 列表里，
                // 导致 WaveDirector.Cleared() 永远判 false、波次卡住不再生成新怪。
                // （对象池复用时会由 SetupHP 把 Dead 重置回 false，不影响下一次生成。）
                Dead = true;
                GameRoot.I.ReleaseEnemy(this);   // 漏掉的敌机直接离场（还池），不扣分
            }
        }

        /// <summary>元素状态计时：灼烧/中毒持续掉血（小数累积凑满 1 点再扣），减速持续计时，到期自动清除。</summary>
        private void TickElements(float dt)
        {
            float dps = 0f;
            if (burnTimer > 0f) { burnTimer -= dt; dps += burnDps; }
            if (poisonTimer > 0f) { poisonTimer -= dt; dps += poisonDps; }

            if (dps > 0f)
            {
                dotAccum += dps * dt;
                int ticks = Mathf.FloorToInt(dotAccum);
                if (ticks > 0)
                {
                    dotAccum -= ticks;
                    HP -= ticks;
                    if (HP <= 0 && !Dead) { HP = 0; Dead = true; OnDeath(); return; }
                }
            }

            if (slowTimer > 0f) slowTimer -= dt;
        }

        /// <summary>
        /// 应用元素效果（由 Bullet 命中时调用）：
        ///   火 → 灼烧（持续掉血）   冰 → 减速（移动变慢）
        ///   雷 → 连锁（对周围敌人溅射）   毒 → 中毒（持续掉血，时长更久）
        /// 等级越高，伤害/减速幅度越强。
        /// </summary>
        public void ApplyElement(Element element, int level)
        {
            if (Dead || level <= 0) return;
            switch (element)
            {
                case Element.Fire:
                    burnTimer = BalanceConfig.ElementBurnTime;
                    burnDps = 1f + level * BalanceConfig.ElementFireDpsPerLevel;
                    break;
                case Element.Frost:
                    slowTimer = BalanceConfig.ElementSlowTime;
                    slowFactor = Mathf.Clamp(1f - level * BalanceConfig.ElementSlowPerLevel, 0.35f, 1f);
                    break;
                case Element.Poison:
                    poisonTimer = BalanceConfig.ElementPoisonTime;
                    poisonDps = 0.5f + level * BalanceConfig.ElementPoisonDpsPerLevel;
                    break;
                case Element.Lightning:
                    // 连锁：对半径内其余敌机各造成一次溅射伤害（不含自身）
                    ChainLightning(transform.position, Mathf.Max(1, level));
                    break;
            }
        }

        /// <summary>雷元素连锁：对 2.2 单位内所有其它存活敌机造成溅射伤害。</summary>
        private void ChainLightning(Vector3 origin, int damage)
        {
            var enemies = GameRoot.I.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyShip other = enemies[i];
                if (other == null || other == this || other.Dead) continue;
                if (Vector2.Distance(other.transform.position, origin) <= BalanceConfig.ElementChainRadius)
                {
                    other.TakeDamage(damage);
                    GameRoot.I.FxBurst(other.transform.position, new Color(1f, 0.9f, 0.35f), 3, 2f, 0.10f, "spark");
                }
            }
        }

        /// <summary>野猪序列帧：跑步循环，受击闪白时切受伤帧。</summary>
        private void AnimateBoar()
        {
            if (Kind != EnemyKind.Boar || sr == null || boarFrames == null || boarFrames[0] == null) return;

            if (flash > 0f && boarHurt != null)
            {
                sr.sprite = boarHurt;
                return;
            }

            boarFrameTimer += Time.deltaTime;
            if (boarFrameTimer >= 0.12f)
            {
                boarFrameTimer = 0f;
                boarFrameIndex = (boarFrameIndex + 1) % boarFrames.Length;
                sr.sprite = boarFrames[boarFrameIndex];
                // 根据冲锋方向翻转，让野猪始终「面朝前进方向」（翻转 Visual 子物体精灵）
                sr.transform.localScale = new Vector3(baseScale.x * boarDir, baseScale.y, baseScale.z);
            }
        }

        private void FixedUpdate()
        {
            if (!GameRoot.I.IsPlaying || GameRoot.I.CombatFrozen || Dead || rb == null) return;

            Vector2 p = rb.position;
            float vx = 0f;
            float vy = -Speed;

            switch (Kind)
            {
                case EnemyKind.Boss:
                    if (p.y > stopY) vy = -Speed;
                    else { vy = 0f; vx = Mathf.Sin(age * 0.8f) * 1.6f; }
                    break;

                case EnemyKind.Gunner:
                case EnemyKind.Elite:
                    if (age < 8f)
                    {
                        if (p.y > stopY) vy = -Speed;
                        else vy = 0f;              // 悬停射击 8 秒后离场，避免卡住波次
                    }
                    else vy = -Speed * 1.2f;
                    break;

                case EnemyKind.Weaver:
                    vx = Mathf.Sin(age * 2.2f + baseX) * 1.8f;
                    break;

                case EnemyKind.Boar:
                    // 野猪：先降到作战高度，然后横向冲锋 + 缓慢下压，撞到边界折返
                    if (p.y > stopY) { vy = -Speed; vx = 0f; }
                    else
                    {
                        vy = -Speed * 0.45f;
                        vx = boarDir * Speed * 1.9f;
                        if (p.x > 3.8f) boarDir = -1;
                        else if (p.x < -3.8f) boarDir = 1;
                    }
                    break;

                case EnemyKind.Skull:
                    // 骷髅：绕玩家做圆周运动 + 缓慢下压，形成「环绕骚扰」轨迹
                    {
                        Vector2 c = (Vector2)GameRoot.I.PlayerPos;
                        skullAngle += Time.fixedDeltaTime * 2.2f;
                        float r = 2.2f;
                        Vector2 target = c + new Vector2(Mathf.Cos(skullAngle), Mathf.Sin(skullAngle) * 0.6f) * r;
                        p = Vector2.MoveTowards(p, target, Speed * 1.4f * Time.fixedDeltaTime * (slowTimer > 0f ? slowFactor : 1f));
                        rb.MovePosition(new Vector2(Mathf.Clamp(p.x, -3.8f, 3.8f), Mathf.Clamp(p.y, -5.5f, 5.5f)));
                        return;
                    }

                case EnemyKind.Void:
                    // 次元破坏者：缓慢下移，周期性「瞬移」到玩家附近
                    voidTimer -= Time.fixedDeltaTime;
                    if (voidTimer <= 0f)
                    {
                        voidTimer = 3.2f;
                        Vector2 c = (Vector2)GameRoot.I.PlayerPos;
                        Vector2 tp = c + new Vector2(Random.Range(-2.2f, 2.2f), Random.Range(1.5f, 3.0f));
                        tp.x = Mathf.Clamp(tp.x, -3.6f, 3.6f);
                        tp.y = Mathf.Clamp(tp.y, 0.5f, 5.5f);
                        rb.MovePosition(tp);
                        return;
                    }
                    break;
            }

            Vector2 next = p + new Vector2(vx, vy) * Time.fixedDeltaTime;
            next.x = Mathf.Clamp(next.x, -3.8f, 3.8f);

            // 冰霜减速：移动速度乘 slowFactor（灼烧/中毒不影响移动，只掉血）
            if (slowTimer > 0f)
            {
                next = p + (next - p) * slowFactor;
            }
            rb.MovePosition(next);
        }

        /// <summary>
        /// 第 10 周「点乘判断前后」：只有玩家在机身正前方 90° 锥内才开火。
        /// 玩家绕到敌机上方或侧后方时，炮手会停火——这是能在屏幕上试出来的差别。
        /// </summary>
        private bool PlayerInFront()
        {
            Vector2 toPlayer = (Vector2)(GameRoot.I.PlayerPos - transform.position);
            if (toPlayer.sqrMagnitude < 0.0001f) return true;

            // 敌机美术朝下，所以"正前方"是 -transform.up；归一化后点乘才是余弦值
            Vector2 forward = -transform.up;
            float dot = Vector2.Dot(forward, toPlayer.normalized);

            dotLogTimer -= Time.deltaTime;
            if (dotLogTimer <= 0f)
            {
                dotLogTimer = 1.5f;
                Debug.Log("[点乘] " + Kind + " forward·toPlayer = " + dot.ToString("F2")
                        + (dot >= 0.2f ? " → 玩家在前方，开火" : " → 玩家在侧后方，停火"));
            }
            return dot >= 0.2f;
        }

        private void Shoot()
        {
            Vector3 p = transform.position;
            switch (Kind)
            {
                case EnemyKind.Boss:   BossBarrage(p); break;
                case EnemyKind.Elite:  EliteTriple(p); break;
                case EnemyKind.Void:   VoidHoming(p);  break;
                case EnemyKind.Skull:  SkullFan(p);    break;
                default:
                    if (!PlayerInFront()) return;      // 第 10 周：方位判定
                    Vector2 dir = (Vector2)(GameRoot.I.PlayerPos - p);
                    if (dir.sqrMagnitude < 0.01f) dir = Vector2.down;
                    dir.Normalize();
                    float speed = (BalanceConfig.EnemyBulletSpeedBase + GameRoot.I.WaveIndex * BalanceConfig.EnemyBulletSpeedPerWave) * DifficultyScale();
                    GameRoot.I.SpawnBullet(p, dir * speed, false, 1, "bullet_enemy", 0.18f);
                    break;
            }
            GameRoot.I.Sfx("shoot", 0.3f);
        }

        /// <summary>精英炮舰：朝玩家方向三连发（中 + 左右各偏一点）。</summary>
        private void EliteTriple(Vector3 p)
        {
            Vector2 dir = (Vector2)(GameRoot.I.PlayerPos - p);
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.down;
            dir.Normalize();
            float sp = (BalanceConfig.EliteBulletSpeed + GameRoot.I.WaveIndex * 0.12f) * DifficultyScale();
            GameRoot.I.SpawnBullet(p, dir * sp, false, 1, "bullet_elite", 0.20f);
            GameRoot.I.SpawnBullet(p, Rotate(dir, 18f) * sp, false, 1, "bullet_elite", 0.20f);
            GameRoot.I.SpawnBullet(p, Rotate(dir, -18f) * sp, false, 1, "bullet_elite", 0.20f);
        }

        /// <summary>骷髅兵：扇形 5 发（朝玩家方向，无追踪）。</summary>
        private void SkullFan(Vector3 p)
        {
            Vector2 dir = (Vector2)(GameRoot.I.PlayerPos - p);
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.down;
            dir.Normalize();
            float sp = (BalanceConfig.EnemyBulletSpeedBase + GameRoot.I.WaveIndex * 0.12f) * DifficultyScale();
            for (int i = -2; i <= 2; i++)
                GameRoot.I.SpawnBullet(p, Rotate(dir, i * 14f) * sp, false, 1, "bullet_enemy", 0.18f);
        }

        /// <summary>次元破坏者：发射追踪弹（Homing，甩尾追击玩家）。</summary>
        private void VoidHoming(Vector3 p)
        {
            Vector2 dir = (Vector2)(GameRoot.I.PlayerPos - p);
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.down;
            dir.Normalize();
            GameRoot.I.SpawnBullet(p, dir * (BalanceConfig.HomingBulletSpeed * DifficultyScale()), false, 1, "bullet_homing", 0.20f, 0, BalanceConfig.HomingTurnRate);
        }

        /// <summary>
        /// BOSS 三阶段弹幕（考查方案 §一 题目 6 核心系统里的「弹幕」）：
        ///   阶段 1（血量 >66%）：扇形压过来；
        ///   阶段 2（33%–66%）：环形 / 扇形交替，半血触发时空切换（联动 Phase 2）；
        ///   阶段 3（<33%）：追踪弹 + 扩散弹混合，弹型最凶。
        /// </summary>
        private void BossBarrage(Vector3 p)
        {
            volley++;
            float speed = (BalanceConfig.BossBulletSpeedBase + GameRoot.I.WaveIndex * BalanceConfig.BossBulletSpeedPerWave) * DifficultyScale();

            if (phase <= 1)
            {
                Fan(p, speed, 7, 0.22f);
                if (shotLogs < 3) { shotLogs++; Debug.Log("[弹幕] BOSS 一阶段 · 扇形 7 发"); }
            }
            else if (phase == 2)
            {
                if (volley % 2 == 0)
                {
                    Ring(p, speed * 0.80f, 12);
                    if (shotLogs < 6) { shotLogs++; Debug.Log("[弹幕] BOSS 二阶段 · 环形 12 发"); }
                }
                else
                {
                    Fan(p, speed * 1.05f, 9, 0.20f);
                    if (shotLogs < 6) { shotLogs++; Debug.Log("[弹幕] BOSS 二阶段 · 扇形 9 发"); }
                }
            }
            else
            {
                // 三阶段：追踪弹 + 扩散弹混合
                Vector2 dir = (Vector2)(GameRoot.I.PlayerPos - p);
                if (dir.sqrMagnitude < 0.01f) dir = Vector2.down;
                dir.Normalize();
                GameRoot.I.SpawnBullet(p, dir * (BalanceConfig.HomingBulletSpeed * DifficultyScale()), false, 1, "bullet_homing", 0.20f, 0, BalanceConfig.HomingTurnRate * 1.2f);
                Spread(p, speed * 0.9f, 10, 0.30f);
                if (shotLogs < 9) { shotLogs++; Debug.Log("[弹幕] BOSS 三阶段 · 追踪弹 + 扩散弹 10 发"); }
            }
        }

        /// <summary>扇形弹幕：以正下方为中心左右均分。</summary>
        private void Fan(Vector3 p, float speed, int count, float angleStep)
        {
            float half = (count - 1) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                float a = (i - half) * angleStep;
                var v = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * speed;
                GameRoot.I.SpawnBullet(p + Vector3.down * 0.6f, v, false, 1, "bullet_boss", 0.24f);
            }
        }

        /// <summary>环形弹幕：360 度均分，加 age 让每一轮的角度错开，避免完全重叠。</summary>
        private void Ring(Vector3 p, float speed, int count)
        {
            float offset = age * 0.7f;
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count + offset;
                var v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed;
                GameRoot.I.SpawnBullet(p, v, false, 1, "bullet_boss", 0.24f);
            }
        }

        /// <summary>扩散弹：宽扇形 + 随机抖动角，弹道更乱更难躲。</summary>
        private void Spread(Vector3 p, float speed, int count, float spread)
        {
            float half = (count - 1) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                float a = (i - half) * spread + Random.Range(-0.06f, 0.06f);
                var v = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * speed;
                GameRoot.I.SpawnBullet(p + Vector3.down * 0.6f, v, false, 1, "bullet_boss", 0.24f);
            }
        }

        /// <summary>把方向向量旋转 deg 度（追踪/三连发/扇形共用）。</summary>
        private static Vector2 Rotate(Vector2 v, float deg)
        {
            float rad = deg * Mathf.Deg2Rad;
            float s = Mathf.Sin(rad), c = Mathf.Cos(rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        /// <summary>Phase 7：弹速难度缩放（难度越高敌弹越快，1.0 关=1.0x，1.9 关≈1.25x）。</summary>
        private float DifficultyScale()
        {
            return Mathf.Lerp(1f, 1.25f, (difficulty - 1f) / 1.5f);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (Dead || !GameRoot.I.IsPlaying) return;
            var player = other.GetComponent<PlayerShip>();
            if (player == null) return;
            player.TakeDamage(1);      // 撞机：双方都受伤
            TakeDamage(3);
        }

        /// <summary>覆盖基类：敌机受击要闪白 + 出声，然后交回基类扣血；BOSS 检测阶段切换。</summary>
        public override void TakeDamage(int damage)
        {
            if (Dead) return;
            flash = 0.08f;
            GameRoot.I.Sfx("hit", 0.3f);
            base.TakeDamage(damage);
            if (Kind == EnemyKind.Boss && !Dead) CheckBossPhase();
        }

        /// <summary>按血量比例推进 BOSS 阶段，并在换阶段时通知主控（半血触发 3D）。</summary>
        private void CheckBossPhase()
        {
            float ratio = (float)HP / Mathf.Max(1, MaxHP);
            int next = ratio > 0.66f ? 1 : ratio > 0.33f ? 2 : 3;
            if (next == phase) return;
            phase = next;

            if (phase == 2)
            {
                Debug.Log("[弹幕] BOSS 血量过半 → 二阶段，触发时空异变");
                GameRoot.I.OnBossPhase2();
            }
            else if (phase == 3)
            {
                Debug.Log("[弹幕] BOSS 血量见底 → 三阶段，追踪弹 + 扩散弹");
                GameRoot.I.OnBossPhase3();
            }
        }

        /// <summary>基类回调：敌机特有的死法——计分、爆炸、掉碎片、销毁。</summary>
        protected override void OnDeath()
        {
            GameRoot.I.OnEnemyKilled(this);
            Color c = Kind == EnemyKind.Boss ? new Color(1f, 0.75f, 0.25f)
                    : Kind == EnemyKind.Void ? new Color(0.75f, 0.55f, 1f)
                    : Kind == EnemyKind.Elite ? new Color(1f, 0.85f, 0.35f)
                    : new Color(1f, 0.42f, 0.38f);
            GameRoot.I.FxBurst(transform.position, c, Kind == EnemyKind.Boss ? 40 : 12,
                Kind == EnemyKind.Boss ? 4.5f : 2.6f, 0.14f);
            GameRoot.I.SpawnDebris(transform.position, c, Kind == EnemyKind.Boss ? 8 : 4);
            GameRoot.I.Sfx("explosion", Kind == EnemyKind.Boss ? 1f : 0.55f);

            // Phase 6：死亡特效分层——BOSS 重震 + 烟雾，精英/虚空轻震，杂兵只放粒子不震屏
            if (Kind == EnemyKind.Boss)
            {
                // Phase 11：接入 WarFX nuke 核爆火焰贴图做大爆炸，橙红火球 + 灰黑烟雾分层
                GameRoot.I.FxBurst(transform.position, new Color(1f, 0.55f, 0.15f), 40, 6f, 0.5f, "nuke");
                GameRoot.I.FxBurst(transform.position, new Color(0.55f, 0.55f, 0.65f), 14, 2f, 0.30f, "smoke");
                GameRoot.I.Shake(0.6f);
            }
            else if (Kind == EnemyKind.Elite || Kind == EnemyKind.Void)
            {
                GameRoot.I.Shake(0.15f);
            }

            GameRoot.I.ReleaseEnemy(this);   // Phase 7：敌人还池而非 Destroy
        }
    }
}
