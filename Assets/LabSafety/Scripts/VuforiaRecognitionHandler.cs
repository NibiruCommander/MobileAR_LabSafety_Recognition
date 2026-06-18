using UnityEngine;
using Vuforia;

public class VuforiaRecognitionHandler : MonoBehaviour
{
    public string deviceId = "centrifuge_01";
    public string targetNameOverride;
    public RecognitionManager recognitionManager;
    public ARTargetInfoCard targetInfoCard;

    private ObserverBehaviour observerBehaviour;
    private bool isCurrentlyVisible;
    private bool wasRecognitionPaused;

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

        HandleTargetLost();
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
            HandleTargetLost();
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

        isCurrentlyVisible = true;

        string targetName = GetTargetName();
        EquipmentData deviceInfo = recognitionManager.GetEquipmentByTargetName(targetName);

        if (deviceInfo != null)
        {
            recognitionManager.OnTargetRecognized(deviceInfo.Id, gameObject.name);
        }
        else
        {
            deviceInfo = recognitionManager.GetDeviceInfo(deviceId);
            recognitionManager.OnTargetRecognized(deviceId, gameObject.name);
        }

        if (deviceInfo != null && recognitionManager.CanShowTargetInfoCards() && !ARTargetInfoCard.GlobalSuppressed)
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
    }

    public void HandleTargetLost()
    {
        if (!isCurrentlyVisible)
        {
            return;
        }

        isCurrentlyVisible = false;

        if (recognitionManager != null)
        {
            recognitionManager.OnTargetLost(gameObject.name);
        }

        if (targetInfoCard != null)
        {
            targetInfoCard.Hide();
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
}
