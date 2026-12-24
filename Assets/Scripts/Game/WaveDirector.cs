using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 波次导演（Phase 1 从 GameRoot 拆出）：负责波次推进、敌人生成、BOSS 延迟出场。
    /// 承载第 11 周两个教学落点：
    ///   - 协程（Flow）：波次清场后用 yield 跨帧等待；
    ///   - Invoke（BOSS 延迟 2 秒出场，由主控代为 Invoke）。
    ///
    /// Phase 7 多关卡编排：本类不再遍历全局 GameConfig.Waves，而是遍历「当前关卡」的波次列表
    /// （GameConfig.WavesForLevel），并负责「强制 3D 波」与「按关卡提前解锁敌人」。
    /// 本类不是 MonoBehaviour，协程体写在这里，但由主控（GameRoot）启动。
    /// </summary>
    public class WaveDirector
    {
        private readonly GameRoot root;
        private int spawnLeft;
        private float spawnTimer;
        private WaveConfig cfg;
        private bool pendingBoss;
        private List<WaveConfig> levelWaves;   // Phase 7：当前关卡的波次列表

        public WaveDirector(GameRoot root) { this.root = root; }

        /// <summary>每局开始 / 清场时重置，取消未出场的 BOSS 与剩余生成数。</summary>
        public void Reset() { pendingBoss = false; spawnLeft = 0; cfg = null; levelWaves = null; }

        /// <summary>本局波次总数（供 HUD 显示「第 N / M 波」）。</summary>
        public int WaveCount { get { return levelWaves != null ? levelWaves.Count : GameConfig.Waves.Count; } }

        /// <summary>波次推进协程体：由 GameRoot.StartCoroutine 启动。</summary>
        public IEnumerator Flow()
        {
            CourseEvidence.CoroutineStarts++;
            Debug.Log("[协程] 波次流程启动 · 帧 " + Time.frameCount);

            // Phase 7：按当前关卡生成波次列表
            levelWaves = GameConfig.WavesForLevel(GameConfig.GetLevel(GameConfig.CurrentLevel));

            for (int n = 1; n <= levelWaves.Count; n++)
            {
                while (root.State != GameState.Playing) yield return null;

                Start(n);
                while (!Cleared()) yield return null;

                if (root.State != GameState.Playing && root.State != GameState.Paused) yield break;
                Debug.Log("[协程] 第 " + n + " 波清场 · 帧 " + Time.frameCount + " → 即将 yield 等待 1.4 秒");
                yield return new WaitForSeconds(1.4f);
                Debug.Log("[协程] 等待结束 · 帧 " + Time.frameCount + "（与上一行对比可见跨帧/跨秒）");
            }

            if (root.State == GameState.Playing) root.EndGame(true);
        }

        /// <summary>开启第 n 波：普通波设生成数，BOSS 波走延迟出场，强制 3D 波切时空。</summary>
        public void Start(int n)
        {
            root.Wave = n;
            cfg = levelWaves[Mathf.Clamp(n - 1, 0, levelWaves.Count - 1)];
            spawnLeft = cfg.IsBoss ? 0 : cfg.Count;
            spawnTimer = 0.4f;
            root.Hud.SetBoss(1f, false);
            root.Hud.SetStats(root.Score, root.Lives, n, root.Combo, root.Energy01);

            // Phase 7：关卡内「强制 3D 波」——到点主动切 3D（配合 BOSS 半血被动切，让时空切换不止一次）
            LevelConfig lv = GameConfig.GetLevel(GameConfig.CurrentLevel);
            if (lv != null && lv.Force3DWave == n)
            {
                root.OnLevelForce3D(n);
            }

            if (cfg.IsBoss)
            {
                // 第 11 周 Invoke：延迟 2 秒再生成 BOSS，期间屏幕上先给警告
                pendingBoss = true;
                root.Hud.ShowBanner("警告：最终 BOSS 进入战场（Invoke 延迟 2 秒）", 2.2f);
                root.Sfx("graze", 0.6f);
                root.ScheduleBossSpawn();
                Debug.Log("[Invoke] 已安排 2 秒后生成 BOSS · 帧 " + Time.frameCount);
            }
        }

        /// <summary>每帧推进普通波的生成计时（原 GameRoot.UpdatePlaying 里的 spawn 逻辑）。</summary>
        public void TickSpawning(float dt)
        {
            if (spawnLeft > 0)
            {
                spawnTimer -= dt;
                if (spawnTimer <= 0f)
                {
                    SpawnEnemy();
                    spawnLeft--;
                    spawnTimer = cfg.SpawnInterval;
                }
            }
        }

        /// <summary>Invoke 到点后的回调入口（由 GameRoot 转发）。</summary>
        public void SpawnBossNow()
        {
            pendingBoss = false;
            Debug.Log("[Invoke] 2 秒到，BOSS 出场 · 帧 " + Time.frameCount);
            SpawnEnemy();
            root.Sfx("power", 0.7f);
        }

        private void SpawnEnemy()
        {
            EnemyKind kind = cfg.IsBoss ? EnemyKind.Boss : RollKind();
            float x = cfg.IsBoss ? 0f : Random.Range(-3.1f, 3.1f);
            root.Enemies.Add(EnemyShip.Spawn(kind, cfg, x, root.World));
        }

        /// <summary>
        /// 按「关卡 + 波次」逐步解锁敌人类型（Phase 7 重写）：
        ///   进度 progress = 波次 + (关卡-1)×2，即高难度关卡从第 1 波就提前解锁强敌。
        ///   进度 1–2：小飞机 + 蛇形机（基础）
        ///   进度 3+：加入炮手、野猪冲锋兵
        ///   进度 4+：加入骷髅环绕兵
        ///   进度 5+：加入精英炮舰
        ///   进度 6+：加入次元破坏者（追踪弹）
        /// 阈值递增 + 同一随机数，等价于累积分布的分段抽取。
        /// </summary>
        private EnemyKind RollKind()
        {
            int progress = root.Wave + (GameConfig.CurrentLevel - 1) * 2;
            float r = Random.value;

            if (progress >= 6 && r < 0.15f) return EnemyKind.Void;
            if (progress >= 5 && r < 0.32f) return EnemyKind.Elite;
            if (progress >= 4 && r < 0.50f) return EnemyKind.Skull;
            if (progress >= 3 && r < 0.68f) return EnemyKind.Boar;
            if (progress >= 3 && r < 0.82f) return EnemyKind.Gunner;
            if (r < 0.92f) return EnemyKind.Weaver;
            return EnemyKind.Small;
        }

        /// <summary>本波是否已清场：没有待生成的、没有挂起的 BOSS、没有存活的敌机。</summary>
        public bool Cleared()
        {
            if (pendingBoss) return false;
            if (spawnLeft > 0) return false;
            for (int i = 0; i < root.Enemies.Count; i++)
                if (root.Enemies[i] != null && !root.Enemies[i].Dead) return false;
            return true;
        }
    }
}
