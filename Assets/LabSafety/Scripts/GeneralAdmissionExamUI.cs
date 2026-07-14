using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class GeneralAdmissionExamUI : MonoBehaviour
{
    private enum ExamScreen
    {
        Intro,
        Question,
        Result,
        ExitConfirm
    }

    public GameObject panelRoot;
    public GameObject pageRoot;
    public GameObject confirmRoot;
    public TMP_Text titleText;
    public TMP_Text questionText;
    public TMP_Text progressText;
    public TMP_Text resultText;
    public Button submitButton;
    public Button nextButton;
    public Button closeButton;

    private readonly List<Button> optionButtons = new List<Button>();
    private GeneralAdmissionExamBank examBank;
    private AdmissionProgressManager admissionProgressManager;
    private ExamScreen currentScreen;
    private int currentQuestionIndex;
    private int selectedOptionIndex = -1;
    private int correctCount;
    private int lastScore;
    private bool submittedCurrentQuestion;
    private bool examStarted;
    private bool examFinished;

    private static readonly Color GlassPage = new Color(0.97f, 0.985f, 1f, 0.96f);
    private static readonly Color GlassPanel = new Color(1f, 1f, 1f, 0.56f);
    private static readonly Color Ink = new Color(0.07f, 0.10f, 0.16f, 1f);
    private static readonly Color Muted = new Color(0.38f, 0.43f, 0.52f, 1f);
    private static readonly Color Accent = new Color(0.10f, 0.42f, 0.86f, 1f);
    private static readonly Color AccentSoft = new Color(0.88f, 0.94f, 1f, 0.92f);
    private static readonly Color SelectedOption = new Color(0.78f, 0.88f, 1f, 0.96f);
    private static readonly Color ExitDanger = new Color(0.86f, 0.24f, 0.30f, 1f);

    public static GeneralAdmissionExamUI CreateDefault(Transform parent)
    {
        EnsureEventSystem();
        GameObject host = new GameObject("GeneralAdmissionExamUI");
        host.transform.SetParent(parent, false);
        GeneralAdmissionExamUI ui = host.AddComponent<GeneralAdmissionExamUI>();
        ui.Build(parent);
        return ui;
    }

    public void Show()
    {
        examBank = GeneralAdmissionExamBank.LoadDefault();
        admissionProgressManager = AdmissionProgressManager.EnsureInstance();
        currentQuestionIndex = 0;
        selectedOptionIndex = -1;
        correctCount = 0;
        lastScore = 0;
        submittedCurrentQuestion = false;
        examStarted = false;
        examFinished = false;

        if (panelRoot == null)
        {
            Build(transform);
        }

        panelRoot.SetActive(true);
        panelRoot.transform.SetAsLastSibling();
        ShowIntro();
    }

    public void Hide()
    {
        if (examStarted && !examFinished && currentScreen == ExamScreen.Question)
        {
            ShowExitConfirm();
            return;
        }

        ForceHide();
    }

    private void ForceHide()
    {
        if (confirmRoot != null)
        {
            confirmRoot.SetActive(false);
        }

        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void Build(Transform parent)
    {
        panelRoot = LabSafetyUIFactory.Panel(parent, "GeneralAdmissionExamOverlay", Vector2.zero, Vector2.one, new Color(0.92f, 0.95f, 0.99f, 0.98f));

        pageRoot = LabSafetyUIFactory.Panel(panelRoot.transform, "ExamGlassPage", new Vector2(0.10f, 0.08f), new Vector2(0.90f, 0.92f), GlassPage);
        LabSafetyUIFactory.AddSoftShadow(pageRoot, new Vector2(0f, -12f), 0.14f);
        Outline pageOutline = pageRoot.AddComponent<Outline>();
        pageOutline.effectColor = new Color(1f, 1f, 1f, 0.58f);
        pageOutline.effectDistance = new Vector2(2f, -2f);

        titleText = LabSafetyUIFactory.Text(pageRoot.transform, "ExamTitle", 40, new Vector2(0.12f, 0.86f), new Vector2(0.76f, 0.95f), TextAlignmentOptions.Left, Ink);
        titleText.fontStyle = FontStyles.Bold;
        closeButton = LabSafetyUIFactory.Button(pageRoot.transform, "CloseExamButton", LocalizationManager.IsChinese ? "关闭" : "Close", 23, new Vector2(0.80f, 0.88f), new Vector2(0.92f, 0.95f), AccentSoft, Accent);
        closeButton.onClick.AddListener(Hide);

        progressText = LabSafetyUIFactory.Text(pageRoot.transform, "ExamProgress", 28, new Vector2(0.12f, 0.79f), new Vector2(0.88f, 0.84f), TextAlignmentOptions.Center, Muted);
        questionText = LabSafetyUIFactory.Text(pageRoot.transform, "ExamQuestion", 32, new Vector2(0.14f, 0.62f), new Vector2(0.86f, 0.77f), TextAlignmentOptions.TopLeft, Ink);
        questionText.fontStyle = FontStyles.Bold;
        questionText.enableWordWrapping = true;
        questionText.enableAutoSizing = true;
        questionText.fontSizeMin = 28f;
        questionText.fontSizeMax = 32f;

        for (int i = 0; i < 4; i++)
        {
            int captured = i;
            Button option = LabSafetyUIFactory.Button(pageRoot.transform, "ExamOption" + i, string.Empty, 27, new Vector2(0.15f, 0.525f - i * 0.085f), new Vector2(0.85f, 0.595f - i * 0.085f), GlassPanel, Ink);
            TMP_Text optionLabel = option.GetComponentInChildren<TMP_Text>();
            if (optionLabel != null)
            {
                optionLabel.enableWordWrapping = true;
                optionLabel.enableAutoSizing = true;
                optionLabel.fontSizeMin = 22f;
                optionLabel.fontSizeMax = 27f;
            }
            option.onClick.AddListener(() => SelectOption(captured));
            optionButtons.Add(option);
        }

        resultText = LabSafetyUIFactory.Text(pageRoot.transform, "ExamResult", 28, new Vector2(0.14f, 0.15f), new Vector2(0.86f, 0.255f), TextAlignmentOptions.TopLeft, Ink);
        resultText.enableWordWrapping = true;
        resultText.enableAutoSizing = true;
        resultText.fontSizeMin = 24f;
        resultText.fontSizeMax = 28f;

        submitButton = LabSafetyUIFactory.Button(pageRoot.transform, "SubmitExamAnswer", LocalizationManager.IsChinese ? "提交" : "Submit", 27, new Vector2(0.24f, 0.055f), new Vector2(0.47f, 0.13f), Accent, Color.white);
        submitButton.onClick.AddListener(SubmitCurrent);
        nextButton = LabSafetyUIFactory.Button(pageRoot.transform, "NextExamQuestion", LocalizationManager.IsChinese ? "下一题" : "Next", 27, new Vector2(0.53f, 0.055f), new Vector2(0.76f, 0.13f), AccentSoft, Accent);
        nextButton.onClick.AddListener(HandlePrimaryNext);

        BuildExitConfirm();
        panelRoot.SetActive(false);
    }

    private void BuildExitConfirm()
    {
        confirmRoot = LabSafetyUIFactory.Panel(panelRoot.transform, "ExamExitConfirm", new Vector2(0.18f, 0.34f), new Vector2(0.82f, 0.62f), new Color(0.96f, 0.98f, 1f, 1f));
        LabSafetyUIFactory.AddSoftShadow(confirmRoot, new Vector2(0f, -14f), 0.24f);
        Outline outline = confirmRoot.AddComponent<Outline>();
        outline.effectColor = new Color(0.55f, 0.66f, 0.82f, 0.28f);
        outline.effectDistance = new Vector2(2f, -2f);
        TMP_Text title = LabSafetyUIFactory.Text(confirmRoot.transform, "ConfirmTitle", 36, new Vector2(0.08f, 0.68f), new Vector2(0.92f, 0.88f), TextAlignmentOptions.Center, Ink);
        title.fontStyle = FontStyles.Bold;
        title.text = LocalizationManager.IsChinese ? "确认退出考试？" : "Exit this exam?";
        TMP_Text body = LabSafetyUIFactory.Text(confirmRoot.transform, "ConfirmBody", 27, new Vector2(0.10f, 0.40f), new Vector2(0.90f, 0.64f), TextAlignmentOptions.Center, Muted);
        body.text = LocalizationManager.IsChinese
            ? "本次未完成答题不会保留，历史最高分不会丢失。"
            : "This unfinished attempt will not be saved. Your previous best score stays.";
        Button cancel = LabSafetyUIFactory.Button(confirmRoot.transform, "CancelExitExam", LocalizationManager.IsChinese ? "继续答题" : "Continue", 26, new Vector2(0.12f, 0.14f), new Vector2(0.44f, 0.30f), AccentSoft, Accent);
        cancel.onClick.AddListener(() =>
        {
            confirmRoot.SetActive(false);
            currentScreen = ExamScreen.Question;
        });
        Button exit = LabSafetyUIFactory.Button(confirmRoot.transform, "ConfirmExitExam", LocalizationManager.IsChinese ? "退出" : "Exit", 26, new Vector2(0.56f, 0.14f), new Vector2(0.88f, 0.30f), ExitDanger, Color.white);
        exit.onClick.AddListener(ForceHide);
        confirmRoot.SetActive(false);
    }

    private void ShowIntro()
    {
        currentScreen = ExamScreen.Intro;
        HideOptions();
        ApplyIntroLayout();
        titleText.text = examBank.DisplayTitle;
        progressText.text = LocalizationManager.IsChinese
            ? $"通过线 {examBank.passingScore} 分 · 历史最高 {admissionProgressManager.highestGeneralExamScore} 分"
            : $"Pass line {examBank.passingScore} · Best {admissionProgressManager.highestGeneralExamScore}";
        questionText.text = LocalizationManager.IsChinese
            ? "考试规则说明"
            : "Exam Rules";
        resultText.text = LocalizationManager.IsChinese
            ? "1. 本考试满分 100 分，80 分及以上通过。\n2. 系统只保存你的历史最高分。\n3. 中途退出时，本次未完成答题不会保留。\n4. 通过考试只是准入证书条件之一，还需要完成急救箱、两个灭火器和两个安全出口打卡。"
            : "1. Full score is 100. You pass at 80 or above.\n2. Only your best score is saved.\n3. If you exit midway, this unfinished attempt is discarded.\n4. Passing the exam is only one certificate condition; first aid, two extinguishers, and two safety exit check-ins are also required.";
        SetBottomActions(false, true);
        SetButtonText(nextButton, LocalizationManager.IsChinese ? "开始考试" : "Start Exam");
        nextButton.interactable = true;
    }

    private void StartExam()
    {
        examStarted = true;
        examFinished = false;
        currentQuestionIndex = 0;
        selectedOptionIndex = -1;
        correctCount = 0;
        submittedCurrentQuestion = false;
        currentScreen = ExamScreen.Question;
        SetBottomActions(true, true);
        SetButtonText(submitButton, LocalizationManager.IsChinese ? "提交" : "Submit");
        SetButtonText(nextButton, LocalizationManager.IsChinese ? "下一题" : "Next");
        RefreshQuestion();
    }

    private void RefreshQuestion()
    {
        if (examBank == null || examBank.questions == null || examBank.questions.Count == 0)
        {
            return;
        }

        currentScreen = ExamScreen.Question;
        ApplyQuestionLayout();
        QuizQuestion question = examBank.questions[currentQuestionIndex];
        titleText.text = examBank.DisplayTitle;
        progressText.text = LocalizationManager.IsChinese
            ? $"第 {currentQuestionIndex + 1}/{examBank.questions.Count} 题 · 通过线 {examBank.passingScore} 分"
            : $"Question {currentQuestionIndex + 1}/{examBank.questions.Count} · Pass line {examBank.passingScore}";
        questionText.text = question.DisplayQuestion;
        resultText.text = string.Empty;
        selectedOptionIndex = -1;
        submittedCurrentQuestion = false;

        IReadOnlyList<string> options = question.DisplayOptions;
        for (int i = 0; i < optionButtons.Count; i++)
        {
            Button option = optionButtons[i];
            bool hasOption = options != null && i < options.Count;
            option.gameObject.SetActive(hasOption);
            option.interactable = hasOption;
            TMP_Text label = option.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                label.text = hasOption ? options[i] : string.Empty;
            }
            SetButtonColor(option, GlassPanel);
        }

        SetBottomActions(true, true);
        submitButton.interactable = false;
        nextButton.interactable = false;
        SetButtonText(nextButton, currentQuestionIndex < examBank.questions.Count - 1
            ? (LocalizationManager.IsChinese ? "下一题" : "Next")
            : (LocalizationManager.IsChinese ? "查看结果" : "View Result"));
    }

    private void SelectOption(int optionIndex)
    {
        if (submittedCurrentQuestion || currentScreen != ExamScreen.Question)
        {
            return;
        }

        selectedOptionIndex = optionIndex;
        for (int i = 0; i < optionButtons.Count; i++)
        {
            SetButtonColor(optionButtons[i], i == selectedOptionIndex ? SelectedOption : GlassPanel);
        }

        submitButton.interactable = true;
    }

    private void SubmitCurrent()
    {
        if (selectedOptionIndex < 0 || examBank == null || submittedCurrentQuestion || currentScreen != ExamScreen.Question)
        {
            return;
        }

        QuizQuestion question = examBank.questions[currentQuestionIndex];
        submittedCurrentQuestion = true;
        bool correct = selectedOptionIndex == question.correctOptionIndex;
        if (correct)
        {
            correctCount++;
        }

        for (int i = 0; i < optionButtons.Count; i++)
        {
            if (i == question.correctOptionIndex)
            {
                SetButtonColor(optionButtons[i], LabSafetyUIFactory.Green);
            }
            else if (i == selectedOptionIndex)
            {
                SetButtonColor(optionButtons[i], LabSafetyUIFactory.Red);
            }
            optionButtons[i].interactable = false;
        }

        string status = correct
            ? (LocalizationManager.IsChinese ? "正确。" : "Correct.")
            : (LocalizationManager.IsChinese ? "错误。" : "Incorrect.");
        string explanationPrefix = LocalizationManager.IsChinese ? "解析：" : "Explanation: ";
        resultText.text = status + "\n" + explanationPrefix + question.DisplayExplanation;
        submitButton.interactable = false;
        nextButton.interactable = true;
    }

    private void HandlePrimaryNext()
    {
        if (currentScreen == ExamScreen.Intro)
        {
            StartExam();
            return;
        }

        if (currentScreen == ExamScreen.Result)
        {
            ForceHide();
            return;
        }

        NextQuestion();
    }

    private void NextQuestion()
    {
        if (examBank == null || !submittedCurrentQuestion)
        {
            return;
        }

        if (currentQuestionIndex < examBank.questions.Count - 1)
        {
            currentQuestionIndex++;
            RefreshQuestion();
            return;
        }

        FinishExam();
    }

    private void FinishExam()
    {
        int total = Mathf.Max(1, examBank.questions.Count);
        lastScore = Mathf.RoundToInt(correctCount / (float)total * 100f);
        admissionProgressManager.RecordGeneralExamScore(lastScore);
        examFinished = true;
        currentScreen = ExamScreen.Result;
        bool passed = lastScore >= examBank.passingScore;

        HideOptions();
        ApplyResultLayout();
        titleText.text = examBank.DisplayTitle;
        questionText.text = LocalizationManager.IsChinese ? "考试完成" : "Exam Complete";
        progressText.text = LocalizationManager.IsChinese
            ? $"本次得分 {lastScore} 分 · 历史最高 {admissionProgressManager.highestGeneralExamScore} 分"
            : $"Score {lastScore} · Best {admissionProgressManager.highestGeneralExamScore}";
        resultText.text = BuildResultSummary(passed);
        SetBottomActions(false, true);
        SetButtonText(nextButton, LocalizationManager.IsChinese ? "返回主页" : "Back Home");
        nextButton.interactable = true;
    }

    private void ApplyIntroLayout()
    {
        SetAnchors(questionText, new Vector2(0.15f, 0.68f), new Vector2(0.85f, 0.77f));
        questionText.alignment = TextAlignmentOptions.Center;
        SetAnchors(resultText, new Vector2(0.17f, 0.28f), new Vector2(0.83f, 0.64f));
        resultText.alignment = TextAlignmentOptions.TopLeft;
    }

    private void ApplyQuestionLayout()
    {
        SetAnchors(questionText, new Vector2(0.14f, 0.62f), new Vector2(0.86f, 0.77f));
        questionText.alignment = TextAlignmentOptions.TopLeft;
        SetAnchors(resultText, new Vector2(0.14f, 0.15f), new Vector2(0.86f, 0.255f));
        resultText.alignment = TextAlignmentOptions.TopLeft;
    }

    private void ApplyResultLayout()
    {
        SetAnchors(questionText, new Vector2(0.15f, 0.68f), new Vector2(0.85f, 0.77f));
        questionText.alignment = TextAlignmentOptions.Center;
        SetAnchors(resultText, new Vector2(0.17f, 0.24f), new Vector2(0.83f, 0.64f));
        resultText.alignment = TextAlignmentOptions.TopLeft;
    }

    private void SetBottomActions(bool showSubmit, bool showNext)
    {
        submitButton.gameObject.SetActive(showSubmit);
        nextButton.gameObject.SetActive(showNext);

        if (showSubmit && showNext)
        {
            SetAnchors(submitButton, new Vector2(0.24f, 0.055f), new Vector2(0.47f, 0.13f));
            SetAnchors(nextButton, new Vector2(0.53f, 0.055f), new Vector2(0.76f, 0.13f));
            return;
        }

        if (showNext)
        {
            SetAnchors(nextButton, new Vector2(0.34f, 0.055f), new Vector2(0.66f, 0.13f));
        }
    }

    private static void SetAnchors(Component component, Vector2 anchorMin, Vector2 anchorMax)
    {
        if (component == null)
        {
            return;
        }

        SetAnchors(component.gameObject, anchorMin, anchorMax);
    }

    private static void SetAnchors(GameObject target, Vector2 anchorMin, Vector2 anchorMax)
    {
        RectTransform rectTransform = target != null ? target.GetComponent<RectTransform>() : null;
        if (rectTransform == null)
        {
            return;
        }

        rectTransform.anchorMin = anchorMin;
        rectTransform.anchorMax = anchorMax;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
    }

    private string BuildResultSummary(bool passed)
    {
        StringBuilder builder = new StringBuilder();
        builder.AppendLine(passed
            ? (LocalizationManager.IsChinese ? "通识安全考试已通过，成绩已保存。" : "General safety exam passed and saved.")
            : (LocalizationManager.IsChinese ? "未达到 80 分，暂未通过通识安全考试。" : "Below 80. General safety exam not passed yet."));
        builder.AppendLine();
        builder.AppendLine(LocalizationManager.IsChinese ? "准入证书还需要：" : "Admission certificate also requires:");
        builder.AppendLine(StatusLine(LocalizationManager.IsChinese ? "通识考试" : "General exam", admissionProgressManager.GeneralExamPassed));
        builder.AppendLine(StatusLine(LocalizationManager.IsChinese ? "急救箱打卡" : "First aid check-in", admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.FirstAidCheckpoint)));
        builder.AppendLine(StatusLine(LocalizationManager.IsChinese ? "灭火器 1 打卡" : "Extinguisher 1 check-in", admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.FireExtinguisherOneCheckpoint)));
        builder.AppendLine(StatusLine(LocalizationManager.IsChinese ? "灭火器 2 打卡" : "Extinguisher 2 check-in", admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.FireExtinguisherTwoCheckpoint)));
        builder.AppendLine(StatusLine(LocalizationManager.IsChinese ? "安全出口一打卡" : "Safety exit 1 check-in", admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.SafetyExitOne)));
        builder.Append(StatusLine(LocalizationManager.IsChinese ? "安全出口二打卡" : "Safety exit 2 check-in", admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.SafetyExitTwo)));
        return builder.ToString();
    }

    private static string StatusLine(string label, bool done)
    {
        return (done ? "✓ " : "• ") + label + (done ? (LocalizationManager.IsChinese ? "：已完成" : ": Done") : (LocalizationManager.IsChinese ? "：待完成" : ": Pending"));
    }

    private void ShowExitConfirm()
    {
        currentScreen = ExamScreen.ExitConfirm;
        if (confirmRoot != null)
        {
            confirmRoot.SetActive(true);
            confirmRoot.transform.SetAsLastSibling();
        }
    }

    private void HideOptions()
    {
        foreach (Button option in optionButtons)
        {
            option.gameObject.SetActive(false);
        }
    }

    private static void SetButtonText(Button button, string label)
    {
        TMP_Text text = button != null ? button.GetComponentInChildren<TMP_Text>() : null;
        if (text != null)
        {
            text.text = label;
        }
    }

    private static void SetButtonColor(Button button, Color color)
    {
        if (button == null)
        {
            return;
        }

        Image image = button.targetGraphic as Image;
        if (image != null)
        {
            image.color = color;
        }
        LabSafetyUIFactory.ApplyButtonColors(button, color);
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
