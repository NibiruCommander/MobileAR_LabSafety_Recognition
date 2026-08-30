using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ARExperienceToolbarUI : MonoBehaviour
{
    public RecognitionManager recognitionManager;
    public GameObject panelRoot;

    private readonly Dictionary<string, Button> modeButtons = new Dictionary<string, Button>();

    private void OnEnable()
    {
        LocalizationManager.LanguageChanged -= RefreshLocalizedLabels;
        LocalizationManager.LanguageChanged += RefreshLocalizedLabels;
        RefreshLocalizedLabels();
    }

    private void OnDisable()
    {
        LocalizationManager.LanguageChanged -= RefreshLocalizedLabels;
    }

    public static ARExperienceToolbarUI CreateDefault(RecognitionManager manager)
    {
        EnsureEventSystem();
        GameObject canvasObject = new GameObject("ARExperienceToolbarCanvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        LabSafetyUIFactory.ConfigureMobileCanvasScaler(scaler);
        canvasObject.AddComponent<GraphicRaycaster>();

        ARExperienceToolbarUI ui = canvasObject.AddComponent<ARExperienceToolbarUI>();
        ui.recognitionManager = manager;
        ui.Build(canvasObject.transform);
        ui.Hide();
        return ui;
    }

    public void Show(RecognitionManager manager, LabSafetyAppMode activeMode)
    {
        recognitionManager = manager != null ? manager : recognitionManager;
        if (panelRoot == null)
        {
            Build(transform);
        }

        panelRoot.SetActive(true);
        SetMode(activeMode);
    }

    public void Hide()
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    public void SetMode(LabSafetyAppMode activeMode)
    {
        SetButtonState("device", activeMode == LabSafetyAppMode.ARTraining);
        SetButtonState("navigation", activeMode == LabSafetyAppMode.EmergencyNavigation);
        SetButtonState("admission", activeMode == LabSafetyAppMode.AdmissionRoute);
    }

    public void SetAIActive(bool active)
    {
    }

    private void Build(Transform parent)
    {
        panelRoot = LabSafetyUIFactory.Panel(parent, "ARExperienceToolbar", new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.12f), LabSafetyUIFactory.GlassPanel);
        LabSafetyUIFactory.AddSoftShadow(panelRoot, new Vector2(0f, -8f), 0.16f);
        Outline outline = panelRoot.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, 0.16f);
        outline.effectDistance = new Vector2(2f, -2f);

        AddButton("home", LocalizationManager.T("common.home"), new Vector2(0.02f, 0.14f), new Vector2(0.22f, 0.86f), () => recognitionManager?.EnterHomeMode());
        AddButton("device", LocalizationManager.IsChinese ? "设备识别" : "Devices", new Vector2(0.24f, 0.14f), new Vector2(0.46f, 0.86f), () => recognitionManager?.EnterARTrainingMode());
        AddButton("navigation", LocalizationManager.IsChinese ? "应急导航" : "Navigation", new Vector2(0.48f, 0.14f), new Vector2(0.72f, 0.86f), () => recognitionManager?.EnterEmergencyNavigationMode(null));
        AddButton("admission", LocalizationManager.IsChinese ? "安全准入" : "Admission", new Vector2(0.74f, 0.14f), new Vector2(0.98f, 0.86f), () => recognitionManager?.EnterAdmissionRouteMode());
        RefreshLocalizedLabels();
    }

    private void AddButton(string key, string label, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction action)
    {
        Button button = LabSafetyUIFactory.Button(panelRoot.transform, "ARMode_" + key, label, LabSafetyTextRole.Button, min, max, LabSafetyUIFactory.GlassButton, Color.white, true);
        button.onClick.AddListener(action);
        modeButtons[key] = button;
    }

    private void RefreshLocalizedLabels()
    {
        SetButtonLabel("home", LocalizationManager.T("common.home"));
        SetButtonLabel("device", LocalizationManager.IsChinese ? "设备识别" : "Devices");
        SetButtonLabel("navigation", LocalizationManager.IsChinese ? "应急导航" : "Navigation");
        SetButtonLabel("admission", LocalizationManager.IsChinese ? "安全准入" : "Admission");
    }

    private void SetButtonLabel(string key, string label)
    {
        if (!modeButtons.TryGetValue(key, out Button button) || button == null)
        {
            return;
        }

        TMP_Text text = button.GetComponentInChildren<TMP_Text>();
        if (text != null)
        {
            text.text = label;
            LabSafetyUIFactory.ApplyTypography(text, LabSafetyTextRole.Button);
        }
    }

    private void SetButtonState(string key, bool active)
    {
        if (!modeButtons.TryGetValue(key, out Button button) || button == null)
        {
            return;
        }

        Color background = active ? new Color(1f, 1f, 1f, 0.86f) : new Color(1f, 1f, 1f, 0.20f);
        Color foreground = active ? LabSafetyUIFactory.TextDark : Color.white;
        Image image = button.targetGraphic as Image;
        if (image != null)
        {
            image.color = background;
        }

        TMP_Text text = button.GetComponentInChildren<TMP_Text>();
        if (text != null)
        {
            text.color = foreground;
        }

        LabSafetyUIFactory.ApplyButtonColors(button, background);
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
