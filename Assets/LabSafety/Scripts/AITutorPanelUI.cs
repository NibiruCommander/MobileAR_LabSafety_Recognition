using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class AITutorPanelUI : MonoBehaviour
{
    public RecognitionManager recognitionManager;
    public SafetyContentManager safetyContentManager;
    public AITutorIntegrationAdapter adapter;
    public GameObject panelRoot;
    public TMP_Text transcriptText;
    public TMP_InputField inputField;
    public Button sendButton;

    public static AITutorPanelUI CreateDefault()
    {
        EnsureEventSystem();
        GameObject canvasObject = new GameObject("AITutorOverlayCanvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 320;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440f, 2560f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();

        AITutorPanelUI ui = canvasObject.AddComponent<AITutorPanelUI>();
        ui.Build(canvasObject.transform);
        ui.Hide();
        return ui;
    }

    public void Show(RecognitionManager manager)
    {
        recognitionManager = manager != null ? manager : recognitionManager;
        safetyContentManager = safetyContentManager != null ? safetyContentManager : FindObjectOfType<SafetyContentManager>();
        adapter = adapter != null ? adapter : AITutorIntegrationAdapter.EnsureInstance();
        if (panelRoot == null)
        {
            Build(transform);
        }

        panelRoot.SetActive(true);
        panelRoot.transform.SetAsLastSibling();
        RefreshIntro();
    }

    public void Hide()
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }

        recognitionManager?.OnAITutorPanelClosed();
    }

    private void Build(Transform parent)
    {
        panelRoot = LabSafetyUIFactory.Panel(parent, "AITutorPanel", new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.88f), new Color(0.03f, 0.08f, 0.15f, 0.78f));
        LabSafetyUIFactory.AddSoftShadow(panelRoot, new Vector2(0f, -10f), 0.16f);

        GameObject header = LabSafetyUIFactory.Panel(panelRoot.transform, "AITutorHeader", new Vector2(0.04f, 0.84f), new Vector2(0.96f, 0.96f), LabSafetyUIFactory.Navy);
        TMP_Text title = LabSafetyUIFactory.Text(header.transform, "AITutorTitle", 40, new Vector2(0.18f, 0.35f), new Vector2(0.78f, 0.88f), TextAlignmentOptions.Left, Color.white);
        title.fontStyle = FontStyles.Bold;
        title.text = "HKUST AI Tutor";
        TMP_Text subtitle = LabSafetyUIFactory.Text(header.transform, "AITutorSubtitle", 24, new Vector2(0.18f, 0.08f), new Vector2(0.78f, 0.36f), TextAlignmentOptions.Left, new Color(0.86f, 0.92f, 1f, 1f));
        subtitle.text = LocalizationManager.IsChinese ? "对话学习助手" : "Safety learning assistant";
        GameObject badge = LabSafetyUIFactory.Panel(header.transform, "AIBadge", new Vector2(0.05f, 0.20f), new Vector2(0.15f, 0.82f), LabSafetyUIFactory.Gold);
        TMP_Text badgeText = LabSafetyUIFactory.Text(badge.transform, "AIBadgeText", 23, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, LabSafetyUIFactory.TextDark);
        badgeText.fontStyle = FontStyles.Bold;
        badgeText.text = "AI";
        Button close = LabSafetyUIFactory.Button(header.transform, "CloseAITutor", "X", 28, new Vector2(0.84f, 0.18f), new Vector2(0.94f, 0.84f), LabSafetyUIFactory.DeepBlue, LabSafetyUIFactory.Gold);
        close.onClick.AddListener(Hide);

        GameObject transcriptCard = LabSafetyUIFactory.Panel(panelRoot.transform, "AITutorTranscriptCard", new Vector2(0.06f, 0.25f), new Vector2(0.94f, 0.78f), new Color(1f, 1f, 1f, 0.92f));
        transcriptText = LabSafetyUIFactory.Text(transcriptCard.transform, "AITutorTranscript", 28, new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.94f), TextAlignmentOptions.TopLeft, LabSafetyUIFactory.TextDark);

        GameObject inputBar = LabSafetyUIFactory.Panel(panelRoot.transform, "AITutorInputBar", new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.18f), LabSafetyUIFactory.Navy);
        Button mic = LabSafetyUIFactory.Button(inputBar.transform, "AITutorMicPlaceholder", "●", 28, new Vector2(0.04f, 0.18f), new Vector2(0.16f, 0.82f), new Color(0.01f, 0.10f, 0.18f, 1f), LabSafetyUIFactory.Gold);
        mic.interactable = false;

        GameObject inputRoot = LabSafetyUIFactory.Panel(inputBar.transform, "AITutorInputRoot", new Vector2(0.20f, 0.18f), new Vector2(0.76f, 0.82f), Color.white);
        inputField = inputRoot.AddComponent<TMP_InputField>();
        TMP_Text inputText = LabSafetyUIFactory.Text(inputRoot.transform, "Text", 25, new Vector2(0.08f, 0.10f), new Vector2(0.94f, 0.90f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextDark);
        TMP_Text placeholder = LabSafetyUIFactory.Text(inputRoot.transform, "Placeholder", 25, new Vector2(0.08f, 0.10f), new Vector2(0.94f, 0.90f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextMuted);
        placeholder.text = LocalizationManager.IsChinese ? "向导师提问..." : "Ask the tutor...";
        inputField.textComponent = inputText;
        inputField.placeholder = placeholder;

        sendButton = LabSafetyUIFactory.Button(inputBar.transform, "AITutorSend", LocalizationManager.T("ai.send"), 27, new Vector2(0.80f, 0.18f), new Vector2(0.96f, 0.82f), LabSafetyUIFactory.Gold, LabSafetyUIFactory.TextDark);
        sendButton.onClick.AddListener(SendQuestion);
    }

    private void RefreshIntro()
    {
        EquipmentData equipment = recognitionManager != null ? recognitionManager.CurrentDeviceInfo : null;
        string scope = equipment != null
            ? (LocalizationManager.IsChinese ? "当前设备：" : "Current equipment: ") + equipment.LocalizedDisplayName
            : (LocalizationManager.IsChinese ? "当前为实验室通用安全助手。" : "General lab safety assistant is active.");
        transcriptText.text = (LocalizationManager.IsChinese ? "导师\n你好，我是你的 AI 安全导师。\n" : "Tutor\nHello, I am your AI safety tutor.\n") + scope;
    }

    private void SendQuestion()
    {
        if (inputField == null || adapter == null)
        {
            return;
        }

        string question = inputField.text;
        if (string.IsNullOrWhiteSpace(question))
        {
            return;
        }

        inputField.text = string.Empty;
        transcriptText.text += "\n\n" + (LocalizationManager.IsChinese ? "你：" : "You: ") + question + "\n" + (LocalizationManager.IsChinese ? "导师：..." : "Tutor: ...");
        EquipmentData equipment = recognitionManager != null ? recognitionManager.CurrentDeviceInfo : null;
        IReadOnlyList<EquipmentData> available = safetyContentManager != null ? safetyContentManager.equipments : new List<EquipmentData>();
        StartCoroutine(adapter.AskAsync(equipment, question, available, recognitionManager != null ? recognitionManager.currentMode.ToString() : "ARExperience", response =>
        {
            string answer = response != null && !string.IsNullOrWhiteSpace(response.answer)
                ? response.answer
                : (LocalizationManager.IsChinese ? "AI 服务暂时没有返回内容。" : "AI service returned no content.");
            int marker = transcriptText.text.LastIndexOf(LocalizationManager.IsChinese ? "导师：..." : "Tutor: ...", System.StringComparison.Ordinal);
            if (marker >= 0)
            {
                transcriptText.text = transcriptText.text.Substring(0, marker) + (LocalizationManager.IsChinese ? "导师：" : "Tutor: ") + answer;
            }
            else
            {
                transcriptText.text += "\n" + answer;
            }
        }));
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        GameObject eventSystemObject = new GameObject("EventSystem");
        eventSystemObject.AddComponent<EventSystem>();
        eventSystemObject.AddComponent<StandaloneInputModule>();
    }
}
