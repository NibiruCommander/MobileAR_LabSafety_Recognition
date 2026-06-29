using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class SafetyDetailPanelUI : MonoBehaviour
{
    public GameObject panel;
    public TMP_Text titleText;
    public TMP_Text subtitleText;
    public TMP_Text progressText;
    public Image progressFillImage;
    public Button closeButton;

    private static readonly Color Navy = new Color(0.015f, 0.055f, 0.13f, 0.98f);
    private static readonly Color DeepBlue = new Color(0.02f, 0.16f, 0.32f, 1f);
    private static readonly Color TechBlue = new Color(0.02f, 0.36f, 0.68f, 1f);
    private static readonly Color Gold = new Color(0.86f, 0.66f, 0.24f, 1f);
    private static readonly Color CardWhite = new Color(0.94f, 0.97f, 1f, 1f);
    private static readonly Color TextDark = new Color(0.04f, 0.08f, 0.13f, 1f);
    private static readonly Color Success = new Color(0.12f, 0.55f, 0.32f, 1f);
    private static readonly Color Error = new Color(0.72f, 0.18f, 0.18f, 1f);
    private static readonly Color Disabled = new Color(0.46f, 0.51f, 0.57f, 1f);
    private static Sprite roundedSprite;

    private readonly List<ModuleButtonBinding> moduleButtonBindings = new List<ModuleButtonBinding>();
    private readonly List<Button> quizOptionButtons = new List<Button>();
    private readonly List<TMP_Text> quizOptionTexts = new List<TMP_Text>();
    private readonly Dictionary<int, List<int>> quizOptionDisplayOrders = new Dictionary<int, List<int>>();

    private GameObject firstLevelPage;
    private GameObject secondLevelPage;
    private GameObject moduleContentRoot;
    private GameObject quizContentRoot;
    private GameObject quizRulesRoot;
    private GameObject quizQuestionsRoot;
    private GameObject quizCompleteRoot;
    private GameObject quizLeaveConfirmRoot;
    private GameObject secondLevelAiRoot;

    private TMP_Text secondTitleText;
    private TMP_Text moduleContentText;
    private TMP_Text moduleScrollHintText;
    private ScrollRect moduleScrollRect;
    private RectTransform moduleScrollContentRect;
    private Button moduleCompleteButton;
    private TMP_Text quizRulesText;
    private TMP_Text quizQuestionText;
    private TMP_Text quizFeedbackText;
    private TMP_Text quizCompleteText;
    private Button quizSubmitButton;
    private Button quizNextButton;

    private TMP_InputField firstAiInput;
    private TMP_Text firstAiResponseText;
    private TMP_InputField secondAiInput;
    private TMP_Text secondAiResponseText;

    private RecognitionManager recognitionManager;
    private SafetyContentManager safetyContentManager;
    private TrainingProgressManager progressManager;
    private AIChatService aiChatService;
    private SourceLibraryPanelUI sourceLibraryPanel;
    private EquipmentData currentEquipment;
    private ModuleType currentModuleType;
    private int currentQuizIndex;
    private int selectedQuizOptionIndex = -1;
    private bool currentQuizSubmitted;
    private bool quizStarted;
    private bool quizFinished;
    private bool quizAllCorrect;
    private bool pendingQuizExitClosesPanel;
    private bool moduleScrolledToBottom;
    private int submittedQuizCount;
    private Coroutine aiQuestionCoroutine;

    private void OnEnable()
    {
        LocalizationManager.LanguageChanged += RefreshLocalizedView;
    }

    private void OnDisable()
    {
        LocalizationManager.LanguageChanged -= RefreshLocalizedView;
    }

    public static SafetyDetailPanelUI CreateDefaultPanel()
    {
        EnsureEventSystem();

        GameObject canvasObject = new GameObject("SafetyDetailCanvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440f, 2560f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        SafetyDetailPanelUI detailPanel = canvasObject.AddComponent<SafetyDetailPanelUI>();
        detailPanel.BuildUI(canvasObject.transform);
        detailPanel.Hide();
        return detailPanel;
    }

    public void SetRecognitionManager(RecognitionManager manager)
    {
        recognitionManager = manager;
        safetyContentManager = manager == null ? safetyContentManager : manager.safetyContentManager;
    }

    public void Show(EquipmentData equipmentData)
    {
        EnsureUIBuilt();

        currentEquipment = equipmentData;
        progressManager = TrainingProgressManager.EnsureInstance();
        aiChatService = AIChatService.EnsureInstance();
        if (safetyContentManager == null)
        {
            safetyContentManager = FindObjectOfType<SafetyContentManager>();
        }

        if (panel != null)
        {
            panel.SetActive(true);
        }

        ShowFirstLevelPage();
    }

    public void Hide()
    {
        StopPendingAIQuestion();

        if (panel != null)
        {
            panel.SetActive(false);
        }

        recognitionManager?.OnDetailPanelClosed();
    }

    public bool IsVisible()
    {
        return panel != null && panel.activeSelf;
    }

    public void HideForModeChange()
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    private void RefreshLocalizedView()
    {
        if (currentEquipment == null || panel == null || !panel.activeSelf)
        {
            return;
        }

        if (firstLevelPage != null && firstLevelPage.activeSelf)
        {
            ShowFirstLevelPage();
            return;
        }

        if (quizContentRoot != null && quizContentRoot.activeSelf)
        {
            secondTitleText.text = LocalizationManager.T("module.quiz");
            if (quizRulesRoot.activeSelf)
            {
                ShowQuizRules();
            }
            else if (quizQuestionsRoot.activeSelf)
            {
                RefreshQuizDisplayPreservingState();
            }
            else if (quizCompleteRoot.activeSelf)
            {
                RefreshQuizCompleteText();
            }
            return;
        }

        secondTitleText.text = GetModuleTitle(currentModuleType);
        moduleContentText.text = GetScrollableModuleContent(currentModuleType);
        RefreshModuleCompleteButton();
    }

    private void BuildUI(Transform canvasTransform)
    {
        panel = CreatePanel(canvasTransform, "SafetyDetailPanel", new Vector2(0.10f, 0.10f), new Vector2(0.90f, 0.90f), Navy);

        firstLevelPage = CreatePage(panel.transform, "FirstLevelPage");
        secondLevelPage = CreatePage(panel.transform, "SecondLevelPage");

        BuildFirstLevelPage();
        BuildSecondLevelPage();

        sourceLibraryPanel = gameObject.GetComponent<SourceLibraryPanelUI>() ?? gameObject.AddComponent<SourceLibraryPanelUI>();
        sourceLibraryPanel.Build(panel.transform);
    }

    private void EnsureUIBuilt()
    {
        if (panel != null && firstLevelPage != null && secondLevelPage != null)
        {
            return;
        }

        if (GetComponent<Canvas>() == null)
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
        }

        if (GetComponent<CanvasScaler>() == null)
        {
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440f, 2560f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        if (GetComponent<GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<GraphicRaycaster>();
        }

        BuildUI(transform);
    }

    private void BuildFirstLevelPage()
    {
        titleText = CreateText(firstLevelPage.transform, "DeviceTitle", 46, new Vector2(0.06f, 0.88f), new Vector2(0.94f, 0.97f), TextAlignmentOptions.Left, Color.white);
        subtitleText = CreateText(firstLevelPage.transform, "DeviceSubtitle", 26, new Vector2(0.06f, 0.82f), new Vector2(0.94f, 0.88f), TextAlignmentOptions.Left, CardWhite);
        progressText = CreateText(firstLevelPage.transform, "ProgressText", 26, new Vector2(0.06f, 0.75f), new Vector2(0.94f, 0.80f), TextAlignmentOptions.Left, CardWhite);

        GameObject progressBack = CreatePanel(firstLevelPage.transform, "ProgressBarBack", new Vector2(0.06f, 0.71f), new Vector2(0.94f, 0.74f), DeepBlue);
        GameObject progressFill = CreatePanel(progressBack.transform, "ProgressBarFill", Vector2.zero, new Vector2(0.01f, 1f), Gold);
        progressFillImage = progressFill.GetComponent<Image>();

        CreateModuleButton(ModuleType.Overview, "module.overview", new Vector2(0.06f, 0.63f), new Vector2(0.46f, 0.70f), () => OpenModule(ModuleType.Overview));
        CreateModuleButton(ModuleType.Risk, "module.risk", new Vector2(0.54f, 0.63f), new Vector2(0.94f, 0.70f), () => OpenModule(ModuleType.Risk));
        CreateModuleButton(ModuleType.Operation, "module.operation", new Vector2(0.06f, 0.54f), new Vector2(0.46f, 0.61f), () => OpenModule(ModuleType.Operation));
        CreateModuleButton(ModuleType.SafetyRules, "module.safetyRules", new Vector2(0.54f, 0.54f), new Vector2(0.94f, 0.61f), () => OpenModule(ModuleType.SafetyRules));
        CreateModuleButton(ModuleType.Emergency, "module.emergency", new Vector2(0.06f, 0.45f), new Vector2(0.46f, 0.52f), () => OpenModule(ModuleType.Emergency));
        CreateModuleButton(ModuleType.Quiz, "module.quiz", new Vector2(0.54f, 0.45f), new Vector2(0.94f, 0.52f), () => OpenModule(ModuleType.Quiz));
        CreateModuleButton(ModuleType.Sources, "module.sources", new Vector2(0.06f, 0.36f), new Vector2(0.94f, 0.43f), () => OpenModule(ModuleType.Sources));

        BuildAIBar(firstLevelPage.transform, new Vector2(0.06f, 0.11f), new Vector2(0.94f, 0.33f), out firstAiInput, out firstAiResponseText);

        closeButton = CreateButton(firstLevelPage.transform, "CloseButton", "Back to Scan", 28, new Vector2(0.30f, 0.03f), new Vector2(0.70f, 0.09f), Gold, TextDark);
        LocalizedText.Bind(closeButton.GetComponentInChildren<TMP_Text>(), "training.scanBack");
        closeButton.onClick.AddListener(Hide);
    }

    private void BuildSecondLevelPage()
    {
        Button backButton = CreateButton(secondLevelPage.transform, "BackButton", "Back", 26, new Vector2(0.06f, 0.91f), new Vector2(0.24f, 0.97f), Gold, TextDark);
        LocalizedText.Bind(backButton.GetComponentInChildren<TMP_Text>(), "common.back");
        backButton.onClick.AddListener(HandleBackButton);

        Button secondCloseButton = CreateButton(secondLevelPage.transform, "SecondCloseButton", "Close", 26, new Vector2(0.76f, 0.91f), new Vector2(0.94f, 0.97f), Gold, TextDark);
        LocalizedText.Bind(secondCloseButton.GetComponentInChildren<TMP_Text>(), "common.close");
        secondCloseButton.onClick.AddListener(HandleSecondCloseButton);

        secondTitleText = CreateText(secondLevelPage.transform, "SecondTitle", 40, new Vector2(0.26f, 0.90f), new Vector2(0.74f, 0.98f), TextAlignmentOptions.Center, Color.white);

        moduleContentRoot = CreatePanel(secondLevelPage.transform, "ModuleContentCard", new Vector2(0.06f, 0.34f), new Vector2(0.94f, 0.86f), CardWhite);
        BuildModuleScrollContent();

        quizContentRoot = CreatePanel(secondLevelPage.transform, "QuizContentCard", new Vector2(0.06f, 0.13f), new Vector2(0.94f, 0.86f), CardWhite);
        BuildQuizContent();

        BuildAIBar(secondLevelPage.transform, new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.30f), out secondAiInput, out secondAiResponseText);
    }

    private void BuildModuleScrollContent()
    {
        GameObject viewport = new GameObject("ModuleViewport");
        viewport.transform.SetParent(moduleContentRoot.transform, false);

        Image viewportImage = viewport.AddComponent<Image>();
        viewportImage.color = new Color(1f, 1f, 1f, 0.01f);
        Mask mask = viewport.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        RectTransform viewportRect = viewport.GetComponent<RectTransform>();
        viewportRect.anchorMin = new Vector2(0.04f, 0.26f);
        viewportRect.anchorMax = new Vector2(0.96f, 0.94f);
        viewportRect.offsetMin = Vector2.zero;
        viewportRect.offsetMax = Vector2.zero;

        GameObject content = new GameObject("ModuleScrollContent");
        content.transform.SetParent(viewport.transform, false);
        moduleScrollContentRect = content.AddComponent<RectTransform>();
        moduleScrollContentRect.anchorMin = new Vector2(0f, 1f);
        moduleScrollContentRect.anchorMax = new Vector2(1f, 1f);
        moduleScrollContentRect.pivot = new Vector2(0.5f, 1f);
        moduleScrollContentRect.sizeDelta = new Vector2(0f, 1150f);
        moduleScrollContentRect.anchoredPosition = Vector2.zero;

        moduleContentText = CreateText(content.transform, "ModuleContentText", 30, new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.98f), TextAlignmentOptions.TopLeft, TextDark);

        moduleScrollHintText = CreateText(moduleContentRoot.transform, "ModuleScrollHint", 24, new Vector2(0.06f, 0.15f), new Vector2(0.94f, 0.23f), TextAlignmentOptions.Center, TextDark);
        moduleScrollHintText.text = "Scroll to the bottom to unlock completion.";

        moduleCompleteButton = CreateButton(moduleContentRoot.transform, "ModuleCompleteButton", "Complete This Item", 28, new Vector2(0.18f, 0.04f), new Vector2(0.82f, 0.13f), Disabled, Color.white);
        moduleCompleteButton.onClick.AddListener(CompleteCurrentModule);

        moduleScrollRect = moduleContentRoot.AddComponent<ScrollRect>();
        moduleScrollRect.viewport = viewportRect;
        moduleScrollRect.content = moduleScrollContentRect;
        moduleScrollRect.horizontal = false;
        moduleScrollRect.vertical = true;
        moduleScrollRect.movementType = ScrollRect.MovementType.Elastic;
        moduleScrollRect.scrollSensitivity = 35f;
        moduleScrollRect.onValueChanged.AddListener(HandleModuleScrollChanged);
    }

    private void BuildQuizContent()
    {
        quizRulesRoot = CreatePage(quizContentRoot.transform, "QuizRules");
        quizQuestionsRoot = CreatePage(quizContentRoot.transform, "QuizQuestions");
        quizCompleteRoot = CreatePage(quizContentRoot.transform, "QuizComplete");
        quizLeaveConfirmRoot = CreatePanel(quizContentRoot.transform, "QuizLeaveConfirm", new Vector2(0.08f, 0.28f), new Vector2(0.92f, 0.72f), Navy);

        quizRulesText = CreateText(quizRulesRoot.transform, "QuizRulesText", 30, new Vector2(0.07f, 0.36f), new Vector2(0.93f, 0.88f), TextAlignmentOptions.TopLeft, TextDark);
        Button startQuizButton = CreateButton(quizRulesRoot.transform, "StartQuizButton", "I Understand - Start Quiz", 28, new Vector2(0.16f, 0.18f), new Vector2(0.84f, 0.28f), TechBlue, Color.white);
        LocalizedText.Bind(startQuizButton.GetComponentInChildren<TMP_Text>(), "quiz.start");
        startQuizButton.onClick.AddListener(BeginQuiz);

        quizQuestionText = CreateText(quizQuestionsRoot.transform, "QuizQuestion", 30, new Vector2(0.06f, 0.76f), new Vector2(0.94f, 0.94f), TextAlignmentOptions.TopLeft, TextDark);

        for (int i = 0; i < 4; i++)
        {
            int optionIndex = i;
            Button optionButton = CreateButton(
                quizQuestionsRoot.transform,
                "QuizOption" + i,
                "Option",
                26,
                new Vector2(0.06f, 0.58f - i * 0.12f),
                new Vector2(0.94f, 0.68f - i * 0.12f),
                Color.white,
                TextDark
            );
            optionButton.onClick.AddListener(() => SelectQuizOption(optionIndex));
            quizOptionButtons.Add(optionButton);
            quizOptionTexts.Add(optionButton.GetComponentInChildren<TMP_Text>());
        }

        quizFeedbackText = CreateText(quizQuestionsRoot.transform, "QuizFeedback", 24, new Vector2(0.06f, 0.04f), new Vector2(0.58f, 0.25f), TextAlignmentOptions.TopLeft, TextDark);

        quizSubmitButton = CreateButton(quizQuestionsRoot.transform, "QuizSubmit", "Submit", 26, new Vector2(0.62f, 0.04f), new Vector2(0.94f, 0.11f), TechBlue, Color.white);
        LocalizedText.Bind(quizSubmitButton.GetComponentInChildren<TMP_Text>(), "quiz.submit");
        quizSubmitButton.onClick.AddListener(SubmitQuizAnswer);

        quizNextButton = CreateButton(quizQuestionsRoot.transform, "QuizNext", "Next Question", 26, new Vector2(0.62f, 0.04f), new Vector2(0.94f, 0.11f), Gold, TextDark);
        LocalizedText.Bind(quizNextButton.GetComponentInChildren<TMP_Text>(), "quiz.next");
        quizNextButton.onClick.AddListener(GoToNextQuizQuestion);

        quizCompleteText = CreateText(quizCompleteRoot.transform, "QuizCompleteText", 34, new Vector2(0.07f, 0.32f), new Vector2(0.93f, 0.78f), TextAlignmentOptions.Center, TextDark);
        Button retryQuizButton = CreateButton(quizCompleteRoot.transform, "RetryQuizButton", "Retry Quiz", 28, new Vector2(0.18f, 0.16f), new Vector2(0.46f, 0.26f), TechBlue, Color.white);
        LocalizedText.Bind(retryQuizButton.GetComponentInChildren<TMP_Text>(), "quiz.retry");
        retryQuizButton.onClick.AddListener(BeginQuiz);
        Button doneQuizButton = CreateButton(quizCompleteRoot.transform, "DoneQuizButton", "Back to Modules", 28, new Vector2(0.54f, 0.16f), new Vector2(0.86f, 0.26f), Gold, TextDark);
        LocalizedText.Bind(doneQuizButton.GetComponentInChildren<TMP_Text>(), "quiz.backModules");
        doneQuizButton.onClick.AddListener(ShowFirstLevelPage);

        TMP_Text confirmText = CreateText(quizLeaveConfirmRoot.transform, "QuizLeaveConfirmText", 28, new Vector2(0.08f, 0.38f), new Vector2(0.92f, 0.84f), TextAlignmentOptions.Center, Color.white);
        confirmText.text = LocalizationManager.Choose("Quiz is not complete.\nIf you leave now, quiz progress will not be saved and next time will restart from question 1.", "考核尚未完成。\n现在离开将不保存本次进度，下次会从第 1 题重新开始。");
        Button leaveButton = CreateButton(quizLeaveConfirmRoot.transform, "LeaveQuizButton", "Leave", 26, new Vector2(0.12f, 0.12f), new Vector2(0.42f, 0.28f), Error, Color.white);
        LocalizedText.Bind(leaveButton.GetComponentInChildren<TMP_Text>(), "quiz.leave");
        leaveButton.onClick.AddListener(ConfirmLeaveQuiz);
        Button continueButton = CreateButton(quizLeaveConfirmRoot.transform, "ContinueQuizButton", "Continue", 26, new Vector2(0.58f, 0.12f), new Vector2(0.88f, 0.28f), Gold, TextDark);
        LocalizedText.Bind(continueButton.GetComponentInChildren<TMP_Text>(), "quiz.continue");
        continueButton.onClick.AddListener(() => quizLeaveConfirmRoot.SetActive(false));
    }

    private void BuildAIBar(
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        out TMP_InputField inputField,
        out TMP_Text responseText)
    {
        GameObject aiRoot = CreatePanel(parent, "AIQA", anchorMin, anchorMax, DeepBlue);

        CreateChip(aiRoot.transform, "MainRiskChip", "ai.mainRisk", new Vector2(0.03f, 0.72f), new Vector2(0.34f, 0.94f), "What is the main risk?", "主要风险是什么？");
        CreateChip(aiRoot.transform, "EmergencyChip", "ai.emergency", new Vector2(0.36f, 0.72f), new Vector2(0.67f, 0.94f), "What should I do in an emergency?", "发生紧急情况时应该怎么做？");
        CreateChip(aiRoot.transform, "SafeUseChip", "ai.safeUse", new Vector2(0.69f, 0.72f), new Vector2(0.97f, 0.94f), "How do I use this safely?", "如何安全使用这个设备？");

        responseText = CreateText(aiRoot.transform, "AIResponse", 21, new Vector2(0.04f, 0.44f), new Vector2(0.96f, 0.68f), TextAlignmentOptions.TopLeft, CardWhite);
        LocalizedText.Bind(responseText, "ai.ask");

        inputField = CreateInputField(aiRoot.transform, "AIInput", "Ask a safety question...", new Vector2(0.04f, 0.10f), new Vector2(0.76f, 0.38f));
        TMP_InputField capturedInput = inputField;
        TMP_Text capturedResponse = responseText;

        Button sendButton = CreateButton(aiRoot.transform, "AISend", "Send", 23, new Vector2(0.79f, 0.10f), new Vector2(0.96f, 0.38f), Gold, TextDark);
        LocalizedText.Bind(sendButton.GetComponentInChildren<TMP_Text>(), "ai.send");
        sendButton.onClick.AddListener(() => SendAIQuestion(capturedInput, capturedResponse));

        if (parent == secondLevelPage.transform)
        {
            secondLevelAiRoot = aiRoot;
        }
    }

    private void CreateChip(Transform parent, string name, string localizationKey, Vector2 anchorMin, Vector2 anchorMax, string englishQuestion, string chineseQuestion)
    {
        Button chip = CreateButton(parent, name, LocalizationManager.T(localizationKey), 17, anchorMin, anchorMax, Gold, TextDark);
        LocalizedText.Bind(chip.GetComponentInChildren<TMP_Text>(), localizationKey);
        chip.onClick.AddListener(() =>
        {
            TMP_InputField input = secondLevelPage.activeSelf ? secondAiInput : firstAiInput;
            TMP_Text response = secondLevelPage.activeSelf ? secondAiResponseText : firstAiResponseText;
            input.text = LocalizationManager.Choose(englishQuestion, chineseQuestion);
            SendAIQuestion(input, response);
        });
    }

    private void CreateModuleButton(ModuleType moduleType, string localizationKey, Vector2 anchorMin, Vector2 anchorMax, UnityEngine.Events.UnityAction action)
    {
        string label = LocalizationManager.T(localizationKey);
        Button button = CreateButton(firstLevelPage.transform, moduleType + "Button", label, 28, anchorMin, anchorMax, TechBlue, Color.white);
        button.onClick.AddListener(action);
        moduleButtonBindings.Add(new ModuleButtonBinding
        {
            moduleType = moduleType,
            localizationKey = localizationKey,
            button = button,
            text = button.GetComponentInChildren<TMP_Text>()
        });
    }

    private void ShowFirstLevelPage()
    {
        firstLevelPage.SetActive(true);
        secondLevelPage.SetActive(false);

        if (currentEquipment == null)
        {
            return;
        }

        titleText.text = currentEquipment.LocalizedDisplayName;
        subtitleText.text = LocalizationManager.IsChinese
            ? $"风险等级：{currentEquipment.LocalizedRiskLevel}  |  点击模块继续培训。"
            : $"Risk Level: {currentEquipment.LocalizedRiskLevel}  |  Tap a module to continue training.";
        UpdateProgressUI();
        RefreshModuleButtons();
    }

    private void OpenModule(ModuleType moduleType)
    {
        if (currentEquipment == null)
        {
            return;
        }

        if (moduleType == ModuleType.Sources)
        {
            sourceLibraryPanel?.Show(currentEquipment);
            return;
        }

        firstLevelPage.SetActive(false);
        secondLevelPage.SetActive(true);
        moduleContentRoot.SetActive(moduleType != ModuleType.Quiz);
        quizContentRoot.SetActive(moduleType == ModuleType.Quiz);
        secondLevelAiRoot.SetActive(moduleType != ModuleType.Quiz);

        if (moduleType == ModuleType.Quiz)
        {
            OpenQuizPage();
            return;
        }

        string title = GetModuleTitle(moduleType);
        currentModuleType = moduleType;
        secondTitleText.text = title;
        moduleContentText.text = GetScrollableModuleContent(moduleType);
        moduleScrolledToBottom = false;

        if (moduleScrollRect != null)
        {
            moduleScrollRect.verticalNormalizedPosition = 1f;
        }

        RefreshModuleCompleteButton();
    }

    private void OpenQuizPage()
    {
        secondTitleText.text = LocalizationManager.T("module.quiz");
        ResetQuizSession();
        ShowQuizRules();
    }

    private void ShowQuizRules()
    {
        quizRulesRoot.SetActive(true);
        quizQuestionsRoot.SetActive(false);
        quizCompleteRoot.SetActive(false);
        quizLeaveConfirmRoot.SetActive(false);

        int questionCount = GetQuizQuestionCount();
        quizRulesText.text = LocalizationManager.IsChinese
            ? $"考核规则\n\n- 本次考核共 {questionCount} 题。\n- 必须全部答对才算通过。\n- 只有完成并通过整个考核后才保存进度。\n- 完成前返回或关闭，本次进度不保存，下次从第 1 题开始。"
            : $"Quiz Rules\n\n- This quiz has {questionCount} questions.\n- You must answer all questions correctly to pass.\n- Quiz progress is saved only after the whole quiz is complete and passed.\n- If you go Back or Close before completion, this attempt will not be saved and next time starts from question 1.";
    }

    private void BeginQuiz()
    {
        ResetQuizSession();
        quizStarted = true;
        currentQuizIndex = 0;
        quizRulesRoot.SetActive(false);
        quizQuestionsRoot.SetActive(true);
        quizCompleteRoot.SetActive(false);
        quizLeaveConfirmRoot.SetActive(false);
        ShowQuizQuestion();
    }

    private void ResetQuizSession()
    {
        quizStarted = false;
        quizFinished = false;
        quizAllCorrect = true;
        submittedQuizCount = 0;
        currentQuizIndex = 0;
        selectedQuizOptionIndex = -1;
        currentQuizSubmitted = false;
        pendingQuizExitClosesPanel = false;
        quizOptionDisplayOrders.Clear();
    }

    private void ShowQuizQuestion()
    {
        selectedQuizOptionIndex = -1;
        currentQuizSubmitted = false;
        quizNextButton.gameObject.SetActive(false);
        quizSubmitButton.gameObject.SetActive(true);
        quizFeedbackText.text = string.Empty;

        QuizQuestion question = GetQuizQuestion(currentQuizIndex);
        if (question == null)
        {
            quizQuestionText.text = LocalizationManager.T("quiz.noQuiz");
            foreach (Button optionButton in quizOptionButtons)
            {
                optionButton.gameObject.SetActive(false);
            }
            quizSubmitButton.gameObject.SetActive(false);
            return;
        }

        RefreshQuizQuestionText();

        for (int i = 0; i < quizOptionButtons.Count; i++)
        {
            IReadOnlyList<string> displayOptions = question.DisplayOptions;
            List<int> displayOrder = GetQuizDisplayOrder(currentQuizIndex, question);
            bool hasOption = displayOptions != null && i < displayOrder.Count;
            quizOptionButtons[i].gameObject.SetActive(hasOption);
            quizOptionButtons[i].interactable = true;
            SetButtonColor(quizOptionButtons[i], Color.white);

            if (hasOption)
            {
                quizOptionTexts[i].text = displayOptions[displayOrder[i]];
            }
        }
    }

    private void RefreshQuizQuestionText()
    {
        QuizQuestion question = GetQuizQuestion(currentQuizIndex);
        if (question == null)
        {
            quizQuestionText.text = LocalizationManager.T("quiz.noQuiz");
            return;
        }

        quizQuestionText.text = LocalizationManager.IsChinese
            ? $"第 {currentQuizIndex + 1}/{GetQuizQuestionCount()} 题\n{question.DisplayQuestion}"
            : $"Question {currentQuizIndex + 1}/{GetQuizQuestionCount()}\n{question.DisplayQuestion}";
    }

    private void RefreshQuizDisplayPreservingState()
    {
        QuizQuestion question = GetQuizQuestion(currentQuizIndex);
        if (question == null)
        {
            RefreshQuizQuestionText();
            return;
        }

        RefreshQuizQuestionText();
        IReadOnlyList<string> options = question.DisplayOptions;
        List<int> displayOrder = GetQuizDisplayOrder(currentQuizIndex, question);
        int selectedOriginalIndex = GetOriginalQuizOptionIndex(selectedQuizOptionIndex);
        for (int i = 0; i < quizOptionButtons.Count; i++)
        {
            bool hasOption = options != null && i < displayOrder.Count;
            quizOptionButtons[i].gameObject.SetActive(hasOption);
            if (!hasOption)
            {
                continue;
            }

            int originalIndex = displayOrder[i];
            quizOptionTexts[i].text = options[originalIndex];
            if (!currentQuizSubmitted)
            {
                SetButtonColor(quizOptionButtons[i], i == selectedQuizOptionIndex ? Gold : Color.white);
                continue;
            }

            if (originalIndex == question.correctOptionIndex)
            {
                SetButtonColor(quizOptionButtons[i], Success);
                quizOptionTexts[i].text += LocalizationManager.IsChinese
                    ? i == selectedQuizOptionIndex ? "  （你的答案，正确）" : "  （正确答案）"
                    : i == selectedQuizOptionIndex ? "  (Your answer - Correct)" : "  (Correct answer)";
            }
            else if (i == selectedQuizOptionIndex)
            {
                SetButtonColor(quizOptionButtons[i], Error);
                quizOptionTexts[i].text += LocalizationManager.IsChinese ? "  （你的答案）" : "  (Your answer)";
            }
        }

        if (currentQuizSubmitted)
        {
            bool isCorrect = selectedOriginalIndex == question.correctOptionIndex;
            string correctAnswer = options != null && question.correctOptionIndex < options.Count ? options[question.correctOptionIndex] : "Unknown";
            string status = LocalizationManager.IsChinese
                ? isCorrect ? "回答正确。" : $"回答错误。正确答案：{correctAnswer}。"
                : isCorrect ? "Correct." : $"Incorrect. Correct answer: {correctAnswer}.";
            quizFeedbackText.text = LocalizationManager.IsChinese
                ? $"{status}\n解释：{question.DisplayExplanation}"
                : $"{status}\nExplanation: {question.DisplayExplanation}";
        }
    }

    private void RefreshQuizCompleteText()
    {
        bool passed = quizAllCorrect && submittedQuizCount >= GetQuizQuestionCount();
        quizCompleteText.text = LocalizationManager.IsChinese
            ? passed
                ? "考核完成\n\n已通过，全部回答正确。\n考核进度已保存。"
                : "考核完成\n\n未通过。必须全部答对才能将考核计为完成。\n请准备好后重新答题。"
            : passed
                ? "Quiz Complete\n\nPassed. All answers are correct.\nQuiz progress has been saved."
                : "Quiz Complete\n\nNot passed. You must answer all questions correctly to count Quiz as completed.\nPlease retry when ready.";
    }

    private void SelectQuizOption(int optionIndex)
    {
        if (currentQuizSubmitted)
        {
            return;
        }

        selectedQuizOptionIndex = optionIndex;
        for (int i = 0; i < quizOptionButtons.Count; i++)
        {
            SetButtonColor(quizOptionButtons[i], i == selectedQuizOptionIndex ? Gold : Color.white);
        }
    }

    private void SubmitQuizAnswer()
    {
        QuizQuestion question = GetQuizQuestion(currentQuizIndex);
        if (question == null)
        {
            return;
        }

        if (selectedQuizOptionIndex < 0)
        {
            quizFeedbackText.text = LocalizationManager.T("quiz.selectFirst");
            return;
        }

        currentQuizSubmitted = true;
        int selectedOriginalIndex = GetOriginalQuizOptionIndex(selectedQuizOptionIndex);
        bool isCorrect = selectedOriginalIndex == question.correctOptionIndex;
        List<int> displayOrder = GetQuizDisplayOrder(currentQuizIndex, question);

        for (int i = 0; i < quizOptionButtons.Count; i++)
        {
            quizOptionButtons[i].interactable = false;
            if (i >= displayOrder.Count)
            {
                continue;
            }

            int originalIndex = displayOrder[i];
            if (originalIndex == question.correctOptionIndex)
            {
                SetButtonColor(quizOptionButtons[i], Success);
                quizOptionTexts[i].text += LocalizationManager.IsChinese
                    ? i == selectedQuizOptionIndex ? "  （你的答案，正确）" : "  （正确答案）"
                    : i == selectedQuizOptionIndex ? "  (Your answer - Correct)" : "  (Correct answer)";
            }
            else if (i == selectedQuizOptionIndex)
            {
                SetButtonColor(quizOptionButtons[i], Error);
                quizOptionTexts[i].text += LocalizationManager.IsChinese ? "  （你的答案）" : "  (Your answer)";
            }
        }

        IReadOnlyList<string> localizedOptions = question.DisplayOptions;
        string correctAnswer = localizedOptions != null && question.correctOptionIndex < localizedOptions.Count
            ? localizedOptions[question.correctOptionIndex]
            : "Unknown";

        string status = LocalizationManager.IsChinese
            ? isCorrect ? "回答正确。" : $"回答错误。正确答案：{correctAnswer}。"
            : isCorrect ? "Correct." : $"Incorrect. Correct answer: {correctAnswer}.";
        quizFeedbackText.text = LocalizationManager.IsChinese
            ? $"{status}\n解释：{question.DisplayExplanation}"
            : $"{status}\nExplanation: {question.DisplayExplanation}";

        submittedQuizCount++;
        if (!isCorrect)
        {
            quizAllCorrect = false;
        }

        quizSubmitButton.gameObject.SetActive(false);
        if (currentQuizIndex >= GetQuizQuestionCount() - 1)
        {
            quizNextButton.gameObject.SetActive(false);
            ShowQuizComplete();
        }
        else
        {
            quizNextButton.gameObject.SetActive(true);
            quizNextButton.GetComponentInChildren<TMP_Text>().text = LocalizationManager.T("quiz.next");
        }
    }

    private void GoToNextQuizQuestion()
    {
        if (currentQuizIndex >= GetQuizQuestionCount() - 1)
        {
            ShowQuizComplete();
            return;
        }

        currentQuizIndex++;
        ShowQuizQuestion();
    }

    private void ShowQuizComplete()
    {
        quizFinished = true;
        quizQuestionsRoot.SetActive(false);
        quizCompleteRoot.SetActive(true);
        quizLeaveConfirmRoot.SetActive(false);

        bool passed = quizAllCorrect && submittedQuizCount >= GetQuizQuestionCount();
        if (passed)
        {
            progressManager.MarkQuizPassed(currentEquipment.Id);
            quizCompleteText.text = LocalizationManager.IsChinese
                ? "考核完成\n\n已通过，全部回答正确。\n考核进度已保存。"
                : "Quiz Complete\n\nPassed. All answers are correct.\nQuiz progress has been saved.";
        }
        else
        {
            quizCompleteText.text = LocalizationManager.IsChinese
                ? "考核完成\n\n未通过。必须全部答对才能将考核计为完成。\n请准备好后重新答题。"
                : "Quiz Complete\n\nNot passed. You must answer all questions correctly to count Quiz as completed.\nPlease retry when ready.";
        }

        UpdateProgressUI();
    }

    private void HandleBackButton()
    {
        if (ShouldConfirmQuizExit())
        {
            pendingQuizExitClosesPanel = false;
            quizLeaveConfirmRoot.SetActive(true);
            return;
        }

        ShowFirstLevelPage();
    }

    private void HandleSecondCloseButton()
    {
        if (ShouldConfirmQuizExit())
        {
            pendingQuizExitClosesPanel = true;
            quizLeaveConfirmRoot.SetActive(true);
            return;
        }

        Hide();
    }

    private void ConfirmLeaveQuiz()
    {
        ResetQuizSession();
        quizLeaveConfirmRoot.SetActive(false);

        if (pendingQuizExitClosesPanel)
        {
            Hide();
        }
        else
        {
            ShowFirstLevelPage();
        }
    }

    private bool ShouldConfirmQuizExit()
    {
        return secondLevelPage.activeSelf &&
               quizContentRoot.activeSelf &&
               quizStarted &&
               !quizFinished;
    }

    private void SendAIQuestion(TMP_InputField inputField, TMP_Text responseText)
    {
        if (inputField == null || responseText == null)
        {
            return;
        }

        string question = inputField.text;
        IReadOnlyList<EquipmentData> availableEquipments = safetyContentManager == null
            ? null
            : safetyContentManager.equipments;

        StopPendingAIQuestion();
        responseText.text = LocalizationManager.IsChinese ? "AI 导师正在生成回答..." : "AI tutor is preparing an answer...";
        aiQuestionCoroutine = StartCoroutine(aiChatService.AskAsync(
            currentEquipment,
            question,
            availableEquipments,
            response =>
            {
                aiQuestionCoroutine = null;
                responseText.text = response == null || string.IsNullOrWhiteSpace(response.answer)
                    ? (LocalizationManager.IsChinese ? "AI 服务没有返回可显示的回答。" : "AI service returned no displayable answer.")
                    : response.answer;
            }));
    }

    private void StopPendingAIQuestion()
    {
        if (aiQuestionCoroutine == null)
        {
            return;
        }

        StopCoroutine(aiQuestionCoroutine);
        aiQuestionCoroutine = null;
    }

    private string GetMaterialsContent()
    {
        string sourceDocuments = currentEquipment.sourceDocuments == null || currentEquipment.sourceDocuments.Count == 0
            ? (LocalizationManager.IsChinese ? "暂无已登记源文件。" : "No source documents registered yet.")
            : string.Join("\n", currentEquipment.sourceDocuments.Select(source => "- " + source));

        return LocalizationManager.IsChinese
            ? $"原始资料：\n{sourceDocuments}"
            : $"Source Documents:\n{sourceDocuments}";
    }

    private QuizQuestion GetQuizQuestion(int questionIndex)
    {
        if (currentEquipment == null || currentEquipment.quizQuestions == null || questionIndex < 0 || questionIndex >= currentEquipment.quizQuestions.Count)
        {
            return null;
        }

        return currentEquipment.quizQuestions[questionIndex];
    }

    private int GetQuizQuestionCount()
    {
        if (currentEquipment == null || currentEquipment.quizQuestions == null)
        {
            return 0;
        }

        return currentEquipment.quizQuestions.Count;
    }

    private List<int> GetQuizDisplayOrder(int questionIndex, QuizQuestion question)
    {
        if (quizOptionDisplayOrders.TryGetValue(questionIndex, out List<int> existingOrder))
        {
            return existingOrder;
        }

        int optionCount = question.DisplayOptions == null ? 0 : question.DisplayOptions.Count;
        List<int> order = Enumerable.Range(0, optionCount).ToList();
        for (int i = 0; i < order.Count; i++)
        {
            int swapIndex = Random.Range(i, order.Count);
            int temp = order[i];
            order[i] = order[swapIndex];
            order[swapIndex] = temp;
        }

        quizOptionDisplayOrders[questionIndex] = order;
        return order;
    }

    private int GetOriginalQuizOptionIndex(int displayIndex)
    {
        QuizQuestion question = GetQuizQuestion(currentQuizIndex);
        if (question == null || displayIndex < 0)
        {
            return -1;
        }

        List<int> order = GetQuizDisplayOrder(currentQuizIndex, question);
        return displayIndex < order.Count ? order[displayIndex] : -1;
    }

    private string GetModuleTitle(ModuleType moduleType)
    {
        switch (moduleType)
        {
            case ModuleType.Overview: return LocalizationManager.T("module.overview");
            case ModuleType.Risk: return LocalizationManager.T("module.risk");
            case ModuleType.Operation: return LocalizationManager.T("module.operation");
            case ModuleType.SafetyRules: return LocalizationManager.T("module.safetyRules");
            case ModuleType.Emergency: return LocalizationManager.T("module.emergency");
            case ModuleType.Sources: return LocalizationManager.T("module.sources");
            case ModuleType.Quiz: return LocalizationManager.T("module.quiz");
            default: return moduleType.ToString();
        }
    }

    private string GetProgressItemId(ModuleType moduleType)
    {
        switch (moduleType)
        {
            case ModuleType.Overview:
                return TrainingProgressManager.OverviewItem;
            case ModuleType.Risk:
                return TrainingProgressManager.RiskItem;
            case ModuleType.Operation:
                return TrainingProgressManager.OperationItem;
            case ModuleType.SafetyRules:
                return TrainingProgressManager.SafetyRulesItem;
            case ModuleType.Emergency:
                return TrainingProgressManager.EmergencyItem;
            case ModuleType.Quiz:
                return TrainingProgressManager.QuizItem;
            default:
                return TrainingProgressManager.OverviewItem;
        }
    }

    private string GetModuleContent(ModuleType moduleType)
    {
        switch (moduleType)
        {
            case ModuleType.Overview:
                return GetStructuredModuleContent("overview", LocalizationManager.IsChinese
                    ? $"设备：{currentEquipment.LocalizedDisplayName}\n风险等级：{currentEquipment.LocalizedRiskLevel}\n\n学习目标：\n{currentEquipment.LocalizedTrainingTip}"
                    : $"Equipment: {currentEquipment.LocalizedDisplayName}\nRisk Level: {currentEquipment.LocalizedRiskLevel}\n\nLearning Goal:\n{currentEquipment.LocalizedTrainingTip}");
            case ModuleType.Risk:
                return GetStructuredModuleContent("risks", currentEquipment.LocalizedRiskDescription);
            case ModuleType.Operation:
                return GetStructuredModuleContent("workflow", currentEquipment.LocalizedOperationGuide);
            case ModuleType.SafetyRules:
                return GetStructuredModuleContent("safety_rules", currentEquipment.LocalizedPrecautions);
            case ModuleType.Emergency:
                return GetStructuredModuleContent("emergency", currentEquipment.LocalizedEmergencyResponse);
            default:
                return string.Empty;
        }
    }

    private string GetStructuredModuleContent(string moduleId, string fallbackContent)
    {
        LearningModuleContent module = currentEquipment.learningModules == null
            ? null
            : currentEquipment.learningModules.FirstOrDefault(item => item != null && item.moduleId == moduleId);
        if (module == null)
        {
            return fallbackContent;
        }

        List<string> lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(module.DisplaySummary))
        {
            lines.Add(module.DisplaySummary);
            lines.Add(string.Empty);
        }

        if (module.points != null)
        {
            foreach (LearningPoint point in module.points)
            {
                if (point == null)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(point.DisplayTitle))
                {
                    lines.Add("■ " + point.DisplayTitle);
                }

                if (!string.IsNullOrWhiteSpace(point.DisplayBody))
                {
                    lines.Add(point.DisplayBody);
                }

                lines.Add(string.Empty);
            }
        }

        return lines.Count == 0 ? fallbackContent : string.Join("\n", lines).Trim();
    }

    private string GetScrollableModuleContent(ModuleType moduleType)
    {
        string baseContent = GetModuleContent(moduleType);
        return LocalizationManager.IsChinese
            ? baseContent + "\n\n学习确认：\n- 已阅读本模块的核心知识点。\n- 能说明本设备的关键风险和正确处置方式。\n- 滑动到内容底部后点击完成保存本项进度。"
            : baseContent + "\n\nLearning checkpoint:\n- Review the key points in this module.\n- Confirm that you can explain the risk and the correct response.\n- Scroll to the bottom, then tap Complete to save this item.";
    }

    private void HandleModuleScrollChanged(Vector2 normalizedPosition)
    {
        if (currentEquipment == null || moduleContentRoot == null || !moduleContentRoot.activeInHierarchy)
        {
            return;
        }

        if (!moduleScrolledToBottom && normalizedPosition.y <= 0.02f)
        {
            moduleScrolledToBottom = true;
            RefreshModuleCompleteButton();
        }
    }

    private void CompleteCurrentModule()
    {
        if (currentEquipment == null || progressManager == null)
        {
            return;
        }

        bool completed = progressManager.IsLearningItemCompleted(currentEquipment.Id, GetProgressItemId(currentModuleType));
        if (!completed && !moduleScrolledToBottom)
        {
            RefreshModuleCompleteButton();
            return;
        }

        string itemId = GetProgressItemId(currentModuleType);
        progressManager.MarkLearningItemCompleted(currentEquipment.Id, itemId);
        RefreshModuleCompleteButton();
        UpdateProgressUI();
        ShowFirstLevelPage();
    }

    private void RefreshModuleCompleteButton()
    {
        if (moduleCompleteButton == null || currentEquipment == null || progressManager == null)
        {
            return;
        }

        bool completed = progressManager.IsLearningItemCompleted(currentEquipment.Id, GetProgressItemId(currentModuleType));
        TMP_Text buttonText = moduleCompleteButton.GetComponentInChildren<TMP_Text>();
        if (buttonText != null)
        {
            buttonText.text = completed ? LocalizationManager.T("common.completed") : moduleScrolledToBottom ? LocalizationManager.T("module.complete") : LocalizationManager.T("module.scrollFirst");
            buttonText.color = completed || moduleScrolledToBottom ? TextDark : Color.white;
        }

        moduleCompleteButton.interactable = !completed && moduleScrolledToBottom;
        SetButtonColor(moduleCompleteButton, completed ? Success : moduleScrolledToBottom ? Gold : Disabled);

        if (moduleScrollHintText != null)
        {
            moduleScrollHintText.text = LocalizationManager.IsChinese
                ? completed ? "本学习项已完成。" : moduleScrolledToBottom ? "已到达底部，点击完成以保存。" : "滑动到内容底部后可完成本项。"
                : completed ? "This learning item has been completed." : moduleScrolledToBottom ? "You reached the bottom. Tap Complete to save this learning item." : "Scroll to the bottom to unlock completion.";
            moduleScrollHintText.color = completed ? Success : moduleScrolledToBottom ? TextDark : Disabled;
        }
    }

    private void UpdateProgressUI()
    {
        if (currentEquipment == null || progressManager == null)
        {
            return;
        }

        float progress = progressManager.GetEquipmentProgressPercent(currentEquipment) / 100f;
        int completedCount = progressManager.GetCompletedRequiredItemCount(currentEquipment);
        int requiredCount = progressManager.GetRequiredLearningItems(currentEquipment).Count;
        progressText.text = LocalizationManager.IsChinese
            ? $"培训进度：{Mathf.RoundToInt(progress * 100f)}%  ({completedCount}/{requiredCount})"
            : $"Training Progress: {Mathf.RoundToInt(progress * 100f)}%  ({completedCount}/{requiredCount})";

        if (progressFillImage != null)
        {
            RectTransform fillRect = progressFillImage.GetComponent<RectTransform>();
            fillRect.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
            fillRect.offsetMax = Vector2.zero;
        }

        RefreshModuleButtons();
    }

    private void RefreshModuleButtons()
    {
        if (currentEquipment == null || progressManager == null)
        {
            return;
        }

        foreach (ModuleButtonBinding binding in moduleButtonBindings)
        {
            string itemId = GetProgressItemId(binding.moduleType);
            bool isRequired = progressManager.IsProgressRequiredItem(itemId);
            bool completed = isRequired && progressManager.IsLearningItemCompleted(currentEquipment.Id, itemId);
            SetButtonColor(binding.button, completed ? Success : binding.moduleType == ModuleType.Sources ? Gold : TechBlue);
            if (binding.text != null)
            {
                string label = LocalizationManager.T(binding.localizationKey);
                binding.text.text = completed ? label + (LocalizationManager.IsChinese ? " [已完成]" : " [DONE]") : label;
                binding.text.color = binding.moduleType == ModuleType.Sources ? TextDark : Color.white;
            }
        }
    }

    private static GameObject CreatePage(Transform parent, string name)
    {
        GameObject page = new GameObject(name);
        page.transform.SetParent(parent, false);

        RectTransform rect = page.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        return page;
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

        TMP_Text text = CreateText(buttonObject.transform, name + "Text", fontSize, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, textColor);
        text.text = label;
        text.raycastTarget = false;

        RectTransform textRect = text.GetComponent<RectTransform>();
        textRect.offsetMin = new Vector2(8f, 4f);
        textRect.offsetMax = new Vector2(-8f, -4f);

        return button;
    }

    private static TMP_InputField CreateInputField(Transform parent, string name, string placeholder, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject inputObject = CreatePanel(parent, name, anchorMin, anchorMax, Color.white);
        TMP_InputField inputField = inputObject.AddComponent<TMP_InputField>();

        TMP_Text text = CreateText(inputObject.transform, name + "Text", 22, Vector2.zero, Vector2.one, TextAlignmentOptions.Left, TextDark);
        TMP_Text placeholderText = CreateText(inputObject.transform, name + "Placeholder", 22, Vector2.zero, Vector2.one, TextAlignmentOptions.Left, new Color(0.45f, 0.48f, 0.52f, 1f));
        placeholderText.text = placeholder;
        placeholderText.fontStyle = FontStyles.Italic;

        RectTransform textRect = text.GetComponent<RectTransform>();
        textRect.offsetMin = new Vector2(18f, 4f);
        textRect.offsetMax = new Vector2(-18f, -4f);

        RectTransform placeholderRect = placeholderText.GetComponent<RectTransform>();
        placeholderRect.offsetMin = new Vector2(18f, 4f);
        placeholderRect.offsetMax = new Vector2(-18f, -4f);

        inputField.textComponent = text;
        inputField.placeholder = placeholderText;
        return inputField;
    }

    private static TMP_Text CreateText(Transform parent, string name, int fontSize, Vector2 anchorMin, Vector2 anchorMax, TextAlignmentOptions alignment, Color color)
    {
        GameObject textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);

        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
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

    private static void SetButtonColor(Button button, Color color)
    {
        Image image = button.targetGraphic as Image;
        if (image != null)
        {
            image.color = color;
        }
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

    private enum ModuleType
    {
        Overview,
        Risk,
        Operation,
        SafetyRules,
        Emergency,
        Sources,
        Quiz
    }

    private class ModuleButtonBinding
    {
        public ModuleType moduleType;
        public string localizationKey;
        public Button button;
        public TMP_Text text;
    }
}
