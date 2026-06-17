using System.Collections.Generic;
using UnityEngine;

public class RecognitionManager : MonoBehaviour
{
    public SafetyContentManager safetyContentManager;
    public InfoOverlayUI infoOverlayUI;
    public SafetyDetailPanelUI detailPanelUI;
    public bool showScreenDebugOverlay;
    public string mockDeviceId = "centrifuge_01";

    private readonly HashSet<string> visibleTargets = new HashSet<string>();
    private DeviceInfo currentDeviceInfo;

    private void Awake()
    {
        EnsureReferences();
    }

    public void OnTargetRecognized(string deviceId)
    {
        OnTargetRecognized(deviceId, deviceId);
    }

    public void OnTargetRecognized(string deviceId, string sourceTargetId)
    {
        EnsureReferences();

        if (safetyContentManager == null)
        {
            Debug.LogWarning("RecognitionManager is missing SafetyContentManager.");
            return;
        }

        DeviceInfo deviceInfo = GetDeviceInfo(deviceId);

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

    public void ShowDeviceDetails(DeviceInfo deviceInfo)
    {
        EnsureReferences();

        if (deviceInfo == null)
        {
            return;
        }

        if (detailPanelUI == null)
        {
            detailPanelUI = SafetyDetailPanelUI.CreateDefaultPanel();
        }

        detailPanelUI.Show(deviceInfo);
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
    }

    public DeviceInfo GetDeviceInfo(string deviceId)
    {
        EnsureReferences();

        if (safetyContentManager == null)
        {
            return null;
        }

        return safetyContentManager.GetDeviceInfo(deviceId);
    }
}
