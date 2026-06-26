using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class StableEquipmentLabelUI : MonoBehaviour
{
    public GameObject panel;
    public TMP_Text labelText;
    public Button button;

    private EquipmentData currentDeviceInfo;
    private RecognitionManager recognitionManager;

    private void OnEnable()
    {
        TrainingProgressManager.ProgressChanged += Refresh;
        LocalizationManager.LanguageChanged += Refresh;
    }

    private void OnDisable()
    {
        TrainingProgressManager.ProgressChanged -= Refresh;
        LocalizationManager.LanguageChanged -= Refresh;
    }

    public static StableEquipmentLabelUI CreateDefaultLabel()
    {
        EnsureEventSystem();

        GameObject root = new GameObject("StableEquipmentLabelUI");
        StableEquipmentLabelUI label = root.AddComponent<StableEquipmentLabelUI>();

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;

        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;

        root.AddComponent<GraphicRaycaster>();

        label.panel = LabSafetyUIFactory.Panel(
            root.transform,
            "EquipmentLabelPanel",
            new Vector2(0.16f, 0.115f),
            new Vector2(0.84f, 0.225f),
            new Color(0.02f, 0.12f, 0.26f, 0.92f)
        );

        label.button = label.panel.AddComponent<Button>();
        label.button.targetGraphic = label.panel.GetComponent<Image>();
        label.button.onClick.AddListener(label.OpenDetails);

        label.labelText = LabSafetyUIFactory.Text(
            label.panel.transform,
            "EquipmentLabelText",
            30,
            new Vector2(0.05f, 0.08f),
            new Vector2(0.95f, 0.92f),
            TextAlignmentOptions.Center,
            new Color(1f, 0.88f, 0.48f, 1f)
        );
        label.labelText.overflowMode = TextOverflowModes.Ellipsis;

        label.Hide();
        return label;
    }

    public void Show(EquipmentData deviceInfo, RecognitionManager manager)
    {
        currentDeviceInfo = deviceInfo;
        recognitionManager = manager;
        Refresh();

        if (panel != null)
        {
            panel.SetActive(true);
        }
    }

    public void Hide()
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    public void Refresh()
    {
        if (labelText == null || currentDeviceInfo == null)
        {
            return;
        }

        TrainingProgressManager progressManager = TrainingProgressManager.EnsureInstance();
        bool completed = progressManager.IsEquipmentCompleted(currentDeviceInfo.Id);
        int progressPercent = Mathf.RoundToInt(progressManager.GetEquipmentProgress(currentDeviceInfo.Id) * 100f);
        string riskLevel = string.IsNullOrWhiteSpace(currentDeviceInfo.riskLevel)
            ? "Unknown"
            : currentDeviceInfo.LocalizedRiskLevel;

        if (completed)
        {
            labelText.text = LocalizationManager.IsChinese
                ? $"{currentDeviceInfo.LocalizedDisplayName}  [已完成]\n进度：100%  |  风险：{riskLevel}"
                : $"{currentDeviceInfo.LocalizedDisplayName}  [DONE]\nProgress: 100%  |  Risk: {riskLevel}";
            labelText.color = Color.white;
            SetPanelColor(new Color(0.05f, 0.44f, 0.25f, 0.94f));
            return;
        }

        labelText.text = LocalizationManager.IsChinese
            ? $"{currentDeviceInfo.LocalizedDisplayName}\n进度：{progressPercent}%  |  风险：{riskLevel}"
            : $"{currentDeviceInfo.LocalizedDisplayName}\nProgress: {progressPercent}%  |  Risk: {riskLevel}";
        labelText.color = new Color(1f, 0.88f, 0.48f, 1f);
        SetPanelColor(new Color(0.02f, 0.12f, 0.26f, 0.92f));
    }

    private void OpenDetails()
    {
        if (recognitionManager == null)
        {
            recognitionManager = FindObjectOfType<RecognitionManager>();
        }

        recognitionManager?.ShowDeviceDetails(currentDeviceInfo);
    }

    private void SetPanelColor(Color color)
    {
        if (panel == null)
        {
            return;
        }

        Image image = panel.GetComponent<Image>();
        if (image != null)
        {
            image.color = color;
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
