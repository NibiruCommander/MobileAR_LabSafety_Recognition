using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class AITutorPanelUI : MonoBehaviour
{
    private const int MaxRecordingSeconds = 30;
    private const int RecordingFrequency = 16000;
    private static Sprite messageBubbleSprite;
    private static readonly Color TutorGold = new Color(0.86f, 0.66f, 0.23f, 1f);
    private static readonly Color GlassPanel = new Color(0.05f, 0.09f, 0.15f, 0.66f);
    private static readonly Color GlassRow = new Color(1f, 1f, 1f, 0.14f);

    public RecognitionManager recognitionManager;
    public SafetyContentManager safetyContentManager;
    public AITutorIntegrationAdapter adapter;
    public LocalSpeechTranscriptionClient speechClient;
    public GameObject panelRoot;
    public GameObject launcherRoot;
    public TMP_InputField inputField;
    public Button sendButton;

    private RectTransform safeRoot;
    private RectTransform phoneFrame;
    private RectTransform messageContent;
    private ScrollRect scrollRect;
    private TMP_Text deviceLabel;
    private TMP_Text sendLabel;
    private TMP_Text voiceLabel;
    private TMP_Text inputPlaceholder;
    private Button voiceButton;
    private GameObject textInputRoot;
    private GameObject voiceHoldRoot;
    private GameObject voiceGestureHint;
    private TMP_Text voiceHoldLabel;
    private TMP_Text cancelGestureLabel;
    private TMP_Text convertGestureLabel;
    private readonly List<Image> voiceIconParts = new List<Image>();
    private readonly List<Image> keyboardIconParts = new List<Image>();
    private Sprite birdSprite;
    private Sprite launcherSprite;
    private float bubbleMaxWidth = 300f;
    private bool hasIntroMessage;
    private bool isWaiting;
    private bool isRecording;
    private bool isTranscribing;
    private AudioClip recordingClip;
    private string recordingDevice;
    private bool voiceComposerMode;
    private bool voicePressActive;
    private VoiceReleaseAction voiceReleaseAction;
    private Vector2 voicePressStartPosition;
    private float recordingStartedAt;
    private Coroutine activeTutorRequest;
    private Coroutine activeSpeechRequest;
    private Coroutine microphonePermissionRequest;
    private int tutorRequestVersion;
    private Rect lastSafeArea;

    public static AITutorPanelUI CreateDefault()
    {
        EnsureEventSystem();

        GameObject canvasObject = new GameObject("AITutorOverlayCanvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 320;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(390f, 844f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        AITutorPanelUI ui = canvasObject.AddComponent<AITutorPanelUI>();
        ui.Build(canvasObject.transform);
        ui.HideForModeChange();
        return ui;
    }

    private void Update()
    {
        ApplySafeArea();
        UpdateVoiceRecordingTimer();
    }

    public void Show(RecognitionManager manager)
    {
        recognitionManager = manager != null ? manager : recognitionManager;
        safetyContentManager = safetyContentManager != null ? safetyContentManager : FindObjectOfType<SafetyContentManager>();
        speechClient = speechClient != null ? speechClient : LocalSpeechTranscriptionClient.EnsureInstance();
        adapter = adapter != null ? adapter : AITutorIntegrationAdapter.EnsureInstance();

        if (panelRoot == null)
        {
            Build(transform);
        }

        panelRoot.SetActive(true);
        if (launcherRoot != null)
        {
            launcherRoot.SetActive(false);
        }

        panelRoot.transform.SetAsLastSibling();
        ApplySafeArea(true);
        RefreshDeviceLabel();
        SetVoiceComposerMode(true);
        EnsureMicrophonePermission();

        if (!hasIntroMessage || (messageContent != null && messageContent.childCount == 0))
        {
            AddBubble(
                LocalizationManager.IsChinese ? "导师" : "Tutor",
                LocalizationManager.IsChinese
                    ? "你好，我是 HKUST AI Tutor。你可以问我当前设备的安全操作、风险、应急处理，也可以问实验室通用安全问题。"
                    : "Hi, I am HKUST AI Tutor. Ask me about the recognized equipment, safety risks, emergency handling, or general lab safety.",
                false);
            hasIntroMessage = true;
        }
    }

    public void Hide()
    {
        StopRecordingIfNeeded();
        CancelActiveRequests();
        SetVoiceComposerMode(true);

        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }

        recognitionManager?.OnAITutorPanelClosed();
    }

    public void ShowLauncher(RecognitionManager manager)
    {
        recognitionManager = manager != null ? manager : recognitionManager;
        if (panelRoot == null || launcherRoot == null)
        {
            Build(transform);
        }

        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }

        launcherRoot.SetActive(true);
        launcherRoot.transform.SetAsLastSibling();
        ApplySafeArea(true);
    }

    public void HideForModeChange()
    {
        StopRecordingIfNeeded();
        CancelActiveRequests();
        SetVoiceComposerMode(false);

        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }

        if (launcherRoot != null)
        {
            launcherRoot.SetActive(false);
        }
    }

    private void Build(Transform parent)
    {
        birdSprite = LoadTutorSprite("AITutor/HKUSTTutorBird");
        launcherSprite = LoadTutorSprite("AITutor/HKUSTTutorLauncher");

        safeRoot = CreateRect("AITutorSafeArea", parent);
        Stretch(safeRoot);

        panelRoot = new GameObject("AITutorPanel", typeof(RectTransform));
        panelRoot.transform.SetParent(safeRoot, false);
        phoneFrame = panelRoot.GetComponent<RectTransform>();
        phoneFrame.anchorMin = new Vector2(0.08f, 0.08f);
        phoneFrame.anchorMax = new Vector2(0.92f, 0.82f);
        phoneFrame.offsetMin = Vector2.zero;
        phoneFrame.offsetMax = Vector2.zero;

        Image frameImage = panelRoot.AddComponent<Image>();
        frameImage.sprite = CreateRoundedSprite(256, 46, 4);
        frameImage.type = Image.Type.Sliced;
        frameImage.color = GlassPanel;
        Shadow frameShadow = panelRoot.AddComponent<Shadow>();
        frameShadow.effectColor = new Color(0f, 0f, 0f, 0.24f);
        frameShadow.effectDistance = new Vector2(0f, -10f);
        Outline frameOutline = panelRoot.AddComponent<Outline>();
        frameOutline.effectColor = new Color(1f, 1f, 1f, 0.28f);
        frameOutline.effectDistance = new Vector2(2f, -2f);

        BuildHeader();
        BuildMessages();
        BuildComposer();
        BuildPerchedMascot();
        BuildLauncher();
    }

    private void BuildPerchedMascot()
    {
        if (birdSprite == null)
        {
            return;
        }

        Image mascot = LabSafetyUIFactory.CreateImage(phoneFrame, "AITutorPerchedMascot", new Vector2(0.30f, 0.895f), new Vector2(0.70f, 1.17f), Color.white, birdSprite);
        mascot.raycastTarget = false;
        mascot.transform.SetAsLastSibling();
    }

    private void BuildHeader()
    {
        GameObject header = LabSafetyUIFactory.Panel(phoneFrame, "AITutorHeader", new Vector2(0.025f, 0.855f), new Vector2(0.975f, 0.985f), GlassRow);
        LabSafetyUIFactory.AddSoftShadow(header, new Vector2(0f, -3f), 0.12f);
        Outline headerOutline = header.AddComponent<Outline>();
        headerOutline.effectColor = new Color(1f, 1f, 1f, 0.20f);
        headerOutline.effectDistance = new Vector2(1.5f, -1.5f);

        GameObject aiBadge = LabSafetyUIFactory.Panel(header.transform, "AITutorAIBadge", new Vector2(0.04f, 0.18f), new Vector2(0.15f, 0.82f), new Color(0.78f, 0.61f, 0.30f, 0.96f));
        TMP_Text aiText = LabSafetyUIFactory.Text(aiBadge.transform, "AITutorAIBadgeText", 16, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, new Color(0.03f, 0.10f, 0.18f, 1f));
        aiText.fontStyle = FontStyles.Bold;
        aiText.text = "AI";

        TMP_Text title = LabSafetyUIFactory.Text(header.transform, "AITutorTitle", 20, new Vector2(0.19f, 0.47f), new Vector2(0.77f, 0.88f), TextAlignmentOptions.Left, Color.white);
        title.fontStyle = FontStyles.Bold;
        title.text = "HKUST AI Tutor";

        deviceLabel = LabSafetyUIFactory.Text(header.transform, "AITutorDevice", 13, new Vector2(0.19f, 0.12f), new Vector2(0.77f, 0.48f), TextAlignmentOptions.Left, new Color(0.86f, 0.91f, 0.98f, 0.94f));
        deviceLabel.overflowMode = TextOverflowModes.Ellipsis;

        Button close = LabSafetyUIFactory.Button(header.transform, "CloseAITutor", "X", 16, new Vector2(0.86f, 0.18f), new Vector2(0.96f, 0.82f), new Color(0.05f, 0.09f, 0.18f, 0.94f), TutorGold);
        close.onClick.AddListener(Hide);
    }

    private void BuildMessages()
    {
        GameObject viewportObject = LabSafetyUIFactory.Panel(phoneFrame, "AITutorMessagesViewport", new Vector2(0.04f, 0.205f), new Vector2(0.96f, 0.825f), Color.clear);
        Image viewportImage = viewportObject.GetComponent<Image>();
        if (viewportImage != null)
        {
            viewportImage.raycastTarget = true;
        }
        viewportObject.AddComponent<RectMask2D>();

        scrollRect = viewportObject.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.inertia = true;
        scrollRect.decelerationRate = 0.24f;
        scrollRect.scrollSensitivity = 72f;
        scrollRect.viewport = viewportObject.GetComponent<RectTransform>();

        messageContent = CreateRect("AITutorMessageContent", viewportObject.transform);
        messageContent.anchorMin = new Vector2(0f, 1f);
        messageContent.anchorMax = new Vector2(1f, 1f);
        messageContent.pivot = new Vector2(0.5f, 1f);
        messageContent.offsetMin = new Vector2(6f, 0f);
        messageContent.offsetMax = new Vector2(-6f, 0f);
        scrollRect.content = messageContent;

        VerticalLayoutGroup layout = messageContent.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(0, 0, 16, 16);
        layout.spacing = 10;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = messageContent.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private void BuildComposer()
    {
        GameObject composer = LabSafetyUIFactory.Panel(phoneFrame, "AITutorComposer", new Vector2(0.025f, 0.025f), new Vector2(0.975f, 0.175f), GlassRow);
        Outline composerOutline = composer.AddComponent<Outline>();
        composerOutline.effectColor = new Color(1f, 1f, 1f, 0.20f);
        composerOutline.effectDistance = new Vector2(1.5f, -1.5f);

        voiceButton = LabSafetyUIFactory.Button(composer.transform, "AITutorVoice", string.Empty, 12, new Vector2(0.03f, 0.18f), new Vector2(0.15f, 0.82f), new Color(0.02f, 0.08f, 0.16f, 0.96f), TutorGold);
        voiceLabel = voiceButton.GetComponentInChildren<TMP_Text>();
        if (voiceLabel != null)
        {
            voiceLabel.text = string.Empty;
        }
        BuildMicrophoneIcon(voiceButton.transform);
        BuildKeyboardIcon(voiceButton.transform);
        voiceButton.onClick.AddListener(() => SetVoiceComposerMode(!voiceComposerMode));

        textInputRoot = LabSafetyUIFactory.Panel(composer.transform, "AITutorInputRoot", new Vector2(0.18f, 0.18f), new Vector2(0.77f, 0.82f), new Color(0.94f, 0.97f, 1f, 0.88f));
        inputField = textInputRoot.AddComponent<TMP_InputField>();
        inputField.lineType = TMP_InputField.LineType.MultiLineNewline;
        inputField.targetGraphic = textInputRoot.GetComponent<Image>();

        TMP_Text inputText = LabSafetyUIFactory.Text(textInputRoot.transform, "Text", 13, new Vector2(0.06f, 0.12f), new Vector2(0.94f, 0.88f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextDark);
        inputText.overflowMode = TextOverflowModes.ScrollRect;
        inputPlaceholder = LabSafetyUIFactory.Text(textInputRoot.transform, "Placeholder", 13, new Vector2(0.06f, 0.12f), new Vector2(0.94f, 0.88f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextMuted);
        inputPlaceholder.text = LocalizationManager.IsChinese ? "向导师提问..." : "Ask the tutor...";
        inputField.textComponent = inputText;
        inputField.placeholder = inputPlaceholder;

        sendButton = LabSafetyUIFactory.Button(composer.transform, "AITutorSend", LocalizationManager.IsChinese ? "发送" : "Send", 13, new Vector2(0.80f, 0.18f), new Vector2(0.97f, 0.82f), TutorGold, LabSafetyUIFactory.TextDark);
        sendLabel = sendButton.GetComponentInChildren<TMP_Text>();
        sendButton.onClick.AddListener(SendQuestion);

        voiceHoldRoot = LabSafetyUIFactory.Panel(composer.transform, "AITutorHoldToTalk", new Vector2(0.18f, 0.18f), new Vector2(0.97f, 0.82f), new Color(0.94f, 0.97f, 1f, 0.92f));
        voiceHoldLabel = LabSafetyUIFactory.Text(voiceHoldRoot.transform, "AITutorHoldToTalkLabel", 14, new Vector2(0.05f, 0.10f), new Vector2(0.95f, 0.90f), TextAlignmentOptions.Center, LabSafetyUIFactory.TextDark);
        voiceHoldLabel.fontStyle = FontStyles.Bold;
        AITutorHoldToTalkGesture gesture = voiceHoldRoot.AddComponent<AITutorHoldToTalkGesture>();
        gesture.PointerPressed = HandleVoicePressStarted;
        gesture.PointerDragged = HandleVoicePressDragged;
        gesture.PointerReleased = HandleVoicePressReleased;
        gesture.PointerCancelled = HandleVoiceGestureCancelled;

        voiceGestureHint = LabSafetyUIFactory.Panel(phoneFrame, "AITutorVoiceGestureHint", new Vector2(0.12f, 0.18f), new Vector2(0.88f, 0.285f), new Color(0.04f, 0.08f, 0.14f, 0.90f));
        cancelGestureLabel = LabSafetyUIFactory.Text(voiceGestureHint.transform, "CancelVoiceHint", 13, new Vector2(0.04f, 0.12f), new Vector2(0.48f, 0.88f), TextAlignmentOptions.Center, Color.white);
        convertGestureLabel = LabSafetyUIFactory.Text(voiceGestureHint.transform, "ConvertVoiceHint", 13, new Vector2(0.52f, 0.12f), new Vector2(0.96f, 0.88f), TextAlignmentOptions.Center, Color.white);
        cancelGestureLabel.text = LocalizationManager.IsChinese ? "← 左上滑取消" : "← Slide up-left to cancel";
        convertGestureLabel.text = LocalizationManager.IsChinese ? "右上滑转文字 →" : "Slide up-right to convert →";
        CanvasGroup hintGroup = voiceGestureHint.AddComponent<CanvasGroup>();
        hintGroup.interactable = false;
        hintGroup.blocksRaycasts = false;
        Image hintImage = voiceGestureHint.GetComponent<Image>();
        if (hintImage != null) hintImage.raycastTarget = false;
        voiceGestureHint.SetActive(false);

        SetVoiceComposerMode(false);
    }

    private void BuildLauncher()
    {
        launcherRoot = new GameObject("AITutorFloatingLauncher", typeof(RectTransform));
        launcherRoot.transform.SetParent(safeRoot, false);
        RectTransform launcherRect = launcherRoot.GetComponent<RectTransform>();
        launcherRect.anchorMin = new Vector2(0.80f, 0.70f);
        launcherRect.anchorMax = new Vector2(0.97f, 0.90f);
        launcherRect.offsetMin = Vector2.zero;
        launcherRect.offsetMax = Vector2.zero;

        Image image = launcherRoot.AddComponent<Image>();
        image.sprite = launcherSprite != null ? launcherSprite : birdSprite;
        image.preserveAspect = true;
        image.color = image.sprite == null ? Color.clear : Color.white;
        image.raycastTarget = true;

        Button button = launcherRoot.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => recognitionManager?.ToggleAITutorPanel());
        LabSafetyUIAnimator.AddPressFeedback(button);

        Shadow shadow = launcherRoot.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.22f);
        shadow.effectDistance = new Vector2(0f, -5f);
        launcherRoot.SetActive(false);
    }

    private void BuildMicrophoneIcon(Transform parent)
    {
        voiceIconParts.Clear();
        AddVoiceIconPart(parent, "MicHead", new Vector2(0.40f, 0.40f), new Vector2(0.60f, 0.72f), TutorGold);
        AddVoiceIconPart(parent, "MicStem", new Vector2(0.48f, 0.26f), new Vector2(0.52f, 0.43f), TutorGold);
        AddVoiceIconPart(parent, "MicBase", new Vector2(0.36f, 0.22f), new Vector2(0.64f, 0.27f), TutorGold);
        AddVoiceIconPart(parent, "MicLeftArc", new Vector2(0.32f, 0.36f), new Vector2(0.37f, 0.58f), TutorGold);
        AddVoiceIconPart(parent, "MicRightArc", new Vector2(0.63f, 0.36f), new Vector2(0.68f, 0.58f), TutorGold);
    }

    private void BuildKeyboardIcon(Transform parent)
    {
        keyboardIconParts.Clear();
        for (int row = 0; row < 2; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                float x = 0.31f + column * 0.14f;
                float y = 0.43f + row * 0.14f;
                AddKeyboardIconPart(parent, $"KeyboardKey{row}{column}", new Vector2(x, y), new Vector2(x + 0.09f, y + 0.08f));
            }
        }
        AddKeyboardIconPart(parent, "KeyboardSpace", new Vector2(0.36f, 0.30f), new Vector2(0.64f, 0.37f));
    }

    private void AddKeyboardIconPart(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject part = LabSafetyUIFactory.Panel(parent, name, anchorMin, anchorMax, TutorGold);
        Image image = part.GetComponent<Image>();
        image.raycastTarget = false;
        keyboardIconParts.Add(image);
    }

    private void AddVoiceIconPart(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        GameObject part = LabSafetyUIFactory.Panel(parent, name, anchorMin, anchorMax, color);
        Image image = part.GetComponent<Image>();
        image.raycastTarget = false;
        voiceIconParts.Add(image);
    }

    private void SetVoiceIconColor(Color color)
    {
        for (int i = 0; i < voiceIconParts.Count; i++)
        {
            if (voiceIconParts[i] != null)
            {
                voiceIconParts[i].color = color;
            }
        }
    }

    private void RefreshDeviceLabel()
    {
        if (deviceLabel == null)
        {
            return;
        }

        EquipmentData equipment = recognitionManager != null ? recognitionManager.CurrentDeviceInfo : null;
        deviceLabel.text = equipment != null
            ? (LocalizationManager.IsChinese ? "当前设备：" : "Current equipment: ") + equipment.LocalizedDisplayName
            : (LocalizationManager.IsChinese ? "当前设备：未识别" : "Current equipment: Not recognized");
    }

    private void SendQuestion()
    {
        if (inputField == null)
        {
            return;
        }

        string question = inputField.text == null ? string.Empty : inputField.text.Trim();
        if (string.IsNullOrWhiteSpace(question))
        {
            return;
        }

        CancelActiveRequests();
        inputField.text = string.Empty;
        RefreshDeviceLabel();
        AddBubble(LocalizationManager.IsChinese ? "我" : "Me", question, true);
        AddBubble(LocalizationManager.IsChinese ? "导师" : "Tutor", "...", false);
        SetWaiting(true);

        EquipmentData equipment = recognitionManager != null ? recognitionManager.CurrentDeviceInfo : null;
        IReadOnlyList<EquipmentData> available = safetyContentManager != null ? safetyContentManager.equipments : new List<EquipmentData>();
        string mode = recognitionManager != null ? recognitionManager.currentMode.ToString() : "ARExperience";

        int requestVersion = ++tutorRequestVersion;
        activeTutorRequest = StartCoroutine(RunTutorRequest(requestVersion, equipment, question, available, mode));
    }

    private IEnumerator RunTutorRequest(
        int requestVersion,
        EquipmentData equipment,
        string question,
        IReadOnlyList<EquipmentData> available,
        string mode)
    {
        AiTutorResponse response = null;
        yield return adapter.AskAsync(equipment, question, available, mode, value => response = value);
        if (requestVersion != tutorRequestVersion)
        {
            yield break;
        }

        activeTutorRequest = null;
        ReplaceLastTutorPlaceholder(FormatAnswerWithSources(response));
        SetWaiting(false);
    }

    private static string FormatAnswerWithSources(AiTutorResponse response)
    {
        string answer = response != null && !string.IsNullOrWhiteSpace(response.answer)
            ? response.answer.Trim()
            : (LocalizationManager.IsChinese ? "AI 服务暂时没有返回内容。" : "AI service returned no content.");

        if (response == null || response.citations == null || response.citations.Length == 0)
        {
            return answer;
        }

        List<string> labels = new List<string>();
        string sourceType = "local";
        foreach (AiTutorCitation citation in response.citations)
        {
            if (citation == null || string.IsNullOrWhiteSpace(citation.sourceDocument)) continue;
            sourceType = string.IsNullOrWhiteSpace(citation.sourceType) ? sourceType : citation.sourceType;
            string label = Path.GetFileName(citation.sourceDocument.Trim());
            if (!labels.Contains(label)) labels.Add(label);
            if (labels.Count >= 2) break;
        }

        if (labels.Count == 0)
        {
            return answer;
        }

        string prefix = string.Equals(sourceType, "network", StringComparison.OrdinalIgnoreCase)
            ? (LocalizationManager.IsChinese ? "来源：网络" : "Source: Web")
            : (LocalizationManager.IsChinese ? "来源：实验室资料" : "Source: Lab material");
        return answer + "\n\n" + prefix + " · " + string.Join("；", labels);
    }

    private void SetVoiceComposerMode(bool voiceMode)
    {
        if (isRecording)
        {
            return;
        }

        voiceComposerMode = voiceMode;
        if (textInputRoot != null) textInputRoot.SetActive(!voiceMode);
        if (sendButton != null) sendButton.gameObject.SetActive(!voiceMode);
        if (voiceHoldRoot != null) voiceHoldRoot.SetActive(voiceMode);

        foreach (Image image in voiceIconParts)
        {
            if (image != null) image.gameObject.SetActive(!voiceMode);
        }

        foreach (Image image in keyboardIconParts)
        {
            if (image != null) image.gameObject.SetActive(voiceMode);
        }

        ResetVoiceHoldPresentation();
    }

    private void HandleVoicePressStarted(Vector2 screenPosition)
    {
        if (!voiceComposerMode || voicePressActive || isRecording || isTranscribing)
        {
            return;
        }

        CancelActiveRequests();
        voicePressActive = true;
        voicePressStartPosition = screenPosition;
        voiceReleaseAction = VoiceReleaseAction.Send;
        if (voiceGestureHint != null) voiceGestureHint.SetActive(true);
        UpdateVoiceGesturePresentation();
        StartVoiceRecording();
    }

    private void HandleVoicePressDragged(Vector2 delta)
    {
        if (!voicePressActive)
        {
            return;
        }

        voiceReleaseAction = delta.y < 48f
            ? VoiceReleaseAction.Send
            : delta.x < 0f ? VoiceReleaseAction.Cancel : VoiceReleaseAction.ConvertToText;
        UpdateVoiceGesturePresentation();
    }

    private void HandleVoicePressReleased(Vector2 delta)
    {
        if (!voicePressActive)
        {
            return;
        }

        HandleVoicePressDragged(delta);
        voicePressActive = false;
        if (voiceGestureHint != null) voiceGestureHint.SetActive(false);
        Debug.Log($"AI tutor voice released: action={voiceReleaseAction}, delta={delta}");

        if (!isRecording)
        {
            ResetVoiceHoldPresentation();
            return;
        }

        if (voiceReleaseAction == VoiceReleaseAction.Cancel)
        {
            CancelVoiceRecording();
            return;
        }

        StopVoiceRecording(voiceReleaseAction == VoiceReleaseAction.Send);
    }

    private void HandleVoiceGestureCancelled()
    {
        voicePressActive = false;
        if (isRecording)
        {
            CancelVoiceRecording();
        }
        else
        {
            ResetVoiceHoldPresentation();
        }
    }

    private void StartVoiceRecording()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
        {
            UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
            AddBubble(LocalizationManager.IsChinese ? "系统" : "System", LocalizationManager.IsChinese ? "请允许麦克风权限后再点一次语音键。" : "Please allow microphone permission and tap voice again.", false);
            return;
        }
