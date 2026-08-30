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
    private const float ExitCheckpointRadius = 3.5f;
    private const float ExitBeaconCheckpointRadius = 4f;
    private const float ExitBeaconAnchorMappingRadius = 2.6f;
    private const float ExitBeaconConfirmationWindowSeconds = 2.5f;
    private const int RequiredExitBeaconSamples = 2;
    private readonly Dictionary<string, TMP_Text> checkpointStatusTexts = new Dictionary<string, TMP_Text>();
    private readonly Dictionary<string, int> exitBeaconSampleCounts = new Dictionary<string, int>();
    private readonly Dictionary<string, float> exitBeaconLastSeenTimes = new Dictionary<string, float>();
    private RectTransform progressFillRect;
    private bool scannerEventsSubscribed;
    private bool resumeScanningAfterPause;

    public static AdmissionRoutePanelUI CreateDefault()
    {
        EnsureEventSystem();
        GameObject canvasObject = new GameObject("AdmissionRouteCanvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 270;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        LabSafetyUIFactory.ConfigureMobileCanvasScaler(scaler);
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

    private void OnDestroy()
    {
        UnsubscribeScannerEvents();
        iosBeaconScannerController?.StopScanning();
        macBeaconScannerController?.StopScanning();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            resumeScanningAfterPause = panelRoot != null && panelRoot.activeSelf;
            if (resumeScanningAfterPause)
            {
                iosBeaconScannerController?.StopScanning();
                macBeaconScannerController?.StopScanning();
            }
            return;
        }

        if (resumeScanningAfterPause && panelRoot != null && panelRoot.activeSelf)
        {
            iosBeaconScannerController?.StartScanning();
            macBeaconScannerController?.StartScanning();
        }

        resumeScanningAfterPause = false;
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
        SubscribeScannerEvents();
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
        UnsubscribeScannerEvents();
        exitBeaconSampleCounts.Clear();
        exitBeaconLastSeenTimes.Clear();
        resumeScanningAfterPause = false;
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

    private void SubscribeScannerEvents()
    {
        if (scannerEventsSubscribed)
        {
            return;
        }

        if (iosBeaconScannerController != null)
        {
            iosBeaconScannerController.PayloadReceived += HandleBeaconPayload;
        }

        if (macBeaconScannerController != null)
        {
            macBeaconScannerController.PayloadReceived += HandleBeaconPayload;
        }

        scannerEventsSubscribed = true;
    }

    private void UnsubscribeScannerEvents()
    {
        if (!scannerEventsSubscribed)
        {
            return;
        }

        if (iosBeaconScannerController != null)
        {
            iosBeaconScannerController.PayloadReceived -= HandleBeaconPayload;
        }

        if (macBeaconScannerController != null)
        {
            macBeaconScannerController.PayloadReceived -= HandleBeaconPayload;
        }

        scannerEventsSubscribed = false;
    }

    private void HandleBeaconPayload(string json)
    {
        if (panelRoot == null || !panelRoot.activeSelf || string.IsNullOrWhiteSpace(json) ||
            admissionProgressManager == null || !AppSessionManager.CanRecordProgress())
        {
            return;
        }

        BeaconLocalizationPayload payload;
        try
        {
            payload = JsonUtility.FromJson<BeaconLocalizationPayload>(json);
        }
        catch (Exception)
        {
            return;
        }

        if (payload?.readings == null)
        {
            return;
        }

        foreach (BeaconReadingPayload reading in payload.readings)
        {
            if (!TryResolveExitBeaconReading(reading, out string checkpointId, out float distanceMeters) ||
                admissionProgressManager.IsCheckpointCompleted(checkpointId))
            {
                continue;
            }

            if (distanceMeters > ExitBeaconCheckpointRadius)
            {
                ResetExitBeaconConfirmation(checkpointId);
                continue;
            }

            float now = Time.realtimeSinceStartup;
            bool withinConfirmationWindow = exitBeaconLastSeenTimes.TryGetValue(checkpointId, out float lastSeen) &&
                                            now - lastSeen <= ExitBeaconConfirmationWindowSeconds;
            int samples = withinConfirmationWindow && exitBeaconSampleCounts.TryGetValue(checkpointId, out int previousSamples)
                ? previousSamples + 1
                : 1;
            exitBeaconSampleCounts[checkpointId] = samples;
            exitBeaconLastSeenTimes[checkpointId] = now;

            if (samples >= RequiredExitBeaconSamples && admissionProgressManager.ReportAdmissionCheckpointDetected(checkpointId))
            {
                ResetExitBeaconConfirmation(checkpointId);
            }
        }
    }

    private bool TryResolveExitBeaconReading(BeaconReadingPayload reading, out string checkpointId, out float distanceMeters)
    {
        checkpointId = string.Empty;
        distanceMeters = float.PositiveInfinity;
        if (reading == null || reading.rssi >= 0f || beaconLocalizationBridge == null || mapData == null)
        {
            return false;
        }

        string beaconKey = BuildBeaconKey(reading);
        BeaconAnchorDefinition anchor = beaconLocalizationBridge.beaconAnchors?.FirstOrDefault(candidate =>
            candidate != null && string.Equals(NormalizeBeaconKey(candidate.beaconId), beaconKey, StringComparison.OrdinalIgnoreCase));
        if (anchor == null || !TryGetAnchorPosition(anchor, out Vector2 anchorPosition))
        {
            return false;
        }

        float nearestExitDistance = float.PositiveInfinity;
        foreach (string exitId in AdmissionProgressManager.RequiredExitCheckpoints)
        {
            LabNode exitNode = mapData.GetNode(exitId);
            if (exitNode == null)
            {
                continue;
            }

            float anchorToExit = Vector2.Distance(anchorPosition, exitNode.mapPosition);
            if (anchorToExit < nearestExitDistance)
            {
                nearestExitDistance = anchorToExit;
                checkpointId = exitId;
            }
        }

        if (string.IsNullOrWhiteSpace(checkpointId) || nearestExitDistance > ExitBeaconAnchorMappingRadius)
        {
            checkpointId = string.Empty;
            return false;
        }

        float calibratedDistance = EstimateBeaconDistanceMeters(reading.rssi, anchor);
        distanceMeters = reading.distanceMeters > 0f
            ? Mathf.Min(reading.distanceMeters, calibratedDistance)
            : calibratedDistance;
        return true;
    }

    private bool TryGetAnchorPosition(BeaconAnchorDefinition anchor, out Vector2 position)
    {
        position = Vector2.zero;
        if (anchor.hasMapPosition)
        {
            position = anchor.mapPosition;
            return true;
        }

        LabNode node = mapData.GetNode(anchor.nodeId);
        if (node == null)
        {
            return false;
        }

        position = node.mapPosition;
        return true;
    }

    private static float EstimateBeaconDistanceMeters(float rssi, BeaconAnchorDefinition anchor)
    {
        float referenceRssi = anchor.referenceRssiAtOneMeter < 0f ? anchor.referenceRssiAtOneMeter : -59f;
        float exponent = Mathf.Clamp(anchor.pathLossExponent, 1.2f, 4f);
        return Mathf.Clamp(Mathf.Pow(10f, (referenceRssi - rssi) / (10f * exponent)), 0.2f, 30f);
    }

    private static string BuildBeaconKey(BeaconReadingPayload reading)
    {
        if (!string.IsNullOrWhiteSpace(reading.beaconId))
        {
            return NormalizeBeaconKey(reading.beaconId);
        }

        string uuid = !string.IsNullOrWhiteSpace(reading.uuid) ? reading.uuid : reading.proximityUuid;
        return string.IsNullOrWhiteSpace(uuid)
            ? string.Empty
            : NormalizeBeaconKey($"{uuid}-{reading.major}-{reading.minor}");
    }

    private static string NormalizeBeaconKey(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToLowerInvariant();
    }

    private void ResetExitBeaconConfirmation(string checkpointId)
    {
        exitBeaconSampleCounts.Remove(checkpointId);
        exitBeaconLastSeenTimes.Remove(checkpointId);
    }

    private void Build(Transform parent)
    {
        panelRoot = LabSafetyUIFactory.Panel(parent, "AdmissionRoutePanel", Vector2.zero, Vector2.one, Color.clear);
        panelRoot.GetComponent<Image>().raycastTarget = false;

        GameObject card = LabSafetyUIFactory.Panel(panelRoot.transform, "AdmissionGlassPanel", new Vector2(0.04f, 0.59f), new Vector2(0.56f, 0.92f), new Color(0.05f, 0.09f, 0.15f, 0.66f));
        LabSafetyUIFactory.AddSoftShadow(card, new Vector2(0f, -10f), 0.18f);
        Outline outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, 0.28f);
        outline.effectDistance = new Vector2(2f, -2f);

        TMP_Text title = LabSafetyUIFactory.Text(card.transform, "AdmissionTitle", LabSafetyTextRole.CardTitle, new Vector2(0.07f, 0.82f), new Vector2(0.93f, 0.96f), TextAlignmentOptions.Left, Color.white, true);
        title.enableAutoSizing = true;
        title.fontSizeMin = 36f;
        title.fontSizeMax = 44f;
        title.fontStyle = FontStyles.Bold;
        title.text = LocalizationManager.IsChinese ? "实验室准入进度" : "Admission Progress";

        statusText = LabSafetyUIFactory.Text(card.transform, "AdmissionStatus", LabSafetyTextRole.Body, new Vector2(0.07f, 0.71f), new Vector2(0.93f, 0.82f), TextAlignmentOptions.Left, new Color(0.84f, 0.90f, 1f, 1f), true);
        statusText.enableAutoSizing = true;
        statusText.fontSizeMin = 30f;
        statusText.fontSizeMax = 36f;
        statusText.fontStyle = FontStyles.Bold;
        GameObject progressBack = LabSafetyUIFactory.Panel(card.transform, "AdmissionProgressBack", new Vector2(0.07f, 0.65f), new Vector2(0.93f, 0.70f), new Color(1f, 1f, 1f, 0.20f));
        GameObject progressFill = LabSafetyUIFactory.Panel(progressBack.transform, "AdmissionProgressFill", new Vector2(0.012f, 0.16f), new Vector2(0.02f, 0.84f), new Color(0.58f, 0.78f, 1f, 0.96f));
        progressFillImage = progressFill.GetComponent<Image>();
        progressFillRect = progressFill.GetComponent<RectTransform>();

        CreateCheckRow(card.transform, "Exam", LocalizationManager.IsChinese ? "通识考试" : "General Exam", "exam", 0.54f, 0.63f);
        CreateCheckRow(card.transform, "FirstAid", LocalizationManager.IsChinese ? "急救箱" : "First Aid", AdmissionProgressManager.FirstAidCheckpoint, 0.44f, 0.53f);
        CreateCheckRow(card.transform, "Extinguisher1", LocalizationManager.IsChinese ? "灭火器 1" : "Extinguisher 1", AdmissionProgressManager.FireExtinguisherOneCheckpoint, 0.34f, 0.43f);
        CreateCheckRow(card.transform, "Extinguisher2", LocalizationManager.IsChinese ? "灭火器 2" : "Extinguisher 2", AdmissionProgressManager.FireExtinguisherTwoCheckpoint, 0.24f, 0.33f);
        CreateCheckRow(card.transform, "SafetyExit1", LocalizationManager.IsChinese ? "安全出口一" : "Safety Exit 1", AdmissionProgressManager.SafetyExitOne, 0.14f, 0.23f);
        CreateCheckRow(card.transform, "SafetyExit2", LocalizationManager.IsChinese ? "安全出口二" : "Safety Exit 2", AdmissionProgressManager.SafetyExitTwo, 0.04f, 0.13f);
    }

    private void CreateCheckRow(Transform parent, string name, string label, string key, float yMin, float yMax)
    {
        GameObject row = LabSafetyUIFactory.Panel(parent, "AdmissionRow" + name, new Vector2(0.07f, yMin), new Vector2(0.93f, yMax), new Color(1f, 1f, 1f, 0.16f));
        TMP_Text labelText = LabSafetyUIFactory.Text(row.transform, name + "Label", LabSafetyTextRole.Body, new Vector2(0.07f, 0.08f), new Vector2(0.70f, 0.92f), TextAlignmentOptions.Left, Color.white, true);
        labelText.text = label;
        labelText.enableAutoSizing = true;
        labelText.fontSizeMin = 30f;
        labelText.fontSizeMax = 36f;
        labelText.fontStyle = FontStyles.Bold;
        TMP_Text status = LabSafetyUIFactory.Text(row.transform, name + "Status", LabSafetyTextRole.Secondary, new Vector2(0.68f, 0.08f), new Vector2(0.95f, 0.92f), TextAlignmentOptions.Right, new Color(0.84f, 0.90f, 1f, 1f), true);
        status.enableAutoSizing = true;
        status.fontSizeMin = 28f;
        status.fontSizeMax = 32f;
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
            ? (LocalizationManager.IsChinese ? "定位完成" : "Located")
            : (LocalizationManager.IsChinese ? "等待定位" : "Waiting for location");
        statusText.text = LocalizationManager.IsChinese
            ? $"完成度 {Mathf.RoundToInt(admissionProgressManager.GetAdmissionCompletionPercent())}% · {localizationStatus}"
            : $"{Mathf.RoundToInt(admissionProgressManager.GetAdmissionCompletionPercent())}% · {localizationStatus}";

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
