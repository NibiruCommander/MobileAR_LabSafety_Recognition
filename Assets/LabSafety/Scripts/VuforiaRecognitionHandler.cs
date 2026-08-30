using UnityEngine;
using Vuforia;

public class VuforiaRecognitionHandler : MonoBehaviour
{
    public string deviceId = "centrifuge_01";
    public string targetNameOverride;
    public RecognitionManager recognitionManager;
    public ARTargetInfoCard targetInfoCard;
    public bool admissionCheckpointOnly;
    public float lostDebounceSeconds = 0.6f;
    public bool enableConfiguredVisualLocalization = true;
    [Min(0.1f)] public float visualLocalizationIntervalSeconds = 0.5f;

    private ObserverBehaviour observerBehaviour;
    private UserPoseProvider userPoseProvider;
    private bool isCurrentlyVisible;
    private bool wasRecognitionPaused;
    private bool pendingLoss;
    private float loseAtTime;
    private float nextVisualLocalizationRealtime;
    private EquipmentData currentDeviceInfo;

    private void Awake()
    {
        if (recognitionManager == null)
        {
            recognitionManager = FindObjectOfType<RecognitionManager>();
        }

        if (targetInfoCard == null)
        {
            targetInfoCard = GetComponent<ARTargetInfoCard>();
        }

        userPoseProvider = FindObjectOfType<UserPoseProvider>();
    }

    private void OnEnable()
    {
        observerBehaviour = GetComponent<ObserverBehaviour>();

        if (observerBehaviour != null)
        {
            observerBehaviour.OnTargetStatusChanged += OnTargetStatusChanged;
            UpdateVisibility(observerBehaviour.TargetStatus);
        }
    }

    private void OnDisable()
    {
        if (observerBehaviour != null)
        {
            observerBehaviour.OnTargetStatusChanged -= OnTargetStatusChanged;
        }

        CompleteTargetLost();
    }

    private void OnTargetStatusChanged(ObserverBehaviour behaviour, TargetStatus targetStatus)
    {
        UpdateVisibility(targetStatus);
    }

    private void Update()
    {
        if (observerBehaviour == null || recognitionManager == null)
        {
            return;
        }

        bool canHandleRecognition = recognitionManager.CanHandleNewRecognition();
        if ((!recognitionManager.CanShowTargetInfoCards() || ARTargetInfoCard.GlobalSuppressed) && targetInfoCard != null)
        {
            targetInfoCard.Hide();
        }

        if (pendingLoss && Time.time >= loseAtTime)
        {
            CompleteTargetLost();
        }

        RefreshTargetInfoCardVisibility();
        TryApplyConfiguredVisualLocalization();

        if (wasRecognitionPaused && canHandleRecognition && observerBehaviour.TargetStatus.Status == Status.TRACKED)
        {
            isCurrentlyVisible = false;
            HandleTargetFound();
        }

        wasRecognitionPaused = !canHandleRecognition;

        if (!isCurrentlyVisible && canHandleRecognition && observerBehaviour.TargetStatus.Status == Status.TRACKED)
        {
            HandleTargetFound();
        }
    }

    private void UpdateVisibility(TargetStatus targetStatus)
    {
        if (targetStatus.Status == Status.TRACKED)
        {
            HandleTargetFound();
        }
        else
        {
            ScheduleTargetLost();
        }
    }

    public void HandleTargetFound()
    {
        if (isCurrentlyVisible)
        {
            return;
        }

        if (recognitionManager == null)
        {
            Debug.LogWarning("VuforiaRecognitionHandler is missing RecognitionManager.");
            return;
        }

        if (!recognitionManager.CanHandleNewRecognition())
        {
            return;
        }

        if (admissionCheckpointOnly && recognitionManager.currentMode != LabSafetyAppMode.AdmissionRoute)
        {
            return;
        }

        pendingLoss = false;
        isCurrentlyVisible = true;

        if (admissionCheckpointOnly)
        {
            currentDeviceInfo = null;
            recognitionManager.ReportAdmissionCheckpointDetected(GetSourceTargetId());
            HideInfoCard();
            return;
        }

        string targetName = GetTargetName();
        EquipmentData deviceInfo = recognitionManager.GetEquipmentByTargetName(targetName);

        if (deviceInfo != null)
        {
            currentDeviceInfo = deviceInfo;
            recognitionManager.OnTargetRecognized(deviceInfo.Id, GetSourceTargetId());
        }
        else
        {
            deviceInfo = recognitionManager.GetDeviceInfo(deviceId);
            currentDeviceInfo = deviceInfo;
            recognitionManager.OnTargetRecognized(deviceId, GetSourceTargetId());
        }

        if (deviceInfo != null && recognitionManager.ShouldShowTargetInfoCard(deviceInfo, GetSourceTargetId()))
        {
            ShowInfoCard(deviceInfo);
        }
        else if (targetInfoCard != null)
        {
            HideInfoCard();
        }

        TryApplyConfiguredVisualLocalization(true);
    }

