using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum LabSafetyAppMode
{
    Home,
    ARTraining,
    EmergencyNavigation,
    AdmissionRoute
}

public class RecognitionManager : MonoBehaviour
{
    public SafetyContentManager safetyContentManager;
    public VuforiaDatabaseTargetLoader vuforiaDatabaseTargetLoader;
    public InfoOverlayUI infoOverlayUI;
    public SafetyDetailPanelUI detailPanelUI;
    public LabTrainingProgressHUD labTrainingProgressHUD;
    public LabHomeDashboardUI homeDashboardUI;
    public EmergencyNavigationDemoUI emergencyNavigationUI;
    public AdmissionRoutePanelUI admissionRoutePanelUI;
    public ARExperienceToolbarUI arExperienceToolbarUI;
    public AITutorPanelUI aiTutorPanelUI;
    public bool showScreenDebugOverlay;
    public bool showHomeDashboardOnStart = true;
    public bool recognitionPaused;
    public bool targetInfoCardsSuppressed;
    public string mockDeviceId = "centrifuge_01";
    public LabSafetyAppMode currentMode = LabSafetyAppMode.Home;

    private readonly HashSet<string> visibleTargets = new HashSet<string>();
    private readonly Dictionary<string, string> visibleTargetEquipmentBySource = new Dictionary<string, string>();
    private readonly Dictionary<string, string> activeLabelSourceByEquipment = new Dictionary<string, string>();
    private EquipmentData currentDeviceInfo;
    private bool restoreDetailPanelAfterAITutor;
    public EquipmentData CurrentDeviceInfo => currentDeviceInfo;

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

        if (currentMode == LabSafetyAppMode.AdmissionRoute)
        {
            ReportAdmissionCheckpointDetected(sourceTargetId);
            ReportAdmissionCheckpointDetected(deviceId);
            return;
        }

        EquipmentData deviceInfo = GetDeviceInfo(deviceId);

        if (deviceInfo == null)
        {
            if (currentMode == LabSafetyAppMode.AdmissionRoute && ReportAdmissionCheckpointDetected(sourceTargetId))
            {
                return;
            }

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
        if (string.IsNullOrWhiteSpace(sourceTargetId))
        {
            sourceTargetId = deviceInfo.Id;
        }

        visibleTargets.Add(sourceTargetId);
        visibleTargetEquipmentBySource[sourceTargetId] = deviceInfo.Id;
        EnsureActiveLabelSource(deviceInfo.Id, sourceTargetId);
    }

    public void OnTargetLost()
    {
        OnTargetLost(mockDeviceId);
    }

    public void OnTargetLost(string sourceTargetId)
    {
        EnsureReferences();
        visibleTargets.Remove(sourceTargetId);
        if (visibleTargetEquipmentBySource.TryGetValue(sourceTargetId, out string equipmentId))
        {
            visibleTargetEquipmentBySource.Remove(sourceTargetId);
            if (activeLabelSourceByEquipment.TryGetValue(equipmentId, out string activeSource) && activeSource == sourceTargetId)
            {
                string replacement = FindVisibleSourceForEquipment(equipmentId);
                if (string.IsNullOrWhiteSpace(replacement))
                {
                    activeLabelSourceByEquipment.Remove(equipmentId);
                }
                else
                {
                    activeLabelSourceByEquipment[equipmentId] = replacement;
                }
            }
        }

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
            if (currentMode == LabSafetyAppMode.AdmissionRoute && ReportAdmissionCheckpointDetected(sourceTargetId))
            {
                return;
            }

            Debug.LogWarning($"No equipment mapping found for Vuforia target: {targetName}");
            return;
        }

        if (currentMode == LabSafetyAppMode.AdmissionRoute)
        {
            ReportAdmissionCheckpointDetected(sourceTargetId);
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
        arExperienceToolbarUI?.Hide();
        detailPanelUI.SetRecognitionManager(this);
        detailPanelUI.Show(deviceInfo);
    }

