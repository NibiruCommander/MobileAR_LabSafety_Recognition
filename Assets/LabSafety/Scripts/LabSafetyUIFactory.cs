using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class LabSafetyUIFactory
{
    public const string BrandLogoResource = "Brand/HKUSTGZ_Logo";
    public const string HomeHeroResource = "Brand/HomeHero";

    public static readonly Color Navy = new Color(0.03f, 0.12f, 0.24f, 0.96f);
    public static readonly Color DeepBlue = new Color(0.02f, 0.20f, 0.38f, 0.96f);
    public static readonly Color TechBlue = new Color(0.12f, 0.44f, 0.86f, 1f);
    public static readonly Color Gold = new Color(0.73f, 0.56f, 0.18f, 1f);
    public static readonly Color Green = new Color(0.18f, 0.62f, 0.72f, 1f);
    public static readonly Color Red = new Color(0.70f, 0.22f, 0.22f, 1f);
    public static readonly Color AccentCyan = new Color(0.18f, 0.62f, 0.72f, 1f);
    public static readonly Color SuccessBlue = new Color(0.83f, 0.93f, 0.97f, 1f);
    public static readonly Color CardWhite = new Color(1f, 1f, 1f, 0.98f);
    public static readonly Color PageBackground = new Color(0.95f, 0.96f, 0.985f, 1f);
    public static readonly Color PaleBlue = new Color(0.90f, 0.95f, 1f, 1f);
    public static readonly Color TextDark = new Color(0.07f, 0.09f, 0.13f, 1f);
    public static readonly Color TextMuted = new Color(0.44f, 0.48f, 0.54f, 1f);

    private static Sprite roundedSprite;

    public static GameObject Panel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        GameObject panel = new GameObject(name);
        panel.transform.SetParent(parent, false);
        Image image = panel.AddComponent<Image>();
        image.color = color;
        image.sprite = RoundedSprite;
        image.type = Image.Type.Sliced;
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
        LocalizationManager.ApplyCurrentFont(text);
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
        text.fontStyle = FontStyles.Bold;
        RectTransform textRect = text.rectTransform;
        textRect.offsetMin = new Vector2(6f, 4f);
        textRect.offsetMax = new Vector2(-6f, -4f);
        ApplyButtonColors(button, background);
        LabSafetyUIAnimator.AddPressFeedback(button);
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

    public static void AddSoftShadow(GameObject target, Vector2 distance, float alpha = 0.16f)
    {
        if (target == null || target.GetComponent<Shadow>() != null)
        {
            return;
        }

        Shadow shadow = target.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, alpha);
        shadow.effectDistance = distance;
        shadow.useGraphicAlpha = true;
    }

    public static void ApplyButtonColors(Button button, Color background)
    {
        if (button == null) return;

        ColorBlock colors = button.colors;
        colors.normalColor = background;
        colors.highlightedColor = Color.Lerp(background, Color.white, 0.08f);
        colors.pressedColor = Color.Lerp(background, Color.black, 0.08f);
        colors.selectedColor = background;
        colors.disabledColor = new Color(0.78f, 0.80f, 0.84f, 0.85f);
        button.colors = colors;
    }

    public static Sprite LoadBrandSprite(string resourcePath)
    {
        if (string.IsNullOrWhiteSpace(resourcePath))
        {
            return null;
        }

        return Resources.Load<Sprite>(resourcePath);
    }

    public static Image CreateImage(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color, Sprite sprite = null)
    {
        GameObject imageObject = new GameObject(name);
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.AddComponent<Image>();
        image.color = color;
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;

        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return image;
    }

    private static Sprite RoundedSprite
    {
        get
        {
            if (roundedSprite != null)
            {
                return roundedSprite;
            }

            const int size = 192;
            const int radius = 44;
            const int supersample = 4;
            Texture2D texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float coverage = 0f;
                    for (int sy = 0; sy < supersample; sy++)
                    {
                        for (int sx = 0; sx < supersample; sx++)
                        {
                            float px = x + (sx + 0.5f) / supersample;
                            float py = y + (sy + 0.5f) / supersample;
                            if (IsInsideRoundedRect(px, py, size, radius))
                            {
                                coverage += 1f;
                            }
                        }
                    }

                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, coverage / (supersample * supersample)));
                }
            }

            texture.Apply();
            roundedSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            return roundedSprite;
        }
    }

    private static bool IsInsideRoundedRect(float x, float y, int size, int radius)
    {
        float dx = x < radius ? radius - x : x > size - radius ? x - (size - radius) : 0f;
        float dy = y < radius ? radius - y : y > size - radius ? y - (size - radius) : 0f;
        if (dx <= 0f && dy <= 0f)
        {
            return true;
        }

        return dx * dx + dy * dy <= radius * radius;
    }
}