    public void HandleTargetLost()
    {
        ScheduleTargetLost();
    }

    private void ScheduleTargetLost()
    {
        if (!isCurrentlyVisible)
        {
            return;
        }

        pendingLoss = true;
        loseAtTime = Time.time + Mathf.Max(0f, lostDebounceSeconds);
    }

    private void CompleteTargetLost()
    {
        if (!isCurrentlyVisible)
        {
            pendingLoss = false;
            return;
        }

        pendingLoss = false;
        isCurrentlyVisible = false;

        if (recognitionManager != null)
        {
            recognitionManager.OnTargetLost(GetSourceTargetId());
        }

        if (targetInfoCard != null)
        {
            HideInfoCard();
        }
    }

    private string GetTargetName()
    {
        if (!string.IsNullOrWhiteSpace(targetNameOverride))
        {
            return targetNameOverride;
        }

        if (observerBehaviour != null && !string.IsNullOrWhiteSpace(observerBehaviour.TargetName))
        {
            return observerBehaviour.TargetName;
        }

        return gameObject.name;
    }

    private string GetSourceTargetId()
    {
        string targetName = GetTargetName();
        return string.IsNullOrWhiteSpace(targetName) ? gameObject.name : targetName;
    }

    private void RefreshTargetInfoCardVisibility()
    {
        if (!isCurrentlyVisible || currentDeviceInfo == null || recognitionManager == null)
        {
            return;
        }

        if (recognitionManager.ShouldShowTargetInfoCard(currentDeviceInfo, GetSourceTargetId()))
        {
            ShowInfoCard(currentDeviceInfo);
        }
        else if (targetInfoCard != null)
        {
            HideInfoCard();
        }
    }

    private void ShowInfoCard(EquipmentData deviceInfo)
    {
        if (targetInfoCard == null)
        {
            targetInfoCard = GetComponent<ARTargetInfoCard>();
        }

        if (targetInfoCard == null)
        {
            Debug.LogWarning("VuforiaRecognitionHandler is missing ARTargetInfoCard. Adding a temporary fallback card.");
            targetInfoCard = gameObject.AddComponent<ARTargetInfoCard>();
        }

        targetInfoCard.Show(deviceInfo, recognitionManager);
    }

    private void HideInfoCard()
    {
        if (targetInfoCard != null)
        {
            targetInfoCard.Hide();
        }
    }

    private void TryApplyConfiguredVisualLocalization(bool force = false)
    {
        if (!enableConfiguredVisualLocalization || observerBehaviour == null ||
            observerBehaviour.TargetStatus.Status != Status.TRACKED ||
            recognitionManager == null ||
            recognitionManager.currentMode != LabSafetyAppMode.EmergencyNavigation)
        {
            return;
        }

        float now = Time.realtimeSinceStartup;
        if (!force && now < nextVisualLocalizationRealtime)
        {
            return;
        }
        nextVisualLocalizationRealtime = now + Mathf.Max(0.1f, visualLocalizationIntervalSeconds);

        VisualLocalizationAnchorDefinition definition =
            VisualLocalizationAnchorRegistry.Find(GetTargetName());
        if (definition == null)
        {
            return;
        }

        if (userPoseProvider == null)
        {
            userPoseProvider = FindObjectOfType<UserPoseProvider>();
        }
        Camera camera = Camera.main;
        if (userPoseProvider == null || camera == null)
        {
            return;
        }

        if (VisualLocalizationAnchorSolver.TrySolve(
            transform,
            camera.transform,
            definition,
            out Vector2 mapPosition,
            out float mapHeadingDegrees,
            out float targetDistanceMeters))
        {
            float distanceQuality = 1f - Mathf.InverseLerp(
                definition.maximumDetectionDistanceMeters * 0.5f,
                definition.maximumDetectionDistanceMeters,
                targetDistanceMeters);
            float confidence = Mathf.Clamp01(
                definition.confidence * Mathf.Lerp(0.65f, 1f, distanceQuality));
            userPoseProvider.ApplyVisualAnchorEstimate(
                mapPosition,
                mapHeadingDegrees,
                confidence,
                "Vuforia Anchor " + definition.targetName);
        }
    }
}
