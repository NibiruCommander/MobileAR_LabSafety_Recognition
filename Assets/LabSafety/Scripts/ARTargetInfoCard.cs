using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ARTargetInfoCard : MonoBehaviour
{
    public static bool GlobalSuppressed { get; private set; }

    public Vector3 localOffset = new Vector3(0f, 0.025f, 0.05f);
    public float cardScale = 0.00025f;
    public bool faceCamera = true;

    private GameObject cardRoot;
    private Canvas cardCanvas;
    private Image panelImage;
    private Text labelText;
    private Button button;
    private EquipmentData currentDeviceInfo;
    private RecognitionManager recognitionManager;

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

        cardRoot.SetActive(true);
        SetCardComponentsEnabled(true);
    }

    private void RefreshLabel()
    {
        if (labelText != null && currentDeviceInfo != null)
        {
            string riskLevel = string.IsNullOrWhiteSpace(currentDeviceInfo.riskLevel)
                ? "Unknown"
                : currentDeviceInfo.LocalizedRiskLevel;

            TrainingProgressManager progressManager = TrainingProgressManager.EnsureInstance();
            bool completed = progressManager.IsEquipmentCompleted(currentDeviceInfo.Id);
            int progressPercent = Mathf.RoundToInt(progressManager.GetEquipmentProgress(currentDeviceInfo.Id) * 100f);
            if (completed)
            {
                labelText.text = LocalizationManager.IsChinese
                    ? $"{currentDeviceInfo.LocalizedDisplayName}  [已完成]\n进度：100%  |  风险：{riskLevel}"
                    : $"{currentDeviceInfo.LocalizedDisplayName}  [DONE]\nProgress: 100%  |  Risk: {riskLevel}";
                labelText.color = Color.white;
                if (panelImage != null)
                {
                    panelImage.color = new Color(0.05f, 0.44f, 0.25f, 0.94f);
                }
            }
            else
            {
                labelText.text = LocalizationManager.IsChinese
                    ? $"{currentDeviceInfo.LocalizedDisplayName}\n进度：{progressPercent}%  |  风险：{riskLevel}"
                    : $"{currentDeviceInfo.LocalizedDisplayName}\nProgress: {progressPercent}%  |  Risk: {riskLevel}";
                labelText.color = new Color(1f, 0.88f, 0.48f, 1f);
                if (panelImage != null)
                {
                    panelImage.color = new Color(0.02f, 0.12f, 0.26f, 0.92f);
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
        canvasRect.sizeDelta = new Vector2(460f, 125f);

        GameObject buttonObject = new GameObject("Label Button");
        buttonObject.transform.SetParent(cardRoot.transform, false);
        panelImage = buttonObject.AddComponent<Image>();
        panelImage.color = new Color(0.02f, 0.12f, 0.26f, 0.92f);
        button = buttonObject.AddComponent<Button>();
        button.targetGraphic = panelImage;
        button.onClick.AddListener(OpenDetails);

        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = Vector2.zero;
        buttonRect.anchorMax = Vector2.one;
        buttonRect.offsetMin = Vector2.zero;
        buttonRect.offsetMax = Vector2.zero;

        GameObject textObject = new GameObject("Label Text");
        textObject.transform.SetParent(buttonObject.transform, false);
        labelText = textObject.AddComponent<Text>();
        labelText.font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Verdana" }, 24);
        if (labelText.font == null)
        {
            labelText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        labelText.fontSize = 21;
        labelText.color = new Color(1f, 0.88f, 0.48f, 1f);
        labelText.alignment = TextAnchor.MiddleCenter;
        labelText.horizontalOverflow = HorizontalWrapMode.Wrap;
        labelText.verticalOverflow = VerticalWrapMode.Truncate;
        labelText.raycastTarget = false;

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.06f, 0.08f);
        textRect.anchorMax = new Vector2(0.94f, 0.92f);
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        ApplyLayout();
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
