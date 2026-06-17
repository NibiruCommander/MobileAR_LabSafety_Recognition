using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ARTargetInfoCard : MonoBehaviour
{
    public Vector3 localOffset = new Vector3(0f, 0.025f, 0.05f);
    public float cardScale = 0.00025f;
    public bool faceCamera = true;

    private GameObject cardRoot;
    private Canvas cardCanvas;
    private Image panelImage;
    private Text labelText;
    private Button button;
    private DeviceInfo currentDeviceInfo;
    private RecognitionManager recognitionManager;

    private void Awake()
    {
        EnsureEventSystem();
        EnsureCardCreated();
        Hide();
    }

    private void LateUpdate()
    {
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

    public void Show(DeviceInfo deviceInfo, RecognitionManager manager)
    {
        EnsureCardCreated();
        ApplyLayout();

        currentDeviceInfo = deviceInfo;
        recognitionManager = manager;

        if (labelText != null)
        {
            string riskLevel = string.IsNullOrWhiteSpace(deviceInfo.riskLevel)
                ? "Unknown"
                : deviceInfo.riskLevel;

            labelText.text = $"{deviceInfo.deviceName}\nRisk Level: {riskLevel}";
        }

        cardRoot.SetActive(true);
        SetCardComponentsEnabled(true);
    }

    public void Hide()
    {
        if (cardRoot != null)
        {
            cardRoot.SetActive(false);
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
        canvasRect.sizeDelta = new Vector2(360f, 110f);

        GameObject buttonObject = new GameObject("Label Button");
        buttonObject.transform.SetParent(cardRoot.transform, false);
        panelImage = buttonObject.AddComponent<Image>();
        panelImage.color = new Color(0f, 0f, 0f, 0.78f);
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

        labelText.fontSize = 24;
        labelText.color = Color.white;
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
