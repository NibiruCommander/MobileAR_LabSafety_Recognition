using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LabTrainingProgressHUD : MonoBehaviour
{
    public SafetyContentManager safetyContentManager;
    public TrainingProgressManager progressManager;
    public RecognitionManager recognitionManager;
    public Text titleText;
    public Text progressText;
    public Image progressFillImage;
    public Button homeButton;
    public TMP_Text homeButtonText;
    public GameObject completionPopup;

    private RectTransform completionPopupRect;
    private bool completionPopupShown;
    private Text completionTitleText;
    private Text completionBodyText;
    private Text completionOkText;
    private TMP_Text completionOkTmpText;
    private RectTransform progressFillRect;

    public static LabTrainingProgressHUD CreateDefaultHUD()
    {
        GameObject canvasObject = new GameObject("LabTrainingProgressHUD");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440f, 2560f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        LabTrainingProgressHUD hud = canvasObject.AddComponent<LabTrainingProgressHUD>();
        hud.BuildUI(canvasObject.transform);
        hud.Refresh();
        return hud;
    }

    private void OnEnable()
    {
        TrainingProgressManager.ProgressChanged += Refresh;
        LocalizationManager.LanguageChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        TrainingProgressManager.ProgressChanged -= Refresh;
        LocalizationManager.LanguageChanged -= Refresh;
    }

    private void Start()
    {
        Refresh();
    }

    private void Update()
    {
        if (completionPopup != null && completionPopup.activeSelf && completionPopupRect != null)
        {
            ARTargetInfoCard.SetGlobalSuppressed(true);
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.025f;
            completionPopupRect.localScale = Vector3.one * pulse;
        }
    }

    public void Refresh()
    {
        if (safetyContentManager == null)
        {
            safetyContentManager = FindObjectOfType<SafetyContentManager>();
        }

        if (progressManager == null)
        {
            progressManager = TrainingProgressManager.EnsureInstance();
        }

        if (recognitionManager == null)
        {
            recognitionManager = FindObjectOfType<RecognitionManager>();
        }

        if (safetyContentManager == null || progressManager == null)
        {
            return;
        }

        int completedCount = progressManager.GetOverallCompletedRequiredCount(safetyContentManager.equipments);
        int requiredCount = progressManager.GetOverallRequiredCount(safetyContentManager.equipments);
        float progress = requiredCount <= 0 ? 0f : completedCount / (float)requiredCount;

        if (titleText != null)
        {
            LocalizationManager.ApplyCurrentFont(titleText);
            titleText.text = LocalizationManager.T("training.title");
        }

        if (progressText != null)
        {
            LocalizationManager.ApplyCurrentFont(progressText);
            progressText.text = $"{Mathf.RoundToInt(progress * 100f)}%";
        }

        if (homeButtonText != null)
        {
            homeButtonText.text = LocalizationManager.T("common.home");
        }

        if (completionTitleText != null)
        {
            LocalizationManager.ApplyCurrentFont(completionTitleText);
            completionTitleText.text = LocalizationManager.IsChinese ? "恭喜完成！" : "Congratulations!";
        }
        if (completionBodyText != null)
        {
            LocalizationManager.ApplyCurrentFont(completionBodyText);
            completionBodyText.text = LocalizationManager.IsChinese
                ? "全部实验室安全培训目标已完成。\n现在可以继续下一阶段培训。"
                : "All lab safety training targets are complete.\nYou can now continue to the next training step.";
        }
        if (completionOkText != null)
        {
            LocalizationManager.ApplyCurrentFont(completionOkText);
            completionOkText.text = LocalizationManager.IsChinese ? "确定" : "OK";
        }
        if (completionOkTmpText != null)
        {
            completionOkTmpText.text = LocalizationManager.IsChinese ? "确定" : "OK";
        }

        if (progressFillImage != null)
        {
            progressFillRect = progressFillImage.GetComponent<RectTransform>();
            if (isActiveAndEnabled)
            {
                LabSafetyUIAnimator.AnimateFill(this, progressFillRect, progress, 0.24f);
            }
            else if (progressFillRect != null)
            {
                progressFillRect.anchorMax = new Vector2(Mathf.Clamp01(progress), progressFillRect.anchorMax.y);
            }
        }

        if (progress >= 1f && requiredCount > 0)
        {
            ShowCompletionPopup();
        }
        else
        {
            completionPopupShown = false;
        }
    }

    private void BuildUI(Transform canvasTransform)
    {
        GameObject homeButtonObject = LabSafetyUIFactory.Panel(canvasTransform, "HomeButton", new Vector2(0.03f, 0.89f), new Vector2(0.20f, 0.955f), LabSafetyUIFactory.CardWhite);
        LabSafetyUIFactory.AddSoftShadow(homeButtonObject, new Vector2(0f, -6f), 0.12f);
        homeButton = homeButtonObject.AddComponent<Button>();
        homeButton.targetGraphic = homeButtonObject.GetComponent<Image>();
        LabSafetyUIAnimator.AddPressFeedback(homeButton);
        ColorBlock homeColors = homeButton.colors;
        homeColors.normalColor = LabSafetyUIFactory.CardWhite;
        homeColors.highlightedColor = new Color(0.96f, 0.98f, 1f, 1f);
        homeColors.pressedColor = new Color(0.90f, 0.95f, 1f, 1f);
        homeColors.selectedColor = LabSafetyUIFactory.CardWhite;
        homeButton.colors = homeColors;
        homeButtonText = LabSafetyUIFactory.LocalizedTextElement(homeButtonObject.transform, "HomeButtonText", "common.home", 28, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, LabSafetyUIFactory.TechBlue);
        homeButtonText.fontStyle = FontStyles.Bold;
        homeButtonText.rectTransform.offsetMin = new Vector2(6f, 4f);
        homeButtonText.rectTransform.offsetMax = new Vector2(-6f, -4f);
        homeButton.onClick.AddListener(ReturnHome);

        GameObject root = LabSafetyUIFactory.Panel(canvasTransform, "ProgressHUDPanel", new Vector2(0.62f, 0.90f), new Vector2(0.97f, 0.985f), LabSafetyUIFactory.CardWhite);
        LabSafetyUIFactory.AddSoftShadow(root, new Vector2(0f, -6f), 0.12f);

        titleText = CreateText(root.transform, "Title", 29, new Vector2(0.06f, 0.52f), new Vector2(0.62f, 0.92f), TextAnchor.MiddleLeft, LabSafetyUIFactory.TextDark);
        titleText.fontStyle = FontStyle.Bold;
        progressText = CreateText(root.transform, "Progress", 30, new Vector2(0.64f, 0.52f), new Vector2(0.94f, 0.92f), TextAnchor.MiddleRight, LabSafetyUIFactory.Gold);
        progressText.fontStyle = FontStyle.Bold;

        GameObject barBack = LabSafetyUIFactory.Panel(root.transform, "BarBack", new Vector2(0.06f, 0.18f), new Vector2(0.94f, 0.36f), new Color(0.86f, 0.90f, 0.95f, 1f));
        GameObject barFill = LabSafetyUIFactory.Panel(barBack.transform, "BarFill", Vector2.zero, new Vector2(0.01f, 1f), LabSafetyUIFactory.TechBlue);
        progressFillImage = barFill.GetComponent<Image>();
        progressFillRect = barFill.GetComponent<RectTransform>();

        BuildCompletionPopup(canvasTransform);
    }

    private void BuildCompletionPopup(Transform canvasTransform)
    {
        completionPopup = LabSafetyUIFactory.Panel(canvasTransform, "TrainingCompletePopup", new Vector2(0.16f, 0.34f), new Vector2(0.84f, 0.66f), LabSafetyUIFactory.CardWhite);
        LabSafetyUIFactory.AddSoftShadow(completionPopup, new Vector2(0f, -10f), 0.16f);
        completionPopupRect = completionPopup.GetComponent<RectTransform>();

        completionTitleText = CreateText(completionPopup.transform, "CompleteTitle", 46, new Vector2(0.08f, 0.62f), new Vector2(0.92f, 0.86f), TextAnchor.MiddleCenter, LabSafetyUIFactory.Gold);
        completionTitleText.text = LocalizationManager.IsChinese ? "恭喜完成！" : "Congratulations!";

        completionBodyText = CreateText(completionPopup.transform, "CompleteBody", 30, new Vector2(0.10f, 0.34f), new Vector2(0.90f, 0.60f), TextAnchor.MiddleCenter, LabSafetyUIFactory.TextDark);
        completionBodyText.text = LocalizationManager.IsChinese
            ? "全部实验室安全培训目标已完成。\n现在可以继续下一阶段培训。"
            : "All lab safety training targets are complete.\nYou can now continue to the next training step.";

        Button okButton = LabSafetyUIFactory.Button(completionPopup.transform, "CompleteOKButton", LocalizationManager.IsChinese ? "确定" : "OK", 30, new Vector2(0.34f, 0.12f), new Vector2(0.66f, 0.26f), LabSafetyUIFactory.Gold, LabSafetyUIFactory.TextDark);
        completionOkText = okButton.GetComponentInChildren<Text>();
        completionOkTmpText = okButton.GetComponentInChildren<TMP_Text>();
        okButton.onClick.AddListener(CloseCompletionPopup);

        completionPopup.SetActive(false);
    }

    private void ShowCompletionPopup()
    {
        if (completionPopupShown || completionPopup == null)
        {
            return;
        }

        completionPopupShown = true;
        completionPopup.SetActive(true);

        if (recognitionManager == null)
        {
            recognitionManager = FindObjectOfType<RecognitionManager>();
        }

        if (recognitionManager != null)
        {
            recognitionManager.SetRecognitionPaused(true);
            recognitionManager.SetTargetInfoCardsSuppressed(true);
        }
        else
        {
            ARTargetInfoCard.SetGlobalSuppressed(true);
        }
    }

    private void CloseCompletionPopup()
    {
        if (completionPopup != null)
        {
            completionPopup.SetActive(false);
        }

        if (recognitionManager != null)
        {
            if (recognitionManager.currentMode == LabSafetyAppMode.ARTraining)
            {
                recognitionManager.SetRecognitionPaused(false);
                recognitionManager.SetTargetInfoCardsSuppressed(false);
            }
        }
        else
        {
            ARTargetInfoCard.SetGlobalSuppressed(false);
        }
    }

    private void ReturnHome()
    {
        if (recognitionManager == null)
        {
            recognitionManager = FindObjectOfType<RecognitionManager>();
        }

        if (recognitionManager != null)
        {
            recognitionManager.EnterHomeMode();
        }
    }

    private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        GameObject panelObject = new GameObject(name);
        panelObject.transform.SetParent(parent, false);

        Image image = panelObject.AddComponent<Image>();
        image.color = color;

        RectTransform rect = panelObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        return panelObject;
    }

    private static Text CreateText(Transform parent, string name, int fontSize, Vector2 anchorMin, Vector2 anchorMax, TextAnchor alignment, Color color)
    {
        GameObject textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);

        Text text = textObject.AddComponent<Text>();
        LocalizationManager.ApplyCurrentFont(text);

        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        return text;
    }

    private static Button CreateButton(Transform parent, string name, string label, int fontSize, Vector2 anchorMin, Vector2 anchorMax, Color backgroundColor, Color textColor)
    {
        GameObject buttonObject = CreatePanel(parent, name, anchorMin, anchorMax, backgroundColor);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>();

        Text text = CreateText(buttonObject.transform, name + "Text", fontSize, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter, textColor);
        text.text = label;
        text.raycastTarget = false;

        return button;
    }
}
