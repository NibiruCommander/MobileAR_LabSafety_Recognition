using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BeaconCalibrationPanelUI : MonoBehaviour
{
    public BeaconCalibrationRecorder recorder;
    public MiniMapController miniMapController;
    public GameObject entryRoot;
    public GameObject panelRoot;
    public TMP_Text positionText;
    public TMP_Text statusText;
    public TMP_Text startButtonText;
    public Button startButton;

    public void Initialize(BeaconCalibrationRecorder calibrationRecorder, MiniMapController mapController)
    {
        if (recorder != null)
        {
            recorder.StateChanged -= Refresh;
        }

        recorder = calibrationRecorder;
        miniMapController = mapController;
        if (recorder != null)
        {
            recorder.StateChanged -= Refresh;
            recorder.StateChanged += Refresh;
        }
    }

    public void Build(Transform parent)
    {
#if !UNITY_EDITOR
        if (!Debug.isDebugBuild)
        {
            return;
        }
#endif
        if (entryRoot != null)
        {
            return;
        }

        Button entryButton = LabSafetyUIFactory.Button(
            parent, "BeaconCalibrationEntry", LocalizationManager.IsChinese ? "定位采集" : "Calibration", 22,
            new Vector2(0.03f, 0.39f), new Vector2(0.24f, 0.435f),
            new Color(0.05f, 0.09f, 0.15f, 0.76f), Color.white);
        entryRoot = entryButton.gameObject;
        LabSafetyUIFactory.AddSoftShadow(entryRoot, new Vector2(0f, -5f), 0.12f);
        entryButton.onClick.AddListener(TogglePanel);

        Color glassPanel = new Color(0.05f, 0.09f, 0.15f, 0.82f);
        Color glassButton = new Color(1f, 1f, 1f, 0.20f);
        panelRoot = LabSafetyUIFactory.Panel(parent, "BeaconCalibrationPanel", new Vector2(0.25f, 0.16f), new Vector2(0.75f, 0.46f), glassPanel);
        LabSafetyUIFactory.AddSoftShadow(panelRoot, new Vector2(0f, -8f), 0.16f);
        TMP_Text title = LabSafetyUIFactory.Text(panelRoot.transform, "Title", 30, new Vector2(0.05f, 0.82f), new Vector2(0.76f, 0.95f), TextAlignmentOptions.Left, Color.white);
        title.text = LocalizationManager.IsChinese ? "BLE 定位自动采集" : "BLE Field Calibration";
        title.fontStyle = FontStyles.Bold;
        Button closeButton = LabSafetyUIFactory.Button(panelRoot.transform, "Close", "×", 30, new Vector2(0.84f, 0.82f), new Vector2(0.95f, 0.95f), glassButton, Color.white);
        closeButton.onClick.AddListener(() => panelRoot.SetActive(false));

        positionText = LabSafetyUIFactory.Text(panelRoot.transform, "Position", 23, new Vector2(0.05f, 0.66f), new Vector2(0.95f, 0.79f), TextAlignmentOptions.Left, Color.white);
        statusText = LabSafetyUIFactory.Text(panelRoot.transform, "Status", 21, new Vector2(0.05f, 0.32f), new Vector2(0.95f, 0.64f), TextAlignmentOptions.TopLeft, new Color(0.86f, 0.92f, 1f, 1f));
        statusText.enableWordWrapping = true;

        Button selectButton = LabSafetyUIFactory.Button(
            panelRoot.transform, "SelectPosition", LocalizationManager.IsChinese ? "在地图选择位置" : "Select on map", 22,
            new Vector2(0.05f, 0.08f), new Vector2(0.46f, 0.27f), glassButton, Color.white);
        selectButton.onClick.AddListener(() => miniMapController?.OpenPositionPicker());
        startButton = LabSafetyUIFactory.Button(
            panelRoot.transform, "StartCollection", LocalizationManager.IsChinese ? "开始 30 秒采集" : "Start 30s capture", 22,
            new Vector2(0.51f, 0.08f), new Vector2(0.95f, 0.27f), LabSafetyUIFactory.TechBlue, Color.white);
        startButtonText = startButton.GetComponentInChildren<TMP_Text>();
        startButton.onClick.AddListener(ToggleCollection);

        panelRoot.SetActive(false);
        Refresh();
    }

    private void Update()
    {
        if (panelRoot != null && panelRoot.activeSelf && recorder != null && recorder.IsCollecting)
        {
            Refresh();
        }
    }

    private void OnDestroy()
    {
        if (recorder != null)
        {
            recorder.StateChanged -= Refresh;
        }
    }

    public void Hide()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    private void TogglePanel()
    {
        if (panelRoot == null) return;
        panelRoot.SetActive(!panelRoot.activeSelf);
        if (panelRoot.activeSelf)
        {
            panelRoot.transform.SetAsLastSibling();
            Refresh();
        }
    }

    private void ToggleCollection()
    {
        if (recorder == null) return;
        if (recorder.IsCollecting)
        {
            recorder.CancelCollection();
        }
        else
        {
            recorder.BeginCollection();
        }
        Refresh();
    }

    private void Refresh()
    {
        if (recorder == null) return;
        if (positionText != null)
        {
            positionText.text = recorder.HasGroundTruthPosition
                ? $"{(LocalizationManager.IsChinese ? "真实位置" : "Ground truth")}: ({recorder.GroundTruthPosition.x:0.00}, {recorder.GroundTruthPosition.y:0.00})"
                : (LocalizationManager.IsChinese ? "尚未选择真实位置" : "No ground-truth position selected");
        }

        if (statusText != null)
        {
            string progress = recorder.IsCollecting
                ? $"\n{recorder.Progress01 * 100f:0}% · {recorder.FrameCount} frames"
                : string.Empty;
            statusText.text = LocalizeStatus(recorder.Status) + progress;
        }

        if (startButtonText != null)
        {
            startButtonText.text = recorder.IsCollecting
                ? (LocalizationManager.IsChinese ? "取消采集" : "Cancel")
                : (LocalizationManager.IsChinese ? "开始 30 秒采集" : "Start 30s capture");
        }

        if (startButton != null)
        {
            startButton.interactable = recorder.IsCollecting || recorder.HasGroundTruthPosition;
        }
    }

    private static string LocalizeStatus(string status)
    {
        if (!LocalizationManager.IsChinese || string.IsNullOrWhiteSpace(status)) return status;
        if (status.StartsWith("Collecting")) return "正在自动采集六枚信标数据。请站稳并保持正常持机姿势。";
        if (status.StartsWith("Collection passed")) return "采集质量通过，已保存，正在发送到 Mac。";
        if (status.StartsWith("Collection retained")) return "采集质量未通过，数据已保存但不会加入定位模型。";
        if (status.Contains("Uploaded to Mac")) return "采集完成，数据已发送到 Mac 并自动处理。";
        if (status.Contains("Upload pending")) return "数据已保存在手机，Mac 服务可用后会自动重试上传。";
        if (status.StartsWith("Ground truth")) return "真实位置已记录，可以开始采集。";
        if (status.StartsWith("Select")) return "请先在地图上选择你实际站立的位置。";
        return status;
    }
}
