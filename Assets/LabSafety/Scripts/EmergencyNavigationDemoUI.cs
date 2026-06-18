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
    private bool fireScenarioActive = true;

    private static readonly Color Navy = new Color(0.015f, 0.055f, 0.13f, 0.98f);
    private static readonly Color DeepBlue = new Color(0.02f, 0.16f, 0.32f, 1f);
    private static readonly Color Gold = new Color(0.86f, 0.66f, 0.24f, 1f);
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

        if (returnHome && returnDashboard != null)
        {
            returnDashboard.ShowHome();
        }
    }

    private void ToggleScenario()
    {
        fireScenarioActive = !fireScenarioActive;
        Refresh();
    }

    private void Refresh()
    {
        if (statusText != null)
        {
            statusText.text = fireScenarioActive
                ? "Scenario: Fire near chemical bench"
                : "Scenario: Normal evacuation drill";
        }

        if (pointText != null)
        {
            pointText.text =
                "Fixed AR Points (demo data)\n\n" +
                "Fire source: Chemical bench A\n" +
                "Extinguisher: Wall cabinet near door\n" +
                "Safe exit: North corridor exit\n" +
                "Assembly point: Outdoor open area";
        }

        if (routeText != null)
        {
            routeText.text =
                "Recommended Route\n\n" +
                "1. Move away from the hazard source.\n" +
                "2. Follow the virtual route marker to the nearest safe exit.\n" +
                "3. If trained and safe, note the extinguisher location; do not delay evacuation.\n" +
                "4. Exit through the marked door and report to the assembly point.\n\n" +
                "Prototype boundary: this is not connected to a real map, school navigation, or dynamic path planning.";
        }
    }

    private void BuildUI(Transform canvasTransform)
    {
        panel = CreatePanel(canvasTransform, "EmergencyNavigationPanel", Vector2.zero, Vector2.one, Navy);

        CreateText(panel.transform, "Title", 50, new Vector2(0.06f, 0.90f), new Vector2(0.94f, 0.97f), TextAlignmentOptions.Left, Color.white)
            .text = "Emergency AR Navigation";
        CreateText(panel.transform, "Subtitle", 25, new Vector2(0.06f, 0.84f), new Vector2(0.94f, 0.90f), TextAlignmentOptions.Left, CardWhite)
            .text = "Fixed-route prototype for fire source, extinguisher, safe exit, and evacuation path.";

        GameObject statusCard = CreatePanel(panel.transform, "StatusCard", new Vector2(0.06f, 0.73f), new Vector2(0.94f, 0.82f), DeepBlue);
        statusText = CreateText(statusCard.transform, "StatusText", 28, new Vector2(0.05f, 0.15f), new Vector2(0.62f, 0.85f), TextAlignmentOptions.Left, Color.white);
        Button toggleButton = CreateButton(statusCard.transform, "ToggleScenarioButton", "Switch Scenario", 23, new Vector2(0.66f, 0.22f), new Vector2(0.94f, 0.78f), Gold, TextDark);
        toggleButton.onClick.AddListener(ToggleScenario);

        GameObject pointsCard = CreatePanel(panel.transform, "PointsCard", new Vector2(0.06f, 0.45f), new Vector2(0.46f, 0.68f), CardWhite);
        pointText = CreateText(pointsCard.transform, "PointText", 24, new Vector2(0.07f, 0.08f), new Vector2(0.93f, 0.92f), TextAlignmentOptions.TopLeft, TextDark);

        GameObject routeCard = CreatePanel(panel.transform, "RouteCard", new Vector2(0.54f, 0.30f), new Vector2(0.94f, 0.68f), CardWhite);
        routeText = CreateText(routeCard.transform, "RouteText", 24, new Vector2(0.07f, 0.06f), new Vector2(0.93f, 0.94f), TextAlignmentOptions.TopLeft, TextDark);

        GameObject mapCard = CreatePanel(panel.transform, "MockMapCard", new Vector2(0.06f, 0.18f), new Vector2(0.46f, 0.40f), DeepBlue);
        CreateText(mapCard.transform, "MockMap", 23, new Vector2(0.08f, 0.12f), new Vector2(0.92f, 0.88f), TextAlignmentOptions.Center, CardWhite)
            .text = "Mock Lab Route\n\n[Bench A] -> [Door] -> [Exit]\n\nReplace with real floor plan after confirmation.";

        Button backButton = CreateButton(panel.transform, "BackHomeButton", "Back to Home", 30, new Vector2(0.18f, 0.06f), new Vector2(0.48f, 0.13f), Gold, TextDark);
        backButton.onClick.AddListener(() => Hide(true));

        Button arButton = CreateButton(panel.transform, "CloseToARButton", "Enter AR Training", 30, new Vector2(0.52f, 0.06f), new Vector2(0.82f, 0.13f), new Color(0.02f, 0.36f, 0.68f, 1f), Color.white);
        arButton.onClick.AddListener(() =>
        {
            Hide(false);
            if (recognitionManager != null)
            {
                recognitionManager.SetRecognitionPaused(false);
                recognitionManager.SetTargetInfoCardsSuppressed(false);
            }
        });

        Refresh();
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
        textRect.offsetMin = new Vector2(12f, 6f);
        textRect.offsetMax = new Vector2(-12f, -6f);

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