#endif
#if (UNITY_IOS && !UNITY_EDITOR) || UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
        if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
        {
            RequestMicrophonePermission();
            return;
        }
#endif
        BeginMicrophoneRecording();
    }

    private void EnsureMicrophonePermission()
    {
#if (UNITY_IOS && !UNITY_EDITOR) || UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
        if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
        {
            RequestMicrophonePermission();
        }
#endif
    }

    private void RequestMicrophonePermission()
    {
        if (microphonePermissionRequest == null)
        {
            microphonePermissionRequest = StartCoroutine(RequestMicrophonePermissionRoutine());
        }
    }

    private IEnumerator RequestMicrophonePermissionRoutine()
    {
        yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
        microphonePermissionRequest = null;
        if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
        {
            AddBubble(string.Empty, LocalizationManager.IsChinese
                ? "Unity 尚未获得麦克风权限。请在系统设置 → 隐私与安全性 → 麦克风中允许 Unity，然后重新打开 Play。"
                : "Unity does not have microphone permission. Allow Unity in System Settings > Privacy & Security > Microphone, then restart Play mode.", false);
            yield break;
        }

        if (voicePressActive)
        {
            BeginMicrophoneRecording();
        }
    }

    private void BeginMicrophoneRecording()
    {
        if (isRecording || (!string.IsNullOrEmpty(recordingDevice) && Microphone.IsRecording(recordingDevice)))
        {
            return;
        }

        if (Microphone.devices == null || Microphone.devices.Length == 0)
        {
            AddBubble(LocalizationManager.IsChinese ? "系统" : "System", LocalizationManager.IsChinese ? "未找到可用麦克风。" : "No microphone is available.", false);
            return;
        }

        recordingDevice = SelectRecordingDevice(Microphone.devices);
        recordingClip = Microphone.Start(recordingDevice, false, MaxRecordingSeconds, RecordingFrequency);
        if (recordingClip == null)
        {
            AddBubble(string.Empty, LocalizationManager.IsChinese ? "麦克风启动失败，请检查 Unity 或系统麦克风权限。" : "The microphone could not start. Check Unity and system microphone permissions.", false);
            recordingDevice = null;
            return;
        }

        isRecording = true;
        recordingStartedAt = Time.unscaledTime;
        SetVoiceRecordingVisual(true);
        Debug.Log("AI tutor recording with microphone: " + recordingDevice);
    }

    private void StopVoiceRecording(bool autoSend)
    {
        int position = Microphone.GetPosition(recordingDevice);
        float recordedSeconds = Time.unscaledTime - recordingStartedAt;
        Microphone.End(recordingDevice);
        isRecording = false;
        SetVoiceRecordingVisual(false);
        ResetVoiceHoldPresentation();

        if (recordingClip == null || recordedSeconds < 0.45f)
        {
            AddBubble(string.Empty, LocalizationManager.IsChinese ? "录音时间太短，请按住说完后再松开。" : "The recording was too short. Hold the bar while speaking, then release.", false);
            recordingClip = null;
            recordingDevice = null;
            return;
        }

        if (position <= 0)
        {
            AddBubble(string.Empty, LocalizationManager.IsChinese ? "麦克风没有产生有效采样，请检查系统输入设备或麦克风权限。" : "The microphone produced no samples. Check the system input device and microphone permission.", false);
            recordingClip = null;
            recordingDevice = null;
            return;
        }

        byte[] wavBytes = EncodeWav(recordingClip, position, out float rmsLevel, out float peakLevel);
        Debug.Log($"AI tutor voice captured: seconds={recordedSeconds:0.00}, samples={position}, wavBytes={wavBytes.Length}, rms={rmsLevel:0.000000}, peak={peakLevel:0.000000}, autoSend={autoSend}");
#if UNITY_EDITOR
        string debugRecordingPath = Path.Combine(Application.temporaryCachePath, "AITutorLastRecording.wav");
        File.WriteAllBytes(debugRecordingPath, wavBytes);
        Debug.Log("AI tutor debug recording saved: " + debugRecordingPath);
#endif
        recordingClip = null;
        recordingDevice = null;
        if (rmsLevel < 0.0008f || peakLevel < 0.005f)
        {
            AddBubble(string.Empty, LocalizationManager.IsChinese
                ? "麦克风已开启，但录到的声音音量过低。请检查 macOS 的输入音量，并确认 Unity 已获准使用麦克风。"
                : "The microphone is active, but the recorded level is too low. Check the system input level and Unity microphone permission.", false);
            return;
        }

        if (activeSpeechRequest != null)
        {
            StopCoroutine(activeSpeechRequest);
        }
        isTranscribing = true;
        SetVoiceTranscribingPresentation(true);
        activeSpeechRequest = StartCoroutine(TranscribeVoice(wavBytes, autoSend));
    }

    private IEnumerator TranscribeVoice(byte[] wavBytes, bool autoSend)
    {
        speechClient = speechClient != null ? speechClient : LocalSpeechTranscriptionClient.EnsureInstance();
        SetWaiting(true);

        string transcript = string.Empty;
        string error = string.Empty;
        Debug.Log($"AI tutor transcription request started: wavBytes={wavBytes.Length}");
        yield return speechClient.TranscribeAudio(
            wavBytes,
            value => transcript = value,
            value => error = value);

        isTranscribing = false;
        SetVoiceTranscribingPresentation(false);
        SetWaiting(false);
        activeSpeechRequest = null;
        Debug.Log(string.IsNullOrWhiteSpace(error)
            ? $"AI tutor transcription completed: {transcript}"
            : $"AI tutor transcription failed: {error}");

        if (!string.IsNullOrWhiteSpace(error))
        {
            AddBubble(LocalizationManager.IsChinese ? "系统" : "System", error, false);
            yield break;
        }

        inputField.text = transcript;
        if (autoSend)
        {
            SendQuestion();
        }
        else
        {
            SetVoiceComposerMode(false);
            inputField.ActivateInputField();
        }
    }

    private void CancelVoiceRecording()
    {
        Microphone.End(recordingDevice);
        recordingClip = null;
        recordingDevice = null;
        isRecording = false;
        SetVoiceRecordingVisual(false);
        ResetVoiceHoldPresentation();
    }

    private static string SelectRecordingDevice(string[] devices)
    {
        if (devices == null || devices.Length == 0) return null;
        string preferred = Array.Find(devices, name => !string.IsNullOrWhiteSpace(name) &&
            (name.IndexOf("MacBook", StringComparison.OrdinalIgnoreCase) >= 0 ||
             name.IndexOf("Built-in", StringComparison.OrdinalIgnoreCase) >= 0 ||
             name.IndexOf("内建", StringComparison.OrdinalIgnoreCase) >= 0));
        return string.IsNullOrWhiteSpace(preferred) ? devices[0] : preferred;
    }

    private void UpdateVoiceGesturePresentation()
    {
        if (voiceHoldLabel != null)
        {
            voiceHoldLabel.text = voiceReleaseAction == VoiceReleaseAction.Cancel
                ? (LocalizationManager.IsChinese ? "松开取消" : "Release to cancel")
                : voiceReleaseAction == VoiceReleaseAction.ConvertToText
                    ? (LocalizationManager.IsChinese ? "松开转文字" : "Release to convert")
                    : (LocalizationManager.IsChinese ? "松开发送，上滑选择" : "Release to send, slide up for options");
        }

        if (cancelGestureLabel != null)
        {
            cancelGestureLabel.color = voiceReleaseAction == VoiceReleaseAction.Cancel ? TutorGold : Color.white;
        }

        if (convertGestureLabel != null)
        {
            convertGestureLabel.color = voiceReleaseAction == VoiceReleaseAction.ConvertToText ? TutorGold : Color.white;
        }
    }

    private void UpdateVoiceRecordingTimer()
    {
        if (!voicePressActive || !isRecording || voiceHoldLabel == null || voiceReleaseAction != VoiceReleaseAction.Send)
        {
            return;
        }

        float seconds = Mathf.Max(0f, Time.unscaledTime - recordingStartedAt);
        voiceHoldLabel.text = LocalizationManager.IsChinese
            ? $"正在录音 {seconds:0.0}s · 松开发送"
            : $"Recording {seconds:0.0}s · Release to send";
    }

    private void ResetVoiceHoldPresentation()
    {
        if (voiceHoldLabel != null)
        {
            voiceHoldLabel.text = LocalizationManager.IsChinese ? "按住说话" : "Hold to talk";
        }

        if (voiceGestureHint != null) voiceGestureHint.SetActive(false);
    }

    private void StopRecordingIfNeeded()
    {
        if (isRecording)
        {
            Microphone.End(recordingDevice);
        }

        recordingClip = null;
        recordingDevice = null;
        isRecording = false;
        voicePressActive = false;
        SetVoiceRecordingVisual(false);
        ResetVoiceHoldPresentation();
    }

    private void CancelActiveRequests()
    {
        tutorRequestVersion++;
        if (activeTutorRequest != null)
        {
            StopCoroutine(activeTutorRequest);
            activeTutorRequest = null;
            RemoveLastTutorPlaceholder();
        }

        if (activeSpeechRequest != null)
        {
            speechClient?.CancelActiveRequest();
            StopCoroutine(activeSpeechRequest);
            activeSpeechRequest = null;
            isTranscribing = false;
            SetVoiceTranscribingPresentation(false);
        }

        SetWaiting(false);
    }

    private void RemoveLastTutorPlaceholder()
    {
        if (messageContent == null) return;
        TMP_Text[] texts = messageContent.GetComponentsInChildren<TMP_Text>(true);
        for (int i = texts.Length - 1; i >= 0; i--)
        {
            if (texts[i] == null || texts[i].name != "TutorMessage" || texts[i].text != "...") continue;
            Transform bubble = texts[i].transform.parent;
            Transform row = bubble != null ? bubble.parent : null;
            if (row != null) Destroy(row.gameObject);
            return;
        }
    }

    private void AddBubble(string speaker, string message, bool mine)
    {
        GameObject row = new GameObject(mine ? "AITutorUserBubbleRow" : "AITutorTutorBubbleRow", typeof(RectTransform));
        row.transform.SetParent(messageContent, false);

        HorizontalLayoutGroup rowLayout = row.AddComponent<HorizontalLayoutGroup>();
        rowLayout.childAlignment = mine ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;

        GameObject bubble = LabSafetyUIFactory.Panel(row.transform, "Bubble", Vector2.zero, Vector2.zero, mine ? new Color(0.82f, 0.90f, 0.98f, 0.95f) : new Color(0.92f, 0.96f, 1f, 0.95f));
        Image bubbleImage = bubble.GetComponent<Image>();
        if (bubbleImage != null)
        {
            messageBubbleSprite = messageBubbleSprite != null ? messageBubbleSprite : CreateRoundedSprite(256, 24, 4);
            bubbleImage.sprite = messageBubbleSprite;
            bubbleImage.type = Image.Type.Sliced;
            bubbleImage.raycastTarget = false;
        }
        RectTransform bubbleRect = bubble.GetComponent<RectTransform>();
        bubbleRect.anchorMin = new Vector2(0f, 1f);
        bubbleRect.anchorMax = new Vector2(0f, 1f);
        bubbleRect.pivot = new Vector2(0f, 1f);
        bubbleRect.sizeDelta = Vector2.zero;
        LabSafetyUIFactory.AddSoftShadow(bubble, new Vector2(0f, -2f), 0.11f);

        VerticalLayoutGroup bubbleLayout = bubble.AddComponent<VerticalLayoutGroup>();
        bubbleLayout.padding = new RectOffset(12, 12, 9, 11);
        bubbleLayout.spacing = 0;
        bubbleLayout.childControlWidth = true;
        bubbleLayout.childControlHeight = true;
        bubbleLayout.childForceExpandWidth = true;
        bubbleLayout.childForceExpandHeight = false;

        TMP_Text body = CreateBubbleText(bubble.transform, "Message", message, 14, new Color(0.08f, 0.12f, 0.18f, 1f), FontStyles.Normal);
        body.name = mine ? "UserMessage" : "TutorMessage";

        float bubbleWidth = CalculateBubbleWidth(body, message);
        LayoutElement layoutElement = bubble.AddComponent<LayoutElement>();
        layoutElement.preferredWidth = bubbleWidth;
        layoutElement.minWidth = bubbleWidth;
        layoutElement.flexibleWidth = 0f;
        layoutElement.preferredHeight = -1f;

        LayoutElement bodyLayout = body.GetComponent<LayoutElement>();
        if (bodyLayout != null)
        {
            bodyLayout.preferredWidth = Mathf.Max(30f, bubbleWidth - 24f);
        }

        StartCoroutine(ScrollToBottomNextFrame());
    }

    private TMP_Text CreateBubbleText(Transform parent, string name, string text, int size, Color color, FontStyles style)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = textObject.AddComponent<TextMeshProUGUI>();
        LocalizationManager.ApplyCurrentFont(tmp);
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.TopLeft;
        tmp.enableWordWrapping = true;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;

        LayoutElement layout = textObject.AddComponent<LayoutElement>();
        layout.preferredWidth = Mathf.Max(96f, bubbleMaxWidth - 24f);
        return tmp;
    }

    private float CalculateBubbleWidth(TMP_Text text, string message)
    {
        const float horizontalPadding = 24f;
        float availableTextWidth = Mathf.Max(30f, bubbleMaxWidth - horizontalPadding);
        string value = message ?? string.Empty;
        float measuredWidth = 0f;
        string[] lines = value.Split('\n');
        foreach (string line in lines)
        {
            measuredWidth = Mathf.Max(measuredWidth, text.GetPreferredValues(line).x);
            measuredWidth = Mathf.Max(measuredWidth, EstimateLineWidth(line, text.fontSize));
        }

        return Mathf.Clamp(Mathf.Min(measuredWidth, availableTextWidth) + horizontalPadding, 68f, bubbleMaxWidth);
    }

    private static float EstimateLineWidth(string line, float fontSize)
    {
        float width = 0f;
        foreach (char character in line ?? string.Empty)
        {
            if (char.IsWhiteSpace(character))
            {
                width += fontSize * 0.34f;
            }
            else if (character > 255)
            {
                width += fontSize;
            }
            else
            {
                width += fontSize * 0.58f;
            }
        }

        return width;
    }

    private void ReplaceLastTutorPlaceholder(string answer)
    {
        TMP_Text[] texts = messageContent.GetComponentsInChildren<TMP_Text>(true);
        for (int i = texts.Length - 1; i >= 0; i--)
        {
            if (texts[i] != null && texts[i].name == "TutorMessage" && texts[i].text == "...")
            {
                texts[i].text = answer;
                RecalculateBubbleWidth(texts[i], answer);
                StartCoroutine(ScrollToBottomNextFrame());
                return;
            }
        }

        AddBubble(LocalizationManager.IsChinese ? "导师" : "Tutor", answer, false);
    }

    private void RecalculateBubbleWidth(TMP_Text body, string message)
    {
        if (body == null || body.transform.parent == null)
        {
            return;
        }

        float bubbleWidth = CalculateBubbleWidth(body, message);
        LayoutElement bodyLayout = body.GetComponent<LayoutElement>();
        if (bodyLayout != null)
        {
            bodyLayout.preferredWidth = Mathf.Max(30f, bubbleWidth - 24f);
        }

        LayoutElement bubbleLayout = body.transform.parent.GetComponent<LayoutElement>();
        if (bubbleLayout != null)
        {
            bubbleLayout.preferredWidth = bubbleWidth;
            bubbleLayout.minWidth = bubbleWidth;
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(messageContent);
    }

    private IEnumerator ScrollToBottomNextFrame()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        if (scrollRect != null)
        {
            scrollRect.verticalNormalizedPosition = 0f;
        }
    }

    private void SetWaiting(bool waiting)
    {
        isWaiting = waiting;
        if (sendButton != null)
        {
            sendButton.interactable = true;
        }

        if (voiceButton != null)
        {
            voiceButton.interactable = true;
        }

        if (sendLabel != null)
        {
            sendLabel.text = LocalizationManager.IsChinese ? "发送" : "Send";
        }

        if (scrollRect != null) scrollRect.enabled = true;
    }

    private void SetVoiceRecordingVisual(bool active)
    {
        if (voiceButton == null)
        {
            return;
        }

        Image image = voiceButton.targetGraphic as Image;
        if (image != null)
        {
            image.color = active ? TutorGold : new Color(0.02f, 0.08f, 0.16f, 0.96f);
        }

        if (voiceLabel != null)
        {
            voiceLabel.text = string.Empty;
        }

        if (inputPlaceholder != null)
        {
            inputPlaceholder.text = active
                ? (LocalizationManager.IsChinese ? "正在录音，再点一次结束" : "Recording... tap again to stop")
                : (LocalizationManager.IsChinese ? "向导师提问..." : "Ask the tutor...");
        }

        SetVoiceIconColor(active ? LabSafetyUIFactory.TextDark : TutorGold);
    }

    private void SetVoiceTranscribingPresentation(bool active)
    {
        if (voiceHoldLabel != null)
        {
            voiceHoldLabel.text = active
                ? (LocalizationManager.IsChinese ? "正在转写，请稍候..." : "Transcribing, please wait...")
                : (LocalizationManager.IsChinese ? "按住说话" : "Hold to talk");
        }

        Image holdImage = voiceHoldRoot != null ? voiceHoldRoot.GetComponent<Image>() : null;
        if (holdImage != null)
        {
            holdImage.color = active
                ? new Color(0.80f, 0.86f, 0.93f, 0.92f)
                : new Color(0.94f, 0.97f, 1f, 0.92f);
        }
    }

    private void ApplySafeArea(bool force = false)
    {
        if (safeRoot == null)
        {
            return;
        }

        Rect area = Screen.safeArea;
        if (!force && area == lastSafeArea)
        {
            return;
        }

        lastSafeArea = area;
        Vector2 min = area.position;
        Vector2 max = area.position + area.size;
        min.x /= Screen.width;
        min.y /= Screen.height;
        max.x /= Screen.width;
        max.y /= Screen.height;
        safeRoot.anchorMin = min;
        safeRoot.anchorMax = max;

        bool landscape = Screen.width >= Screen.height;
        phoneFrame.anchorMin = landscape ? new Vector2(0.26f, 0.08f) : new Vector2(0.06f, 0.08f);
        phoneFrame.anchorMax = landscape ? new Vector2(0.86f, 0.88f) : new Vector2(0.94f, 0.82f);
        phoneFrame.offsetMin = Vector2.zero;
        phoneFrame.offsetMax = Vector2.zero;

        float frameWidth = Screen.width * Mathf.Max(0.1f, phoneFrame.anchorMax.x - phoneFrame.anchorMin.x);
        float scaleFactor = GetComponentInParent<Canvas>() != null ? GetComponentInParent<Canvas>().scaleFactor : 1f;
        bubbleMaxWidth = Mathf.Clamp((frameWidth / Mathf.Max(0.1f, scaleFactor)) * 0.90f, 260f, landscape ? 440f : 340f);

        if (launcherRoot != null)
        {
            RectTransform launcherRect = launcherRoot.GetComponent<RectTransform>();
            launcherRect.anchorMin = landscape ? new Vector2(0.86f, 0.80f) : new Vector2(0.78f, 0.82f);
            launcherRect.anchorMax = landscape ? new Vector2(0.97f, 0.99f) : new Vector2(0.97f, 0.995f);
            launcherRect.offsetMin = Vector2.zero;
            launcherRect.offsetMax = Vector2.zero;
        }
    }

    private static byte[] EncodeWav(AudioClip clip, int sampleCount, out float rmsLevel, out float peakLevel)
    {
        int channels = clip.channels;
        float[] samples = new float[sampleCount * channels];
        clip.GetData(samples, 0);
        double squareSum = 0d;
        float peak = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float absolute = Mathf.Abs(samples[i]);
            peak = Mathf.Max(peak, absolute);
            squareSum += samples[i] * samples[i];
        }
        rmsLevel = samples.Length > 0 ? Mathf.Sqrt((float)(squareSum / samples.Length)) : 0f;
        peakLevel = peak;

        using (MemoryStream stream = new MemoryStream())
        using (BinaryWriter writer = new BinaryWriter(stream))
        {
            int byteCount = samples.Length * 2;
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + byteCount);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)channels);
            writer.Write(clip.frequency);
            writer.Write(clip.frequency * channels * 2);
            writer.Write((short)(channels * 2));
            writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            writer.Write(byteCount);

            for (int i = 0; i < samples.Length; i++)
            {
                float sample = Mathf.Clamp(samples[i], -1f, 1f);
                writer.Write((short)(sample * short.MaxValue));
            }

            return stream.ToArray();
        }
    }

    private static Sprite CreateRoundedSprite(int size, int radius, int supersample)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        Color32[] colors = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float coverage = 0f;
                for (int sy = 0; sy < supersample; sy++)
                {
                    for (int sx = 0; sx < supersample; sx++)
                    {
                        float px = x + (sx + 0.5f) / supersample;
                        float py = y + (sy + 0.5f) / supersample;
                        float dx = px < radius ? radius - px : px > size - radius ? px - (size - radius) : 0f;
                        float dy = py < radius ? radius - py : py > size - radius ? py - (size - radius) : 0f;
                        if (dx * dx + dy * dy <= radius * radius)
                        {
                            coverage += 1f;
                        }
                    }
                }

                byte alpha = (byte)Mathf.RoundToInt(255f * coverage / (supersample * supersample));
                colors[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }

        texture.SetPixels32(colors);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
    }

    private static Sprite LoadTutorSprite(string resourcePath)
    {
        Sprite sprite = Resources.Load<Sprite>(resourcePath);
        if (sprite != null)
        {
            return sprite;
        }

        Texture2D texture = Resources.Load<Texture2D>(resourcePath);
        if (texture == null)
        {
            UnityEngine.Object[] assets = Resources.LoadAll(resourcePath);
            foreach (UnityEngine.Object asset in assets)
            {
                if (asset is Sprite loadedSprite)
                {
                    return loadedSprite;
                }

                if (asset is Texture2D loadedTexture)
                {
                    texture = loadedTexture;
                    break;
                }
            }
        }

        if (texture == null)
        {
            Debug.LogWarning("Missing AI tutor image resource: " + resourcePath);
            return null;
        }

        return Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            Mathf.Max(texture.width, texture.height));
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject rectObject = new GameObject(name, typeof(RectTransform));
        RectTransform rect = rectObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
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

    private enum VoiceReleaseAction
    {
        Send,
        Cancel,
        ConvertToText
    }
}