    public bool CanHandleNewRecognition()
    {
        return (currentMode == LabSafetyAppMode.ARTraining || currentMode == LabSafetyAppMode.AdmissionRoute) && !recognitionPaused;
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
            ShowARExperienceToolbar(LabSafetyAppMode.ARTraining);
            ShowAITutorLauncherIfAvailable(false);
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

    public bool ShouldShowTargetInfoCard(EquipmentData deviceInfo, string sourceTargetId)
    {
        if (deviceInfo == null || !CanShowTargetInfoCards())
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(sourceTargetId))
        {
            return true;
        }

        EnsureActiveLabelSource(deviceInfo.Id, sourceTargetId);
        return activeLabelSourceByEquipment.TryGetValue(deviceInfo.Id, out string activeSource)
            && activeSource == sourceTargetId;
    }

    public void EnterHomeMode()
    {
        if (LabSafetySceneFlow.IsHomeSceneAvailable() && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != LabSafetySceneFlow.HomeSceneName)
        {
            LabSafetySceneFlow.LoadHome();
            return;
        }

        EnsureReferences();
        CloseARModePanels(false);
        currentMode = LabSafetyAppMode.Home;

        if (detailPanelUI != null)
        {
            detailPanelUI.HideForModeChange();
        }

        if (arExperienceToolbarUI != null)
        {
            arExperienceToolbarUI.Hide();
        }

        HideAITutorForModeChange();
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
        if (SceneManager.GetActiveScene().name != LabSafetySceneFlow.ARSceneName)
        {
            LabSafetySceneFlow.LoadARExperience();
            return;
        }

        bool enteredFromAnotherMode = currentMode != LabSafetyAppMode.ARTraining;
        EnsureReferences();
        CloseARModePanels(true);
        currentMode = LabSafetyAppMode.ARTraining;
        LabSafetySceneFlow.ClearPendingMode();

        if (homeDashboardUI != null)
        {
            homeDashboardUI.HideHome();
        }

        SetTrainingHudVisible(false);
        SetRecognitionPaused(false);
        SetTargetInfoCardsSuppressed(false);
        ShowARExperienceToolbar(LabSafetyAppMode.ARTraining);
        ShowAITutorLauncherIfAvailable(enteredFromAnotherMode);
        if (labTrainingProgressHUD != null)
        {
            labTrainingProgressHUD.Refresh();
        }
    }

    public void EnterEmergencyNavigationMode(LabHomeDashboardUI dashboard)
    {
        if (SceneManager.GetActiveScene().name != LabSafetySceneFlow.ARSceneName)
        {
            LabSafetySceneFlow.LoadEmergencyNavigation();
            return;
        }

        EnsureReferences();
        CloseARModePanels(true);
        currentMode = LabSafetyAppMode.EmergencyNavigation;
        LabSafetySceneFlow.ClearPendingMode();

        if (homeDashboardUI != null)
        {
            homeDashboardUI.HideHome();
        }

        if (emergencyNavigationUI == null)
        {
            emergencyNavigationUI = EmergencyNavigationDemoUI.CreateDefaultNavigation();
        }

        SetTrainingHudVisible(false);
        SetRecognitionPaused(true);
        SetTargetInfoCardsSuppressed(true);
        HideAITutorForModeChange();
        emergencyNavigationUI.recognitionManager = this;
        emergencyNavigationUI.Show(dashboard);
        ShowARExperienceToolbar(LabSafetyAppMode.EmergencyNavigation);
    }

    public void EnterARExperienceMode()
    {
        EnterARTrainingMode();
    }

