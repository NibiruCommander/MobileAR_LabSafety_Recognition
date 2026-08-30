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
    private const int RecordingFrequency = 48000;
    private const int GuestRequestLimit = 10;
    private const float GuestRequestWindowSeconds = 15f * 60f;
    private static Sprite messageBubbleSprite;
    private static readonly Queue<float> GuestRequestTimes = new Queue<float>();
    private static readonly Color TutorGold = new Color(0.86f, 0.66f, 0.23f, 1f);
    private static readonly Color GlassPanel = new Color(0.05f, 0.09f, 0.15f, 0.66f);
    private static readonly Color GlassRow = new Color(1f, 1f, 1f, 0.14f);

    public RecognitionManager recognitionManager;
    public SafetyContentManager safetyContentManager;
    public AITutorIntegrationAdapter adapter;
    public LocalSpeechTranscriptionClient speechClient;
    public GameObject panelRoot;
    public GameObject launcherRoot;
    public GameObject launcherHintRoot;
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
    private TMP_Text launcherHintText;
    private readonly RectTransform[] launcherHintDotRects = new RectTransform[3];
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
    private Coroutine launcherHintRoutine;
    private int tutorRequestVersion;
    private Rect lastSafeArea;
    private bool launcherRaisedForDetail;
    private bool launcherPlacementInitialized;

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
        UpdateLauncherPlacement();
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
        HideLauncherHint();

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

    public void ShowLauncher(RecognitionManager manager, bool showGuidance = false)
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
        if (showGuidance)
        {
            ShowLauncherHint();
        }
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
        HideLauncherHint();
    }

    public void HideLauncherGuidance()
    {
        HideLauncherHint();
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
        TMP_Text aiText = LabSafetyUIFactory.Text(aiBadge.transform, "AITutorAIBadgeText", LabSafetyTextRole.AIButton, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, new Color(0.03f, 0.10f, 0.18f, 1f));
        aiText.text = "AI";

        TMP_Text title = LabSafetyUIFactory.Text(header.transform, "AITutorTitle", LabSafetyTextRole.AIPageTitle, new Vector2(0.19f, 0.47f), new Vector2(0.79f, 0.90f), TextAlignmentOptions.Left, Color.white, true);
        title.text = "HKUST AI Tutor";

        deviceLabel = LabSafetyUIFactory.Text(header.transform, "AITutorDevice", LabSafetyTextRole.AISecondary, new Vector2(0.19f, 0.10f), new Vector2(0.79f, 0.48f), TextAlignmentOptions.Left, new Color(0.86f, 0.91f, 0.98f, 0.94f), true);
        deviceLabel.overflowMode = TextOverflowModes.Ellipsis;

        Button close = LabSafetyUIFactory.Button(header.transform, "CloseAITutor", "X", LabSafetyTextRole.AIButton, new Vector2(0.86f, 0.18f), new Vector2(0.96f, 0.82f), new Color(0.05f, 0.09f, 0.18f, 0.94f), TutorGold);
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

        TMP_Text inputText = LabSafetyUIFactory.Text(textInputRoot.transform, "Text", LabSafetyTextRole.AIBody, new Vector2(0.06f, 0.12f), new Vector2(0.94f, 0.88f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextDark);
        inputText.overflowMode = TextOverflowModes.ScrollRect;
        inputPlaceholder = LabSafetyUIFactory.Text(textInputRoot.transform, "Placeholder", LabSafetyTextRole.AISecondary, new Vector2(0.06f, 0.12f), new Vector2(0.94f, 0.88f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextMuted);
        inputPlaceholder.text = LocalizationManager.IsChinese ? "向导师提问..." : "Ask the tutor...";
        inputField.textComponent = inputText;
        inputField.placeholder = inputPlaceholder;

        sendButton = LabSafetyUIFactory.Button(composer.transform, "AITutorSend", LocalizationManager.IsChinese ? "发送" : "Send", LabSafetyTextRole.AIButton, new Vector2(0.80f, 0.18f), new Vector2(0.97f, 0.82f), TutorGold, LabSafetyUIFactory.TextDark);
        sendLabel = sendButton.GetComponentInChildren<TMP_Text>();
        sendButton.onClick.AddListener(SendQuestion);

        voiceHoldRoot = LabSafetyUIFactory.Panel(composer.transform, "AITutorHoldToTalk", new Vector2(0.18f, 0.18f), new Vector2(0.97f, 0.82f), new Color(0.94f, 0.97f, 1f, 0.92f));
        voiceHoldLabel = LabSafetyUIFactory.Text(voiceHoldRoot.transform, "AITutorHoldToTalkLabel", LabSafetyTextRole.AIButton, new Vector2(0.05f, 0.10f), new Vector2(0.95f, 0.90f), TextAlignmentOptions.Center, LabSafetyUIFactory.TextDark, true);
        AITutorHoldToTalkGesture gesture = voiceHoldRoot.AddComponent<AITutorHoldToTalkGesture>();
        gesture.PointerPressed = HandleVoicePressStarted;
        gesture.PointerDragged = HandleVoicePressDragged;
        gesture.PointerReleased = HandleVoicePressReleased;
        gesture.PointerCancelled = HandleVoiceGestureCancelled;

        voiceGestureHint = LabSafetyUIFactory.Panel(phoneFrame, "AITutorVoiceGestureHint", new Vector2(0.12f, 0.18f), new Vector2(0.88f, 0.285f), new Color(0.04f, 0.08f, 0.14f, 0.90f));
        cancelGestureLabel = LabSafetyUIFactory.Text(voiceGestureHint.transform, "CancelVoiceHint", LabSafetyTextRole.AISecondary, new Vector2(0.04f, 0.12f), new Vector2(0.48f, 0.88f), TextAlignmentOptions.Center, Color.white, true);
        convertGestureLabel = LabSafetyUIFactory.Text(voiceGestureHint.transform, "ConvertVoiceHint", LabSafetyTextRole.AISecondary, new Vector2(0.52f, 0.12f), new Vector2(0.96f, 0.88f), TextAlignmentOptions.Center, Color.white, true);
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
        launcherRect.anchorMin = new Vector2(0.73f, 0.74f);
        launcherRect.anchorMax = new Vector2(0.99f, 0.99f);
        launcherRect.offsetMin = Vector2.zero;
        launcherRect.offsetMax = Vector2.zero;

        Image image = launcherRoot.AddComponent<Image>();
        image.sprite = launcherSprite != null ? launcherSprite : birdSprite;
        image.preserveAspect = true;
        image.color = image.sprite == null ? Color.clear : Color.white;
        image.raycastTarget = true;
        // Ignore the transparent area around the bird so nearby detail buttons remain clickable.
        if (image.sprite != null)
        {
            image.alphaHitTestMinimumThreshold = 0.12f;
        }

        Button button = launcherRoot.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => recognitionManager?.ToggleAITutorPanel());
        LabSafetyUIAnimator.AddPressFeedback(button);

        Shadow shadow = launcherRoot.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.22f);
        shadow.effectDistance = new Vector2(0f, -5f);

        BuildLauncherHint();
        launcherRoot.SetActive(false);
    }

    private void BuildLauncherHint()
    {
        Color bubbleColor = new Color(0.96f, 0.98f, 1f, 0.96f);
        Color borderColor = new Color(0.10f, 0.18f, 0.29f, 0.54f);
        launcherHintRoot = new GameObject("AITutorLauncherHint", typeof(RectTransform), typeof(CanvasRenderer));
        launcherHintRoot.transform.SetParent(safeRoot, false);
        RectTransform hintRect = launcherHintRoot.GetComponent<RectTransform>();
        hintRect.anchorMin = new Vector2(0.31f, 0.90f);
        hintRect.anchorMax = new Vector2(0.72f, 0.96f);
        hintRect.offsetMin = Vector2.zero;
        hintRect.offsetMax = Vector2.zero;

        SmoothSpeechBubbleGraphic bubbleGraphic = launcherHintRoot.AddComponent<SmoothSpeechBubbleGraphic>();
        bubbleGraphic.fillColor = bubbleColor;
        bubbleGraphic.borderColor = borderColor;
        bubbleGraphic.borderWidth = 1.25f;
        bubbleGraphic.cornerRadius = 24f;
        bubbleGraphic.tailWidth = 23f;
        bubbleGraphic.tailHeight = 16f;
        bubbleGraphic.edgeFeather = 1.1f;
        bubbleGraphic.raycastTarget = true;

        launcherHintText = LabSafetyUIFactory.Text(launcherHintRoot.transform, "AITutorLauncherHintText", LabSafetyTextRole.AIButton, new Vector2(0.04f, 0.12f), new Vector2(0.73f, 0.88f), TextAlignmentOptions.Right, LabSafetyUIFactory.Navy, true);
        launcherHintText.fontSize = 18f;
        launcherHintText.fontSizeMin = 16f;
        launcherHintText.fontSizeMax = 19f;
        launcherHintText.fontStyle = FontStyles.Bold;
        launcherHintText.enableWordWrapping = false;

        for (int i = 0; i < launcherHintDotRects.Length; i++)
        {
            float xMin = 0.72f + i * 0.085f;
            TMP_Text dot = LabSafetyUIFactory.Text(launcherHintRoot.transform, "AITutorLauncherHintDot" + i, LabSafetyTextRole.AIButton, new Vector2(xMin, 0.18f), new Vector2(xMin + 0.085f, 0.82f), TextAlignmentOptions.Center, LabSafetyUIFactory.Navy, true);
            dot.fontSize = 16f;
            dot.fontSizeMin = 14f;
            dot.fontSizeMax = 16f;
            dot.fontStyle = FontStyles.Bold;
            dot.enableWordWrapping = false;
            dot.overflowMode = TextOverflowModes.Overflow;
            dot.text = LocalizationManager.IsChinese ? ".." : ".";
            launcherHintDotRects[i] = dot.GetComponent<RectTransform>();
            dot.gameObject.SetActive(false);
        }

        CanvasGroup group = launcherHintRoot.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = true;
        group.blocksRaycasts = true;

        Button hintButton = launcherHintRoot.AddComponent<Button>();
        hintButton.targetGraphic = bubbleGraphic;
        hintButton.onClick.AddListener(() => recognitionManager?.ToggleAITutorPanel());
        LabSafetyUIAnimator.AddPressFeedback(hintButton);
        launcherHintRoot.SetActive(false);
    }

    private void ShowLauncherHint()
    {
        HideLauncherHint();
        if (launcherHintRoot == null || launcherHintText == null)
        {
            return;
        }

        launcherHintRoot.SetActive(true);
        launcherHintRoot.transform.SetAsLastSibling();
        launcherHintRoutine = StartCoroutine(AnimateLauncherHint());
    }

    private void HideLauncherHint()
    {
        if (launcherHintRoutine != null)
        {
            StopCoroutine(launcherHintRoutine);
            launcherHintRoutine = null;
        }

        if (launcherHintRoot != null)
        {
            launcherHintRoot.SetActive(false);
        }

        SetLauncherHintDotsVisible(false);
    }

    private IEnumerator AnimateLauncherHint()
    {
        const float displaySeconds = 10f;
        const float fadeSeconds = 0.28f;
        string message = LocalizationManager.IsChinese ? "点击向我提问" : "Tap to ask me";
        CanvasGroup group = launcherHintRoot.GetComponent<CanvasGroup>();
        RectTransform rect = launcherHintRoot.GetComponent<RectTransform>();
        float elapsed = 0f;

        group.alpha = 0f;
        rect.localScale = Vector3.one * 0.92f;
        while (elapsed < fadeSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeSeconds);
            group.alpha = t;
            rect.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, t);
            yield return null;
        }

        launcherHintText.text = string.Empty;
        for (int i = 0; i < message.Length; i++)
        {
            launcherHintText.text = message.Substring(0, i + 1);
            yield return new WaitForSecondsRealtime(0.09f);
            elapsed += 0.09f;
        }

        SetLauncherHintDotsVisible(true);
        float waveTime = 0f;
        while (elapsed < displaySeconds - fadeSeconds)
        {
            float delta = Time.unscaledDeltaTime;
            elapsed += delta;
            waveTime += delta;
            for (int i = 0; i < launcherHintDotRects.Length; i++)
            {
                RectTransform dotRect = launcherHintDotRects[i];
                if (dotRect != null)
                {
                    dotRect.anchoredPosition = new Vector2(0f, Mathf.Sin(waveTime * 6f - i * 1.05f) * 4.5f);
                }
            }
            yield return null;
        }

        float fadeElapsed = 0f;
        while (fadeElapsed < fadeSeconds)
        {
            fadeElapsed += Time.unscaledDeltaTime;
            group.alpha = 1f - Mathf.Clamp01(fadeElapsed / fadeSeconds);
            yield return null;
        }

        launcherHintRoot.SetActive(false);
        launcherHintRoutine = null;
    }

    private void SetLauncherHintDotsVisible(bool visible)
    {
        for (int i = 0; i < launcherHintDotRects.Length; i++)
        {
            RectTransform dotRect = launcherHintDotRects[i];
            if (dotRect == null)
            {
                continue;
            }

            dotRect.anchoredPosition = Vector2.zero;
            dotRect.gameObject.SetActive(visible);
        }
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
        if (!TryConsumeGuestRequest())
        {
            AddBubble(
                LocalizationManager.IsChinese ? "导师" : "Tutor",
                LocalizationManager.IsChinese
                    ? "游客提问较频繁，请稍后再试。登录账号不会受到游客额度限制。"
                    : "The guest request limit has been reached. Please try later or log in.",
                false);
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

    private static bool TryConsumeGuestRequest()
    {
        if (AppSessionManager.EnsureInstance().IsAuthenticated)
        {
            return true;
        }

        float now = Time.realtimeSinceStartup;
        while (GuestRequestTimes.Count > 0 && now - GuestRequestTimes.Peek() >= GuestRequestWindowSeconds)
        {
            GuestRequestTimes.Dequeue();
        }
        if (GuestRequestTimes.Count >= GuestRequestLimit)
        {
            return false;
        }

        GuestRequestTimes.Enqueue(now);
        return true;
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
        yield return speechClient.TranscribeAudio(
            wavBytes,
            value => transcript = value,
            value => error = value);

        isTranscribing = false;
        SetVoiceTranscribingPresentation(false);
        SetWaiting(false);
        activeSpeechRequest = null;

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

        TMP_Text body = CreateBubbleText(bubble.transform, "Message", message, 18, new Color(0.08f, 0.12f, 0.18f, 1f), FontStyles.Normal);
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

        if (launcherHintRoot != null)
        {
            RectTransform hintRect = launcherHintRoot.GetComponent<RectTransform>();
            hintRect.anchorMin = landscape ? new Vector2(0.57f, 0.87f) : new Vector2(0.31f, 0.90f);
            hintRect.anchorMax = landscape ? new Vector2(0.84f, 0.97f) : new Vector2(0.72f, 0.96f);
            hintRect.offsetMin = Vector2.zero;
            hintRect.offsetMax = Vector2.zero;
        }

        UpdateLauncherPlacement(true);
    }

    private void UpdateLauncherPlacement(bool force = false)
    {
        if (launcherRoot == null)
        {
            return;
        }

        bool shouldRaise = recognitionManager != null
            && recognitionManager.detailPanelUI != null
            && recognitionManager.detailPanelUI.IsVisible();
        if (!force && launcherPlacementInitialized && shouldRaise == launcherRaisedForDetail)
        {
            return;
        }

        launcherRaisedForDetail = shouldRaise;
        launcherPlacementInitialized = true;
        bool landscape = Screen.width >= Screen.height;
        RectTransform launcherRect = launcherRoot.GetComponent<RectTransform>();
        if (landscape)
        {
            launcherRect.anchorMin = shouldRaise ? new Vector2(0.84f, 0.80f) : new Vector2(0.84f, 0.73f);
            launcherRect.anchorMax = shouldRaise ? new Vector2(0.99f, 1.05f) : new Vector2(0.99f, 0.99f);
        }
        else
        {
            launcherRect.anchorMin = shouldRaise ? new Vector2(0.73f, 0.82f) : new Vector2(0.73f, 0.74f);
            launcherRect.anchorMax = shouldRaise ? new Vector2(0.99f, 1.07f) : new Vector2(0.99f, 0.99f);
        }

        launcherRect.offsetMin = Vector2.zero;
        launcherRect.offsetMax = Vector2.zero;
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

public sealed class SmoothSpeechBubbleGraphic : MaskableGraphic
{
    public Color fillColor = new Color(0.96f, 0.98f, 1f, 0.96f);
    public Color borderColor = new Color(0.10f, 0.18f, 0.29f, 0.54f);
    public float cornerRadius = 24f;
    public float borderWidth = 1.25f;
    public float tailWidth = 23f;
    public float tailHeight = 16f;
    public float edgeFeather = 1.1f;

    private const int CornerSegments = 18;

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        Rect outerRect = rectTransform.rect;
        float outerRadius = Mathf.Min(cornerRadius, Mathf.Min(outerRect.width, outerRect.height) * 0.5f);

        AddTail(vertexHelper, outerRect, outerRadius, tailWidth, tailHeight, borderColor, edgeFeather);
        AddRoundedRect(vertexHelper, outerRect, outerRadius, borderColor, edgeFeather);

        float inset = Mathf.Clamp(borderWidth, 0f, Mathf.Min(outerRect.width, outerRect.height) * 0.2f);
        Rect innerRect = new Rect(
            outerRect.xMin + inset,
            outerRect.yMin + inset,
            Mathf.Max(0f, outerRect.width - inset * 2f),
            Mathf.Max(0f, outerRect.height - inset * 2f));
        float innerRadius = Mathf.Max(0f, outerRadius - inset);
        AddRoundedRect(vertexHelper, innerRect, innerRadius, fillColor, 0f);
        AddTail(
            vertexHelper,
            innerRect,
            innerRadius,
            Mathf.Max(4f, tailWidth - inset * 2f),
            Mathf.Max(4f, tailHeight - inset * 1.5f),
            fillColor,
            0f,
            inset * 1.2f);
    }

    private static void AddRoundedRect(VertexHelper helper, Rect rect, float radius, Color tint, float feather)
    {
        List<Vector2> perimeter = BuildRoundedPerimeter(rect, radius);
        int centerIndex = helper.currentVertCount;
        AddVertex(helper, rect.center, tint);
        int innerStart = helper.currentVertCount;
        for (int i = 0; i < perimeter.Count; i++)
        {
            AddVertex(helper, perimeter[i], tint);
        }

        for (int i = 0; i < perimeter.Count; i++)
        {
            int next = (i + 1) % perimeter.Count;
            helper.AddTriangle(centerIndex, innerStart + i, innerStart + next);
        }

        if (feather <= 0f)
        {
            return;
        }

        Rect expanded = new Rect(rect.xMin - feather, rect.yMin - feather, rect.width + feather * 2f, rect.height + feather * 2f);
        List<Vector2> outerPerimeter = BuildRoundedPerimeter(expanded, radius + feather);
        Color transparent = tint;
        transparent.a = 0f;
        int outerStart = helper.currentVertCount;
        for (int i = 0; i < outerPerimeter.Count; i++)
        {
            AddVertex(helper, outerPerimeter[i], transparent);
        }

        for (int i = 0; i < perimeter.Count; i++)
        {
            int next = (i + 1) % perimeter.Count;
            helper.AddTriangle(innerStart + i, outerStart + i, innerStart + next);
            helper.AddTriangle(innerStart + next, outerStart + i, outerStart + next);
        }
    }

    private static List<Vector2> BuildRoundedPerimeter(Rect rect, float radius)
    {
        List<Vector2> points = new List<Vector2>(CornerSegments * 4 + 4);
        AddArc(points, new Vector2(rect.xMax - radius, rect.yMin + radius), radius, -90f, 0f);
        AddArc(points, new Vector2(rect.xMax - radius, rect.yMax - radius), radius, 0f, 90f);
        AddArc(points, new Vector2(rect.xMin + radius, rect.yMax - radius), radius, 90f, 180f);
        AddArc(points, new Vector2(rect.xMin + radius, rect.yMin + radius), radius, 180f, 270f);
        return points;
    }

    private static void AddArc(List<Vector2> points, Vector2 center, float radius, float startDegrees, float endDegrees)
    {
        for (int i = 0; i <= CornerSegments; i++)
        {
            float angle = Mathf.Lerp(startDegrees, endDegrees, i / (float)CornerSegments) * Mathf.Deg2Rad;
            points.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
        }
    }

    private static void AddTail(VertexHelper helper, Rect rect, float radius, float width, float height, Color tint, float feather, float connectionOverlap = 0f)
    {
        float baseRightX = rect.xMax - Mathf.Max(radius * 0.35f, width * 0.25f);
        float baseY = rect.yMin + 0.5f + connectionOverlap;
        Vector2 baseRight = new Vector2(baseRightX, baseY);
        Vector2 baseLeft = new Vector2(baseRightX - width, baseY);
        Vector2 tip = new Vector2(rect.xMax + width * 0.14f, rect.yMin - height);
        AddTriangleWithFringe(helper, baseLeft, baseRight, tip, tint, feather);
    }

    private static void AddTriangleWithFringe(VertexHelper helper, Vector2 a, Vector2 b, Vector2 c, Color tint, float feather)
    {
        int innerStart = helper.currentVertCount;
        AddVertex(helper, a, tint);
        AddVertex(helper, b, tint);
        AddVertex(helper, c, tint);
        helper.AddTriangle(innerStart, innerStart + 1, innerStart + 2);

        if (feather <= 0f)
        {
            return;
        }

        Vector2 center = (a + b + c) / 3f;
        Vector2 outerA = a + (a - center).normalized * feather;
        Vector2 outerB = b + (b - center).normalized * feather;
        Vector2 outerC = c + (c - center).normalized * feather;
        Color transparent = tint;
        transparent.a = 0f;
        int outerStart = helper.currentVertCount;
        AddVertex(helper, outerA, transparent);
        AddVertex(helper, outerB, transparent);
        AddVertex(helper, outerC, transparent);
        helper.AddTriangle(innerStart, outerStart, innerStart + 1);
        helper.AddTriangle(innerStart + 1, outerStart, outerStart + 1);
        helper.AddTriangle(innerStart + 1, outerStart + 1, innerStart + 2);
        helper.AddTriangle(innerStart + 2, outerStart + 1, outerStart + 2);
        helper.AddTriangle(innerStart + 2, outerStart + 2, innerStart);
        helper.AddTriangle(innerStart, outerStart + 2, outerStart);
    }

    private static void AddVertex(VertexHelper helper, Vector2 position, Color tint)
    {
        UIVertex vertex = UIVertex.simpleVert;
        vertex.position = position;
        vertex.color = tint;
        helper.AddVert(vertex);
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
