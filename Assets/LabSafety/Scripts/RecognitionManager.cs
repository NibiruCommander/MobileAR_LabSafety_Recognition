using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum LabSafetyAppMode
{
    Home,
    ARTraining,
    EmergencyNavigation
}

public class RecognitionManager : MonoBehaviour
{
    public SafetyContentManager safetyContentManager;
    public InfoOverlayUI infoOverlayUI;
    public SafetyDetailPanelUI detailPanelUI;
    public LabTrainingProgressHUD labTrainingProgressHUD;
    public LabHomeDashboardUI homeDashboardUI;
    public EmergencyNavigationDemoUI emergencyNavigationUI;
    public bool showScreenDebugOverlay;
    public bool showHomeDashboardOnStart = true;
    public bool recognitionPaused;
    public bool targetInfoCardsSuppressed;
    public string mockDeviceId = "centrifuge_01";
    public LabSafetyAppMode currentMode = LabSafetyAppMode.Home;

    private readonly HashSet<string> visibleTargets = new HashSet<string>();
    private EquipmentData currentDeviceInfo;

    private void Awake()
    {
        LocalizationManager.EnsureInstance();
        if (ShouldRedirectStartupToHomeScene())
        {
            LabSafetySceneFlow.LoadHome();
            enabled = false;
            return;
        }

        EnsureReferences();
    }

    private void Start()
    {
        ApplyPendingSceneMode();
    }

    public void OnTargetRecognized(string deviceId)
    {
        OnTargetRecognized(deviceId, deviceId);
    }

    public void OnTargetRecognized(string deviceId, string sourceTargetId)
    {
        EnsureReferences();

        if (recognitionPaused)
        {
            return;
        }

        if (safetyContentManager == null)
        {
            Debug.LogWarning("RecognitionManager is missing SafetyContentManager.");
            return;
        }

        EquipmentData deviceInfo = GetDeviceInfo(deviceId);

        if (deviceInfo == null)
        {
            Debug.LogWarning($"No safety information found for device ID: {deviceId}");
            if (showScreenDebugOverlay && infoOverlayUI != null)
            {
                infoOverlayUI.Hide();
            }

            return;
        }

        if (showScreenDebugOverlay && infoOverlayUI != null)
        {
            infoOverlayUI.Show(deviceInfo);
        }

        currentDeviceInfo = deviceInfo;
        visibleTargets.Add(sourceTargetId);
    }

    public void OnTargetLost()
    {
        OnTargetLost(mockDeviceId);
    }

    public void OnTargetLost(string sourceTargetId)
    {
        EnsureReferences();
        visibleTargets.Remove(sourceTargetId);

        if (visibleTargets.Count > 0)
        {
            if (showScreenDebugOverlay && infoOverlayUI != null && currentDeviceInfo != null)
            {
                infoOverlayUI.Show(currentDeviceInfo);
            }

            return;
        }

        if (showScreenDebugOverlay && infoOverlayUI != null)
        {
            infoOverlayUI.Hide();
        }
    }

    [ContextMenu("Mock Recognize Sample Device")]
    public void MockRecognizeSampleDevice()
    {
        OnTargetRecognized(mockDeviceId);
    }

    [ContextMenu("Mock Lose Target")]
    public void MockLoseTarget()
    {
        OnTargetLost();
    }

    public void OnTargetRecognizedByTargetName(string targetName)
    {
        OnTargetRecognizedByTargetName(targetName, targetName);
    }

    public void OnTargetRecognizedByTargetName(string targetName, string sourceTargetId)
    {
        EnsureReferences();

        if (recognitionPaused)
        {
            return;
        }

        EquipmentData equipmentData = GetEquipmentByTargetName(targetName);
        if (equipmentData == null)
        {
            Debug.LogWarning($"No equipment mapping found for Vuforia target: {targetName}");
            return;
        }

        OnTargetRecognized(equipmentData.Id, sourceTargetId);
    }

