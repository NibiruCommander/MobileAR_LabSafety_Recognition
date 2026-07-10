using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LabHomeDashboardUI : MonoBehaviour
{
    public SafetyContentManager safetyContentManager;
    public TrainingProgressManager progressManager;
    public AdmissionProgressManager admissionProgressManager;
    public RecognitionManager recognitionManager;
    public EmergencyNavigationDemoUI emergencyNavigationUI;
    public GameObject panel;
    public TMP_Text labText;
    public TMP_Text userText;
    public TMP_Text progressText;
    public Image progressFillImage;
    public GameObject progressBarRoot;
    public TMP_Text tutorText;
    public TMP_Text languageButtonText;
    public CertificateButtonController certificateButtonController;
    public CertificatePanelUI certificatePanelUI;
    public AdminTrainingExportService adminExportService;
    public GeneralAdmissionExamUI generalAdmissionExamUI;
    private RectTransform progressFillRect;

    private static readonly Color Navy = new Color(0.03f, 0.12f, 0.24f, 1f);
    private static readonly Color DeepBlue = new Color(0.90f, 0.95f, 1f, 1f);
    private static readonly Color TechBlue = new Color(0.12f, 0.44f, 0.86f, 1f);
    private static readonly Color Gold = new Color(0.73f, 0.56f, 0.18f, 1f);
    private static readonly Color CardWhite = new Color(1f, 1f, 1f, 0.98f);
    private static readonly Color PageBackground = new Color(0.95f, 0.96f, 0.985f, 1f);
    private static readonly Color TextDark = new Color(0.07f, 0.09f, 0.13f, 1f);
    private static readonly Color TextMuted = new Color(0.44f, 0.48f, 0.54f, 1f);
    private static Sprite roundedSprite;

    public static LabHomeDashboardUI CreateDefaultDashboard()
    {
        EnsureEventSystem();

        GameObject canvasObject = new GameObject("LabHomeDashboardCanvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 160;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440f, 2560f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        LabHomeDashboardUI dashboard = canvasObject.AddComponent<LabHomeDashboardUI>();
        dashboard.BuildUI(canvasObject.transform);
        return dashboard;
    }

    private void Awake()
    {
        EnsureReferences();
    }

    private void OnEnable()
    {
        TrainingProgressManager.ProgressChanged += Refresh;
        AdmissionProgressManager.AdmissionProgressChanged += Refresh;
        LocalizationManager.LanguageChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        TrainingProgressManager.ProgressChanged -= Refresh;
        AdmissionProgressManager.AdmissionProgressChanged -= Refresh;
        LocalizationManager.LanguageChanged -= Refresh;
    }

    private void Start()
    {
        if (SceneManager.GetActiveScene().name != LabSafetySceneFlow.HomeSceneName)
        {
            HideHome();
            return;
        }

        ShowHome();
    }

    public void ShowHome()
    {
        EnsureReferences();
        EnsureUIBuilt();

        if (panel != null)
        {
            panel.SetActive(true);
            LabSafetyUIAnimator.FadeIn(this, panel, 0.22f);
        }

        if (recognitionManager != null)
        {
            recognitionManager.SetRecognitionPaused(true);
            recognitionManager.SetTargetInfoCardsSuppressed(true);
        }

        Refresh();
    }

    public void HideHome()
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    private void StartARExperience()
    {
        if (recognitionManager != null)
        {
            recognitionManager.EnterARExperienceMode();
            return;
        }

        LabSafetySceneFlow.LoadARExperience();
    }

    private void OpenGeneralAdmissionExam()
    {
        EnsureReferences();
        EnsureUIBuilt();
        if (generalAdmissionExamUI == null)
        {
            generalAdmissionExamUI = GeneralAdmissionExamUI.CreateDefault(panel.transform);
        }

        generalAdmissionExamUI.Show();
    }

    private void RefreshTutorPrompt()
    {
        if (tutorText == null)
        {
            return;
        }

        tutorText.text =
            LocalizationManager.T("home.aiTutor") + "\n" +
            LocalizationManager.Choose("Current mode: mock guidance. Select equipment in AR Training to ask context questions.", "当前为模拟指导模式。进入 AR 培训并选择设备后，可在详情中提问。");
    }

    public void Refresh()
    {
        EnsureReferences();

        if (safetyContentManager == null || progressManager == null)
        {
            return;
        }

        if (labText != null)
        {
            labText.text = safetyContentManager.laboratoryName;
        }

        if (userText != null)
        {
            userText.text = $"{safetyContentManager.studentDisplayName}\n{safetyContentManager.studentIdentifier}";
        }

        float admissionPercent = admissionProgressManager != null ? admissionProgressManager.GetAdmissionCompletionPercent() : 0f;
        if (progressText != null)
        {
            progressText.text = LocalizationManager.IsChinese
                ? $"实验室准入进度 {Mathf.RoundToInt(admissionPercent)}%\n通识考试最高 {admissionProgressManager.highestGeneralExamScore} 分 · 证书{(admissionProgressManager.CertificateEligible ? "可签发" : "未解锁")}"
                : $"Admission progress {Mathf.RoundToInt(admissionPercent)}%\nBest exam {admissionProgressManager.highestGeneralExamScore} · Certificate {(admissionProgressManager.CertificateEligible ? "ready" : "locked")}";
        }

        if (progressFillImage != null && progressBarRoot != null && progressBarRoot.activeSelf)
        {
            progressFillRect = progressFillImage.GetComponent<RectTransform>();
            LabSafetyUIAnimator.AnimateFill(this, progressFillRect, Mathf.Clamp01(admissionPercent / 100f), 0.28f);
        }

        RefreshTutorPrompt();
        if (languageButtonText != null)
        {
            languageButtonText.text = LocalizationManager.IsChinese ? "EN" : "CN";
        }
        certificateButtonController?.Refresh();
    }

    private void EnsureReferences()
    {
        if (safetyContentManager == null)
        {
            safetyContentManager = FindObjectOfType<SafetyContentManager>();
        }

        if (progressManager == null)
        {
            progressManager = TrainingProgressManager.EnsureInstance();
        }

        if (admissionProgressManager == null)
        {
            admissionProgressManager = AdmissionProgressManager.EnsureInstance();
        }

        if (recognitionManager == null)
        {
            recognitionManager = FindObjectOfType<RecognitionManager>();
        }
    }

    private void BuildUI(Transform canvasTransform)
    {
        panel = CreatePanel(canvasTransform, "HomeDashboardPanel", Vector2.zero, Vector2.one, PageBackground);

        GameObject heroCard = CreatePanel(panel.transform, "BrandHeroCard", new Vector2(0.06f, 0.76f), new Vector2(0.94f, 0.94f), Navy);
        AddSoftShadow(heroCard);
        Mask heroMask = heroCard.AddComponent<Mask>();
        heroMask.showMaskGraphic = true;
        Sprite heroSprite = LabSafetyUIFactory.LoadBrandSprite(LabSafetyUIFactory.HomeHeroResource);
        if (heroSprite != null)
        {
            Image heroImage = LabSafetyUIFactory.CreateImage(heroCard.transform, "HomeHeroImage", Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.38f), heroSprite);
            heroImage.type = Image.Type.Simple;
            AspectRatioFitter heroFitter = heroImage.gameObject.AddComponent<AspectRatioFitter>();
            heroFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            heroFitter.aspectRatio = heroSprite.rect.width / heroSprite.rect.height;
            heroImage.transform.SetAsFirstSibling();
        }
        else
        {
            GameObject heroFallbackPanel = CreatePanel(heroCard.transform, "HeroFallbackPanel", new Vector2(0.62f, 0.14f), new Vector2(0.94f, 0.84f), new Color(0.90f, 0.95f, 1f, 0.12f));
            TMP_Text heroFallback = CreateText(heroFallbackPanel.transform, "HeroFallback", 22, new Vector2(0.10f, 0.18f), new Vector2(0.90f, 0.82f), TextAlignmentOptions.Center, new Color(0.86f, 0.92f, 1f, 1f));
            heroFallback.text = "HKUST(GZ)\nLab Safety";
        }

        Sprite logoSprite = LabSafetyUIFactory.LoadBrandSprite(LabSafetyUIFactory.BrandLogoResource);
        GameObject logoBadge = CreatePanel(heroCard.transform, "BrandLogoBadge", new Vector2(0.05f, 0.58f), new Vector2(0.23f, 0.88f), CardWhite);
        if (logoSprite != null)
        {
            LabSafetyUIFactory.CreateImage(logoBadge.transform, "HKUSTGZLogo", new Vector2(0.12f, 0.12f), new Vector2(0.88f, 0.88f), Color.white, logoSprite);
        }
        else
        {
            TMP_Text logoFallback = CreateText(logoBadge.transform, "LogoFallback", 18, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), TextAlignmentOptions.Center, Navy);
            logoFallback.text = "HKUST\n(GZ)";
        }

        TMP_Text title = CreateText(heroCard.transform, "Title", 50, new Vector2(0.28f, 0.30f), new Vector2(0.94f, 0.82f), TextAlignmentOptions.MidlineLeft, Color.white);
        title.fontStyle = FontStyles.Bold;
        title.enableWordWrapping = false;
        title.enableAutoSizing = true;
        title.fontSizeMin = 32f;
        title.fontSizeMax = 50f;
        LocalizedText.Bind(title, "app.title");

        Button languageButton = CreateButton(panel.transform, "LanguageButton", "CN", 24, new Vector2(0.83f, 0.955f), new Vector2(0.94f, 0.99f), CardWhite, TechBlue);
        languageButtonText = languageButton.GetComponentInChildren<TMP_Text>();
        languageButton.onClick.AddListener(() => LocalizationManager.EnsureInstance().ToggleLanguage());

        GameObject labCard = CreatePanel(panel.transform, "LabCard", new Vector2(0.06f, 0.63f), new Vector2(0.94f, 0.74f), CardWhite);
        AddSoftShadow(labCard);
        LocalizedText.Bind(CreateText(labCard.transform, "LabLabel", 22, new Vector2(0.05f, 0.58f), new Vector2(0.44f, 0.88f), TextAlignmentOptions.Left, Gold), "home.currentLab");
        labText = CreateText(labCard.transform, "LabName", 31, new Vector2(0.05f, 0.16f), new Vector2(0.66f, 0.58f), TextAlignmentOptions.Left, Navy);
        Button labSelectButton = CreateButton(labCard.transform, "LabSelect", "Only One Lab", 22, new Vector2(0.68f, 0.25f), new Vector2(0.94f, 0.72f), DeepBlue, TechBlue);
        LocalizedText.Bind(labSelectButton.GetComponentInChildren<TMP_Text>(), "home.onlyLab");
        labSelectButton.interactable = false;

        GameObject userCard = CreatePanel(panel.transform, "UserCard", new Vector2(0.06f, 0.50f), new Vector2(0.46f, 0.60f), CardWhite);
        AddSoftShadow(userCard);
        LocalizedText.Bind(CreateText(userCard.transform, "UserLabel", 21, new Vector2(0.08f, 0.58f), new Vector2(0.92f, 0.88f), TextAlignmentOptions.Left, TechBlue), "home.mockUser");
        userText = CreateText(userCard.transform, "UserText", 24, new Vector2(0.08f, 0.14f), new Vector2(0.92f, 0.58f), TextAlignmentOptions.Left, TextDark);

        GameObject progressCard = CreatePanel(panel.transform, "ProgressCard", new Vector2(0.54f, 0.50f), new Vector2(0.94f, 0.60f), CardWhite);
        AddSoftShadow(progressCard);
        progressText = CreateText(progressCard.transform, "ProgressText", 22, new Vector2(0.07f, 0.38f), new Vector2(0.93f, 0.88f), TextAlignmentOptions.Left, TextDark);
        GameObject progressBack = CreatePanel(progressCard.transform, "ProgressBack", new Vector2(0.07f, 0.14f), new Vector2(0.93f, 0.28f), new Color(0.86f, 0.90f, 0.95f, 1f));
        progressBarRoot = progressBack;
        GameObject progressFill = CreatePanel(progressBack.transform, "ProgressFill", Vector2.zero, new Vector2(0.01f, 1f), TechBlue);
        progressFillImage = progressFill.GetComponent<Image>();
        progressFillRect = progressFill.GetComponent<RectTransform>();
        progressBack.SetActive(false);

        Button arButton = CreateFeatureButton(panel.transform, "ARExperienceButton", LocalizationManager.T("home.enterARExperience"), "AR", new Vector2(0.06f, 0.355f), new Vector2(0.48f, 0.46f));
        LocalizedText.Bind(arButton.GetComponentInChildren<TMP_Text>(), "home.enterARExperience");
        arButton.onClick.AddListener(StartARExperience);

        Button examButton = CreateFeatureButton(panel.transform, "GeneralAdmissionExamButton", LocalizationManager.T("home.generalSafetyExam"), "80", new Vector2(0.52f, 0.355f), new Vector2(0.94f, 0.46f));
        LocalizedText.Bind(examButton.GetComponentInChildren<TMP_Text>(), "home.generalSafetyExam");
        examButton.onClick.AddListener(OpenGeneralAdmissionExam);

        GameObject tutorCard = CreatePanel(panel.transform, "TutorCard", new Vector2(0.06f, 0.07f), new Vector2(0.58f, 0.22f), CardWhite);
        AddSoftShadow(tutorCard);
        tutorText = CreateText(tutorCard.transform, "TutorText", 22, new Vector2(0.06f, 0.24f), new Vector2(0.94f, 0.88f), TextAlignmentOptions.TopLeft, TextDark);
        Button tutorButton = CreateButton(tutorCard.transform, "TutorPromptButton", "Tutor Hint", 20, new Vector2(0.62f, 0.08f), new Vector2(0.94f, 0.22f), DeepBlue, TechBlue);
        LocalizedText.Bind(tutorButton.GetComponentInChildren<TMP_Text>(), "home.tutorHint");
        tutorButton.onClick.AddListener(RefreshTutorPrompt);

        GameObject certificateCard = CreatePanel(panel.transform, "CertificateCard", new Vector2(0.62f, 0.07f), new Vector2(0.94f, 0.22f), CardWhite);
        AddSoftShadow(certificateCard);
        TMP_Text certificateHint = CreateText(certificateCard.transform, "CertificateHint", 20, new Vector2(0.08f, 0.52f), new Vector2(0.92f, 0.88f), TextAlignmentOptions.Center, TextMuted);
        LocalizedText.Bind(certificateHint, "certificate.locked");
        Button certificateButton = CreateButton(certificateCard.transform, "CertificateButton", "View Certificate", 22, new Vector2(0.12f, 0.14f), new Vector2(0.88f, 0.45f), DeepBlue, TechBlue);

        certificatePanelUI = gameObject.GetComponent<CertificatePanelUI>() ?? gameObject.AddComponent<CertificatePanelUI>();
        certificatePanelUI.Build(panel.transform);
        certificateButtonController = gameObject.GetComponent<CertificateButtonController>() ?? gameObject.AddComponent<CertificateButtonController>();
        certificateButtonController.Initialize(certificateButton, certificatePanelUI, progressManager, safetyContentManager, admissionProgressManager);
        adminExportService = gameObject.GetComponent<AdminTrainingExportService>() ?? gameObject.AddComponent<AdminTrainingExportService>();
        adminExportService.contentManager = safetyContentManager;
        adminExportService.progressManager = progressManager;
        adminExportService.admissionProgressManager = admissionProgressManager;

        Refresh();
        LabSafetyUIAnimator.SlideIn(this, heroCard.GetComponent<RectTransform>(), new Vector2(0f, -48f), 0.30f);
        LabSafetyUIAnimator.SlideIn(this, labCard.GetComponent<RectTransform>(), new Vector2(0f, -36f), 0.34f);
        LabSafetyUIAnimator.SlideIn(this, arButton.GetComponent<RectTransform>(), new Vector2(0f, -32f), 0.38f);
        LabSafetyUIAnimator.SlideIn(this, examButton.GetComponent<RectTransform>(), new Vector2(0f, -32f), 0.40f);
    }

    private void EnsureUIBuilt()
    {
        if (panel != null)
        {
            return;
        }

        BuildUI(transform);
    }

    private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        GameObject panelObject = new GameObject(name);
        panelObject.transform.SetParent(parent, false);

        Image image = panelObject.AddComponent<Image>();
        image.color = color;
        image.sprite = CreateRoundedSprite();
        image.type = Image.Type.Sliced;

        RectTransform rect = panelObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        return panelObject;
    }

    private static Button CreateButton(Transform parent, string name, string label, int fontSize, Vector2 anchorMin, Vector2 anchorMax, Color backgroundColor, Color textColor)
    {
        GameObject buttonObject = CreatePanel(parent, name, anchorMin, anchorMax, backgroundColor);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>();
        ColorBlock colors = button.colors;
        colors.normalColor = backgroundColor;
        colors.highlightedColor = Color.Lerp(backgroundColor, Color.white, 0.08f);
        colors.pressedColor = Color.Lerp(backgroundColor, Color.black, 0.08f);
        colors.selectedColor = backgroundColor;
        colors.disabledColor = new Color(0.84f, 0.86f, 0.90f, 0.75f);
        button.colors = colors;
        LabSafetyUIAnimator.AddPressFeedback(button);

        TMP_Text text = CreateText(buttonObject.transform, name + "Text", fontSize, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, textColor);
        text.text = label;
        text.fontStyle = FontStyles.Bold;
        text.raycastTarget = false;

        RectTransform textRect = text.GetComponent<RectTransform>();
        textRect.offsetMin = new Vector2(12f, 6f);
        textRect.offsetMax = new Vector2(-12f, -6f);

        return button;
    }

    private static Button CreateFeatureButton(Transform parent, string name, string label, string badge, Vector2 anchorMin, Vector2 anchorMax)
    {
        Button button = CreateButton(parent, name, label, 27, anchorMin, anchorMax, CardWhite, TechBlue);
        AddSoftShadow(button.gameObject);

        TMP_Text title = button.GetComponentInChildren<TMP_Text>();
        if (title != null)
        {
            title.alignment = TextAlignmentOptions.Left;
            title.fontSize = 27;
            RectTransform titleRect = title.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.30f, 0.20f);
            titleRect.anchorMax = new Vector2(0.94f, 0.82f);
            titleRect.offsetMin = Vector2.zero;
            titleRect.offsetMax = Vector2.zero;
        }

        GameObject badgePanel = CreatePanel(button.transform, name + "Badge", new Vector2(0.06f, 0.22f), new Vector2(0.23f, 0.78f), DeepBlue);
        badgePanel.GetComponent<Image>().raycastTarget = false;
        TMP_Text badgeText = CreateText(badgePanel.transform, name + "BadgeText", 22, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, TechBlue);
        badgeText.text = badge;
        badgeText.fontStyle = FontStyles.Bold;

        GameObject goldRule = CreatePanel(button.transform, name + "GoldRule", new Vector2(0f, 0f), new Vector2(1f, 0.045f), Gold);
        goldRule.GetComponent<Image>().raycastTarget = false;
        return button;
    }

    private static void AddSoftShadow(GameObject target)
    {
        if (target == null || target.GetComponent<Shadow>() != null)
        {
            return;
        }

        Shadow shadow = target.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.12f);
        shadow.effectDistance = new Vector2(0f, -8f);
        shadow.useGraphicAlpha = true;
    }

    private static TMP_Text CreateText(Transform parent, string name, int fontSize, Vector2 anchorMin, Vector2 anchorMax, TextAlignmentOptions alignment, Color color)
    {
        GameObject textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);

        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        LocalizationManager.ApplyCurrentFont(text);
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Bold;
        text.color = color;
        text.alignment = alignment;
        text.enableWordWrapping = true;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        return text;
    }

    private static Sprite CreateRoundedSprite()
    {
        if (roundedSprite != null)
        {
            return roundedSprite;
        }

        const int size = 64;
        const int radius = 14;
        Texture2D texture = new Texture2D(size, size, TextureFormat.ARGB32, false);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inside =
                    IsInsideRoundedCorner(x, y, radius, radius, radius) &&
                    IsInsideRoundedCorner(size - 1 - x, y, radius, radius, radius) &&
                    IsInsideRoundedCorner(x, size - 1 - y, radius, radius, radius) &&
                    IsInsideRoundedCorner(size - 1 - x, size - 1 - y, radius, radius, radius);

                texture.SetPixel(x, y, inside ? Color.white : Color.clear);
            }
        }

        texture.Apply();
        roundedSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        return roundedSprite;
    }

    private static bool IsInsideRoundedCorner(int x, int y, int radius, int centerX, int centerY)
    {
        if (x >= radius || y >= radius)
        {
            return true;
        }

        int dx = x - centerX;
        int dy = y - centerY;
        return dx * dx + dy * dy <= radius * radius;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null)
        {
            return;
        }

        GameObject eventSystemObject = new GameObject("EventSystem");
        eventSystemObject.AddComponent<EventSystem>();
        eventSystemObject.AddComponent<StandaloneInputModule>();
    }
}
