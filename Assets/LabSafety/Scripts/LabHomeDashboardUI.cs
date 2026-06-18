using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class LabHomeDashboardUI : MonoBehaviour
{
    public SafetyContentManager safetyContentManager;
    public TrainingProgressManager progressManager;
    public RecognitionManager recognitionManager;
    public EmergencyNavigationDemoUI emergencyNavigationUI;
    public GameObject panel;
    public TMP_Text labText;
    public TMP_Text userText;
    public TMP_Text progressText;
    public Image progressFillImage;
    public TMP_Text tutorText;

    private static readonly Color Navy = new Color(0.015f, 0.055f, 0.13f, 0.97f);
    private static readonly Color DeepBlue = new Color(0.02f, 0.16f, 0.32f, 1f);
    private static readonly Color TechBlue = new Color(0.02f, 0.36f, 0.68f, 1f);
    private static readonly Color Gold = new Color(0.86f, 0.66f, 0.24f, 1f);
    private static readonly Color CardWhite = new Color(0.94f, 0.97f, 1f, 1f);
    private static readonly Color TextDark = new Color(0.04f, 0.08f, 0.13f, 1f);
    private static Sprite roundedSprite;

    public static LabHomeDashboardUI CreateDefaultDashboard()
    {
        EnsureEventSystem();

        GameObject canvasObject = new GameObject("LabHomeDashboardCanvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 160;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440f, 2560f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        LabHomeDashboardUI dashboard = canvasObject.AddComponent<LabHomeDashboardUI>();
        dashboard.BuildUI(canvasObject.transform);
        return dashboard;
    }

    private void Awake()
    {
        EnsureReferences();
    }

    private void OnEnable()
    {
        TrainingProgressManager.ProgressChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        TrainingProgressManager.ProgressChanged -= Refresh;
    }

    private void Start()
    {
        ShowHome();
    }

    public void ShowHome()
    {
        EnsureReferences();
        EnsureUIBuilt();

        if (panel != null)
        {
            panel.SetActive(true);
        }

        if (recognitionManager != null)
        {
            recognitionManager.SetRecognitionPaused(true);
            recognitionManager.SetTargetInfoCardsSuppressed(true);
        }

        Refresh();
    }

    public void HideHome()
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    private void StartARTraining()
    {
        HideHome();

        if (recognitionManager != null)
        {
            recognitionManager.SetRecognitionPaused(false);
            recognitionManager.SetTargetInfoCardsSuppressed(false);
        }
    }

    private void OpenEmergencyNavigation()
    {
        EnsureReferences();
        HideHome();

        if (emergencyNavigationUI == null)
        {
            emergencyNavigationUI = FindObjectOfType<EmergencyNavigationDemoUI>();
        }

        if (emergencyNavigationUI == null)
        {
            emergencyNavigationUI = EmergencyNavigationDemoUI.CreateDefaultNavigation();
        }

        emergencyNavigationUI.recognitionManager = recognitionManager;
        emergencyNavigationUI.Show(this);
    }

    private void RefreshTutorPrompt()
    {
        if (tutorText == null)
        {
            return;
        }

        tutorText.text =
            "AI Safety Tutor\n" +
            "Current mode: mock guidance.\n" +
            "Enter AR Training, select a recognized equipment, then ask context questions in the detail panel.";
    }

    public void Refresh()
    {
        EnsureReferences();

        if (safetyContentManager == null || progressManager == null)
        {
            return;
        }

        if (labText != null)
        {
            labText.text = safetyContentManager.laboratoryName;
        }

        if (userText != null)
        {
            userText.text = $"{safetyContentManager.studentDisplayName}\n{safetyContentManager.studentIdentifier}";
        }

        int completedCount = progressManager.GetOverallCompletedRequiredCount(safetyContentManager.equipments);
        int requiredCount = progressManager.GetOverallRequiredCount(safetyContentManager.equipments);
        float progress = requiredCount <= 0 ? 0f : completedCount / (float)requiredCount;
        int trackedEquipmentCount = requiredCount / TrainingProgressManager.RequiredItems.Length;

        if (progressText != null)
        {
            progressText.text =
                $"Training Progress: {Mathf.RoundToInt(progress * 100f)}%\n" +
                $"{completedCount}/{requiredCount} required items completed across {trackedEquipmentCount} active equipment records.";
        }

        if (progressFillImage != null)
        {
            RectTransform fillRect = progressFillImage.GetComponent<RectTransform>();
            fillRect.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
            fillRect.offsetMax = Vector2.zero;
        }

        RefreshTutorPrompt();
    }

    private void EnsureReferences()
    {
        if (safetyContentManager == null)
        {
            safetyContentManager = FindObjectOfType<SafetyContentManager>();
        }

        if (progressManager == null)
        {
            progressManager = TrainingProgressManager.EnsureInstance();
        }

        if (recognitionManager == null)
        {
            recognitionManager = FindObjectOfType<RecognitionManager>();
        }
    }

    private void BuildUI(Transform canvasTransform)
    {
        panel = CreatePanel(canvasTransform, "HomeDashboardPanel", Vector2.zero, Vector2.one, Navy);

        CreateText(panel.transform, "Title", 54, new Vector2(0.06f, 0.88f), new Vector2(0.94f, 0.96f), TextAlignmentOptions.Left, Color.white)
            .text = "AR Lab Safety Training";
        CreateText(panel.transform, "Subtitle", 27, new Vector2(0.06f, 0.82f), new Vector2(0.94f, 0.88f), TextAlignmentOptions.Left, CardWhite)
            .text = "Demo prototype: local data, mock login, mock AI tutor, and fixed emergency route.";

        GameObject labCard = CreatePanel(panel.transform, "LabCard", new Vector2(0.06f, 0.69f), new Vector2(0.94f, 0.80f), DeepBlue);
        CreateText(labCard.transform, "LabLabel", 22, new Vector2(0.04f, 0.58f), new Vector2(0.42f, 0.90f), TextAlignmentOptions.Left, Gold)
            .text = "Current Laboratory";
        labText = CreateText(labCard.transform, "LabName", 31, new Vector2(0.04f, 0.14f), new Vector2(0.64f, 0.58f), TextAlignmentOptions.Left, Color.white);
        Button labSelectButton = CreateButton(labCard.transform, "LabSelect", "Only One Lab", 22, new Vector2(0.68f, 0.24f), new Vector2(0.94f, 0.72f), Gold, TextDark);
        labSelectButton.interactable = false;

        GameObject userCard = CreatePanel(panel.transform, "UserCard", new Vector2(0.06f, 0.55f), new Vector2(0.46f, 0.66f), CardWhite);
        CreateText(userCard.transform, "UserLabel", 22, new Vector2(0.08f, 0.58f), new Vector2(0.92f, 0.88f), TextAlignmentOptions.Left, TechBlue)
            .text = "Mock User";
        userText = CreateText(userCard.transform, "UserText", 25, new Vector2(0.08f, 0.14f), new Vector2(0.92f, 0.58f), TextAlignmentOptions.Left, TextDark);

        GameObject progressCard = CreatePanel(panel.transform, "ProgressCard", new Vector2(0.54f, 0.55f), new Vector2(0.94f, 0.66f), CardWhite);
        progressText = CreateText(progressCard.transform, "ProgressText", 23, new Vector2(0.07f, 0.38f), new Vector2(0.93f, 0.88f), TextAlignmentOptions.Left, TextDark);
        GameObject progressBack = CreatePanel(progressCard.transform, "ProgressBack", new Vector2(0.07f, 0.14f), new Vector2(0.93f, 0.28f), new Color(0.82f, 0.87f, 0.92f, 1f));
        GameObject progressFill = CreatePanel(progressBack.transform, "ProgressFill", Vector2.zero, new Vector2(0.01f, 1f), Gold);
        progressFillImage = progressFill.GetComponent<Image>();

        Button arButton = CreateButton(panel.transform, "ARTrainingButton", "Enter AR Training", 32, new Vector2(0.06f, 0.40f), new Vector2(0.94f, 0.50f), TechBlue, Color.white);
        arButton.onClick.AddListener(StartARTraining);

        Button emergencyButton = CreateButton(panel.transform, "EmergencyNavigationButton", "Emergency AR Navigation", 32, new Vector2(0.06f, 0.28f), new Vector2(0.94f, 0.38f), new Color(0.72f, 0.18f, 0.18f, 1f), Color.white);
        emergencyButton.onClick.AddListener(OpenEmergencyNavigation);

        GameObject tutorCard = CreatePanel(panel.transform, "TutorCard", new Vector2(0.06f, 0.06f), new Vector2(0.58f, 0.22f), DeepBlue);
        tutorText = CreateText(tutorCard.transform, "TutorText", 22, new Vector2(0.06f, 0.22f), new Vector2(0.94f, 0.88f), TextAlignmentOptions.TopLeft, CardWhite);
        Button tutorButton = CreateButton(tutorCard.transform, "TutorPromptButton", "Tutor Hint", 20, new Vector2(0.62f, 0.08f), new Vector2(0.94f, 0.22f), Gold, TextDark);
        tutorButton.onClick.AddListener(RefreshTutorPrompt);

        GameObject noteCard = CreatePanel(panel.transform, "ScopeNote", new Vector2(0.62f, 0.06f), new Vector2(0.94f, 0.22f), CardWhite);
        CreateText(noteCard.transform, "ScopeNoteText", 21, new Vector2(0.07f, 0.12f), new Vector2(0.93f, 0.88f), TextAlignmentOptions.TopLeft, TextDark)
            .text = "Login, database, school navigation, and real AI API are intentionally mocked until mentor requirements are confirmed.";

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
