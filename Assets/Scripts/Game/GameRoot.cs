using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PlaneWar
{
    public enum GameState { Menu, Playing, Paused, LevelUp, Over, Victory }

    /// <summary>
    /// 游戏主控（Facade / Controller）：状态机 + 主循环 + 对外 API + 事件分发。
    ///
    /// Phase 1 重构后，本类从 780 行的「上帝对象」瘦身为协调者：
    ///   世界构建   → WorldBuilder
    ///   波次推进   → WaveDirector（协程 + Invoke）
    ///   碎片物理   → DebrisSystem（L09 受力）
    ///   擦弹/破阵  → CombatSystem
    /// 主控只负责把这些系统「组装 + 串起来」，并对外提供统一入口。
    ///
    /// 仍保留的教学落点：
    ///   L07 执行顺序：类上标 [DefaultExecutionOrder(-100)]，保证比其它脚本先初始化；
    ///   L05 委托事件：ScoreChanged 是 event，外部只能 += 订阅、不能触发；
    ///   L10 射线/点选：鼠标点敌机走 Physics2D.Raycast；
    ///   L11 协程/Invoke：由 WaveDirector 承载，本类负责启动宿主。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameRoot : MonoBehaviour
    {
        public static GameRoot I;

        /// <summary>L05：委托类型声明。</summary>
        public delegate void ScoreHandler(int score, int combo);

        /// <summary>L05：事件——只能在这里触发，外部类只能 += / -= 订阅，这是 event 与裸委托的关键差别。</summary>
        public event ScoreHandler ScoreChanged;

        public Transform World { get; private set; }
        public Fx Effects { get; private set; }
        public BulletPool Pool { get { return pool; } }
        public bool IsPlaying { get { return state == GameState.Playing; } }

        /// <summary>大改版：时空切换过渡期间战斗冻结（撕裂定格时主角与敌人不动），3D 态照常战斗。</summary>
        public bool CombatFrozen { get { return shift != null && shift.InTransition; } }

        public int WaveIndex { get { return wave; } }
        public Vector3 PlayerPos
        {
            get { return player != null ? player.transform.position : new Vector3(0f, -4f, 0f); }
        }

        // ---- 供拆出的子系统访问（同一程序集 internal）----
        internal GameState State { get { return state; } }
        internal HUD Hud { get { return hud; } }
        internal List<EnemyShip> Enemies { get { return enemies; } }
        internal List<Bullet> EnemyBullets { get { return enemyBullets; } }
        internal PlayerShip Player { get { return player; } }
        internal int Wave { get { return wave; } set { wave = value; } }
        internal int WaveTotal { get { return waves != null ? waves.WaveCount : GameConfig.Waves.Count; } }
        internal int Score { get { return score; } }
        internal int Lives { get { return lives; } }
        internal int Combo { get { return combo; } }
        internal float Energy01 { get { return combat != null ? combat.Energy01 : 0f; } }
        internal PlayerStats Stats { get { return skills != null ? skills.Stats : null; } }
        internal MetaProgress Meta { get { return meta; } }

        // ---- 子系统实例 ----
        private WorldBuilder worldBuilder;
        private WaveDirector waves;
        private DebrisSystem debris;
        private CombatSystem combat;
        private SpaceShiftManager shift;
        private SkillSystem skills;
        private MetaProgress meta;
        private bool trialNext;                // 下一局是否进入「超前模式」（全天赋体验，仅一局）
        private bool inTalent;                 // 天赋树面板是否打开（防 Enter 误触开局）
        private readonly List<SkillDef> pendingChoices = new List<SkillDef>();

        // ---- 状态 ----
        private GameState state = GameState.Menu;
        private HUD hud;
        private Camera cameraMain;
        private AudioSource sfxSrc;
        private AudioSource bgmSrc;
        private AudioDirector audio;      // Phase 6：BGM 状态机 + 淡入淡出
        private ScreenShake shake;        // Phase 6：屏幕震动
        private PlayerShip player;

        private readonly List<EnemyShip> enemies = new List<EnemyShip>();
        private readonly List<Bullet> enemyBullets = new List<Bullet>();

        private int score;
        private int lives;
        private int combo;
        private int wave;
        private float comboTimer;
        private bool muted;
        private int scoreEventLogs;
        private BulletPool pool;

        // Phase 7：敌人对象池（复用敌机 GameObject，减少高频 Instantiate/Destroy 的 GC 压力）
        private readonly Stack<EnemyShip> enemyPool = new Stack<EnemyShip>();
        private const int MaxEnemyPool = 64;

        // 大改版新增：无人机僚机列表（天赋解锁，开局生成，清场销毁）
        private readonly List<DroneShip> drones = new List<DroneShip>();
        private int maxLives;   // 本局生命上限（BalanceConfig.MaxLives + 天赋生命上限加成）
        private int riftKills;  // 3D 态累计击杀（攒满掉落「时空结晶」稀有奖励）

        private Coroutine waveFlow;
        private static GameObject bulletPrefab;

        private void Awake()
        {
            I = this;
            Debug.Log("[生命周期] GameRoot.Awake · 执行顺序 -100（比默认脚本先跑）");
            Application.targetFrameRate = 60;

            // 对象池的「仓库」挂在 GameRoot 下，而不是挂在 World 下：
            // World 每局重建一次，仓库要跨局存活，否则重开一局池就空了。
            var poolGo = new GameObject("BulletPool");
            poolGo.transform.SetParent(transform, false);
            pool = new BulletPool(poolGo.transform);

            worldBuilder = new WorldBuilder();
            waves = new WaveDirector(this);
            debris = new DebrisSystem(this);
            combat = new CombatSystem(this);
            skills = new SkillSystem(this);
            meta = new MetaProgress();

            // 演示/调试辅助：带 -resetTalent 参数启动时，把天赋树「已点亮」清零（一次性写入存档）
            if (HasCommandLineArg("-resetTalent"))
            {
                meta.ResetTalents();
                Debug.Log("[天赋树] 命令行 -resetTalent：已点亮已清零");
            }

            // Phase 7：读入已通关的最高关卡，用于解锁后续关卡
            GameConfig.MaxClearedLevel = SaveData.MaxCleared;
            if (GameConfig.CurrentLevel <= 0) GameConfig.CurrentLevel = 1;

            SetupCamera();
            SetupAudio();
            Effects = gameObject.AddComponent<Fx>();
            hud = gameObject.AddComponent<HUD>();
            hud.Build();
            hud.BindScoreEvent(this);   // HUD 订阅事件（L05 委托事件）
            BuildWorld();

            // Phase 6：屏幕震动 + BGM 控制器
            shake = gameObject.AddComponent<ScreenShake>();
            shake.Init(cameraMain);
            audio = gameObject.AddComponent<AudioDirector>();
            audio.Init(bgmSrc, muted);

            shift = gameObject.AddComponent<SpaceShiftManager>();
            shift.Init(this, cameraMain, worldBuilder.StarLayer);

            ShowMenu();
        }

        // ---------- 基础设施 ----------

        private void SetupCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(0f, 0f, -10f);
                cam = go.AddComponent<Camera>();
                if (UnityEngine.Object.FindObjectOfType<AudioListener>() == null)
                    go.AddComponent<AudioListener>();
            }
            else
            {
                cam.transform.position = new Vector3(0f, 0f, -10f);
            }

            cam.orthographic = true;
            cam.orthographicSize = 6f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.03f, 0.08f, 1f);
            cameraMain = cam;
        }

        private void SetupAudio()
        {
            sfxSrc = gameObject.AddComponent<AudioSource>();
            sfxSrc.playOnAwake = false;
            sfxSrc.volume = 0.7f;

            bgmSrc = gameObject.AddComponent<AudioSource>();
            bgmSrc.playOnAwake = false;
            bgmSrc.loop = true;
            bgmSrc.volume = 0.30f;
            // BGM 的 clip 与淡入淡出交给 AudioDirector 接管（Phase 6）

            muted = SaveData.Mute != 0;
            ApplyMute();
        }

        private void ApplyMute()
        {
            if (sfxSrc != null) sfxSrc.mute = muted;
            if (bgmSrc != null) bgmSrc.mute = muted;
            if (audio != null) audio.SetMute(muted);
        }

        private void BuildWorld()
        {
            if (World != null)
            {
                // 旧 World 里还活着的子弹先收回池，否则会随 World 一起被销毁，池里留下空引用
                Bullet[] old = World.GetComponentsInChildren<Bullet>();
                foreach (var b in old) if (b != null && pool != null) pool.Release(b);
                Destroy(World.gameObject);
            }

            var go = new GameObject("World");
            go.transform.SetParent(transform, false);
            World = go.transform;

            worldBuilder.Fill(World);   // 星空背景交给 WorldBuilder
            debris.Reset();
            Effects.SetWorld(World);

            // World 每局重建后星空层是新的，重新绑定并同步 2D/3D 可见性
            if (shift != null) shift.BindStarLayer(worldBuilder.StarLayer);
        }

        private void ClearActors()
        {
            CancelInvoke();            // 取消挂起的 Invoke（例如 BOSS 延迟出场）
            StopWaveLoop();
            waves.Reset();

            foreach (var e in enemies) if (e != null) ReleaseEnemy(e);   // Phase 7：敌人还池而非销毁
            enemies.Clear();
            enemyBullets.Clear();

            if (World != null)
            {
                // 子弹不销毁，全部还回对象池：重开一局时池里已有存货，前几十发零开销
                Bullet[] bullets = World.GetComponentsInChildren<Bullet>();
                foreach (var b in bullets) if (b != null && pool != null) pool.Release(b);

                Pickup[] pickups = World.GetComponentsInChildren<Pickup>();
                foreach (var p in pickups) if (p != null) Destroy(p.gameObject);
            }

            if (player != null) Destroy(player.gameObject);
            player = null;

            foreach (var d in drones) if (d != null) Destroy(d.gameObject);
            drones.Clear();
        }

        // ---------- 状态切换 ----------

        private void ShowMenu()
        {
            inTalent = false;
            if (meta != null) meta.TrialAllTalent = false;   // 超前模式仅限一局：回菜单即失效
            trialNext = false;
            SetState(GameState.Menu);
            if (shift != null) shift.ResetTo2D();   // 回菜单强制复位 2D，背景干净
            ClearActors();
            hud.ShowMenu();
            if (audio != null) audio.Play(BgmTrack.Menu);
        }

        public void BackToMenu() { ShowMenu(); }

        public void Resume()
        {
            if (state != GameState.Paused) return;
            SetState(GameState.Playing);
            hud.ShowPause(false);
        }

        /// <summary>
        /// 状态机唯一入口：任何切换都同时刷新屏幕右下角的「状态：xxx」，
        /// 对应考查方案 9.2「有无开始界面与状态显示」这一可观察项。
        /// </summary>
        private void SetState(GameState next)
        {
            state = next;
            if (hud == null) return;
            switch (next)
            {
                case GameState.Menu: hud.SetState("主菜单"); break;
                case GameState.Playing: hud.SetState("进行中"); break;
                case GameState.Paused: hud.SetState("已暂停"); break;
                case GameState.LevelUp: hud.SetState("升级 · 选择强化"); break;
                case GameState.Over: hud.SetState("结算 · 失败"); break;
                case GameState.Victory: hud.SetState("结算 · 通关"); break;
            }
        }

        /// <summary>开始新一局：清场、重建世界、重置状态并进入进行中。</summary>
        public void StartGame()
        {
            ClearActors();
            BuildWorld();
            GameConfig.Load();          // 每次开局重读配置表，改表不用重新编译
            BalanceConfig.Load();       // 平衡数值同样每次开局重读

            // 超前模式：把「本局全天赋」标记交给 meta（只影响本局属性汇总，不写存档）；
            // 随即消费掉标记 → 下一局自动恢复正常。
            if (meta != null) meta.TrialAllTalent = trialNext;
            trialNext = false;

            score = 0;
            lives = BalanceConfig.StartLives + meta.ExtraLives;   // Phase 5：生命强化天赋
            maxLives = BalanceConfig.MaxLives + meta.MaxLivesBonus;   // 大改版：生命上限天赋
            combo = 0;
            comboTimer = 0f;
            wave = 0;
            scoreEventLogs = 0;
            riftKills = 0;   // 大改版：裂隙击杀计数归零
            combat.Reset();             // 擦弹/破阵状态交给 CombatSystem
            combat.BurstDamageBonus = meta.BurstBonus;          // Phase 5：破阵强化天赋
            if (shift != null) shift.FreezeBonus = meta.FreezeBonus;   // Phase 5：时间掌控天赋
            skills.Reset();             // Phase 3：局内成长等级/经验/属性归零
            ApplyTalents();             // Phase 5：天赋加成叠加到本局属性（先 Reset 再叠局外）

            var go = new GameObject("Player");
            go.transform.SetParent(World, false);
            go.transform.position = new Vector3(0f, -4.2f, 0f);
            DepthVisual.Ensure(go, "player", 1.15f, 10);
            var playerUpdater = go.AddComponent<DepthVisualUpdater>();
            playerUpdater.YFollow = true;   // 玩家：3D 态渲染 y 跟随逻辑 y（上下移动）
            player = go.AddComponent<PlayerShip>();
            player.Init();
            if (meta.StartShield > 0f) player.ShieldTime = meta.StartShield + meta.ShieldBonus;   // Phase 5：护盾初启天赋

            SpawnDrones();   // 大改版：按天赋解锁数量生成无人机僚机

            SetState(GameState.Playing);
            hud.ShowPlaying();
            hud.SetStats(score, lives, 1, combo, 0f);
            hud.SetXp(skills.Level, skills.Xp, skills.XpNext);
            hud.SetBoss(1f, false);
            LevelConfig lv = GameConfig.GetLevel(GameConfig.CurrentLevel);
            if (lv != null)
            {
                string levelMsg = "第 " + lv.Id + " 关 · " + lv.Name
                    + "　（难度 " + lv.Difficulty.ToString("0.00") + "）";
                if (meta != null && meta.TrialAllTalent)
                    levelMsg = "【超前模式】全天赋已生效（仅本局）　" + levelMsg;
                hud.ShowBanner(levelMsg, meta != null && meta.TrialAllTalent ? 3.2f : 2.6f);
            }
            StartWaveLoop();            // 第 11 周：波次推进交给协程（WaveDirector）
            if (audio != null) audio.Play(BgmTrack.Battle);
        }

        /// <summary>Phase 7：选择关卡并开局（主菜单选关按钮 / 键盘 1/2/3 调用）。</summary>
        public void StartLevel(int level)
        {
            if (state != GameState.Menu && state != GameState.Over && state != GameState.Victory) return;
            LevelConfig lv = GameConfig.GetLevel(level);
            if (lv == null) return;
            if (!lv.IsUnlocked(GameConfig.MaxClearedLevel))
            {
                hud.ShowBanner("关卡未解锁：需先通关第 " + lv.UnlockReq + " 关", 1.8f);
                return;
            }
            GameConfig.CurrentLevel = level;
            StartGame();
        }

        /// <summary>
        /// 超前模式：以「全部天赋树加成」体验当前关（不写存档、不消耗星尘，仅本局有效）。
        /// 主菜单「超前模式」按钮调用；本局结束/回菜单后自动恢复正常。
        /// </summary>
        public void StartTrialRun()
        {
            if (inTalent) return;
            if (state != GameState.Menu && state != GameState.Over && state != GameState.Victory) return;
            trialNext = true;
            StartGame();
        }

        internal void EndGame(bool win)
        {
            if (state != GameState.Playing) return;
            SetState(win ? GameState.Victory : GameState.Over);
            StopWaveLoop();

            if (SaveData.BestScore < score) SaveData.BestScore = score;
            if (SaveData.BestWave < wave) SaveData.BestWave = wave;

            // Phase 7：通关则解锁下一关（记录已通关的最高关卡号，跨局保留）
            if (win && GameConfig.CurrentLevel > GameConfig.MaxClearedLevel)
            {
                GameConfig.MaxClearedLevel = GameConfig.CurrentLevel;
                SaveData.MaxCleared = GameConfig.MaxClearedLevel;
            }

            // Phase 5：结算星尘 = 得分/100 折算 + 到达波次奖励 + 通关加成（失败也给波次奖励）
            // 大改版：星尘受「星尘共鸣」天赋倍率，通关额外加「通关红利」天赋
            int baseEarned = (score / 100) * BalanceConfig.CurrencyPer100Score
                           + wave * BalanceConfig.CurrencyPerWave
                           + (win ? BalanceConfig.CurrencyWinBonus : 0);
            float gainMult = skills != null ? skills.Stats.StardustGainMult : 1f;
            int earned = Mathf.RoundToInt(baseEarned * gainMult);
            if (win) earned += meta.WinBonus;
            meta.AddStardust(earned);

            Sfx(win ? "victory" : "gameover", 0.9f);   // Phase 6：胜利/失败分轨音效
            if (win) Shake(0.5f);                        // Phase 6：通关震一下
            hud.ShowOver(win, score, wave, combo, SaveData.BestScore, SaveData.BestWave, earned, meta.Stardust);
            if (audio != null) audio.Play(BgmTrack.Menu);   // 结算界面切回舒缓 BGM
            ClearActors();
        }

        // ---------- 波次（第 11 周：协程 + Invoke，逻辑在 WaveDirector） ----------

        private void StartWaveLoop()
        {
            StopWaveLoop();
            waveFlow = StartCoroutine(waves.Flow());
        }

        private void StopWaveLoop()
        {
            if (waveFlow != null)
            {
                StopCoroutine(waveFlow);
                waveFlow = null;
            }
        }

        /// <summary>Invoke 只能回调 MonoBehaviour 自身的方法，这里转发给 WaveDirector。</summary>
        internal void ScheduleBossSpawn() { Invoke("SpawnBossNow", 2.0f); }

        private void SpawnBossNow()
        {
            waves.SpawnBossNow();
            Sfx("boss", 0.9f);                          // Phase 6：BOSS 出场低鸣
            Shake(0.3f);                                // Phase 6：BOSS 登场震屏
            if (audio != null) audio.Play(BgmTrack.Boss);   // Phase 6：切 BOSS 战 BGM
        }

        // ---------- 主循环 ----------

        private void Update()
        {
            HandleGlobalKeys();
            HandleClickRay();       // 第 10/11 周：鼠标点选走射线
            if (state != GameState.Paused) worldBuilder.Animate();
            if (state == GameState.Playing) UpdatePlaying();
        }

        private void HandleGlobalKeys()
        {
            if (Input.GetKeyDown(KeyCode.M))
            {
                muted = !muted;
                SaveData.Mute = muted ? 1 : 0;
                ApplyMute();
            }

            if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape))
            {
                if (state == GameState.Playing) { SetState(GameState.Paused); hud.ShowPause(true); }
                else if (state == GameState.Paused) { SetState(GameState.Playing); hud.ShowPause(false); }
            }

            // 时空切换（Phase 2，大改版：3D 态实时战斗，不冻结）：进行中按 Tab 切换
            if (Input.GetKeyDown(KeyCode.Tab) && state == GameState.Playing && shift != null)
            {
                shift.Toggle();
                bool is3d = shift.Is3D;
                hud.ShowBanner(is3d ? "时空裂隙 → 3D 纵深战场（战斗继续）" : "时空切换 → 2D 弹幕空域", 1.5f);
                // Phase 6：手动切换跟着换 BGM（3D 空灵 / 2D 战斗），BOSS 强制的切换不受影响
                if (audio != null) audio.Play(is3d ? BgmTrack.Space : BgmTrack.Battle);
            }

            // Phase 5：天赋树 —— 菜单按 T 打开，面板内按 Esc 关闭
            if (Input.GetKeyDown(KeyCode.T) && state == GameState.Menu && !inTalent)
                OpenTalent();
            if (inTalent && Input.GetKeyDown(KeyCode.Escape))
                CloseTalent();

            // Phase 3：升级弹窗可用数字键 1/2/3 快速选择
            if (state == GameState.LevelUp && pendingChoices.Count > 0)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) ChooseUpgrade(pendingChoices[0]);
                else if (pendingChoices.Count > 1 && Input.GetKeyDown(KeyCode.Alpha2)) ChooseUpgrade(pendingChoices[1]);
                else if (pendingChoices.Count > 2 && Input.GetKeyDown(KeyCode.Alpha3)) ChooseUpgrade(pendingChoices[2]);
            }

            // Phase 7：主菜单按 1/2/3/4/5 快速选关（未被天赋树占用时）
            if (state == GameState.Menu && !inTalent)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) StartLevel(1);
                else if (Input.GetKeyDown(KeyCode.Alpha2)) StartLevel(2);
                else if (Input.GetKeyDown(KeyCode.Alpha3)) StartLevel(3);
                else if (Input.GetKeyDown(KeyCode.Alpha4)) StartLevel(4);
                else if (Input.GetKeyDown(KeyCode.Alpha5)) StartLevel(5);
            }

            bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            if (enter && state == GameState.Menu && !inTalent) StartGame();
            else if ((enter || Input.GetKeyDown(KeyCode.R)) && (state == GameState.Over || state == GameState.Victory))
                StartGame();
        }

        /// <summary>
        /// 第 10/11 周：屏幕坐标 → 世界坐标 → 射线 → 点中敌机则集火。
        /// 屏幕上可观察：点中敌机时炸出一小簇金光，Console 打印命中与剩余 HP。
        /// </summary>
        private void HandleClickRay()
        {
            if (state != GameState.Playing || CombatFrozen) return;   // 3D 段光标被锁 + 战斗冻结，不响应点选
            if (!Input.GetMouseButtonDown(0)) return;

            // 点在 UI 按钮上时不当作游戏内点击，否则点「暂停」会顺带打到敌机
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 mp = cam.ScreenToWorldPoint(Input.mousePosition);
            Physics2D.queriesHitTriggers = true;
            RaycastHit2D hit = Physics2D.Raycast(new Vector2(mp.x, mp.y), Vector2.up, 0.02f);
            if (hit.collider == null) return;

            var e = hit.collider.GetComponent<EnemyShip>();
            if (e == null || e.Dead) return;

            e.TakeDamage(BalanceConfig.ClickDamage);
            CourseEvidence.RaycastHits++;
            FxBurst(hit.point, new Color(1f, 0.95f, 0.5f), 8, 2.2f, 0.10f, "spark");
            Debug.Log("[射线] 命中 " + e.Kind + "，剩余 HP " + e.HP
                    + "（累计射线命中 " + CourseEvidence.RaycastHits + " 次）");
        }

        private void UpdatePlaying()
        {
            float dt = Time.deltaTime;

            if (comboTimer > 0f)
            {
                comboTimer -= dt;
                if (comboTimer <= 0f) combo = 0;
            }

            enemies.RemoveAll(e => e == null || e.Dead);   // 先清理死亡/无效，再生成，避免复用对象重复入列
            enemyBullets.RemoveAll(b => b == null);

            // 3D 第一人称段：战斗冻结，不生成敌人、不擦弹（敌人/玩家/子弹各自也在 Update 里冻结）
            if (!CombatFrozen)
            {
                waves.TickSpawning(dt);     // 生成计时交给 WaveDirector
                if (player != null) combat.UpdateGraze();   // 擦弹判定交给 CombatSystem
            }

            bool bossAlive = false;
            foreach (var e in enemies)
                if (e != null && e.Kind == EnemyKind.Boss && !e.Dead) bossAlive = true;

            hud.SetStats(score, lives, wave, combo, combat.Energy01);
            if (bossAlive)
            {
                foreach (var e in enemies)
                {
                    if (e != null && e.Kind == EnemyKind.Boss)
                    {
                        hud.SetBoss((float)e.HP / Mathf.Max(1, e.MaxHP), true);
                        break;
                    }
                }
            }
            else hud.SetBoss(0f, false);
        }

        /// <summary>「破阵」对外入口：委托给 CombatSystem。</summary>
        public void TryBurst() { if (combat != null) combat.TryBurst(); }

        // ---------- Phase 4：BOSS 阶段回调 ----------

        /// <summary>BOSS 血量过半：触发时空切换进 3D 战场（联动 Phase 2）。</summary>
        internal void OnBossPhase2()
        {
            if (shift != null) shift.ShiftTo3D();
            hud.ShowBanner("BOSS 狂暴 → 时空异变，切入 3D 纵深战场", 2.6f);
            Sfx("power", 0.9f);
            Shake(0.4f);                                    // Phase 6：转阶段震屏
            if (audio != null) audio.Play(BgmTrack.Boss);   // Phase 6：BOSS 战 BGM（切 3D 也保持紧张）
        }

        /// <summary>BOSS 血量见底：进入三阶段（追踪弹 + 扩散弹）。</summary>
        internal void OnBossPhase3()
        {
            hud.ShowBanner("BOSS 濒死 → 追踪弹 + 扩散弹 齐射", 2.4f);
            Sfx("boss", 0.9f);   // Phase 6：濒死低鸣
        }

        /// <summary>Phase 7：关卡内「强制 3D 波」——到点主动切 3D 战场（被动 BOSS 半血切之外的另一入口）。</summary>
        internal void OnLevelForce3D(int waveNum)
        {
            if (shift != null) shift.ShiftTo3D();
            hud.ShowBanner("第 " + waveNum + " 波 → 时空裂隙张开，切入 3D 纵深战场", 2.8f);
            Sfx("power", 0.9f);
            Shake(0.4f);
            if (audio != null) audio.Play(BgmTrack.Space);   // 3D 段切空灵 BGM
        }

        // ---------- 对外服务 ----------

        private static GameObject BulletPrefab()
        {
            if (bulletPrefab != null) return bulletPrefab;
            bulletPrefab = Resources.Load<GameObject>("Prefabs/Bullet");
            if (bulletPrefab == null)
                Debug.LogWarning("[Resources] 未找到 Prefabs/Bullet，已退回运行时构建（检查路径大小写）");
            return bulletPrefab;
        }

        /// <summary>
        /// 子弹统一从这里出去。优先向对象池要，池里没有才新建——这就是「对象池」的取用端。
        /// 池化后外观、碰撞半径、刚体设置每次都要重设：同一颗实例可能上一轮是小敌弹、
        /// 这一轮变成 BOSS 的大弹，不重设就会串样。
        /// </summary>
        public Bullet SpawnBullet(Vector3 pos, Vector2 velocity, bool fromPlayer,
            int damage, string shape, float size, int pierce = 0, float homingTurn = 0f)
        {
            Bullet b = pool != null ? pool.Get(World) : null;
            GameObject go;

            if (b != null)
            {
                go = b.gameObject;              // 复用：不新建、不销毁
            }
            else
            {
                GameObject p = BulletPrefab();
                if (p != null)
                {
                    go = Instantiate(p, World);
                }
                else
                {
                    go = new GameObject("bullet");
                    go.transform.SetParent(World, false);
                }
                b = go.GetComponent<Bullet>();
                if (b == null) b = go.AddComponent<Bullet>();
                if (pool != null) pool.Created++;
            }

            go.name = fromPlayer ? "player_bullet" : "enemy_bullet";
            if (go.transform.parent != World) go.transform.SetParent(World, false);

            // 精灵迁到 Visual 子物体（3D 座舱纵深投影），根物体承载 2D 碰撞物理
            if (go.GetComponent<DepthVisualUpdater>() == null) go.AddComponent<DepthVisualUpdater>();
            var sr = DepthVisual.Ensure(go, shape, size, fromPlayer ? 8 : 7);
            // 敌人子弹 → 发光能量弹外观（导入光晕贴图 + 加色发光，醒目可辨）；玩家弹保持原样
            if (!fromPlayer && EnemyBulletStyle.IsEnemyBullet(shape))
            {
                EnemyBulletStyle.Apply(sr, shape, size);
            }
            else
            {
                sr.color = Color.white;
            }
            // 3D 态子弹高度：玩家弹跟随玩家当前渲染 y，敌弹默认 0（玩家高度平面附近）
            var bUpd = go.GetComponent<DepthVisualUpdater>();
            if (bUpd != null) bUpd.YBias = fromPlayer ? DepthVisual.PlayerRenderY(pos.y) : 0f;

            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;   // 根物体不再缩放（缩放移到 Visual 子物体）
            go.transform.position = pos;

            var col = go.GetComponent<CircleCollider2D>();
            if (col == null) col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = size * 0.34f;   // 不再除以 localScale（根物体 scale=1）

            var rb = go.GetComponent<Rigidbody2D>();
            if (rb == null) rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            b.Init(velocity, fromPlayer, damage, 7f, pierce, homingTurn);
            // 敌人子弹拖尾颜色：按弹种着色，让弹道更清晰
            if (!fromPlayer) b.TrailTint = EnemyBulletStyle.ColorFor(shape);
            if (!fromPlayer) enemyBullets.Add(b);
            return b;
        }

        /// <summary>对象池的归还端：Bullet.Kill() 会调到这里。</summary>
        public void ReleaseBullet(Bullet b)
        {
            if (b == null) return;
            enemyBullets.Remove(b);
            if (pool != null) pool.Release(b);
            else Destroy(b.gameObject);
        }

        /// <summary>Phase 7：敌人对象池取用端。池空返回 null，由 EnemyShip.Spawn 负责新建。</summary>
        public EnemyShip AcquireEnemy()
        {
            while (enemyPool.Count > 0)
            {
                EnemyShip e = enemyPool.Pop();
                if (e != null) return e;
            }
            return null;
        }

        /// <summary>Phase 7：敌人对象池归还端。停用并挂回池根，池满则销毁。</summary>
        public void ReleaseEnemy(EnemyShip e)
        {
            if (e == null) return;
            e.gameObject.SetActive(false);
            e.transform.SetParent(transform, false);
            if (enemyPool.Count < MaxEnemyPool) enemyPool.Push(e);
            else Destroy(e.gameObject);
        }

        /// <summary>碎片对外入口（L09 受力物理）：委托给 DebrisSystem。</summary>
        public void SpawnDebris(Vector3 pos, Color color, int count)
        {
            if (debris != null) debris.Spawn(pos, color, count);
        }

        /// <summary>L05 事件的唯一触发点：加分走这里，HUD 通过订阅收到通知。</summary>
        internal void AddScore(int amount)
        {
            score += amount;
            if (ScoreChanged == null) return;
            CourseEvidence.EventFires++;
            ScoreChanged(score, combo);
            if (scoreEventLogs < 6)
            {
                scoreEventLogs++;
                Debug.Log("[事件] ScoreChanged 触发 → 得分 " + score + "，连击 " + combo);
            }
        }

        public void OnEnemyKilled(EnemyShip e)
        {
            combo = Mathf.Min(combo + 1, BalanceConfig.MaxCombo);
            comboTimer = BalanceConfig.ComboWindow;
            AddScore(e.ScoreValue * (1 + combo / 3));
            if (SaveData.BestScore < score) SaveData.BestScore = score;

            // 大改版：掉落率受天赋加成（幸运掉落）
            float dropChance = BalanceConfig.PickupChance + (skills != null ? skills.Stats.PickupChanceBonus : 0f);
            if (Random.value < dropChance)
                Pickup.Spawn((PickupKind)Random.Range(0, 3), e.transform.position, World);

            // 大改版：吸血天赋——击杀按概率回 1 命
            if (skills != null && skills.Stats.Lifesteal > 0 && Random.value < skills.Stats.Lifesteal / 100f)
                HealOneLife();

            // 大改版：3D 态击杀累积裂隙能量，攒满掉「时空结晶」稀有奖励
            if (shift != null && shift.Is3D)
            {
                riftKills++;
                if (riftKills >= BalanceConfig.RiftKillsPerReward)
                {
                    riftKills = 0;
                    GrantRareReward();
                }
            }

            DropXp(e);   // Phase 3：每只敌机必掉经验球，供技能系统升级
        }

        /// <summary>
        /// 大改版：3D 战斗完成的稀有属性奖励——「时空结晶」。
        /// 在 3D 纵深战场击杀敌人攒满裂隙能量后，随机获得一项稀有的本局属性强化
        /// （比普通三选一技能更强），配合「特殊事件强制切 3D」形成「冒险换收益」的循环。
        /// </summary>
        private void GrantRareReward()
        {
            if (skills == null) return;
            PlayerStats s = skills.Stats;
            string name;
            switch (Random.Range(0, 6))
            {
                case 0: s.DamageBonus += 3;        name = "伤害 +3"; break;
                case 1: s.ExtraBullets += 2;       name = "弹道 +2"; break;
                case 2: s.CritChance += 0.15f;     name = "暴击率 +15%"; break;
                case 3: s.FireLevel++; s.FrostLevel++; s.LightningLevel++; s.PoisonLevel++; name = "全元素 +1"; break;
                case 4: s.MoveSpeedMult *= 1.2f;   name = "移速 +20%"; break;
                default: s.FireIntervalMult *= 0.82f; name = "射速 +18%"; break;
            }

            hud.ShowBanner("时空结晶 · 稀有奖励「" + name + "」", 2.6f);
            Sfx("victory", 0.9f);
            FxBurst(player != null ? player.transform.position : Vector3.zero,
                new Color(1f, 0.55f, 0.95f), 30, 4.5f, 0.16f, "glow");
        }

        /// <summary>
        /// Phase 3：经验球掉落。小怪掉 1 颗，BOSS 散落 6 颗（总经验 XpBoss 均分），
        /// 玩家拾取后由 SkillSystem.AddXP 结算经验、触发升级。
        /// </summary>
        private void DropXp(EnemyShip e)
        {
            int xp;
            switch (e.Kind)
            {
                case EnemyKind.Boss:   xp = BalanceConfig.XpBoss;   break;
                case EnemyKind.Gunner: xp = BalanceConfig.XpGunner; break;
                case EnemyKind.Weaver: xp = BalanceConfig.XpWeaver; break;
                case EnemyKind.Skull:  xp = BalanceConfig.XpSkull;  break;
                case EnemyKind.Boar:   xp = BalanceConfig.XpBoar;   break;
                case EnemyKind.Elite:  xp = BalanceConfig.XpElite;  break;
                case EnemyKind.Void:   xp = BalanceConfig.XpVoid;   break;
                default:               xp = BalanceConfig.XpSmall;  break;
            }

            if (e.Kind == EnemyKind.Boss)
            {
                const int balls = 6;
                for (int i = 0; i < balls; i++)
                {
                    float ang = i * Mathf.PI * 2f / balls;
                    Vector3 pos = e.transform.position + new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * 0.8f;
                    Pickup.Spawn(PickupKind.XP, pos, World, Mathf.Max(1, xp / balls));
                }
            }
            else
            {
                Pickup.Spawn(PickupKind.XP, e.transform.position, World, xp);
            }
        }

        public void OnPlayerHit()
        {
            lives--;
            combo = 0;
            if (lives <= 0) EndGame(false);
        }

        public void OnPickup(PickupKind kind, int value = 0)
        {
            // Phase 3：经验球走技能系统，不与加分/道具共用逻辑；大改版：经验受「经验汲取」天赋加成
            if (kind == PickupKind.XP)
            {
                float xpMult = skills != null ? skills.Stats.XpGainMult : 1f;
                skills.AddXP(Mathf.Max(1, Mathf.RoundToInt(value * xpMult)));
                return;
            }

            AddScore(BalanceConfig.PickupScore);
            if (player == null) return;
            switch (kind)
            {
                case PickupKind.HP:
                    HealOneLife();
                    break;
                case PickupKind.Fire:
                    Stats.ExtraBullets += 1;   // 火力掉落：+1 弹道（Phase 3 起弹道统一由 Stats 驱动）
                    break;
                case PickupKind.Shield:
                    player.GrantShield();
                    break;
            }
        }

        /// <summary>回复 1 条命（不超上限），供回血道具与「战地修复」技能共用。</summary>
        internal void HealOneLife()
        {
            int before = lives;
            lives = Mathf.Min(maxLives, lives + 1);
            if (lives > before && player != null) player.HealOne();   // 内部 HP 与命数同步
        }

        /// <summary>
        /// 大改版新增：按天赋解锁数量生成无人机僚机，环绕玩家排布。
        /// 无人机数量由 meta.DroneCount 决定；伤害 / 射速走天赋，跟随玩家自动锁定射击。
        /// </summary>
        private void SpawnDrones()
        {
            foreach (var d in drones) if (d != null) Destroy(d.gameObject);
            drones.Clear();

            int count = skills.Stats.DroneCount;
            if (count <= 0 || player == null) return;

            float interval = BalanceConfig.PlayerFireInterval * 2.2f * skills.Stats.DroneFireRateMult;
            int dmg = BalanceConfig.PlayerBulletDamage + skills.Stats.DroneDamage;

            for (int i = 0; i < count; i++)
            {
                // 环绕偏移：偶数在左、奇数在右，排成 V 字护航编队
                float side = (i % 2 == 0) ? -1f : 1f;
                float lane = 1 + i / 2;
                Vector3 offset = new Vector3(side * (0.7f + lane * 0.35f), -0.55f - lane * 0.25f, 0f);

                var go = new GameObject("Drone_" + i);
                go.transform.SetParent(World, false);
                DepthVisual.Ensure(go, "drone", 0.55f, 9);
                var droneUpdater = go.AddComponent<DepthVisualUpdater>();
                droneUpdater.YFollow = true;   // 僚机跟随玩家（同高度平面，上下随玩家移动）
                var drone = go.AddComponent<DroneShip>();
                drone.Init(offset, dmg, interval);
                drones.Add(drone);
            }
        }

        /// <summary>
        /// Phase 3：经验攒满进入「升级中」暂停态，弹出三选一强化。
        /// 所有实体因 IsPlaying == false 而冻结，波次协程也在等 Playing，天然停住。
        /// </summary>
        internal void EnterLevelUp()
        {
            if (state != GameState.Playing) return;
            SetState(GameState.LevelUp);
            Time.timeScale = 0f;   // 选词条时彻底冻结（含 3D 环境滚动/空间裂缝，都用 Time.deltaTime 驱动）
            pendingChoices.Clear();
            pendingChoices.AddRange(skills.RollChoices());
            hud.ShowUpgrade(pendingChoices, skills);
            hud.Flash();
            Sfx("power", 0.6f);
        }

        /// <summary>三选一结果回调（由 HUD 技能卡按钮触发）：应用技能后回到战斗。</summary>
        public void ChooseUpgrade(SkillDef def)
        {
            if (state != GameState.LevelUp) return;
            Time.timeScale = 1f;   // 选完恢复时间流速
            skills.Apply(def);
            SetState(GameState.Playing);
            hud.HideUpgrade();
            hud.ShowBanner("已选择「" + def.Name + "」　" + skills.Summary(), 2.2f);
            hud.SetXp(skills.Level, skills.Xp, skills.XpNext);
            hud.SetStats(score, lives, wave, combo, combat.Energy01);
            Sfx("pickup", 0.8f);
            FxBurst(player != null ? player.transform.position : Vector3.zero, def.Color, 16, 3f, 0.12f);
        }

        // ---------- Phase 5：局外货币 + 天赋树 ----------

        /// <summary>把天赋树加成叠加到本局 PlayerStats（先局内 Reset，再叠局外）。</summary>
        private void ApplyTalents()
        {
            if (meta == null || skills == null) return;
            PlayerStats s = skills.Stats;

            // 火力（Phase 5 已有 + 大改版扩展暴击）
            s.DamageBonus += meta.ExtraDamage;
            s.ExtraBullets += meta.ExtraBullets;
            s.FireIntervalMult *= meta.FireIntervalMult;
            s.BulletSpeedMult *= meta.BulletSpeedMult;
            s.Pierce += meta.Pierce;
            s.CritChance = meta.CritChance;
            s.CritDamageBonus = meta.CritDamageBonus;

            // 元素（大改版新增）
            s.FireLevel = meta.FireLevel;
            s.FrostLevel = meta.FrostLevel;
            s.LightningLevel = meta.LightningLevel;
            s.PoisonLevel = meta.PoisonLevel;

            // 无人机（大改版新增）
            s.DroneCount = meta.DroneCount;
            s.DroneDamage = meta.DroneDamage;
            s.DroneFireRateMult = meta.DroneFireRateMult;

            // 生存（大改版新增减伤/吸血）
            s.DamageResistMult = meta.DamageResistMult;
            s.Lifesteal = meta.Lifesteal;

            // 机动 / 蓄能
            s.MoveSpeedMult *= meta.MoveSpeedMult;
            s.EnergyGainMult *= meta.EnergyGainMult;

            // 奖励提升（大改版新增）
            s.XpGainMult = meta.XpGainMult;
            s.StardustGainMult = meta.StardustGainMult;
            s.MagnetRangeBonus = meta.MagnetRangeBonus;
            s.PickupChanceBonus = meta.PickupChanceBonus;
        }

        /// <summary>打开天赋树面板（仅主菜单可用）。</summary>
        public void OpenTalent()
        {
            if (state != GameState.Menu || inTalent) return;
            inTalent = true;
            hud.ShowTalentPanel();
        }

        /// <summary>关闭天赋树面板，回到主菜单。</summary>
        public void CloseTalent()
        {
            if (!inTalent) return;
            inTalent = false;
            hud.HideTalentPanel();
        }

        /// <summary>
        /// 天赋树面板「重置天赋树」按钮：把所有已点亮节点清零（星尘保留），并刷新面板。
        /// </summary>
        public void ResetTalentProgress()
        {
            if (meta == null) return;
            meta.ResetTalents();
            Sfx("pickup", 0.7f);
            hud.RefreshTalentPanel();
            Debug.Log("[天赋树] 已重置：已点亮清零（星尘保留 " + meta.Stardust + "）");
        }

        private static bool HasCommandLineArg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], name, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>购买天赋节点（HUD 天赋树面板回调）。成功返回 true。</summary>
        public bool BuyTalent(int index)
        {
            if (meta == null) return false;
            if (index < 0 || index >= TalentCatalog.Nodes.Length) return false;

            bool ok = meta.Buy(index);
            if (ok)
            {
                Sfx("pickup", 0.7f);
                hud.RefreshTalentPanel();
                return true;
            }

            // 树状天赋：失败要分得清是「父节点未解锁」还是「星尘不足」，给玩家明确指引
            TalentNode node = TalentCatalog.Nodes[index];
            if (index == 0) hud.ShowBanner("觉醒核心已自动点亮", 1.4f);
            else if (meta.IsUnlocked(index)) hud.ShowBanner("该节点已点亮", 1.4f);
            else if (node.Parent >= 0 && !meta.IsUnlocked(node.Parent))
                hud.ShowBanner("需先解锁父节点「" + TalentCatalog.Nodes[node.Parent].Name + "」", 1.6f);
            else if (meta.Stardust < node.Cost) hud.ShowBanner("星尘不足（需 " + node.Cost + "）", 1.4f);
            return false;
        }

        public void Sfx(string key, float volume = 1f)
        {
            if (sfxSrc == null || muted) return;
            sfxSrc.PlayOneShot(AudioSynth.Clip(key), Mathf.Clamp01(volume));
            CourseEvidence.SfxPlays++;   // 供自检面板显示真实播放次数
        }

        public void FxBurst(Vector3 pos, Color color, int count, float speed, float size)
        {
            if (Effects != null) Effects.Burst(pos, color, count, speed, size);
        }

        /// <summary>Phase 6：带形状的粒子爆发（glow / spark / smoke），供火花、拖尾、烟雾调用。</summary>
        public void FxBurst(Vector3 pos, Color color, int count, float speed, float size, string shape)
        {
            if (Effects != null) Effects.Burst(pos, color, count, speed, size, shape);
        }

        /// <summary>Phase 6：屏幕震动入口（0.2 轻 ~ 0.6 重）。</summary>
        public void Shake(float amount)
        {
            if (shake != null) shake.Add(amount);
        }

        /// <summary>Phase 6：按场景切换 BGM（菜单 / 战斗 / BOSS / 3D）。</summary>
        internal void PlayBgm(BgmTrack track)
        {
            if (audio != null) audio.Play(track);
        }
    }
}
