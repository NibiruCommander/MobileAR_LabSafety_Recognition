using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ARTargetInfoCard : MonoBehaviour
{
    public static bool GlobalSuppressed { get; private set; }

    public Vector3 localOffset = new Vector3(0f, 0.075f, 0.045f);
    public float cardScale = 0.00041f;
    public Vector2 cardSize = new Vector2(620f, 180f);
    public int labelFontSize = 42;
    public bool faceCamera = true;

    private GameObject cardRoot;
    private Canvas cardCanvas;
    private Image panelImage;
    private TMP_Text labelText;
    private Button button;
    private EquipmentData currentDeviceInfo;
    private RecognitionManager recognitionManager;
    private static Sprite roundedSprite;

    public bool IsVisible => cardRoot != null && cardRoot.activeSelf;

    private void Awake()
    {
        EnsureEventSystem();
        EnsureCardCreated();
        Hide();
    }

    private void OnEnable()
    {
        TrainingProgressManager.ProgressChanged += RefreshLabel;
        LocalizationManager.LanguageChanged += RefreshLabel;
    }

    private void OnDisable()
    {
        TrainingProgressManager.ProgressChanged -= RefreshLabel;
        LocalizationManager.LanguageChanged -= RefreshLabel;
    }

    private void LateUpdate()
    {
        if (GlobalSuppressed || (recognitionManager != null && !recognitionManager.CanShowTargetInfoCards()))
        {
            Hide();
            return;
        }

        if (!faceCamera || cardRoot == null || Camera.main == null)
        {
            return;
        }

        Transform cameraTransform = Camera.main.transform;
        if (cardCanvas != null)
        {
            cardCanvas.worldCamera = Camera.main;
        }

        cardRoot.transform.rotation = Quaternion.LookRotation(
            cameraTransform.forward,
            cameraTransform.up
        );
    }

    public void Show(EquipmentData deviceInfo, RecognitionManager manager)
    {
        EnsureCardCreated();
        ApplyLayout();

        currentDeviceInfo = deviceInfo;
        recognitionManager = manager;

        if (GlobalSuppressed || (recognitionManager != null && !recognitionManager.CanShowTargetInfoCards()))
        {
            Hide();
            return;
        }

        RefreshLabel();

        bool wasVisible = cardRoot.activeSelf;
        cardRoot.SetActive(true);
        SetCardComponentsEnabled(true);
        if (!wasVisible)
        {
            LabSafetyUIAnimator.FadeIn(this, cardRoot, 0.16f);
            LabSafetyUIAnimator.Pulse(this, cardRoot.transform, 1.05f, 0.18f);
        }
    }

    private void RefreshLabel()
    {
        if (labelText != null && currentDeviceInfo != null)
        {
            LocalizationManager.ApplyCurrentFont(labelText);
            string riskLevel = string.IsNullOrWhiteSpace(currentDeviceInfo.riskLevel)
                ? "Unknown"
                : currentDeviceInfo.LocalizedRiskLevel;

            TrainingProgressManager progressManager = TrainingProgressManager.EnsureInstance();
            bool completed = progressManager.IsEquipmentCompleted(currentDeviceInfo.Id);
            int progressPercent = Mathf.RoundToInt(progressManager.GetEquipmentProgress(currentDeviceInfo.Id) * 100f);
            if (completed)
            {
                labelText.text = LocalizationManager.IsChinese
                    ? $"{currentDeviceInfo.LocalizedDisplayName}\n进度 100% · 风险 {riskLevel}"
                    : $"{currentDeviceInfo.LocalizedDisplayName}\nProgress 100% · Risk {riskLevel}";
                labelText.color = new Color(0.66f, 1f, 0.90f, 1f);
                if (panelImage != null)
                {
                    panelImage.color = new Color(0.05f, 0.09f, 0.15f, 0.78f);
                }
            }
            else
            {
                labelText.text = LocalizationManager.IsChinese
                    ? $"{currentDeviceInfo.LocalizedDisplayName}\n进度 {progressPercent}% · 风险 {riskLevel}"
                    : $"{currentDeviceInfo.LocalizedDisplayName}\nProgress {progressPercent}% · Risk {riskLevel}";
                labelText.color = Color.white;
                if (panelImage != null)
                {
                    panelImage.color = new Color(0.05f, 0.09f, 0.15f, 0.78f);
                }
            }
        }
    }

    public void Hide()
    {
        if (cardRoot != null)
        {
            cardRoot.SetActive(false);
        }
    }

    public static void SetGlobalSuppressed(bool suppressed)
    {
        GlobalSuppressed = suppressed;

        if (!suppressed)
        {
            return;
        }

        ARTargetInfoCard[] cards = FindObjectsOfType<ARTargetInfoCard>();
        foreach (ARTargetInfoCard card in cards)
        {
            card.Hide();
        }
    }

    private void OnValidate()
    {
        if (cardRoot != null)
        {
            ApplyLayout();
        }
    }

    private void EnsureCardCreated()
    {
        if (cardRoot != null)
        {
            return;
        }

        cardRoot = new GameObject("AR Safety Label");
        cardRoot.transform.SetParent(transform, false);

        cardCanvas = cardRoot.AddComponent<Canvas>();
        cardCanvas.renderMode = RenderMode.WorldSpace;
        cardCanvas.sortingOrder = 50;
        cardCanvas.worldCamera = Camera.main;

        GraphicRaycaster raycaster = cardRoot.AddComponent<GraphicRaycaster>();
        raycaster.ignoreReversedGraphics = true;

        RectTransform canvasRect = cardRoot.GetComponent<RectTransform>();
        canvasRect.sizeDelta = cardSize;

        GameObject buttonObject = new GameObject("Label Button");
        buttonObject.transform.SetParent(cardRoot.transform, false);
        panelImage = buttonObject.AddComponent<Image>();
        panelImage.color = new Color(0.05f, 0.09f, 0.15f, 0.78f);
        panelImage.sprite = CreateRoundedSprite();
        panelImage.type = Image.Type.Sliced;
        Shadow shadow = buttonObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.18f);
        shadow.effectDistance = new Vector2(0f, -8f);
        shadow.useGraphicAlpha = true;
        Outline outline = buttonObject.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, 0.28f);
        outline.effectDistance = new Vector2(2f, -2f);
        button = buttonObject.AddComponent<Button>();
        button.targetGraphic = panelImage;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(OpenDetails);

        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = Vector2.zero;
        buttonRect.anchorMax = Vector2.one;
        buttonRect.offsetMin = Vector2.zero;
        buttonRect.offsetMax = Vector2.zero;

        GameObject textObject = new GameObject("Label Text");
        textObject.transform.SetParent(buttonObject.transform, false);
        labelText = textObject.AddComponent<TextMeshProUGUI>();
        LabSafetyUIFactory.ApplyTypography(labelText, LabSafetyTextRole.WorldLabel);
        labelText.fontSize = labelFontSize;
        labelText.fontStyle = FontStyles.Bold;
        labelText.lineSpacing = 2f;
        labelText.color = Color.white;
        labelText.alignment = TextAlignmentOptions.Center;
        labelText.enableWordWrapping = false;
        labelText.overflowMode = TextOverflowModes.Ellipsis;
        labelText.raycastTarget = false;

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.035f, 0.04f);
        textRect.anchorMax = new Vector2(0.965f, 0.96f);
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        ApplyLayout();
    }

    private static Sprite CreateRoundedSprite()
    {
        if (roundedSprite != null)
        {
            return roundedSprite;
        }

        const int size = 96;
        const int radius = 22;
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

    private void OpenDetails()
    {
        if (recognitionManager == null)
        {
            recognitionManager = FindObjectOfType<RecognitionManager>();
        }

        recognitionManager?.ShowDeviceDetails(currentDeviceInfo);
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

    private void ApplyLayout()
    {
        RectTransform canvasRect = cardRoot.GetComponent<RectTransform>();
        if (canvasRect != null)
        {
            canvasRect.sizeDelta = cardSize;
        }

        if (labelText != null)
        {
            LabSafetyUIFactory.ApplyTypography(labelText, LabSafetyTextRole.WorldLabel);
            labelText.fontSize = labelFontSize;
            labelText.fontStyle = FontStyles.Bold;
            labelText.lineSpacing = 2f;
            labelText.enableWordWrapping = false;
            labelText.overflowMode = TextOverflowModes.Ellipsis;
        }

        cardRoot.transform.localPosition = localOffset;
        cardRoot.transform.localRotation = Quaternion.identity;
        cardRoot.transform.localScale = Vector3.one * cardScale;
    }

    private void SetCardComponentsEnabled(bool enabled)
    {
        if (cardCanvas != null)
        {
            cardCanvas.enabled = enabled;
        }

        if (panelImage != null)
        {
            panelImage.enabled = enabled;
        }

        if (labelText != null)
        {
            labelText.enabled = enabled;
        }

        if (button != null)
        {
            button.enabled = enabled;
        }
    }
}
