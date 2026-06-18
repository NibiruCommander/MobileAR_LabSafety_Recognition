using System.Collections.Generic;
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
    public Button homeButton;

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
    private TrainingProgressManager progressManager;
    private AIChatService aiChatService;
    private EquipmentData currentEquipment;
    private ModuleType currentModuleType;
    private int currentQuizIndex;
    private int selectedQuizOptionIndex = -1;
    private bool currentQuizSubmitted;
    private bool quizStarted;
    private bool quizFinished;
    private bool quizAllCorrect;
    private bool pendingQuizExitClosesPanel;
    private bool pendingQuizExitReturnsHome;
    private bool moduleScrolledToBottom;
    private int submittedQuizCount;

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
    }

    public void Show(EquipmentData equipmentData)
    {
        EnsureUIBuilt();

        currentEquipment = equipmentData;
        progressManager = TrainingProgressManager.EnsureInstance();
        aiChatService = AIChatService.EnsureInstance();

        if (panel != null)
        {
            panel.SetActive(true);
        }

        ShowFirstLevelPage();
    }

    public void Hide()
    {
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

    private void BuildUI(Transform canvasTransform)
    {
        panel = CreatePanel(canvasTransform, "SafetyDetailPanel", new Vector2(0.10f, 0.10f), new Vector2(0.90f, 0.90f), Navy);

        firstLevelPage = CreatePage(panel.transform, "FirstLevelPage");
        secondLevelPage = CreatePage(panel.transform, "SecondLevelPage");

        BuildFirstLevelPage();
        BuildSecondLevelPage();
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
        titleText = CreateText(firstLevelPage.transform, "DeviceTitle", 46, new Vector2(0.06f, 0.88f), new Vector2(0.70f, 0.97f), TextAlignmentOptions.Left, Color.white);
        homeButton = CreateButton(firstLevelPage.transform, "HomeButton", "Home", 26, new Vector2(0.76f, 0.91f), new Vector2(0.94f, 0.97f), Gold, TextDark);
        homeButton.onClick.AddListener(HandleHomeButton);
        subtitleText = CreateText(firstLevelPage.transform, "DeviceSubtitle", 26, new Vector2(0.06f, 0.82f), new Vector2(0.94f, 0.88f), TextAlignmentOptions.Left, CardWhite);
        progressText = CreateText(firstLevelPage.transform, "ProgressText", 26, new Vector2(0.06f, 0.75f), new Vector2(0.94f, 0.80f), TextAlignmentOptions.Left, CardWhite);

        GameObject progressBack = CreatePanel(firstLevelPage.transform, "ProgressBarBack", new Vector2(0.06f, 0.71f), new Vector2(0.94f, 0.74f), DeepBlue);
        GameObject progressFill = CreatePanel(progressBack.transform, "ProgressBarFill", Vector2.zero, new Vector2(0.01f, 1f), Gold);
        progressFillImage = progressFill.GetComponent<Image>();

        CreateModuleButton(ModuleType.Overview, "Overview", new Vector2(0.06f, 0.60f), new Vector2(0.46f, 0.68f), () => OpenModule(ModuleType.Overview));
        CreateModuleButton(ModuleType.Risk, "Risk", new Vector2(0.54f, 0.60f), new Vector2(0.94f, 0.68f), () => OpenModule(ModuleType.Risk));
        CreateModuleButton(ModuleType.Operation, "Operation", new Vector2(0.06f, 0.50f), new Vector2(0.46f, 0.58f), () => OpenModule(ModuleType.Operation));
        CreateModuleButton(ModuleType.Emergency, "Emergency", new Vector2(0.54f, 0.50f), new Vector2(0.94f, 0.58f), () => OpenModule(ModuleType.Emergency));
        CreateModuleButton(ModuleType.Quiz, "Quiz", new Vector2(0.06f, 0.40f), new Vector2(0.94f, 0.48f), () => OpenModule(ModuleType.Quiz));

        BuildAIBar(firstLevelPage.transform, new Vector2(0.06f, 0.12f), new Vector2(0.94f, 0.36f), out firstAiInput, out firstAiResponseText);

        closeButton = CreateButton(firstLevelPage.transform, "CloseButton", "Back to Scan", 28, new Vector2(0.30f, 0.03f), new Vector2(0.70f, 0.09f), Gold, TextDark);
        closeButton.onClick.AddListener(Hide);
    }

    private void BuildSecondLevelPage()
    {
        Button backButton = CreateButton(secondLevelPage.transform, "BackButton", "Back", 26, new Vector2(0.06f, 0.91f), new Vector2(0.24f, 0.97f), Gold, TextDark);
        backButton.onClick.AddListener(HandleBackButton);

        Button secondCloseButton = CreateButton(secondLevelPage.transform, "SecondHomeButton", "Home", 26, new Vector2(0.76f, 0.91f), new Vector2(0.94f, 0.97f), Gold, TextDark);
        secondCloseButton.onClick.AddListener(HandleHomeButton);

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
        quizSubmitButton.onClick.AddListener(SubmitQuizAnswer);

        quizNextButton = CreateButton(quizQuestionsRoot.transform, "QuizNext", "Next Question", 26, new Vector2(0.62f, 0.04f), new Vector2(0.94f, 0.11f), Gold, TextDark);
        quizNextButton.onClick.AddListener(GoToNextQuizQuestion);

        quizCompleteText = CreateText(quizCompleteRoot.transform, "QuizCompleteText", 34, new Vector2(0.07f, 0.32f), new Vector2(0.93f, 0.78f), TextAlignmentOptions.Center, TextDark);
        Button retryQuizButton = CreateButton(quizCompleteRoot.transform, "RetryQuizButton", "Retry Quiz", 28, new Vector2(0.18f, 0.16f), new Vector2(0.46f, 0.26f), TechBlue, Color.white);
        retryQuizButton.onClick.AddListener(BeginQuiz);
        Button doneQuizButton = CreateButton(quizCompleteRoot.transform, "DoneQuizButton", "Back to Modules", 28, new Vector2(0.54f, 0.16f), new Vector2(0.86f, 0.26f), Gold, TextDark);
        doneQuizButton.onClick.AddListener(ShowFirstLevelPage);

        TMP_Text confirmText = CreateText(quizLeaveConfirmRoot.transform, "QuizLeaveConfirmText", 28, new Vector2(0.08f, 0.38f), new Vector2(0.92f, 0.84f), TextAlignmentOptions.Center, Color.white);
        confirmText.text = "Quiz is not complete.\nIf you leave now, quiz progress will not be saved and next time will restart from question 1.";
        Button leaveButton = CreateButton(quizLeaveConfirmRoot.transform, "LeaveQuizButton", "Leave", 26, new Vector2(0.12f, 0.12f), new Vector2(0.42f, 0.28f), Error, Color.white);
        leaveButton.onClick.AddListener(ConfirmLeaveQuiz);
        Button continueButton = CreateButton(quizLeaveConfirmRoot.transform, "ContinueQuizButton", "Continue", 26, new Vector2(0.58f, 0.12f), new Vector2(0.88f, 0.28f), Gold, TextDark);
        continueButton.onClick.AddListener(() => quizLeaveConfirmRoot.SetActive(false));
    }

    private void BuildAIBar(Transform parent, Vector2 anchorMin, Vector2 anchorMax, out TMP_InputField inputField, out TMP_Text responseText)
    {
        GameObject aiRoot = CreatePanel(parent, "AIQA", anchorMin, anchorMax, DeepBlue);

        CreateChip(aiRoot.transform, "What is the main risk?", new Vector2(0.03f, 0.72f), new Vector2(0.34f, 0.94f), "What is the main risk?");
        CreateChip(aiRoot.transform, "Emergency?", new Vector2(0.36f, 0.72f), new Vector2(0.67f, 0.94f), "What should I do in an emergency?");
        CreateChip(aiRoot.transform, "Use safely?", new Vector2(0.69f, 0.72f), new Vector2(0.97f, 0.94f), "How do I use this safely?");

        responseText = CreateText(aiRoot.transform, "AIResponse", 21, new Vector2(0.04f, 0.44f), new Vector2(0.96f, 0.68f), TextAlignmentOptions.TopLeft, CardWhite);
        responseText.text = "Ask the AI tutor about this equipment.";

        inputField = CreateInputField(aiRoot.transform, "AIInput", "Ask a safety question...", new Vector2(0.04f, 0.10f), new Vector2(0.76f, 0.38f));
        TMP_InputField capturedInput = inputField;
        TMP_Text capturedResponse = responseText;

        Button sendButton = CreateButton(aiRoot.transform, "AISend", "Send", 23, new Vector2(0.79f, 0.10f), new Vector2(0.96f, 0.38f), Gold, TextDark);
        sendButton.onClick.AddListener(() => SendAIQuestion(capturedInput, capturedResponse));

        if (parent == secondLevelPage.transform)
        {
            secondLevelAiRoot = aiRoot;
        }
    }

    private void CreateChip(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, string question)
    {
        Button chip = CreateButton(parent, name, question, 17, anchorMin, anchorMax, Gold, TextDark);
        chip.onClick.AddListener(() =>
        {
            TMP_InputField input = secondLevelPage.activeSelf ? secondAiInput : firstAiInput;
            TMP_Text response = secondLevelPage.activeSelf ? secondAiResponseText : firstAiResponseText;
            input.text = question;
            SendAIQuestion(input, response);
        });
    }

    private void CreateModuleButton(ModuleType moduleType, string label, Vector2 anchorMin, Vector2 anchorMax, UnityEngine.Events.UnityAction action)
    {
        Button button = CreateButton(firstLevelPage.transform, label + "Button", label, 28, anchorMin, anchorMax, TechBlue, Color.white);
        button.onClick.AddListener(action);
        moduleButtonBindings.Add(new ModuleButtonBinding
        {
            moduleType = moduleType,
            label = label,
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

        titleText.text = currentEquipment.DisplayName;
        subtitleText.text = $"Risk Level: {currentEquipment.riskLevel}  |  Tap a module to continue training.";
        UpdateProgressUI();
        RefreshModuleButtons();
    }

    private void OpenModule(ModuleType moduleType)
    {
        if (currentEquipment == null)
        {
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
        secondTitleText.text = "Quiz";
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
        quizRulesText.text =
            "Quiz Rules\n\n" +
            $"- This quiz has {questionCount} questions.\n" +
            "- You must answer all questions correctly to pass.\n" +
            "- Quiz progress is saved only after the whole quiz is complete and passed.\n" +
            "- If you go Back or Close before completion, this attempt will not be saved and next time starts from question 1.";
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
        pendingQuizExitReturnsHome = false;
        pendingQuizExitClosesPanel = false;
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
            quizQuestionText.text = "No quiz available for this equipment yet.";
            foreach (Button optionButton in quizOptionButtons)
            {
                optionButton.gameObject.SetActive(false);
            }
            quizSubmitButton.gameObject.SetActive(false);
            return;
        }

        quizQuestionText.text = $"Question {currentQuizIndex + 1}/{GetQuizQuestionCount()}\n{question.question}";

        for (int i = 0; i < quizOptionButtons.Count; i++)
        {
            bool hasOption = question.options != null && i < question.options.Count;
            quizOptionButtons[i].gameObject.SetActive(hasOption);
            quizOptionButtons[i].interactable = true;
            SetButtonColor(quizOptionButtons[i], Color.white);

            if (hasOption)
            {
                quizOptionTexts[i].text = question.options[i];
            }
        }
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
            quizFeedbackText.text = "Please select an answer first.";
            return;
        }

        currentQuizSubmitted = true;
        bool isCorrect = selectedQuizOptionIndex == question.correctOptionIndex;

        for (int i = 0; i < quizOptionButtons.Count; i++)
        {
            quizOptionButtons[i].interactable = false;
            if (i == question.correctOptionIndex)
            {
                SetButtonColor(quizOptionButtons[i], Success);
                quizOptionTexts[i].text += i == selectedQuizOptionIndex ? "  (Your answer - Correct)" : "  (Correct answer)";
            }
            else if (i == selectedQuizOptionIndex)
            {
                SetButtonColor(quizOptionButtons[i], Error);
                quizOptionTexts[i].text += "  (Your answer)";
            }
        }

        string correctAnswer = question.options != null && question.correctOptionIndex < question.options.Count
            ? question.options[question.correctOptionIndex]
            : "Unknown";

        string status = isCorrect ? "Correct." : $"Incorrect. Correct answer: {correctAnswer}.";
        quizFeedbackText.text = $"{status}\nExplanation: {question.explanation}";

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
            quizNextButton.GetComponentInChildren<TMP_Text>().text = "Next Question";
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
            quizCompleteText.text = "Quiz Complete\n\nPassed. All answers are correct.\nQuiz progress has been saved.";
        }
        else
        {
            quizCompleteText.text = "Quiz Complete\n\nNot passed. You must answer all questions correctly to count Quiz as completed.\nPlease retry when ready.";
        }

        UpdateProgressUI();
    }

    private void HandleBackButton()
    {
        if (ShouldConfirmQuizExit())
        {
            pendingQuizExitClosesPanel = false;
            pendingQuizExitReturnsHome = false;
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
            pendingQuizExitReturnsHome = false;
            quizLeaveConfirmRoot.SetActive(true);
            return;
        }

        Hide();
    }

    private void HandleHomeButton()
    {
        if (ShouldConfirmQuizExit())
        {
            pendingQuizExitClosesPanel = false;
            pendingQuizExitReturnsHome = true;
            quizLeaveConfirmRoot.SetActive(true);
            return;
        }

        recognitionManager?.EnterHomeMode();
    }

    private void ConfirmLeaveQuiz()
    {
        ResetQuizSession();
        quizLeaveConfirmRoot.SetActive(false);

        if (pendingQuizExitClosesPanel)
        {
            Hide();
        }
        else if (pendingQuizExitReturnsHome)
        {
            recognitionManager?.EnterHomeMode();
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
        responseText.text = aiChatService.Ask(currentEquipment, question);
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

    private string GetModuleTitle(ModuleType moduleType)
    {
        return moduleType.ToString();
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
                return
                    $"Equipment: {currentEquipment.DisplayName}\n" +
                    $"Risk Level: {currentEquipment.riskLevel}\n" +
                    $"Demo Placeholder: {(currentEquipment.isDemoPlaceholder ? "Yes - replace before formal deployment" : "No")}\n\n" +
                    $"Training Tip:\n{currentEquipment.SafetyTraining}";
            case ModuleType.Risk:
                return currentEquipment.RiskDescription;
            case ModuleType.Operation:
                return
                    $"Operation Guide:\n{currentEquipment.OperationGuide}\n\n" +
                    $"Precautions:\n{currentEquipment.precautions}";
            case ModuleType.Emergency:
                return currentEquipment.EmergencyResponse;
            default:
                return string.Empty;
        }
    }

    private string GetScrollableModuleContent(ModuleType moduleType)
    {
        string baseContent = GetModuleContent(moduleType);
        return
            baseContent +
            "\n\n" +
            "Read-through checkpoint:\n" +
            "- Review the equipment information above.\n" +
            "- Confirm the risk and the correct response before marking this item complete.\n" +
            "- The completion button is intentionally placed at the bottom so students must review the page instead of tapping through immediately.\n\n" +
            "Continue scrolling to finish this learning item.";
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
            buttonText.text = completed ? "Completed" : moduleScrolledToBottom ? "Complete This Item" : "Scroll to Bottom First";
            buttonText.color = completed || moduleScrolledToBottom ? TextDark : Color.white;
        }

        moduleCompleteButton.interactable = !completed && moduleScrolledToBottom;
        SetButtonColor(moduleCompleteButton, completed ? Success : moduleScrolledToBottom ? Gold : Disabled);

        if (moduleScrollHintText != null)
        {
            moduleScrollHintText.text = completed
                ? "This learning item has been completed."
                : moduleScrolledToBottom
                    ? "You reached the bottom. Tap Complete to save this learning item."
                    : "Scroll to the bottom to unlock completion.";
            moduleScrollHintText.color = completed ? Success : moduleScrolledToBottom ? TextDark : Disabled;
        }
    }

    private void UpdateProgressUI()
    {
        if (currentEquipment == null || progressManager == null)
        {
            return;
        }

        float progress = progressManager.GetEquipmentProgress(currentEquipment.Id);
        int completedCount = progressManager.GetCompletedRequiredCount(currentEquipment.Id);
        progressText.text = $"Training Progress: {Mathf.RoundToInt(progress * 100f)}%  ({completedCount}/{TrainingProgressManager.RequiredItems.Length})";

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
            bool completed = progressManager.IsLearningItemCompleted(currentEquipment.Id, itemId);
            SetButtonColor(binding.button, completed ? Success : TechBlue);
            if (binding.text != null)
            {
                binding.text.text = completed ? binding.label + " [DONE]" : binding.label;
                binding.text.color = Color.white;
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
        Emergency,
        Quiz
    }

    private class ModuleButtonBinding
    {
        public ModuleType moduleType;
        public string label;
        public Button button;
        public TMP_Text text;
    }
}
