using UnityEngine;
using Vuforia;

public class VuforiaRecognitionHandler : MonoBehaviour
{
    public string deviceId = "centrifuge_01";
    public RecognitionManager recognitionManager;
    public ARTargetInfoCard targetInfoCard;

    private ObserverBehaviour observerBehaviour;
    private bool isCurrentlyVisible;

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

        isCurrentlyVisible = true;

        if (recognitionManager == null)
        {
            Debug.LogWarning("VuforiaRecognitionHandler is missing RecognitionManager.");
            return;
        }

        recognitionManager.OnTargetRecognized(deviceId, gameObject.name);

        DeviceInfo deviceInfo = recognitionManager.GetDeviceInfo(deviceId);
        if (deviceInfo != null)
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
}
