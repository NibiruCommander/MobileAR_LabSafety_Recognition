using System;
using System.Runtime.InteropServices;
using UnityEngine;

public class IosBeaconScannerController : MonoBehaviour
{
    public const string LabBeaconUuid = "01122334-4556-6778-899A-ABBCCDDEEFF0";

    public BeaconLocalizationBridge beaconLocalizationBridge;
    public UserPoseProvider userPoseProvider;
    public string beaconUuid = LabBeaconUuid;
    public string lastStatus = "iBeacon scanner idle.";
    public bool IsScanning { get; private set; }
    public bool IsAvailable
    {
        get
        {
#if UNITY_IOS && !UNITY_EDITOR
            return true;
#else
            return false;
#endif
        }
    }

    public event Action<string> StatusChanged;
    public event Action<string> PayloadReceived;

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void _LabSafetyIBeacon_Start(string uuid, string gameObjectName, string payloadMethod, string statusMethod, string headingMethod);

    [DllImport("__Internal")]
    private static extern void _LabSafetyIBeacon_Stop();
#endif

    public void Initialize(BeaconLocalizationBridge bridge)
    {
        beaconLocalizationBridge = bridge != null ? bridge : beaconLocalizationBridge;
        userPoseProvider = beaconLocalizationBridge != null && beaconLocalizationBridge.userPoseProvider != null
            ? beaconLocalizationBridge.userPoseProvider
            : GetComponent<UserPoseProvider>();
    }

    public void StartScanning()
    {
        if (string.IsNullOrWhiteSpace(beaconUuid))
        {
            SetStatus("iBeacon scanner unavailable: missing UUID.");
            return;
        }

        IsScanning = true;
#if UNITY_IOS && !UNITY_EDITOR
        _LabSafetyIBeacon_Start(beaconUuid, gameObject.name, nameof(ReceiveIBeaconJsonPayload), nameof(ReceiveIBeaconStatus), nameof(ReceiveIBeaconHeading));
        SetStatus("iBeacon scanner starting.");
#else
        SetStatus("iBeacon scanner ready for iPhone build. Editor uses mock/manual positioning.");
#endif
    }

    public void StopScanning()
    {
        IsScanning = false;
#if UNITY_IOS && !UNITY_EDITOR
        _LabSafetyIBeacon_Stop();
#endif
        SetStatus("iBeacon scanner stopped.");
    }

    public void ReceiveIBeaconJsonPayload(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            SetStatus("iBeacon scanner returned an empty payload.");
            return;
        }

        bool applied = false;
        if (beaconLocalizationBridge == null)
        {
            beaconLocalizationBridge = GetComponent<BeaconLocalizationBridge>();
        }

        if (beaconLocalizationBridge != null)
        {
            applied = beaconLocalizationBridge.ApplyBeaconJsonPayload(json);
        }

        PayloadReceived?.Invoke(json);
        SetStatus(applied ? "iBeacon scan received." : "iBeacon scan ignored: no matching anchor.");
    }

    public void ReceiveIBeaconStatus(string status)
    {
        SetStatus(status);
    }

    public void ReceiveIBeaconHeading(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return;
        }

        IosHeadingPayload payload = JsonUtility.FromJson<IosHeadingPayload>(json);
        if (payload == null)
        {
            return;
        }

        if (userPoseProvider == null)
        {
            userPoseProvider = GetComponent<UserPoseProvider>();
        }

        userPoseProvider?.ApplyExternalHeading(payload.heading, payload.accuracy, payload.source);
    }

    private void SetStatus(string status)
    {
        lastStatus = string.IsNullOrWhiteSpace(status) ? "iBeacon scanner status unavailable." : status;
        StatusChanged?.Invoke(lastStatus);
    }
}

[Serializable]
public class IosHeadingPayload
{
    public float heading;
    public float accuracy = -1f;
    public string source;
}
