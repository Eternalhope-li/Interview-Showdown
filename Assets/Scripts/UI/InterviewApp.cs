using System;
using System.Collections;
using System.Collections.Generic;
using InterviewSimulator.Core;
using InterviewSimulator.Persistence;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace InterviewSimulator.UI
{
    public sealed partial class InterviewApp : MonoBehaviour
    {
        private const float BaseCanvasWidth = 1440f;
        private const float CanvasHeight = 900f;
        private const float ResumePaperX = -10f;
        private const float ResumePaperY = 418f;
        private const float ResumePaperWidth = 488f;
        private const float ResumePaperHeight = 720f;
        private const float ResumeDisplayScale = 0.60f;
        private const string SettingsOverlayName = "SettingsOverlay";
        private const string JobPoolOverlayName = "JobPoolOverlay";

        private Canvas canvas;
        private CanvasScaler canvasScaler;
        private RectTransform canvasBackdrop;
        private RectTransform screenRoot;
        private RectTransform heroFrame;
        private Font font;
        private Sprite heroSprite;
        private Sprite interviewBackdropSprite;
        private Sprite resultBackdropSprite;
        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();
        private readonly InterviewGameCore core = new InterviewGameCore();
        private EndingData ending;
        private ResumeData resume;
        private string previousResumeId = "";
        private int currentLevelIndex = -1;
        private CampaignLevelDefinition currentLevel;
        private int selectedCampaignChapter;
        private int currentRunSeed;
        private bool currentRunPassed;
        private readonly Dictionary<string, string> lastPaperSignatures = new Dictionary<string, string>();
        private bool evidenceGuardEnabled = true;
        private readonly List<AnswerKind> answerOrder = new List<AnswerKind>();
        private string lastAnswerOrderSignature = "";
        private readonly List<FollowUpData> followUpOrder = new List<FollowUpData>();
        private string lastFollowUpOrderSignature = "";
        private string lastInterviewerReactionKey = "";
        private bool initialized;
        private bool transitionBusy;
        private bool cardPlayBusy;
        private bool deferCardRender;
        private int stageRevision;
        private float inputUnlockAt;
        private float canvasWidth = BaseCanvasWidth;
        private float fullCanvasWidth = BaseCanvasWidth;
        private int layoutScreenWidth;
        private int layoutScreenHeight;
        private Rect layoutSafeArea;

        private float CanvasWidth
        {
            get { return canvasWidth; }
        }

        private static bool IsMobileLayout
        {
            get
            {
                return Application.platform == RuntimePlatform.Android ||
                       Application.isMobilePlatform;
            }
        }

        private sealed class FlightSpark
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Vector2 Offset;
            public float Phase;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindObjectOfType<InterviewApp>() != null)
            {
                return;
            }
            GameObject host = new GameObject("InterviewSimulator");
            host.AddComponent<InterviewApp>();
        }

        private void Awake()
        {
            Application.runInBackground = false;
            Initialize();
        }

        private void Update()
        {
            if (screenRoot == null)
            {
                return;
            }
            HandleViewportChange();
            if (!Input.GetKeyDown(KeyCode.Escape))
            {
                return;
            }
            Transform resetConfirm = screenRoot.Find(ResetConfirmOverlayName);
            if (resetConfirm != null)
            {
                CloseResetConfirm();
                return;
            }
            Transform exitRunConfirm = screenRoot.Find(ExitRunConfirmOverlayName);
            if (exitRunConfirm != null)
            {
                CloseExitRunConfirm();
                return;
            }
            Transform jobPool = screenRoot.Find(JobPoolOverlayName);
            if (jobPool != null)
            {
                CloseJobPool();
                return;
            }
            Transform settings = screenRoot.Find(SettingsOverlayName);
            if (settings != null)
            {
                CloseSettings();
                return;
            }
            if (!InputReady())
            {
                return;
            }
            Transform deckArchive = screenRoot.Find("DeckArchiveOverlay");
            if (deckArchive != null)
            {
                Destroy(deckArchive.gameObject);
                inputUnlockAt = Time.unscaledTime + 0.08f;
                return;
            }
            if (screenRoot.Find("CampaignHeader") != null)
            {
                ShowTitle();
                return;
            }
            bool inRun = screenRoot.Find("InterviewPanel") != null ||
                         screenRoot.Find("ResumeIntroOverlay") != null ||
                         screenRoot.Find("ResultHeader") != null;
            if (!inRun)
            {
                return;
            }
            if (screenRoot.Find("ResultHeader") != null)
            {
                if (currentLevel == null)
                {
                    ShowTitle();
                }
                else
                {
                    ShowCampaign();
                }
                return;
            }
            TryOpenExitRunConfirm();
        }

        private static Font LoadApplicationFont()
        {
            Font bundled = Resources.Load<Font>("Fonts/NotoSansCJKsc-Regular");
            if (bundled != null)
            {
                return bundled;
            }
            return Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "SimHei", "Arial" },
                32);
        }

        private static Font LoadApplicationBoldFont()
        {
            return Resources.Load<Font>("Fonts/NotoSansCJKsc-Bold");
        }

        private void Initialize()
        {
            if (initialized)
            {
                return;
            }
            initialized = true;
            InitializeProfileStore();
            LoadSettings();
            ApplySettings();
            font = LoadApplicationFont();
            UiFactory.RegisterFontPair(font, LoadApplicationBoldFont());
            heroSprite = LoadSprite("hero_steam_title");
            interviewBackdropSprite = LoadSprite("stage_interview_clean");
            resultBackdropSprite = LoadSprite("stage_steam_result");
            RefreshCanvasMetrics();
            BuildCanvas();
            EnsureEventSystem();
            selectedCampaignChapter = Mathf.Clamp(GetCampaignCleared() + 1, 0, CampaignRules.TotalLevels - 1) /
                                      CampaignRules.LevelsPerChapter;
            ShowTitle();
        }

        private void BuildCanvas()
        {
            GameObject canvasObject = new GameObject("Canvas", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 0;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(fullCanvasWidth, CanvasHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasScaler = scaler;
            canvasObject.AddComponent<GraphicRaycaster>();
        }

        private static void EnsureEventSystem()
        {
            EventSystem existing = FindObjectOfType<EventSystem>();
            if (existing != null)
            {
                return;
            }
            GameObject eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<StandaloneInputModule>();
        }

        private void ClearScreen()
        {
            RefreshCanvasMetrics();
            if (canvasScaler != null)
            {
                canvasScaler.referenceResolution = new Vector2(fullCanvasWidth, CanvasHeight);
            }
            stageRevision += 1;
            cardPlayBusy = false;
            deferCardRender = false;
            if (screenRoot != null)
            {
                Destroy(screenRoot.gameObject);
            }
            if (canvasBackdrop != null)
            {
                Destroy(canvasBackdrop.gameObject);
            }
            if (heroFrame != null)
            {
                Destroy(heroFrame.gameObject);
                heroFrame = null;
            }

            canvasBackdrop = UiFactory.Stretch(canvas.transform, "CanvasBackdrop");
            canvasBackdrop.gameObject.AddComponent<Image>().color = UiFactory.Night;

            // Height stays at the 900-unit art scale. Wide phones gain real horizontal
            // layout space instead of showing a small centered desktop rectangle.
            screenRoot = UiFactory.CreateRect(canvas.transform, "Screen");
            float safeLeft = layoutSafeArea.width > 0f
                ? Mathf.Clamp01(layoutSafeArea.xMin / Mathf.Max(1, layoutScreenWidth))
                : 0f;
            float safeRight = layoutSafeArea.width > 0f
                ? Mathf.Clamp01(layoutSafeArea.xMax / Mathf.Max(1, layoutScreenWidth))
                : 1f;
            screenRoot.anchorMin = new Vector2(safeLeft, 0f);
            screenRoot.anchorMax = new Vector2(safeRight, 1f);
            screenRoot.offsetMin = Vector2.zero;
            screenRoot.offsetMax = Vector2.zero;
            inputUnlockAt = Time.unscaledTime + 0.35f;
        }

        private void RefreshCanvasMetrics()
        {
            layoutScreenWidth = Mathf.Max(1, Screen.width);
            layoutScreenHeight = Mathf.Max(1, Screen.height);
            layoutSafeArea = Screen.safeArea;
            if (layoutSafeArea.width <= 0f || layoutSafeArea.height <= 0f)
            {
                layoutSafeArea = new Rect(0f, 0f, layoutScreenWidth, layoutScreenHeight);
            }

            float aspect = (float)layoutScreenWidth / layoutScreenHeight;
            fullCanvasWidth = Mathf.Max(BaseCanvasWidth, CanvasHeight * aspect);
            float leftSafe = Mathf.Clamp01(layoutSafeArea.xMin / layoutScreenWidth) * fullCanvasWidth;
            float rightSafe = (1f - Mathf.Clamp01(layoutSafeArea.xMax / layoutScreenWidth)) * fullCanvasWidth;
            canvasWidth = Mathf.Max(1200f, fullCanvasWidth - leftSafe - rightSafe);
        }

        private bool ViewportChanged()
        {
            int width = Mathf.Max(1, Screen.width);
            int height = Mathf.Max(1, Screen.height);
            Rect safe = Screen.safeArea;
            return width != layoutScreenWidth ||
                   height != layoutScreenHeight ||
                   Mathf.Abs(safe.xMin - layoutSafeArea.xMin) > 0.5f ||
                   Mathf.Abs(safe.yMin - layoutSafeArea.yMin) > 0.5f ||
                   Mathf.Abs(safe.xMax - layoutSafeArea.xMax) > 0.5f ||
                   Mathf.Abs(safe.yMax - layoutSafeArea.yMax) > 0.5f;
        }

        private void HandleViewportChange()
        {
            if (!ViewportChanged() || transitionBusy || cardPlayBusy)
            {
                return;
            }
            if (screenRoot.Find(SettingsOverlayName) != null ||
                screenRoot.Find(JobPoolOverlayName) != null ||
                screenRoot.Find(ResetConfirmOverlayName) != null ||
                screenRoot.Find(ExitRunConfirmOverlayName) != null)
            {
                return;
            }

            if (screenRoot.Find("ResumeIntroOverlay") != null)
            {
                ShowResumeReveal();
            }
            else if (screenRoot.Find("InterviewPanel") != null)
            {
                RenderInterview();
            }
            else if (screenRoot.Find("ResultHeader") != null)
            {
                RenderResult();
            }
            else if (screenRoot.Find("CampaignHeader") != null)
            {
                ShowCampaign();
            }
            else
            {
                ShowTitle();
            }
        }

        private void SetCanvasBackdrop(Color color)
        {
            canvasBackdrop.GetComponent<Image>().color = color;
        }

        private static Sprite LoadSprite(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            Sprite cached;
            if (SpriteCache.TryGetValue(name, out cached))
            {
                return cached;
            }

            Texture2D texture = Resources.Load<Texture2D>("Art/Seedream/" + name);
            if (texture == null)
            {
                Debug.LogWarning("Missing Seedream texture: Resources/Art/Seedream/" + name);
                return null;
            }

            // Create the sprite at runtime so the project does not depend on per-file import settings.
            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                100f);
            sprite.name = name;
            SpriteCache[name] = sprite;
            return sprite;
        }

        private static Sprite LoadSpriteCrop(string name, float normalizedX, float normalizedY, float normalizedWidth, float normalizedHeight)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            string cacheKey = name + "|crop|" + normalizedX.ToString("F4") + "|" + normalizedY.ToString("F4") + "|" +
                              normalizedWidth.ToString("F4") + "|" + normalizedHeight.ToString("F4");
            Sprite cached;
            if (SpriteCache.TryGetValue(cacheKey, out cached))
            {
                return cached;
            }

            Texture2D texture = Resources.Load<Texture2D>("Art/Seedream/" + name);
            if (texture == null)
            {
                Debug.LogWarning("Missing Seedream texture: Resources/Art/Seedream/" + name);
                return null;
            }

            Rect crop = new Rect(
                texture.width * normalizedX,
                texture.height * normalizedY,
                texture.width * normalizedWidth,
                texture.height * normalizedHeight);
            Sprite sprite = Sprite.Create(texture, crop, new Vector2(0.5f, 0.5f), 100f);
            sprite.name = cacheKey;
            SpriteCache[cacheKey] = sprite;
            return sprite;
        }

        private void ShowTitle()
        {
            StopAllCoroutines();
            transitionBusy = false;
            UiAudioBus.PlayMusic(UiMusicMode.Lobby);
            ClearScreen();
            SetCanvasBackdrop(UiFactory.Night);
            AddEnvelopeArt(canvas.transform, "HeroArt", heroSprite, new Color(1f, 1f, 1f, 1f));
            Canvas heroIsolation = heroFrame.gameObject.AddComponent<Canvas>();
            heroIsolation.overrideSorting = false;
            heroIsolation.additionalShaderChannels = AdditionalCanvasShaderChannels.None;
            CanvasGroup heroGroup = heroFrame.gameObject.AddComponent<CanvasGroup>();
            heroGroup.interactable = false;
            heroGroup.blocksRaycasts = false;
            RectTransform heroArt = heroFrame.Find("HeroArt") as RectTransform;
            TitleHeroMotion heroMotion = heroFrame.gameObject.AddComponent<TitleHeroMotion>();
            heroMotion.Bind(heroArt, heroGroup);

            UiFactory.GradientImage(screenRoot, "TopTone", 0f, 0f, CanvasWidth, 170f, UiFactory.WithAlpha(UiFactory.Night, 0.34f), UiFactory.WithAlpha(UiFactory.Night, 0f), false);
            UiFactory.GradientImage(screenRoot, "BottomTone", 0f, 670f, CanvasWidth, 230f, UiFactory.WithAlpha(UiFactory.Night, 0f), UiFactory.WithAlpha(UiFactory.Night, 0.55f), false);
            UiFactory.GradientImage(screenRoot, "RightTone", CanvasWidth - 380f, 0f, 380f, CanvasHeight, UiFactory.WithAlpha(UiFactory.Night, 0f), UiFactory.WithAlpha(UiFactory.Night, 0.18f), true);

            UiFactory.Image(screenRoot, "TitleTopRail", 48f, 34f, CanvasWidth - 96f, 2f, UiFactory.WithAlpha(UiFactory.White, 0.58f));
            UiFactory.Panel(screenRoot, "TitleTopMark", 48f, 27f, 10f, 16f, UiFactory.Amber, null, 0f, false, 0f, 2f);
            UiFactory.Text(screenRoot, "TitleTopMeta", "INTERVIEW SIMULATOR  //  SEASON ONE", 70f, 22f, 470f, 26f, 11, UiFactory.White, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            AddTextShadow(screenRoot.Find("TitleTopMeta").GetComponent<Text>(), UiFactory.WithAlpha(UiFactory.Night, 0.9f), new Vector2(1f, -1f));
            UiFactory.Text(screenRoot, "TitleTopInput", "单人策略  ·  卡牌博弈  ·  自动存档", CanvasWidth - 430f, 22f, 382f, 26f, 11, UiFactory.White, font, TextAnchor.MiddleRight, FontStyle.Bold);
            AddTextShadow(screenRoot.Find("TitleTopInput").GetComponent<Text>(), UiFactory.WithAlpha(UiFactory.Night, 0.9f), new Vector2(1f, -1f));

            RectTransform dossierBack = UiFactory.CutPanel(
                screenRoot,
                "DossierBack",
                28f,
                84f,
                666f,
                744f,
                UiFactory.WithAlpha(UiFactory.Night, 0.46f),
                null,
                0f,
                false,
                0f,
                32);
            RectTransform dossier = UiFactory.CutPanel(
                screenRoot,
                "TitleDossier",
                42f,
                68f,
                662f,
                744f,
                UiFactory.Paper,
                UiFactory.Ink,
                4f,
                true,
                10f,
                32);

            UiFactory.Image(dossier, "DossierCrimson", 0f, 0f, 12f, 126f, UiFactory.Crimson);
            UiFactory.Image(dossier, "DossierGold", 0f, 126f, 12f, 618f, UiFactory.Amber);
            UiFactory.Text(dossier, "Kicker", "职场表达博弈  /  RESUME SURVIVAL", 31f, 20f, 455f, 24f, 12, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(dossier, "CaseNumber", "CASE  00", 538f, 20f, 94f, 24f, 10, UiFactory.InkSoft, font, TextAnchor.MiddleRight, FontStyle.Bold);

            Text titleA = UiFactory.Text(dossier, "TitleInterview", "面试", 24f, 48f, 210f, 112f, 94, UiFactory.Crimson, font, TextAnchor.MiddleLeft, FontStyle.Bold, 0.92f);
            Shadow titleAShadow = titleA.gameObject.AddComponent<Shadow>();
            titleAShadow.effectColor = UiFactory.Ink;
            titleAShadow.effectDistance = new Vector2(6f, -7f);
            titleA.gameObject.AddComponent<Outline>().effectColor = UiFactory.Ink;
            titleA.gameObject.GetComponent<Outline>().effectDistance = new Vector2(1.5f, -1.5f);
            Text titleB = UiFactory.Text(dossier, "TitleSimulator", "模拟器", 224f, 50f, 410f, 110f, 90, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold, 0.92f);
            Shadow titleBShadow = titleB.gameObject.AddComponent<Shadow>();
            titleBShadow.effectColor = UiFactory.Amber;
            titleBShadow.effectDistance = new Vector2(7f, -8f);
            titleB.gameObject.AddComponent<Outline>().effectColor = UiFactory.Ink;
            titleB.gameObject.GetComponent<Outline>().effectDistance = new Vector2(1.5f, -1.5f);

            UiFactory.Text(dossier, "Wordmark", "R E S U M E   /   S U R V I V A L", 31f, 157f, 520f, 22f, 11, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Image(dossier, "TitleRule", 30f, 183f, 594f, 4f, UiFactory.Ink);
            UiFactory.Image(dossier, "TitleRuleAccent", 30f, 183f, 128f, 4f, UiFactory.Crimson);
            UiFactory.Text(dossier, "Tagline", "同一份经历，不同命运。", 29f, 199f, 590f, 42f, 26, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(
                dossier,
                "Lead",
                "随机抽到一份履历。用卡牌组织回答，在追问与矛盾之间守住可信度，拿到录用。",
                30f,
                241f,
                590f,
                46f,
                14,
                UiFactory.InkSoft,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Normal,
                1.12f);

            RectTransform brief = UiFactory.CutPanel(dossier, "TitleBrief", 28f, 299f, 596f, 88f, UiFactory.Steel, UiFactory.Ink, 2f, true, 4f, 18);
            string[] numbers = { "05", "60", "144", "07" };
            string[] labels = { "随机简历", "随机题库", "战役关卡", "录用结局" };
            float[] widths = { 132f, 142f, 154f, 140f };
            float featureX = 18f;
            for (int i = 0; i < numbers.Length; i++)
            {
                UiFactory.Text(brief, "FeatureNumber" + i, numbers[i], featureX, 10f, widths[i], 35f, 28, UiFactory.White, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiFactory.Text(brief, "FeatureLabel" + i, labels[i], featureX + 2f, 51f, widths[i], 20f, 10, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                if (i < numbers.Length - 1)
                {
                    UiFactory.Image(brief, "BriefRule" + i, featureX + widths[i] - 15f, 17f, 1.5f, 53f, UiFactory.WithAlpha(UiFactory.White, 0.24f));
                }
                featureX += widths[i];
            }

            Button startButton = UiFactory.CutButton(
                dossier,
                "StartButton",
                "开始游戏   /   PLAY",
                28f,
                418f,
                394f,
                80f,
                UiFactory.Crimson,
                UiFactory.White,
                font,
                StartGame,
                24,
                true,
                UiFactory.Ink,
                TextAnchor.MiddleCenter,
                22);
            Button quickButton = UiFactory.CutButton(
                dossier,
                "QuickButton",
                "快速面试",
                432f,
                424f,
                192f,
                68f,
                UiFactory.SteelLight,
                UiFactory.White,
                font,
                StartQuickGame,
                16,
                true,
                UiFactory.Ink,
                TextAnchor.MiddleCenter,
                18);
            UiFactory.Text(dossier, "StartHint", "立即进入一局随机面试", 432f, 500f, 192f, 22f, 11, UiFactory.InkSoft, font, TextAnchor.MiddleCenter, FontStyle.Bold);

            int seen = GetSeenEndings().Count;
            int clearedCount = Mathf.Clamp(GetCampaignCleared() + 1, 0, CampaignRules.TotalLevels);
            int campaignBest = Profile.CampaignBestOffer;
            RectTransform progress = UiFactory.CutPanel(dossier, "TitleProgress", 28f, 560f, 596f, 88f, UiFactory.Night, UiFactory.Ink, 2f, true, 5f, 18);
            UiFactory.Text(progress, "ProgressLabel", "战役进度", 18f, 11f, 112f, 20f, 10, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(progress, "RecordCount", clearedCount.ToString("000") + "/144", 18f, 31f, 144f, 38f, 25, UiFactory.Amber, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Image(progress, "ProgressRule", 166f, 16f, 1.5f, 54f, UiFactory.WithAlpha(UiFactory.White, 0.24f));
            string record = campaignBest > 0 ? "最高录用值  " + campaignBest : "尚未通关战役关卡";
            UiFactory.Text(progress, "RecordLabelTop", "结局档案  " + seen.ToString("00") + "/07", 186f, 13f, 188f, 20f, 10, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(progress, "RecordLabel", record, 186f, 37f, 190f, 28f, 14, UiFactory.White, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Button(progress, "ResetRecords", "重置", 382f, 28f, 58f, 34f, UiFactory.Paper, UiFactory.Ink, font, TryOpenResetConfirm, 10, false, UiFactory.Ink, TextAnchor.MiddleCenter, 9f);
            UiFactory.Button(progress, "TitleSettings", "设置", 446f, 28f, 58f, 34f, UiFactory.SteelLight, UiFactory.White, font, TryOpenSettings, 10, false, UiFactory.Ink, TextAnchor.MiddleCenter, 9f);
            UiFactory.Button(progress, "TitleExit", "退出", 510f, 28f, 58f, 34f, UiFactory.Crimson, UiFactory.White, font, ExitApplication, 10, false, UiFactory.Ink, TextAnchor.MiddleCenter, 9f);

            UiFactory.Image(dossier, "FooterRule", 30f, 674f, 594f, 1.5f, UiFactory.WithAlpha(UiFactory.Ink, 0.2f));
            UiFactory.CutButton(
                dossier,
                "RolePool",
                "岗位目录   ·   " + JobCatalog.TotalJobs + " 个方向   /   查看岗位池  →",
                30f,
                682f,
                594f,
                36f,
                UiFactory.SkyPale,
                UiFactory.Ink,
                font,
                TryOpenJobPool,
                11,
                false,
                UiFactory.Ink,
                TextAnchor.MiddleLeft,
                10);

            UiFactory.Reveal((RectTransform)dossier.parent, 0.04f, new Vector2(-26f, 0f), 0.38f);

            RectTransform seasonTag = UiFactory.CutPanel(screenRoot, "SeasonTag", CanvasWidth - 250f, 62f, 180f, 54f, UiFactory.Crimson, UiFactory.Ink, 3f, true, 6f, 14);
            seasonTag.localEulerAngles = new Vector3(0f, 0f, 2.5f);
            UiFactory.Text(seasonTag, "SeasonTagText", "INTERVIEW  /  01", 0f, 0f, 180f, 54f, 12, UiFactory.White, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Reveal((RectTransform)seasonTag.parent, 0.24f, new Vector2(12f, 0f), 0.34f);

            RectTransform prompt = UiFactory.CutPanel(screenRoot, "TitlePrompt", CanvasWidth - 264f, 790f, 194f, 62f, UiFactory.Paper, UiFactory.Ink, 3f, true, 7f, 16);
            UiFactory.Image(prompt, "PromptAccent", 0f, 0f, 8f, 62f, UiFactory.Amber);
            UiFactory.Text(prompt, "PromptMain", "下一位候选人", 22f, 9f, 160f, 24f, 12, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(prompt, "PromptName", "就是你了。", 22f, 30f, 160f, 26f, 18, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Reveal((RectTransform)prompt.parent, 0.30f, new Vector2(18f, 0f), 0.36f);

            UiFactory.Image(screenRoot, "TitleCornerRed", 0f, 0f, 10f, CanvasHeight, UiFactory.Crimson);
            UiFactory.Text(screenRoot, "BuildMark", "01  //  INTERVIEW SEASON", CanvasWidth - 360f, 858f, 300f, 22f, 10, UiFactory.WithAlpha(UiFactory.White, 0.86f), font, TextAnchor.MiddleRight, FontStyle.Bold);
            AddTextShadow(screenRoot.Find("BuildMark").GetComponent<Text>(), UiFactory.WithAlpha(UiFactory.Night, 0.9f), new Vector2(1f, -1f));
        }

        private void StartGame()
        {
            if (!InputReady())
            {
                return;
            }
            selectedCampaignChapter = Mathf.Clamp(
                GetCampaignCleared() + 1,
                0,
                CampaignRules.TotalLevels - 1) / CampaignRules.LevelsPerChapter;
            ShowCampaign();
        }

        private void StartQuickGame()
        {
            if (!InputReady())
            {
                return;
            }
            currentLevel = null;
            currentLevelIndex = -1;
            currentRunSeed = MakeRunSeed(0);
            BeginPreparedRun(CampaignRules.CreateQuickSettings(currentRunSeed));
        }

        private void ExitApplication()
        {
            if (!InputReady())
            {
                return;
            }
            SaveSettings();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void StartNewGameFromResult()
        {
            if (transitionBusy || !InputReady())
            {
                return;
            }
            if (currentLevelIndex >= 0)
            {
                if (currentRunPassed && currentLevelIndex >= CampaignRules.TotalLevels - 1)
                {
                    ShowCampaign();
                    return;
                }
                StartCampaignLevelInternal(currentRunPassed ? currentLevelIndex + 1 : currentLevelIndex);
                return;
            }
            currentRunSeed = MakeRunSeed(0);
            BeginPreparedRun(CampaignRules.CreateQuickSettings(currentRunSeed));
        }

        private void ShowCampaign()
        {
            StopAllCoroutines();
            transitionBusy = false;
            UiAudioBus.PlayMusic(UiMusicMode.Lobby);
            ClearScreen();
            SetCanvasBackdrop(UiFactory.Sky);
            AddEnvelopeArt(canvas.transform, "CampaignStage", interviewBackdropSprite, Color.white);
            UiFactory.Image(screenRoot, "CampaignWash", 0f, 0f, CanvasWidth, CanvasHeight, UiFactory.WithAlpha(UiFactory.SkyPale, 0.24f));
            UiFactory.GradientImage(screenRoot, "CampaignLeftFilm", 0f, 0f, 610f, CanvasHeight, UiFactory.WithAlpha(UiFactory.SkyPale, 0.9f), UiFactory.WithAlpha(UiFactory.SkyPale, 0f), true);
            UiFactory.GradientImage(screenRoot, "CampaignBottomFilm", 0f, 720f, CanvasWidth, 180f, UiFactory.WithAlpha(UiFactory.Steel, 0.24f), UiFactory.WithAlpha(UiFactory.Steel, 0f), false);

            RectTransform header = UiFactory.Panel(screenRoot, "CampaignHeader", 0f, 0f, CanvasWidth, 58f, UiFactory.Steel, UiFactory.Ink, 3f, true, 4f, 0f);
            UiFactory.Image(header, "CampaignHeaderRule", 0f, 55f, CanvasWidth, 3f, UiFactory.Ink);
            UiFactory.Image(header, "CampaignHeaderTick", 0f, 0f, 154f, 7f, UiFactory.Amber);
            AddBrand(header, 24f, 9f, true, true);
            UiFactory.Text(header, "CampaignHeaderTitle", "职业战役  /  CAMPAIGN", 340f, 15f, 310f, 28f, 15, UiFactory.White, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            int cleared = GetCampaignCleared();
            int clearedCount = Mathf.Clamp(cleared + 1, 0, CampaignRules.TotalLevels);
            UiFactory.Text(header, "CampaignHeaderProgress", "已通关 " + clearedCount.ToString("000") + " / " + CampaignRules.TotalLevels, 830f, 15f, 240f, 28f, 13, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Button(header, "CampaignSettings", "设置", CanvasWidth - 336f, 8f, 112f, 36f, UiFactory.WithAlpha(UiFactory.Night, 0.72f), UiFactory.White, font, TryOpenSettings, 11, false, UiFactory.WithAlpha(UiFactory.Ice, 0.55f), TextAnchor.MiddleCenter, 12f);
            UiFactory.Button(header, "CampaignHome", "← 返回首页", CanvasWidth - 204f, 8f, 176f, 36f, UiFactory.Paper, UiFactory.Ink, font, ShowTitle, 11, true, UiFactory.Ink, TextAnchor.MiddleCenter, 12f);

            float campaignHeroWidth = CanvasWidth - 72f;
            RectTransform hero = UiFactory.CutPanel(screenRoot, "CampaignHero", 36f, 76f, campaignHeroWidth, 130f, UiFactory.Steel, UiFactory.Ink, 3f, true, 8f, 24);
            UiFactory.Image(hero, "HeroAccent", 0f, 0f, 9f, 128f, UiFactory.Amber);
            UiFactory.Text(hero, "HeroKicker", "12 CHAPTERS  //  144 INTERVIEWS  //  ONE RESUME AT A TIME", 28f, 12f, 720f, 22f, 10, UiFactory.Amber, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(hero, "HeroHeadline", "从实习试炼，一路打到 Offer 决战", 26f, 34f, 780f, 46f, 30, UiFactory.White, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(hero, "HeroLead", "每关从 12 题中随机抽 8 题。章节越高，面试官越严，难度还会在本关上下随机波动。", 28f, 82f, 820f, 30f, 13, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            float heroProgressX = campaignHeroWidth - 364f;
            UiFactory.Text(hero, "HeroProgressLabel", "总战役进度", heroProgressX, 16f, 170f, 24f, 12, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(hero, "HeroProgressValue", clearedCount.ToString("000") + " / 144", heroProgressX + 146f, 6f, 190f, 44f, 29, UiFactory.White, font, TextAnchor.MiddleRight, FontStyle.Bold);
            UiFactory.Image(hero, "HeroProgressTrack", heroProgressX, 58f, 334f, 13f, UiFactory.WithAlpha(UiFactory.Night, 0.52f));
            float ratio = CampaignRules.CompletionRatio(clearedCount);
            if (ratio > 0f)
            {
                UiFactory.Image(hero, "HeroProgressFill", heroProgressX, 58f, Mathf.Max(8f, 334f * ratio), 13f, UiFactory.Amber);
            }
            string chapterBand = cleared < 0
                ? "当前目标：完成 C01-L01 实习试炼"
                : cleared >= CampaignRules.TotalLevels - 1
                    ? "全部 144 关已通关，可继续重玩刷新最佳录用值"
                    : "下一目标：" + CampaignRules.GetLevel(cleared + 1).Id + " · " + CampaignRules.GetLevel(cleared + 1).Title;
            UiFactory.Text(hero, "HeroNext", chapterBand, heroProgressX, 84f, 334f, 26f, 11, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Reveal((RectTransform)hero.parent, 0.02f, new Vector2(0f, 16f), 0.32f);

            selectedCampaignChapter = Mathf.Clamp(selectedCampaignChapter, 0, CampaignRules.ChapterCount - 1);
            float chapterGap = 14f;
            float chapterWidth = (CanvasWidth - 72f - chapterGap * 5f) / 6f;
            for (int chapter = 0; chapter < CampaignRules.ChapterCount; chapter++)
            {
                int chapterIndex = chapter;
                bool selected = chapter == selectedCampaignChapter;
                int chapterCleared = CountClearedInChapter(chapter, cleared);
                float x = 36f + (chapter % 6) * (chapterWidth + chapterGap);
                float y = 220f + (chapter / 6) * 68f;
                Color tabFill = selected ? UiFactory.Crimson : UiFactory.Paper;
                Color tabText = selected ? UiFactory.White : UiFactory.Ink;
                RectTransform tab = UiFactory.CutPanel(
                    screenRoot,
                    "ChapterTab" + (chapter + 1),
                    x,
                    y,
                    chapterWidth,
                    60f,
                    tabFill,
                    UiFactory.Ink,
                    3f,
                    true,
                    4f,
                    15);
                UiFactory.Image(tab, "TabRail" + chapter, 0f, 0f, 6f, 58f, selected ? UiFactory.Amber : UiFactory.Blue);
                UiFactory.Text(tab, "TabIndex" + chapter, "CHAPTER " + (chapter + 1).ToString("00"), 18f, 8f, chapterWidth - 76f, 18f, 9, selected ? UiFactory.Ice : UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiFactory.Text(tab, "TabTitle" + chapter, CampaignRules.GetChapterTitle(chapter + 1), 18f, 27f, chapterWidth - 74f, 26f, 16, tabText, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiFactory.Text(tab, "TabProgress" + chapter, chapterCleared.ToString("00") + "/12", chapterWidth - 62f, 28f, 48f, 22f, 11, selected ? UiFactory.Amber : UiFactory.InkSoft, font, TextAnchor.MiddleRight, FontStyle.Bold);
                if (!selected)
                {
                    MakePanelClickable(tab, delegate
                    {
                        if (!InputReady())
                        {
                            return;
                        }
                        selectedCampaignChapter = chapterIndex;
                        ShowCampaign();
                    }, true);
                }
            }

            int unlockedIndex = Mathf.Min(CampaignRules.TotalLevels - 1, cleared + 1);
            int firstLevel = selectedCampaignChapter * CampaignRules.LevelsPerChapter;
            // Eight campaign stages read best as two balanced rows on every
            // landscape aspect ratio. Six columns left the second row stranded.
            const int levelColumns = 4;
            float levelGap = 14f;
            float levelAreaWidth = CanvasWidth - 72f;
            float levelCardWidth = Mathf.Min(
                360f,
                (levelAreaWidth - levelGap * (levelColumns - 1)) / levelColumns);
            float levelGridWidth = levelColumns * levelCardWidth + levelGap * (levelColumns - 1);
            float levelGridX = (CanvasWidth - levelGridWidth) * 0.5f;
            for (int slot = 0; slot < CampaignRules.LevelsPerChapter; slot++)
            {
                int levelIndex = firstLevel + slot;
                int clickableIndex = levelIndex;
                CampaignLevelDefinition level = CampaignRules.GetLevel(levelIndex);
                bool clearedLevel = levelIndex <= cleared;
                bool unlockedLevel = levelIndex <= unlockedIndex;
                bool nextLevel = levelIndex == unlockedIndex && clearedLevel == false;
                int bestOffer = GetLevelBestOffer(level);
                float x = levelGridX + (slot % levelColumns) * (levelCardWidth + levelGap);
                float y = 364f + (slot / levelColumns) * 158f;
                Color cardFill = clearedLevel
                    ? UiFactory.Paper
                    : unlockedLevel
                        ? UiFactory.White
                        : Color.Lerp(UiFactory.Paper, UiFactory.Steel, 0.28f);
                Color cardText = unlockedLevel ? UiFactory.Ink : UiFactory.InkSoft;
                RectTransform card = UiFactory.CutPanel(
                    screenRoot,
                    "LevelCard_" + level.Id,
                    x,
                    y,
                    levelCardWidth,
                    144f,
                    cardFill,
                    UiFactory.Ink,
                    3f,
                    true,
                    6f,
                    18);
                UiFactory.Image(card, "LevelRail_" + level.Id, 0f, 0f, 7f, 142f, clearedLevel ? UiFactory.Lime : unlockedLevel ? UiFactory.Crimson : UiFactory.Muted);
                UiFactory.Text(card, "LevelCode_" + level.Id, level.Id, 18f, 9f, 92f, 20f, 10, unlockedLevel ? UiFactory.RedDark : UiFactory.Muted, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                Text levelRole = UiFactory.Text(card, "LevelRole_" + level.Id, level.JobTitle, 104f, 9f, Mathf.Max(54f, levelCardWidth - 218f), 20f, 9, unlockedLevel ? UiFactory.Blue : UiFactory.Muted, font, TextAnchor.MiddleRight, FontStyle.Bold);
                levelRole.resizeTextForBestFit = true;
                levelRole.resizeTextMinSize = 7;
                levelRole.resizeTextMaxSize = 9;
                string stageName = level.Title;
                int separator = stageName.LastIndexOf('·');
                if (separator >= 0)
                {
                    stageName = stageName.Substring(separator + 1).Trim();
                }
                Text levelName = UiFactory.Text(card, "LevelName_" + level.Id, stageName, 18f, 28f, Mathf.Max(150f, levelCardWidth - 110f), 34f, levelCardWidth < 286f ? 20 : 22, cardText, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                levelName.resizeTextForBestFit = true;
                levelName.resizeTextMinSize = 17;
                levelName.resizeTextMaxSize = levelCardWidth < 286f ? 20 : 22;
                RectTransform difficultyBadge = UiFactory.CutPanel(
                    card,
                    "LevelDifficulty_" + level.Id,
                    levelCardWidth - 106f,
                    12f,
                    88f,
                    25f,
                    unlockedLevel ? UiFactory.Amber : UiFactory.WithAlpha(UiFactory.Ice, 0.34f),
                    UiFactory.Ink,
                    2f,
                    false,
                    0f,
                    10);
                UiFactory.Text(difficultyBadge, "LevelDifficultyText", "难度 " + level.Difficulty.ToString("00"), 0f, 0f, 86f, 23f, 11, UiFactory.Ink, font, TextAnchor.MiddleCenter, FontStyle.Bold);
                RectTransform threatBand = UiFactory.Panel(
                    card,
                    "LevelThreat_" + level.Id,
                    18f,
                    68f,
                    levelCardWidth - 36f,
                    29f,
                    unlockedLevel ? UiFactory.WithAlpha(UiFactory.SkyPale, 0.92f) : UiFactory.WithAlpha(UiFactory.Ice, 0.22f),
                    UiFactory.WithAlpha(UiFactory.Ink, 0.28f),
                    1.5f,
                    false,
                    0f,
                    7f);
                Text levelThreat = UiFactory.Text(threatBand, "LevelThreatText", "规则威胁  ·  " + level.Threat, 10f, 2f, levelCardWidth - 56f, 23f, 11, unlockedLevel ? UiFactory.InkSoft : UiFactory.Muted, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                levelThreat.resizeTextForBestFit = true;
                levelThreat.resizeTextMinSize = 8;
                levelThreat.resizeTextMaxSize = 11;
                string status = clearedLevel
                    ? "已通关  ·  最佳录用值 " + bestOffer
                    : unlockedLevel
                        ? (nextLevel ? "当前主关卡  ·  点击进入简历揭示" : "已解锁  ·  可以重玩")
                        : "锁定  ·  完成上一关后解锁";
                Text levelStatus = UiFactory.Text(card, "LevelStatus_" + level.Id, status, 18f, 104f, levelCardWidth - 42f, 24f, 11, clearedLevel ? UiFactory.RedDark : unlockedLevel ? UiFactory.Ink : UiFactory.Muted, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                levelStatus.resizeTextForBestFit = true;
                levelStatus.resizeTextMinSize = 8;
                levelStatus.resizeTextMaxSize = 11;
                if (unlockedLevel)
                {
                    MakePanelClickable(card, delegate
                    {
                        if (!InputReady())
                        {
                            return;
                        }
                        StartCampaignLevelInternal(clickableIndex);
                    }, true);
                }
            }

            string campaignControl = IsMobileLayout ? "轻点返回首页" : "ESC 返回地图";
            UiFactory.Text(screenRoot, "CampaignFooter", "每局固定 8 轮  ·  随机抽题与换序  ·  通关解锁下一关  ·  " + campaignControl, 42f, 858f, 810f, 24f, 11, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(screenRoot, "CampaignWarning", "录用与有条件录用均视为通关", CanvasWidth - 382f, 858f, 340f, 24f, 11, UiFactory.Ink, font, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        private void MakePanelClickable(RectTransform content, UnityAction onClick, bool interactable)
        {
            if (content == null || content.parent == null)
            {
                return;
            }
            RectTransform root = content.parent as RectTransform;
            if (root == null)
            {
                return;
            }
            Image background = root.GetComponent<Image>();
            if (background == null)
            {
                return;
            }
            background.raycastTarget = interactable;
            Button button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.interactable = interactable;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.97f);
            colors.pressedColor = new Color(0.9f, 0.92f, 0.96f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = Color.white;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
            }
            if (interactable)
            {
                ButtonMotion motion = root.gameObject.AddComponent<ButtonMotion>();
                motion.Target = root;
            }
        }

        private void StartCampaignLevelInternal(int levelIndex)
        {
            int highestUnlocked = Mathf.Min(CampaignRules.TotalLevels - 1, GetCampaignCleared() + 1);
            if (levelIndex < 0 || levelIndex > highestUnlocked)
            {
                return;
            }
            currentLevelIndex = levelIndex;
            currentLevel = CampaignRules.GetLevel(levelIndex);
            selectedCampaignChapter = currentLevel.Chapter - 1;
            currentRunSeed = MakeRunSeed(levelIndex + 1);
            BeginPreparedRun(CampaignRules.CreateLevelSettings(currentLevel, currentRunSeed));
        }

        private void BeginPreparedRun(RunDifficultySettings settings)
        {
            StopAllCoroutines();
            transitionBusy = false;
            inputUnlockAt = 0f;
            string appliedJob = settings == null ? "" : settings.JobTitle;
            string resumeId = settings == null ? "" : settings.ResumeId;
            if (string.IsNullOrEmpty(resumeId))
            {
                JobDefinition fallbackJob = JobCatalog.GetBySlot(currentRunSeed);
                appliedJob = fallbackJob.Title;
                resumeId = fallbackJob.ResumeId;
            }
            resume = ResumeLibrary.PickForJob(resumeId, appliedJob);
            previousResumeId = resume.Id;
            ending = null;
            currentRunPassed = false;
            evidenceGuardEnabled = true;
            answerOrder.Clear();
            followUpOrder.Clear();
            lastAnswerOrderSignature = "";
            lastFollowUpOrderSignature = "";
            string previousSignature;
            if (!lastPaperSignatures.TryGetValue(resume.Id, out previousSignature))
            {
                previousSignature = "";
            }
            List<QuestionData> paper = CampaignRules.BuildQuestionSet(
                resume,
                currentRunSeed,
                CampaignRules.QuestionsPerLevel,
                previousSignature);
            lastPaperSignatures[resume.Id] = CampaignRules.QuestionSignature(paper);
            core.StartRun(resume, paper, settings);
            lastInterviewerReactionKey = "";
            ShowResumeReveal();
        }

        private int MakeRunSeed(int levelSalt)
        {
            unchecked
            {
                return (int)(DateTime.UtcNow.Ticks & 0x3fffffff) ^
                       UnityEngine.Random.Range(1, 1000000000) ^
                       (levelSalt * 104729);
            }
        }

        private int CountClearedInChapter(int zeroBasedChapter, int highestCleared)
        {
            if (highestCleared < 0)
            {
                return 0;
            }
            int first = zeroBasedChapter * CampaignRules.LevelsPerChapter;
            int last = first + CampaignRules.LevelsPerChapter - 1;
            if (highestCleared < first)
            {
                return 0;
            }
            return Mathf.Min(last, highestCleared) - first + 1;
        }

        private void RenderInterview()
        {
            CoreSnapshot snapshot = core.Snapshot();
            UiAudioBus.PlayMusic(UiMusicMode.Interview);
            ClearScreen();
            SetCanvasBackdrop(UiFactory.Night);
            BuildBattleBackdrop();
            BuildGameHeader(snapshot);
            BuildStatusBar(snapshot);
            BuildBattleInterviewPanel(snapshot, 168f, 38f, CanvasWidth - 202f, 810f, true);
            RectTransform resumeView = BuildCompactBattleResume(snapshot);
            BuildBattleTempoTray(snapshot);
            RectTransform interviewView = screenRoot.Find("InterviewPanel") as RectTransform;
            RectTransform tempoView = screenRoot.Find("TempoTray") as RectTransform;
            if (interviewView != null)
            {
                UiFactory.Reveal(interviewView, 0f, new Vector2(14f, 0f), 0.24f);
            }
            if (resumeView != null)
            {
                UiFactory.Reveal(resumeView, 0.04f, new Vector2(-12f, 4f), 0.26f);
            }
            if (tempoView != null)
            {
                UiFactory.Reveal(tempoView, 0.07f, new Vector2(-10f, 6f), 0.24f);
            }
            if (snapshot.Phase == InterviewPhase.Outcome && snapshot.Result != null &&
                (snapshot.Result.TempoCardMastered || !string.IsNullOrEmpty(snapshot.Result.RhythmTitle)))
            {
                StartCoroutine(PlayDeckAnnouncement(snapshot.Result));
            }
        }

        private void ShowResumeReveal()
        {
            StopAllCoroutines();
            transitionBusy = false;
            UiAudioBus.PlayMusic(UiMusicMode.Interview);
            CoreSnapshot snapshot = core.Snapshot();
            ClearScreen();
            SetCanvasBackdrop(UiFactory.Night);
            BuildBattleBackdrop();

            RectTransform flightFx = UiFactory.Stretch(screenRoot, "ResumeMoveFx");
            flightFx.gameObject.SetActive(false);

            BuildGameHeader(snapshot);
            BuildStatusBar(snapshot);
            BuildBattleInterviewPanel(snapshot, 168f, 38f, CanvasWidth - 202f, 810f, false);
            BuildBattleTempoTray(snapshot);
            RectTransform compactResume = BuildCompactBattleResume(snapshot);
            CanvasGroup compactResumeGroup = compactResume.gameObject.AddComponent<CanvasGroup>();
            compactResumeGroup.alpha = 0f;
            compactResumeGroup.interactable = false;
            compactResumeGroup.blocksRaycasts = false;
            CanvasGroup headerGroup = PrepareHiddenStageGroup("Header");
            CanvasGroup statusGroup = PrepareHiddenStageGroup("StatusBar");
            CanvasGroup panelGroup = PrepareHiddenStageGroup("InterviewPanel");
            CanvasGroup tempoGroup = PrepareHiddenStageGroup("TempoTray");

            RectTransform paper = BuildResumePaper(snapshot, ResumePaperX, ResumePaperY, ResumePaperWidth, ResumePaperHeight);
            paper.pivot = new Vector2(0.5f, 0.5f);
            paper.anchoredPosition = new Vector2(CanvasWidth * 0.5f, -450f);
            paper.localScale = Vector3.one * 0.96f;
            paper.localEulerAngles = new Vector3(0f, 0f, -3f);
            CanvasGroup paperGroup = paper.gameObject.AddComponent<CanvasGroup>();
            paperGroup.alpha = 0f;
            paperGroup.interactable = false;
            paperGroup.blocksRaycasts = false;

            CanvasGroup overlayGroup = null;
            overlayGroup = BuildResumeIntroOverlay(
                snapshot,
                delegate
                {
                    EnterInterviewFromResume(paper, overlayGroup, headerGroup, statusGroup, panelGroup, tempoGroup, flightFx, compactResumeGroup);
                });

            paper.SetAsLastSibling();
            transitionBusy = true;
            StartCoroutine(PlayResumeIntroEntry(paper, paperGroup, overlayGroup));
        }

        private void BuildBattleBackdrop()
        {
            AddEnvelopeArt(canvas.transform, "CardBattleStage", interviewBackdropSprite, Color.white);
            // The room illustration already contains the high-backed chair and desk.
            // Lift it slightly so the seated opponent lines up with that furniture.
            Transform roomArt = heroFrame == null ? null : heroFrame.Find("CardBattleStage");
            RectTransform roomRect = roomArt as RectTransform;
            if (roomRect != null)
            {
                roomRect.anchoredPosition = new Vector2(0f, 24f);
            }
            UiFactory.Image(screenRoot, "StageWash", 0f, 0f, CanvasWidth, CanvasHeight, UiFactory.WithAlpha(UiFactory.Night, 0.06f));
            UiFactory.GradientImage(screenRoot, "TopFilm", 0f, 0f, CanvasWidth, 118f, UiFactory.WithAlpha(UiFactory.Night, 0.74f), UiFactory.WithAlpha(UiFactory.Night, 0f), false);
            UiFactory.GradientImage(screenRoot, "LeftFilm", 0f, 0f, 270f, CanvasHeight, UiFactory.WithAlpha(UiFactory.Night, 0.46f), UiFactory.WithAlpha(UiFactory.Night, 0f), true);
            UiFactory.GradientImage(screenRoot, "RightFilm", CanvasWidth - 260f, 0f, 260f, CanvasHeight, UiFactory.WithAlpha(UiFactory.Night, 0f), UiFactory.WithAlpha(UiFactory.Night, 0.34f), true);
            UiFactory.GradientImage(screenRoot, "BottomFilm", 0f, 520f, CanvasWidth, 380f, UiFactory.WithAlpha(UiFactory.Night, 0f), UiFactory.WithAlpha(UiFactory.Night, 0.78f), false);
            BuildBattleAtmosphere();
        }

        private void BuildBattleAtmosphere()
        {
            RectTransform atmosphereLayer = UiFactory.Stretch(screenRoot, "BattleAtmosphereLayer");
            Canvas atmosphereCanvas = atmosphereLayer.gameObject.AddComponent<Canvas>();
            atmosphereCanvas.overrideSorting = false;
            atmosphereCanvas.additionalShaderChannels = AdditionalCanvasShaderChannels.None;

            List<RectTransform> shafts = new List<RectTransform>();
            List<CanvasGroup> shaftGroups = new List<CanvasGroup>();
            float[] shaftX = { 782f, 967f, 1126f };
            float[] shaftWidth = { 250f, 184f, 132f };
            float[] shaftAngle = { -13f, -9f, -5f };
            for (int i = 0; i < shaftX.Length; i++)
            {
                Image shaftImage = UiFactory.GradientImage(
                    atmosphereLayer,
                    "WindowBeam" + i,
                    shaftX[i],
                    32f + i * 18f,
                    shaftWidth[i],
                    770f,
                    UiFactory.WithAlpha(i == 1 ? UiFactory.Amber : UiFactory.Ice, i == 0 ? 0.105f : 0.075f),
                    UiFactory.WithAlpha(i == 1 ? UiFactory.Amber : UiFactory.Ice, 0f),
                    false);
                RectTransform shaft = shaftImage.rectTransform;
                shaft.pivot = new Vector2(0.5f, 0.5f);
                shaft.anchoredPosition = new Vector2(shaftX[i] + shaftWidth[i] * 0.5f, -(32f + i * 18f + 385f));
                shaft.sizeDelta = new Vector2(shaftWidth[i], 770f);
                shaft.localEulerAngles = new Vector3(0f, 0f, shaftAngle[i]);
                CanvasGroup shaftGroup = shaft.gameObject.AddComponent<CanvasGroup>();
                shaftGroup.interactable = false;
                shaftGroup.blocksRaycasts = false;
                shafts.Add(shaft);
                shaftGroups.Add(shaftGroup);
            }

            int driftCount = 14;
            RectTransform[] drifts = new RectTransform[driftCount];
            CanvasGroup[] driftGroups = new CanvasGroup[driftCount];
            for (int i = 0; i < driftCount; i++)
            {
                float x = 566f + ((i * 137 + 53) % 704);
                float y = 76f + ((i * 83 + 29) % 424);
                float size = 3f + (i % 4);
                Color tint = i % 4 == 0
                    ? UiFactory.WithAlpha(UiFactory.Amber, 0.22f)
                    : i % 3 == 0
                        ? UiFactory.WithAlpha(UiFactory.Crimson, 0.15f)
                        : UiFactory.WithAlpha(UiFactory.Ice, 0.2f);
                RectTransform fill = UiFactory.Panel(
                    atmosphereLayer,
                    "AtmosphereMote" + i,
                    x,
                    y,
                    size,
                    size,
                    tint,
                    null,
                    0f,
                    false,
                    0f,
                    size * 0.5f);
                RectTransform root = (RectTransform)fill.parent;
                CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
                group.alpha = i % 5 == 0 ? 0.92f : 0.68f;
                group.interactable = false;
                group.blocksRaycasts = false;
                drifts[i] = root;
                driftGroups[i] = group;
            }
            AmbientStageMotion ambience = screenRoot.gameObject.AddComponent<AmbientStageMotion>();
            ambience.Bind(drifts, driftGroups, shafts.ToArray(), shaftGroups.ToArray());
        }

        private RectTransform BuildCompactBattleResume(CoreSnapshot snapshot)
        {
            float width = ResumePaperWidth * ResumeDisplayScale;
            float height = ResumePaperHeight * ResumeDisplayScale;
            Color accent = UiFactory.Hex(snapshot.Resume.AccentHex);
            RectTransform paper = UiFactory.CutPanel(
                screenRoot,
                "ResumePaper",
                ResumePaperX,
                ResumePaperY,
                width,
                height,
                UiFactory.Paper,
                UiFactory.Ink,
                3f,
                true,
                8f,
                24);
            RectTransform paperRoot = (RectTransform)paper.parent;
            paperRoot.pivot = new Vector2(0.5f, 0.5f);
            paperRoot.anchoredPosition = new Vector2(
                ResumePaperX + width * 0.5f,
                -(ResumePaperY + height * 0.5f));
            paperRoot.localScale = Vector3.one;
            paperRoot.localEulerAngles = new Vector3(0f, 0f, -1.4f);

            UiFactory.GradientImage(paper, "PaperShade", width - 30f, 0f, 28f, height, UiFactory.WithAlpha(UiFactory.Night, 0f), UiFactory.WithAlpha(UiFactory.Night, 0.10f), false);
            RectTransform tape = UiFactory.Panel(paper, "PaperTape", width * 0.5f - 38f, -8f, 76f, 18f, UiFactory.Amber, UiFactory.Ink, 1.5f, true, 2f, 7f);
            tape.localEulerAngles = new Vector3(0f, 0f, 2f);

            RectTransform band = UiFactory.CutPanel(paper, "CandidateBand", 10f, 10f, width - 20f, 68f, UiFactory.Steel, UiFactory.Ink, 2f, true, 3f, 16);
            UiFactory.Image(band, "AccentStripe", 0f, 0f, 6f, 66f, accent);
            UiFactory.CutPanel(band, "PortraitFrame", 10f, 12f, 44f, 44f, UiFactory.SkyPale, UiFactory.Ink, 2f, false, 0f, 12);
            Sprite portrait = LoadSprite(snapshot.Resume.CandidatePortrait);
            if (portrait != null)
            {
                UiFactory.SpriteImage(band, "Portrait", 13f, 15f, 38f, 38f, portrait, Color.white);
            }
            UiFactory.Text(band, "File", "CANDIDATE  //  #" + snapshot.Resume.Id.Substring(0, 4).ToUpperInvariant(), 62f, 6f, width - 92f, 14f, 8, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(band, "Candidate", snapshot.Resume.Candidate, 61f, 19f, 136f, 27f, 20, UiFactory.White, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(band, "CandidateMeta", snapshot.Resume.Age + " 岁  /  " + snapshot.Resume.Role, 62f, 46f, width - 86f, 15f, 9, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);

            Text summary = UiFactory.Text(paper, "Summary", snapshot.Resume.Summary, 16f, 84f, width - 32f, 31f, 11, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Normal, 1.02f);
            summary.resizeTextForBestFit = true;
            summary.resizeTextMinSize = 9;
            summary.resizeTextMaxSize = 11;
            summary.verticalOverflow = VerticalWrapMode.Truncate;
            UiFactory.Image(paper, "Rule", 16f, 119f, width - 32f, 2f, accent);
            UiFactory.Image(paper, "RuleAccent", 16f, 118f, 70f, 4f, UiFactory.Crimson);

            float cursor = 124f;
            for (int i = 0; i < snapshot.Resume.Original.Count; i++)
            {
                ResumeEntryData entry = snapshot.Resume.Original[i];
                bool shortEntry = entry.Id == "edu";
                Color labelFill = Color.Lerp(accent, UiFactory.White, 0.72f);
                UiFactory.CutPanel(paper, "Label" + i, 16f, cursor, 68f, 17f, labelFill, UiFactory.Ink, 1f, false, 0f, 8);
                UiFactory.Image(paper, "LabelBar" + i, 16f, cursor, 4f, 17f, accent);
                UiFactory.Text(paper, "LabelText" + i, entry.Label, 25f, cursor, 58f, 17f, 9, UiFactory.PaperInk, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                Text entryText = UiFactory.Text(
                    paper,
                    "Entry" + i,
                    entry.Text,
                    16f,
                    cursor + 18f,
                    width - 32f,
                    shortEntry ? 16f : 29f,
                    11,
                    UiFactory.PaperInk,
                    font,
                    TextAnchor.UpperLeft,
                    FontStyle.Normal,
                    1.02f);
                entryText.resizeTextForBestFit = true;
                entryText.resizeTextMinSize = 9;
                entryText.resizeTextMaxSize = 11;
                entryText.verticalOverflow = VerticalWrapMode.Truncate;
                cursor += shortEntry ? 36f : 48f;
            }

            string skillLine = "技能  /  " + string.Join(" · ", snapshot.Resume.Skills.ToArray());
            Text skills = UiFactory.Text(paper, "CompactSkills", skillLine, 16f, cursor + 1f, width - 32f, 27f, 9, UiFactory.PaperInk, font, TextAnchor.UpperLeft, FontStyle.Bold, 1.02f);
            skills.supportRichText = false;
            skills.resizeTextForBestFit = true;
            skills.resizeTextMinSize = 8;
            skills.resizeTextMaxSize = 9;
            skills.verticalOverflow = VerticalWrapMode.Truncate;

            string latestNote = "";
            for (int i = 0; i < snapshot.History.Count; i++)
            {
                HistoryEntry history = snapshot.History[i];
                if (!string.IsNullOrEmpty(history.Annotation))
                {
                    latestNote = history.Annotation;
                }
            }
            if (!string.IsNullOrEmpty(latestNote))
            {
                RectTransform note = UiFactory.Panel(paper, "CompactLatestNote", 12f, 344f, width - 24f, 29f, UiFactory.WithAlpha(UiFactory.Amber, 0.34f), UiFactory.WithAlpha(UiFactory.Ink, 0.28f), 1f, false, 0f, 8f);
                UiFactory.Image(note, "CompactNoteRail", 0f, 0f, 4f, 27f, UiFactory.Crimson);
                Text noteText = UiFactory.Text(note, "CompactNoteText", "最新批注  /  " + latestNote, 10f, 1f, width - 46f, 27f, 9, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold, 1.02f);
                noteText.supportRichText = false;
                noteText.resizeTextForBestFit = true;
                noteText.resizeTextMinSize = 8;
                noteText.resizeTextMaxSize = 9;
                noteText.verticalOverflow = VerticalWrapMode.Truncate;
            }

            string stamp = GetResumeStamp(snapshot.History);
            if (!string.IsNullOrEmpty(stamp))
            {
                Color stampColor = HasKind(snapshot.History, AnswerKind.Stretch) ? UiFactory.RedDark : HasKind(snapshot.History, AnswerKind.Polish) ? UiFactory.Hex("#BF7B00") : UiFactory.Green;
                RectTransform stampPanel = UiFactory.CutPanel(paper, "CompactStamp", width - 90f, height - 56f, 78f, 22f, UiFactory.White, stampColor, 2f, true, 2f, 10);
                stampPanel.localEulerAngles = new Vector3(0f, 0f, 5f);
                UiFactory.Text(stampPanel, "CompactStampText", stamp, 0f, 0f, 78f, 22f, 11, stampColor, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            UiFactory.Text(paper, "PaperFooter", "原始简历  //  纸面经历未改写", 16f, height - 23f, width - 32f, 15f, 8, UiFactory.PaperMuted, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            return paperRoot;
        }

        private CanvasGroup PrepareHiddenStageGroup(string name)
        {
            Transform target = screenRoot.Find(name);
            CanvasGroup group = target.gameObject.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = target.gameObject.AddComponent<CanvasGroup>();
            }
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            return group;
        }

        private CanvasGroup BuildResumeIntroOverlay(CoreSnapshot snapshot, Action onEnter)
        {
            RectTransform overlay = UiFactory.Stretch(screenRoot, "ResumeIntroOverlay");
            CanvasGroup group = overlay.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = true;
            group.blocksRaycasts = false;

            Color accent = UiFactory.Hex(snapshot.Resume.AccentHex);

            RectTransform leftTag = UiFactory.CutPanel(overlay, "IntroStepTag", 42f, 60f, 246f, 38f, UiFactory.Crimson, UiFactory.Ink, 2f, true, 4f, 13);
            UiFactory.Text(leftTag, "IntroStepText", "CASE FILE  //  新履历入场", 0f, 0f, 246f, 38f, 11, UiFactory.White, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            RectTransform headlineCard = UiFactory.CutPanel(overlay, "IntroHeadlineCard", 42f, 104f, 340f, 188f, UiFactory.Paper, UiFactory.Ink, 3f, true, 8f, 20);
            UiFactory.Image(headlineCard, "HeadlineAccent", 0f, 0f, 7f, 186f, UiFactory.Crimson);
            UiFactory.Text(headlineCard, "IntroHeadline", "先看清纸面，\n再决定怎么开口。", 20f, 14f, 300f, 96f, 32, UiFactory.Ink, font, TextAnchor.UpperLeft, FontStyle.Bold, 1.02f);
            UiFactory.Text(headlineCard, "IntroLead", "本局先完整展示随机抽到的原始简历。\n每轮只能调整说法，不能改写经历。", 22f, 118f, 296f, 56f, 13, UiFactory.InkSoft, font, TextAnchor.UpperLeft, FontStyle.Bold, 1.16f);

            RectTransform profile = UiFactory.CutPanel(overlay, "CandidateBrief", 42f, 304f, 340f, 234f, UiFactory.Paper, UiFactory.Ink, 3f, true, 8f, 20);
            UiFactory.Image(profile, "CandidateAccent", 0f, 0f, 8f, 232f, accent);
            UiFactory.Text(profile, "CandidateBriefLabel", "本次候选人  /  CANDIDATE", 22f, 14f, 240f, 20f, 10, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(profile, "CandidateBriefName", snapshot.Resume.Candidate, 22f, 34f, 270f, 38f, 25, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(profile, "CandidateBriefMeta", snapshot.Resume.Age + " 岁  /  " + snapshot.Resume.City, 22f, 72f, 250f, 20f, 12, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Image(profile, "CandidateBriefRule", 22f, 100f, 292f, 2f, UiFactory.WithAlpha(UiFactory.Ink, 0.16f));
            AddBriefLine(profile, "目标公司", snapshot.Resume.Company, 112f);
            AddBriefLine(profile, "应聘岗位", snapshot.Resume.Role, 140f);
            AddBriefLine(profile, "面试官", snapshot.Resume.InterviewerName + " · " + snapshot.Resume.InterviewerTitle, 168f);
            AddBriefLine(profile, "审查风格", snapshot.InterviewerStyleLabel + "  /  " + snapshot.InterviewerStyleHint, 196f);

            RectTransform watch = UiFactory.CutPanel(overlay, "IntroWatchCard", 42f, 560f, 340f, 238f, UiFactory.Steel, UiFactory.Ink, 3f, true, 8f, 20);
            UiFactory.Image(watch, "WatchSpine", 0f, 0f, 6f, 236f, UiFactory.Amber);
            UiFactory.Text(watch, "WatchTitle", "本局看点", 24f, 16f, 200f, 28f, 18, UiFactory.Amber, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Image(watch, "WatchRule", 24f, 50f, 288f, 2f, UiFactory.WithAlpha(UiFactory.Ice, 0.34f));
            string levelLine = currentLevel == null
                ? "快速面试  /  随机难度"
                : currentLevel.Id + "  /  " + currentLevel.ChapterTitle;
            AddWatchBullet(watch, levelLine, 58f);
            AddWatchBullet(watch, snapshot.Difficulty.Label, 98f);
            AddWatchBullet(watch, "规则威胁  /  " + snapshot.Difficulty.Threat, 138f);
            AddWatchBullet(watch, "随机 8 题  /  2 场突发审查", 178f);

            float rightX = CanvasWidth - 382f;
            RectTransform rightTag = UiFactory.CutPanel(overlay, "ReadTag", rightX, 60f, 178f, 38f, UiFactory.Amber, UiFactory.Ink, 2f, true, 4f, 13);
            UiFactory.Text(rightTag, "ReadTagText", "READ FIRST  //  01", 0f, 0f, 178f, 38f, 11, UiFactory.Ink, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            RectTransform readHeadlineCard = UiFactory.CutPanel(overlay, "ReadHeadlineCard", rightX, 104f, 340f, 104f, UiFactory.Paper, UiFactory.Ink, 3f, true, 8f, 20);
            UiFactory.Image(readHeadlineCard, "ReadHeadlineAccent", 0f, 0f, 7f, 102f, UiFactory.Amber);
            UiFactory.Text(readHeadlineCard, "ReadHeadline", "这份履历，\n会跟你到最后。", 22f, 10f, 296f, 84f, 25, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold, 1.04f);

            RectTransform checklist = UiFactory.CutPanel(overlay, "ReadChecklist", rightX, 218f, 340f, 286f, UiFactory.Paper, UiFactory.Ink, 3f, true, 8f, 20);
            UiFactory.Text(checklist, "ChecklistTitle", "阅读确认清单  /  CHECK", 22f, 14f, 280f, 24f, 14, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Image(checklist, "ChecklistRule", 22f, 44f, 296f, 2f, UiFactory.WithAlpha(UiFactory.Ink, 0.16f));
            AddCheckRow(checklist, 1, "记下纸面事实：数字、职责与结果", 58f);
            AddCheckRow(checklist, 2, "找到经得住追问的证据落点", 110f);
            AddCheckRow(checklist, 3, "找出能反复调用的数字与事实", 162f);
            AddCheckRow(checklist, 4, "纸面经历不改，只调整你的说法", 214f);

            RectTransform reminder = UiFactory.CutPanel(overlay, "ResumeReminder", rightX, 526f, 340f, 148f, UiFactory.SkyPale, UiFactory.Ink, 3f, false, 0f, 20);
            UiFactory.Image(reminder, "ReminderRail", 0f, 0f, 6f, 146f, UiFactory.Blue);
            UiFactory.Text(reminder, "ReminderMark", "“", 18f, -8f, 48f, 58f, 48, UiFactory.WithAlpha(UiFactory.Blue, 0.42f), font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(reminder, "ReminderText", "你不是来重写简历的。\n你是来练习：同一段经历，\n怎么讲得更可信、更有分量。", 48f, 20f, 268f, 110f, 14, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold, 1.16f);

            RectTransform enterHint = UiFactory.Panel(overlay, "EnterHintBand", rightX, 704f, 340f, 30f, UiFactory.WithAlpha(UiFactory.Paper, 0.94f), UiFactory.Ink, 2f, false, 0f, 14f);
            UiFactory.Text(enterHint, "EnterHint", "确认已阅读  /  启动简历入席转场", 0f, 0f, 336f, 26f, 11, UiFactory.InkSoft, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            Button enterButton = UiFactory.CutButton(
                overlay,
                "EnterInterview",
                "收好简历，进入面试间  →",
                rightX,
                744f,
                340f,
                70f,
                UiFactory.Crimson,
                UiFactory.White,
                font,
                delegate { onEnter(); },
                17,
                true,
                UiFactory.Ink,
                TextAnchor.MiddleCenter,
                22);

            UiFactory.Reveal(leftTag, 0.04f, new Vector2(-16f, 0f), 0.30f);
            UiFactory.Reveal(headlineCard, 0.08f, new Vector2(-18f, 0f), 0.32f);
            UiFactory.Reveal(profile, 0.14f, new Vector2(-18f, 8f), 0.32f);
            UiFactory.Reveal(watch, 0.20f, new Vector2(-14f, 10f), 0.32f);
            UiFactory.Reveal(rightTag, 0.12f, new Vector2(16f, 0f), 0.28f);
            UiFactory.Reveal(readHeadlineCard, 0.16f, new Vector2(18f, 0f), 0.30f);
            UiFactory.Reveal(checklist, 0.21f, new Vector2(18f, 8f), 0.32f);
            UiFactory.Reveal(reminder, 0.27f, new Vector2(16f, 8f), 0.32f);
            UiFactory.Reveal(enterHint, 0.29f, new Vector2(0f, 8f), 0.28f);
            UiFactory.Reveal((RectTransform)enterButton.transform.parent, 0.32f, new Vector2(0f, 14f), 0.34f);
            return group;
        }

        private void AddBriefLine(Transform parent, string label, string value, float y)
        {
            UiFactory.Text(parent, "BriefLabel_" + label, label, 22f, y, 70f, 22f, 10, UiFactory.PaperMuted, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(parent, "BriefValue_" + label, value, 92f, y - 1f, 222f, 24f, 12, UiFactory.PaperInk, font, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        private void AddWatchBullet(Transform parent, string text, float y)
        {
            UiFactory.CutPanel(parent, "WatchDot_" + y, 24f, y + 6f, 10f, 10f, UiFactory.Amber, UiFactory.Ink, 1f, false, 0f, 5);
            UiFactory.Text(parent, "WatchText_" + y, text, 46f, y, 270f, 34f, 13, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        private void AddCheckRow(Transform parent, int index, string text, float y)
        {
            RectTransform row = UiFactory.Place(parent, "CheckRow" + index, 18f, y, 304f, 46f);
            UiFactory.CutPanel(row, "CheckNum" + index, 0f, 3f, 30f, 30f, index % 2 == 0 ? UiFactory.Sky : UiFactory.Amber, UiFactory.Ink, 2f, false, 0f, 10);
            UiFactory.Text(row, "CheckNumText" + index, index.ToString(), 0f, 3f, 30f, 30f, 12, UiFactory.Ink, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Text(row, "CheckText" + index, text, 42f, 0f, 258f, 44f, 13, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold, 1.12f);
        }

        private void EnterInterviewFromResume(
            RectTransform paper,
            CanvasGroup overlayGroup,
            CanvasGroup headerGroup,
            CanvasGroup statusGroup,
            CanvasGroup panelGroup,
            CanvasGroup tempoGroup,
            RectTransform flightFx,
            CanvasGroup compactResumeGroup)
        {
            if (transitionBusy)
            {
                return;
            }
            transitionBusy = true;
            overlayGroup.interactable = false;
            overlayGroup.blocksRaycasts = false;
            StartCoroutine(PlayResumeFlight(paper, overlayGroup, headerGroup, statusGroup, panelGroup, tempoGroup, flightFx, compactResumeGroup));
        }

        private IEnumerator PlayResumeIntroEntry(
            RectTransform paper,
            CanvasGroup paperGroup,
            CanvasGroup overlayGroup)
        {
            float duration = UiSettings.Pace(0.56f);
            float elapsed = 0f;
            Vector2 startPosition = new Vector2(CanvasWidth * 0.5f, -416f);
            Vector2 endPosition = new Vector2(CanvasWidth * 0.5f, -450f);
            Vector3 startScale = Vector3.one * 0.96f;
            Vector3 endScale = Vector3.one * 1.10f;

            while (elapsed < duration)
            {
                elapsed += Mathf.Min(0.08f, Time.unscaledDeltaTime);
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                paper.anchoredPosition = Vector2.LerpUnclamped(startPosition, endPosition, eased);
                paper.localScale = Vector3.LerpUnclamped(startScale, endScale, eased);
                paper.localEulerAngles = new Vector3(0f, 0f, Mathf.LerpUnclamped(-3f, -1.2f, eased));
                paperGroup.alpha = Mathf.Clamp01(t / 0.42f);
                overlayGroup.alpha = Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.Clamp01((elapsed - duration * 0.214f) / Mathf.Max(0.01f, duration * 0.607f)));
                yield return null;
            }

            paper.anchoredPosition = endPosition;
            paper.localScale = endScale;
            paper.localEulerAngles = new Vector3(0f, 0f, -1.2f);
            paperGroup.alpha = 1f;
            overlayGroup.alpha = 1f;
            overlayGroup.interactable = true;
            overlayGroup.blocksRaycasts = true;
            transitionBusy = false;
            inputUnlockAt = Time.unscaledTime + 0.08f;
        }

        private IEnumerator PlayResumeFlight(
            RectTransform paper,
            CanvasGroup overlayGroup,
            CanvasGroup headerGroup,
            CanvasGroup statusGroup,
            CanvasGroup panelGroup,
            CanvasGroup tempoGroup,
            RectTransform flightFx,
            CanvasGroup compactResumeGroup)
        {
            float duration = UiSettings.Pace(1.08f);
            Vector2 startPosition = new Vector2(CanvasWidth * 0.5f, -450f);
            Vector2 endPosition = new Vector2(
                ResumePaperX + ResumePaperWidth * ResumeDisplayScale * 0.5f,
                -(ResumePaperY + ResumePaperHeight * ResumeDisplayScale * 0.5f));
            Vector3 startScale = Vector3.one * 1.10f;
            Vector3 endScale = Vector3.one * ResumeDisplayScale;
            float anticipationEnd = 0.11f;
            float travelEnd = 0.86f;

            flightFx.gameObject.SetActive(true);
            RectTransform[] trails = new RectTransform[3];
            CanvasGroup[] trailGroups = new CanvasGroup[3];
            float[] trailY = { -118f, 2f, 122f };
            float[] trailWidth = { 228f, 310f, 196f };
            float[] trailHeight = { 14f, 20f, 10f };
            Color[] trailColors =
            {
                UiFactory.WithAlpha(UiFactory.Amber, 0.86f),
                UiFactory.WithAlpha(UiFactory.Sky, 0.82f),
                UiFactory.WithAlpha(UiFactory.Crimson, 0.76f)
            };
            for (int i = 0; i < trails.Length; i++)
            {
                RectTransform trailFill = UiFactory.Panel(
                    flightFx,
                    "ResumeFlightTrail" + i,
                    0f,
                    0f,
                    trailWidth[i],
                    trailHeight[i],
                    trailColors[i],
                    null,
                    0f,
                    false,
                    0f,
                    trailHeight[i] * 0.5f);
                trails[i] = (RectTransform)trailFill.parent;
                trailGroups[i] = trails[i].gameObject.AddComponent<CanvasGroup>();
                trailGroups[i].alpha = 0f;
                trailGroups[i].blocksRaycasts = false;
            }

            RectTransform landingFill = UiFactory.CutPanel(
                flightFx,
                "ResumeLandingBurst",
                endPosition.x,
                -endPosition.y,
                ResumePaperWidth * ResumeDisplayScale,
                ResumePaperHeight * ResumeDisplayScale,
                UiFactory.WithAlpha(UiFactory.Amber, 0f),
                UiFactory.Amber,
                7f,
                false,
                0f,
                30);
            RectTransform landing = (RectTransform)landingFill.parent;
            landing.pivot = new Vector2(0.5f, 0.5f);
            landing.anchoredPosition = endPosition;
            CanvasGroup landingGroup = landing.gameObject.AddComponent<CanvasGroup>();
            landingGroup.alpha = 0f;
            landingGroup.blocksRaycasts = false;

            RectTransform landingEchoFill = UiFactory.CutPanel(
                flightFx,
                "ResumeLandingEcho",
                endPosition.x,
                -endPosition.y,
                ResumePaperWidth * ResumeDisplayScale + 20f,
                ResumePaperHeight * ResumeDisplayScale + 20f,
                UiFactory.WithAlpha(UiFactory.Ice, 0f),
                UiFactory.WithAlpha(UiFactory.Ice, 0.9f),
                3f,
                false,
                0f,
                34);
            RectTransform landingEcho = (RectTransform)landingEchoFill.parent;
            landingEcho.pivot = new Vector2(0.5f, 0.5f);
            landingEcho.anchoredPosition = endPosition;
            CanvasGroup landingEchoGroup = landingEcho.gameObject.AddComponent<CanvasGroup>();
            landingEchoGroup.alpha = 0f;
            landingEchoGroup.blocksRaycasts = false;

            Vector2[] sparkOffsets =
            {
                new Vector2(-318f, -238f),
                new Vector2(300f, -214f),
                new Vector2(-338f, 12f),
                new Vector2(326f, 44f),
                new Vector2(-270f, 258f),
                new Vector2(284f, 272f),
                new Vector2(-72f, -356f),
                new Vector2(94f, 348f)
            };
            Color[] sparkColors =
            {
                UiFactory.Amber,
                UiFactory.White,
                UiFactory.SkyPale,
                UiFactory.Amber,
                UiFactory.Crimson,
                UiFactory.White,
                UiFactory.SkyPale,
                UiFactory.Amber
            };
            List<FlightSpark> sparks = new List<FlightSpark>();
            for (int i = 0; i < sparkOffsets.Length; i++)
            {
                string glyph = i % 3 == 0 ? "★" : i % 3 == 1 ? "+" : "!";
                Text sparkText = UiFactory.Text(
                    flightFx,
                    "ResumeSpark" + i,
                    glyph,
                    0f,
                    0f,
                    38f,
                    38f,
                    i % 3 == 1 ? 25 : 20,
                    sparkColors[i],
                    font,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                CanvasGroup sparkGroup = sparkText.gameObject.AddComponent<CanvasGroup>();
                sparkGroup.alpha = 0f;
                sparkGroup.blocksRaycasts = false;
                sparks.Add(new FlightSpark
                {
                    Rect = sparkText.rectTransform,
                    Group = sparkGroup,
                    Offset = sparkOffsets[i],
                    Phase = i * 0.73f
                });
            }

            paper.SetAsLastSibling();
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Mathf.Min(0.08f, Time.unscaledDeltaTime);
                float t = Mathf.Clamp01(elapsed / duration);
                float windT = Mathf.Clamp01(t / anticipationEnd);
                float windEase = SmoothStep01(windT);
                float flightT = Mathf.Clamp01((t - anticipationEnd) / (travelEnd - anticipationEnd));
                float flightEase = flightT < 0.5f
                    ? 4f * flightT * flightT * flightT
                    : 1f - Mathf.Pow(-2f * flightT + 2f, 3f) * 0.5f;
                float landingT = Mathf.Clamp01((t - travelEnd) / (1f - travelEnd));
                Vector2 windPosition = startPosition + new Vector2(20f, 16f) * windEase;
                Vector2 windEnd = startPosition + new Vector2(20f, 16f);
                Vector2 flightDirection = (endPosition - windEnd).normalized;
                Vector2 position = Vector2.LerpUnclamped(windEnd, endPosition, flightEase);
                position.y -= Mathf.Sin(Mathf.PI * flightEase) * 26f;
                float overshoot = Mathf.Sin(Mathf.PI * landingT) * Mathf.Exp(-1.25f * landingT);
                position += flightDirection * 17f * overshoot;

                float currentScale;
                float currentAngle;
                if (t < anticipationEnd)
                {
                    position = windPosition;
                    currentScale = Mathf.Lerp(
                        startScale.x,
                        1.035f,
                        windEase) - Mathf.Sin(Mathf.PI * windT) * 0.032f;
                    currentAngle = Mathf.LerpAngle(-1.2f, 2.4f, windEase);
                }
                else
                {
                    currentScale = Mathf.Lerp(
                        1.035f,
                        endScale.x,
                        flightEase) + Mathf.Sin(Mathf.PI * flightEase) * 0.072f;
                    currentScale += Mathf.Sin(Mathf.PI * landingT) * 0.026f * Mathf.Exp(-2.1f * landingT);
                    currentAngle = Mathf.LerpAngle(
                        2.4f,
                        -1.2f,
                        flightEase) + Mathf.Sin(Mathf.PI * flightEase) * 3.4f;
                    currentAngle += Mathf.Sin(landingT * Mathf.PI * 2f) * 1.25f *
                                    Mathf.Exp(-3.2f * landingT) * landingT;
                }
                paper.anchoredPosition = position;
                paper.localScale = Vector3.one * currentScale;
                paper.localEulerAngles = new Vector3(0f, 0f, currentAngle);

                overlayGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.24f));

                Vector2 visualCenter = new Vector2(position.x, -position.y);
                float trailAlpha = flightT <= 0f || flightT >= 0.92f
                    ? 0f
                    : Mathf.Clamp01(flightT / 0.12f) * Mathf.Clamp01((0.92f - flightT) / 0.20f);
                for (int i = 0; i < trails.Length; i++)
                {
                    float slide = Mathf.Sin(Mathf.PI * flightT) * (25f + i * 15f);
                    float x = visualCenter.x + 244f * currentScale - 22f + slide;
                    float y = visualCenter.y + trailY[i] * currentScale - trailHeight[i] * 0.5f;
                    trails[i].anchoredPosition = new Vector2(x, -y);
                    trails[i].sizeDelta = new Vector2(
                        trailWidth[i] * (0.72f + 0.38f * Mathf.Sin(Mathf.PI * flightT)),
                        trailHeight[i]);
                    trails[i].localEulerAngles = new Vector3(0f, 0f, -2.5f + i * 1.5f);
                    trailGroups[i].alpha = trailAlpha * (0.92f - i * 0.12f);
                }

                for (int i = 0; i < sparks.Count; i++)
                {
                    FlightSpark spark = sparks[i];
                    float drift = 20f * Mathf.Sin(flightT * 5.2f + spark.Phase);
                    float spread = 1f - 0.13f * Mathf.Sin(Mathf.PI * flightT);
                    Vector2 sparkCenter = visualCenter + spark.Offset * spread + new Vector2(drift, -drift * 0.45f);
                    spark.Rect.anchoredPosition = new Vector2(sparkCenter.x - 19f, -sparkCenter.y - 19f);
                    spark.Rect.localEulerAngles = new Vector3(0f, 0f, flightT * 150f + spark.Phase * 28f);
                    float sparkScale = 0.58f + 0.72f * Mathf.Sin(Mathf.PI * flightT);
                    spark.Rect.localScale = Vector3.one * sparkScale;
                    spark.Group.alpha = Mathf.Clamp01(Mathf.Sin(Mathf.PI * flightT) * 1.25f);
                }

                if (landingT > 0f)
                {
                    float pulse = Mathf.Sin(Mathf.PI * landingT);
                    float echoT = Mathf.Clamp01((landingT - 0.08f) / 0.92f);
                    float echoPulse = Mathf.Sin(Mathf.PI * echoT);
                    landing.localScale = Vector3.one * (
                        0.965f +
                        0.07f * EaseOutCubic01(landingT) +
                        0.028f * Mathf.Sin(landingT * Mathf.PI * 2f) * Mathf.Exp(-2.4f * landingT));
                    landingGroup.alpha = Mathf.Pow(Mathf.Clamp01(pulse), 0.72f) * 0.86f;
                    landingEcho.localScale = Vector3.one * (0.94f + 0.13f * EaseOutCubic01(echoT));
                    landingEchoGroup.alpha = Mathf.Pow(Mathf.Clamp01(echoPulse), 0.85f) * 0.55f;
                }
                else
                {
                    landingGroup.alpha = 0f;
                    landingEchoGroup.alpha = 0f;
                }

                float headerT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.51f) / 0.24f));
                float statusT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.57f) / 0.25f));
                float panelT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.64f) / 0.25f));
                float tempoT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.71f) / 0.25f));
                headerGroup.alpha = headerT;
                statusGroup.alpha = statusT;
                panelGroup.alpha = panelT;
                tempoGroup.alpha = tempoT;
                headerGroup.interactable = headerT >= 1f;
                panelGroup.interactable = panelT >= 1f;
                tempoGroup.interactable = tempoT >= 1f;
                headerGroup.blocksRaycasts = headerT >= 1f;
                statusGroup.blocksRaycasts = statusT >= 1f;
                panelGroup.blocksRaycasts = panelT >= 1f;
                tempoGroup.blocksRaycasts = tempoT >= 1f;
                yield return null;
            }

            paper.anchoredPosition = endPosition;
            paper.localScale = endScale;
            paper.localEulerAngles = Vector3.zero;
            paper.gameObject.SetActive(false);
            Destroy(paper.gameObject);
            compactResumeGroup.alpha = 1f;
            compactResumeGroup.interactable = true;
            compactResumeGroup.blocksRaycasts = true;
            overlayGroup.alpha = 0f;
            overlayGroup.interactable = false;
            overlayGroup.blocksRaycasts = false;
            landingGroup.alpha = 0f;
            landingEchoGroup.alpha = 0f;
            headerGroup.alpha = 1f;
            statusGroup.alpha = 1f;
            panelGroup.alpha = 1f;
            tempoGroup.alpha = 1f;
            headerGroup.interactable = true;
            panelGroup.interactable = true;
            tempoGroup.interactable = true;
            headerGroup.blocksRaycasts = true;
            statusGroup.blocksRaycasts = true;
            panelGroup.blocksRaycasts = true;
            tempoGroup.blocksRaycasts = true;

            Transform overlay = screenRoot.Find("ResumeIntroOverlay");
            if (overlay != null)
            {
                Destroy(overlay.gameObject);
            }
            flightFx.gameObject.SetActive(false);
            Destroy(flightFx.gameObject);
            transitionBusy = false;
            inputUnlockAt = Time.unscaledTime + 0.14f;
        }

        private void BuildGameHeader(CoreSnapshot snapshot)
        {
            RectTransform bar = UiFactory.Place(screenRoot, "Header", 0f, 0f, CanvasWidth, 72f);
            AddBrand(bar, 20f, 14f, true, true);

            UiFactory.Text(bar, "ProgressLabel", "面试", 222f, 16f, 42f, 23f, 12, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            float progressStep = snapshot.TotalQuestions > 0
                ? Mathf.Min(54f, 380f / snapshot.TotalQuestions)
                : 0f;
            float dotsStart = 268f;
            for (int i = 0; i < snapshot.TotalQuestions; i++)
            {
                Color fill = i == snapshot.QuestionIndex ? UiFactory.Crimson : (i < snapshot.QuestionIndex ? UiFactory.Amber : UiFactory.WithAlpha(UiFactory.Ice, 0.3f));
                UiFactory.Image(bar, "ProgressRail" + i, dotsStart + i * progressStep, 27f, Mathf.Max(18f, progressStep - 9f), 5f, UiFactory.WithAlpha(UiFactory.Night, 0.62f));
                UiFactory.Image(bar, "ProgressDot" + i, dotsStart + i * progressStep, 26f, Mathf.Max(18f, progressStep - 9f), 7f, fill);
                Color text = i == snapshot.QuestionIndex ? UiFactory.White : (i <= snapshot.QuestionIndex ? UiFactory.Ice : UiFactory.WithAlpha(UiFactory.Ice, 0.52f));
                UiFactory.Text(bar, "ProgressNum" + i, (i + 1).ToString("00"), dotsStart + i * progressStep, 8f, Mathf.Max(28f, progressStep), 20f, 10, text, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            UiFactory.Text(bar, "ProgressCount", (snapshot.QuestionIndex + 1).ToString("00") + " / " + snapshot.TotalQuestions.ToString("00"), 694f, 14f, 70f, 26f, 13, UiFactory.White, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            string sessionLabel = currentLevel == null
                ? "QUICK  //  " + snapshot.Difficulty.Label
                : currentLevel.Id + "  //  难度 " + snapshot.Difficulty.Tier.ToString("00");
            UiFactory.Text(bar, "SessionId", sessionLabel, 20f, 53f, 196f, 19f, 10, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Button(bar, "GameSettings", "设置", CanvasWidth - 322f, 12f, 132f, 34f, UiFactory.WithAlpha(UiFactory.Night, 0.78f), UiFactory.White, font, TryOpenSettings, 11, false, UiFactory.WithAlpha(UiFactory.Ice, 0.52f), TextAnchor.MiddleCenter, 14f);
            if (currentLevel == null)
            {
                UiFactory.Button(bar, "Exit", IsMobileLayout ? "退出本局" : "退出本局  ESC", CanvasWidth - 168f, 12f, 142f, 34f, UiFactory.WithAlpha(UiFactory.Night, 0.78f), UiFactory.White, font, TryOpenExitRunConfirm, 11, false, UiFactory.WithAlpha(UiFactory.Ice, 0.52f), TextAnchor.MiddleCenter, 14f);
            }
            else
            {
                UiFactory.Button(bar, "Exit", IsMobileLayout ? "返回地图" : "返回地图  ESC", CanvasWidth - 168f, 12f, 142f, 34f, UiFactory.WithAlpha(UiFactory.Night, 0.78f), UiFactory.White, font, TryOpenExitRunConfirm, 11, false, UiFactory.WithAlpha(UiFactory.Ice, 0.52f), TextAnchor.MiddleCenter, 14f);
            }
        }

        private void BuildStatusBar(CoreSnapshot snapshot)
        {
            RectTransform bar = UiFactory.Place(screenRoot, "StatusBar", 0f, 0f, CanvasWidth, 92f);
            Color accent = UiFactory.Hex(snapshot.Resume.AccentHex);
            float statsX = CanvasWidth - 656f;
            AddCompactStat(bar, "Offer", "录用", snapshot.Stats.Offer, statsX, UiFactory.Crimson);
            AddCompactStat(bar, "Trust", "可信", snapshot.Stats.Trust, statsX + 114f, UiFactory.Sky);
            AddCompactStat(bar, "Integrity", "诚信", snapshot.Stats.Integrity, statsX + 228f, UiFactory.Lime);
            Color pressureColor = snapshot.Pressure >= GameRules.PressureLockdownThreshold
                ? UiFactory.Crimson
                : snapshot.Pressure >= GameRules.PressureHighThreshold
                    ? UiFactory.Hex("#FF8A68")
                    : UiFactory.Amber;
            string secondary = "证据 " + snapshot.Evidence + "/" + GameRules.MaxEvidence +
                               "   ·   审查 " + snapshot.Pressure +
                               "   ·   " + snapshot.NarrativeLabel;
            Text secondaryText = UiFactory.Text(bar, "CompactStatusLine", secondary, statsX, 49f, 360f, 20f, 11, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            AddTextShadow(secondaryText, UiFactory.WithAlpha(UiFactory.Night, 0.9f), new Vector2(1.5f, -1.5f));
            UiFactory.Image(bar, "PressureDot", CanvasWidth - 222f, 56f, 8f, 8f, pressureColor);
        }

        private void AddCompactStat(Transform parent, string name, string label, int value, float x, Color color)
        {
            RectTransform chip = UiFactory.Panel(
                parent,
                name + "Chip",
                x,
                13f,
                104f,
                34f,
                UiFactory.WithAlpha(UiFactory.Night, 0.78f),
                UiFactory.WithAlpha(color, 0.72f),
                1.5f,
                false,
                0f,
                17f);
            UiFactory.Image(chip, name + "Mark", 8f, 13f, 7f, 7f, color);
            UiFactory.Text(chip, name + "Label", label, 22f, 3f, 32f, 26f, 10, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(chip, name + "Value", value.ToString(), 52f, 0f, 44f, 32f, 16, UiFactory.White, font, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        private RectTransform BuildResumePaper(CoreSnapshot snapshot, float x, float y, float width, float height, string footerLabel = null)
        {
            Color accent = UiFactory.Hex(snapshot.Resume.AccentHex);
            RectTransform paper = UiFactory.CutPanel(screenRoot, "ResumePaper", x, y, width, height, UiFactory.Paper, UiFactory.Ink, 3f, true, 10f, 26);
            UiFactory.GradientImage(paper, "PaperShade", width - 54f, 0f, 52f, height, UiFactory.WithAlpha(UiFactory.Night, 0f), UiFactory.WithAlpha(UiFactory.Night, 0.12f), false);
            RectTransform tape = UiFactory.Panel(paper, "PaperTape", width * 0.5f - 50f, -10f, 100f, 24f, UiFactory.Amber, UiFactory.Ink, 2f, true, 3f, 8f);
            tape.localEulerAngles = new Vector3(0f, 0f, 2.2f);
            RectTransform band = UiFactory.CutPanel(paper, "CandidateBand", 14f, 14f, width - 28f, 108f, UiFactory.Steel, UiFactory.Ink, 3f, true, 4f, 18);
            UiFactory.Image(band, "AccentStripe", 0f, 0f, 8f, 106f, accent);
            UiFactory.CutPanel(band, "PortraitFrame", 20f, 10f, 86f, 86f, UiFactory.SkyPale, UiFactory.Ink, 3f, false, 0f, 16);
            Sprite portrait = LoadSprite(snapshot.Resume.CandidatePortrait);
            if (portrait != null)
            {
                UiFactory.SpriteImage(band, "Portrait", 26f, 16f, 74f, 74f, portrait, Color.white);
            }
            UiFactory.Text(band, "File", "CANDIDATE FILE  //  #" + snapshot.Resume.Id.Substring(0, 4).ToUpperInvariant(), 122f, 12f, 300f, 18f, 9, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(band, "Candidate", snapshot.Resume.Candidate, 120f, 33f, 250f, 44f, 29, UiFactory.White, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(band, "CandidateMeta", snapshot.Resume.Age + " 岁  /  " + snapshot.Resume.City + "  /  应聘 " + snapshot.Resume.Role, 122f, 80f, 320f, 20f, 11, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(paper, "Summary", snapshot.Resume.Summary, 28f, 137f, width - 56f, 42f, 13, UiFactory.InkSoft, font, TextAnchor.UpperLeft, FontStyle.Normal, 1.12f);
            UiFactory.Image(paper, "Rule", 28f, 184f, width - 56f, 2f, accent);
            UiFactory.Image(paper, "RuleAccent", 28f, 183f, 94f, 4f, UiFactory.Crimson);

            float cursor = 201f;
            for (int i = 0; i < snapshot.Resume.Original.Count; i++)
            {
                ResumeEntryData entry = snapshot.Resume.Original[i];
                bool shortEntry = entry.Id == "edu";
                Color labelFill = Color.Lerp(accent, UiFactory.White, 0.72f);
                UiFactory.CutPanel(paper, "Label" + i, 28f, cursor, 82f, 22f, labelFill, UiFactory.Ink, 1f, false, 0f, 10);
                UiFactory.Image(paper, "LabelBar" + i, 28f, cursor, 4f, 22f, accent);
                UiFactory.Text(paper, "LabelText" + i, entry.Label, 38f, cursor, 70f, 22f, 9, UiFactory.PaperInk, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiFactory.Text(paper, "Entry" + i, entry.Text, 28f, cursor + 26f, width - 56f, shortEntry ? 30f : 52f, 12, UiFactory.PaperInk, font, TextAnchor.UpperLeft, FontStyle.Normal, 1.10f);
                cursor += shortEntry ? 54f : 74f;

                int latestNote = -1;
                int roundNoteCount = 0;
                for (int n = 0; n < snapshot.History.Count; n++)
                {
                    HistoryEntry history = snapshot.History[n];
                    if (history.Target != entry.Id)
                    {
                        continue;
                    }
                    if (string.IsNullOrEmpty(history.FollowUpId))
                    {
                        roundNoteCount += 1;
                    }
                    if (!string.IsNullOrEmpty(history.Annotation))
                    {
                        latestNote = n;
                    }
                }
                if (latestNote >= 0)
                {
                    HistoryEntry history = snapshot.History[latestNote];
                    Color noteColor = history.Kind == AnswerKind.Honest ? UiFactory.Lime : history.Kind == AnswerKind.Polish ? UiFactory.Amber : UiFactory.Red;
                    Color noteInk = history.Kind == AnswerKind.Honest ? UiFactory.Hex("#075E49") : history.Kind == AnswerKind.Polish ? UiFactory.Hex("#6D4600") : UiFactory.Hex("#7A1F2B");
                    UiFactory.Panel(paper, "Note" + i, 38f, cursor, width - 78f, 23f, UiFactory.WithAlpha(noteColor, 0.45f), UiFactory.WithAlpha(noteInk, 0.35f), 1f, false, 0f, 8f);
                    UiFactory.Image(paper, "NoteMark" + i, 38f, cursor, 4f, 23f, noteInk);
                    string noteSuffix = roundNoteCount > 1 ? "  ·  已批注 " + roundNoteCount + " 轮" : "";
                    UiFactory.Text(paper, "NoteText" + i, "最新口述批注  /  " + history.Annotation + noteSuffix, 50f, cursor, width - 100f, 23f, 10, noteInk, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                    cursor += 27f;
                }
            }

            UiFactory.Text(paper, "SkillsLabel", "技能标签", 28f, cursor + 2f, 70f, 22f, 10, UiFactory.PaperMuted, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            float skillX = 94f;
            for (int i = 0; i < snapshot.Resume.Skills.Count; i++)
            {
                string skill = snapshot.Resume.Skills[i];
                float skillWidth = 24f + skill.Length * 13f;
                if (skillX + skillWidth > width - 26f)
                {
                    break;
                }
                Color skillFill = i % 3 == 0 ? UiFactory.SkyPale : i % 3 == 1 ? UiFactory.WithAlpha(UiFactory.Amber, 0.7f) : UiFactory.WithAlpha(UiFactory.Lime, 0.72f);
                UiFactory.CutPanel(paper, "Skill" + i, skillX, cursor, skillWidth, 24f, skillFill, UiFactory.Ink, 1f, false, 0f, 10);
                UiFactory.Text(paper, "SkillText" + i, skill, skillX, cursor, skillWidth, 24f, 9, UiFactory.PaperInk, font, TextAnchor.MiddleCenter, FontStyle.Bold);
                skillX += skillWidth + 6f;
            }

            string stamp = GetResumeStamp(snapshot.History);
            if (!string.IsNullOrEmpty(stamp))
            {
                Color stampColor = HasKind(snapshot.History, AnswerKind.Stretch) ? UiFactory.RedDark : HasKind(snapshot.History, AnswerKind.Polish) ? UiFactory.Hex("#BF7B00") : UiFactory.Green;
                RectTransform stampPanel = UiFactory.CutPanel(paper, "Stamp", width - 170f, height - 92f, 144f, 54f, UiFactory.White, stampColor, 3f, true, 3f, 12);
                stampPanel.localEulerAngles = new Vector3(0f, 0f, 7f);
                UiFactory.Text(stampPanel, "StampText", stamp, 0f, 0f, 144f, 54f, 20, stampColor, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            UiFactory.Text(
                paper,
                "PaperFooter",
                string.IsNullOrEmpty(footerLabel) ? "ORIGINAL RESUME  //  纸面经历全程不改" : footerLabel,
                28f,
                height - 30f,
                width - 56f,
                16f,
                9,
                UiFactory.PaperMuted,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            return (RectTransform)paper.parent;
        }

        private void BuildBattleInterviewPanel(
            CoreSnapshot snapshot,
            float x,
            float y,
            float width,
            float height,
            bool allowReaction)
        {
            RectTransform panel = UiFactory.Place(screenRoot, "InterviewPanel", x, y, width, height);
            QuestionData question = snapshot.CurrentQuestion;
            if (question == null)
            {
                return;
            }

            Color accent = UiFactory.Hex(snapshot.Resume.AccentHex);
            InterviewerMood mood = InterviewerMood.Neutral;
            string cue = "";
            string symbol = "";
            Color reactionAccent = accent;
            bool reactionPlayed = allowReaction && ResolveInterviewerReaction(
                snapshot,
                out mood,
                out cue,
                out symbol,
                out reactionAccent);
            Color auraAccent = reactionPlayed ? reactionAccent : accent;

            // Keep the opponent in the illustrated room instead of trapping the
            // portrait inside a second, rectangular card.
            float stageX = width >= 1500f
                ? Mathf.Clamp(width * 0.19f, 258f, 394f)
                : 258f;
            RectTransform stage = UiFactory.Place(panel, "InterviewerStage", stageX, 0f, 588f, 540f);
            UiFactory.GradientImage(
                stage,
                "StageDepth",
                44f,
                42f,
                500f,
                392f,
                UiFactory.WithAlpha(UiFactory.Hex("#14243B"), 0f),
                UiFactory.WithAlpha(UiFactory.Hex("#08111F"), 0.34f),
                false);
            UiFactory.RadialGlowImage(
                stage,
                "StageSpotlight",
                4f,
                -18f,
                568f,
                568f,
                UiFactory.WithAlpha(auraAccent, reactionPlayed ? 0.32f : 0.2f));

            RectTransform auraFill = UiFactory.CutPanel(
                stage,
                "InterviewerReactionAura",
                54f,
                12f,
                480f,
                446f,
                UiFactory.WithAlpha(auraAccent, 0.02f),
                UiFactory.WithAlpha(auraAccent, 0.34f),
                3f,
                false,
                0f,
                30);
            CanvasGroup auraGroup = auraFill.parent.gameObject.AddComponent<CanvasGroup>();
            auraGroup.alpha = 0f;
            auraGroup.interactable = false;
            auraGroup.blocksRaycasts = false;

            RectTransform burst;
            CanvasGroup burstGroup;
            BuildBattleReactionBurst(stage, reactionPlayed ? mood : InterviewerMood.Neutral, out burst, out burstGroup);

            RectTransform actor = UiFactory.Place(stage, "InterviewerActor", -34f, 22f, 656f, 680f);
            actor.pivot = new Vector2(0.5f, 0.5f);
            actor.anchoredPosition = new Vector2(294f, -362f);
            Sprite closePortrait = LoadSpriteCrop(
                snapshot.Resume.InterviewerPortrait,
                216f / 1024f,
                410f / 1024f,
                592f / 1024f,
                614f / 1024f);
            UiFactory.SpriteImage(actor, "InterviewerCloseUp", 0f, 0f, 656f, 680f, closePortrait, Color.white, true);

            // Reuse the room's own foreground desk as an occlusion mask so the
            // interviewer sits behind the real tabletop instead of floating above it.
            RectTransform deskForeground = UiFactory.Place(panel, "RoomDeskForeground", -261f, 665f, width + 389f, 229f);
            RawImage deskRaw = deskForeground.gameObject.AddComponent<RawImage>();
            deskRaw.texture = interviewBackdropSprite != null ? interviewBackdropSprite.texture : null;
            deskRaw.uvRect = new Rect(0f, 0f, 1f, 0.25f);
            deskRaw.color = Color.white;
            deskRaw.raycastTarget = false;

            float namePlateY = snapshot.Phase == InterviewPhase.Outcome ? 380f : 544f;
            RectTransform namePlate = UiFactory.Panel(
                panel,
                "InterviewerNamePlate",
                width - 188f,
                namePlateY,
                176f,
                42f,
                UiFactory.WithAlpha(UiFactory.Hex("#FFF8E5"), 0.94f),
                UiFactory.WithAlpha(UiFactory.Ink, 0.62f),
                1.5f,
                false,
                3f,
                5f);
            UiFactory.Image(namePlate, "NameAccent", 0f, 0f, 5f, 38f, accent);
            Text interviewerName = UiFactory.Text(
                namePlate,
                "InterviewerName",
                snapshot.Resume.InterviewerName + "  /  " + snapshot.Resume.InterviewerTitle,
                14f,
                2f,
                152f,
                20f,
                10,
                UiFactory.Ink,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            interviewerName.resizeTextForBestFit = true;
            interviewerName.resizeTextMinSize = 8;
            interviewerName.resizeTextMaxSize = 10;
            interviewerName.verticalOverflow = VerticalWrapMode.Truncate;
            Text interviewerStyle = UiFactory.Text(
                namePlate,
                "InterviewerStyle",
                snapshot.InterviewerStyleLabel,
                14f,
                21f,
                152f,
                17f,
                8,
                UiFactory.RedDark,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            interviewerStyle.resizeTextForBestFit = true;
            interviewerStyle.resizeTextMinSize = 7;
            interviewerStyle.resizeTextMaxSize = 8;
            interviewerStyle.verticalOverflow = VerticalWrapMode.Truncate;

            RectTransform badgeFill = UiFactory.CutPanel(
                stage,
                "InterviewerReactionBadge",
                18f,
                72f,
                198f,
                42f,
                UiFactory.White,
                UiFactory.Ink,
                2f,
                true,
                4f,
                12);
            RectTransform badgeRoot = (RectTransform)badgeFill.parent;
            CanvasGroup badgeGroup = badgeRoot.gameObject.AddComponent<CanvasGroup>();
            badgeGroup.alpha = 0f;
            badgeGroup.interactable = false;
            badgeGroup.blocksRaycasts = false;
            UiFactory.CutPanel(
                badgeFill,
                "ReactionIconTile",
                5f,
                5f,
                30f,
                30f,
                reactionPlayed ? reactionAccent : accent,
                UiFactory.Ink,
                1.5f,
                false,
                0f,
                8);
            string badgeSymbol = string.IsNullOrEmpty(symbol) ? "·" : symbol;
            UiFactory.Text(
                badgeFill,
                "ReactionIconText",
                badgeSymbol,
                5f,
                5f,
                30f,
                30f,
                14,
                UiFactory.Ink,
                font,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UiFactory.Text(
                badgeFill,
                "ReactionCueText",
                string.IsNullOrEmpty(cue) ? "注视着你" : cue,
                44f,
                0f,
                156f,
                40f,
                11,
                UiFactory.Ink,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);

            InterviewerReaction reaction = actor.gameObject.AddComponent<InterviewerReaction>();
            reaction.BindStage(
                actor,
                badgeRoot,
                badgeGroup,
                auraGroup,
                burst,
                burstGroup,
                reactionPlayed ? mood : InterviewerMood.Neutral);

            if (snapshot.Phase == InterviewPhase.Question)
            {
                BuildBattleQuestionPhase(panel, question, snapshot, accent);
            }
            else if (snapshot.Phase == InterviewPhase.FollowUp)
            {
                BuildBattleFollowUpPhase(panel, question, snapshot, accent);
            }
            else
            {
                BuildBattleOutcomePhase(panel, question, snapshot, accent);
            }
        }

        private void BuildSeatedInterviewerChair(RectTransform panel)
        {
            Color chairDark = UiFactory.Hex("#0D1628");
            Color chairMid = UiFactory.Hex("#17263D");
            Color chairEdge = UiFactory.Hex("#385570");
            RectTransform back = UiFactory.CutPanel(
                panel,
                "SeatedChairBack",
                70f,
                54f,
                380f,
                300f,
                chairDark,
                chairEdge,
                4f,
                true,
                8f,
                34);
            UiFactory.GradientImage(
                back,
                "ChairCushion",
                34f,
                30f,
                324f,
                246f,
                UiFactory.WithAlpha(chairMid, 0.96f),
                UiFactory.WithAlpha(chairDark, 0.98f),
                false);
            UiFactory.CutPanel(
                back,
                "ChairWingLeft",
                0f,
                58f,
                46f,
                190f,
                chairMid,
                UiFactory.WithAlpha(chairEdge, 0.82f),
                2f,
                false,
                0f,
                18);
            UiFactory.CutPanel(
                back,
                "ChairWingRight",
                334f,
                58f,
                46f,
                190f,
                chairMid,
                UiFactory.WithAlpha(chairEdge, 0.82f),
                2f,
                false,
                0f,
                18);
            UiFactory.Image(back, "ChairSeam", 186f, 26f, 6f, 250f, UiFactory.WithAlpha(UiFactory.Amber, 0.2f));
            UiFactory.Image(back, "ChairTopRail", 36f, 24f, 308f, 4f, UiFactory.WithAlpha(UiFactory.Amber, 0.32f));

            RectTransform leftArm = UiFactory.CutPanel(
                panel,
                "SeatedChairArmLeft",
                38f,
                302f,
                78f,
                120f,
                chairDark,
                chairEdge,
                4f,
                true,
                6f,
                20);
            UiFactory.Image(leftArm, "ArmTopLeft", 8f, 5f, 58f, 5f, UiFactory.WithAlpha(UiFactory.Amber, 0.4f));
            RectTransform rightArm = UiFactory.CutPanel(
                panel,
                "SeatedChairArmRight",
                404f,
                302f,
                78f,
                120f,
                chairDark,
                chairEdge,
                4f,
                true,
                6f,
                20);
            UiFactory.Image(rightArm, "ArmTopRight", 8f, 5f, 58f, 5f, UiFactory.WithAlpha(UiFactory.Amber, 0.4f));
        }

        private RectTransform BuildBattleSpeechBubble(RectTransform panel, Color border, float height = 300f)
        {
            Color bubbleFill = UiFactory.Hex("#FFF9E9");
            float bubbleX = Mathf.Max(580f, panel.rect.width - 658f);
            const float bubbleY = 10f;
            const float bubbleWidth = 634f;
            const float bubbleBodyOffset = 86f;
            float bubbleHeight = height + 20f;
            RectTransform shadowRoot = UiFactory.Place(panel, "SpeechBubbleShadow", bubbleX + 8f, bubbleY + 9f, bubbleWidth, bubbleHeight);
            SpeechBubbleGraphic shadow = shadowRoot.gameObject.AddComponent<SpeechBubbleGraphic>();
            Color shadowColor = UiFactory.WithAlpha(UiFactory.Night, 0.42f);
            shadow.Configure(shadowColor, shadowColor, 4f, bubbleBodyOffset, 21f);
            shadow.TailTipX = 42f;
            shadow.TailTipY = 322f;
            shadow.TailWidth = 42f;

            RectTransform bubbleRoot = UiFactory.Place(panel, "SpeechBubbleGraphic", bubbleX, bubbleY, bubbleWidth, bubbleHeight);
            SpeechBubbleGraphic bubbleShape = bubbleRoot.gameObject.AddComponent<SpeechBubbleGraphic>();
            bubbleShape.Configure(bubbleFill, UiFactory.Ink, 4f, bubbleBodyOffset, 21f);
            bubbleShape.TailTipX = 42f;
            bubbleShape.TailTipY = 322f;
            bubbleShape.TailWidth = 42f;

            RectTransform bubble = UiFactory.Place(bubbleRoot, "SpeechBubble", 96f, 12f, 526f, height - 12f);
            float innerHeight = height - 12f;
            UiFactory.GradientImage(
                bubble,
                "SpeechPaperShade",
                0f,
                0f,
                526f,
                innerHeight,
                UiFactory.WithAlpha(UiFactory.White, 0.14f),
                UiFactory.WithAlpha(UiFactory.Hex("#D8BE82"), 0.16f),
                true);
            UiFactory.Image(bubble, "SpeechAccentRail", 0f, 0f, 8f, innerHeight, border);
            UiFactory.Image(bubble, "SpeechCornerFold", 492f, 0f, 30f, 8f, UiFactory.WithAlpha(UiFactory.Amber, 0.76f));
            return bubble;
        }

        private void BuildBattleReactionBurst(
            RectTransform panel,
            InterviewerMood mood,
            out RectTransform burst,
            out CanvasGroup group)
        {
            burst = UiFactory.Place(panel, "InterviewerReactionBurst", 60f, 4f, 468f, 458f);
            group = burst.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            Vector2 center = new Vector2(234f, 229f);
            int lineCount = mood == InterviewerMood.Alarmed ? 16 : mood == InterviewerMood.Approving ? 10 : 12;
            for (int i = 0; i < lineCount; i++)
            {
                float angle = i * (360f / lineCount);
                float radians = angle * Mathf.Deg2Rad;
                float radiusX = 192f;
                float radiusY = 174f;
                float px = center.x + Mathf.Sin(radians) * radiusX;
                float py = center.y - Mathf.Cos(radians) * radiusY;
                float width = i % 3 == 0 ? 5f : 3f;
                float height = i % 2 == 0 ? 88f : 62f;
                float rotation = -angle;
                Color barColor = i % 3 == 0 ? UiFactory.Crimson : i % 3 == 1 ? UiFactory.Amber : UiFactory.White;
                switch (mood)
                {
                    case InterviewerMood.Approving:
                        float approvalAngle = Mathf.Lerp(-66f, 66f, i / (float)(lineCount - 1));
                        float approvalRadians = approvalAngle * Mathf.Deg2Rad;
                        px = center.x + Mathf.Sin(approvalRadians) * 176f;
                        py = center.y - Mathf.Cos(approvalRadians) * 164f;
                        rotation = -approvalAngle;
                        width = i % 2 == 0 ? 4f : 3f;
                        height = 34f + (i % 3) * 17f;
                        barColor = i % 2 == 0 ? UiFactory.Amber : UiFactory.Ice;
                        break;
                    case InterviewerMood.Curious:
                        float curiousAngle = i * (360f / lineCount) + 17f;
                        float curiousRadians = curiousAngle * Mathf.Deg2Rad;
                        float curiousRadius = 144f + (i % 3) * 20f;
                        px = center.x + Mathf.Sin(curiousRadians) * curiousRadius;
                        py = center.y - Mathf.Cos(curiousRadians) * (curiousRadius * 0.88f);
                        rotation = 90f - curiousAngle;
                        width = i % 4 == 0 ? 5f : 3f;
                        height = 22f + (i % 4) * 9f;
                        barColor = i % 2 == 0 ? UiFactory.Amber : UiFactory.Sky;
                        break;
                    case InterviewerMood.Skeptical:
                        bool rightSide = i % 2 == 0;
                        float offset = 118f + (i / 2) * 15f;
                        px = center.x + (rightSide ? offset : -offset) + 54f;
                        py = center.y - 112f + (i / 2) * 32f;
                        rotation = -42f + (i % 3 - 1) * 5f;
                        width = i % 4 == 0 ? 6f : 4f;
                        height = 46f + (i % 3) * 18f;
                        barColor = i % 3 == 0 ? UiFactory.Ice : UiFactory.Crimson;
                        break;
                    case InterviewerMood.Displeased:
                        float lowerAngle = Mathf.Lerp(96f, 264f, i / (float)(lineCount - 1));
                        float lowerRadians = lowerAngle * Mathf.Deg2Rad;
                        px = center.x + Mathf.Sin(lowerRadians) * 184f;
                        py = center.y - Mathf.Cos(lowerRadians) * 166f;
                        rotation = -lowerAngle + 12f;
                        width = i % 3 == 0 ? 7f : 4f;
                        height = 54f + (i % 4) * 13f;
                        barColor = i % 3 == 0 ? UiFactory.Crimson : UiFactory.Amber;
                        break;
                }
                RectTransform bar = UiFactory.CreateRect(burst, "BurstLine" + i);
                bar.anchorMin = new Vector2(0f, 1f);
                bar.anchorMax = new Vector2(0f, 1f);
                bar.pivot = new Vector2(0.5f, 0.5f);
                bar.anchoredPosition = new Vector2(px, -py);
                bar.sizeDelta = new Vector2(width, height);
                bar.localEulerAngles = new Vector3(0f, 0f, rotation);
                Image line = bar.gameObject.AddComponent<Image>();
                line.color = UiFactory.WithAlpha(barColor, mood == InterviewerMood.Neutral ? 0.34f : 0.64f);
                line.raycastTarget = false;
            }
        }

        private void BuildBattleTempoTray(CoreSnapshot snapshot)
        {
            RectTransform tray = UiFactory.Place(screenRoot, "TempoTray", 14f, 72f, 328f, 306f);
            Text title = UiFactory.Text(
                tray,
                "TempoTrayTitle",
                "临场牌组  /  专注 " + snapshot.Focus + "/" + snapshot.MaxFocus,
                2f,
                0f,
                180f,
                24f,
                14,
                UiFactory.White,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            AddTextShadow(title, UiFactory.WithAlpha(UiFactory.Night, 0.94f), new Vector2(1.5f, -1.5f));
            string trayHint = snapshot.ActiveTempoCard != TempoCardKind.None
                ? "已出 " + snapshot.ActiveTempoCardTitle
                : snapshot.Focus <= 0
                    ? "专注耗尽"
                    : snapshot.Phase == InterviewPhase.Question
                        ? "抽牌 " + snapshot.TempoDrawCount + " · 弃牌 " + snapshot.TempoDiscardCount
                        : "洗牌 " + snapshot.TempoCycle + " · 弃牌 " + snapshot.TempoDiscardCount;
            Text hint = UiFactory.Text(
                tray,
                "TempoTrayHint",
                trayHint,
                176f,
                2f,
                82f,
                20f,
                9,
                UiFactory.Ice,
                font,
                TextAnchor.MiddleRight,
                FontStyle.Bold);
            AddTextShadow(hint, UiFactory.WithAlpha(UiFactory.Night, 0.94f), new Vector2(1.5f, -1.5f));
            UiFactory.CutButton(
                tray,
                "DeckArchiveButton",
                "档案",
                264f,
                0f,
                60f,
                25f,
                UiFactory.WithAlpha(UiFactory.Night, 0.9f),
                UiFactory.White,
                font,
                delegate { ShowDeckArchive(snapshot); },
                10,
                false,
                UiFactory.WithAlpha(UiFactory.Amber, 0.88f),
                TextAnchor.MiddleCenter,
                12);
            Text rhythm = UiFactory.Text(
                tray,
                "RhythmLabel",
                "牌势 " + snapshot.RhythmChainLabel + "   ·   论证 " + snapshot.RhythmCompleted + " / 洗牌 " + snapshot.TempoCycle,
                2f,
                33f,
                320f,
                20f,
                10,
                UiFactory.Amber,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            AddTextShadow(rhythm, UiFactory.WithAlpha(UiFactory.Night, 0.95f), new Vector2(1.5f, -1.5f));
            Image rhythmRelease = UiFactory.Image(
                tray,
                "RhythmReleaseLine",
                8f,
                59f,
                304f,
                2f,
                UiFactory.WithAlpha(UiFactory.Amber, 0.24f));
            rhythmRelease.raycastTarget = false;

            for (int i = 0; i < snapshot.TempoHand.Count && i < 3; i++)
            {
                TempoCardData card = GameRules.GetTempoCard(snapshot.TempoHand[i]);
                if (card == null)
                {
                    continue;
                }
                int uses = snapshot.TempoHandUses != null && i < snapshot.TempoHandUses.Count
                    ? snapshot.TempoHandUses[i]
                    : 0;
                AddBattleTempoTrayCard(
                    tray,
                    snapshot,
                    card,
                    uses,
                    "手牌",
                    8f + (i == 1 ? 4f : 0f),
                    68f + i * 67f,
                    rhythmRelease);
            }
        }

        private void ShowDeckArchive(CoreSnapshot snapshot)
        {
            if (screenRoot == null || snapshot == null || !InputReady())
            {
                return;
            }
            Transform existing = screenRoot.Find("DeckArchiveOverlay");
            if (existing != null)
            {
                Destroy(existing.gameObject);
                return;
            }

            RectTransform overlay = UiFactory.Stretch(screenRoot, "DeckArchiveOverlay");
            Image blocker = overlay.gameObject.AddComponent<Image>();
            blocker.color = UiFactory.WithAlpha(UiFactory.Hex("#07101D"), 0.84f);
            blocker.raycastTarget = true;
            Button dismiss = overlay.gameObject.AddComponent<Button>();
            dismiss.transition = Selectable.Transition.None;
            dismiss.onClick.AddListener(delegate { Destroy(overlay.gameObject); });
            CanvasGroup overlayGroup = overlay.gameObject.AddComponent<CanvasGroup>();
            overlayGroup.blocksRaycasts = true;
            overlayGroup.interactable = true;

            RectTransform boardFill = UiFactory.CutPanel(
                overlay,
                "DeckArchiveBoard",
                156f,
                44f,
                1128f,
                812f,
                UiFactory.Hex("#101C31"),
                UiFactory.Amber,
                3f,
                true,
                10f,
                28);
            RectTransform boardFrame = (RectTransform)boardFill.parent;
            Image boardFrameImage = boardFrame.GetComponent<Image>();
            if (boardFrameImage != null)
            {
                boardFrameImage.raycastTarget = true;
            }
            UiFactory.GradientImage(
                boardFill,
                "DeckArchiveDepth",
                2f,
                2f,
                1118f,
                802f,
                UiFactory.WithAlpha(UiFactory.Hex("#29486F"), 0.86f),
                UiFactory.WithAlpha(UiFactory.Hex("#0A1424"), 0.98f),
                false);
            UiFactory.Image(boardFill, "DeckArchiveRail", 0f, 0f, 7f, 802f, UiFactory.Amber);
            UiFactory.Image(boardFill, "DeckArchiveTopRule", 40f, 112f, 1040f, 2f, UiFactory.WithAlpha(UiFactory.Ice, 0.24f));

            UiFactory.Text(
                boardFill,
                "DeckArchiveKicker",
                "LIVE DECK  //  本局牌组档案",
                40f,
                22f,
                500f,
                20f,
                10,
                UiFactory.Amber,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UiFactory.Text(
                boardFill,
                "DeckArchiveTitle",
                "六张牌，一条会重排的牌势。",
                40f,
                44f,
                620f,
                36f,
                26,
                UiFactory.White,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UiFactory.Text(
                boardFill,
                "DeckArchiveSubtitle",
                "未打出的牌留在手里；打出的牌进入弃牌堆。抽牌堆耗尽后才会洗回，第二次打出的牌升级为熟练牌。",
                40f,
                82f,
                650f,
                24f,
                10,
                UiFactory.Ice,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);

            AddDeckArchiveMetric(boardFill, "专注", snapshot.Focus + "/" + snapshot.MaxFocus, 700f, 108f, UiFactory.Amber);
            AddDeckArchiveMetric(
                boardFill,
                "手 / 抽 / 弃",
                snapshot.TempoHand.Count + "/" + snapshot.TempoDrawCount + "/" + snapshot.TempoDiscardCount,
                818f,
                108f,
                UiFactory.Sky);
            AddDeckArchiveMetric(boardFill, "已洗回", snapshot.TempoCycle.ToString("00"), 936f, 72f, UiFactory.Ice);
            AddDeckArchiveMetric(boardFill, "完整论证", snapshot.RhythmCompleted.ToString("00"), 1018f, 72f, UiFactory.Amber);

            RectTransform ruleBand = UiFactory.CutPanel(
                boardFill,
                "DeckArchiveRuleBand",
                40f,
                126f,
                1040f,
                42f,
                UiFactory.WithAlpha(UiFactory.Steel, 0.72f),
                UiFactory.WithAlpha(UiFactory.Ice, 0.3f),
                1.5f,
                false,
                0f,
                10);
            UiFactory.Image(ruleBand, "RuleBandRail", 0f, 0f, 5f, 38f, UiFactory.Crimson);
            UiFactory.Text(
                ruleBand,
                "RuleBandText",
                "规划重点  /  留牌跨轮保留  ·  抽牌堆耗尽后弃牌堆洗回  ·  同一张牌第 " +
                GameRules.TempoCardMasteryUses + " 次打出进入熟练",
                18f,
                0f,
                1008f,
                38f,
                10,
                UiFactory.Ice,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);

            List<TempoCardKind> deck = GameRules.GetTempoDeck();
            for (int i = 0; i < deck.Count; i++)
            {
                TempoCardData card = GameRules.GetTempoCard(deck[i]);
                if (card == null)
                {
                    continue;
                }
                int uses = snapshot.TempoDeckUses != null && i < snapshot.TempoDeckUses.Count
                    ? snapshot.TempoDeckUses[i]
                    : 0;
                int column = i % 3;
                int row = i / 3;
                AddDeckArchiveCard(
                    boardFill,
                    snapshot,
                    card,
                    uses,
                    i,
                    40f + column * 354f,
                    184f + row * 258f,
                    332f,
                    236f);
            }

            RectTransform rhythmBand = UiFactory.CutPanel(
                boardFill,
                "DeckArchiveRhythmBand",
                40f,
                720f,
                790f,
                56f,
                UiFactory.WithAlpha(UiFactory.Night, 0.76f),
                UiFactory.WithAlpha(UiFactory.Amber, 0.52f),
                1.5f,
                false,
                0f,
                12);
            UiFactory.Image(rhythmBand, "RhythmBandRail", 0f, 0f, 5f, 52f, UiFactory.Amber);
            UiFactory.Text(
                rhythmBand,
                "RhythmBandTitle",
                "当前牌势  /  " + snapshot.RhythmChainLabel,
                16f,
                5f,
                742f,
                21f,
                11,
                UiFactory.White,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UiFactory.Text(
                rhythmBand,
                "RhythmBandHint",
                "稳场、举证、定调各一张形成完整论证；同系连续落下会重排牌势。已重排 " +
                snapshot.RhythmBroken + " 次 · 熟练出牌 " + snapshot.TempoMasteredPlays + " 次",
                16f,
                27f,
                742f,
                20f,
                9,
                UiFactory.Ice,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);

            UiFactory.CutButton(
                boardFill,
                "DeckArchiveClose",
                "收起档案  →",
                862f,
                720f,
                218f,
                56f,
                UiFactory.Crimson,
                UiFactory.White,
                font,
                delegate { Destroy(overlay.gameObject); },
                14,
                true,
                UiFactory.Ink,
                TextAnchor.MiddleCenter,
                18);
            UiFactory.Text(
                boardFill,
                "DeckArchiveDismissHint",
                IsMobileLayout ? "轻点空白处关闭 · 不会改变牌堆顺序" : "点击空白处或按 ESC 关闭 · 不会改变牌堆顺序",
                106f,
                786f,
                918f,
                14f,
                8,
                UiFactory.WithAlpha(UiFactory.Ice, 0.66f),
                font,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);

            CanvasGroup boardGroup = boardFill.gameObject.AddComponent<CanvasGroup>();
            boardGroup.alpha = 0f;
            boardGroup.interactable = true;
            boardGroup.blocksRaycasts = true;
            StartCoroutine(PlayDeckArchiveEntry(boardGroup));
        }

        private void AddDeckArchiveMetric(
            Transform board,
            string label,
            string value,
            float x,
            float width,
            Color accent)
        {
            RectTransform metric = UiFactory.CutPanel(
                board,
                "DeckMetric_" + label,
                x,
                24f,
                width,
                58f,
                UiFactory.WithAlpha(UiFactory.Night, 0.78f),
                UiFactory.WithAlpha(accent, 0.62f),
                1.5f,
                false,
                0f,
                9);
            UiFactory.Image(metric, "MetricRail", 0f, 0f, 4f, 54f, accent);
            UiFactory.Text(
                metric,
                "MetricLabel",
                label,
                12f,
                6f,
                width - 18f,
                16f,
                8,
                UiFactory.Ice,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UiFactory.Text(
                metric,
                "MetricValue",
                value,
                12f,
                22f,
                width - 18f,
                28f,
                width < 90f ? 16 : 20,
                accent,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
        }

        private void AddDeckArchiveCard(
            Transform board,
            CoreSnapshot snapshot,
            TempoCardData card,
            int uses,
            int deckIndex,
            float x,
            float y,
            float width,
            float height)
        {
            bool active = snapshot.ActiveTempoCard == card.Kind;
            bool inHand = snapshot.TempoHand != null && snapshot.TempoHand.Contains(card.Kind);
            bool inDiscard = snapshot.TempoDiscardPile != null && snapshot.TempoDiscardPile.Contains(card.Kind);
            bool mastered = uses >= GameRules.TempoCardMasteryUses;
            string zone = active ? "本轮已出" : inHand ? "手牌" : inDiscard ? "弃牌堆" : "抽牌堆";
            Color familyAccent = card.Family == TempoCardFamily.Proof
                ? UiFactory.Sky
                : card.Family == TempoCardFamily.Frame ? UiFactory.Amber : UiFactory.Ice;
            Color zoneAccent = active
                ? UiFactory.Crimson
                : inHand ? UiFactory.Sky : inDiscard ? UiFactory.Amber : UiFactory.Muted;

            RectTransform surface = UiFactory.CutPanel(
                board,
                "DeckArchiveCard" + deckIndex,
                x,
                y,
                width,
                height,
                UiFactory.WithAlpha(UiFactory.Hex("#142A47"), 0.94f),
                UiFactory.WithAlpha(active ? UiFactory.Crimson : familyAccent, active ? 0.92f : 0.5f),
                active ? 2.5f : 1.5f,
                true,
                5f,
                14);
            UiFactory.Image(surface, "ArchiveCardRail", 0f, 0f, 5f, height - 8f, active ? UiFactory.Crimson : familyAccent);

            RectTransform glyph = UiFactory.CutPanel(
                surface,
                "ArchiveGlyph",
                18f,
                16f,
                46f,
                44f,
                mastered ? UiFactory.Amber : familyAccent,
                UiFactory.Ink,
                1.5f,
                false,
                0f,
                9);
            UiFactory.Text(
                glyph,
                "ArchiveGlyphText",
                card.Glyph,
                0f,
                0f,
                42f,
                40f,
                17,
                UiFactory.Ink,
                font,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UiFactory.Text(
                surface,
                "ArchiveFamily",
                card.FamilyGlyph + "  " + card.FamilyLabel + "牌",
                76f,
                14f,
                148f,
                15f,
                8,
                familyAccent,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UiFactory.Text(
                surface,
                "ArchiveTitle",
                card.Title,
                76f,
                29f,
                154f,
                28f,
                17,
                UiFactory.White,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);

            RectTransform zoneChip = UiFactory.CutPanel(
                surface,
                "ArchiveZoneChip",
                238f,
                16f,
                76f,
                26f,
                Color.Lerp(UiFactory.Night, zoneAccent, 0.34f),
                UiFactory.WithAlpha(zoneAccent, 0.9f),
                1.2f,
                false,
                0f,
                7);
            UiFactory.Text(
                zoneChip,
                "ArchiveZoneText",
                zone,
                0f,
                0f,
                72f,
                22f,
                8,
                Color.Lerp(zoneAccent, UiFactory.White, 0.42f),
                font,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);

            UiFactory.Image(surface, "ArchiveRuleLine", 18f, 68f, width - 36f, 1f, UiFactory.WithAlpha(UiFactory.Ice, 0.16f));
            Text ruleText = UiFactory.Text(
                surface,
                "ArchiveRule",
                mastered ? card.MasteryRule : card.Rule,
                18f,
                78f,
                width - 36f,
                50f,
                12,
                mastered ? UiFactory.Amber : UiFactory.Ice,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Bold,
                1.08f);
            ruleText.supportRichText = false;
            ruleText.resizeTextForBestFit = true;
            ruleText.resizeTextMinSize = 9;
            ruleText.resizeTextMaxSize = 12;
            ruleText.verticalOverflow = VerticalWrapMode.Truncate;

            UiFactory.Text(
                surface,
                "ArchiveMasteryLabel",
                "熟练进度",
                18f,
                142f,
                74f,
                18f,
                8,
                UiFactory.Ice,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            for (int i = 0; i < GameRules.TempoCardMasteryUses; i++)
            {
                bool filled = i < uses;
                UiFactory.CutPanel(
                    surface,
                    "ArchiveMasteryPip" + i,
                    94f + i * 46f,
                    146f,
                    38f,
                    10f,
                    filled ? familyAccent : UiFactory.WithAlpha(UiFactory.Ice, 0.12f),
                    UiFactory.WithAlpha(filled ? UiFactory.White : UiFactory.Ice, filled ? 0.45f : 0.22f),
                    1f,
                    false,
                    0f,
                    4);
            }
            UiFactory.Text(
                surface,
                "ArchiveMasteryText",
                mastered
                    ? "2 / 2  ·  熟练已生效"
                    : uses == 1
                        ? "1 / 2  ·  再打一次升级"
                        : "0 / 2  ·  尚未使用",
                188f,
                140f,
                126f,
                21f,
                9,
                mastered ? UiFactory.Amber : UiFactory.Ice,
                font,
                TextAnchor.MiddleRight,
                FontStyle.Bold);

            RectTransform zoneHint = UiFactory.CutPanel(
                surface,
                "ArchiveZoneHint",
                18f,
                176f,
                width - 36f,
                42f,
                UiFactory.WithAlpha(UiFactory.Night, 0.58f),
                UiFactory.WithAlpha(zoneAccent, 0.32f),
                1f,
                false,
                0f,
                8);
            Text hint = UiFactory.Text(
                zoneHint,
                "ArchiveZoneHintText",
                DeckArchiveZoneHint(active, inHand, inDiscard),
                12f,
                0f,
                width - 60f,
                38f,
                9,
                UiFactory.Ice,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            hint.resizeTextForBestFit = true;
            hint.resizeTextMinSize = 8;
            hint.resizeTextMaxSize = 9;
            hint.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private static string DeckArchiveZoneHint(bool active, bool inHand, bool inDiscard)
        {
            if (active)
            {
                return "本轮已经打出；回合结束后进入弃牌堆，留到下一次洗回。";
            }
            if (inHand)
            {
                return "未打出的牌会跨轮保留；也可以继续等待，直到牌势合适再出。";
            }
            if (inDiscard)
            {
                return "已经进入弃牌堆；抽牌堆耗尽时会洗回，抽牌顺序不会提前显示。";
            }
            return "仍在抽牌堆中；这里只显示所在牌堆，不透露下一张抽牌顺序。";
        }

        private IEnumerator PlayDeckArchiveEntry(CanvasGroup group)
        {
            if (group == null)
            {
                yield break;
            }
            const float duration = 0.16f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (group == null)
                {
                    yield break;
                }
                elapsed += Mathf.Min(0.08f, Time.unscaledDeltaTime);
                group.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            if (group != null)
            {
                group.alpha = 1f;
            }
        }

        private void AddBattleTempoTrayCard(
            RectTransform tray,
            CoreSnapshot snapshot,
            TempoCardData card,
            int cardUses,
            string slot,
            float x,
            float y,
            Graphic releaseLine)
        {
            const float width = 304f;
            const float height = 60f;
            bool active = snapshot.ActiveTempoCard == card.Kind;
            bool available = snapshot.Phase == InterviewPhase.Question &&
                             snapshot.ActiveTempoCard == TempoCardKind.None &&
                             snapshot.Focus > 0;
            bool mastered = cardUses >= GameRules.TempoCardMasteryUses;
            Color paper = active ? UiFactory.SkyPale : UiFactory.Paper;
            TempoCardKind captured = card.Kind;
            Button button = UiFactory.CutButton(
                tray,
                "TempoCard" + card.Id,
                "",
                x,
                y,
                width,
                height,
                paper,
                UiFactory.Ink,
                font,
                null,
                10,
                true,
                active ? UiFactory.Crimson : UiFactory.WithAlpha(UiFactory.Ice, 0.74f),
                TextAnchor.MiddleLeft,
                12);
            button.interactable = available;
            ColorBlock colors = button.colors;
            colors.disabledColor = Color.white;
            button.colors = colors;
            RectTransform clickable = (RectTransform)button.transform;
            RectTransform cardFrame = (RectTransform)clickable.parent;
            Transform label = clickable.Find("Label");
            if (label != null)
            {
                label.gameObject.SetActive(false);
            }
            CanvasGroup cardGroup = ((RectTransform)clickable.parent).gameObject.AddComponent<CanvasGroup>();
            cardGroup.alpha = available || active ? 1f : 0.58f;

            RectTransform glyph = UiFactory.CutPanel(
                clickable,
                "TempoGlyph",
                7f,
                10f,
                34f,
                36f,
                active ? UiFactory.Crimson : UiFactory.Steel,
                UiFactory.Ink,
                1.5f,
                false,
                0f,
                6);
            UiFactory.Text(
                glyph,
                "TempoGlyphText",
                card.Glyph,
                0f,
                0f,
                34f,
                36f,
                14,
                UiFactory.White,
                font,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UiFactory.Text(
                clickable,
                "TempoState",
                active
                    ? mastered
                        ? "已打出 · 熟练触发"
                        : cardUses >= 1
                            ? "已打出 · 熟练进度 1/" + GameRules.TempoCardMasteryUses
                            : "已打出 · " + card.FamilyLabel + "牌势"
                    : mastered
                        ? "熟练牌 · 再打即强化"
                        : slot + " · " +
                          (cardUses == 1
                              ? "熟练进度 1/" + GameRules.TempoCardMasteryUses
                              : "新牌 0/" + GameRules.TempoCardMasteryUses),
                50f,
                4f,
                230f,
                14f,
                8,
                UiFactory.InkSoft,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UiFactory.Text(
                clickable,
                "TempoCardTitle",
                card.FamilyGlyph + " " + card.FamilyLabel + "  /  " + card.Title,
                49f,
                16f,
                238f,
                21f,
                13,
                UiFactory.Ink,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            Text rule = UiFactory.Text(
                clickable,
                "TempoRule",
                mastered ? card.MasteryRule : card.Rule,
                50f,
                36f,
                238f,
                19f,
                9,
                UiFactory.InkSoft,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Normal,
                1.02f);
            rule.supportRichText = false;
            rule.resizeTextForBestFit = true;
            rule.resizeTextMinSize = 8;
            rule.resizeTextMaxSize = 10;
            rule.verticalOverflow = VerticalWrapMode.Truncate;
            UiFactory.Image(clickable, "TempoCardRuleLine", 48f, 33f, 240f, 1f, UiFactory.WithAlpha(UiFactory.Ink, 0.16f));

            RectTransform frame = (RectTransform)clickable.parent;
            ButtonMotion motion = frame.GetComponent<ButtonMotion>();
            if (motion != null)
            {
                motion.ConfigureHover(new Vector2(6f, 0f), 1.02f, 0f);
            }
            int homeSiblingIndex = cardFrame.GetSiblingIndex();
            BattleCardDragHandler drag = clickable.gameObject.AddComponent<BattleCardDragHandler>();
            drag.ReleaseThreshold = 44f;
            drag.MaxUpwardTravel = 68f;
            drag.Configure(
                cardFrame,
                tray,
                motion,
                cardFrame.GetComponent<Image>(),
                releaseLine,
                clickable.Find("TempoState").GetComponent<Text>(),
                delegate
                {
                    PlayCardThen(cardFrame, delegate { ActivateTempoCard(captured); });
                },
                delegate { return available && InputReady() && !cardPlayBusy; },
                homeSiblingIndex);
        }

        private void BuildBattleTempoRail(RectTransform panel, CoreSnapshot snapshot)
        {
            RectTransform header = UiFactory.CutPanel(
                panel,
                "TempoHeader",
                12f,
                18f,
                112f,
                64f,
                UiFactory.WithAlpha(UiFactory.Night, 0.94f),
                UiFactory.WithAlpha(UiFactory.Amber, 0.76f),
                2f,
                true,
                5f,
                14);
            UiFactory.Image(header, "TempoAccent", 0f, 0f, 5f, 60f, UiFactory.Amber);
            UiFactory.Text(header, "TempoTitle", "临场牌", 14f, 6f, 86f, 22f, 14, UiFactory.White, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(
                header,
                "TempoFocus",
                "专注 " + snapshot.Focus + "/" + snapshot.MaxFocus,
                13f,
                31f,
                90f,
                21f,
                10,
                UiFactory.Ice,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);

            for (int i = 0; i < snapshot.TempoHand.Count && i < 3; i++)
            {
                TempoCardData card = GameRules.GetTempoCard(snapshot.TempoHand[i]);
                if (card == null)
                {
                    continue;
                }
                AddBattleTempoCard(panel, snapshot, card, "ABC"[i].ToString(), 12f, 88f + i * 94f);
            }

            string hint;
            if (snapshot.ActiveTempoCard != TempoCardKind.None)
            {
                hint = "本轮已用\n" + snapshot.ActiveTempoCardTitle;
            }
            else if (snapshot.Focus <= 0)
            {
                hint = "专注耗尽\n零损失可回流";
            }
            else if (snapshot.Phase == InterviewPhase.Outcome)
            {
                hint = snapshot.FocusGainedThisRound > 0 ? "专注回流 +1" : "专注未回流";
            }
            else
            {
                hint = "每轮一张\n用后扣 1 专注";
            }
            RectTransform footer = UiFactory.CutPanel(
                panel,
                "TempoFooter",
                12f,
                376f,
                112f,
                62f,
                UiFactory.WithAlpha(UiFactory.Steel, 0.9f),
                UiFactory.WithAlpha(UiFactory.Ice, 0.32f),
                1.5f,
                false,
                0f,
                12);
            UiFactory.Text(footer, "TempoFooterText", hint, 7f, 3f, 98f, 56f, 8, UiFactory.Ice, font, TextAnchor.MiddleCenter, FontStyle.Bold, 1.12f);
        }

        private void AddBattleTempoCard(
            RectTransform panel,
            CoreSnapshot snapshot,
            TempoCardData card,
            string slot,
            float x,
            float y)
        {
            bool active = snapshot.ActiveTempoCard == card.Kind;
            bool available = snapshot.Phase == InterviewPhase.Question &&
                             snapshot.ActiveTempoCard == TempoCardKind.None &&
                             snapshot.Focus > 0;
            TempoCardKind captured = card.Kind;
            RectTransform surface = UiFactory.CutPanel(
                panel,
                "TempoCard" + card.Id,
                x,
                y,
                112f,
                86f,
                active
                    ? UiFactory.WithAlpha(UiFactory.SkyPale, 0.96f)
                    : available ? UiFactory.WithAlpha(UiFactory.Paper, 0.96f) : UiFactory.WithAlpha(UiFactory.PaperMuted, 0.82f),
                active ? UiFactory.Crimson : UiFactory.WithAlpha(UiFactory.Ice, 0.46f),
                2f,
                true,
                4f,
                12);
            CanvasGroup group = surface.parent.gameObject.AddComponent<CanvasGroup>();
            group.alpha = available || active ? 1f : 0.72f;
            Button button = surface.gameObject.AddComponent<Button>();
            button.targetGraphic = surface.GetComponent<Image>();
            button.interactable = available;
            button.onClick.AddListener(delegate { ActivateTempoCard(captured); });
            UiFactory.CutPanel(surface, "TempoGlyph", 7f, 7f, 25f, 25f, active ? UiFactory.Crimson : UiFactory.Steel, UiFactory.Ink, 1.5f, false, 0f, 7);
            UiFactory.Text(surface, "TempoGlyphText", card.Glyph, 7f, 7f, 25f, 25f, 12, UiFactory.White, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Text(surface, "TempoSlot", slot + (active ? " · 已用" : available ? " · 可用" : " · 锁"), 36f, 6f, 69f, 15f, 7, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(surface, "TempoTitle", card.Title, 35f, 20f, 70f, 22f, 12, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Image(surface, "TempoRuleLine", 8f, 38f, 96f, 1f, UiFactory.WithAlpha(UiFactory.Ink, 0.18f));
            Text rule = UiFactory.Text(surface, "TempoRule", card.Rule, 8f, 42f, 96f, 39f, 7, UiFactory.InkSoft, font, TextAnchor.UpperLeft, FontStyle.Normal, 1.02f);
            rule.supportRichText = false;
            rule.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private bool BuildBattleEventStrip(RectTransform bubble, CoreSnapshot snapshot)
        {
            if (snapshot.ActiveEvent == null)
            {
                return false;
            }
            RectTransform strip = UiFactory.CutPanel(
                bubble,
                "BattleEventBanner",
                12f,
                10f,
                506f,
                48f,
                UiFactory.Amber,
                UiFactory.Ink,
                2f,
                false,
                0f,
                11);
            UiFactory.CutPanel(strip, "EventIcon", 7f, 9f, 27f, 27f, UiFactory.Crimson, UiFactory.Ink, 1.5f, false, 0f, 7);
            UiFactory.Text(strip, "EventIconText", "!", 7f, 9f, 27f, 27f, 13, UiFactory.White, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Text(
                strip,
                "EventText",
                "突发 " + snapshot.EventOrdinal + "/2 · " + snapshot.ActiveEvent.Title + "\n" + snapshot.ActiveEvent.Rule,
                42f,
                4f,
                456f,
                40f,
                10,
                UiFactory.Ink,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold,
                1.02f);
            return true;
        }

        private void BuildBattleAgendaStrip(
            RectTransform bubble,
            CoreSnapshot snapshot,
            float y,
            bool compact)
        {
            if (snapshot.ActiveAgenda == null)
            {
                return;
            }

            InterviewAgendaData agenda = snapshot.ActiveAgenda;
            float height = compact ? 40f : 72f;
            bool conceded = snapshot.AgendaConceded;
            RectTransform strip = UiFactory.CutPanel(
                bubble,
                "BattleAgenda",
                12f,
                y,
                506f,
                height,
                compact
                    ? UiFactory.WithAlpha(UiFactory.Paper, 0.72f)
                    : UiFactory.Hex("#F2E5C2"),
                UiFactory.WithAlpha(UiFactory.Ink, compact ? 0.18f : 0.34f),
                1.5f,
                false,
                0f,
                compact ? 7 : 10);
            UiFactory.Image(
                strip,
                "AgendaRail",
                0f,
                0f,
                5f,
                height - 2f,
                conceded ? UiFactory.Steel : UiFactory.Amber);

            if (compact)
            {
                string compactText = conceded
                    ? "交锋暂缓  /  " + agenda.Title + "  ·  审查 +" + snapshot.AgendaConcessionCost
                    : "交锋目标  /  " + agenda.Title + "  ·  " + agenda.Condition +
                      "  →  " + agenda.Reward;
                Text line = UiFactory.Text(
                    strip,
                    "AgendaCompactText",
                    compactText,
                    12f,
                    1f,
                    482f,
                    37f,
                    9,
                    UiFactory.Ink,
                    font,
                    TextAnchor.MiddleLeft,
                    FontStyle.Bold);
                line.resizeTextForBestFit = true;
                line.resizeTextMinSize = 8;
                line.resizeTextMaxSize = 10;
                line.verticalOverflow = VerticalWrapMode.Truncate;
                return;
            }

            UiFactory.Text(
                strip,
                "AgendaLabel",
                "本轮交锋  /  " + agenda.Title,
                12f,
                5f,
                374f,
                22f,
                12,
                UiFactory.RedDark,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UiFactory.Text(
                strip,
                "AgendaCondition",
                agenda.Condition,
                12f,
                27f,
                480f,
                19f,
                10,
                UiFactory.Ink,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UiFactory.Text(
                strip,
                "AgendaStakes",
                "兑现：" + agenda.Reward + "    ·    " + agenda.Penalty,
                12f,
                48f,
                480f,
                18f,
                9,
                UiFactory.InkSoft,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);

            if (snapshot.Phase == InterviewPhase.Question && !conceded)
            {
                UiFactory.CutButton(
                    strip,
                    "AgendaConcedeButton",
                    "暂缓 +" + snapshot.AgendaConcessionCost + " 审查",
                    394f,
                    5f,
                    102f,
                    24f,
                    UiFactory.SteelLight,
                    UiFactory.White,
                    font,
                    ConcedeRoundAgenda,
                    9,
                    false,
                    UiFactory.Ink,
                    TextAnchor.MiddleCenter,
                    9);
            }
            else
            {
                UiFactory.Text(
                    strip,
                    "AgendaState",
                    conceded ? "已暂缓" : "结算中",
                    394f,
                    5f,
                    102f,
                    24f,
                    10,
                    UiFactory.InkSoft,
                    font,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
            }
        }

        private void BuildBattleQuestionPhase(RectTransform panel, QuestionData question, CoreSnapshot snapshot, Color accent)
        {
            const float bubbleHeight = 372f;
            RectTransform bubble = BuildBattleSpeechBubble(panel, UiFactory.WithAlpha(accent, 0.98f), bubbleHeight);
            bool hasEvent = BuildBattleEventStrip(bubble, snapshot);
            BuildBattleAgendaStrip(bubble, snapshot, hasEvent ? 62f : 10f, false);
            float cursor = hasEvent ? 142f : 92f;
            string phase = snapshot.IsFinalReview
                ? snapshot.StageLabel + "  //  ROUND " + (snapshot.QuestionIndex + 1).ToString("00")
                : "第 " + (snapshot.QuestionIndex + 1).ToString("00") + " 问  /  QUESTION";
            if (snapshot.InterviewerFocus != InterviewerFocus.None)
            {
                phase += "  ·  " + snapshot.InterviewerFocusLabel;
            }
            UiFactory.Text(
                bubble,
                "QuestionKicker",
                phase,
                16f,
                cursor,
                500f,
                19f,
                10,
                UiFactory.RedDark,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UiFactory.Text(
                bubble,
                "Question",
                "“" + question.Prompt + "”",
                16f,
                cursor + 25f,
                500f,
                hasEvent ? 94f : 118f,
                question.Prompt.Length > 44 ? 20 : 23,
                UiFactory.Ink,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Bold,
                1.08f);
            UiFactory.Image(bubble, "QuestionRule", 16f, bubbleHeight - 78f, 500f, 1.5f, UiFactory.WithAlpha(UiFactory.Ink, 0.18f));
            string focusMeta = snapshot.InterviewerFocus == InterviewerFocus.None
                ? (snapshot.IsFinalReview
                    ? snapshot.FinalReviewEffect
                    : snapshotStyleLine(snapshot.InterviewerStyle))
                : "面试官惯性 / " + snapshot.InterviewerFocusEffect +
                  (snapshot.IsFinalReview
                      ? " · 审查底线 " + snapshot.FinalReviewPressureFloor
                      : "");
            UiFactory.Text(
                bubble,
                "QuestionMeta",
                focusMeta,
                16f,
                bubbleHeight - 70f,
                322f,
                40f,
                10,
                UiFactory.InkSoft,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Bold);
            Text questionMeta = bubble.Find("QuestionMeta").GetComponent<Text>();
            questionMeta.resizeTextForBestFit = true;
            questionMeta.resizeTextMinSize = 9;
            questionMeta.resizeTextMaxSize = 10;
            questionMeta.verticalOverflow = VerticalWrapMode.Truncate;

            AddEvidenceGuardButton(bubble, snapshot, 354f, bubbleHeight - 48f, 170f, 30f);
            if (answerOrder.Count == 0)
            {
                PrepareAnswerOrder(snapshot);
            }
            RectTransform hand = BuildBattleHand(panel);
            float handWidth = panel.rect.width;
            float handStart = (handWidth - 726f) * 0.5f;
            for (int i = 0; i < answerOrder.Count; i++)
            {
                AnswerKind kind = answerOrder[i];
                AddBattleHandCard(
                    hand,
                    "BattleAnswer" + i,
                    "ABC"[i].ToString(),
                    i,
                    question.GetOption(kind).Text,
                    handStart + i * 238f,
                    444f,
                    250f,
                    322f,
                    delegate { CommitAnswerChoice(kind); });
            }
        }

        private void BuildBattleFollowUpPhase(RectTransform panel, QuestionData question, CoreSnapshot snapshot, Color accent)
        {
            AnswerOptionData selected = question.GetOption(snapshot.SelectedKind ?? AnswerKind.Stretch);
            const float bubbleHeight = 408f;
            RectTransform bubble = BuildBattleSpeechBubble(panel, UiFactory.Crimson, bubbleHeight);
            bool hasEvent = BuildBattleEventStrip(bubble, snapshot);
            BuildBattleAgendaStrip(bubble, snapshot, hasEvent ? 62f : 10f, true);
            float cursor = hasEvent ? 108f : 56f;
            RectTransform spoken = UiFactory.CutPanel(
                bubble,
                "PlayedCardEcho",
                12f,
                cursor,
                508f,
                58f,
                UiFactory.Hex("#F2E5C2"),
                UiFactory.WithAlpha(UiFactory.Ink, 0.24f),
                1.5f,
                false,
                0f,
                10);
            UiFactory.Image(spoken, "SpokenRail", 0f, 0f, 5f, 54f, UiFactory.Amber);
            UiFactory.Text(spoken, "SpokenLabel", "你刚才说  /  PLAYED", 12f, 4f, 468f, 16f, 9, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text spokenText = UiFactory.Text(
                spoken,
                "SpokenText",
                "“" + selected.Text + "”",
                12f,
                21f,
                486f,
                32f,
                11,
                UiFactory.Ink,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Bold,
                1.02f);
            spokenText.supportRichText = false;
            spokenText.resizeTextForBestFit = true;
            spokenText.resizeTextMinSize = 10;
            spokenText.resizeTextMaxSize = 11;
            spokenText.verticalOverflow = VerticalWrapMode.Truncate;
            cursor += 64f;
            UiFactory.Text(bubble, "ProbeLabel", "面试官追问  /  PROBE", 16f, cursor, 496f, 17f, 10, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            cursor += 20f;
            Text replyText = UiFactory.Text(
                bubble,
                "ProbeReply",
                "“" + snapshot.Result.Reply + "”",
                16f,
                cursor,
                490f,
                49f,
                15,
                UiFactory.Ink,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Bold,
                1.04f);
            replyText.resizeTextForBestFit = true;
            replyText.resizeTextMinSize = 12;
            replyText.resizeTextMaxSize = 16;
            replyText.verticalOverflow = VerticalWrapMode.Truncate;
            Text probeText = UiFactory.Text(
                bubble,
                "ProbeQuestion",
                snapshot.Result.ProbeQuestion,
                26f,
                cursor + 54f,
                470f,
                Mathf.Max(38f, bubbleHeight - 92f - (cursor + 54f)),
                15,
                UiFactory.Ink,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Bold,
                1.05f);
            probeText.resizeTextForBestFit = true;
            probeText.resizeTextMinSize = 11;
            probeText.resizeTextMaxSize = 16;
            probeText.verticalOverflow = VerticalWrapMode.Truncate;
            UiFactory.Image(bubble, "ProbeQuestionRail", 16f, cursor + 55f, 4f, Mathf.Max(36f, bubbleHeight - 94f - (cursor + 54f)), UiFactory.WithAlpha(UiFactory.Crimson, 0.9f));

            AddEvidenceGuardButton(bubble, snapshot, 354f, bubbleHeight - 46f, 172f, 30f);
            if (followUpOrder.Count == 0)
            {
                PrepareFollowUpOrder(snapshot);
            }
            RectTransform hand = BuildBattleHand(panel);
            float handWidth = panel.rect.width;
            float handStart = (handWidth - 788f) * 0.5f;
            for (int i = 0; i < followUpOrder.Count; i++)
            {
                FollowUpData option = followUpOrder[i];
                AddBattleHandCard(
                    hand,
                    "BattleFollowUp" + option.Id,
                    "ABCD"[i].ToString(),
                    i,
                    option.Text,
                    handStart + i * 190f,
                    442f,
                    218f,
                    302f,
                    delegate { CommitFollowUpChoice(option); });
            }
        }

        private RectTransform BuildBattleHand(RectTransform panel)
        {
            RectTransform hand = UiFactory.Stretch(panel, "BattleHand");
            float releaseWidth = Mathf.Min(920f, panel.rect.width - 80f);
            Image releaseLine = UiFactory.Image(hand, "HandReleaseLine", (panel.rect.width - releaseWidth) * 0.5f, 516f, releaseWidth, 2f, UiFactory.WithAlpha(UiFactory.Amber, 0f));
            releaseLine.raycastTarget = false;
            return hand;
        }

        private void BuildBattleOutcomePhase(RectTransform panel, QuestionData question, CoreSnapshot snapshot, Color accent)
        {
            RoundResult round = snapshot.Result;
            RectTransform bubble = BuildBattleSpeechBubble(panel, UiFactory.WithAlpha(accent, 0.96f), 310f);
            UiFactory.Text(bubble, "ReactionMeta", "面试官即时反应  /  REACTION", 18f, 16f, 488f, 20f, 10, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(bubble, "ReactionMark", "“", 10f, 24f, 46f, 66f, 48, UiFactory.WithAlpha(UiFactory.Ink, 0.18f), font, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text reactionText = UiFactory.Text(
                bubble,
                "ReactionText",
                "“" + round.Reply + "”",
                48f,
                52f,
                462f,
                190f,
                round.Reply.Length > 46 ? 17 : 21,
                UiFactory.Ink,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold,
                1.08f);
            reactionText.resizeTextForBestFit = true;
            reactionText.resizeTextMinSize = 14;
            reactionText.resizeTextMaxSize = 22;
            reactionText.verticalOverflow = VerticalWrapMode.Truncate;
            UiFactory.Image(bubble, "ReactionRule", 18f, 262f, 490f, 1.5f, UiFactory.WithAlpha(UiFactory.Ink, 0.20f));
            UiFactory.Text(
                bubble,
                "ReactionFooter",
                "反应先发生，结果随后落定  /  AFTER THE ANSWER",
                18f,
                270f,
                490f,
                20f,
                10,
                UiFactory.InkSoft,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);

            RectTransform board = UiFactory.CutPanel(
                panel,
                "BattleOutcomeBoard",
                panel.rect.width - 1076f,
                492f,
                1060f,
                252f,
                UiFactory.Paper,
                UiFactory.Ink,
                3f,
                true,
                6f,
                16);
            UiFactory.GradientImage(
                board,
                "OutcomePaperTone",
                2f,
                2f,
                1048f,
                240f,
                UiFactory.WithAlpha(UiFactory.White, 0.12f),
                UiFactory.WithAlpha(UiFactory.Hex("#D8BE82"), 0.16f),
                false);
            RectTransform tape = UiFactory.Image(board, "OutcomeTape", 442f, -9f, 142f, 23f, UiFactory.WithAlpha(UiFactory.Amber, 0.88f)).rectTransform;
            tape.localEulerAngles = new Vector3(0f, 0f, -1.3f);
            UiFactory.Image(board, "OutcomeBoardRail", 0f, 14f, 5f, 34f, accent);
            UiFactory.Text(board, "OutcomeBoardTitle", "本轮面试记录  /  ROUND REVIEW", 20f, 9f, 480f, 24f, 11, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(
                board,
                "OutcomeBoardRound",
                "ROUND " + (snapshot.QuestionIndex + 1).ToString("00") + "  /  " + snapshot.TotalQuestions.ToString("00"),
                816f,
                9f,
                218f,
                24f,
                9,
                UiFactory.InkSoft,
                font,
                TextAnchor.MiddleRight,
                FontStyle.Bold);
            UiFactory.Image(board, "OutcomeHeaderRule", 20f, 42f, 1012f, 1.5f, UiFactory.WithAlpha(UiFactory.Ink, 0.24f));

            RectTransform review = UiFactory.Place(board, "OutcomeReview", 20f, 51f, 500f, 184f);
            Color outcomeAccent = round.HasFollowUp ? StanceColor(round.FollowUp.Stance) : KindTextColor(round.Kind);
            string outcomeIcon = round.HasFollowUp && round.FollowUp.Stance == ProbeStance.Evidence
                ? "✓"
                : round.HasFollowUp && round.FollowUp.Stance == ProbeStance.Boundary
                    ? "界"
                    : round.HasFollowUp && round.FollowUp.Stance == ProbeStance.Deflect ? "?" : "!";
            UiFactory.CutPanel(review, "ReviewIcon", 0f, 3f, 40f, 40f, outcomeAccent, UiFactory.Ink, 2f, true, 3f, 9);
            UiFactory.Text(review, "ReviewIconText", outcomeIcon, 0f, 3f, 40f, 40f, 16, UiFactory.Ink, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            string receiptTitle = round.HasFollowUp ? round.FollowUp.Label : GameRules.GetKindLabel(round.Kind) + " · 已作答";
            UiFactory.Text(review, "ReviewTitle", receiptTitle, 52f, 0f, 444f, 26f, 15, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text feedback = UiFactory.Text(review, "ReviewFeedback", round.Feedback, 52f, 29f, 444f, 55f, 11, UiFactory.InkSoft, font, TextAnchor.UpperLeft, FontStyle.Normal, 1.04f);
            feedback.resizeTextForBestFit = true;
            feedback.resizeTextMinSize = 9;
            feedback.resizeTextMaxSize = 12;
            feedback.verticalOverflow = VerticalWrapMode.Truncate;
            UiFactory.Image(review, "ReviewRule", 52f, 94f, 444f, 1.5f, UiFactory.WithAlpha(UiFactory.Ink, 0.18f));
            UiFactory.Text(review, "MechanismLabel", "本步后果", 52f, 101f, 444f, 16f, 9, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text mechanism = UiFactory.Text(
                review,
                "Mechanism",
                round.Mechanism,
                52f,
                119f,
                444f,
                56f,
                10,
                UiFactory.Ink,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Bold);
            mechanism.resizeTextForBestFit = true;
            mechanism.resizeTextMinSize = 9;
            mechanism.resizeTextMaxSize = 10;
            mechanism.verticalOverflow = VerticalWrapMode.Truncate;
            UiFactory.Image(board, "OutcomeColumnRule", 528f, 60f, 1.5f, 160f, UiFactory.WithAlpha(UiFactory.Ink, 0.20f));

            RectTransform summary = UiFactory.Place(board, "OutcomeSummary", 548f, 54f, 486f, 190f);
            string resultPressure = round.PressureDelta > 0 ? "+" + round.PressureDelta : round.PressureDelta.ToString();
            UiFactory.Text(
                summary,
                "ReviewDelta",
                "<color=#A33D35><b>本轮合计</b></color>   <size=17><b>" + FormatDelta(round.Delta, 13) + "</b></size>     <color=#7A4D13>审查 " + resultPressure + " → " + snapshot.Pressure + "</color>",
                0f,
                0f,
                486f,
                30f,
                12,
                UiFactory.Ink,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            Text pressure = UiFactory.Text(
                summary,
                "ReviewPressure",
                snapshot.PressureBandLabel + "  /  " + snapshot.PressureEffect,
                0f,
                34f,
                486f,
                38f,
                10,
                UiFactory.InkSoft,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Bold,
                1.02f);
            pressure.resizeTextForBestFit = true;
            pressure.resizeTextMinSize = 9;
            pressure.resizeTextMaxSize = 10;
            pressure.verticalOverflow = VerticalWrapMode.Truncate;

            float detailY = 76f;
            if (round.HasEvent)
            {
                Color eventFill = round.EventSucceeded
                    ? UiFactory.WithAlpha(UiFactory.Lime, 0.62f)
                    : UiFactory.WithAlpha(UiFactory.Red, 0.44f);
                RectTransform eventRow = UiFactory.Panel(summary, "EventReceipt", 0f, detailY, 486f, 22f, eventFill, UiFactory.WithAlpha(UiFactory.Ink, 0.32f), 1f, false, 0f, 5f);
                UiFactory.Image(eventRow, "EventReceiptRail", 0f, 0f, 5f, 20f, round.EventSucceeded ? UiFactory.Green : UiFactory.RedDark);
                Text eventText = UiFactory.Text(
                    eventRow,
                    "EventReceiptText",
                    "突发事件 · " + round.EventTitle + "  /  " + round.EventOutcome,
                    12f,
                    0f,
                    468f,
                    20f,
                    9,
                    UiFactory.Ink,
                    font,
                    TextAnchor.MiddleLeft,
                    FontStyle.Bold);
                eventText.resizeTextForBestFit = true;
                eventText.resizeTextMinSize = 8;
                eventText.resizeTextMaxSize = 10;
                eventText.verticalOverflow = VerticalWrapMode.Truncate;
                detailY += 24f;
            }
            if (round.HasTempoCard)
            {
                Color tempoFill = round.TempoCardMastered
                    ? UiFactory.WithAlpha(UiFactory.Amber, 0.78f)
                    : UiFactory.WithAlpha(UiFactory.SkyPale, 0.92f);
                RectTransform tempoRow = UiFactory.Panel(summary, "TempoReceipt", 0f, detailY, 486f, 22f, tempoFill, UiFactory.WithAlpha(UiFactory.Ink, 0.32f), 1f, false, 0f, 5f);
                UiFactory.Image(tempoRow, "TempoReceiptRail", 0f, 0f, 5f, 20f, round.TempoCardMastered ? UiFactory.Ink : UiFactory.Crimson);
                Text tempoText = UiFactory.Text(
                    tempoRow,
                    "TempoReceiptText",
                    (round.TempoCardMastered ? "熟练出牌 · " : "循环牌组 · ") +
                    round.TempoCardTitle + "  /  " + round.TempoCardOutcome,
                    12f,
                    0f,
                    468f,
                    20f,
                    9,
                    UiFactory.Ink,
                    font,
                    TextAnchor.MiddleLeft,
                    FontStyle.Bold);
                tempoText.resizeTextForBestFit = true;
                tempoText.resizeTextMinSize = 8;
                tempoText.resizeTextMaxSize = 10;
                tempoText.verticalOverflow = VerticalWrapMode.Truncate;
                detailY += 24f;
            }
            if (!string.IsNullOrEmpty(round.RhythmTitle))
            {
                Color rhythmFill = round.RhythmCompleted
                    ? UiFactory.WithAlpha(UiFactory.Amber, 0.82f)
                    : UiFactory.WithAlpha(UiFactory.Hex("#CFD9E4"), 0.88f);
                RectTransform rhythmRow = UiFactory.Panel(summary, "RhythmReceipt", 0f, detailY, 486f, 22f, rhythmFill, UiFactory.WithAlpha(UiFactory.Ink, 0.32f), 1f, false, 0f, 5f);
                UiFactory.Image(rhythmRow, "RhythmReceiptRail", 0f, 0f, 5f, 20f, UiFactory.Crimson);
                Text rhythmText = UiFactory.Text(
                    rhythmRow,
                    "RhythmReceiptText",
                    "牌势 · " + round.RhythmTitle + "  /  " + round.RhythmOutcome,
                    12f,
                    0f,
                    468f,
                    20f,
                    9,
                    UiFactory.Ink,
                    font,
                    TextAnchor.MiddleLeft,
                    FontStyle.Bold);
                rhythmText.resizeTextForBestFit = true;
                rhythmText.resizeTextMinSize = 8;
                rhythmText.resizeTextMaxSize = 10;
                rhythmText.verticalOverflow = VerticalWrapMode.Truncate;
            }

            bool last = snapshot.QuestionIndex == snapshot.TotalQuestions - 1;
            UiFactory.CutButton(
                summary,
                "NextButton",
                last ? "查看面试结果  →" : "收下评语，进入下一问  →",
                0f,
                157f,
                486f,
                31f,
                UiFactory.Crimson,
                UiFactory.White,
                font,
                NextQuestion,
                13,
                true,
                UiFactory.Ink,
                TextAnchor.MiddleCenter,
                12);
        }

        private void AddBattleHandCard(
            RectTransform panel,
            string name,
            string slot,
            int handIndex,
            string bodyText,
            float x,
            float y,
            float width,
            float height,
            UnityAction commit)
        {
            int fanRow = width < 250f ? 4 : 3;
            float fanTilt;
            if (fanRow == 3)
            {
                fanTilt = handIndex == 0 ? 8f : handIndex == 1 ? 0f : -8f;
            }
            else
            {
                fanTilt = handIndex == 0 ? 10f : handIndex == 1 ? 3f : handIndex == 2 ? -3f : -10f;
            }
            float fanY = fanRow == 3
                ? (handIndex == 1 ? -12f : 54f)
                : (handIndex == 1 || handIndex == 2 ? -20f : 50f);

            Button button = UiFactory.CutButton(
                panel,
                name,
                "",
                x,
                y,
                width,
                height,
                UiFactory.Paper,
                UiFactory.Ink,
                font,
                null,
                13,
                true,
                UiFactory.Ink,
                TextAnchor.MiddleLeft,
                14);
            RectTransform cardFrame = (RectTransform)button.transform.parent;
            cardFrame.pivot = new Vector2(0.5f, 0.5f);
            cardFrame.anchoredPosition = new Vector2(x + width * 0.5f, -(y + fanY + height * 0.5f));
            Transform oldLabel = button.transform.Find("Label");
            if (oldLabel != null)
            {
                oldLabel.gameObject.SetActive(false);
            }
            ButtonMotion motion = cardFrame.GetComponent<ButtonMotion>();
            if (motion != null && motion.HoverRail != null)
            {
                motion.HoverRail.gameObject.SetActive(false);
            }

            RectTransform clickable = (RectTransform)button.transform;
            Image cardOutline = cardFrame.GetComponent<Image>();
            PopulateBattleCardFace(clickable, width, height, slot, handIndex, bodyText, false);

            Transform stagePanel = panel.parent;
            const float previewWidth = 336f;
            const float previewHeight = 392f;
            float panelWidth = stagePanel is RectTransform
                ? ((RectTransform)stagePanel).rect.width
                : 1238f;
            float previewCenterX = Mathf.Clamp(
                x + width * 0.5f,
                previewWidth * 0.5f + 18f,
                Mathf.Max(previewWidth * 0.5f + 18f, panelWidth - previewWidth * 0.5f - 18f));
            RectTransform previewFill = UiFactory.CutPanel(
                stagePanel,
                name + "Inspect",
                previewCenterX - previewWidth * 0.5f,
                170f,
                previewWidth,
                previewHeight,
                UiFactory.Hex("#FFF6D8"),
                UiFactory.Ink,
                4f,
                true,
                12f,
                18);
            RectTransform previewRoot = (RectTransform)previewFill.parent;
            previewRoot.pivot = new Vector2(0.5f, 0.5f);
            previewRoot.anchoredPosition = new Vector2(previewCenterX, -(170f + previewHeight * 0.5f));
            previewRoot.localEulerAngles = new Vector3(0f, 0f, handIndex == 0 ? -0.8f : handIndex == 3 ? 0.8f : 0f);
            PopulateBattleCardFace(previewFill, previewWidth, previewHeight, slot, handIndex, bodyText, true);
            CanvasGroup previewGroup = previewRoot.gameObject.AddComponent<CanvasGroup>();
            previewGroup.alpha = 0f;
            previewGroup.interactable = false;
            previewGroup.blocksRaycasts = false;

            cardFrame.localEulerAngles = new Vector3(0f, 0f, fanTilt);
            if (motion != null)
            {
                motion.ConfigureHover(new Vector2(0f, 34f), 1.065f, 0f);
            }
            HoverPreviewRelay previewRelay = cardFrame.gameObject.AddComponent<HoverPreviewRelay>();
            previewRelay.PreviewRoot = previewRoot;
            previewRelay.PreviewGroup = previewGroup;
            Graphic releaseLine = null;
            Transform releaseLineTransform = panel.Find("HandReleaseLine");
            if (releaseLineTransform != null)
            {
                releaseLine = releaseLineTransform.GetComponent<Graphic>();
            }
            int homeSiblingIndex = cardFrame.GetSiblingIndex();
            BattleCardDragHandler drag = clickable.gameObject.AddComponent<BattleCardDragHandler>();
            drag.Configure(
                cardFrame,
                panel,
                motion,
                cardOutline,
                releaseLine,
                null,
                delegate { PlayCardThen(cardFrame, commit); },
                delegate { return InputReady() && !cardPlayBusy; },
                homeSiblingIndex);
            drag.InspectGroup = previewGroup;
        }

        private void PopulateBattleCardFace(
            RectTransform clickable,
            float width,
            float height,
            string slot,
            int artIndex,
            string bodyText,
            bool inspect)
        {
            float innerWidth = width - 4f;
            float innerHeight = height - 4f;
            float artHeight = inspect ? 156f : Mathf.Clamp(height * 0.43f, 132f, 148f);
            RectTransform artWell = UiFactory.CutPanel(
                clickable,
                "BattleCardArtFrame",
                8f,
                8f,
                innerWidth - 12f,
                artHeight,
                UiFactory.Hex("#3457C9"),
                UiFactory.Ink,
                2f,
                false,
                0f,
                10);
            Sprite art = LoadSprite("card_art_reply_" + "abcd"[Mathf.Clamp(artIndex, 0, 3)]);
            if (art != null)
            {
                RectTransform artRect = UiFactory.Place(artWell, "BattleCardArt", 2f, 2f, innerWidth - 16f, artHeight - 4f);
                RawImage raw = artRect.gameObject.AddComponent<RawImage>();
                raw.texture = art.texture;
                raw.uvRect = new Rect(0f, 0.19f, 1f, 0.62f);
                raw.color = Color.white;
                raw.raycastTarget = false;
            }
            RectTransform suit = UiFactory.CutPanel(
                clickable,
                "BattleCardSuit",
                15f,
                15f,
                inspect ? 38f : 34f,
                inspect ? 38f : 34f,
                UiFactory.Hex("#17233D"),
                UiFactory.Hex("#FFF6D8"),
                2f,
                true,
                3f,
                9);
            UiFactory.Text(
                suit,
                "BattleCardSuitText",
                slot,
                0f,
                0f,
                inspect ? 34f : 30f,
                inspect ? 34f : 30f,
                inspect ? 17 : 15,
                UiFactory.White,
                font,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);

            float bodyY = artHeight + 16f;
            float bodyHeight = innerHeight - bodyY - 8f;
            RectTransform bodySurface = UiFactory.CutPanel(
                clickable,
                "BattleCardBodySurface",
                8f,
                bodyY,
                innerWidth - 12f,
                bodyHeight,
                inspect ? UiFactory.Hex("#FFFBEA") : UiFactory.Hex("#FFF3D2"),
                UiFactory.WithAlpha(UiFactory.Ink, 0.26f),
                1.5f,
                false,
                0f,
                8);
            int bodyMax = inspect ? 24 : (width < 250f ? 19 : 21);
            Text body = UiFactory.Text(
                bodySurface,
                "BattleCardBody",
                bodyText,
                inspect ? 14f : 10f,
                inspect ? 12f : 8f,
                innerWidth - (inspect ? 42f : 36f),
                bodyHeight - (inspect ? 32f : 16f),
                bodyMax,
                UiFactory.Ink,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Bold,
                1.06f);
            body.supportRichText = false;
            body.resizeTextForBestFit = true;
            body.resizeTextMinSize = inspect ? 16 : (width < 250f ? 13 : 14);
            body.resizeTextMaxSize = bodyMax;
            body.verticalOverflow = VerticalWrapMode.Truncate;
            if (inspect)
            {
                UiFactory.Text(
                    bodySurface,
                    "InspectHint",
                    IsMobileLayout ? "按住检视 · 向上拖出" : "悬停检视 · 向上拖出",
                    14f,
                    bodyHeight - 18f,
                    innerWidth - 42f,
                    15f,
                    8,
                    UiFactory.InkSoft,
                    font,
                    TextAnchor.MiddleRight,
                    FontStyle.Bold);
            }
        }

        private void BuildInterviewPanel(CoreSnapshot snapshot, float x, float y, float width, float height, bool allowReaction = true)
        {
            RectTransform panel = UiFactory.CutPanel(screenRoot, "InterviewPanel", x, y, width, height, UiFactory.Paper, UiFactory.Ink, 3f, true, 10f, 28);
            QuestionData question = snapshot.CurrentQuestion;
            if (question == null)
            {
                return;
            }
            Sprite interviewerPortrait = LoadSprite(snapshot.Resume.InterviewerPortrait);
            string topic = snapshot.Phase == InterviewPhase.FollowUp ? "审查追问" : snapshot.Phase == InterviewPhase.Outcome ? "本轮反馈" : question.Topic;
            Color topicFill = snapshot.Phase == InterviewPhase.FollowUp ? UiFactory.Red : UiFactory.Sky;

            InterviewerMood mood = InterviewerMood.Neutral;
            string cue = "";
            string symbol = "";
            Color reactionAccent = UiFactory.Sky;
            bool reactionPlayed = allowReaction && ResolveInterviewerReaction(
                snapshot,
                out mood,
                out cue,
                out symbol,
                out reactionAccent);
            Color auraAccent = reactionPlayed ? reactionAccent : UiFactory.Sky;

            RectTransform puppet = UiFactory.Place(panel, "InterviewerPuppet", 18f, 18f, 174f, 174f);
            puppet.pivot = new Vector2(0.5f, 0.5f);
            puppet.anchoredPosition = new Vector2(105f, -105f);

            RectTransform auraFill = UiFactory.CutPanel(
                puppet,
                "InterviewerReactionAura",
                -8f,
                -8f,
                190f,
                190f,
                UiFactory.WithAlpha(auraAccent, 0.18f),
                auraAccent,
                4f,
                false,
                0f,
                27);
            CanvasGroup auraGroup = auraFill.parent.gameObject.AddComponent<CanvasGroup>();
            auraGroup.alpha = 0f;
            auraGroup.interactable = false;
            auraGroup.blocksRaycasts = false;

            RectTransform portraitFrame = UiFactory.CutPanel(puppet, "InterviewerPortraitFrame", 0f, 0f, 174f, 174f, UiFactory.White, UiFactory.Ink, 3f, true, 6f, 22);
            if (interviewerPortrait != null)
            {
                UiFactory.SpriteImage(portraitFrame, "InterviewerPortrait", 7f, 7f, 160f, 160f, interviewerPortrait, Color.white);
            }

            RectTransform badgeFill = UiFactory.CutPanel(
                puppet,
                "InterviewerReactionBadge",
                40f,
                -21f,
                134f,
                41f,
                UiFactory.Paper,
                UiFactory.Ink,
                2f,
                true,
                4f,
                15);
            RectTransform badgeRoot = (RectTransform)badgeFill.parent;
            CanvasGroup badgeGroup = badgeRoot.gameObject.AddComponent<CanvasGroup>();
            badgeGroup.alpha = 0f;
            badgeGroup.interactable = false;
            badgeGroup.blocksRaycasts = false;
            UiFactory.CutPanel(badgeFill, "ReactionIconTile", 4f, 4f, 26f, 26f, auraAccent, UiFactory.Ink, 1.5f, false, 0f, 8);
            UiFactory.Text(badgeFill, "ReactionIconText", symbol, 4f, 4f, 26f, 26f, 13, UiFactory.Ink, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Text(badgeFill, "ReactionCueText", cue, 35f, 0f, 88f, 34f, 11, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);

            InterviewerReaction reaction = puppet.gameObject.AddComponent<InterviewerReaction>();
            reaction.Bind(
                puppet,
                badgeRoot,
                badgeGroup,
                auraGroup,
                reactionPlayed ? mood : InterviewerMood.Neutral);

            RectTransform seatTag = UiFactory.CutPanel(
                panel,
                "OpponentSeat",
                24f,
                24f,
                62f,
                24f,
                UiFactory.Crimson,
                UiFactory.Ink,
                1.5f,
                true,
                2f,
                9);
            UiFactory.Text(
                seatTag,
                "OpponentSeatText",
                "对手席",
                0f,
                0f,
                62f,
                24f,
                9,
                UiFactory.White,
                font,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);

            RectTransform namePlate = UiFactory.CutPanel(panel, "InterviewerNamePlate", 18f, 178f, 174f, 44f, UiFactory.Steel, UiFactory.Ink, 2f, true, 4f, 14);
            UiFactory.Text(namePlate, "InterviewerName", snapshot.Resume.InterviewerName + "  /  " + snapshot.InterviewerStyleLabel, 0f, 5f, 174f, 17f, 9, UiFactory.Ice, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Text(namePlate, "InterviewerTitle", snapshot.Resume.InterviewerTitle, 0f, 21f, 174f, 19f, 11, UiFactory.White, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (snapshot.Phase != InterviewPhase.Finished)
            {
                BuildTempoHand(panel, snapshot);
            }
            UiFactory.CutPanel(panel, "TopicTag", 762f, 18f, 102f, 30f, topicFill, UiFactory.Ink, 2f, false, 0f, 12);
            UiFactory.Text(panel, "TopicText", topic, 762f, 18f, 102f, 30f, 10, UiFactory.Ink, font, TextAnchor.MiddleCenter, FontStyle.Bold);

            if (snapshot.Phase == InterviewPhase.Question)
            {
                BuildQuestionPhase(panel, question, snapshot);
            }
            else if (snapshot.Phase == InterviewPhase.FollowUp)
            {
                BuildFollowUpPhase(panel, question, snapshot);
            }
            else
            {
                BuildOutcomePhase(panel, question, snapshot);
            }
        }

        private bool ResolveInterviewerReaction(
            CoreSnapshot snapshot,
            out InterviewerMood mood,
            out string cue,
            out string symbol,
            out Color accent)
        {
            mood = InterviewerMood.Neutral;
            cue = "";
            symbol = "";
            accent = UiFactory.Sky;
            string key = "";

            if (snapshot.Phase == InterviewPhase.Question &&
                snapshot.InterviewerFocus != InterviewerFocus.None)
            {
                key = "focus:" + snapshot.QuestionIndex + ":" + snapshot.InterviewerFocus;
                cue = snapshot.InterviewerFocusCue;
                if (snapshot.InterviewerFocus == InterviewerFocus.Details)
                {
                    mood = InterviewerMood.Curious;
                    symbol = "细";
                    accent = UiFactory.Amber;
                }
                else if (snapshot.InterviewerFocus == InterviewerFocus.Consistency)
                {
                    mood = InterviewerMood.Skeptical;
                    symbol = "账";
                    accent = UiFactory.Sky;
                }
                else
                {
                    mood = InterviewerMood.Alarmed;
                    symbol = "压";
                    accent = UiFactory.Red;
                }
            }
            else if (snapshot.Phase == InterviewPhase.FollowUp)
            {
                AnswerKind kind = snapshot.SelectedKind ?? AnswerKind.Honest;
                key = "follow:" + snapshot.QuestionIndex + ":" + kind;
                if (kind == AnswerKind.Honest)
                {
                    mood = InterviewerMood.Approving;
                    cue = "嗯，听着踏实";
                    symbol = "好";
                    accent = UiFactory.Green;
                }
                else if (kind == AnswerKind.Polish)
                {
                    mood = InterviewerMood.Curious;
                    cue = "这个说法……有意思";
                    symbol = "?";
                    accent = UiFactory.Amber;
                }
                else
                {
                    mood = InterviewerMood.Alarmed;
                    cue = "等等，这个跨度不小";
                    symbol = "!";
                    accent = UiFactory.Red;
                }
            }
            else if (snapshot.Phase == InterviewPhase.Outcome && snapshot.Result != null)
            {
                RoundResult round = snapshot.Result;
                if (round.HasFollowUp)
                {
                    ProbeStance stance = round.FollowUp.Stance;
                    key = "outcome:" + snapshot.QuestionIndex + ":" + stance;
                    if (stance == ProbeStance.Evidence)
                    {
                        mood = InterviewerMood.Approving;
                        cue = "这点倒是能对上";
                        symbol = "对";
                        accent = UiFactory.Green;
                    }
                    else if (stance == ProbeStance.Boundary)
                    {
                        mood = InterviewerMood.Approving;
                        cue = "分寸拿捏住了";
                        symbol = "稳";
                        accent = UiFactory.Sky;
                    }
                    else if (stance == ProbeStance.Deflect)
                    {
                        mood = InterviewerMood.Skeptical;
                        cue = "嗯……先记下";
                        symbol = "…";
                        accent = UiFactory.Hex("#E5A51B");
                    }
                    else
                    {
                        mood = InterviewerMood.Displeased;
                        cue = "这已经圆不回来了";
                        symbol = "!";
                        accent = UiFactory.Red;
                    }
                }
                else
                {
                    key = "outcome:" + snapshot.QuestionIndex + ":" + round.Kind;
                    if (round.Kind == AnswerKind.Honest)
                    {
                        mood = InterviewerMood.Approving;
                        cue = "嗯，听着踏实";
                        symbol = "好";
                        accent = UiFactory.Green;
                    }
                    else if (round.Kind == AnswerKind.Polish)
                    {
                        mood = InterviewerMood.Curious;
                        cue = "这个说法……有意思";
                        symbol = "?";
                        accent = UiFactory.Amber;
                    }
                    else
                    {
                        mood = InterviewerMood.Alarmed;
                        cue = "等等，这个跨度不小";
                        symbol = "!";
                        accent = UiFactory.Red;
                    }
                }
            }

            if (mood == InterviewerMood.Neutral || key == lastInterviewerReactionKey)
            {
                return false;
            }
            lastInterviewerReactionKey = key;
            return true;
        }

        private void BuildTempoHand(RectTransform panel, CoreSnapshot snapshot)
        {
            RectTransform header = UiFactory.CutPanel(
                panel,
                "TempoHeader",
                18f,
                232f,
                174f,
                48f,
                UiFactory.Steel,
                UiFactory.Ink,
                2f,
                false,
                0f,
                12);
            UiFactory.Image(header, "TempoHeaderRail", 0f, 0f, 5f, 44f, UiFactory.Crimson);
            UiFactory.Text(
                header,
                "TempoTitle",
                "临场牌",
                14f,
                5f,
                72f,
                21f,
                13,
                UiFactory.White,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UiFactory.Text(
                header,
                "TempoFocus",
                "专注 " + snapshot.Focus + "/" + snapshot.MaxFocus,
                82f,
                5f,
                82f,
                21f,
                10,
                UiFactory.Ice,
                font,
                TextAnchor.MiddleRight,
                FontStyle.Bold);
            string headHint = snapshot.ActiveTempoCard == TempoCardKind.None
                ? "每轮 1 张 · 使用后耗 1 专注"
                : "本轮已用 · " + snapshot.ActiveTempoCardTitle;
            UiFactory.Text(
                header,
                "TempoHint",
                headHint,
                14f,
                26f,
                150f,
                17f,
                8,
                UiFactory.Ice,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);

            for (int i = 0; i < snapshot.TempoHand.Count && i < 3; i++)
            {
                TempoCardKind kind = snapshot.TempoHand[i];
                TempoCardData card = GameRules.GetTempoCard(kind);
                if (card == null)
                {
                    continue;
                }
                AddTempoCardButton(
                    panel,
                    snapshot,
                    card,
                    "ABC"[i].ToString(),
                    18f,
                    288f + i * 108f,
                    174f,
                    100f);
            }

            string footerTitle;
            string footerDetail;
            if (snapshot.Phase == InterviewPhase.Outcome && snapshot.Result != null)
            {
                footerTitle = snapshot.Result.HasTempoCard
                    ? "本轮出牌 · " + snapshot.Result.TempoCardTitle
                    : "本轮未出牌";
                if (snapshot.FocusGainedThisRound > 0)
                {
                    footerDetail = "专注回流 +1  →  " + snapshot.Focus + "/" + snapshot.MaxFocus;
                }
                else if (snapshot.Focus >= snapshot.MaxFocus)
                {
                    footerDetail = "专注已满，未继续累积";
                }
                else
                {
                    footerDetail = "本轮有损失，专注未回流";
                }
            }
            else if (snapshot.ActiveTempoCard != TempoCardKind.None)
            {
                footerTitle = "临场牌已锁定";
                footerDetail = "专注已支付 · 结算后查看回流";
            }
            else if (snapshot.Focus <= 0)
            {
                footerTitle = "专注耗尽";
                footerDetail = "零损失完成回合，可回流 1 点";
            }
            else
            {
                footerTitle = "出牌或留作后手";
                footerDetail = "可信、诚信零损失则回流 1 专注";
            }
            RectTransform footer = UiFactory.CutPanel(
                panel,
                "TempoFooter",
                18f,
                616f,
                174f,
                64f,
                UiFactory.PaperMuted,
                UiFactory.WithAlpha(UiFactory.Ink, 0.55f),
                1.5f,
                false,
                0f,
                10);
            UiFactory.Text(
                footer,
                "TempoFooterTitle",
                footerTitle,
                9f,
                7f,
                156f,
                20f,
                10,
                UiFactory.Ink,
                font,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UiFactory.Text(
                footer,
                "TempoFooterDetail",
                footerDetail,
                8f,
                28f,
                158f,
                28f,
                8,
                UiFactory.InkSoft,
                font,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
        }

        private void AddTempoCardButton(
            RectTransform panel,
            CoreSnapshot snapshot,
            TempoCardData card,
            string slot,
            float x,
            float y,
            float width,
            float height)
        {
            bool active = snapshot.ActiveTempoCard == card.Kind;
            bool available = snapshot.Phase == InterviewPhase.Question &&
                             snapshot.ActiveTempoCard == TempoCardKind.None &&
                             snapshot.Focus > 0;
            Color surface = active
                ? UiFactory.SkyPale
                : available ? UiFactory.White : UiFactory.PaperMuted;
            string state = active ? "本轮已用" : available ? "临场牌" : "已锁定";
            TempoCardKind captured = card.Kind;
            Button button = UiFactory.CutButton(
                panel,
                "TempoCard" + card.Id,
                "",
                x,
                y,
                width,
                height,
                surface,
                UiFactory.Ink,
                font,
                delegate { ActivateTempoCard(captured); },
                11,
                true,
                active ? UiFactory.Crimson : UiFactory.Ink,
                TextAnchor.MiddleLeft,
                12);
            button.interactable = available;
            ColorBlock buttonColors = button.colors;
            buttonColors.disabledColor = Color.white;
            button.colors = buttonColors;
            RectTransform clickable = (RectTransform)button.transform;
            Transform labelTransform = clickable.Find("Label");
            if (labelTransform != null)
            {
                labelTransform.gameObject.SetActive(false);
            }
            RectTransform glyph = UiFactory.CutPanel(
                clickable,
                "TempoGlyph",
                8f,
                11f,
                29f,
                29f,
                active ? UiFactory.Crimson : UiFactory.Steel,
                UiFactory.Ink,
                1.5f,
                false,
                0f,
                7);
            glyph.GetComponent<Graphic>().raycastTarget = false;
            UiFactory.Text(
                glyph,
                "TempoGlyphText",
                card.Glyph,
                0f,
                0f,
                29f,
                29f,
                12,
                UiFactory.White,
                font,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            Text slotText = UiFactory.Text(
                clickable,
                "TempoSlot",
                slot + "  /  " + state,
                43f,
                7f,
                121f,
                15f,
                8,
                UiFactory.InkSoft,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            slotText.supportRichText = false;
            Text titleText = UiFactory.Text(
                clickable,
                "TempoCardTitle",
                card.Title,
                42f,
                22f,
                122f,
                23f,
                13,
                UiFactory.Ink,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            titleText.supportRichText = false;
            UiFactory.Image(clickable, "TempoRuleDivider", 12f, 47f, 151f, 1.5f, UiFactory.WithAlpha(UiFactory.Ink, 0.16f));
            Text ruleText = UiFactory.Text(
                clickable,
                "TempoRule",
                card.Rule,
                11f,
                52f,
                152f,
                42f,
                9,
                UiFactory.InkSoft,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Normal,
                1.0f);
            ruleText.supportRichText = false;
            ruleText.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private bool AddActiveEventBanner(RectTransform panel, CoreSnapshot snapshot)
        {
            if (snapshot.ActiveEvent == null)
            {
                return false;
            }

            RectTransform banner = UiFactory.CutPanel(
                panel,
                "EventBanner",
                208f,
                8f,
                540f,
                30f,
                UiFactory.Amber,
                UiFactory.Ink,
                2f,
                false,
                0f,
                10);
            UiFactory.CutPanel(
                banner,
                "EventIcon",
                5f,
                4f,
                28f,
                20f,
                UiFactory.Crimson,
                UiFactory.Ink,
                1.5f,
                false,
                0f,
                6);
            UiFactory.Text(
                banner,
                "EventIconText",
                "!",
                5f,
                4f,
                28f,
                20f,
                12,
                UiFactory.White,
                font,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            string eventText =
                "<b>突发 " + snapshot.EventOrdinal + "/2 · " + snapshot.ActiveEvent.Title + "</b>  /  " +
                snapshot.ActiveEvent.Rule;
            UiFactory.Text(
                banner,
                "EventText",
                eventText,
                40f,
                0f,
                492f,
                28f,
                9,
                UiFactory.Ink,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            return true;
        }

        private void BuildQuestionPhase(RectTransform panel, QuestionData question, CoreSnapshot snapshot)
        {
            InterviewerStyle style = snapshot.InterviewerStyle;
            string phaseLabel = snapshot.IsFinalReview
                ? snapshot.StageLabel + "  //  ROUND " + (snapshot.QuestionIndex + 1).ToString("00")
                : "QUESTION  " + (snapshot.QuestionIndex + 1).ToString("00");
            if (!AddActiveEventBanner(panel, snapshot))
            {
                UiFactory.Text(panel, "PhaseIndex", phaseLabel, 208f, 16f, 320f, 20f, 10, snapshot.IsFinalReview ? UiFactory.RedDark : UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            RectTransform bubble = UiFactory.CutPanel(panel, "SpeechBubble", 208f, 42f, 648f, 138f, UiFactory.White, UiFactory.Crimson, 3f, true, 6f, 20);
            UiFactory.Image(bubble, "SpeechRail", 0f, 0f, 5f, 140f, UiFactory.Crimson);
            UiFactory.Text(bubble, "QuoteMark", "“", 16f, -8f, 52f, 66f, 58, UiFactory.Red, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(bubble, "Question", question.Prompt, 54f, 16f, 558f, 80f, 21, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold, 1.06f);
            string questionMeta = snapshot.IsFinalReview
                ? snapshot.FinalReviewEffect
                : "对手意图牌  /  " + snapshotStyleLine(style);
            UiFactory.Text(bubble, "QuestionMeta", questionMeta, 54f, 108f, 500f, 20f, 10, snapshot.IsFinalReview ? UiFactory.RedDark : UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            RectTransform intentTag = UiFactory.CutPanel(bubble, "IntentTag", 558f, 10f, 64f, 22f, UiFactory.Crimson, UiFactory.Ink, 1.5f, false, 0f, 8);
            UiFactory.Text(intentTag, "IntentTagText", "意图", 0f, 0f, 64f, 22f, 9, UiFactory.White, font, TextAnchor.MiddleCenter, FontStyle.Bold);

            BuildCardTable(panel, 188f, 520f, "出牌桌  //  选择一张回应牌打出");
            AddEvidenceGuardButton(panel, snapshot, 640f, 196f, 214f, 34f);
            if (answerOrder.Count == 0)
            {
                PrepareAnswerOrder(snapshot);
            }
            for (int i = 0; i < answerOrder.Count; i++)
            {
                AddAnswerButton(
                    panel,
                    "AnswerSlot" + i,
                    answerOrder[i],
                    "ABC"[i].ToString(),
                    i,
                    question,
                    210f + i * 216f,
                    i == 1 ? 292f : 304f,
                    208f,
                    370f);
            }
        }

        private void PrepareAnswerOrder(CoreSnapshot snapshot)
        {
            answerOrder.Clear();
            answerOrder.Add(AnswerKind.Honest);
            answerOrder.Add(AnswerKind.Polish);
            answerOrder.Add(AnswerKind.Stretch);
            int seed = unchecked(
                Environment.TickCount * 37 +
                snapshot.QuestionIndex * 6151 +
                (int)snapshot.InterviewerStyle * 4201);
            GameRules.ShuffleAnswerOptions(
                answerOrder,
                new System.Random(seed),
                lastAnswerOrderSignature);
            lastAnswerOrderSignature = GameRules.AnswerOrderSignature(answerOrder);
        }

        private RectTransform BuildCardTable(RectTransform panel, float y, float height, string caption)
        {
            RectTransform table = UiFactory.CutPanel(
                panel,
                "CardTable",
                198f,
                y,
                664f,
                height,
                UiFactory.Hex("#244766"),
                UiFactory.Ink,
                3f,
                true,
                6f,
                24);
            UiFactory.Image(table, "TableTopRule", 14f, 8f, 632f, 2f, UiFactory.WithAlpha(UiFactory.Ice, 0.22f));
            UiFactory.Image(table, "TableTopAccent", 14f, 7f, 92f, 4f, UiFactory.Amber);
            UiFactory.Text(
                table,
                "TableCaption",
                caption,
                18f,
                12f,
                410f,
                22f,
                11,
                UiFactory.Ice,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UiFactory.Text(
                table,
                "PlayZoneLabel",
                "PLAY ZONE",
                548f,
                12f,
                92f,
                22f,
                9,
                UiFactory.WithAlpha(UiFactory.Ice, 0.68f),
                font,
                TextAnchor.MiddleRight,
                FontStyle.Bold);
            return table;
        }

        private void AddAnswerButton(
            RectTransform panel,
            string name,
            AnswerKind kind,
            string slot,
            int handIndex,
            QuestionData question,
            float x,
            float y,
            float width,
            float height)
        {
            AnswerOptionData option = question.GetOption(kind);
            Color surface = UiFactory.White;
            Color border = UiFactory.Ink;
            RectTransform cardFrame = null;
            Button button = UiFactory.CutButton(
                panel,
                name,
                "",
                x,
                y,
                width,
                height,
                surface,
                UiFactory.Ink,
                font,
                delegate { ChooseAnswer(kind); },
                17,
                true,
                border,
                TextAnchor.MiddleLeft,
                22);
            cardFrame = (RectTransform)button.transform.parent;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(delegate { PlayCardThen(cardFrame, delegate { CommitAnswerChoice(kind); }); });
            Transform oldLabel = button.transform.Find("Label");
            if (oldLabel != null)
            {
                oldLabel.gameObject.SetActive(false);
            }

            RectTransform clickable = (RectTransform)button.transform;
            UiFactory.CutPanel(
                clickable,
                "CardInner",
                7f,
                7f,
                width - 14f,
                height - 14f,
                UiFactory.WithAlpha(UiFactory.White, 0f),
                UiFactory.WithAlpha(UiFactory.Ink, 0.12f),
                1f,
                false,
                0f,
                17);
            RectTransform header = UiFactory.CutPanel(
                clickable,
                "CardHeader",
                10f,
                10f,
                width - 20f,
                44f,
                UiFactory.Steel,
                UiFactory.Ink,
                1.5f,
                false,
                0f,
                12);
            RectTransform suit = UiFactory.CutPanel(
                header,
                "CardSuit",
                7f,
                7f,
                30f,
                30f,
                UiFactory.Amber,
                UiFactory.Ink,
                1.5f,
                false,
                0f,
                8);
            UiFactory.Text(suit, "CardSuitText", slot, 0f, 0f, 30f, 30f, 15, UiFactory.Ink, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Text(header, "CardKind", "回应牌", 45f, 6f, 126f, 17f, 11, UiFactory.White, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(header, "CardHand", "现场作答  /  HAND CARD", 45f, 23f, 138f, 15f, 7, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text body = UiFactory.Text(
                clickable,
                "CardBody",
                option.Text,
                17f,
                65f,
                width - 34f,
                height - 122f,
                15,
                UiFactory.Ink,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Bold,
                1.12f);
            body.supportRichText = false;
            RectTransform footer = UiFactory.CutPanel(
                clickable,
                "CardFooter",
                10f,
                height - 47f,
                width - 20f,
                36f,
                UiFactory.PaperMuted,
                UiFactory.WithAlpha(UiFactory.Ink, 0.28f),
                1f,
                false,
                0f,
                11);
            UiFactory.Text(footer, "CardFooterText", "点击这张牌  ·  打出回应", 0f, 0f, width - 20f, 36f, 9, UiFactory.InkSoft, font, TextAnchor.MiddleCenter, FontStyle.Bold);

            float tilt = handIndex == 0 ? -1.6f : handIndex == 2 ? 1.6f : 0f;
            cardFrame.localEulerAngles = new Vector3(0f, 0f, tilt);
        }

        private void AddEvidenceGuardButton(
            RectTransform panel,
            CoreSnapshot snapshot,
            float x,
            float y,
            float width,
            float height)
        {
            bool active = evidenceGuardEnabled && snapshot.Evidence > 0 && snapshot.EvidenceBufferStrength > 0;
            Color fill = active ? UiFactory.Lime : UiFactory.SkyPale;
            Color border = UiFactory.Ink;
            string state = snapshot.ActiveEvent != null &&
                           snapshot.ActiveEvent.Kind == InterviewEventKind.EvidenceFreeze
                ? "护盘 · 封存"
                : snapshot.Evidence <= 0
                ? "护盘 · 无证据"
                : snapshot.EvidenceBufferStrength <= 0
                    ? "护盘 · 失效"
                    : evidenceGuardEnabled
                        ? "护盘 开 · 上限 " + snapshot.EvidenceBufferStrength
                        : "护盘 关 · 上限 " + snapshot.EvidenceBufferStrength;
            UiFactory.Button(
                panel,
                "EvidenceGuard",
                state,
                x,
                y,
                width,
                height,
                fill,
                UiFactory.Ink,
                font,
                ToggleEvidenceGuard,
                9,
                false,
                border,
                TextAnchor.MiddleCenter,
                14f);
        }

        private void BuildFollowUpPhase(RectTransform panel, QuestionData question, CoreSnapshot snapshot)
        {
            AnswerOptionData selected = question.GetOption(snapshot.SelectedKind ?? AnswerKind.Stretch);
            if (!AddActiveEventBanner(panel, snapshot))
            {
                UiFactory.Text(panel, "PhaseIndex", "CHALLENGE  //  " + snapshot.InterviewerStyleLabel.ToUpperInvariant(), 208f, 16f, 240f, 20f, 10, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            RectTransform spoken = UiFactory.CutPanel(panel, "Spoken", 208f, 40f, 648f, 66f, UiFactory.SkyPale, UiFactory.Ink, 2f, false, 0f, 16);
            UiFactory.Image(spoken, "SpokenRule", 0f, 0f, 6f, 68f, UiFactory.Blue);
            UiFactory.Text(spoken, "SpokenLabel", "你打出的牌  /  PLAYED CARD", 20f, 6f, 260f, 17f, 9, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(spoken, "SpokenText", "“" + selected.Text + "”", 20f, 24f, 606f, 36f, 12, UiFactory.Ink, font, TextAnchor.UpperLeft, FontStyle.Bold, 1.02f);
            RectTransform bubble = UiFactory.CutPanel(panel, "ProbeBubble", 208f, 114f, 648f, 112f, UiFactory.White, UiFactory.Crimson, 3f, true, 6f, 20);
            UiFactory.Image(bubble, "ProbeRail", 0f, 0f, 5f, 124f, UiFactory.Crimson);
            UiFactory.Text(bubble, "ProbeMeta", "对手意图牌  /  " + snapshot.InterviewerStyleLabel + "面试官追问", 24f, 8f, 500f, 18f, 9, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(bubble, "ProbeText", "“" + snapshot.Result.Reply + "”\n<size=15><color=#17233D>" + snapshot.Result.ProbeQuestion + "</color></size>", 24f, 29f, 594f, 72f, 13, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold, 1.04f);
            RectTransform intentTag = UiFactory.CutPanel(bubble, "IntentTag", 558f, 9f, 64f, 22f, UiFactory.Crimson, UiFactory.Ink, 1.5f, false, 0f, 8);
            UiFactory.Text(intentTag, "IntentTagText", "追问", 0f, 0f, 64f, 22f, 9, UiFactory.White, font, TextAnchor.MiddleCenter, FontStyle.Bold);

            BuildCardTable(panel, 232f, 476f, "应战桌  //  打出一张临场回应牌");
            AddEvidenceGuardButton(panel, snapshot, 640f, 240f, 214f, 32f);
            if (followUpOrder.Count == 0)
            {
                PrepareFollowUpOrder(snapshot);
            }
            List<FollowUpData> followUps = followUpOrder;
            for (int i = 0; i < followUps.Count; i++)
            {
                FollowUpData option = followUps[i];
                AddFollowUpCard(
                    panel,
                    "FollowUp" + option.Id,
                    option,
                    "ABCD"[i].ToString(),
                    i,
                    210f + (i % 2) * 326f,
                    340f + (i / 2) * 166f,
                    312f,
                    156f);
            }
        }

        private void AddFollowUpCard(
            RectTransform panel,
            string name,
            FollowUpData option,
            string slot,
            int handIndex,
            float x,
            float y,
            float width,
            float height)
        {
            RectTransform cardFrame = null;
            FollowUpData captured = option;
            Button button = UiFactory.CutButton(
                panel,
                name,
                "",
                x,
                y,
                width,
                height,
                UiFactory.White,
                UiFactory.Ink,
                font,
                null,
                13,
                true,
                UiFactory.Ink,
                TextAnchor.MiddleLeft,
                18);
            cardFrame = (RectTransform)button.transform.parent;
            button.onClick.AddListener(delegate { PlayCardThen(cardFrame, delegate { CommitFollowUpChoice(captured); }); });
            Transform oldLabel = button.transform.Find("Label");
            if (oldLabel != null)
            {
                oldLabel.gameObject.SetActive(false);
            }

            RectTransform clickable = (RectTransform)button.transform;
            RectTransform header = UiFactory.CutPanel(
                clickable,
                "ResponseHeader",
                9f,
                9f,
                width - 18f,
                33f,
                UiFactory.Steel,
                UiFactory.Ink,
                1.5f,
                false,
                0f,
                10);
            RectTransform suit = UiFactory.CutPanel(header, "ResponseSuit", 5f, 4f, 25f, 25f, UiFactory.Amber, UiFactory.Ink, 1.2f, false, 0f, 6);
            UiFactory.Text(suit, "ResponseSuitText", slot, 0f, 0f, 25f, 25f, 12, UiFactory.Ink, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Text(header, "ResponseKind", "临场回应牌", 38f, 3f, 142f, 16f, 9, UiFactory.White, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(header, "ResponseEnglish", "RESPONSE CARD  /  HAND", 38f, 18f, 180f, 12f, 7, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text body = UiFactory.Text(
                clickable,
                "ResponseBody",
                "“" + option.Text + "”",
                15f,
                49f,
                width - 30f,
                height - 86f,
                12,
                UiFactory.Ink,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Bold,
                1.05f);
            body.supportRichText = false;
            RectTransform footer = UiFactory.CutPanel(
                clickable,
                "ResponseFooter",
                9f,
                height - 36f,
                width - 18f,
                27f,
                UiFactory.PaperMuted,
                UiFactory.WithAlpha(UiFactory.Ink, 0.25f),
                1f,
                false,
                0f,
                9);
            UiFactory.Text(footer, "ResponseFooterText", "点击打牌  ·  临场回应", 0f, 0f, width - 18f, 27f, 8, UiFactory.InkSoft, font, TextAnchor.MiddleCenter, FontStyle.Bold);

            float tilt = handIndex == 0 || handIndex == 3 ? -0.7f : 0.7f;
            cardFrame.localEulerAngles = new Vector3(0f, 0f, tilt);
        }

        private void PrepareFollowUpOrder(CoreSnapshot snapshot)
        {
            followUpOrder.Clear();
            followUpOrder.AddRange(GameRules.GetFollowUps(snapshot.Result.Kind, snapshot.InterviewerStyle));
            int seed = unchecked(
                Environment.TickCount * 31 +
                snapshot.QuestionIndex * 7919 +
                (int)(snapshot.SelectedKind ?? AnswerKind.Honest) * 3571);
            GameRules.ShuffleFollowUps(
                followUpOrder,
                new System.Random(seed),
                lastFollowUpOrderSignature);
            lastFollowUpOrderSignature = GameRules.FollowUpOrderSignature(followUpOrder);
        }

        private void BuildOutcomePhase(RectTransform panel, QuestionData question, CoreSnapshot snapshot)
        {
            RoundResult round = snapshot.Result;
            string spoken = round.HasFollowUp ? round.FollowUp.Text : question.GetOption(snapshot.SelectedKind ?? AnswerKind.Honest).Text;
            if (!AddActiveEventBanner(panel, snapshot))
            {
                UiFactory.Text(panel, "PhaseIndex", "ROUND REPORT  //  " + (snapshot.QuestionIndex + 1).ToString("00"), 208f, 16f, 240f, 20f, 10, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            RectTransform spokenPanel = UiFactory.CutPanel(panel, "Spoken", 208f, 40f, 648f, 78f, UiFactory.SkyPale, UiFactory.Ink, 2f, false, 0f, 16);
            UiFactory.Image(spokenPanel, "SpokenRule", 0f, 0f, 6f, 74f, UiFactory.Blue);
            UiFactory.Text(spokenPanel, "SpokenLabel", "你的回答  /  FINAL STATEMENT", 20f, 8f, 220f, 18f, 9, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(spokenPanel, "SpokenText", "“" + spoken + "”", 20f, 29f, 606f, 42f, 12, UiFactory.Ink, font, TextAnchor.UpperLeft, FontStyle.Bold, 1.04f);

            string bubbleText = round.Reply;
            RectTransform bubble = UiFactory.CutPanel(panel, "ReactionBubble", 208f, 128f, 648f, 112f, UiFactory.White, UiFactory.Ink, 2f, true, 6f, 20);
            UiFactory.Text(bubble, "QuoteMark", "“", 14f, -10f, 48f, 60f, 52, UiFactory.WithAlpha(UiFactory.Blue, 0.28f), font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(bubble, "ReactionMeta", "面试官即时反应  /  LIVE REACTION", 38f, 10f, 360f, 18f, 9, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(bubble, "ReactionText", bubbleText, 38f, 32f, 578f, 66f, 17, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold, 1.06f);

            RectTransform receipt = UiFactory.CutPanel(panel, "Receipt", 208f, 250f, 648f, 232f, UiFactory.White, UiFactory.Ink, 2f, true, 6f, 20);
            Color outcomeAccent = round.HasFollowUp ? StanceColor(round.FollowUp.Stance) : KindTextColor(round.Kind);
            string outcomeIcon = round.HasFollowUp && round.FollowUp.Stance == ProbeStance.Evidence
                ? "✓"
                : round.HasFollowUp && round.FollowUp.Stance == ProbeStance.Boundary
                    ? "界"
                    : round.HasFollowUp && round.FollowUp.Stance == ProbeStance.Deflect ? "?" : "!";
            UiFactory.CutPanel(receipt, "ReceiptIcon", 18f, 18f, 48f, 48f, outcomeAccent, UiFactory.Ink, 2f, true, 3f, 14);
            UiFactory.Text(receipt, "ReceiptIconText", outcomeIcon, 18f, 18f, 48f, 48f, 20, UiFactory.Ink, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            string receiptTitle = round.HasFollowUp ? round.FollowUp.Label : GameRules.GetKindLabel(round.Kind) + " · 已作答";
            UiFactory.Text(receipt, "ReceiptTitle", receiptTitle, 80f, 15f, 530f, 25f, 15, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(receipt, "ReceiptFeedback", round.Feedback, 80f, 43f, 536f, 46f, 12, UiFactory.InkSoft, font, TextAnchor.UpperLeft, FontStyle.Normal, 1.06f);
            UiFactory.Text(receipt, "Mechanism", "<color=#B52E3D><b>本步后果</b></color>  " + round.Mechanism, 80f, 98f, 538f, 22f, round.HasEvent || round.HasTempoCard ? 8 : 10, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            float stripY = 121f;
            if (round.HasEvent)
            {
                Color eventFill = round.EventSucceeded ? UiFactory.WithAlpha(UiFactory.Lime, 0.72f) : UiFactory.WithAlpha(UiFactory.Red, 0.62f);
                UiFactory.Panel(receipt, "EventReceipt", 18f, stripY, 610f, 23f, eventFill, UiFactory.WithAlpha(UiFactory.Ink, 0.45f), 1f, false, 0f, 10f);
                UiFactory.Image(receipt, "EventReceiptRail", 18f, stripY, 5f, 23f, round.EventSucceeded ? UiFactory.Green : UiFactory.RedDark);
                UiFactory.Text(receipt, "EventReceiptText", "突发事件 · " + round.EventTitle + "  /  " + round.EventOutcome, 32f, stripY, 586f, 23f, 9, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                stripY += 26f;
            }
            if (round.HasTempoCard)
            {
                UiFactory.Panel(receipt, "TempoReceipt", 18f, stripY, 610f, 23f, UiFactory.SkyPale, UiFactory.WithAlpha(UiFactory.Ink, 0.45f), 1f, false, 0f, 10f);
                UiFactory.Image(receipt, "TempoReceiptRail", 18f, stripY, 5f, 23f, UiFactory.Crimson);
                string tempoOutcome = round.TempoCardOutcome;
                if (!string.IsNullOrEmpty(round.RhythmTitle))
                {
                    tempoOutcome += " · " + round.RhythmTitle + "：" + round.RhythmOutcome;
                }
                UiFactory.Text(receipt, "TempoReceiptText", "循环牌组 · " + round.TempoCardTitle + "  /  " + tempoOutcome, 32f, stripY, 586f, 23f, 9, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                stripY += 26f;
            }
            float deltaBandY = Math.Max(146f, stripY + 1f);
            float deltaBandHeight = 218f - deltaBandY;
            UiFactory.Panel(receipt, "DeltaBand", 18f, deltaBandY, 610f, deltaBandHeight, UiFactory.SkyPale, UiFactory.WithAlpha(UiFactory.Ink, 0.4f), 1f, false, 0f, 14f);
            string resultPressure = round.PressureDelta > 0 ? "+" + round.PressureDelta : round.PressureDelta.ToString();
            bool tightBand = deltaBandHeight < 55f;
            UiFactory.Text(receipt, "ReceiptDelta", "<color=#5B6780><b>本轮合计</b></color>  " + FormatDelta(round.Delta, 14) + "    <color=#B52E3D>审查 " + resultPressure + " → " + snapshot.Pressure + "</color>", 34f, deltaBandY + 4f, 580f, tightBand ? 20f : 28f, tightBand ? 11 : 12, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(receipt, "ReceiptPressure", "<color=#B52E3D>" + snapshot.PressureBandLabel + "</color>  " + snapshot.PressureEffect, 34f, deltaBandY + (tightBand ? 23f : 33f), 580f, tightBand ? 17f : 20f, tightBand ? 8 : 9, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);

            bool last = snapshot.QuestionIndex == snapshot.TotalQuestions - 1;
            UiFactory.CutButton(
                panel,
                "NextButton",
                last ? "查看面试结果  →" : "进入下一问  →",
                208f,
                516f,
                648f,
                66f,
                UiFactory.Crimson,
                UiFactory.White,
                font,
                NextQuestion,
                19,
                true,
                UiFactory.Ink,
                TextAnchor.MiddleCenter,
                22);
        }

        private IEnumerator PlayDeckAnnouncement(RoundResult round)
        {
            if (round == null ||
                (!round.TempoCardMastered &&
                 string.IsNullOrEmpty(round.RhythmTitle)))
            {
                yield break;
            }

            int revision = stageRevision;
            RectTransform holder = UiFactory.CreateRect(screenRoot, "DeckAnnouncement");
            holder.anchorMin = new Vector2(0.5f, 0.5f);
            holder.anchorMax = new Vector2(0.5f, 0.5f);
            holder.pivot = new Vector2(0.5f, 0.5f);
            holder.sizeDelta = new Vector2(680f, 122f);
            Vector2 landingPosition = new Vector2(0f, 24f);
            holder.anchoredPosition = landingPosition;
            inputUnlockAt = Mathf.Max(inputUnlockAt, Time.unscaledTime + 1.22f);

            RectTransform veil = UiFactory.Stretch(screenRoot, "DeckAnnouncementVeil");
            Image veilImage = veil.gameObject.AddComponent<Image>();
            veilImage.color = UiFactory.WithAlpha(UiFactory.Night, 0f);
            veilImage.raycastTarget = false;
            veil.SetAsLastSibling();
            holder.SetAsLastSibling();

            CanvasGroup holderGroup = holder.gameObject.AddComponent<CanvasGroup>();
            holderGroup.alpha = 0f;
            holderGroup.interactable = false;
            holderGroup.blocksRaycasts = false;

            string headline;
            string subline;
            string stamp;
            Color accent;
            if (round.RhythmCompleted)
            {
                headline = "完整论证 · 三势合一";
                subline = string.IsNullOrEmpty(round.RhythmOutcome)
                    ? "稳场、举证、定调各一张，形成完整论证"
                    : round.RhythmOutcome;
                stamp = "论";
                accent = UiFactory.Amber;
            }
            else if (round.TempoCardMastered)
            {
                headline = "熟练牌 · 下次更强";
                subline = round.TempoCardTitle +
                          (string.IsNullOrEmpty(round.TempoCardOutcome)
                              ? ""
                              : "  /  " + round.TempoCardOutcome);
                stamp = "熟";
                accent = UiFactory.Amber;
            }
            else if (round.RhythmBroken)
            {
                headline = "牌势重排";
                subline = string.IsNullOrEmpty(round.RhythmOutcome)
                    ? "同系牌连续落下，上一段牌势被重新整理"
                    : round.RhythmOutcome;
                stamp = "势";
                accent = UiFactory.Crimson;
            }
            else
            {
                headline = string.IsNullOrEmpty(round.RhythmTitle) ? "牌势联动" : round.RhythmTitle;
                subline = round.RhythmOutcome;
                stamp = "势";
                accent = UiFactory.Sky;
            }

            RectTransform[] rays = new RectTransform[12];
            Image[] rayImages = new Image[12];
            for (int i = 0; i < rays.Length; i++)
            {
                RectTransform ray = UiFactory.CreateRect(holder, "AnnouncementRay" + i);
                ray.anchorMin = new Vector2(0.5f, 0.5f);
                ray.anchorMax = new Vector2(0.5f, 0.5f);
                ray.pivot = new Vector2(0.5f, 0.5f);
                ray.anchoredPosition = Vector2.zero;
                ray.sizeDelta = new Vector2(i % 3 == 0 ? 6f : 3f, i % 2 == 0 ? 104f : 80f);
                ray.localEulerAngles = new Vector3(0f, 0f, i * 15f);
                Image rayImage = ray.gameObject.AddComponent<Image>();
                rayImage.color = UiFactory.WithAlpha(i % 2 == 0 ? accent : UiFactory.White, 0f);
                rayImage.raycastTarget = false;
                rays[i] = ray;
                rayImages[i] = rayImage;
            }

            RectTransform cardFill = UiFactory.CutPanel(
                holder,
                "AnnouncementCard",
                -0f,
                0f,
                648f,
                116f,
                UiFactory.Hex("#172B48"),
                accent,
                3f,
                true,
                8f,
                20);
            RectTransform card = (RectTransform)cardFill.parent;
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = Vector2.zero;
            UiFactory.GradientImage(
                card,
                "AnnouncementDepth",
                2f,
                2f,
                640f,
                108f,
                UiFactory.WithAlpha(UiFactory.Hex("#31547B"), 0.84f),
                UiFactory.WithAlpha(UiFactory.Hex("#0A1424"), 0.98f),
                false);
            UiFactory.Image(card, "AnnouncementRail", 0f, 0f, 8f, 108f, accent);
            UiFactory.Image(card, "AnnouncementTopRule", 34f, 10f, 566f, 2f, UiFactory.WithAlpha(UiFactory.Ice, 0.32f));
            RectTransform stampFill = UiFactory.CutPanel(
                card,
                "AnnouncementStamp",
                24f,
                21f,
                74f,
                74f,
                accent,
                UiFactory.White,
                2f,
                true,
                4f,
                14);
            UiFactory.Text(
                stampFill,
                "AnnouncementStampText",
                stamp,
                0f,
                0f,
                70f,
                70f,
                34,
                UiFactory.Ink,
                font,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UiFactory.Text(
                card,
                "AnnouncementKicker",
                "牌组演出  /  DECK REACTION",
                116f,
                13f,
                360f,
                18f,
                9,
                UiFactory.WithAlpha(UiFactory.Ice, 0.82f),
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UiFactory.Text(
                card,
                "AnnouncementHeadline",
                headline,
                114f,
                28f,
                430f,
                38f,
                26,
                UiFactory.White,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            Text detail = UiFactory.Text(
                card,
                "AnnouncementDetail",
                subline,
                116f,
                68f,
                454f,
                28f,
                11,
                UiFactory.Ice,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            detail.resizeTextForBestFit = true;
            detail.resizeTextMinSize = 8;
            detail.resizeTextMaxSize = 11;
            detail.verticalOverflow = VerticalWrapMode.Truncate;
            UiFactory.Text(
                card,
                "AnnouncementCornerText",
                round.RhythmCompleted ? "PERFECT COMBO" : round.TempoCardMastered ? "MASTERED" : "RESHUFFLE",
                500f,
                15f,
                116f,
                18f,
                7,
                accent,
                font,
                TextAnchor.MiddleRight,
                FontStyle.Bold);

            holder.localScale = Vector3.one * 0.72f;
            holder.localEulerAngles = new Vector3(0f, 0f, -4.5f);
            float duration = UiSettings.Pace(1.45f);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (revision != stageRevision || holder == null)
                {
                    yield break;
                }
                elapsed += Mathf.Min(0.08f, Time.unscaledDeltaTime);
                float t = Mathf.Clamp01(elapsed / duration);
                float enter = Mathf.Clamp01(t / 0.18f);
                float exit = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.79f) / 0.21f));
                float overshoot = 1f + 2.70158f * Mathf.Pow(enter - 1f, 3f) +
                                  1.70158f * Mathf.Pow(enter - 1f, 2f);
                float settle = 1f - Mathf.Pow(1f - enter, 3f);
                holder.localScale = Vector3.one * ((0.72f + 0.28f * overshoot) * (1f - 0.05f * exit));
                holder.localEulerAngles = new Vector3(
                    0f,
                    0f,
                    Mathf.LerpAngle(-4.5f, 1.1f, settle) + Mathf.Sin(t * 13f) * 0.28f * (1f - exit));
                Vector2 position = landingPosition;
                position.y -= 30f * exit;
                holder.anchoredPosition = position;
                holderGroup.alpha = Mathf.Clamp01(t / 0.10f) * (1f - exit);
                if (veilImage != null)
                {
                    veilImage.color = UiFactory.WithAlpha(
                        UiFactory.Night,
                        0.34f * Mathf.Clamp01(t / 0.12f) * (1f - exit));
                }

                float rayPulse = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.82f));
                for (int i = 0; i < rays.Length; i++)
                {
                    if (rays[i] == null)
                    {
                        continue;
                    }
                    rays[i].localScale = Vector3.one *
                                         (0.3f + 0.85f * rayPulse + (i % 3 == 0 ? 0.1f * exit : 0f));
                    rayImages[i].color = UiFactory.WithAlpha(
                        i % 2 == 0 ? accent : UiFactory.White,
                        (i % 3 == 0 ? 0.52f : 0.34f) * rayPulse);
                }
                yield return null;
            }
            if (revision == stageRevision && holder != null)
            {
                if (veil != null)
                {
                    Destroy(veil.gameObject);
                }
                Destroy(holder.gameObject);
            }
        }

        private void PlayCardThen(RectTransform cardFrame, UnityAction commit)
        {
            if (!InputReady() || cardPlayBusy || cardFrame == null || commit == null)
            {
                return;
            }
            StartCoroutine(PlayCardThenRoutine(cardFrame, commit));
        }

        private IEnumerator PlayCardThenRoutine(RectTransform cardFrame, UnityAction commit)
        {
            int revision = stageRevision;
            cardPlayBusy = true;
            inputUnlockAt = Time.unscaledTime + UiSettings.Pace(0.52f);
            ButtonMotion motion = cardFrame.GetComponent<ButtonMotion>();
            if (motion != null)
            {
                motion.enabled = false;
            }
            CanvasGroup group = cardFrame.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = cardFrame.gameObject.AddComponent<CanvasGroup>();
            }
            group.interactable = false;
            group.blocksRaycasts = false;
            Vector2 startPosition = cardFrame.anchoredPosition;
            Vector3 startScale = cardFrame.localScale;
            Vector3 startEuler = cardFrame.localEulerAngles;
            bool inTempoTray = false;
            Transform ancestor = cardFrame.parent;
            for (int i = 0; i < 4 && ancestor != null; i++)
            {
                if (ancestor.name == "TempoTray")
                {
                    inTempoTray = true;
                    break;
                }
                ancestor = ancestor.parent;
            }
            float liftDistance = inTempoTray ? 58f : 118f;
            float duration = UiSettings.Pace(0.27f);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (revision != stageRevision || cardFrame == null)
                {
                    yield break;
                }
                elapsed += Mathf.Min(0.08f, Time.unscaledDeltaTime);
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                cardFrame.anchoredPosition = startPosition + new Vector2(0f, liftDistance * eased);
                float scale = 1f + 0.11f * Mathf.Sin(t * Mathf.PI * 0.72f);
                cardFrame.localScale = startScale * scale;
                cardFrame.localEulerAngles = new Vector3(0f, 0f, Mathf.LerpAngle(startEuler.z, 0f, eased));
                group.alpha = Mathf.Lerp(1f, 0.9f, eased);
                yield return null;
            }
            if (revision != stageRevision)
            {
                yield break;
            }

            string playedText = FindDescendantText(cardFrame, "BattleCardBody");
            if (string.IsNullOrEmpty(playedText))
            {
                playedText = FindDescendantText(cardFrame, "ResponseBody");
            }
            if (string.IsNullOrEmpty(playedText))
            {
                playedText = FindDescendantText(cardFrame, "CardBody");
            }
            string playedSlot = FindDescendantText(cardFrame, "BattleCardSuitText");
            if (string.IsNullOrEmpty(playedSlot))
            {
                playedSlot = FindDescendantText(cardFrame, "ResponseSuitText");
            }
            if (string.IsNullOrEmpty(playedSlot))
            {
                playedSlot = FindDescendantText(cardFrame, "CardSuitText");
            }
            Vector2 sourceCenter = GetRectCenterInTopLeft(cardFrame, screenRoot);
            Vector2 sourceSize = new Vector2(
                cardFrame.rect.width * Mathf.Abs(cardFrame.localScale.x),
                cardFrame.rect.height * Mathf.Abs(cardFrame.localScale.y));
            float sourceAngle = cardFrame.localEulerAngles.z;
            if (sourceAngle > 180f)
            {
                sourceAngle -= 360f;
            }

            CoreSnapshot before = core.Snapshot();
            deferCardRender = true;
            commit.Invoke();
            deferCardRender = false;
            CoreSnapshot after = core.Snapshot();

            bool advanced = before.QuestionIndex != after.QuestionIndex ||
                            before.Phase != after.Phase ||
                            before.SelectedKind != after.SelectedKind;
            if (!advanced || revision != stageRevision)
            {
                cardPlayBusy = false;
                RenderInterview();
                yield break;
            }

            yield return PlayCardClashRoutine(
                group,
                playedText,
                playedSlot,
                sourceCenter,
                sourceSize,
                sourceAngle,
                before,
                after,
                revision);

            if (revision == stageRevision)
            {
                cardPlayBusy = false;
                RenderInterview();
            }
        }

        private IEnumerator PlayCardClashRoutine(
            CanvasGroup sourceGroup,
            string playedText,
            string playedSlot,
            Vector2 sourceCenter,
            Vector2 sourceSize,
            float sourceAngle,
            CoreSnapshot before,
            CoreSnapshot after,
            int revision)
        {
            RectTransform fx = UiFactory.Stretch(screenRoot, "CardClashFx");
            Image blocker = fx.gameObject.AddComponent<Image>();
            blocker.color = UiFactory.WithAlpha(UiFactory.Night, 0.002f);
            blocker.raycastTarget = true;

            Color cardAccent = before.Phase == InterviewPhase.FollowUp
                ? UiFactory.Crimson
                : UiFactory.Blue;
            string slot = string.IsNullOrEmpty(playedSlot) ? "A" : playedSlot.Trim();

            Image veil = UiFactory.Image(
                fx,
                "ClashVeil",
                0f,
                0f,
                CanvasWidth,
                CanvasHeight,
                UiFactory.WithAlpha(UiFactory.Night, 0f));
            Image flash = UiFactory.Image(
                fx,
                "ClashFlash",
                0f,
                0f,
                CanvasWidth,
                CanvasHeight,
                UiFactory.WithAlpha(UiFactory.White, 0f));

            RectTransform actor = screenRoot.Find(
                "InterviewPanel/InterviewerStage/InterviewerActor") as RectTransform;
            Vector2 actorBasePosition = actor != null ? actor.anchoredPosition : Vector2.zero;
            Vector3 actorBaseScale = actor != null ? actor.localScale : Vector3.one;
            Vector3 actorBaseEuler = actor != null ? actor.localEulerAngles : Vector3.zero;
            InterviewerReaction actorReaction = actor == null
                ? null
                : actor.GetComponent<InterviewerReaction>();
            if (actorReaction != null)
            {
                actorReaction.enabled = false;
            }

            float cardWidth = Mathf.Clamp(sourceSize.x, 252f, 360f);
            float cardHeight = Mathf.Clamp(sourceSize.y, 218f, 264f);
            Vector2 attackPosition = new Vector2(735f, 462f);

            int speedLineCount = UiSettings.PerformanceTier <= 0 ? 3 : 6;
            RectTransform[] speedLines = new RectTransform[speedLineCount];
            Image[] speedLineImages = new Image[speedLineCount];
            for (int i = 0; i < speedLines.Length; i++)
            {
                Image line = UiFactory.Image(
                    fx,
                    "ClashSpeedLine" + i,
                    0f,
                    0f,
                    i % 3 == 0 ? 5f : 3f,
                    46f + (i % 3) * 20f,
                    UiFactory.WithAlpha(i % 2 == 0 ? UiFactory.Amber : UiFactory.Ice, 0f));
                RectTransform rect = line.rectTransform;
                rect.pivot = new Vector2(0.5f, 0.5f);
                speedLines[i] = rect;
                speedLineImages[i] = line;
            }

            int cardGhostCount = UiSettings.PerformanceTier <= 0 ? 2 : 3;
            RectTransform[] cardGhosts = new RectTransform[cardGhostCount];
            CanvasGroup[] cardGhostGroups = new CanvasGroup[cardGhostCount];
            for (int i = 0; i < cardGhosts.Length; i++)
            {
                Color ghostAccent = i % 2 == 0 ? UiFactory.Amber : UiFactory.Ice;
                float ghostWidth = cardWidth * (0.80f - i * 0.025f);
                float ghostHeight = cardHeight * (0.80f - i * 0.025f);
                RectTransform ghostFill = UiFactory.CutPanel(
                    fx,
                    "ClashCardAfterimage" + i,
                    0f,
                    0f,
                    ghostWidth,
                    ghostHeight,
                    UiFactory.WithAlpha(UiFactory.Paper, 0.20f - i * 0.03f),
                    UiFactory.WithAlpha(ghostAccent, 0.72f - i * 0.12f),
                    2.5f,
                    false,
                    0f,
                    16);
                RectTransform ghost = (RectTransform)ghostFill.parent;
                ghost.pivot = new Vector2(0.5f, 0.5f);
                ghost.sizeDelta = new Vector2(ghostWidth, ghostHeight);
                CanvasGroup ghostGroup = ghost.gameObject.AddComponent<CanvasGroup>();
                ghostGroup.alpha = 0f;
                ghostGroup.interactable = false;
                ghostGroup.blocksRaycasts = false;
                UiFactory.Image(
                    ghostFill,
                    "AfterimageHeader",
                    10f,
                    10f,
                    ghostWidth - 24f,
                    22f,
                    UiFactory.WithAlpha(i == 0 ? UiFactory.Steel : UiFactory.Blue, 0.72f));
                UiFactory.Image(
                    ghostFill,
                    "AfterimageRule",
                    12f,
                    43f,
                    ghostWidth - 28f,
                    3f,
                    UiFactory.WithAlpha(ghostAccent, 0.72f));
                UiFactory.Image(
                    ghostFill,
                    "AfterimageTextA",
                    16f,
                    62f,
                    ghostWidth - 40f,
                    4f,
                    UiFactory.WithAlpha(UiFactory.Ink, 0.30f));
                UiFactory.Image(
                    ghostFill,
                    "AfterimageTextB",
                    16f,
                    77f,
                    ghostWidth - 72f,
                    4f,
                    UiFactory.WithAlpha(UiFactory.Ink, 0.22f));
                cardGhosts[i] = ghost;
                cardGhostGroups[i] = ghostGroup;
            }

            RectTransform cardFill = UiFactory.CutPanel(
                fx,
                "ClashPlayedCard",
                0f,
                0f,
                cardWidth,
                cardHeight,
                UiFactory.Paper,
                UiFactory.Ink,
                3f,
                true,
                10f,
                18);
            RectTransform card = (RectTransform)cardFill.parent;
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(cardWidth, cardHeight);
            card.anchoredPosition = new Vector2(sourceCenter.x, -sourceCenter.y);
            CanvasGroup cardGroup = card.gameObject.AddComponent<CanvasGroup>();
            cardGroup.interactable = false;
            cardGroup.blocksRaycasts = false;

            float innerWidth = cardWidth - 6f;
            float innerHeight = cardHeight - 6f;
            UiFactory.GradientImage(
                cardFill,
                "ClashCardPaperShade",
                0f,
                0f,
                innerWidth,
                innerHeight,
                UiFactory.WithAlpha(UiFactory.White, 0.34f),
                UiFactory.WithAlpha(UiFactory.Hex("#D8C28C"), 0.22f),
                false);
            RectTransform clashHeader = UiFactory.CutPanel(
                cardFill,
                "ClashCardHeader",
                8f,
                7f,
                innerWidth - 16f,
                36f,
                UiFactory.Steel,
                UiFactory.Ink,
                2f,
                false,
                0f,
                10);
            UiFactory.CutPanel(
                clashHeader,
                "ClashSuit",
                5f,
                5f,
                24f,
                24f,
                UiFactory.Amber,
                UiFactory.Ink,
                1.5f,
                false,
                0f,
                6);
            UiFactory.Text(
                clashHeader,
                "ClashSuitText",
                slot,
                5f,
                5f,
                24f,
                24f,
                13,
                UiFactory.Ink,
                font,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UiFactory.Text(
                clashHeader,
                "ClashKind",
                before.Phase == InterviewPhase.FollowUp ? "临场回应牌" : "现场回应牌",
                36f,
                4f,
                innerWidth - 124f,
                26f,
                12,
                UiFactory.White,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);

            int artIndex = Mathf.Clamp("ABCD".IndexOf(slot), 0, 3);
            Sprite art = LoadSprite("card_art_reply_" + "abcd"[artIndex]);
            RectTransform clashArt = UiFactory.CutPanel(
                clashHeader,
                "ClashArtFrame",
                innerWidth - 92f,
                6f,
                68f,
                24f,
                UiFactory.Hex("#1D3B5F"),
                UiFactory.Ink,
                1.3f,
                false,
                0f,
                6);
            if (art != null)
            {
                UiFactory.SpriteImage(
                    clashArt,
                    "ClashArt",
                    2f,
                    2f,
                    64f,
                    20f,
                    art,
                    Color.white,
                    false);
            }

            float clashFooterHeight = 26f;
            float clashFooterY = innerHeight - clashFooterHeight - 7f;
            float clashBodyY = 48f;
            float clashBodyHeight = clashFooterY - clashBodyY - 4f;
            UiFactory.CutPanel(
                cardFill,
                "ClashBodySurface",
                8f,
                clashBodyY,
                innerWidth - 16f,
                clashBodyHeight,
                UiFactory.Hex("#FFF8E3"),
                UiFactory.WithAlpha(UiFactory.Ink, 0.16f),
                1f,
                false,
                0f,
                8);
            int bodySize = playedText.Length > 68 ? 17 : 19;
            Text clashBody = UiFactory.Text(
                cardFill,
                "ClashBody",
                playedText,
                17f,
                clashBodyY + 6f,
                innerWidth - 34f,
                clashBodyHeight - 12f,
                bodySize,
                UiFactory.Ink,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Bold,
                1.06f);
            clashBody.supportRichText = false;
            clashBody.resizeTextForBestFit = true;
            clashBody.resizeTextMinSize = 13;
            clashBody.resizeTextMaxSize = bodySize;
            clashBody.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform clashFooter = UiFactory.CutPanel(
                cardFill,
                "ClashFooter",
                8f,
                clashFooterY,
                innerWidth - 16f,
                clashFooterHeight,
                UiFactory.Hex("#E8D9B2"),
                UiFactory.WithAlpha(UiFactory.Ink, 0.34f),
                1f,
                false,
                0f,
                7);
            UiFactory.Image(
                clashFooter,
                "ClashFooterRail",
                0f,
                0f,
                5f,
                clashFooterHeight - 2f,
                cardAccent);
            UiFactory.Text(
                clashFooter,
                "ClashFooterText",
                "回答已亮出  ·  等待接招",
                0f,
                0f,
                innerWidth - 16f,
                clashFooterHeight - 2f,
                10,
                UiFactory.InkSoft,
                font,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);

            Image scanBeam = UiFactory.Image(
                cardFill,
                "ClashScanBeam",
                0f,
                4f,
                9f,
                innerHeight - 8f,
                UiFactory.WithAlpha(UiFactory.Amber, 0f));
            scanBeam.rectTransform.SetAsLastSibling();

            RectTransform impactRoot = UiFactory.Place(
                fx,
                "ClashImpactBurst",
                0f,
                0f,
                360f,
                360f);
            impactRoot.pivot = new Vector2(0.5f, 0.5f);
            impactRoot.anchoredPosition = new Vector2(attackPosition.x, -attackPosition.y);
            impactRoot.SetSiblingIndex(card.GetSiblingIndex());
            CanvasGroup impactGroup = impactRoot.gameObject.AddComponent<CanvasGroup>();
            impactGroup.alpha = 0f;
            impactGroup.interactable = false;
            impactGroup.blocksRaycasts = false;
            int burstRayCount = UiSettings.PerformanceTier <= 0 ? 8 : 14;
            RectTransform[] burstRays = new RectTransform[burstRayCount];
            Image[] burstRayImages = new Image[burstRayCount];
            for (int i = 0; i < burstRays.Length; i++)
            {
                Image ray = UiFactory.Image(
                    impactRoot,
                    "ClashImpactRay" + i,
                    0f,
                    0f,
                    i % 3 == 0 ? 7f : 4f,
                    i % 3 == 0 ? 104f : 72f,
                    UiFactory.WithAlpha(i % 2 == 0 ? UiFactory.Amber : UiFactory.Ice, 0.9f));
                RectTransform rayRect = ray.rectTransform;
                rayRect.pivot = new Vector2(0.5f, 0.5f);
                rayRect.anchoredPosition = new Vector2(180f, -180f);
                rayRect.localEulerAngles = new Vector3(0f, 0f, i * (360f / burstRays.Length));
                burstRays[i] = rayRect;
                burstRayImages[i] = ray;
            }

            RectTransform ringFill = UiFactory.CutPanel(
                impactRoot,
                "ClashShockwave",
                0f,
                0f,
                260f,
                260f,
                UiFactory.WithAlpha(UiFactory.Amber, 0f),
                UiFactory.WithAlpha(UiFactory.Ice, 0.9f),
                5f,
                false,
                0f,
                84);
            RectTransform shockwave = (RectTransform)ringFill.parent;
            shockwave.pivot = new Vector2(0.5f, 0.5f);
            shockwave.anchoredPosition = new Vector2(180f, -180f);
            Image shockwaveImage = shockwave.GetComponent<Image>();
            shockwave.localScale = Vector3.one * 0.25f;

            int debrisCount = UiSettings.PerformanceTier <= 0 ? 6 : UiSettings.PerformanceTier == 1 ? 9 : 12;
            RectTransform[] debris = new RectTransform[debrisCount];
            Image[] debrisImages = new Image[debris.Length];
            float[] debrisAngles = new float[debris.Length];
            float[] debrisSpeeds = new float[debris.Length];
            for (int i = 0; i < debris.Length; i++)
            {
                Image piece = UiFactory.Image(
                    impactRoot,
                    "ClashPaperDebris" + i,
                    0f,
                    0f,
                    i % 3 == 0 ? 7f : 4f,
                    12f + (i % 4) * 5f,
                    UiFactory.WithAlpha(i % 3 == 0 ? UiFactory.Amber : UiFactory.Paper, 0f));
                RectTransform pieceRect = piece.rectTransform;
                pieceRect.pivot = new Vector2(0.5f, 0.5f);
                pieceRect.anchoredPosition = new Vector2(180f, -180f);
                pieceRect.localEulerAngles = new Vector3(0f, 0f, i * 31f);
                debris[i] = pieceRect;
                debrisImages[i] = piece;
                debrisAngles[i] = i * (360f / debris.Length) + (i % 3 - 1) * 9f;
                debrisSpeeds[i] = 86f + (i % 4) * 24f;
            }

            RectTransform sealFill = UiFactory.CutPanel(
                fx,
                "ClashSeal",
                0f,
                0f,
                152f,
                78f,
                UiFactory.Steel,
                UiFactory.Amber,
                3f,
                true,
                8f,
                14);
            RectTransform seal = (RectTransform)sealFill.parent;
            seal.pivot = new Vector2(0.5f, 0.5f);
            seal.sizeDelta = new Vector2(152f, 78f);
            seal.anchoredPosition = new Vector2(attackPosition.x + 360f, -(attackPosition.y - 210f));
            seal.localEulerAngles = new Vector3(0f, 0f, -17f);
            CanvasGroup sealGroup = seal.gameObject.AddComponent<CanvasGroup>();
            sealGroup.alpha = 0f;
            sealGroup.interactable = false;
            sealGroup.blocksRaycasts = false;
            UiFactory.GradientImage(
                sealFill,
                "ClashSealDepth",
                2f,
                2f,
                142f,
                68f,
                UiFactory.WithAlpha(UiFactory.Hex("#426FA7"), 0.8f),
                UiFactory.WithAlpha(UiFactory.Hex("#142B4B"), 0.96f),
                false);
            UiFactory.Image(sealFill, "ClashSealRail", 0f, 0f, 6f, 68f, UiFactory.Amber);
            UiFactory.Text(
                sealFill,
                "ClashSealKicker",
                "COUNTER  /  LIVE CHECK",
                17f,
                8f,
                124f,
                15f,
                7,
                UiFactory.Ice,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UiFactory.Text(
                sealFill,
                "ClashSealText",
                "当场核验",
                15f,
                23f,
                130f,
                34f,
                21,
                UiFactory.White,
                font,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);

            if (sourceGroup != null)
            {
                sourceGroup.alpha = 0f;
            }
            float totalDuration = UiSettings.Pace(1.68f);
            inputUnlockAt = Mathf.Max(inputUnlockAt, Time.unscaledTime + totalDuration - 0.02f);
            float anticipationEnd = totalDuration * 0.115f;
            float flightEnd = totalDuration * 0.445f;
            float impactBegin = totalDuration * 0.485f;
            Vector2 clashDirection = (attackPosition - sourceCenter).normalized;
            Vector2 windBack = sourceCenter - clashDirection * 20f;
            Vector2 flightControl = new Vector2(
                Mathf.Lerp(windBack.x, attackPosition.x, 0.42f),
                Mathf.Min(windBack.y, attackPosition.y) - 82f);
            float elapsedFx = 0f;
            bool impactCuePlayed = false;
            while (elapsedFx < totalDuration)
            {
                if (revision != stageRevision || fx == null || card == null)
                {
                    yield break;
                }
                elapsedFx += Mathf.Min(0.08f, Time.unscaledDeltaTime);
                Vector2 cardPosition;
                float cardScale;
                float cardAngle;

                if (elapsedFx < anticipationEnd)
                {
                    float anticipation = SmoothStep01(elapsedFx / Mathf.Max(0.01f, anticipationEnd));
                    float gather = EaseOutCubic01(anticipation);
                    cardPosition = sourceCenter + (windBack - sourceCenter) * gather;
                    cardScale = 1f - 0.068f * gather + 0.022f * Mathf.Sin(anticipation * Mathf.PI);
                    cardAngle = sourceAngle -
                                Mathf.Sign(clashDirection.x) * 3.4f * gather +
                                Mathf.Sin(anticipation * Mathf.PI) * 1.8f;
                    cardGroup.alpha = 1f;
                    if (actor != null)
                    {
                        actor.anchoredPosition = actorBasePosition + new Vector2(0f, -6f * gather);
                        actor.localScale = Vector3.Scale(actorBaseScale, Vector3.one * (1f + 0.008f * gather));
                        actor.localEulerAngles = actorBaseEuler + new Vector3(0f, 0f, -0.35f * gather);
                    }
                    for (int i = 0; i < speedLines.Length; i++)
                    {
                        float side = i % 2 == 0 ? -1f : 1f;
                        float gatherRadius = Mathf.Lerp(112f, 70f, gather) + (i % 3) * 12f;
                        speedLines[i].anchoredPosition = new Vector2(
                            cardPosition.x + side * gatherRadius,
                            -(cardPosition.y + 12f + i * 8f));
                        speedLines[i].sizeDelta = new Vector2(i % 3 == 0 ? 4f : 2.5f, 22f + (i % 3) * 11f);
                        speedLineImages[i].color = UiFactory.WithAlpha(
                            i % 2 == 0 ? UiFactory.Amber : UiFactory.Ice,
                            gather * (0.42f - i * 0.04f));
                    }
                    veil.color = UiFactory.WithAlpha(UiFactory.Night, 0.13f * gather);
                    flash.color = UiFactory.WithAlpha(UiFactory.White, 0f);
                    impactGroup.alpha = 0f;
                    sealGroup.alpha = 0f;
                    scanBeam.color = UiFactory.WithAlpha(UiFactory.Amber, 0f);
                    for (int i = 0; i < cardGhostGroups.Length; i++)
                    {
                        cardGhostGroups[i].alpha = 0f;
                    }
                }
                else if (elapsedFx < flightEnd)
                {
                    float rawFlight = Mathf.Clamp01((elapsedFx - anticipationEnd) / Mathf.Max(0.01f, flightEnd - anticipationEnd));
                    float flight = rawFlight * rawFlight * (1.36f - 0.36f * rawFlight);
                    Vector2 flightStart = windBack;
                    float inverse = 1f - flight;
                    cardPosition =
                        inverse * inverse * flightStart +
                        2f * inverse * flight * flightControl +
                        flight * flight * attackPosition;
                    cardScale = Mathf.Lerp(0.932f, 1.105f, flight);
                    cardAngle = Mathf.LerpAngle(
                        sourceAngle - Mathf.Sign(clashDirection.x) * 3.4f,
                        -3.1f,
                        flight) + Mathf.Sin(flight * Mathf.PI * 2f) * 1.35f;

                    if (actor != null)
                    {
                        actor.anchoredPosition = actorBasePosition + new Vector2(
                            0f,
                            -6f - 21f * flight);
                        actor.localScale = Vector3.Scale(
                            actorBaseScale,
                            Vector3.one * (1f + 0.008f + 0.018f * flight));
                        actor.localEulerAngles = actorBaseEuler + new Vector3(
                            0f,
                            0f,
                            -0.35f - 0.75f * flight);
                    }

                    float lineAlpha = Mathf.Pow(Mathf.Sin(Mathf.PI * rawFlight), 0.72f);
                    for (int i = 0; i < speedLines.Length; i++)
                    {
                        float side = i % 2 == 0 ? -1f : 1f;
                        float trailY = 62f + i * 12f + Mathf.Sin(rawFlight * 9f + i) * 15f;
                        speedLines[i].anchoredPosition = new Vector2(
                            cardPosition.x + side * (cardWidth * 0.18f + i * 9f),
                            -(cardPosition.y + trailY));
                        speedLines[i].sizeDelta = new Vector2(
                            i % 3 == 0 ? 5.5f : 3f,
                            44f + (i % 3) * 28f);
                        speedLineImages[i].color = UiFactory.WithAlpha(
                            i % 2 == 0 ? UiFactory.Amber : UiFactory.Ice,
                            lineAlpha * (0.76f - i * 0.062f));
                    }
                    for (int i = 0; i < cardGhosts.Length; i++)
                    {
                        float ghostLag = Mathf.Clamp01(flight - (i + 1) * 0.068f);
                        float ghostInverse = 1f - ghostLag;
                        Vector2 ghostPosition =
                            ghostInverse * ghostInverse * flightStart +
                            2f * ghostInverse * ghostLag * flightControl +
                            ghostLag * ghostLag * attackPosition;
                        cardGhosts[i].anchoredPosition = new Vector2(
                            ghostPosition.x,
                            -ghostPosition.y + i * 3f);
                        cardGhosts[i].localScale = Vector3.one * (
                            Mathf.Lerp(0.90f, 1.035f, ghostLag) - i * 0.025f);
                        cardGhosts[i].localEulerAngles = new Vector3(
                            0f,
                            0f,
                            Mathf.LerpAngle(
                                sourceAngle - Mathf.Sign(clashDirection.x) * 3.4f,
                                -3.1f,
                                ghostLag) - i * 1.9f);
                        cardGhostGroups[i].alpha = lineAlpha *
                                                   Mathf.Clamp01(flight * 5f) *
                                                   (0.48f - i * 0.10f);
                    }
                    veil.color = UiFactory.WithAlpha(UiFactory.Night, 0.13f + 0.16f * flight);
                    flash.color = UiFactory.WithAlpha(UiFactory.White, 0f);
                    impactGroup.alpha = 0f;
                    sealGroup.alpha = 0f;
                    scanBeam.color = UiFactory.WithAlpha(UiFactory.Amber, 0f);
                    cardGroup.alpha = 1f;
                }
                else if (elapsedFx < impactBegin)
                {
                    float freeze = Mathf.Clamp01((elapsedFx - flightEnd) / Mathf.Max(0.01f, impactBegin - flightEnd));
                    cardPosition = attackPosition + new Vector2(
                        Mathf.Sin(freeze * Mathf.PI) * 3f,
                        -4f + Mathf.Sin(freeze * Mathf.PI) * 3f);
                    cardScale = Mathf.Lerp(1.105f, 1.095f, freeze);
                    cardAngle = Mathf.Lerp(-3.1f, -3.5f, freeze);
                    cardGroup.alpha = 1f;
                    for (int i = 0; i < speedLines.Length; i++)
                    {
                        speedLineImages[i].color = UiFactory.WithAlpha(speedLineImages[i].color, 0f);
                    }
                    for (int i = 0; i < cardGhostGroups.Length; i++)
                    {
                        cardGhostGroups[i].alpha = Mathf.MoveTowards(
                            cardGhostGroups[i].alpha,
                            0f,
                            Time.unscaledDeltaTime * 7.5f);
                    }
                    veil.color = UiFactory.WithAlpha(UiFactory.Night, 0.29f);
                    flash.color = UiFactory.WithAlpha(UiFactory.White, 0.045f * Mathf.Sin(freeze * Mathf.PI));
                    impactGroup.alpha = 0f;
                    sealGroup.alpha = 0f;
                    scanBeam.color = UiFactory.WithAlpha(UiFactory.Amber, 0f);
                    if (actor != null)
                    {
                        actor.anchoredPosition = actorBasePosition + new Vector2(0f, -29f);
                        actor.localScale = Vector3.Scale(
                            actorBaseScale,
                            new Vector3(1.034f, 0.974f, 1f));
                        actor.localEulerAngles = actorBaseEuler + new Vector3(0f, 0f, -1.25f);
                    }
                }
                else
                {
                    float impactDuration = Mathf.Max(0.01f, totalDuration - impactBegin);
                    float impact = Mathf.Clamp01((elapsedFx - impactBegin) / impactDuration);
                    float hit = Mathf.Sin(Mathf.PI * Mathf.Clamp01(impact / 0.3f));
                    float settle = EaseOutCubic01(Mathf.Clamp01(impact / 0.5f));
                    float exit = SmoothStep01(Mathf.Clamp01((impact - 0.82f) / 0.18f));
                    float decayedHit = Mathf.Exp(-5.8f * impact);
                    float jitter = Mathf.Sin(impact * 64f) * decayedHit * Mathf.Clamp01(impact / 0.05f);
                    if (!impactCuePlayed)
                    {
                        impactCuePlayed = true;
                        UiAudioBus.Play(UiSoundCue.Impact, 0.62f);
                    }
                    cardPosition = attackPosition + new Vector2(10f * jitter, 5f * jitter);
                    cardScale = 1.095f - 0.125f * settle + 0.024f * hit;
                    cardAngle = -3.5f - 4.8f * settle + 1.25f * jitter;
                    cardGroup.alpha = 1f - exit;

                    for (int i = 0; i < speedLines.Length; i++)
                    {
                        speedLineImages[i].color = UiFactory.WithAlpha(
                            speedLineImages[i].color,
                            0f);
                    }
                    for (int i = 0; i < cardGhostGroups.Length; i++)
                    {
                        cardGhostGroups[i].alpha = 0f;
                    }

                    float veilStrength = 0.29f + 0.08f * hit;
                    veil.color = UiFactory.WithAlpha(
                        UiFactory.Night,
                        veilStrength * (1f - exit));
                    flash.color = UiFactory.WithAlpha(
                        UiFactory.White,
                        0.17f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(impact / 0.21f)), 0.78f));

                    float burstT = Mathf.Clamp01(impact / 0.54f);
                    float burstAlpha = Mathf.Clamp01(Mathf.Clamp01(impact / 0.055f) *
                                                     (1f - SmoothStep01(Mathf.Clamp01((impact - 0.5f) / 0.34f))));
                    impactGroup.alpha = burstAlpha * 0.94f;
                    impactRoot.localScale = Vector3.one *
                                             (0.58f + 0.56f * EaseOutCubic01(burstT));
                    impactRoot.localEulerAngles = new Vector3(
                        0f,
                        0f,
                        Mathf.Sin(burstT * Mathf.PI) * 4.8f);
                    for (int i = 0; i < burstRays.Length; i++)
                    {
                        float rayDelay = (i % 4) * 0.014f;
                        float rayT = Mathf.Clamp01((impact - rayDelay) / 0.46f);
                        float rayEase = EaseOutCubic01(rayT);
                        float rayFade = Mathf.Sin(Mathf.PI * Mathf.Clamp01(rayT * 1.18f)) *
                                        Mathf.Pow(1f - rayT, 0.55f);
                        burstRays[i].sizeDelta = new Vector2(
                            i % 3 == 0 ? 6.5f : 3.6f,
                            (i % 3 == 0 ? 104f : 72f) * (0.56f + 0.62f * rayEase));
                        burstRayImages[i].color = UiFactory.WithAlpha(
                            i % 2 == 0 ? UiFactory.Amber : UiFactory.Ice,
                            0.94f * rayFade);
                    }

                    float ringT = Mathf.Clamp01((impact - 0.012f) / 0.47f);
                    shockwave.localScale = Vector3.one * Mathf.Lerp(
                        0.24f,
                        1.34f,
                        EaseOutCubic01(ringT));
                    shockwaveImage.color = UiFactory.WithAlpha(
                        UiFactory.Ice,
                        0.78f * Mathf.Pow(1f - ringT, 1.85f));

                    float debrisT = Mathf.Clamp01(impact / 0.52f);
                    for (int i = 0; i < debris.Length; i++)
                    {
                        float pieceDelay = (i % 5) * 0.018f;
                        float pieceT = Mathf.Clamp01((impact - pieceDelay) / 0.50f);
                        float radians = debrisAngles[i] * Mathf.Deg2Rad;
                        float distance = Mathf.Lerp(14f, debrisSpeeds[i], EaseOutCubic01(pieceT));
                        debris[i].anchoredPosition = new Vector2(180f, -180f) +
                                                    new Vector2(Mathf.Cos(radians), -Mathf.Sin(radians)) * distance;
                        debris[i].localEulerAngles = new Vector3(
                            0f,
                            0f,
                            i * 31f + pieceT * (150f + (i % 4) * 38f));
                        debris[i].localScale = Vector3.one * Mathf.Lerp(1f, 0.42f, pieceT);
                        debrisImages[i].color = UiFactory.WithAlpha(
                            i % 3 == 0 ? UiFactory.Amber : UiFactory.Paper,
                            0.84f * Mathf.Pow(1f - pieceT, 1.55f) *
                            Mathf.Clamp01((impact - pieceDelay) / 0.018f));
                    }

                    float sealIn = Mathf.Clamp01((impact - 0.025f) / 0.15f);
                    float sealOut = 1f - Mathf.SmoothStep(
                        0f,
                        1f,
                        Mathf.Clamp01((impact - 0.55f) / 0.2f));
                    float sealEase = 1f - Mathf.Pow(1f - sealIn, 3f);
                    float sealBack = 1f + 1.70158f * Mathf.Pow(sealIn - 1f, 3f) +
                                     0.70158f * Mathf.Pow(sealIn - 1f, 2f);
                    float sealSettle = Mathf.Clamp01((impact - 0.235f) / 0.17f);
                    float sealSettleWave = Mathf.Sin(Mathf.PI * sealSettle);
                    Vector2 sealStart = new Vector2(
                        attackPosition.x + 360f,
                        -(attackPosition.y - 210f));
                    Vector2 sealLand = new Vector2(
                        attackPosition.x + 285f,
                        -(attackPosition.y - 108f));
                    seal.anchoredPosition = Vector2.LerpUnclamped(sealStart, sealLand, sealEase);
                    seal.localEulerAngles = new Vector3(
                        0f,
                        0f,
                        Mathf.LerpAngle(-18f, -9f, sealEase) + jitter * 0.9f);
                    seal.localScale = Vector3.one * (
                        (1.24f - 0.24f * sealBack) +
                        hit * 0.02f -
                        sealSettleWave * 0.095f);
                    seal.anchoredPosition += new Vector2(
                        0f,
                        -8f * sealSettleWave * Mathf.Clamp01((impact - 0.235f) / 0.05f));
                    sealGroup.alpha = Mathf.Clamp01(sealIn * sealOut);
                    if (impact > 0.74f)
                    {
                        seal.anchoredPosition += new Vector2(42f, -24f) *
                                                 Mathf.Clamp01((impact - 0.74f) / 0.26f);
                    }

                    float scanT = Mathf.Clamp01((impact - 0.055f) / 0.39f);
                    float scanAlpha = Mathf.Sin(Mathf.PI * scanT);
                    scanBeam.rectTransform.anchoredPosition = new Vector2(
                        Mathf.Lerp(0f, innerWidth - 9f, scanT),
                        -4f);
                    scanBeam.color = UiFactory.WithAlpha(UiFactory.Amber, 0.9f * scanAlpha);

                    if (actor != null)
                    {
                        float press = Mathf.Exp(-10.5f * impact);
                        float reboundWindow = Mathf.Clamp01((impact - 0.022f) / 0.62f);
                        float rebound = Mathf.Sin(Mathf.PI * reboundWindow) *
                                        Mathf.Pow(1f - reboundWindow, 0.38f) *
                                        Mathf.Exp(-0.72f * impact);
                        float settleWave = Mathf.Sin(reboundWindow * Mathf.PI * 2f) *
                                           Mathf.Pow(1f - reboundWindow, 1.75f);
                        actor.anchoredPosition = actorBasePosition + new Vector2(
                            2f * Mathf.Sin(reboundWindow * Mathf.PI * 3f) *
                            Mathf.Pow(1f - reboundWindow, 1.7f),
                            -29f * press + 31f * rebound + 2.4f * settleWave);
                        actor.localScale = Vector3.Scale(
                            actorBaseScale,
                            new Vector3(
                                1f + 0.034f * press + 0.024f * rebound,
                                1f - 0.026f * press + 0.014f * rebound -
                                0.006f * Mathf.Abs(settleWave),
                                1f));
                        actor.localEulerAngles = actorBaseEuler + new Vector3(
                            0f,
                            0f,
                            -1.25f * press +
                            0.92f * Mathf.Sin(Mathf.PI * reboundWindow) *
                            Mathf.Pow(1f - reboundWindow, 0.7f) +
                            0.72f * settleWave);
                    }
                }

                card.anchoredPosition = new Vector2(cardPosition.x, -cardPosition.y);
                card.localScale = Vector3.one * cardScale;
                card.localEulerAngles = new Vector3(0f, 0f, cardAngle);
                yield return null;
            }

            if (fx != null)
            {
                Destroy(fx.gameObject);
            }
        }

        private static float SmoothStep01(float value)
        {
            float t = Mathf.Clamp01(value);
            return t * t * (3f - 2f * t);
        }

        private static float EaseOutCubic01(float value)
        {
            float t = Mathf.Clamp01(value);
            return 1f - Mathf.Pow(1f - t, 3f);
        }

        private static string FindDescendantText(Transform root, string name)
        {
            if (root == null)
            {
                return "";
            }
            Transform target = root.Find(name);
            if (target != null)
            {
                Text text = target.GetComponent<Text>();
                if (text != null)
                {
                    return text.text;
                }
            }
            for (int i = 0; i < root.childCount; i++)
            {
                string nested = FindDescendantText(root.GetChild(i), name);
                if (!string.IsNullOrEmpty(nested))
                {
                    return nested;
                }
            }
            return "";
        }

        private static Vector2 GetRectCenterInTopLeft(RectTransform target, RectTransform root)
        {
            Vector3[] corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector3 worldCenter = (corners[0] + corners[2]) * 0.5f;
            Vector3 local = root.InverseTransformPoint(worldCenter);
            return new Vector2(
                local.x + root.rect.width * 0.5f,
                root.rect.height * 0.5f - local.y);
        }

        private void CommitAnswerChoice(AnswerKind kind)
        {
            if (core.ChooseAnswer(kind, evidenceGuardEnabled))
            {
                answerOrder.Clear();
                PrepareFollowUpOrder(core.Snapshot());
                if (!deferCardRender)
                {
                    RenderInterview();
                }
            }
            else if (!deferCardRender)
            {
                RenderInterview();
            }
        }

        private void ChooseAnswer(AnswerKind kind)
        {
            if (InputReady() && !cardPlayBusy)
            {
                CommitAnswerChoice(kind);
            }
        }

        private void ActivateTempoCard(TempoCardKind kind)
        {
            if (core.UseTempoCard(kind))
            {
                RenderInterview();
            }
        }

        private void CommitFollowUpChoice(FollowUpData option)
        {
            if (core.ChooseFollowUp(option, evidenceGuardEnabled))
            {
                followUpOrder.Clear();
                if (!deferCardRender)
                {
                    RenderInterview();
                }
            }
            else if (!deferCardRender)
            {
                RenderInterview();
            }
        }

        private void ChooseFollowUp(FollowUpData option)
        {
            if (InputReady() && !cardPlayBusy)
            {
                CommitFollowUpChoice(option);
            }
        }

        private void ToggleEvidenceGuard()
        {
            if (!InputReady())
            {
                return;
            }
            evidenceGuardEnabled = !evidenceGuardEnabled;
            RenderInterview();
            inputUnlockAt = Time.unscaledTime;
        }

        private void ConcedeRoundAgenda()
        {
            if (!InputReady() || cardPlayBusy)
            {
                return;
            }
            if (core.ConcedeRoundAgenda())
            {
                RenderInterview();
                inputUnlockAt = Time.unscaledTime;
            }
        }

        private void NextQuestion()
        {
            if (!InputReady())
            {
                return;
            }
            bool finished = core.NextQuestion();
            answerOrder.Clear();
            followUpOrder.Clear();
            if (!finished)
            {
                RenderInterview();
                return;
            }
            ending = core.EvaluateEnding();
            currentRunPassed = CampaignRules.IsPassingEnding(ending);
            RecordEnding(ending, core.Snapshot().Stats.Offer);
            RenderResult();
        }

        private bool InputReady()
        {
            return !transitionBusy &&
                   !cardPlayBusy &&
                   Time.unscaledTime >= inputUnlockAt;
        }

        private void RenderResult()
        {
            CoreSnapshot snapshot = core.Snapshot();
            UiAudioBus.PlayMusic(UiMusicMode.Lobby);
            ClearScreen();
            SetCanvasBackdrop(UiFactory.Sky);
            AddEnvelopeArt(canvas.transform, "VerdictStage", resultBackdropSprite, Color.white);
            UiFactory.Image(screenRoot, "StageWash", 0f, 0f, CanvasWidth, CanvasHeight, UiFactory.WithAlpha(UiFactory.SkyPale, 0.08f));
            UiFactory.GradientImage(screenRoot, "LeftFilm", 0f, 0f, 900f, CanvasHeight, UiFactory.WithAlpha(UiFactory.Paper, 0.96f), UiFactory.WithAlpha(UiFactory.Paper, 0f), true);
            UiFactory.GradientImage(screenRoot, "BottomFilm", 0f, 730f, CanvasWidth, 170f, UiFactory.WithAlpha(UiFactory.Steel, 0.3f), UiFactory.WithAlpha(UiFactory.Steel, 0f), false);
            UiFactory.GradientImage(screenRoot, "TopFilm", 0f, 54f, CanvasWidth, 98f, UiFactory.WithAlpha(UiFactory.Ink, 0f), UiFactory.WithAlpha(UiFactory.Ink, 0.18f), false);
            BuildResultHeader(snapshot);

            Color accent = UiFactory.Hex(ending.AccentHex);
            Color verdictFill = Color.Lerp(accent, UiFactory.White, 0.34f);
            Color epilogueFill = Color.Lerp(accent, UiFactory.White, 0.66f);
            RectTransform resultPanel = UiFactory.CutPanel(screenRoot, "ResultPanel", 42f, 82f, 766f, 804f, UiFactory.Paper, UiFactory.Ink, 3f, true, 10f, 30);
            UiFactory.Image(resultPanel, "PosterSpine", 0f, 16f, 5f, 593f, UiFactory.Crimson);
            RectTransform verdict = UiFactory.CutPanel(resultPanel, "VerdictStamp", 26f, 14f, 164f, 62f, verdictFill, UiFactory.Ink, 3f, true, 5f, 16);
            verdict.localEulerAngles = new Vector3(0f, 0f, -2.2f);
            UiFactory.Text(verdict, "VerdictValue", ending.Verdict, 0f, 0f, 164f, 62f, 25, UiFactory.Night, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Text(resultPanel, "ResultCase", resume.Candidate + "  /  " + resume.Company + " · " + resume.Role, 214f, 25f, 520f, 26f, 13, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            string resultMeta = currentLevel == null
                ? "FINAL CANDIDATE REPORT  //  QUICK SESSION"
                : currentLevel.Id + "  //  " + currentLevel.Title + "  //  " + snapshot.Difficulty.Band;
            UiFactory.Text(resultPanel, "ResultCaseMeta", resultMeta, 214f, 51f, 520f, 18f, 9, UiFactory.Muted, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            bool offerWarning = ending.Title.StartsWith("Offer");
            string displayTitle = offerWarning ? "Offer 到手，\n背调在路上" : ending.Title;
            int titleSize = offerWarning ? 50 : 61;
            UiFactory.Text(resultPanel, "ResultEyebrow", "INTERVIEW RESULT  /  面试结束", 28f, 90f, 480f, 22f, 10, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text resultTitle = UiFactory.Text(resultPanel, "ResultTitle", displayTitle, 24f, 108f, 718f, 112f, titleSize, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold, 0.9f);
            AddTextShadow(resultTitle, UiFactory.WithAlpha(UiFactory.Amber, 0.95f), new Vector2(6f, -6f));
            UiFactory.Text(resultPanel, "ResultSummary", ending.Summary, 28f, 226f, 704f, 58f, 16, UiFactory.InkSoft, font, TextAnchor.UpperLeft, FontStyle.Normal, 1.14f);

            AddResultStat(resultPanel, "Offer", "录用值", snapshot.Stats.Offer, UiFactory.Crimson, 28f, 304f);
            AddResultStat(resultPanel, "Trust", "可信度", snapshot.Stats.Trust, UiFactory.Sky, 270f, 304f);
            AddResultStat(resultPanel, "Integrity", "诚信值", snapshot.Stats.Integrity, UiFactory.Lime, 512f, 304f);

            RectTransform epilogue = UiFactory.CutPanel(resultPanel, "Epilogue", 28f, 408f, 704f, 116f, epilogueFill, UiFactory.Ink, 3f, true, 7f, 20);
            UiFactory.CutPanel(epilogue, "EpilogueIcon", 18f, 26f, 56f, 56f, UiFactory.WithAlpha(UiFactory.Night, 0.9f), UiFactory.Night, 0f, false, 0f, 12);
            UiFactory.Text(epilogue, "EpilogueIconText", ending.Verdict.Substring(0, 1), 18f, 26f, 56f, 56f, 24, accent, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Text(epilogue, "EpilogueLabel", "结局之后  /  AFTERMATH", 92f, 15f, 250f, 20f, 10, UiFactory.Night, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(epilogue, "EpilogueText", ending.Epilogue, 92f, 39f, 588f, 64f, 15, UiFactory.Night, font, TextAnchor.UpperLeft, FontStyle.Bold, 1.11f);

            RectTransform advice = UiFactory.CutPanel(resultPanel, "AdvicePanel", 28f, 538f, 704f, 78f, UiFactory.SkyPale, UiFactory.Ink, 2f, false, 0f, 16);
            UiFactory.Image(advice, "AdviceRule", 0f, 0f, 6f, 74f, UiFactory.Blue);
            UiFactory.Text(advice, "AdviceLabel", "本局复盘  /  NOTES", 22f, 9f, 150f, 18f, 9, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(advice, "Advice", ending.Advice, 22f, 30f, 660f, 40f, 12, UiFactory.Ink, font, TextAnchor.UpperLeft, FontStyle.Bold, 1.05f);
            string mechanismSummary = snapshot.KeyMechanisms == null || snapshot.KeyMechanisms.Count == 0
                ? "如实叙事"
                : string.Join("  ·  ", snapshot.KeyMechanisms.GetRange(0, Math.Min(5, snapshot.KeyMechanisms.Count)).ToArray());
            UiFactory.Text(resultPanel, "Mechanisms", "<color=#5B6780>本局关键词</color>   " + mechanismSummary, 30f, 631f, 700f, 22f, 11, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            int guardCount = snapshot.EvidenceUses > snapshot.SalvageCount
                ? snapshot.EvidenceUses - snapshot.SalvageCount
                : 0;
            Text countSummary = UiFactory.Text(resultPanel, "Counts", "如实 " + snapshot.HonestCount + "  /  精修 " + snapshot.PolishCount + "  /  加戏 " + snapshot.StretchCount + "  /  护盘 " + guardCount + "  /  兑现 " + snapshot.SalvageCount + "  /  失守 " + (snapshot.ContradictionCount + snapshot.DriftCount) + "  /  出牌 " + snapshot.TempoCardUses + "  /  论证 " + snapshot.RhythmCompleted + "  /  熟练 " + snapshot.TempoMasteredPlays + "  /  重排 " + snapshot.RhythmBroken + "  /  突发 " + snapshot.EventSuccesses + "/" + snapshot.EventsResolved, 30f, 654f, 704f, 20f, 9, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            countSummary.resizeTextForBestFit = true;
            countSummary.resizeTextMinSize = 7;
            countSummary.resizeTextMaxSize = 9;
            countSummary.verticalOverflow = VerticalWrapMode.Truncate;
            if (currentLevel == null)
            {
                UiFactory.CutButton(resultPanel, "Again", "再抽一份简历   →", 28f, 696f, 286f, 58f, UiFactory.Crimson, UiFactory.White, font, StartNewGameFromResult, 17, true, UiFactory.Ink, TextAnchor.MiddleCenter, 20);
                UiFactory.CutButton(resultPanel, "Home", "返回首页", 328f, 696f, 172f, 58f, UiFactory.White, UiFactory.Ink, font, ShowTitle, 14, false, UiFactory.Ink, TextAnchor.MiddleCenter, 20);
            }
            else
            {
                bool campaignComplete = currentRunPassed && currentLevelIndex >= CampaignRules.TotalLevels - 1;
                string primaryLabel = campaignComplete
                    ? "全部通关 · 返回地图"
                    : currentRunPassed
                        ? "挑战下一关   →"
                        : "重试本关   →";
                UiFactory.CutButton(resultPanel, "Again", primaryLabel, 28f, 696f, 286f, 58f, UiFactory.Crimson, UiFactory.White, font, StartNewGameFromResult, 17, true, UiFactory.Ink, TextAnchor.MiddleCenter, 20);
                UiFactory.CutButton(resultPanel, "CampaignMap", "返回关卡地图", 328f, 696f, 196f, 58f, UiFactory.White, UiFactory.Ink, font, ShowCampaign, 14, false, UiFactory.Ink, TextAnchor.MiddleCenter, 20);
            }

            float evidenceHeaderX = CanvasWidth - 606f;
            float evidencePaperX = CanvasWidth - 594f;
            UiFactory.CutPanel(screenRoot, "EvidenceHeaderCard", evidenceHeaderX, 80f, 590f, 88f, UiFactory.Paper, UiFactory.Ink, 2f, false, 0f, 18);
            UiFactory.Text(screenRoot, "EvidenceLabel", "ONE RESUME  //  MANY WAYS TO TELL IT", evidenceHeaderX + 16f, 84f, 500f, 18f, 10, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(screenRoot, "EvidenceTitle", "同一份简历，换一种漂亮说法", evidenceHeaderX + 14f, 105f, 570f, 34f, 22, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(screenRoot, "EvidenceSub", "纸面经历没有改变。被调整的，是面试官听见它的方式。", evidenceHeaderX + 16f, 143f, 560f, 24f, 12, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            BuildResumePaper(snapshot, evidencePaperX, 176f, 568f, 694f, "SAME RESUME  //  原经历一字未改");
            UiFactory.Reveal(resultPanel, 0.02f, new Vector2(-20f, 0f), 0.34f);
        }

        private void BuildResultHeader(CoreSnapshot snapshot)
        {
            RectTransform bar = UiFactory.Panel(screenRoot, "ResultHeader", 0f, 0f, CanvasWidth, 58f, UiFactory.Steel, UiFactory.Ink, 3f, true, 4f, 0f);
            UiFactory.Image(bar, "BottomRule", 0f, 52f, CanvasWidth, 3f, UiFactory.Ink);
            UiFactory.Image(bar, "RedTick", 0f, 0f, 154f, 7f, UiFactory.Amber);
            AddBrand(bar, 24f, 9f, true, true);
            UiFactory.Text(bar, "Case", "本次样本  //  " + resume.Candidate + " / " + resume.Role, 500f, 16f, 430f, 24f, 11, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(bar, "ResultTag", "VERDICT  /  FINAL", 928f, 16f, 184f, 24f, 10, UiFactory.Ice, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Button(bar, "ResultSettings", "设置", CanvasWidth - 316f, 8f, 112f, 36f, UiFactory.WithAlpha(UiFactory.Night, 0.66f), UiFactory.White, font, TryOpenSettings, 10, false, UiFactory.WithAlpha(UiFactory.Ice, 0.52f), TextAnchor.MiddleCenter, 12f);
            if (currentLevel == null)
            {
                UiFactory.Button(bar, "HomeTop", "← 返回首页", CanvasWidth - 186f, 8f, 158f, 36f, UiFactory.Paper, UiFactory.Ink, font, ShowTitle, 11, true, UiFactory.Ink, TextAnchor.MiddleCenter, 12f);
            }
            else
            {
                UiFactory.Button(bar, "HomeTop", "← 关卡地图", CanvasWidth - 186f, 8f, 158f, 36f, UiFactory.Paper, UiFactory.Ink, font, ShowCampaign, 11, true, UiFactory.Ink, TextAnchor.MiddleCenter, 12f);
            }
        }

        private void AddResultStat(Transform parent, string name, string label, int value, Color accent, float x, float y)
        {
            UiFactory.Text(parent, name + "Label", label, x, y, 110f, 22f, 11, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(parent, name + "Value", value.ToString(), x + 130f, y - 7f, 80f, 44f, 35, UiFactory.Ink, font, TextAnchor.MiddleRight, FontStyle.Bold);
            UiFactory.Image(parent, name + "Rule", x, y + 44f, 210f, 2f, UiFactory.WithAlpha(UiFactory.Ink, 0.16f));
            for (int i = 0; i < 10; i++)
            {
                bool filled = value >= (i + 1) * 10;
                Color segment = filled ? accent : UiFactory.WithAlpha(accent, 0.16f);
                UiFactory.Image(parent, name + "Segment" + i, x + i * 21f, y + 52f, 16f, 6f, segment);
            }
        }

        private void AddBrand(Transform parent, float x, float y, bool compact, bool onDark = false)
        {
            float markSize = compact ? 38f : 44f;
            RectTransform mark = UiFactory.CutPanel(parent, "BrandMark", x, y, markSize, markSize, UiFactory.Crimson, UiFactory.Ink, 2f, true, 2f, compact ? 12 : 14);
            mark.localEulerAngles = new Vector3(0f, 0f, -2f);
            UiFactory.Text(mark, "MarkText", "面", 0f, 0f, markSize, markSize, compact ? 18 : 24, UiFactory.White, font, TextAnchor.MiddleCenter, FontStyle.Bold);
            bool darkBackground = !compact || onDark;
            UiFactory.Text(parent, "BrandName", "面试模拟器", x + markSize + 12f, y + 4f, 180f, 30f, compact ? 16 : 20, darkBackground ? UiFactory.White : UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        private void AddFeatureChip(Transform parent, string label, float x, float y, float width, Color fill)
        {
            UiFactory.Panel(parent, "Chip_" + label, x, y, width, 36f, fill, fill, 0f, false, 0f, 18f);
            UiFactory.Text(parent, "ChipText_" + label, label, x, y, width, 36f, 13, UiFactory.Ink, font, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        private static void AddTextShadow(Text text, Color color, Vector2 distance)
        {
            Shadow shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = color;
            shadow.effectDistance = distance;
            shadow.useGraphicAlpha = true;
        }

        private void AddEnvelopeArt(Transform parent, string name, Sprite sprite, Color tint)
        {
            RectTransform frame = UiFactory.Stretch(parent, name + "Frame");
            frame.SetSiblingIndex(canvasBackdrop.GetSiblingIndex() + 1);
            heroFrame = frame;
            frame.gameObject.AddComponent<RectMask2D>();
            RectTransform artRect = UiFactory.CreateRect(frame, name);
            artRect.anchorMin = new Vector2(0.5f, 0.5f);
            artRect.anchorMax = new Vector2(0.5f, 0.5f);
            artRect.pivot = new Vector2(0.5f, 0.5f);
            artRect.anchoredPosition = Vector2.zero;
            artRect.sizeDelta = new Vector2(1600f, 900f);
            AspectRatioFitter fitter = artRect.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 16f / 9f;
            Image image = artRect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = tint;
            image.raycastTarget = false;
            if (sprite == null)
            {
                image.color = UiFactory.Sky;
            }
        }

        private Color KindTextColor(AnswerKind kind)
        {
            return kind == AnswerKind.Honest ? UiFactory.Hex("#087A5B") : kind == AnswerKind.Polish ? UiFactory.Hex("#A45C00") : UiFactory.Hex("#BE3040");
        }

        private static Color StanceColor(ProbeStance stance)
        {
            switch (stance)
            {
                case ProbeStance.Evidence:
                    return UiFactory.Green;
                case ProbeStance.Boundary:
                    return UiFactory.Sky;
                case ProbeStance.Deflect:
                    return UiFactory.Amber;
                default:
                    return UiFactory.Red;
            }
        }

        private static string snapshotStyleLine(InterviewerStyle style)
        {
            switch (style)
            {
                case InterviewerStyle.Evidence:
                    return "证据派  /  PROOF";
                case InterviewerStyle.Narrative:
                    return "表达派  /  STORY";
                case InterviewerStyle.Risk:
                    return "风险派  /  RISK";
                default:
                    return "结果派  /  OUTCOME";
            }
        }

        private static string FormatDelta(StatDelta delta, int fontSize)
        {
            return DeltaPart("录用", delta.Offer) + "    " + DeltaPart("可信", delta.Trust) + "    " + DeltaPart("诚信", delta.Integrity);
        }

        private static string DeltaPart(string label, int value)
        {
            Color color = value >= 0 ? UiFactory.Hex("#087A5B") : UiFactory.Hex("#B82F3F");
            string sign = value > 0 ? "+" : "";
            return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + "><b>" + label + " " + sign + value + "</b></color>";
        }

        private static string GetResumeStamp(List<HistoryEntry> history)
        {
            bool polish = false;
            bool stretch = false;
            for (int i = 0; i < history.Count; i++)
            {
                polish |= history[i].Kind == AnswerKind.Polish;
                stretch |= history[i].Kind == AnswerKind.Stretch;
            }
            if (stretch)
            {
                return "嘴上加戏";
            }
            if (polish)
            {
                return "说法精修";
            }
            return history.Count > 0 ? "如实讲述" : null;
        }

        private static bool HasKind(List<HistoryEntry> history, AnswerKind kind)
        {
            for (int i = 0; i < history.Count; i++)
            {
                if (history[i].Kind == kind)
                {
                    return true;
                }
            }
            return false;
        }

    }
}
