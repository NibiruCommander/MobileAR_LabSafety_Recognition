using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class LabSafetyUIFactory
{
    public static readonly Color Navy = new Color(0.015f, 0.055f, 0.13f, 0.94f);
    public static readonly Color DeepBlue = new Color(0.02f, 0.16f, 0.32f, 0.96f);
    public static readonly Color TechBlue = new Color(0.02f, 0.36f, 0.68f, 1f);
    public static readonly Color Gold = new Color(0.86f, 0.66f, 0.24f, 1f);
    public static readonly Color Green = new Color(0.08f, 0.55f, 0.32f, 1f);
    public static readonly Color Red = new Color(0.72f, 0.18f, 0.18f, 1f);
    public static readonly Color CardWhite = new Color(0.94f, 0.97f, 1f, 1f);
    public static readonly Color TextDark = new Color(0.04f, 0.08f, 0.13f, 1f);

    public static GameObject Panel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        GameObject panel = new GameObject(name);
        panel.transform.SetParent(parent, false);
        Image image = panel.AddComponent<Image>();
        image.color = color;
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return panel;
    }

    public static TMP_Text Text(Transform parent, string name, int fontSize, Vector2 anchorMin, Vector2 anchorMax, TextAlignmentOptions alignment, Color color)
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

    public static Button Button(Transform parent, string name, string label, int fontSize, Vector2 anchorMin, Vector2 anchorMax, Color background, Color foreground)
    {
        GameObject root = Panel(parent, name, anchorMin, anchorMax, background);
        Button button = root.AddComponent<Button>();
        button.targetGraphic = root.GetComponent<Image>();
        TMP_Text text = Text(root.transform, name + "Text", fontSize, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, foreground);
        text.text = label;
        RectTransform textRect = text.rectTransform;
        textRect.offsetMin = new Vector2(10f, 6f);
        textRect.offsetMax = new Vector2(-10f, -6f);
        return button;
    }

    public static Button LocalizedButton(Transform parent, string name, string key, int fontSize, Vector2 anchorMin, Vector2 anchorMax, Color background, Color foreground)
    {
        Button button = Button(parent, name, LocalizationManager.T(key), fontSize, anchorMin, anchorMax, background, foreground);
        LocalizedText.Bind(button.GetComponentInChildren<TMP_Text>(), key);
        return button;
    }

    public static TMP_Text LocalizedTextElement(Transform parent, string name, string key, int fontSize, Vector2 anchorMin, Vector2 anchorMax, TextAlignmentOptions alignment, Color color)
    {
        TMP_Text text = Text(parent, name, fontSize, anchorMin, anchorMax, alignment, color);
        LocalizedText.Bind(text, key);
        return text;
    }

    public static Image Line(Transform parent, string name, Vector2 from, Vector2 to, float width, Color color)
    {
        GameObject lineObject = new GameObject(name);
        lineObject.transform.SetParent(parent, false);
        Image image = lineObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = (from + to) * 0.5f;
        rect.sizeDelta = new Vector2(Vector2.Distance(from, to), width);
        rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
        return image;
    }
}
