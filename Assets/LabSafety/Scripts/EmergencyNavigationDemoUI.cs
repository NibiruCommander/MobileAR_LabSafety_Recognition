using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class EmergencyNavigationDemoUI : MonoBehaviour
{
    public RecognitionManager recognitionManager;
    public GameObject panel;
    public TMP_Text statusText;
    public TMP_Text routeText;
    public TMP_Text pointText;

    private LabHomeDashboardUI returnDashboard;
    private GameObject exitMarker;
    private GameObject toolMarker;
    private GameObject directionHint;
    private GameObject routeArrowLayer;
    private GameObject detailCard;
    private TMP_Text detailText;
    private TMP_Text exitToggleText;
    private TMP_Text toolToggleText;
    private TMP_Text routeToggleText;

    private bool showExit = true;
    private bool showTools = true;
    private bool routeActive;
    private float simulatedBearing;

    private static readonly Color Overlay = new Color(0.015f, 0.055f, 0.13f, 0.12f);
    private static readonly Color Navy = new Color(0.015f, 0.055f, 0.13f, 0.90f);
    private static readonly Color DeepBlue = new Color(0.02f, 0.16f, 0.32f, 0.94f);
    private static readonly Color Gold = new Color(0.86f, 0.66f, 0.24f, 1f);
    private static readonly Color SafetyGreen = new Color(0.12f, 0.60f, 0.34f, 1f);
    private static readonly Color EmergencyRed = new Color(0.72f, 0.18f, 0.18f, 1f);
    private static readonly Color ToolBlue = new Color(0.02f, 0.36f, 0.68f, 1f);
    private static readonly Color TextDark = new Color(0.04f, 0.08f, 0.13f, 1f);
    private static readonly Color CardWhite = new Color(0.94f, 0.97f, 1f, 1f);
    private static Sprite roundedSprite;

    public static EmergencyNavigationDemoUI CreateDefaultNavigation()
    {
        EnsureEventSystem();

        GameObject canvasObject = new GameObject("EmergencyNavigationDemoCanvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 260;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440f, 2560f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        EmergencyNavigationDemoUI navigationUI = canvasObject.AddComponent<EmergencyNavigationDemoUI>();
        navigationUI.BuildUI(canvasObject.transform);
        navigationUI.Hide(false);
        return navigationUI;
    }

    public void Show(LabHomeDashboardUI dashboard)
    {
        returnDashboard = dashboard;
        EnsureUIBuilt();

        if (panel != null)
        {
            panel.SetActive(true);
        }

        if (recognitionManager == null)
        {
            recognitionManager = FindObjectOfType<RecognitionManager>();
        }

        if (recognitionManager != null)
        {
            recognitionManager.SetRecognitionPaused(true);
            recognitionManager.SetTargetInfoCardsSuppressed(true);
        }

        Refresh();
    }

    public void Hide(bool returnHome)
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }

        if (returnHome)
        {
            if (recognitionManager != null)
            {
                recognitionManager.EnterHomeMode();
            }
            else if (returnDashboard != null)
            {
                returnDashboard.ShowHome();
            }
        }
    }

    private void Update()
    {
        if (panel == null || !panel.activeSelf)
        {
            return;
        }

        simulatedBearing += Time.unscaledDeltaTime * 0.32f;
        float exitDirection = Mathf.Sin(simulatedBearing);
        bool exitInView = exitDirection > -0.28f;

        SetMarkerVisible(exitMarker, showExit && exitInView);
        SetMarkerVisible(directionHint, showExit && !exitInView);
        SetMarkerVisible(toolMarker, showTools);
        SetMarkerVisible(routeArrowLayer, routeActive && exitInView);

        if (exitMarker != null)
        {
            RectTransform rect = exitMarker.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(Mathf.Lerp(0.26f, 0.52f, (exitDirection + 1f) * 0.5f), 0.58f);
            rect.anchorMax = new Vector2(rect.anchorMin.x + 0.24f, 0.67f);
        }

        if (directionHint != null)
        {
            TMP_Text hint = directionHint.GetComponentInChildren<TMP_Text>();
            if (hint != null)
            {
                hint.text = exitDirection <= -0.28f ? "Safe exit is left - turn camera" : "Safe exit ahead";
            }
        }
    }

    private void ToggleExit()
    {
        showExit = !showExit;
        Refresh();
    }

    private void ToggleTools()
    {
        showTools = !showTools;
        Refresh();
    }

    private void ToggleRoute()
    {
        routeActive = !routeActive;
        Refresh();
    }

    private void ShowExitDetail()
    {
        routeActive = true;
        SetDetail("Nearest Safe Exit", "Follow the overlaid route arrows to the north corridor exit. This is demo guidance based on fixed mock points.");
        Refresh();
    }

    private void ShowToolDetail()
    {
        SetDetail("Emergency Tool", "Wall extinguisher cabinet. Use only if trained and the fire is small. Evacuation remains the priority.");
    }

    private void SetDetail(string title, string body)
    {
        if (detailCard != null)
        {
            detailCard.SetActive(true);
        }

        if (detailText != null)
        {
            detailText.text = $"{title}\n{body}";
        }
    }

    private void Refresh()
    {
        if (statusText != null)
        {
            statusText.text = "Emergency AR Navigation - demo fixed route";
        }

        if (pointText != null)
        {
            pointText.text = "Mock Map\nYou -> Exit\nTool near door";
        }

        if (routeText != null)
        {
            routeText.text = routeActive
                ? "Route active: follow the AR arrows toward the nearest safe exit."
                : "Tap the EXIT marker or Route to show evacuation arrows.";
        }

        if (exitToggleText != null)
        {
            exitToggleText.text = showExit ? "Hide Exit" : "Show Exit";
        }

        if (toolToggleText != null)
        {
            toolToggleText.text = showTools ? "Hide Tools" : "Show Tools";
        }

        if (routeToggleText != null)
        {
            routeToggleText.text = routeActive ? "Hide Route" : "Show Route";
        }
    }

    private void BuildUI(Transform canvasTransform)
    {
        panel = CreatePanel(canvasTransform, "EmergencyNavigationPanel", Vector2.zero, Vector2.one, Overlay);

        GameObject topStatus = CreatePanel(panel.transform, "TopStatus", new Vector2(0.24f, 0.91f), new Vector2(0.76f, 0.975f), Navy);
        statusText = CreateText(topStatus.transform, "StatusText", 24, new Vector2(0.05f, 0.15f), new Vector2(0.95f, 0.85f), TextAlignmentOptions.Center, Color.white);

        Button backButton = CreateButton(panel.transform, "BackHomeButton", "Home", 24, new Vector2(0.78f, 0.91f), new Vector2(0.94f, 0.975f), Gold, TextDark);
        backButton.onClick.AddListener(() => Hide(true));

        BuildMiniMap(panel.transform);
        BuildRightRail(panel.transform);
        BuildARMarkers(panel.transform);

        GameObject instruction = CreatePanel(panel.transform, "NavigationInstruction", new Vector2(0.08f, 0.07f), new Vector2(0.72f, 0.15f), Navy);
        routeText = CreateText(instruction.transform, "RouteText", 23, new Vector2(0.05f, 0.10f), new Vector2(0.95f, 0.90f), TextAlignmentOptions.Left, Color.white);

        detailCard = CreatePanel(panel.transform, "DetailCard", new Vector2(0.08f, 0.17f), new Vector2(0.72f, 0.30f), CardWhite);
        detailText = CreateText(detailCard.transform, "DetailText", 23, new Vector2(0.06f, 0.12f), new Vector2(0.94f, 0.88f), TextAlignmentOptions.TopLeft, TextDark);
        detailCard.SetActive(false);

        Refresh();
    }

    private void BuildMiniMap(Transform parent)
    {
        GameObject mapCard = CreatePanel(parent, "MockMapCard", new Vector2(0.04f, 0.74f), new Vector2(0.33f, 0.93f), DeepBlue);
        pointText = CreateText(mapCard.transform, "MockMapTitle", 20, new Vector2(0.08f, 0.72f), new Vector2(0.92f, 0.94f), TextAlignmentOptions.Center, CardWhite);

        CreatePanel(mapCard.transform, "MapRoom", new Vector2(0.12f, 0.16f), new Vector2(0.88f, 0.68f), new Color(0.04f, 0.10f, 0.18f, 1f));
        CreateMapPoint(mapCard.transform, "You", new Vector2(0.20f, 0.24f), SafetyGreen, "YOU");
        CreateMapPoint(mapCard.transform, "Exit", new Vector2(0.66f, 0.52f), Gold, "EXIT");
        CreateMapPoint(mapCard.transform, "Tool", new Vector2(0.52f, 0.28f), ToolBlue, "TOOL");
    }

    private void BuildRightRail(Transform parent)
    {
        GameObject rail = CreatePanel(parent, "RightToolRail", new Vector2(0.76f, 0.30f), new Vector2(0.96f, 0.78f), Navy);
        exitToggleText = CreateRailButton(rail.transform, "ExitToggle", "Hide Exit", new Vector2(0.10f, 0.73f), new Vector2(0.90f, 0.91f), SafetyGreen, ToggleExit);
        toolToggleText = CreateRailButton(rail.transform, "ToolToggle", "Hide Tools", new Vector2(0.10f, 0.50f), new Vector2(0.90f, 0.68f), ToolBlue, ToggleTools);
        routeToggleText = CreateRailButton(rail.transform, "RouteToggle", "Show Route", new Vector2(0.10f, 0.27f), new Vector2(0.90f, 0.45f), Gold, ToggleRoute);
        CreateRailButton(rail.transform, "InfoToggle", "Info", new Vector2(0.10f, 0.04f), new Vector2(0.90f, 0.22f), CardWhite, ShowToolDetail);
    }

    private void BuildARMarkers(Transform parent)
    {
        exitMarker = CreateButton(parent, "SafeExitMarker", "EXIT\nTap for route", 24, new Vector2(0.42f, 0.58f), new Vector2(0.66f, 0.67f), Gold, TextDark).gameObject;
        exitMarker.GetComponent<Button>().onClick.AddListener(ShowExitDetail);

        toolMarker = CreateButton(parent, "ToolMarker", "EXTINGUISHER\nUse guide", 21, new Vector2(0.20f, 0.42f), new Vector2(0.48f, 0.51f), ToolBlue, Color.white).gameObject;
        toolMarker.GetComponent<Button>().onClick.AddListener(ShowToolDetail);

        directionHint = CreatePanel(parent, "DirectionHint", new Vector2(0.05f, 0.49f), new Vector2(0.35f, 0.57f), EmergencyRed);
        CreateText(directionHint.transform, "DirectionText", 21, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, Color.white);

        routeArrowLayer = new GameObject("RouteArrowLayer");
        routeArrowLayer.transform.SetParent(parent, false);
        RectTransform routeRect = routeArrowLayer.AddComponent<RectTransform>();
        routeRect.anchorMin = Vector2.zero;
        routeRect.anchorMax = Vector2.one;
        routeRect.offsetMin = Vector2.zero;
        routeRect.offsetMax = Vector2.zero;

        CreateArrow(routeArrowLayer.transform, "ArrowNear", new Vector2(0.36f, 0.33f), new Vector2(0.58f, 0.39f));
        CreateArrow(routeArrowLayer.transform, "ArrowMid", new Vector2(0.40f, 0.43f), new Vector2(0.62f, 0.49f));
        CreateArrow(routeArrowLayer.transform, "ArrowFar", new Vector2(0.44f, 0.53f), new Vector2(0.66f, 0.59f));
    }

    private TMP_Text CreateRailButton(Transform parent, string name, string label, Vector2 anchorMin, Vector2 anchorMax, Color background, UnityEngine.Events.UnityAction action)
    {
        Button button = CreateButton(parent, name, label, 18, anchorMin, anchorMax, background, background == CardWhite ? TextDark : Color.white);
        button.onClick.AddListener(action);
        return button.GetComponentInChildren<TMP_Text>();
    }

    private void CreateMapPoint(Transform parent, string name, Vector2 center, Color color, string label)
    {
        GameObject point = CreatePanel(parent, "MapPoint" + name, center - new Vector2(0.045f, 0.035f), center + new Vector2(0.045f, 0.035f), color);
        CreateText(point.transform, name + "Label", 11, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, Color.white).text = label;
    }

    private void CreateArrow(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject arrow = CreatePanel(parent, name, anchorMin, anchorMax, new Color(0.12f, 0.60f, 0.34f, 0.90f));
        CreateText(arrow.transform, name + "Text", 24, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, Color.white).text = ">>> EXIT";
    }

    private void SetMarkerVisible(GameObject marker, bool visible)
    {
        if (marker != null && marker.activeSelf != visible)
        {
            marker.SetActive(visible);
        }
    }

    private void EnsureUIBuilt()
    {
        if (panel != null)
        {
            return;
        }

        BuildUI(transform);
    }

    private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        GameObject panelObject = new GameObject(name);
        panelObject.transform.SetParent(parent, false);

        Image image = panelObject.AddComponent<Image>();
        image.color = color;
        image.sprite = CreateRoundedSprite();
        image.type = Image.Type.Sliced;

        RectTransform rect = panelObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        return panelObject;
    }

    private static Button CreateButton(Transform parent, string name, string label, int fontSize, Vector2 anchorMin, Vector2 anchorMax, Color backgroundColor, Color textColor)
    {
        GameObject buttonObject = CreatePanel(parent, name, anchorMin, anchorMax, backgroundColor);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>();

        TMP_Text text = CreateText(buttonObject.transform, name + "Text", fontSize, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, textColor);
        text.text = label;
        text.raycastTarget = false;

        RectTransform textRect = text.GetComponent<RectTransform>();
        textRect.offsetMin = new Vector2(10f, 6f);
        textRect.offsetMax = new Vector2(-10f, -6f);

        return button;
    }

    private static TMP_Text CreateText(Transform parent, string name, int fontSize, Vector2 anchorMin, Vector2 anchorMax, TextAlignmentOptions alignment, Color color)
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

    private static Sprite CreateRoundedSprite()
    {
        if (roundedSprite != null)
        {
            return roundedSprite;
        }

        const int size = 64;
        const int radius = 14;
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
