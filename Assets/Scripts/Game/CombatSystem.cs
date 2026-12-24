using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 战斗系统（Phase 1 从 GameRoot 拆出）：承载「擦弹蓄能 + 破阵爆发」机制。
    /// 拆成独立类后，Phase 3 技能系统可以直接在它上面加「经验球 / 升级三选一」，
    /// 而不必再动主控。能量、擦弹计数、破阵计数这些机制状态全部归本类所有，
    /// 主控只通过只读属性读取，职责边界清晰。
    /// </summary>
    public class CombatSystem
    {
        private readonly GameRoot root;
        private int energy;
        private int grazeCount;
        private int burstCount;
        private float grazeSfxCooldown;

        /// <summary>Phase 5：破阵伤害加成（天赋树「破阵强化」），开局由 GameRoot 注入。</summary>
        public int BurstDamageBonus;

        public CombatSystem(GameRoot root) { this.root = root; }

        public int Energy { get { return energy; } }
        public int GrazeCount { get { return grazeCount; } }
        public int BurstCount { get { return burstCount; } }
        public float Energy01 { get { return (float)energy / BalanceConfig.EnergyMax; } }
        public bool Ready { get { return energy >= BalanceConfig.EnergyMax; } }

        /// <summary>每局开始：能量清零，计数器归零。</summary>
        public void Reset()
        {
            energy = 0;
            grazeCount = 0;
            burstCount = 0;
            grazeSfxCooldown = 0f;
        }

        /// <summary>机制一：敌弹擦身而过（未命中）时蓄能。每帧遍历敌方子弹。</summary>
        public void UpdateGraze()
        {
            PlayerShip player = root.Player;
            if (player == null) return;
            Vector3 pp = player.transform.position;

            var bullets = root.EnemyBullets;
            for (int i = 0; i < bullets.Count; i++)
            {
                Bullet b = bullets[i];
                if (b == null || b.Grazed || !b.gameObject.activeSelf) continue;

                float d = Vector2.Distance(
                    new Vector2(b.transform.position.x, b.transform.position.y),
                    new Vector2(pp.x, pp.y));
                if (d < BalanceConfig.GrazeRadius && d > BalanceConfig.GrazeInnerRadius)
                {
                    b.Grazed = true;
                    // Phase 3：擦弹能量获取受「蓄能增幅」技能倍率影响（局内成长接入机制）
                    int gain = Mathf.RoundToInt(BalanceConfig.GrazeEnergy * root.Stats.EnergyGainMult);
                    energy = Mathf.Min(BalanceConfig.EnergyMax, energy + gain);
                    root.AddScore(BalanceConfig.GrazeScore);
                    grazeCount++;
                    if (grazeCount == 1)
                        root.Hud.ShowBanner("擦弹成功 · 能量 +" + gain, 1.4f);
                    if (grazeSfxCooldown <= 0f)
                    {
                        root.Sfx("graze", 0.3f);
                        grazeSfxCooldown = 0.06f;
                    }
                    root.FxBurst(b.transform.position, new Color(0.4f, 0.9f, 1f), 2, 1.2f, 0.07f, "spark");
                }
            }
            if (grazeSfxCooldown > 0f) grazeSfxCooldown -= Time.deltaTime;
        }

        /// <summary>机制二：满能量释放「破阵」——清屏 + 全场重伤 + 短暂无敌。</summary>
        public void TryBurst()
        {
            if (!root.IsPlaying || !Ready || root.Player == null) return;
            energy = 0;
            burstCount++;
            root.Hud.SetStats(root.Score, root.Lives, root.Wave, root.Combo, 0f);
            root.Player.Invulnerable = Mathf.Max(root.Player.Invulnerable, BalanceConfig.BurstInvuln);
            int burstDmg = BalanceConfig.BurstDamage + BurstDamageBonus;   // Phase 5：破阵强化天赋加成
            root.Hud.Flash();
            root.Hud.ShowBanner("破阵爆发！清屏 + 全场敌机 -" + burstDmg
                + " HP + " + BalanceConfig.BurstInvuln + " 秒无敌", 1.8f);
            root.Sfx("power", 0.9f);

            Bullet[] bullets = root.World.GetComponentsInChildren<Bullet>();
            foreach (var b in bullets)
            {
                if (b == null || b.FromPlayer || !b.gameObject.activeSelf) continue;
                root.AddScore(BalanceConfig.BurstBulletScore);
                root.FxBurst(b.transform.position, new Color(1f, 0.8f, 0.3f), 2, 1.5f, 0.08f, "spark");
                b.Kill();
            }
            root.EnemyBullets.Clear();

            // 快照遍历：TakeDamage 可能触发死亡销毁，不能在遍历中修改列表
            foreach (var e in root.Enemies.ToArray())
                if (e != null && !e.Dead) e.TakeDamage(burstDmg);

            root.FxBurst(root.Player.transform.position, new Color(0.4f, 0.95f, 1f), 30, 5f, 0.16f);
            root.Shake(0.45f);   // Phase 6：破阵爆发震屏
        }
    }
}
