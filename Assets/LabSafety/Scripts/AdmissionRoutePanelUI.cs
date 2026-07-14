using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class AdmissionRoutePanelUI : MonoBehaviour
{
    public RecognitionManager recognitionManager;
    public AdmissionProgressManager admissionProgressManager;
    public LabMapData mapData;
    public UserPoseProvider userPoseProvider;
    public BeaconLocalizationBridge beaconLocalizationBridge;
    public IosBeaconScannerController iosBeaconScannerController;
    public MacBeaconScannerController macBeaconScannerController;
    public GameObject panelRoot;
    public TMP_Text statusText;
    public TMP_Text checklistText;
    public Image progressFillImage;

    private const float FacilityCheckpointRadius = 1.3f;
    private const float ExitCheckpointRadius = 2.2f;
    private readonly Dictionary<string, TMP_Text> checkpointStatusTexts = new Dictionary<string, TMP_Text>();
    private RectTransform progressFillRect;

    public static AdmissionRoutePanelUI CreateDefault()
    {
        EnsureEventSystem();
        GameObject canvasObject = new GameObject("AdmissionRouteCanvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 270;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440f, 2560f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();

        AdmissionRoutePanelUI ui = canvasObject.AddComponent<AdmissionRoutePanelUI>();
        ui.EnsureControllers();
        ui.Build(canvasObject.transform);
        ui.Hide();
        return ui;
    }

    private void OnEnable()
    {
        AdmissionProgressManager.AdmissionProgressChanged += Refresh;
    }

    private void OnDisable()
    {
        AdmissionProgressManager.AdmissionProgressChanged -= Refresh;
    }

    private void Update()
    {
        if (panelRoot == null || !panelRoot.activeSelf)
        {
            return;
        }

        CheckLocalizedCheckpointProximity(AdmissionProgressManager.RequiredFacilityCheckpoints, FacilityCheckpointRadius);
        CheckLocalizedCheckpointProximity(AdmissionProgressManager.RequiredExitCheckpoints, ExitCheckpointRadius);
    }

    public void Show(RecognitionManager manager)
    {
        recognitionManager = manager != null ? manager : recognitionManager;
        EnsureControllers();
        if (panelRoot == null)
        {
            Build(transform);
        }

        panelRoot.SetActive(true);
        iosBeaconScannerController.StartScanning();
        macBeaconScannerController.StartScanning();
        Refresh();
    }

    public void Hide()
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }

        iosBeaconScannerController?.StopScanning();
        macBeaconScannerController?.StopScanning();
    }

    private void EnsureControllers()
    {
        admissionProgressManager = admissionProgressManager != null ? admissionProgressManager : AdmissionProgressManager.EnsureInstance();
        mapData = mapData != null ? mapData : LabMapJsonLoader.LoadDefaultMap();
        mapData = mapData != null ? mapData : LabMapData.CreateRuntimeMock();
        userPoseProvider = userPoseProvider != null ? userPoseProvider : gameObject.GetComponent<UserPoseProvider>() ?? gameObject.AddComponent<UserPoseProvider>();
        beaconLocalizationBridge = beaconLocalizationBridge != null ? beaconLocalizationBridge : gameObject.GetComponent<BeaconLocalizationBridge>() ?? gameObject.AddComponent<BeaconLocalizationBridge>();
        iosBeaconScannerController = iosBeaconScannerController != null ? iosBeaconScannerController : gameObject.GetComponent<IosBeaconScannerController>() ?? gameObject.AddComponent<IosBeaconScannerController>();
        macBeaconScannerController = macBeaconScannerController != null ? macBeaconScannerController : gameObject.GetComponent<MacBeaconScannerController>() ?? gameObject.AddComponent<MacBeaconScannerController>();

        userPoseProvider.Initialize(mapData);
        beaconLocalizationBridge.Initialize(userPoseProvider, mapData);
        iosBeaconScannerController.Initialize(beaconLocalizationBridge);
        macBeaconScannerController.Initialize(beaconLocalizationBridge);
    }

    private void Build(Transform parent)
    {
        panelRoot = LabSafetyUIFactory.Panel(parent, "AdmissionRoutePanel", Vector2.zero, Vector2.one, Color.clear);
        panelRoot.GetComponent<Image>().raycastTarget = false;

        GameObject card = LabSafetyUIFactory.Panel(panelRoot.transform, "AdmissionGlassPanel", new Vector2(0.04f, 0.54f), new Vector2(0.48f, 0.90f), new Color(0.05f, 0.09f, 0.15f, 0.66f));
        LabSafetyUIFactory.AddSoftShadow(card, new Vector2(0f, -10f), 0.18f);
        Outline outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, 0.28f);
        outline.effectDistance = new Vector2(2f, -2f);

        TMP_Text title = LabSafetyUIFactory.Text(card.transform, "AdmissionTitle", 38, new Vector2(0.07f, 0.84f), new Vector2(0.93f, 0.96f), TextAlignmentOptions.Left, Color.white);
        title.enableAutoSizing = true;
        title.fontSizeMin = 30f;
        title.fontSizeMax = 38f;
        title.fontStyle = FontStyles.Bold;
        title.text = LocalizationManager.IsChinese ? "实验室准入进度" : "Admission Progress";

        statusText = LabSafetyUIFactory.Text(card.transform, "AdmissionStatus", 30, new Vector2(0.07f, 0.75f), new Vector2(0.93f, 0.84f), TextAlignmentOptions.Left, new Color(0.84f, 0.90f, 1f, 1f));
        statusText.enableAutoSizing = true;
        statusText.fontSizeMin = 23f;
        statusText.fontSizeMax = 30f;
        statusText.fontStyle = FontStyles.Bold;
        GameObject progressBack = LabSafetyUIFactory.Panel(card.transform, "AdmissionProgressBack", new Vector2(0.07f, 0.695f), new Vector2(0.93f, 0.745f), new Color(1f, 1f, 1f, 0.20f));
        GameObject progressFill = LabSafetyUIFactory.Panel(progressBack.transform, "AdmissionProgressFill", new Vector2(0.012f, 0.16f), new Vector2(0.02f, 0.84f), new Color(0.58f, 0.78f, 1f, 0.96f));
        progressFillImage = progressFill.GetComponent<Image>();
        progressFillRect = progressFill.GetComponent<RectTransform>();

        CreateCheckRow(card.transform, "Exam", LocalizationManager.IsChinese ? "通识考试" : "General Exam", "exam", 0.61f, 0.685f);
        CreateCheckRow(card.transform, "FirstAid", LocalizationManager.IsChinese ? "急救箱" : "First Aid", AdmissionProgressManager.FirstAidCheckpoint, 0.515f, 0.59f);
        CreateCheckRow(card.transform, "Extinguisher1", LocalizationManager.IsChinese ? "灭火器 1" : "Extinguisher 1", AdmissionProgressManager.FireExtinguisherOneCheckpoint, 0.42f, 0.495f);
        CreateCheckRow(card.transform, "Extinguisher2", LocalizationManager.IsChinese ? "灭火器 2" : "Extinguisher 2", AdmissionProgressManager.FireExtinguisherTwoCheckpoint, 0.325f, 0.40f);
        CreateCheckRow(card.transform, "SafetyExit1", LocalizationManager.IsChinese ? "安全出口一" : "Safety Exit 1", AdmissionProgressManager.SafetyExitOne, 0.23f, 0.305f);
        CreateCheckRow(card.transform, "SafetyExit2", LocalizationManager.IsChinese ? "安全出口二" : "Safety Exit 2", AdmissionProgressManager.SafetyExitTwo, 0.135f, 0.21f);
    }

    private void CreateCheckRow(Transform parent, string name, string label, string key, float yMin, float yMax)
    {
        GameObject row = LabSafetyUIFactory.Panel(parent, "AdmissionRow" + name, new Vector2(0.07f, yMin), new Vector2(0.93f, yMax), new Color(1f, 1f, 1f, 0.16f));
        TMP_Text labelText = LabSafetyUIFactory.Text(row.transform, name + "Label", 30, new Vector2(0.07f, 0.12f), new Vector2(0.70f, 0.88f), TextAlignmentOptions.Left, Color.white);
        labelText.text = label;
        labelText.enableAutoSizing = true;
        labelText.fontSizeMin = 23f;
        labelText.fontSizeMax = 30f;
        labelText.fontStyle = FontStyles.Bold;
        TMP_Text status = LabSafetyUIFactory.Text(row.transform, name + "Status", 26, new Vector2(0.68f, 0.12f), new Vector2(0.95f, 0.88f), TextAlignmentOptions.Right, new Color(0.84f, 0.90f, 1f, 1f));
        status.enableAutoSizing = true;
        status.fontSizeMin = 20f;
        status.fontSizeMax = 26f;
        status.fontStyle = FontStyles.Bold;
        checkpointStatusTexts[key] = status;
    }

    private static void ConfigureButtonText(Button button, float minimum, float maximum)
    {
        TMP_Text text = button != null ? button.GetComponentInChildren<TMP_Text>() : null;
        if (text == null)
        {
            return;
        }

        text.enableAutoSizing = true;
        text.fontSizeMin = minimum;
        text.fontSizeMax = maximum;
        text.fontStyle = FontStyles.Bold;
        text.overflowMode = TextOverflowModes.Ellipsis;
    }

    private void CheckLocalizedCheckpointProximity(IEnumerable<string> checkpointIds, float radiusMeters)
    {
        if (mapData == null || userPoseProvider == null || !userPoseProvider.HasLocalizedPosition)
        {
            return;
        }

        foreach (string checkpointId in checkpointIds)
        {
            EmergencyPoint point = FindEmergencyPoint(checkpointId);
            LabNode node = point != null ? mapData.GetNode(point.nodeId) : null;
            if (node != null && Vector2.Distance(userPoseProvider.CurrentMapPosition, node.mapPosition) <= radiusMeters)
            {
                admissionProgressManager.ReportAdmissionCheckpointDetected(checkpointId);
            }
        }
    }

    private EmergencyPoint FindEmergencyPoint(string pointId)
    {
        if (mapData == null || mapData.emergencyPoints == null)
        {
            return null;
        }

        string normalized = AdmissionProgressManager.NormalizePointId(pointId);
        EmergencyPoint exact = mapData.emergencyPoints.FirstOrDefault(point => point != null && point.id == normalized);
        if (exact != null)
        {
            return exact;
        }

        if (normalized == AdmissionProgressManager.FirstAidCheckpoint)
        {
            return mapData.emergencyPoints.FirstOrDefault(point => point != null && point.pointType == EmergencyPointType.FirstAidKit);
        }

        if (normalized == AdmissionProgressManager.FireExtinguisherOneCheckpoint || normalized == AdmissionProgressManager.FireExtinguisherTwoCheckpoint)
        {
            EmergencyPoint[] extinguishers = mapData.emergencyPoints.Where(point => point != null && point.pointType == EmergencyPointType.FireExtinguisher).ToArray();
            return normalized == AdmissionProgressManager.FireExtinguisherTwoCheckpoint && extinguishers.Length > 1 ? extinguishers[1] : extinguishers.FirstOrDefault();
        }

        return mapData.emergencyPoints.FirstOrDefault(point => point != null && point.pointType == EmergencyPointType.Exit);
    }

    private void Refresh()
    {
        if (admissionProgressManager == null)
        {
            return;
        }

        string localizationStatus = userPoseProvider != null && userPoseProvider.HasLocalizedPosition
            ? (LocalizationManager.IsChinese ? "靠近设施或出口会自动打卡" : "Near checkpoints will auto-complete")
            : (LocalizationManager.IsChinese ? "等待蓝牙/地图定位" : "Waiting for BLE/map localization");
        statusText.text = LocalizationManager.IsChinese
            ? $"完成度 {Mathf.RoundToInt(admissionProgressManager.GetAdmissionCompletionPercent())}%  {localizationStatus}"
            : $"{Mathf.RoundToInt(admissionProgressManager.GetAdmissionCompletionPercent())}%  {localizationStatus}";

        SetRowStatus("exam", admissionProgressManager.GeneralExamPassed);
        SetRowStatus(AdmissionProgressManager.FirstAidCheckpoint, admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.FirstAidCheckpoint));
        SetRowStatus(AdmissionProgressManager.FireExtinguisherOneCheckpoint, admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.FireExtinguisherOneCheckpoint));
        SetRowStatus(AdmissionProgressManager.FireExtinguisherTwoCheckpoint, admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.FireExtinguisherTwoCheckpoint));
        SetRowStatus(AdmissionProgressManager.SafetyExitOne, admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.SafetyExitOne));
        SetRowStatus(AdmissionProgressManager.SafetyExitTwo, admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.SafetyExitTwo));

        if (progressFillImage != null)
        {
            progressFillRect = progressFillImage.GetComponent<RectTransform>();
            float progress = Mathf.Clamp01(admissionProgressManager.GetAdmissionCompletionPercent() / 100f);
            LabSafetyUIAnimator.AnimateFill(this, progressFillRect, progress, 0.24f);
        }
    }

    private void SetRowStatus(string key, bool done)
    {
        if (!checkpointStatusTexts.TryGetValue(key, out TMP_Text text) || text == null)
        {
            return;
        }

        text.text = done
            ? (LocalizationManager.IsChinese ? "完成" : "Done")
            : (LocalizationManager.IsChinese ? "待完成" : "Pending");
        text.color = done ? new Color(0.58f, 0.95f, 0.88f, 1f) : new Color(0.84f, 0.90f, 1f, 1f);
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
