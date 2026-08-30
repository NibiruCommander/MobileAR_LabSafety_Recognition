using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LocalizationValidationPanelUI : MonoBehaviour
{
    public LocalizationValidationRecorder recorder;
    public MiniMapController miniMapController;
    public GameObject entryRoot;
    public GameObject panelRoot;
    public TMP_Text positionText;
    public TMP_Text statusText;
    public TMP_Text sessionButtonText;
    public TMP_Text checkInButtonText;
    public Button selectPositionButton;
    public Button checkInButton;
    public Button finishButton;
    private float nextSensorRefreshRealtime;

    public void Initialize(LocalizationValidationRecorder validationRecorder, MiniMapController mapController)
    {
        if (recorder != null)
        {
            recorder.StateChanged -= Refresh;
        }

        recorder = validationRecorder;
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
            parent, "LocalizationValidationEntry", LocalizationManager.IsChinese ? "定位验证" : "Validate", 22,
            new Vector2(0.03f, 0.335f), new Vector2(0.24f, 0.38f),
            new Color(0.05f, 0.09f, 0.15f, 0.76f), Color.white);
        entryRoot = entryButton.gameObject;
        LabSafetyUIFactory.AddSoftShadow(entryRoot, new Vector2(0f, -5f), 0.12f);
        entryButton.onClick.AddListener(TogglePanel);

        Color glassPanel = new Color(0.05f, 0.09f, 0.15f, 0.88f);
        Color glassButton = new Color(1f, 1f, 1f, 0.20f);
        panelRoot = LabSafetyUIFactory.Panel(
            parent, "LocalizationValidationPanel",
            new Vector2(0.20f, 0.12f), new Vector2(0.80f, 0.52f), glassPanel);
        LabSafetyUIFactory.AddSoftShadow(panelRoot, new Vector2(0f, -8f), 0.16f);

        TMP_Text title = LabSafetyUIFactory.Text(
            panelRoot.transform, "Title", 30,
            new Vector2(0.05f, 0.84f), new Vector2(0.78f, 0.96f),
            TextAlignmentOptions.Left, Color.white);
        title.text = LocalizationManager.IsChinese ? "真实位置打卡验证" : "Ground-truth Check-in";
        title.fontStyle = FontStyles.Bold;
        Button closeButton = LabSafetyUIFactory.Button(
            panelRoot.transform, "Close", "×", 30,
            new Vector2(0.86f, 0.84f), new Vector2(0.95f, 0.96f), glassButton, Color.white);
        closeButton.onClick.AddListener(() => panelRoot.SetActive(false));

        positionText = LabSafetyUIFactory.Text(
            panelRoot.transform, "Position", 23,
            new Vector2(0.05f, 0.69f), new Vector2(0.95f, 0.82f),
            TextAlignmentOptions.Left, Color.white);
        statusText = LabSafetyUIFactory.Text(
            panelRoot.transform, "Status", 21,
            new Vector2(0.05f, 0.36f), new Vector2(0.95f, 0.68f),
            TextAlignmentOptions.TopLeft, new Color(0.86f, 0.92f, 1f, 1f));
        statusText.enableWordWrapping = true;

        Button sessionButton = LabSafetyUIFactory.Button(
            panelRoot.transform, "NewValidationRoute",
            LocalizationManager.IsChinese ? "新建测试" : "New test", 21,
            new Vector2(0.05f, 0.20f), new Vector2(0.29f, 0.33f),
            glassButton, Color.white);
        sessionButtonText = sessionButton.GetComponentInChildren<TMP_Text>();
        sessionButton.onClick.AddListener(ToggleSession);

        selectPositionButton = LabSafetyUIFactory.Button(
            panelRoot.transform, "SelectGroundTruth",
            LocalizationManager.IsChinese ? "选择真实位置" : "Select true point", 21,
            new Vector2(0.32f, 0.20f), new Vector2(0.65f, 0.33f),
            glassButton, Color.white);
        selectPositionButton.onClick.AddListener(SelectGroundTruth);

        checkInButton = LabSafetyUIFactory.Button(
            panelRoot.transform, "CaptureCheckpoint",
            LocalizationManager.IsChinese ? "到点打卡" : "Check in", 21,
            new Vector2(0.68f, 0.20f), new Vector2(0.95f, 0.33f),
            LabSafetyUIFactory.TechBlue, Color.white);
        checkInButtonText = checkInButton.GetComponentInChildren<TMP_Text>();
        checkInButton.onClick.AddListener(() => recorder?.BeginCheckpointCapture());

        finishButton = LabSafetyUIFactory.Button(
            panelRoot.transform, "FinishValidationRoute",
            LocalizationManager.IsChinese ? "结束测试并上传报告" : "Finish and upload report", 21,
            new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.17f),
            new Color(0.08f, 0.56f, 0.46f, 1f), Color.white);
        finishButton.onClick.AddListener(() => recorder?.FinishSession());

        panelRoot.SetActive(false);
        Refresh();
    }

    public void Hide()
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void Update()
    {
        if (panelRoot != null &&
            panelRoot.activeSelf &&
            recorder != null &&
            (recorder.IsCapturingCheckpoint || Time.realtimeSinceStartup >= nextSensorRefreshRealtime))
        {
            Refresh();
            nextSensorRefreshRealtime = Time.realtimeSinceStartup + 0.5f;
        }
    }

    private void OnDestroy()
    {
        if (recorder != null)
        {
            recorder.StateChanged -= Refresh;
        }
    }

    private void TogglePanel()
    {
        if (panelRoot == null)
        {
            return;
        }

        panelRoot.SetActive(!panelRoot.activeSelf);
        if (panelRoot.activeSelf)
        {
            panelRoot.transform.SetAsLastSibling();
            Refresh();
        }
    }

    private void ToggleSession()
    {
        if (recorder == null)
        {
            return;
        }

        if (recorder.IsSessionActive)
        {
            recorder.CancelSession();
        }
        else
        {
            recorder.BeginSession();
        }
    }

    private void SelectGroundTruth()
    {
        if (recorder == null || miniMapController == null || recorder.IsCapturingCheckpoint)
        {
            return;
        }

        if (!recorder.IsSessionActive)
        {
            recorder.BeginSession();
        }
        miniMapController.OpenGroundTruthPicker(recorder.SetGroundTruthPosition);
    }

    private void Refresh()
    {
        if (recorder == null)
        {
            return;
        }

        if (positionText != null)
        {
            positionText.text = recorder.HasSelectedGroundTruth
                ? $"{(LocalizationManager.IsChinese ? "本次真实位置" : "True point")}: " +
                  $"({recorder.SelectedGroundTruth.x:0.00}, {recorder.SelectedGroundTruth.y:0.00})"
                : $"{(LocalizationManager.IsChinese ? "已完成打卡" : "Completed")}: {recorder.CompletedCheckpointCount}";
        }

        if (statusText != null)
        {
            string progress = recorder.IsCapturingCheckpoint
                ? $"\n{recorder.CaptureProgress01 * 100f:0}% · {recorder.CurrentSampleCount} frames"
                : string.Empty;
            string captureStatus = recorder.IsCapturingCheckpoint
                ? (LocalizationManager.IsChinese
                    ? $"正在自动采集：预热 {recorder.checkpointWarmupSeconds:0} 秒，再记录 {recorder.checkpointCaptureSeconds:0} 秒。"
                    : $"Automatic capture: {recorder.checkpointWarmupSeconds:0} s warm-up, then {recorder.checkpointCaptureSeconds:0} s recording.")
                : LocalizeStatus(recorder.Status);
            statusText.text =
                recorder.GetSensorPreflightStatus(LocalizationManager.IsChinese) +
                "\n\n" + captureStatus + progress;
        }

        if (sessionButtonText != null)
        {
            sessionButtonText.text = recorder.IsSessionActive
                ? (LocalizationManager.IsChinese ? "取消测试" : "Cancel test")
                : (LocalizationManager.IsChinese ? "新建测试" : "New test");
        }

        if (checkInButtonText != null)
        {
            checkInButtonText.text = recorder.IsCapturingCheckpoint
                ? (LocalizationManager.IsChinese ? "采集中…" : "Capturing...")
                : (LocalizationManager.IsChinese ? "到点打卡" : "Check in");
        }

        if (selectPositionButton != null)
        {
            selectPositionButton.interactable = recorder.IsSessionActive && !recorder.IsCapturingCheckpoint;
        }
        if (checkInButton != null)
        {
            checkInButton.interactable =
                recorder.IsSessionActive &&
                recorder.HasSelectedGroundTruth &&
                recorder.IsSensorPreflightReady &&
                !recorder.IsCapturingCheckpoint;
        }
        if (finishButton != null)
        {
            finishButton.interactable =
                recorder.IsSessionActive && recorder.CompletedCheckpointCount > 0 && !recorder.IsCapturingCheckpoint;
        }
    }

    private static string LocalizeStatus(string status)
    {
        if (!LocalizationManager.IsChinese || string.IsNullOrWhiteSpace(status))
        {
            return status;
        }
        if (status.StartsWith("Validation route started")) return "测试已开始。到达一个已知位置后，在地图选择真实位置。";
        if (status.StartsWith("True position selected")) return "真实位置已记录。保持正常持机姿势，点击“到点打卡”。";
        if (status.StartsWith("Checkpoint")) return "正在自动采集，请站在打卡点保持正常持机姿势。";
        if (status.StartsWith("Sensor preflight failed")) return "传感器预检未通过，等待 BLE、陀螺仪和 AR 相机数据就绪。";
        if (status.StartsWith("P")) return "打卡已保存。移动到下一处后再次选择真实位置并打卡。";
        if (status.StartsWith("Upload completed") || status.Contains("Uploaded to Mac")) return "测试完成，报告已上传到 Mac。";
        if (status.StartsWith("Saved validation report found")) return "已恢复手机中的测试报告，正在上传到 Mac。";
        if (status.StartsWith("Route saved")) return "测试报告已生成并保存在手机，正在上传到 Mac。";
        if (status.Contains("Upload pending")) return "报告已保存在手机，Mac 可连接时会重试上传。";
        if (status.StartsWith("Validation route cancelled")) return "本次测试已取消。";
        return status;
    }
}
