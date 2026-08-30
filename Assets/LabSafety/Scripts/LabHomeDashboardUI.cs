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
    public TMP_Text userLabel;
    public TMP_Text userText;
    public TMP_Text progressText;
    public Image progressFillImage;
    public GameObject progressBarRoot;
    public TMP_Text languageButtonText;
    public CertificateButtonController certificateButtonController;
    public CertificatePanelUI certificatePanelUI;
    public AdminTrainingExportService adminExportService;
    public GeneralAdmissionExamUI generalAdmissionExamUI;
    public Button accountButton;
    private RectTransform progressFillRect;

    private static readonly Color Navy = new Color(0.03f, 0.12f, 0.24f, 1f);
    private static readonly Color DeepBlue = new Color(0.90f, 0.95f, 1f, 1f);
    private static readonly Color TechBlue = new Color(0.12f, 0.44f, 0.86f, 1f);
    private static readonly Color Gold = new Color(0.73f, 0.56f, 0.18f, 1f);
    private static readonly Color CardWhite = new Color(1f, 1f, 1f, 0.98f);
    private static readonly Color PageBackground = new Color(0.95f, 0.96f, 0.985f, 1f);
    private static readonly Color TextDark = new Color(0.07f, 0.09f, 0.13f, 1f);
    private static readonly Color TextMuted = new Color(0.44f, 0.48f, 0.54f, 1f);

    public static LabHomeDashboardUI CreateDefaultDashboard()
    {
        EnsureEventSystem();

        GameObject canvasObject = new GameObject("LabHomeDashboardCanvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 160;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        LabSafetyUIFactory.ConfigureMobileCanvasScaler(scaler);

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
        AppSessionManager.SessionChanged += Refresh;
        AppSessionManager.SyncStateChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        TrainingProgressManager.ProgressChanged -= Refresh;
        AdmissionProgressManager.AdmissionProgressChanged -= Refresh;
        LocalizationManager.LanguageChanged -= Refresh;
        AppSessionManager.SessionChanged -= Refresh;
        AppSessionManager.SyncStateChanged -= Refresh;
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
        if (!AppSessionManager.CanRecordProgress())
        {
            AppSessionManager.RequireLogin(LocalizationManager.IsChinese
                ? "登录后才能参加正式准入考试。"
                : "Log in to take the formal admission exam.");
            return;
        }

        EnsureReferences();
        EnsureUIBuilt();
        if (generalAdmissionExamUI == null)
        {
            generalAdmissionExamUI = GeneralAdmissionExamUI.CreateDefault(panel.transform);
        }

        generalAdmissionExamUI.Show();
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
            AppSessionManager session = AppSessionManager.EnsureInstance();
            userText.text = session.GetDisplayIdentity();
            if (userLabel != null)
            {
                userLabel.text = session.IsAuthenticated
                    ? LocalizationManager.T("home.user")
                    : LocalizationManager.T("home.guestMode");
            }
        }

        float admissionPercent = admissionProgressManager != null ? admissionProgressManager.GetAdmissionCompletionPercent() : 0f;
        if (progressText != null)
        {
            AppSessionManager session = AppSessionManager.EnsureInstance();
            bool certificateAvailable = session.HasActiveCertificate;
            bool guest = !session.IsAuthenticated;
            bool waitingForSync = session.IsAuthenticated && admissionProgressManager.CertificateEligible && !certificateAvailable;
            progressText.text = certificateAvailable
                ? LocalizationManager.Choose("Admission complete\nView certificate  ›", "准入已完成\n查看证书  ›")
                : guest
                    ? LocalizationManager.Choose("Admission locked\nLog in to begin", "准入进度已锁定\n登录后开始")
                    : waitingForSync
                        ? LocalizationManager.Choose("Admission complete\nWaiting for server issuance", "准入条件已完成\n等待联网签发")
                : LocalizationManager.IsChinese
                    ? $"准入进度 {Mathf.RoundToInt(admissionPercent)}%\n通识考试 {admissionProgressManager.highestGeneralExamScore} 分\n证书 未解锁"
                    : $"Admission {Mathf.RoundToInt(admissionPercent)}%\nGeneral Exam {admissionProgressManager.highestGeneralExamScore}\nCertificate locked";
            progressText.alignment = certificateAvailable ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
            progressText.color = certificateAvailable ? Gold : TextDark;
        }

        if (progressFillImage != null && progressBarRoot != null && progressBarRoot.activeSelf)
        {
            progressFillRect = progressFillImage.GetComponent<RectTransform>();
            LabSafetyUIAnimator.AnimateFill(this, progressFillRect, Mathf.Clamp01(admissionPercent / 100f), 0.28f);
        }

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

        GameObject heroCard = LabSafetyUIFactory.PanelWithAlignedShadow(
            panel.transform,
            "BrandHeroCard",
            new Vector2(0.06f, 0.76f),
            new Vector2(0.94f, 0.94f),
            Navy,
            new Vector2(0f, -4f),
            0.10f,
            out RectTransform heroContainer);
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
            TMP_Text heroFallback = CreateText(heroFallbackPanel.transform, "HeroFallback", 28, new Vector2(0.10f, 0.18f), new Vector2(0.90f, 0.82f), TextAlignmentOptions.Center, new Color(0.86f, 0.92f, 1f, 1f));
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
            TMP_Text logoFallback = CreateText(logoBadge.transform, "LogoFallback", 26, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), TextAlignmentOptions.Center, Navy);
            logoFallback.text = "HKUST\n(GZ)";
        }

        TMP_Text title = LabSafetyUIFactory.Text(heroCard.transform, "Title", LabSafetyTextRole.Display, new Vector2(0.24f, 0.30f), new Vector2(0.96f, 0.82f), TextAlignmentOptions.Center, Color.white, true);
        title.fontStyle = FontStyles.Bold;
        title.enableWordWrapping = false;
        title.enableAutoSizing = true;
        title.fontSizeMin = 46f;
        title.fontSizeMax = 56f;
        LocalizedText.Bind(title, "app.title");

        Button languageButton = LabSafetyUIFactory.Button(heroCard.transform, "LanguageButton", "CN", LabSafetyTextRole.Secondary, new Vector2(0.82f, 0.07f), new Vector2(0.96f, 0.25f), CardWhite, TechBlue);
        languageButtonText = languageButton.GetComponentInChildren<TMP_Text>();
        languageButton.onClick.AddListener(() => LocalizationManager.EnsureInstance().ToggleLanguage());

        GameObject labCard = CreatePanel(panel.transform, "LabCard", new Vector2(0.06f, 0.63f), new Vector2(0.94f, 0.74f), CardWhite);
        AddSoftShadow(labCard);
        TMP_Text labLabel = LabSafetyUIFactory.Text(labCard.transform, "LabLabel", LabSafetyTextRole.Secondary, new Vector2(0.05f, 0.58f), new Vector2(0.44f, 0.88f), TextAlignmentOptions.Left, Gold);
        labLabel.fontStyle = FontStyles.Bold;
        LocalizedText.Bind(labLabel, "home.currentLab");
        labText = LabSafetyUIFactory.Text(labCard.transform, "LabName", LabSafetyTextRole.CardTitle, new Vector2(0.05f, 0.16f), new Vector2(0.66f, 0.58f), TextAlignmentOptions.Left, Navy, true);
        RectTransform labNameRect = labText.GetComponent<RectTransform>();
        labNameRect.anchorMax = new Vector2(0.95f, 0.58f);

        GameObject userCard = CreatePanel(panel.transform, "UserCard", new Vector2(0.06f, 0.45f), new Vector2(0.46f, 0.59f), CardWhite);
        AddSoftShadow(userCard);
        accountButton = userCard.AddComponent<Button>();
        accountButton.targetGraphic = userCard.GetComponent<Image>();
        accountButton.onClick.AddListener(() => AccountAccessUI.EnsureInstance().ShowAccount());
        LabSafetyUIAnimator.AddPressFeedback(accountButton);
        userLabel = LabSafetyUIFactory.Text(userCard.transform, "UserLabel", LabSafetyTextRole.Secondary, new Vector2(0.08f, 0.62f), new Vector2(0.92f, 0.90f), TextAlignmentOptions.Left, TechBlue);
        userLabel.fontStyle = FontStyles.Bold;
        userText = LabSafetyUIFactory.Text(userCard.transform, "UserText", LabSafetyTextRole.CardTitle, new Vector2(0.08f, 0.10f), new Vector2(0.92f, 0.64f), TextAlignmentOptions.Left, TextDark, true);
        userText.fontStyle = FontStyles.Bold;

        GameObject progressCard = CreatePanel(panel.transform, "ProgressCard", new Vector2(0.54f, 0.45f), new Vector2(0.94f, 0.59f), CardWhite);
        AddSoftShadow(progressCard);
        progressText = LabSafetyUIFactory.Text(progressCard.transform, "ProgressText", LabSafetyTextRole.CardTitle, new Vector2(0.07f, 0.08f), new Vector2(0.93f, 0.92f), TextAlignmentOptions.Left, TextDark, true);
        progressText.fontStyle = FontStyles.Bold;
        GameObject progressBack = CreatePanel(progressCard.transform, "ProgressBack", new Vector2(0.07f, 0.14f), new Vector2(0.93f, 0.28f), new Color(0.86f, 0.90f, 0.95f, 1f));
        progressBarRoot = progressBack;
        GameObject progressFill = CreatePanel(progressBack.transform, "ProgressFill", Vector2.zero, new Vector2(0.01f, 1f), TechBlue);
        progressFillImage = progressFill.GetComponent<Image>();
        progressFillRect = progressFill.GetComponent<RectTransform>();
        progressBack.SetActive(false);

        GameObject certificateHitArea = CreatePanel(progressCard.transform, "CertificateHitArea", Vector2.zero, Vector2.one, Color.clear);
        Button certificateButton = certificateHitArea.AddComponent<Button>();
        certificateButton.targetGraphic = null;
        certificateButton.interactable = false;

        Button arButton = CreateFeatureButton(panel.transform, "ARExperienceButton", LocalizationManager.T("home.enterARExperience"), new Vector2(0.06f, 0.27f), new Vector2(0.46f, 0.41f));
        LocalizedText.Bind(arButton.GetComponentInChildren<TMP_Text>(), "home.enterARExperience");
        arButton.onClick.AddListener(StartARExperience);

        Button examButton = CreateFeatureButton(panel.transform, "GeneralAdmissionExamButton", LocalizationManager.T("home.generalSafetyExam"), new Vector2(0.54f, 0.27f), new Vector2(0.94f, 0.41f));
        LocalizedText.Bind(examButton.GetComponentInChildren<TMP_Text>(), "home.generalSafetyExam");
        examButton.onClick.AddListener(OpenGeneralAdmissionExam);

        certificatePanelUI = gameObject.GetComponent<CertificatePanelUI>() ?? gameObject.AddComponent<CertificatePanelUI>();
        certificatePanelUI.Build(panel.transform);
        certificateButtonController = gameObject.GetComponent<CertificateButtonController>() ?? gameObject.AddComponent<CertificateButtonController>();
        certificateButtonController.Initialize(certificateButton, certificatePanelUI, progressManager, safetyContentManager, admissionProgressManager);
        adminExportService = gameObject.GetComponent<AdminTrainingExportService>() ?? gameObject.AddComponent<AdminTrainingExportService>();
        adminExportService.contentManager = safetyContentManager;
        adminExportService.progressManager = progressManager;
        adminExportService.admissionProgressManager = admissionProgressManager;

        Refresh();
        LabSafetyUIAnimator.SlideIn(this, heroContainer, new Vector2(0f, -48f), 0.30f);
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
        return LabSafetyUIFactory.Panel(parent, name, anchorMin, anchorMax, color);
    }

    private static Button CreateButton(Transform parent, string name, string label, int fontSize, Vector2 anchorMin, Vector2 anchorMax, Color backgroundColor, Color textColor)
    {
        return LabSafetyUIFactory.Button(parent, name, label, fontSize, anchorMin, anchorMax, backgroundColor, textColor);
    }

    private static Button CreateFeatureButton(Transform parent, string name, string label, Vector2 anchorMin, Vector2 anchorMax)
    {
        Button button = LabSafetyUIFactory.Button(parent, name, label, LabSafetyTextRole.FeatureTitle, anchorMin, anchorMax, CardWhite, TechBlue, true);
        AddSoftShadow(button.gameObject);

        TMP_Text title = button.GetComponentInChildren<TMP_Text>();
        if (title != null)
        {
            title.alignment = TextAlignmentOptions.Center;
            LabSafetyUIFactory.ApplyTypography(title, LabSafetyTextRole.PageTitle, true);
            RectTransform titleRect = title.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.08f, 0.20f);
            titleRect.anchorMax = new Vector2(0.94f, 0.82f);
            titleRect.offsetMin = Vector2.zero;
            titleRect.offsetMax = Vector2.zero;
        }

        GameObject goldRule = CreatePanel(button.transform, name + "GoldRule", new Vector2(0f, 0f), new Vector2(1f, 0.045f), Gold);
        goldRule.GetComponent<Image>().raycastTarget = false;
        return button;
    }

    private static void AddSoftShadow(GameObject target)
    {
        LabSafetyUIFactory.AddSoftShadow(target, new Vector2(0f, -8f), 0.12f);
    }

    private static TMP_Text CreateText(Transform parent, string name, int fontSize, Vector2 anchorMin, Vector2 anchorMax, TextAlignmentOptions alignment, Color color)
    {
        TMP_Text text = LabSafetyUIFactory.Text(parent, name, fontSize, anchorMin, anchorMax, alignment, color);
        text.fontStyle = FontStyles.Bold;
        return text;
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
