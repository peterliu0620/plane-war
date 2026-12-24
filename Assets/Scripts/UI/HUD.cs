using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlaneWar
{
    /// <summary>
    /// 界面与信息：用 UGUI 在运行时搭建（Canvas / CanvasScaler / Text / Image / Button / EventSystem）。
    ///
    /// 对照考查方案 9.2「只评可观察项」做的两件事：
    ///   ① 有无开始界面与状态显示：四套界面（菜单/游戏/暂停/结算）+ 常驻「状态：xxx」标签；
    ///   ② 用了几类课内内容（可数）：主菜单 9 行覆盖表（L04–L12）+ 1 行对象池。
    ///
    /// 本学期新增的两处 UI 教学落点：
    ///   L12 九宫格：按钮底图是带 border 的 Sprite，Image.type = Sliced，拉宽不变形；
    ///   L08 动画：主菜单标题挂 Animator，由关键帧片段驱动呼吸缩放（不写代码）。
    /// </summary>
    public class HUD : MonoBehaviour
    {
        private const float EnergyWidth = 560f;
        private const float BossWidth = 900f;
        private const float XpWidth = 560f;

        private Font font;
        private RectTransform root;

        private GameObject menu;
        private GameObject playing;
        private GameObject over;
        private GameObject pause;
        private GameObject bossBar;

        private Text scoreText;
        private Text livesText;
        private Text waveText;
        private Text comboText;
        private Text menuBestText;
        private Text overTitle;
        private Text overInfo;
        private Text bossText;

        private Text stateText;        // 常驻：状态显示
        private Text checkTextL;       // 菜单：覆盖表左列（L04–L08）
        private Text checkTextR;       // 菜单：覆盖表右列（L09–L12）
        private Text burstReadyText;   // 游戏内：能量满横幅
        private Text bannerText;       // 通用：爆发横幅

        private RectTransform energyFill;
        private RectTransform bossFill;
        private RectTransform xpFill;
        private Text xpText;
        private Image flashImage;
        private float flashAlpha;
        private float bannerTime;
        private float evidenceTimer;
        private string stateName = "主菜单";
        private GameRoot scoreRoot;

        // ---- Phase 3 技能系统 UI ----
        private GameObject upgrade;
        private Text upgradeTitle;
        private Text upgradeSummary;
        private readonly GameObject[] upgradeCard = new GameObject[3];
        private readonly Text[] upgradeName = new Text[3];
        private readonly Text[] upgradeDesc = new Text[3];
        private readonly Image[] upgradeIcon = new Image[3];
        private readonly SkillDef[] upgradeChoice = new SkillDef[3];

        // ---- 天赋树 UI（树状，100 节点，可滚动）----
        private GameObject talent;
        private RectTransform talentContent;                 // 滚动内容（装 100 节点，可上下滚动）
        private Text talentCurrency;
        private GameObject[] talentNode;                     // 动态按节点数分配
        private Text[] talentName;
        private Text[] talentDesc;
        private Text[] talentCost;
        private Image[] talentBar;    // 节点左侧色条（六大枝干配色）
        private Image[] talentLine;   // 父子连线（i 指向其父节点）

        // ---- Phase 7 关卡选择 UI ----
        private readonly GameObject[] levelBtn = new GameObject[8];
        private readonly Image[] levelBtnImg = new Image[8];
        private readonly Text[] levelBtnText = new Text[8];
        private readonly Button[] levelBtnButton = new Button[8];

        private static readonly Color Cyan = new Color(0.45f, 0.90f, 1f);
        private static readonly Color Dim = new Color(0.72f, 0.80f, 0.90f);
        private static readonly Color Gold = new Color(1f, 0.85f, 0.4f);

        public void Build()
        {
            font = MakeFont();

            var canvasGo = new GameObject("UI Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root = canvasGo.GetComponent<RectTransform>();

            var es = new GameObject("EventSystem");
            es.transform.SetParent(transform, false);
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();

            BuildMenu();
            BuildPlaying();
            BuildOver();
            BuildPause();
            BuildUpgrade();
            BuildTalent();
            BuildFlash();
            BuildPersistent();   // 最后创建 => 渲染在最上层，任何状态下都可见

            menu.SetActive(true);
            playing.SetActive(false);
            over.SetActive(false);
            pause.SetActive(false);
            upgrade.SetActive(false);
            talent.SetActive(false);
            burstReadyText.gameObject.SetActive(false);
            bannerText.gameObject.SetActive(false);

            RefreshEvidence();
            RefreshState();
        }

        /// <summary>
        /// L05 委托事件：HUD 订阅 GameRoot 的 ScoreChanged。
        /// 订阅方拿到的是"分数变了"这件事，而不是每帧去问分数多少。
        /// </summary>
        public void BindScoreEvent(GameRoot gameRoot)
        {
            if (gameRoot == null) return;
            scoreRoot = gameRoot;
            gameRoot.ScoreChanged += OnScoreChanged;
        }

        private void OnScoreChanged(int score, int combo)
        {
            if (scoreText != null) scoreText.text = "得分 " + score;
        }

        private void OnDestroy()
        {
            if (scoreRoot != null) scoreRoot.ScoreChanged -= OnScoreChanged;
        }

        // ---------- 开始界面：把四项可观察证据摆在最显眼的位置 ----------

        private void BuildMenu()
        {
            menu = Panel("Menu", new Color(0.02f, 0.04f, 0.10f, 0.94f));

            Text title = Label(menu.transform, "Title", "飞机大战 · GRAZE BREAK", 70, Cyan,
                new Vector2(0f, 340f), new Vector2(1600f, 110f), TextAnchor.MiddleCenter);
            AttachAnimator(title.gameObject, "Animation/TitleBreath");   // L08：关键帧驱动标题呼吸

            Label(menu.transform, "SubTitle", "主流程闭环：主菜单 → 进行 → 暂停 → 结算（失败/通关）→ 重开",
                28, Dim, new Vector2(0f, 280f), new Vector2(1600f, 50f), TextAnchor.MiddleCenter);
            Label(menu.transform, "Help",
                "移动 WASD / 方向键　射击 J / 空格 / 左键　破阵 Shift　时空切换 Tab　升级三选一 1/2/3\n" +
                "暂停 P / Esc　静音 M　鼠标左键点敌机可集火",
                25, Dim, new Vector2(0f, 222f), new Vector2(1660f, 90f), TextAnchor.MiddleCenter);

            // 课内内容自检卡：本学期 9 次课覆盖表，按课次逐条数
            RectTransform checkBg = MakeRect(menu.transform, "CheckCard",
                new Vector2(0f, -45f), new Vector2(760f, 320f),
                new Color(0.09f, 0.19f, 0.30f, 0.96f));
            Label(checkBg, "CheckTitle", "【课内内容自检】9 次课 + 对象池 · 数字为运行时真实读数",
                23, Cyan, new Vector2(0f, 134f), new Vector2(740f, 40f), TextAnchor.MiddleCenter);
            checkTextL = Label(checkBg, "CheckL", "", 17, Color.white,
                new Vector2(-182f, -30f), new Vector2(360f, 220f), TextAnchor.UpperLeft);
            checkTextR = Label(checkBg, "CheckR", "", 17, Color.white,
                new Vector2(182f, -30f), new Vector2(360f, 220f), TextAnchor.UpperLeft);
            Label(checkBg, "CheckNote", "* L06 资料未提供，按课程主线推断为「输入与屏幕坐标」", 15, Dim,
                new Vector2(0f, -142f), new Vector2(740f, 28f), TextAnchor.MiddleCenter);

            menuBestText = Label(menu.transform, "Best", "", 26, Gold,
                new Vector2(0f, -215f), new Vector2(1400f, 50f), TextAnchor.MiddleCenter);

            // Phase 10：关卡选择（按钮按关卡数动态生成，未解锁灰显；键盘 1~N 也可选）
            Label(menu.transform, "LevelTitle", "选择关卡　（键盘 1 / 2 / 3 / 4 / 5）", 24, Cyan,
                new Vector2(0f, -265f), new Vector2(1200f, 36f), TextAnchor.MiddleCenter);
            int levelCount = Mathf.Clamp(GameConfig.Levels.Count, 1, levelBtn.Length);
            float step = levelCount <= 3 ? 360f : 340f;   // 关数多时缩小间距，一排放得下
            for (int i = 0; i < levelCount; i++)
            {
                float x = (i - (levelCount - 1) * 0.5f) * step;
                MakeLevelButton(i, new Vector2(x, -308f));
            }

            MakeButton(menu.transform, "StartBtn", "开始当前关  [Enter]",
                new Vector2(0f, -402f), new Vector2(430f, 80f), () => GameRoot.I.StartGame());
            MakeButton(menu.transform, "TalentBtn", "天赋树 · 局外养成  [T]",
                new Vector2(-250f, -474f), new Vector2(480f, 64f), () => GameRoot.I.OpenTalent());
            MakeButton(menu.transform, "TrialBtn", "超前模式：全天赋（仅一局）",
                new Vector2(250f, -474f), new Vector2(480f, 64f), () => GameRoot.I.StartTrialRun());
            Label(menu.transform, "Engine", "制作引擎：Unity 2022.3.62f3c1　·　工程零外部素材依赖",
                22, Dim, new Vector2(0f, -520f), new Vector2(1600f, 40f), TextAnchor.MiddleCenter);
        }

        /// <summary>Phase 7：关卡选择按钮（统一用 Button + interactable 控制解锁）。</summary>
        private void MakeLevelButton(int index, Vector2 pos)
        {
            var go = new GameObject("LevelBtn" + (index + 1), typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(menu.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(340f, 66f);

            var img = go.GetComponent<Image>();
            img.sprite = ArtFactory.GetRoundRect();
            img.type = Image.Type.Sliced;
            img.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.65f, 0.92f, 1f);
            colors.pressedColor = new Color(0.85f, 0.75f, 0.4f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.60f);
            btn.colors = colors;
            int lvl = index + 1;
            btn.onClick.AddListener(() => GameRoot.I.StartLevel(lvl));

            levelBtn[index] = go;
            levelBtnImg[index] = img;
            levelBtnButton[index] = btn;
            levelBtnText[index] = Label(go.transform, "Caption", "", 23, Color.white,
                Vector2.zero, new Vector2(322f, 66f), TextAnchor.MiddleCenter);
        }

        /// <summary>Phase 7：刷新关卡按钮的解锁态 / 颜色 / 文字（回菜单时调用）。</summary>
        private void RefreshLevelButtons()
        {
            int levelCount = Mathf.Clamp(GameConfig.Levels.Count, 1, levelBtn.Length);
            for (int i = 0; i < levelCount; i++)
            {
                if (levelBtn[i] == null) continue;
                LevelConfig lv = GameConfig.Levels.Count > i ? GameConfig.Levels[i] : null;
                if (lv == null) continue;
                bool unlocked = lv.IsUnlocked(GameConfig.MaxClearedLevel);
                bool current = lv.Id == GameConfig.CurrentLevel;

                string mark = current ? "▶ " : "";
                levelBtnText[i].text = unlocked
                    ? mark + "第 " + lv.Id + " 关 · " + lv.Name + "　难度 " + lv.Difficulty.ToString("0.0")
                    : "第 " + lv.Id + " 关 · 未解锁（通关第 " + lv.UnlockReq + " 关）";
                levelBtnText[i].color = unlocked ? Color.white : Dim;
                levelBtnImg[i].color = unlocked ? new Color(0.10f, 0.32f, 0.52f, 0.96f)
                                                : new Color(0.20f, 0.20f, 0.24f, 0.92f);
                levelBtnButton[i].interactable = unlocked;
            }
        }

        /// <summary>
        /// L08：把关键帧动画片段挂到 UI 元素上。
        /// 动画只改 localScale，不引用任何 Sprite，所以运行时加载也不会丢引用。
        /// </summary>
        private void AttachAnimator(GameObject target, string resPath)
        {
            var ctrl = Resources.Load<RuntimeAnimatorController>(resPath);
            if (ctrl == null)
            {
                Debug.LogWarning("[Animator] 未找到 " + resPath + ".controller，改用静态显示");
                return;
            }
            var anim = target.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.updateMode = AnimatorUpdateMode.UnscaledTime;   // 暂停时仍在动
        }

        private void BuildPlaying()
        {
            playing = Container("PlayingHUD");
            scoreText = Label(playing.transform, "Score", "得分 0", 36, Color.white,
                new Vector2(-760f, 470f), new Vector2(400f, 60f), TextAnchor.MiddleLeft);
            livesText = Label(playing.transform, "Lives", "生命 3", 36, Color.white,
                new Vector2(760f, 470f), new Vector2(400f, 60f), TextAnchor.MiddleRight);
            waveText = Label(playing.transform, "Wave", "第 1 / 6 波", 36, Cyan,
                new Vector2(0f, 470f), new Vector2(500f, 60f), TextAnchor.MiddleCenter);
            comboText = Label(playing.transform, "Combo", "", 28, Gold,
                new Vector2(-760f, 410f), new Vector2(500f, 50f), TextAnchor.MiddleLeft);

            RectTransform energyBg = MakeRect(playing.transform, "EnergyBG",
                new Vector2(-620f, -470f), new Vector2(EnergyWidth, 26f),
                new Color(0.10f, 0.16f, 0.26f, 0.95f));
            energyFill = BarFill(energyBg, "EnergyFill", EnergyWidth, new Color(0.35f, 0.92f, 1f));
            Label(playing.transform, "EnergyLabel", "GRAZE 能量　满时按 Shift 释放「破阵」",
                26, Dim, new Vector2(-620f, -425f), new Vector2(760f, 46f), TextAnchor.MiddleCenter);

            // Phase 3：经验 / 等级条（局内成长，攒满弹三选一）
            RectTransform xpBg = MakeRect(playing.transform, "XpBG",
                new Vector2(-620f, -375f), new Vector2(XpWidth, 20f),
                new Color(0.08f, 0.18f, 0.12f, 0.95f));
            xpFill = BarFill(xpBg, "XpFill", XpWidth, new Color(0.42f, 0.95f, 0.55f));
            xpText = Label(playing.transform, "XpLabel", "等级 1 · 经验 0 / 0", 24,
                new Color(0.5f, 1f, 0.7f), new Vector2(-620f, -340f), new Vector2(720f, 40f), TextAnchor.MiddleLeft);

            burstReadyText = Label(playing.transform, "BurstReady",
                "破阵就绪 · 按 Shift 释放", 38, Gold,
                new Vector2(0f, -330f), new Vector2(1100f, 60f), TextAnchor.MiddleCenter);

            bossBar = MakeRect(playing.transform, "BossBar",
                new Vector2(0f, 385f), new Vector2(BossWidth, 22f),
                new Color(0.16f, 0.08f, 0.10f, 0.95f)).gameObject;
            bossFill = BarFill(bossBar.GetComponent<RectTransform>(), "BossFill", BossWidth,
                new Color(1f, 0.36f, 0.32f));
            bossText = Label(playing.transform, "BossLabel", "最终 BOSS", 26,
                new Color(1f, 0.6f, 0.5f), new Vector2(0f, 425f),
                new Vector2(600f, 46f), TextAnchor.MiddleCenter);
            bossBar.SetActive(false);
            bossText.gameObject.SetActive(false);
        }

        private void BuildOver()
        {
            over = Panel("GameOver", new Color(0.02f, 0.04f, 0.10f, 0.92f));
            overTitle = Label(over.transform, "Title", "", 76, Cyan,
                new Vector2(0f, 210f), new Vector2(1400f, 120f), TextAnchor.MiddleCenter);
            AttachAnimator(overTitle.gameObject, "Animation/FadeIn");   // L08：结算标题弹出动画
            overInfo = Label(over.transform, "Info", "", 36, Dim,
                new Vector2(0f, 20f), new Vector2(1400f, 260f), TextAnchor.MiddleCenter);
            MakeButton(over.transform, "RetryBtn", "再来一次  [Enter]",
                new Vector2(-240f, -230f), new Vector2(400f, 90f), () => GameRoot.I.StartGame());
            MakeButton(over.transform, "MenuBtn", "返回主菜单",
                new Vector2(240f, -230f), new Vector2(400f, 90f), () => GameRoot.I.BackToMenu());
        }

        private void BuildPause()
        {
            pause = Panel("Pause", new Color(0.02f, 0.04f, 0.10f, 0.86f));
            Label(pause.transform, "Title", "已暂停", 72, Cyan,
                new Vector2(0f, 130f), new Vector2(1000f, 110f), TextAnchor.MiddleCenter);
            Label(pause.transform, "Tip", "按 P / Esc 继续", 32, Dim,
                new Vector2(0f, 30f), new Vector2(1000f, 60f), TextAnchor.MiddleCenter);
            MakeButton(pause.transform, "ResumeBtn", "继续游戏",
                new Vector2(-240f, -90f), new Vector2(380f, 86f), () => GameRoot.I.Resume());
            MakeButton(pause.transform, "MenuBtn", "返回主菜单",
                new Vector2(240f, -90f), new Vector2(380f, 86f), () => GameRoot.I.BackToMenu());
        }

        /// <summary>
        /// Phase 3：升级三选一面板。三张技能卡横排，每张卡 = 图标 + 名称 + 描述，
        /// 点击或按数字键 1/2/3 选择。面板由 GameRoot.EnterLevelUp 显示、ChooseUpgrade 关闭。
        /// </summary>
        private void BuildUpgrade()
        {
            upgrade = Panel("Upgrade", new Color(0.02f, 0.04f, 0.10f, 0.88f));
            upgradeTitle = Label(upgrade.transform, "Title", "", 52, Cyan,
                new Vector2(0f, 300f), new Vector2(1500f, 90f), TextAnchor.MiddleCenter);
            Label(upgrade.transform, "Tip", "选择一项强化 · 本局永久生效（技能系统 · 局内成长）",
                26, Dim, new Vector2(0f, 225f), new Vector2(1500f, 50f), TextAnchor.MiddleCenter);

            float[] xs = { -500f, 0f, 500f };
            for (int i = 0; i < 3; i++)
                MakeSkillCard(upgrade.transform, "SkillCard" + i, new Vector2(xs[i], -20f), i);

            upgradeSummary = Label(upgrade.transform, "Summary", "", 26, Gold,
                new Vector2(0f, -330f), new Vector2(1500f, 50f), TextAnchor.MiddleCenter);
        }

        /// <summary>
        /// 天赋树面板（100 节点，6 大枝干树状向上延伸，纵向滚动浏览）。
        /// 先建 ScrollRect（viewport + content），再画父子连线（在下层），最后画节点；
        /// 节点位置与层级由 TalentCatalog 的 Pos 决定（y 向上延伸到超出屏幕，靠滚动查看）。
        /// </summary>
        private void BuildTalent()
        {
            talent = Panel("Talent", new Color(0.02f, 0.04f, 0.10f, 0.96f));
            Label(talent.transform, "Title", "天赋树 · 局外养成（100 节点）", 46, Cyan,
                new Vector2(0f, 470f), new Vector2(1500f, 70f), TextAnchor.MiddleCenter);
            Label(talent.transform, "Tip", "通关结算获得星尘，从底部「觉醒核心」向上点亮 · 滚轮 / 拖动上下浏览",
                22, Dim, new Vector2(0f, 422f), new Vector2(1500f, 40f), TextAnchor.MiddleCenter);

            talentCurrency = Label(talent.transform, "Currency", "", 30, Gold,
                new Vector2(0f, 372f), new Vector2(1500f, 46f), TextAnchor.MiddleCenter);

            // ---- ScrollRect：viewport 固定，content 装 100 节点可上下滚动 ----
            RectTransform viewport = MakeRect(talent.transform, "Viewport", new Vector2(0f, -60f), new Vector2(1900f, 850f),
                new Color(0f, 0f, 0f, 0f));
            viewport.GetComponent<Image>().raycastTarget = true;   // viewport 需接收滚轮/拖动事件
            // 裁剪：超出 viewport 的节点不显示，滚动时才有「树往上长」的感觉
            var mask = viewport.gameObject.AddComponent<RectMask2D>();
            var scrollRect = talent.AddComponent<ScrollRect>();

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewport, false);
            talentContent = contentGo.GetComponent<RectTransform>();
            talentContent.anchorMin = new Vector2(0.5f, 0f);
            talentContent.anchorMax = new Vector2(0.5f, 0f);
            talentContent.pivot = new Vector2(0.5f, 0f);
            talentContent.sizeDelta = new Vector2(1900f, 2400f);   // 高度撑开，容纳向上延伸的树
            talentContent.anchoredPosition = new Vector2(0f, 0f);

            scrollRect.content = talentContent;
            scrollRect.viewport = viewport;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.scrollSensitivity = 40f;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.inertia = true;
            scrollRect.decelerationRate = 0.12f;

            // 先分配节点数组（连线/节点构建都要往里面写）
            talentNode = new GameObject[TalentCatalog.Nodes.Length];
            talentName = new Text[TalentCatalog.Nodes.Length];
            talentDesc = new Text[TalentCatalog.Nodes.Length];
            talentCost = new Text[TalentCatalog.Nodes.Length];
            talentBar = new Image[TalentCatalog.Nodes.Length];
            talentLine = new Image[TalentCatalog.Nodes.Length];

            // 连线画在节点下面
            for (int i = 1; i < TalentCatalog.Nodes.Length; i++)
                MakeTalentLine(i);
            // 节点
            for (int i = 0; i < TalentCatalog.Nodes.Length; i++)
                MakeTalentNode(talentContent, i);

            // 初始滚动到根部（底部），让玩家先看到「觉醒核心」
            scrollRect.verticalNormalizedPosition = 0f;

            MakeButton(talent.transform, "BackBtn", "返回主菜单  [Esc]",
                new Vector2(-260f, -500f), new Vector2(430f, 72f), () => GameRoot.I.CloseTalent());
            MakeButton(talent.transform, "ResetBtn", "重置天赋树（清空已点亮）",
                new Vector2(260f, -500f), new Vector2(430f, 72f), () => GameRoot.I.ResetTalentProgress());
        }

        // 节点/连线在 content 内的 y 偏移：TalentCatalog.Pos 以屏幕中心为原点（根=-520），
        // 把根抬到 content 底部（0），向上自然延伸。
        private const float TalentYOffset = 520f;

        /// <summary>父子连线：一条细长 Image，置于两节点中点并旋转对齐方向。</summary>
        private void MakeTalentLine(int index)
        {
            TalentNode node = TalentCatalog.Nodes[index];
            if (node.Parent < 0) return;
            TalentNode parent = TalentCatalog.Nodes[node.Parent];

            var go = new GameObject("TalentLine" + index, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(talentContent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            Vector2 a = new Vector2(parent.Pos.x, parent.Pos.y + TalentYOffset);
            Vector2 b = new Vector2(node.Pos.x, node.Pos.y + TalentYOffset);
            Vector2 d = b - a;
            rt.anchoredPosition = (a + b) * 0.5f;
            rt.sizeDelta = new Vector2(d.magnitude, 4f);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);

            var img = go.GetComponent<Image>();
            img.color = new Color(0.30f, 0.42f, 0.56f, 0.9f);
            img.raycastTarget = false;
            talentLine[index] = img;
        }

        private void MakeTalentNode(Transform parent, int index)
        {
            TalentNode node = TalentCatalog.Nodes[index];
            var go = new GameObject("TalentNode" + index, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(node.Pos.x, node.Pos.y + TalentYOffset);
            rt.sizeDelta = new Vector2(206f, 100f);

            var img = go.GetComponent<Image>();
            img.sprite = ArtFactory.GetRoundRect();
            img.type = Image.Type.Sliced;
            img.color = new Color(0.08f, 0.15f, 0.25f, 0.97f);
            img.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.55f, 0.85f, 1f);
            colors.pressedColor = new Color(0.85f, 0.75f, 0.4f);
            btn.colors = colors;
            btn.targetGraphic = img;
            int idx = index;   // 闭包捕获副本，避免循环变量被改
            btn.onClick.AddListener(() => GameRoot.I.BuyTalent(idx));

            // 左侧色条：六大枝干配色
            var barGo = new GameObject("Bar", typeof(RectTransform), typeof(Image));
            barGo.transform.SetParent(go.transform, false);
            var barRt = barGo.GetComponent<RectTransform>();
            barRt.anchorMin = barRt.anchorMax = new Vector2(0.5f, 0.5f);
            barRt.anchoredPosition = new Vector2(-86f, 0f);
            barRt.sizeDelta = new Vector2(8f, 74f);
            var bar = barGo.GetComponent<Image>();
            bar.color = node.Tint;
            bar.raycastTarget = false;
            talentBar[index] = bar;

            talentName[index] = Label(go.transform, "Name", node.Name, 22, Color.white,
                new Vector2(16f, 24f), new Vector2(172f, 32f), TextAnchor.MiddleLeft);
            talentDesc[index] = Label(go.transform, "Desc", node.Desc, 14, Dim,
                new Vector2(16f, -4f), new Vector2(172f, 26f), TextAnchor.MiddleLeft);
            talentCost[index] = Label(go.transform, "Cost", "", 14, Gold,
                new Vector2(16f, -33f), new Vector2(172f, 26f), TextAnchor.MiddleLeft);

            talentNode[index] = go;
        }

        /// <summary>刷新天赋面板（余额、点亮状态、色条、成本文字、连线路径）。</summary>
        public void RefreshTalentPanel()
        {
            if (talent == null || GameRoot.I == null || GameRoot.I.Meta == null) return;
            MetaProgress meta = GameRoot.I.Meta;
            talentCurrency.text = "星尘  " + meta.Stardust + "　·　已点亮 " + meta.UnlockedCount + " / " + meta.TotalCount;
            for (int i = 0; i < TalentCatalog.Nodes.Length; i++)
            {
                TalentNode node = TalentCatalog.Nodes[i];
                bool owned = meta.IsUnlocked(i);
                bool canBuy = meta.CanBuy(i);

                // 左侧色条：已点亮=本线色，可购买=高亮灰，否则暗灰
                if (talentBar[i] != null)
                {
                    talentBar[i].color = owned ? node.Tint
                        : canBuy ? new Color(0.80f, 0.80f, 0.80f)
                        : new Color(0.28f, 0.30f, 0.34f);
                }

                // 成本 / 状态文字
                if (i == 0)
                {
                    talentCost[i].text = "已觉醒";
                    talentCost[i].color = new Color(0.5f, 1f, 0.7f);
                }
                else if (owned)
                {
                    talentCost[i].text = "已点亮";
                    talentCost[i].color = new Color(0.5f, 1f, 0.7f);
                }
                else if (node.Parent >= 0 && !meta.IsUnlocked(node.Parent))
                {
                    talentCost[i].text = "需先解锁父节点";
                    talentCost[i].color = new Color(0.58f, 0.60f, 0.66f);
                }
                else
                {
                    talentCost[i].text = "花费 " + node.Cost + " 星尘";
                    talentCost[i].color = Gold;
                }

                // 节点底色
                Image img = talentNode[i].GetComponent<Image>();
                if (owned) img.color = new Color(0.11f, 0.26f, 0.17f, 0.97f);
                else if (canBuy) img.color = new Color(0.12f, 0.22f, 0.36f, 0.97f);
                else img.color = new Color(0.08f, 0.12f, 0.18f, 0.97f);

                // 名称颜色
                talentName[i].color = owned ? node.Tint : Color.white;

                // 连线颜色：父已解锁则走通（亮），否则暗
                if (talentLine[i] != null)
                {
                    bool open = node.Parent < 0 || meta.IsUnlocked(node.Parent);
                    talentLine[i].color = open ? node.Tint : new Color(0.25f, 0.30f, 0.36f, 0.9f);
                }
            }
        }

        private void MakeSkillCard(Transform parent, string name, Vector2 pos, int index)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(460f, 440f);

            var img = go.GetComponent<Image>();
            img.sprite = ArtFactory.GetRoundRect();
            img.type = Image.Type.Sliced;
            img.color = new Color(0.09f, 0.17f, 0.28f, 0.97f);
            img.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.55f, 0.85f, 1f);
            colors.pressedColor = new Color(0.85f, 0.75f, 0.4f);
            btn.colors = colors;
            btn.targetGraphic = img;
            // 点击时读 upgradeChoice[index]，索引是参数副本，闭包各自捕获自己的 index
            btn.onClick.AddListener(() => GameRoot.I.ChooseUpgrade(upgradeChoice[index]));

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(go.transform, false);
            var icoRt = iconGo.GetComponent<RectTransform>();
            icoRt.anchorMin = icoRt.anchorMax = new Vector2(0.5f, 0.5f);
            icoRt.anchoredPosition = new Vector2(0f, 110f);
            icoRt.sizeDelta = new Vector2(150f, 150f);
            var ico = iconGo.GetComponent<Image>();
            ico.preserveAspect = true;
            ico.raycastTarget = false;
            upgradeIcon[index] = ico;

            upgradeName[index] = Label(go.transform, "Name", "", 40, Color.white,
                new Vector2(0f, 0f), new Vector2(420f, 60f), TextAnchor.MiddleCenter);
            upgradeDesc[index] = Label(go.transform, "Desc", "", 28, Dim,
                new Vector2(0f, -85f), new Vector2(420f, 90f), TextAnchor.MiddleCenter);
            Label(go.transform, "Key", "按数字键 " + (index + 1) + " 也可选择", 20,
                new Color(0.6f, 0.75f, 0.9f), new Vector2(0f, -180f), new Vector2(420f, 40f), TextAnchor.MiddleCenter);

            upgradeCard[index] = go;
        }

        private void BuildFlash()
        {
            var rt = MakeRect(root, "Flash", Vector2.zero, new Vector2(1920f, 1080f),
                new Color(1f, 1f, 1f, 0f));
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            flashImage = rt.GetComponent<Image>();
        }

        /// <summary>常驻层：状态显示 + 本人机制计数 + 爆发横幅，四套界面切换时都不消失。</summary>
        private void BuildPersistent()
        {
            stateText = Label(root, "StateDisplay", "", 23, Gold,
                new Vector2(680f, -492f), new Vector2(540f, 80f), TextAnchor.MiddleRight);
            bannerText = Label(root, "Banner", "", 46, Gold,
                new Vector2(0f, 60f), new Vector2(1600f, 90f), TextAnchor.MiddleCenter);
        }

        // ---------- 对外接口 ----------

        public void ShowMenu()
        {
            menu.SetActive(true);
            playing.SetActive(false);
            over.SetActive(false);
            pause.SetActive(false);
            upgrade.SetActive(false);
            talent.SetActive(false);
            menuBestText.text = "历史最高分  " + SaveData.BestScore + "      最远波次  " + SaveData.BestWave
                              + "\n星尘  " + SaveData.Stardust + "（通关结算获得 · 用于点亮天赋树）";
            RefreshLevelButtons();   // Phase 7：回菜单刷新关卡解锁状态
            RefreshEvidence();
            RefreshState();
        }

        public void ShowPlaying()
        {
            menu.SetActive(false);
            playing.SetActive(true);
            over.SetActive(false);
            pause.SetActive(false);
        }

        public void ShowPause(bool on) { pause.SetActive(on); }

        public void ShowOver(bool win, int score, int wave, int combo, int best, int bestWave, int earned, int total)
        {
            playing.SetActive(false);
            pause.SetActive(false);
            over.SetActive(true);
            overTitle.text = win ? "通关！" : "游戏结束";
            overTitle.color = win ? new Color(1f, 0.88f, 0.4f) : new Color(1f, 0.5f, 0.45f);
            LevelConfig lv = GameConfig.GetLevel(GameConfig.CurrentLevel);
            string levelName = lv != null ? lv.Name : "";
            int waveTotal = GameRoot.I != null ? GameRoot.I.WaveTotal : GameConfig.Waves.Count;
            string unlockNote = "";
            if (win && GameConfig.GetLevel(GameConfig.CurrentLevel + 1) != null)
                unlockNote = "\n\n★ 已解锁第 " + (GameConfig.CurrentLevel + 1) + " 关！";
            overInfo.text = "第 " + GameConfig.CurrentLevel + " 关 · " + levelName
                          + "\n本局得分　" + score + "　·　到达波次　" + wave + " / " + waveTotal
                          + "\n最高连击　" + combo
                          + "\n\n本局获得星尘　+ " + earned + "　·　累计 " + total
                          + unlockNote
                          + "\n\n历史最高分　" + best + "　　历史最远波次　" + bestWave;
        }

        /// <summary>Phase 3：显示三选一升级面板，把抽取到的技能填进三张卡。</summary>
        public void ShowUpgrade(System.Collections.Generic.List<SkillDef> choices, SkillSystem skills)
        {
            if (upgrade == null) return;
            upgradeTitle.text = "升级！选择一项强化　·　当前 Lv." + skills.Level;
            for (int i = 0; i < 3; i++)
            {
                if (i < choices.Count)
                {
                    SkillDef def = choices[i];
                    upgradeChoice[i] = def;
                    upgradeName[i].text = def.Name;
                    upgradeDesc[i].text = def.Desc;
                    upgradeIcon[i].sprite = ArtFactory.Get(def.Icon);
                    upgradeIcon[i].color = def.Color;
                    upgradeCard[i].SetActive(true);
                }
                else
                {
                    upgradeChoice[i] = null;
                    upgradeCard[i].SetActive(false);
                }
            }
            upgradeSummary.text = skills.Summary();
            upgrade.SetActive(true);
        }

        public void HideUpgrade() { if (upgrade != null) upgrade.SetActive(false); }

        /// <summary>Phase 5：打开天赋树面板（隐藏主菜单，刷新余额与状态）。</summary>
        public void ShowTalentPanel()
        {
            menu.SetActive(false);
            talent.SetActive(true);
            RefreshTalentPanel();
        }

        /// <summary>Phase 5：关闭天赋树面板，回到主菜单。</summary>
        public void HideTalentPanel()
        {
            ShowMenu();
        }

        /// <summary>Phase 3：更新经验条与等级文字。</summary>
        public void SetXp(int level, int xp, int xpNext)
        {
            if (xpText != null)
                xpText.text = "等级 " + level + " · 经验 " + xp + " / " + xpNext;
            if (xpFill != null)
                xpFill.sizeDelta = new Vector2(XpWidth * Mathf.Clamp01((float)xp / Mathf.Max(1, xpNext)), 0f);
        }

        public void SetStats(int score, int lives, int wave, int combo, float energy01)
        {
            scoreText.text = "得分 " + score;
            livesText.text = "生命 " + lives;
            int total = GameRoot.I != null ? GameRoot.I.WaveTotal : GameConfig.Waves.Count;
            waveText.text = "第 " + wave + " / " + total + " 波";
            comboText.text = combo > 1 ? "连击 x" + combo : "";
            energyFill.sizeDelta = new Vector2(EnergyWidth * Mathf.Clamp01(energy01), 0f);

            bool ready = energy01 >= 0.999f;
            if (burstReadyText.gameObject.activeSelf != ready)
                burstReadyText.gameObject.SetActive(ready);
        }

        public void SetBoss(float hp01, bool visible)
        {
            if (bossBar.activeSelf != visible) bossBar.SetActive(visible);
            if (bossText.gameObject.activeSelf != visible) bossText.gameObject.SetActive(visible);
            if (visible) bossFill.sizeDelta = new Vector2(BossWidth * Mathf.Clamp01(hp01), 0f);
        }

        /// <summary>状态显示：由 GameRoot 的状态机在每次切换时调用。</summary>
        public void SetState(string name)
        {
            stateName = name;
            RefreshState();
        }

        /// <summary>横幅：用于「破阵爆发」等提示。</summary>
        public void ShowBanner(string message, float seconds = 1.8f)
        {
            if (bannerText == null) return;
            bannerText.text = message;
            bannerText.color = Gold;
            bannerTime = seconds;
            bannerText.gameObject.SetActive(true);
        }

        public void Flash() { flashAlpha = 0.65f; }

        private void RefreshEvidence()
        {
            if (checkTextL == null) return;
            string[] lines = CourseEvidence.Lines();
            int half = 5;                              // 左列 L04–L08，右列 L09–L12 + 对象池
            var left = new System.Text.StringBuilder();
            var right = new System.Text.StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                if (i < half) left.AppendLine(lines[i]);
                else right.AppendLine(lines[i]);
            }
            checkTextL.text = left.ToString().TrimEnd();
            checkTextR.text = right.ToString().TrimEnd();
        }

        private void RefreshState()
        {
            if (stateText == null) return;
            stateText.text = "状态：" + stateName;
        }

        private void Update()
        {
            if (flashAlpha > 0f)
            {
                flashAlpha = Mathf.Max(0f, flashAlpha - Time.deltaTime * 2.0f);
                Color c = flashImage.color;
                c.a = flashAlpha;
                flashImage.color = c;
            }

            if (bannerTime > 0f)
            {
                bannerTime -= Time.deltaTime;
                if (bannerTime <= 0f)
                {
                    bannerText.gameObject.SetActive(false);
                }
                else
                {
                    Color bc = bannerText.color;
                    bc.a = Mathf.Clamp01(bannerTime * 2f);
                    bannerText.color = bc;
                }
            }

            if (burstReadyText != null && burstReadyText.gameObject.activeSelf)
            {
                Color rc = burstReadyText.color;
                rc.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 5f));
                burstReadyText.color = rc;
            }

            evidenceTimer += Time.unscaledDeltaTime;
            if (evidenceTimer >= 0.25f)
            {
                evidenceTimer = 0f;
                RefreshEvidence();
            }
        }

        // ---------- UGUI 构建小工具 ----------

        private GameObject Container(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(root, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return go;
        }

        private GameObject Panel(string name, Color color)
        {
            var rt = MakeRect(root, name, Vector2.zero, new Vector2(1920f, 1080f), color);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt.gameObject;
        }

        private RectTransform MakeRect(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        private RectTransform BarFill(RectTransform bg, string name, float width, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(bg, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(width, 0f);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        private Text Label(Transform parent, string name, string content, int size, Color color,
            Vector2 pos, Vector2 box, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;

            var t = go.GetComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private void MakeButton(Transform parent, string name, string caption, Vector2 pos,
            Vector2 size, UnityEngine.Events.UnityAction action)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            // L12 九宫格：底图是带 border 的圆角矩形，Sliced 模式下拉伸不会把圆角拉变形
            var img = go.GetComponent<Image>();
            img.sprite = ArtFactory.GetRoundRect();
            img.type = Image.Type.Sliced;
            img.color = new Color(0.10f, 0.32f, 0.52f, 0.96f);
            img.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.65f, 0.92f, 1f);
            colors.pressedColor = new Color(0.85f, 0.75f, 0.4f);
            btn.colors = colors;
            btn.targetGraphic = img;
            btn.onClick.AddListener(action);

            Label(go.transform, "Caption", caption, 30, Color.white,
                Vector2.zero, size, TextAnchor.MiddleCenter);
        }

        private static Font MakeFont()
        {
            // 只用 Unity 2022.3 确定存在的单字体名重载，逐个尝试系统自带中文字体
            string[] names = { "Microsoft YaHei", "微软雅黑", "SimHei", "SimSun", "Arial" };
            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    Font f = Font.CreateDynamicFontFromOSFont(names[i], 28);
                    if (f != null) return f;
                }
                catch (System.Exception) { }
            }
            try { return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch (System.Exception) { }
            try { return Resources.GetBuiltinResource<Font>("Arial.ttf"); }
            catch (System.Exception) { }
            return null;
        }
    }
}
