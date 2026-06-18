using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class EmergencyNavigationDemoUI : MonoBehaviour
{
    public RecognitionManager recognitionManager;
    public FacilityManager facilityManager;
    public MiniMapController miniMapController;
    public NavigationManager navigationManager;
    public ARMarkerController arMarkerController;
    public GameObject panel;
    public GameObject drawerPanel;
    public GameObject detailCard;
    public TMP_Text statusText;
    public TMP_Text detailText;

    private LabHomeDashboardUI returnDashboard;

    private static readonly Color Overlay = new Color(0.015f, 0.055f, 0.13f, 0.10f);
    private static readonly Color Navy = new Color(0.015f, 0.055f, 0.13f, 0.90f);
    private static readonly Color DeepBlue = new Color(0.02f, 0.16f, 0.32f, 0.94f);
    private static readonly Color Gold = new Color(0.86f, 0.66f, 0.24f, 1f);
    private static readonly Color ToolBlue = new Color(0.02f, 0.36f, 0.68f, 1f);
    private static readonly Color EmergencyRed = new Color(0.72f, 0.18f, 0.18f, 1f);
    private static readonly Color TextDark = new Color(0.04f, 0.08f, 0.13f, 1f);
    private static readonly Color CardWhite = new Color(0.94f, 0.97f, 1f, 1f);
    private static Sprite roundedSprite;

    public static EmergencyNavigationDemoUI CreateDefaultNavigation()
    {
        EnsureEventSystem();

        GameObject canvasObject = new GameObject("EmergencyNavigationScaffoldCanvas");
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
        navigationUI.EnsureControllers();
        navigationUI.BuildUI(canvasObject.transform);
        navigationUI.Hide(false);
        return navigationUI;
    }

    public void Show(LabHomeDashboardUI dashboard)
    {
        returnDashboard = dashboard;
        EnsureControllers();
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

        drawerPanel.SetActive(false);
        detailCard.SetActive(false);
        arMarkerController.HideMarker();
        navigationManager.SetNavigationMode(false);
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

    private void EnsureControllers()
    {
        if (facilityManager == null)
        {
            facilityManager = GetComponent<FacilityManager>() ?? gameObject.AddComponent<FacilityManager>();
        }

        if (miniMapController == null)
        {
            miniMapController = GetComponent<MiniMapController>() ?? gameObject.AddComponent<MiniMapController>();
        }

        if (navigationManager == null)
        {
            navigationManager = GetComponent<NavigationManager>() ?? gameObject.AddComponent<NavigationManager>();
        }

        if (arMarkerController == null)
        {
            arMarkerController = GetComponent<ARMarkerController>() ?? gameObject.AddComponent<ARMarkerController>();
        }

        arMarkerController.facilityManager = facilityManager;
    }

    private void BuildUI(Transform canvasTransform)
    {
        panel = CreatePanel(canvasTransform, "EmergencyNavigationScaffoldPanel", Vector2.zero, Vector2.one, Overlay);

        GameObject statusCard = CreatePanel(panel.transform, "StatusCard", new Vector2(0.24f, 0.91f), new Vector2(0.76f, 0.975f), Navy);
        statusText = CreateText(statusCard.transform, "StatusText", 22, new Vector2(0.05f, 0.14f), new Vector2(0.95f, 0.86f), TextAlignmentOptions.Center, Color.white);
        navigationManager.statusText = statusText;

        Button backButton = CreateButton(panel.transform, "BackHomeButton", "Home", 22, new Vector2(0.03f, 0.91f), new Vector2(0.20f, 0.975f), Gold, TextDark);
        backButton.onClick.AddListener(() => Hide(true));

        miniMapController.Build(panel.transform, CreatePanel, CreateText);
        BuildPrimaryRail(panel.transform);
        BuildFacilityDrawer(panel.transform);
        BuildARScaffold(panel.transform);
        BuildDetailCard(panel.transform);

        navigationManager.SetNavigationMode(false);
    }

    private void BuildPrimaryRail(Transform parent)
    {
        GameObject rail = CreatePanel(parent, "RightPrimaryRail", new Vector2(0.80f, 0.50f), new Vector2(0.96f, 0.72f), Navy);

        Button emergencyButton = CreateButton(rail.transform, "EmergencyButton", "Emergency", 18, new Vector2(0.12f, 0.58f), new Vector2(0.88f, 0.84f), EmergencyRed, Color.white);
        emergencyButton.onClick.AddListener(EnterDemoNavigationMode);

        Button facilitiesButton = CreateButton(rail.transform, "FacilitiesButton", "Facilities", 18, new Vector2(0.12f, 0.18f), new Vector2(0.88f, 0.44f), ToolBlue, Color.white);
        facilitiesButton.onClick.AddListener(ToggleFacilitiesDrawer);
    }

    private void BuildFacilityDrawer(Transform parent)
    {
        drawerPanel = CreatePanel(parent, "FacilitiesDrawer", new Vector2(0.68f, 0.16f), new Vector2(0.96f, 0.50f), DeepBlue);
        CreateText(drawerPanel.transform, "DrawerTitle", 20, new Vector2(0.10f, 0.86f), new Vector2(0.90f, 0.96f), TextAlignmentOptions.Left, Gold).text = "Facilities";

        CreateFacilityButton(FacilityType.FireExtinguisher, 0);
        CreateFacilityButton(FacilityType.FirstAidKit, 1);
        CreateFacilityButton(FacilityType.EyewashStation, 2);
        CreateFacilityButton(FacilityType.EmergencyShower, 3);
        CreateFacilityButton(FacilityType.EmergencyStop, 4);
        CreateFacilityButton(FacilityType.HazardSource, 5);

        drawerPanel.SetActive(false);
    }

    private void BuildARScaffold(Transform parent)
    {
        arMarkerController.Build(parent, CreateButton);

        GameObject hint = CreatePanel(parent, "ARScaffoldHint", new Vector2(0.10f, 0.07f), new Vector2(0.70f, 0.15f), Navy);
        CreateText(hint.transform, "HintText", 22, new Vector2(0.05f, 0.12f), new Vector2(0.95f, 0.88f), TextAlignmentOptions.Left, Color.white)
            .text = "Scaffold mode: AR markers appear after selecting a facility. Real visibility will use lab coordinates and tracking data.";

        navigationManager.arrowLayer = new GameObject("DemoNavigationArrowLayer");
        navigationManager.arrowLayer.transform.SetParent(parent, false);
        RectTransform arrowRect = navigationManager.arrowLayer.AddComponent<RectTransform>();
        arrowRect.anchorMin = Vector2.zero;
        arrowRect.anchorMax = Vector2.one;
        arrowRect.offsetMin = Vector2.zero;
        arrowRect.offsetMax = Vector2.zero;
        CreateArrow(navigationManager.arrowLayer.transform, "DemoArrowNear", new Vector2(0.34f, 0.34f), new Vector2(0.60f, 0.40f));
        CreateArrow(navigationManager.arrowLayer.transform, "DemoArrowFar", new Vector2(0.40f, 0.48f), new Vector2(0.66f, 0.54f));

        Button exitMarker = CreateButton(parent, "DirectionalExitMarker", "Exit", 22, new Vector2(0.38f, 0.62f), new Vector2(0.62f, 0.70f), EmergencyRed, Color.white);
        navigationManager.exitMarkerRoot = exitMarker.gameObject;
        navigationManager.exitMarkerRect = exitMarker.GetComponent<RectTransform>();
        navigationManager.exitMarkerText = exitMarker.GetComponentInChildren<TMP_Text>();
        navigationManager.exitMarkerRoot.SetActive(false);
    }

    private void BuildDetailCard(Transform parent)
    {
        detailCard = CreatePanel(parent, "FacilityDetailCard", new Vector2(0.08f, 0.17f), new Vector2(0.72f, 0.34f), CardWhite);
        detailText = CreateText(detailCard.transform, "DetailText", 22, new Vector2(0.06f, 0.12f), new Vector2(0.94f, 0.88f), TextAlignmentOptions.TopLeft, TextDark);
        detailCard.SetActive(false);
    }

    private void CreateFacilityButton(FacilityType type, int index)
    {
        float top = 0.78f - index * 0.115f;
        Button button = CreateButton(drawerPanel.transform, type.ToString() + "Button", facilityManager.GetDisplayName(type), 14, new Vector2(0.12f, top - 0.075f), new Vector2(0.88f, top), CardWhite, TextDark);
        button.onClick.AddListener(() => SelectFacility(type));
    }

    private void ToggleFacilitiesDrawer()
    {
        drawerPanel.SetActive(!drawerPanel.activeSelf);
    }

    private void SelectFacility(FacilityType type)
    {
        FacilityData facility = facilityManager.GetFirstFacility(type);
        drawerPanel.SetActive(false);
        detailCard.SetActive(false);
        arMarkerController.ShowFacility(facility, ShowFacilityDetail);
    }

    private void EnterDemoNavigationMode()
    {
        navigationManager.SetNavigationMode(true);
    }

    private void ShowFacilityDetail(FacilityData facility)
    {
        if (facility == null)
        {
            return;
        }

        detailCard.SetActive(true);
        detailText.text =
            $"{facility.title}\n" +
            $"Description: {facility.description}\n" +
            $"Location: {facility.location}\n" +
            $"Usage Guide: {facility.usageGuide}";
    }

    private void CreateArrow(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject arrow = CreatePanel(parent, name, anchorMin, anchorMax, new Color(0.12f, 0.60f, 0.34f, 0.88f));
        CreateText(arrow.transform, name + "Text", 22, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, Color.white)
            .text = "Demo Navigation Mode  >>>";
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
