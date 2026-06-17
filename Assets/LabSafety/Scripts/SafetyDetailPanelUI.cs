using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.UI;

public class SafetyDetailPanelUI : MonoBehaviour
{
    public GameObject panel;
    public TMP_Text titleText;
    public TMP_Text riskText;
    public TMP_Text operationRuleText;
    public TMP_Text emergencyActionText;
    public TMP_Text safetyTrainingText;
    public TMP_Text safetyQuizText;
    public Button closeButton;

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

        GameObject panelObject = new GameObject("SafetyDetailPanel");
        panelObject.transform.SetParent(canvasObject.transform, false);
        Image panelImage = panelObject.AddComponent<Image>();
        panelImage.color = new Color(0.05f, 0.05f, 0.05f, 0.92f);

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.10f, 0.15f);
        panelRect.anchorMax = new Vector2(0.90f, 0.85f);
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        detailPanel.panel = panelObject;
        detailPanel.titleText = CreateText(panelObject.transform, "DeviceName", 44, 0.82f, 0.96f, TextAlignmentOptions.Center);
        detailPanel.riskText = CreateText(panelObject.transform, "Risk", 32, 0.68f, 0.80f, TextAlignmentOptions.Left);
        detailPanel.operationRuleText = CreateText(panelObject.transform, "OperationRule", 32, 0.52f, 0.66f, TextAlignmentOptions.Left);
        detailPanel.emergencyActionText = CreateText(panelObject.transform, "EmergencyAction", 32, 0.36f, 0.50f, TextAlignmentOptions.Left);
        detailPanel.safetyTrainingText = CreateText(panelObject.transform, "SafetyTraining", 32, 0.22f, 0.34f, TextAlignmentOptions.Left);
        detailPanel.safetyQuizText = CreateText(panelObject.transform, "SafetyQuiz", 32, 0.10f, 0.20f, TextAlignmentOptions.Left);

        detailPanel.closeButton = CreateCloseButton(panelObject.transform, detailPanel);
        detailPanel.Hide();
        return detailPanel;
    }

    public void Show(DeviceInfo deviceInfo)
    {
        if (panel != null)
        {
            panel.SetActive(true);
        }

        SetText(titleText, deviceInfo.deviceName);
        SetText(riskText, $"Risk: {deviceInfo.risk}");
        SetText(operationRuleText, $"Operation Rule: {deviceInfo.operationRule}");
        SetText(emergencyActionText, $"Emergency Action: {deviceInfo.emergencyAction}");
        SetText(safetyTrainingText, $"Safety Training: {deviceInfo.trainingTip}");
        SetText(safetyQuizText, $"Safety Quiz: {deviceInfo.assessmentPlaceholder}");
    }

    public void Hide()
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    private static TMP_Text CreateText(Transform parent, string name, int fontSize, float anchorMinY, float anchorMaxY, TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);

        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = alignment;
        text.enableWordWrapping = true;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.07f, anchorMinY);
        rect.anchorMax = new Vector2(0.93f, anchorMaxY);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        return text;
    }

    private static Button CreateCloseButton(Transform parent, SafetyDetailPanelUI detailPanel)
    {
        GameObject buttonObject = new GameObject("CloseButton");
        buttonObject.transform.SetParent(parent, false);

        Image image = buttonObject.AddComponent<Image>();
        image.color = new Color(0.18f, 0.18f, 0.18f, 1f);

        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(detailPanel.Hide);

        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0.34f, 0.02f);
        buttonRect.anchorMax = new Vector2(0.66f, 0.08f);
        buttonRect.offsetMin = Vector2.zero;
        buttonRect.offsetMax = Vector2.zero;

        TMP_Text text = CreateText(buttonObject.transform, "CloseText", 30, 0f, 1f, TextAlignmentOptions.Center);
        text.text = "Close / Back";

        RectTransform textRect = text.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        return button;
    }

    private static void SetText(TMP_Text text, string value)
    {
        if (text != null)
        {
            text.text = value;
        }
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
