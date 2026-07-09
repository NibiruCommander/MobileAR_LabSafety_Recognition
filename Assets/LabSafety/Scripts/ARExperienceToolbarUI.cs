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
    public static ARExperienceToolbarUI CreateDefault(RecognitionManager manager)
    {
        EnsureEventSystem();
        GameObject canvasObject = new GameObject("ARExperienceToolbarCanvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440f, 2560f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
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
        SetButtonState("ai", false);
        SetAIAvailable(activeMode == LabSafetyAppMode.ARTraining);
    }

    public void SetAIActive(bool active)
    {
        SetButtonState("ai", active);
    }

    private void Build(Transform parent)
    {
        panelRoot = LabSafetyUIFactory.Panel(parent, "ARExperienceToolbar", new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.105f), new Color(0.03f, 0.08f, 0.15f, 0.74f));
        LabSafetyUIFactory.AddSoftShadow(panelRoot, new Vector2(0f, -8f), 0.16f);

        AddButton("device", LocalizationManager.IsChinese ? "设备识别" : "Devices", new Vector2(0.02f, 0.16f), new Vector2(0.20f, 0.84f), () => recognitionManager?.EnterARTrainingMode());
        AddButton("ai", LocalizationManager.IsChinese ? "AI 导师" : "AI Tutor", new Vector2(0.215f, 0.16f), new Vector2(0.385f, 0.84f), () => recognitionManager?.ToggleAITutorPanel());
        AddButton("navigation", LocalizationManager.IsChinese ? "应急导航" : "Navigation", new Vector2(0.40f, 0.16f), new Vector2(0.585f, 0.84f), () => recognitionManager?.EnterEmergencyNavigationMode(null));
        AddButton("admission", LocalizationManager.IsChinese ? "安全准入" : "Admission", new Vector2(0.60f, 0.16f), new Vector2(0.785f, 0.84f), () => recognitionManager?.EnterAdmissionRouteMode());
        AddButton("home", "Home", new Vector2(0.80f, 0.16f), new Vector2(0.98f, 0.84f), () => recognitionManager?.EnterHomeMode());
    }

    private void AddButton(string key, string label, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction action)
    {
        Button button = LabSafetyUIFactory.Button(panelRoot.transform, "ARMode_" + key, label, 21, min, max, new Color(1f, 1f, 1f, 0.24f), Color.white);
        button.onClick.AddListener(action);
        modeButtons[key] = button;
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

    private void SetAIAvailable(bool available)
    {
        if (!modeButtons.TryGetValue("ai", out Button aiButton) || aiButton == null)
        {
            return;
        }

        aiButton.gameObject.SetActive(available);
        if (!available)
        {
            SetButtonState("ai", false);
        }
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
