using UnityEngine;
using UnityEngine.UI;

public class InfoOverlayUI : MonoBehaviour
{
    public GameObject panel;
    public Text deviceNameText;
    public Text riskText;
    public Text operationRuleText;
    public Text emergencyActionText;
    public Text fullInfoText;

    public static InfoOverlayUI CreateDefaultOverlay()
    {
        GameObject canvasObject = new GameObject("LabSafetyOverlayCanvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        canvasObject.AddComponent<GraphicRaycaster>();

        InfoOverlayUI overlay = canvasObject.AddComponent<InfoOverlayUI>();

        GameObject panelObject = new GameObject("SafetyInfoPanel");
        panelObject.transform.SetParent(canvasObject.transform, false);
        Image panelImage = panelObject.AddComponent<Image>();
        panelImage.color = new Color(0f, 0f, 0f, 0.72f);

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.04f, 0.54f);
        panelRect.anchorMax = new Vector2(0.96f, 0.96f);
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        overlay.panel = panelObject;
        overlay.fullInfoText = CreateText(panelObject.transform, "SafetyInfoText", 30, 0.08f, 0.92f);

        overlay.Hide();
        return overlay;
    }

    public void Show(EquipmentData deviceInfo)
    {
        if (panel != null)
        {
            panel.SetActive(true);
        }

        string fullInfo =
            $"{deviceInfo.LocalizedDisplayName}\n\n" +
            (LocalizationManager.IsChinese
                ? $"风险：{deviceInfo.LocalizedRiskDescription}\n\n操作：{deviceInfo.LocalizedOperationGuide}\n\n应急：{deviceInfo.LocalizedEmergencyResponse}"
                : $"Risk: {deviceInfo.LocalizedRiskDescription}\n\nOperation: {deviceInfo.LocalizedOperationGuide}\n\nEmergency: {deviceInfo.LocalizedEmergencyResponse}");

        if (fullInfoText != null)
        {
            fullInfoText.text = fullInfo;
        }

        if (deviceNameText != null)
        {
            deviceNameText.text = deviceInfo.LocalizedDisplayName;
        }

        if (riskText != null)
        {
            riskText.text = LocalizationManager.IsChinese ? $"风险：{deviceInfo.LocalizedRiskDescription}" : $"Risk: {deviceInfo.LocalizedRiskDescription}";
        }

        if (operationRuleText != null)
        {
            operationRuleText.text = LocalizationManager.IsChinese ? $"操作：{deviceInfo.LocalizedOperationGuide}" : $"Operation: {deviceInfo.LocalizedOperationGuide}";
        }

        if (emergencyActionText != null)
        {
            emergencyActionText.text = LocalizationManager.IsChinese ? $"应急：{deviceInfo.LocalizedEmergencyResponse}" : $"Emergency: {deviceInfo.LocalizedEmergencyResponse}";
        }
    }

    public void Hide()
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    private static Text CreateText(Transform parent, string name, int fontSize, float anchorMinY, float anchorMaxY)
    {
        GameObject textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);

        Text text = textObject.AddComponent<Text>();
        text.font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Verdana" }, fontSize);
        if (text.font == null)
        {
            text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = TextAnchor.UpperLeft;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        RectTransform rectTransform = textObject.GetComponent<RectTransform>();
        rectTransform.anchorMin = new Vector2(0.04f, anchorMinY);
        rectTransform.anchorMax = new Vector2(0.96f, anchorMaxY);
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;

        return text;
    }
}