    public void ShowDeviceDetails(EquipmentData deviceInfo)
    {
        EnsureReferences();

        if (deviceInfo == null || currentMode != LabSafetyAppMode.ARTraining)
        {
            return;
        }

        if (detailPanelUI == null)
        {
            detailPanelUI = SafetyDetailPanelUI.CreateDefaultPanel();
        }

        currentDeviceInfo = deviceInfo;
        SetRecognitionPaused(true);
        SetTargetInfoCardsSuppressed(true);
        detailPanelUI.SetRecognitionManager(this);
        detailPanelUI.Show(deviceInfo);
    }

    public bool CanHandleNewRecognition()
    {
        return currentMode == LabSafetyAppMode.ARTraining && !recognitionPaused;
    }

    public void SetRecognitionPaused(bool paused)
    {
        recognitionPaused = paused;
    }

    public void OnDetailPanelClosed()
    {
        if (currentMode == LabSafetyAppMode.ARTraining)
        {
            SetRecognitionPaused(false);
            SetTargetInfoCardsSuppressed(false);
        }
        else
        {
            SetRecognitionPaused(true);
            SetTargetInfoCardsSuppressed(true);
        }
    }

    public void SetTargetInfoCardsSuppressed(bool suppressed)
    {
        targetInfoCardsSuppressed = suppressed;
        ARTargetInfoCard.SetGlobalSuppressed(suppressed);

        if (suppressed)
        {
            HideAllTargetInfoCards();
        }
    }

    public bool CanShowTargetInfoCards()
    {
        return currentMode == LabSafetyAppMode.ARTraining && !targetInfoCardsSuppressed && !ARTargetInfoCard.GlobalSuppressed;
    }

    public void EnterHomeMode()
    {
        if (LabSafetySceneFlow.IsHomeSceneAvailable() && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != LabSafetySceneFlow.HomeSceneName)
        {
            LabSafetySceneFlow.LoadHome();
            return;
        }

        EnsureReferences();
        currentMode = LabSafetyAppMode.Home;

        if (detailPanelUI != null)
        {
            detailPanelUI.HideForModeChange();
        }

        if (emergencyNavigationUI != null)
        {
            emergencyNavigationUI.Hide(false);
        }

        SetTrainingHudVisible(false);
        SetRecognitionPaused(true);
        SetTargetInfoCardsSuppressed(true);

        if (showScreenDebugOverlay && infoOverlayUI != null)
        {
            infoOverlayUI.Hide();
        }

        if (homeDashboardUI != null)
        {
            homeDashboardUI.ShowHome();
        }
    }

    public void EnterARTrainingMode()
    {
        EnsureReferences();
        currentMode = LabSafetyAppMode.ARTraining;
        LabSafetySceneFlow.ClearPendingMode();

        if (homeDashboardUI != null)
        {
            homeDashboardUI.HideHome();
        }

        if (emergencyNavigationUI != null)
        {
            emergencyNavigationUI.Hide(false);
        }

        SetTrainingHudVisible(true);
        SetRecognitionPaused(false);
        SetTargetInfoCardsSuppressed(false);

        if (labTrainingProgressHUD != null)
        {
            labTrainingProgressHUD.Refresh();
        }
    }

    public void EnterEmergencyNavigationMode(LabHomeDashboardUI dashboard)
    {
        EnsureReferences();
        currentMode = LabSafetyAppMode.EmergencyNavigation;
        LabSafetySceneFlow.ClearPendingMode();

        if (homeDashboardUI != null)
        {
            homeDashboardUI.HideHome();
        }

        if (detailPanelUI != null)
        {
            detailPanelUI.HideForModeChange();
        }

        if (emergencyNavigationUI == null)
        {
            emergencyNavigationUI = EmergencyNavigationDemoUI.CreateDefaultNavigation();
        }

        SetTrainingHudVisible(false);
        SetRecognitionPaused(true);
        SetTargetInfoCardsSuppressed(true);
        emergencyNavigationUI.recognitionManager = this;
        emergencyNavigationUI.Show(dashboard);
    }

    private void SetTrainingHudVisible(bool visible)
    {
        if (labTrainingProgressHUD == null)
        {
            return;
        }

        labTrainingProgressHUD.gameObject.SetActive(visible);
    }