public sealed class AITutorHoldToTalkGesture : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IEndDragHandler
{
    public Action<Vector2> PointerPressed;
    public Action<Vector2> PointerDragged;
    public Action<Vector2> PointerReleased;
    public Action PointerCancelled;

    private Vector2 pressPosition;
    private Vector2 lastPosition;
    private bool pressed;

    private void Update()
    {
        if (!pressed || EventSystem.current == null || EventSystem.current.currentInputModule == null)
        {
            return;
        }

        BaseInput activeInput = EventSystem.current.currentInputModule.input;
        if (activeInput != null && activeInput.GetMouseButtonUp(0))
        {
            ReleaseAt(activeInput.mousePosition);
        }
    }

    private void OnDisable()
    {
        CancelPress();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) CancelPress();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pressPosition = eventData.position;
        lastPosition = eventData.position;
        pressed = true;
        PointerPressed?.Invoke(eventData.position);
    }

    public void OnDrag(PointerEventData eventData)
    {
        lastPosition = eventData.position;
        PointerDragged?.Invoke(eventData.position - pressPosition);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        ReleaseAt(eventData.position);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        ReleaseAt(eventData != null ? eventData.position : lastPosition);
    }

    private void ReleaseAt(Vector2 position)
    {
        if (!pressed) return;
        pressed = false;
        PointerReleased?.Invoke(position - pressPosition);
    }

    private void CancelPress()
    {
        if (!pressed) return;
        pressed = false;
        PointerCancelled?.Invoke();
    }
}