    public void EnterAdmissionRouteMode()
    {
        if (!AppSessionManager.CanRecordProgress())
        {
            AppSessionManager.RequireLogin(LocalizationManager.IsChinese
                ? "登录后才能进行准入设施打卡。"
                : "Log in to complete admission facility check-ins.");
            return;
        }

        if (SceneManager.GetActiveScene().name != LabSafetySceneFlow.ARSceneName)
        {
            LabSafetySceneFlow.LoadAdmissionRoute();
            return;
        }

        EnsureReferences();
        CloseARModePanels(true);
        currentMode = LabSafetyAppMode.AdmissionRoute;
        LabSafetySceneFlow.ClearPendingMode();

        if (homeDashboardUI != null)
        {
            homeDashboardUI.HideHome();
        }

        if (admissionRoutePanelUI == null)
        {
            admissionRoutePanelUI = AdmissionRoutePanelUI.CreateDefault();
        }

        SetTrainingHudVisible(false);
        SetRecognitionPaused(false);
        SetTargetInfoCardsSuppressed(true);
        HideAITutorForModeChange();
        admissionRoutePanelUI.recognitionManager = this;
        admissionRoutePanelUI.Show(this);
        ShowARExperienceToolbar(LabSafetyAppMode.AdmissionRoute);
    }

    public void ToggleAITutorPanel()
    {
        EnsureReferences();
        if (currentMode != LabSafetyAppMode.ARTraining)
        {
            HideAITutorForModeChange();
            arExperienceToolbarUI?.SetAIActive(false);
            return;
        }

        if (aiTutorPanelUI == null)
        {
            aiTutorPanelUI = AITutorPanelUI.CreateDefault();
        }

        bool shouldShow = aiTutorPanelUI.panelRoot == null || !aiTutorPanelUI.panelRoot.activeSelf;
        if (shouldShow)
        {
            restoreDetailPanelAfterAITutor = detailPanelUI != null && detailPanelUI.IsVisible();
            if (restoreDetailPanelAfterAITutor)
            {
                detailPanelUI.PauseForOverlay();
            }
            else if (detailPanelUI != null)
            {
                detailPanelUI.HideForModeChange();
            }

            SetTargetInfoCardsSuppressed(true);
            SetRecognitionPaused(true);
            arExperienceToolbarUI?.Hide();
            aiTutorPanelUI.Show(this);
            arExperienceToolbarUI?.SetAIActive(true);
        }
        else
        {
            aiTutorPanelUI.Hide();
        }
    }

    public void OnAITutorPanelClosed()
    {
        arExperienceToolbarUI?.SetAIActive(false);
        if (currentMode == LabSafetyAppMode.ARTraining)
        {
            if (restoreDetailPanelAfterAITutor && detailPanelUI != null)
            {
                restoreDetailPanelAfterAITutor = false;
                SetRecognitionPaused(true);
                SetTargetInfoCardsSuppressed(true);
                detailPanelUI.ResumeAfterOverlay();
                ShowAITutorLauncherIfAvailable(false);
                return;
            }

            restoreDetailPanelAfterAITutor = false;
            SetRecognitionPaused(false);
            SetTargetInfoCardsSuppressed(false);
            ShowARExperienceToolbar(LabSafetyAppMode.ARTraining);
            ShowAITutorLauncherIfAvailable();
        }
        else
        {
            restoreDetailPanelAfterAITutor = false;
            SetTargetInfoCardsSuppressed(true);
            HideAITutorForModeChange();
        }
    }

    public bool ReportAdmissionCheckpointDetected(string pointId)
    {
        return AdmissionProgressManager.EnsureInstance().ReportAdmissionCheckpointDetected(pointId);
    }

    private void SetTrainingHudVisible(bool visible)
    {
        if (labTrainingProgressHUD == null)
        {
            return;
        }

        labTrainingProgressHUD.gameObject.SetActive(visible);
    }

    private void CloseARModePanels(bool keepToolbar)
    {
        restoreDetailPanelAfterAITutor = false;
        if (detailPanelUI != null)
        {
            detailPanelUI.HideForModeChange();
        }

        if (emergencyNavigationUI != null)
        {
            emergencyNavigationUI.Hide(false);
        }

        if (admissionRoutePanelUI != null)
        {
            admissionRoutePanelUI.Hide();
        }

        if (aiTutorPanelUI != null)
        {
            aiTutorPanelUI.HideForModeChange();
        }

        if (!keepToolbar && arExperienceToolbarUI != null)
        {
            arExperienceToolbarUI.Hide();
        }
    }