    private void ApplyPendingSceneMode()
    {
        if (LabSafetySceneFlow.PendingMode == LabSafetyAppMode.EmergencyNavigation)
        {
            EnterEmergencyNavigationMode(homeDashboardUI);
            return;
        }

        if (LabSafetySceneFlow.PendingMode == LabSafetyAppMode.ARTraining)
        {
            EnterARTrainingMode();
        }
    }

    private bool ShouldRedirectStartupToHomeScene()
    {
        return showHomeDashboardOnStart
            && currentMode == LabSafetyAppMode.Home
            && LabSafetySceneFlow.PendingMode == LabSafetyAppMode.Home
            && LabSafetySceneFlow.IsHomeSceneAvailable()
            && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != LabSafetySceneFlow.HomeSceneName;
    }

    public void HideAllTargetInfoCards()
    {
        ARTargetInfoCard[] cards = FindObjectsOfType<ARTargetInfoCard>();
        foreach (ARTargetInfoCard card in cards)
        {
            card.Hide();
        }
    }

    private void EnsureReferences()
    {
        if (safetyContentManager == null)
        {
            safetyContentManager = GetComponent<SafetyContentManager>();
        }

        if (safetyContentManager == null)
        {
            safetyContentManager = FindObjectOfType<SafetyContentManager>();
        }

        if (showScreenDebugOverlay && infoOverlayUI == null)
        {
            infoOverlayUI = FindObjectOfType<InfoOverlayUI>();
        }

        if (showScreenDebugOverlay && infoOverlayUI == null)
        {
            infoOverlayUI = InfoOverlayUI.CreateDefaultOverlay();
        }

        if (detailPanelUI == null)
        {
            detailPanelUI = FindObjectOfType<SafetyDetailPanelUI>();
        }

        if (labTrainingProgressHUD == null)
        {
            labTrainingProgressHUD = FindObjectOfType<LabTrainingProgressHUD>();
        }

        if (labTrainingProgressHUD == null)
        {
            labTrainingProgressHUD = LabTrainingProgressHUD.CreateDefaultHUD();
        }

        if (labTrainingProgressHUD != null)
        {
            labTrainingProgressHUD.safetyContentManager = safetyContentManager;
            labTrainingProgressHUD.recognitionManager = this;
            labTrainingProgressHUD.gameObject.SetActive(currentMode == LabSafetyAppMode.ARTraining);
        }

        if (ShouldCreateHomeDashboard() && homeDashboardUI == null)
        {
            homeDashboardUI = FindObjectOfType<LabHomeDashboardUI>();
        }

        if (ShouldCreateHomeDashboard() && homeDashboardUI == null)
        {
            homeDashboardUI = LabHomeDashboardUI.CreateDefaultDashboard();
        }

        if (homeDashboardUI != null)
        {
            homeDashboardUI.safetyContentManager = safetyContentManager;
            homeDashboardUI.progressManager = TrainingProgressManager.EnsureInstance();
            homeDashboardUI.recognitionManager = this;
        }

        if (emergencyNavigationUI == null)
        {
            emergencyNavigationUI = FindObjectOfType<EmergencyNavigationDemoUI>();
        }

        if (emergencyNavigationUI != null)
        {
            emergencyNavigationUI.recognitionManager = this;
        }
    }

    private bool ShouldCreateHomeDashboard()
    {
        return showHomeDashboardOnStart
            && SceneManager.GetActiveScene().name == LabSafetySceneFlow.HomeSceneName;
    }

    public EquipmentData GetDeviceInfo(string deviceId)
    {
        EnsureReferences();

        if (safetyContentManager == null)
        {
            return null;
        }

        return safetyContentManager.GetDeviceInfo(deviceId);
    }

    public EquipmentData GetEquipmentByTargetName(string targetName)
    {
        EnsureReferences();

        if (safetyContentManager == null)
        {
            return null;
        }

        return safetyContentManager.GetEquipmentByTargetName(targetName);
    }
}
