using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class GeneralAdmissionExamUI : MonoBehaviour
{
    public GameObject panelRoot;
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
    private int currentQuestionIndex;
    private int selectedOptionIndex = -1;
    private int correctCount;
    private bool submittedCurrentQuestion;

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
        submittedCurrentQuestion = false;

        if (panelRoot == null)
        {
            Build(transform);
        }

        panelRoot.SetActive(true);
        panelRoot.transform.SetAsLastSibling();
        RefreshQuestion();
    }

    public void Hide()
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void Build(Transform parent)
    {
        panelRoot = LabSafetyUIFactory.Panel(parent, "GeneralAdmissionExamOverlay", Vector2.zero, Vector2.one, LabSafetyUIFactory.PageBackground);

        GameObject page = LabSafetyUIFactory.Panel(panelRoot.transform, "ExamPage", new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.92f), LabSafetyUIFactory.CardWhite);
        LabSafetyUIFactory.AddSoftShadow(page, new Vector2(0f, -10f), 0.16f);

        titleText = LabSafetyUIFactory.Text(page.transform, "ExamTitle", 38, new Vector2(0.07f, 0.86f), new Vector2(0.78f, 0.95f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextDark);
        titleText.fontStyle = FontStyles.Bold;
        closeButton = LabSafetyUIFactory.LocalizedButton(page.transform, "CloseExamButton", "common.close", 22, new Vector2(0.80f, 0.88f), new Vector2(0.94f, 0.95f), LabSafetyUIFactory.PaleBlue, LabSafetyUIFactory.TechBlue);
        closeButton.onClick.AddListener(Hide);

        progressText = LabSafetyUIFactory.Text(page.transform, "ExamProgress", 22, new Vector2(0.07f, 0.80f), new Vector2(0.93f, 0.85f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextMuted);
        questionText = LabSafetyUIFactory.Text(page.transform, "ExamQuestion", 30, new Vector2(0.07f, 0.65f), new Vector2(0.93f, 0.78f), TextAlignmentOptions.TopLeft, LabSafetyUIFactory.TextDark);
        questionText.fontStyle = FontStyles.Bold;

        for (int i = 0; i < 4; i++)
        {
            int captured = i;
            Button option = LabSafetyUIFactory.Button(page.transform, "ExamOption" + i, string.Empty, 25, new Vector2(0.08f, 0.53f - i * 0.105f), new Vector2(0.92f, 0.61f - i * 0.105f), LabSafetyUIFactory.PaleBlue, LabSafetyUIFactory.TextDark);
            option.onClick.AddListener(() => SelectOption(captured));
            optionButtons.Add(option);
        }

        resultText = LabSafetyUIFactory.Text(page.transform, "ExamResult", 23, new Vector2(0.07f, 0.18f), new Vector2(0.93f, 0.30f), TextAlignmentOptions.TopLeft, LabSafetyUIFactory.TextDark);

        submitButton = LabSafetyUIFactory.Button(page.transform, "SubmitExamAnswer", LocalizationManager.IsChinese ? "提交" : "Submit", 25, new Vector2(0.54f, 0.08f), new Vector2(0.72f, 0.15f), LabSafetyUIFactory.TechBlue, Color.white);
        submitButton.onClick.AddListener(SubmitCurrent);
        nextButton = LabSafetyUIFactory.Button(page.transform, "NextExamQuestion", LocalizationManager.IsChinese ? "下一题" : "Next", 25, new Vector2(0.75f, 0.08f), new Vector2(0.93f, 0.15f), LabSafetyUIFactory.Gold, LabSafetyUIFactory.TextDark);
        nextButton.onClick.AddListener(NextQuestion);
        panelRoot.SetActive(false);
    }

    private void RefreshQuestion()
    {
        if (examBank == null || examBank.questions == null || examBank.questions.Count == 0)
        {
            return;
        }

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
            SetButtonColor(option, LabSafetyUIFactory.PaleBlue);
        }

        submitButton.interactable = false;
        nextButton.interactable = false;
    }

    private void SelectOption(int optionIndex)
    {
        if (submittedCurrentQuestion)
        {
            return;
        }

        selectedOptionIndex = optionIndex;
        for (int i = 0; i < optionButtons.Count; i++)
        {
            SetButtonColor(optionButtons[i], i == selectedOptionIndex ? LabSafetyUIFactory.Gold : LabSafetyUIFactory.PaleBlue);
        }

        submitButton.interactable = true;
    }

    private void SubmitCurrent()
    {
        if (selectedOptionIndex < 0 || examBank == null || submittedCurrentQuestion)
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

        resultText.text = (correct
            ? (LocalizationManager.IsChinese ? "正确。" : "Correct.")
            : (LocalizationManager.IsChinese ? "错误。" : "Incorrect.")) + "\n" + question.DisplayExplanation;
        submitButton.interactable = false;
        nextButton.interactable = true;
    }

    private void NextQuestion()
    {
        if (examBank == null)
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
        int score = Mathf.RoundToInt(correctCount / (float)total * 100f);
        admissionProgressManager.RecordGeneralExamScore(score);
        bool passed = score >= examBank.passingScore;

        questionText.text = LocalizationManager.IsChinese ? "考试完成" : "Exam Complete";
        progressText.text = LocalizationManager.IsChinese
            ? $"本次得分 {score} 分 · 最高分 {admissionProgressManager.highestGeneralExamScore} 分"
            : $"Score {score} · Best {admissionProgressManager.highestGeneralExamScore}";
        resultText.text = passed
            ? (LocalizationManager.IsChinese ? "已通过通识安全考试，成绩已保存。" : "General safety exam passed and saved.")
            : (LocalizationManager.IsChinese ? "未达到 80 分，通过后才可解锁准入证书。" : "Below 80. Pass this exam to unlock the admission certificate.");

        foreach (Button option in optionButtons)
        {
            option.gameObject.SetActive(false);
        }
        submitButton.interactable = false;
        nextButton.interactable = false;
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