    private void ApplyPendingSceneMode()
    {
        if (LabSafetySceneFlow.PendingMode == LabSafetyAppMode.EmergencyNavigation)
        {
            EnterEmergencyNavigationMode(homeDashboardUI);
            return;
        }

        if (LabSafetySceneFlow.PendingMode == LabSafetyAppMode.AdmissionRoute)
        {
            EnterAdmissionRouteMode();
            return;
        }

        if (LabSafetySceneFlow.PendingMode == LabSafetyAppMode.ARTraining)
        {
            EnterARTrainingMode();
        }
    }

    private void ShowAITutorLauncherIfAvailable(bool showGuidance = false)
    {
        if (currentMode != LabSafetyAppMode.ARTraining)
        {
            HideAITutorForModeChange();
            return;
        }

        if (aiTutorPanelUI == null)
        {
            aiTutorPanelUI = AITutorPanelUI.CreateDefault();
        }

        aiTutorPanelUI.ShowLauncher(this, showGuidance);
    }

    private void HideAITutorForModeChange()
    {
        if (aiTutorPanelUI != null)
        {
            aiTutorPanelUI.HideForModeChange();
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
            labTrainingProgressHUD.gameObject.SetActive(false);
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

        if (SceneManager.GetActiveScene().name == LabSafetySceneFlow.ARSceneName && arExperienceToolbarUI == null)
        {
            arExperienceToolbarUI = FindObjectOfType<ARExperienceToolbarUI>();
        }

        if (SceneManager.GetActiveScene().name == LabSafetySceneFlow.ARSceneName && arExperienceToolbarUI == null)
        {
            arExperienceToolbarUI = ARExperienceToolbarUI.CreateDefault(this);
        }

        if (aiTutorPanelUI == null)
        {
            aiTutorPanelUI = FindObjectOfType<AITutorPanelUI>();
        }

        if (admissionRoutePanelUI == null)
        {
            admissionRoutePanelUI = FindObjectOfType<AdmissionRoutePanelUI>();
        }

        if (vuforiaDatabaseTargetLoader == null)
        {
            vuforiaDatabaseTargetLoader = GetComponent<VuforiaDatabaseTargetLoader>();
        }

        if (vuforiaDatabaseTargetLoader == null)
        {
            vuforiaDatabaseTargetLoader = gameObject.AddComponent<VuforiaDatabaseTargetLoader>();
        }

        if (vuforiaDatabaseTargetLoader != null)
        {
            vuforiaDatabaseTargetLoader.recognitionManager = this;
            vuforiaDatabaseTargetLoader.safetyContentManager = safetyContentManager;
        }
    }

    private bool ShouldCreateHomeDashboard()
    {
        return showHomeDashboardOnStart
            && SceneManager.GetActiveScene().name == LabSafetySceneFlow.HomeSceneName;
    }

    private void ShowARExperienceToolbar(LabSafetyAppMode mode)
    {
        if (arExperienceToolbarUI == null)
        {
            arExperienceToolbarUI = ARExperienceToolbarUI.CreateDefault(this);
        }

        arExperienceToolbarUI.Show(this, mode);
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

    private void EnsureActiveLabelSource(string equipmentId, string sourceTargetId)
    {
        if (string.IsNullOrWhiteSpace(equipmentId) || string.IsNullOrWhiteSpace(sourceTargetId))
        {
            return;
        }

        if (!activeLabelSourceByEquipment.TryGetValue(equipmentId, out string activeSource) || !visibleTargets.Contains(activeSource))
        {
            activeLabelSourceByEquipment[equipmentId] = sourceTargetId;
        }
    }

    private string FindVisibleSourceForEquipment(string equipmentId)
    {
        foreach (KeyValuePair<string, string> pair in visibleTargetEquipmentBySource)
        {
            if (pair.Value == equipmentId && visibleTargets.Contains(pair.Key))
            {
                return pair.Key;
            }
        }

        return null;
    }

}
