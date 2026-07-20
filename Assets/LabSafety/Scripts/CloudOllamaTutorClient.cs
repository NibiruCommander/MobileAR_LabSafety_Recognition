using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public sealed class CloudOllamaTutorClient : MonoBehaviour, IExternalAITutorProvider
{
    private const string ConfigResource = "AITutor/CloudOllamaConfig";
    private const string DefaultApiUrl = "https://lab-safety-platform-pilot-nibiru.onrender.com/api/v1/ai/chat";

    [SerializeField] private bool enabledClient = true;
    [SerializeField] private bool enabledInEditor;
    [SerializeField] private string editorApiUrl = DefaultApiUrl;
    [SerializeField] private string deviceApiUrl = DefaultApiUrl;
    [SerializeField, Min(15)] private int requestTimeoutSeconds = 100;

    public bool IsEnabled => enabledClient && (!Application.isEditor || enabledInEditor);
    public string CurrentApiUrl => NormalizeUrl(Application.isEditor ? editorApiUrl : deviceApiUrl);

    public static CloudOllamaTutorClient EnsureInstance()
    {
        CloudOllamaTutorClient client = FindObjectOfType<CloudOllamaTutorClient>();
        if (client != null) return client;

        GameObject root = new GameObject("CloudOllamaTutorClient");
        return root.AddComponent<CloudOllamaTutorClient>();
    }

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        LoadConfig();
    }

    public IEnumerator AskAsync(AiTutorRequest request, Action<AiTutorResponse> onComplete)
    {
        if (!IsEnabled)
        {
            onComplete?.Invoke(AiTutorResponse.FromError(LocalizationManager.IsChinese
                ? "公网 Ollama 当前未启用。"
                : "Cloud Ollama is disabled."));
            yield break;
        }

        if (request == null || string.IsNullOrWhiteSpace(request.question))
        {
            onComplete?.Invoke(AiTutorResponse.FromError(LocalizationManager.IsChinese
                ? "请先输入问题。"
                : "Please enter a question first."));
            yield break;
        }

        byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(request));
        using (UnityWebRequest webRequest = new UnityWebRequest(CurrentApiUrl, UnityWebRequest.kHttpVerbPOST))
        {
            webRequest.uploadHandler = new UploadHandlerRaw(body);
            webRequest.downloadHandler = new DownloadHandlerBuffer();
            webRequest.timeout = requestTimeoutSeconds;
            webRequest.SetRequestHeader("Content-Type", "application/json");
            webRequest.SetRequestHeader("Accept", "application/json");
            yield return webRequest.SendWebRequest();

            string responseBody = webRequest.downloadHandler != null ? webRequest.downloadHandler.text : string.Empty;
            if (webRequest.result != UnityWebRequest.Result.Success)
            {
                onComplete?.Invoke(AiTutorResponse.FromError(BuildError(webRequest, responseBody)));
                yield break;
            }

            try
            {
                AiTutorResponse response = JsonUtility.FromJson<AiTutorResponse>(responseBody);
                if (response == null || string.IsNullOrWhiteSpace(response.answer))
                {
                    onComplete?.Invoke(AiTutorResponse.FromError(LocalizationManager.IsChinese
                        ? "公网 AI 没有返回可显示的回答。"
                        : "The cloud AI returned no displayable answer."));
                    yield break;
                }
                onComplete?.Invoke(response);
            }
            catch (Exception exception)
            {
                onComplete?.Invoke(AiTutorResponse.FromError(LocalizationManager.IsChinese
                    ? "公网 AI 返回格式错误：" + exception.Message
                    : "The cloud AI response could not be parsed: " + exception.Message));
            }
        }
    }

    private static string BuildError(UnityWebRequest request, string body)
    {
        string detail = request.error;
        try
        {
            FastApiError error = JsonUtility.FromJson<FastApiError>(body);
            if (error != null && !string.IsNullOrWhiteSpace(error.detail)) detail = error.detail;
        }
        catch
        {
            // Keep the transport error for non-JSON provider responses.
        }

        if (request.responseCode == 429)
        {
            return LocalizationManager.IsChinese
                ? "公网 AI 当前使用量已达到限制，已切换为 App 内置安全资料。"
                : "Cloud AI usage is currently limited. Embedded safety guidance will be used.";
        }
        return LocalizationManager.IsChinese
            ? "公网 AI 暂时不可用，已切换为 App 内置安全资料。" + (string.IsNullOrWhiteSpace(detail) ? string.Empty : " " + detail)
            : "Cloud AI is temporarily unavailable. Embedded safety guidance will be used. " + detail;
    }

    private void LoadConfig()
    {
        TextAsset asset = Resources.Load<TextAsset>(ConfigResource);
        if (asset == null) return;
        try
        {
            CloudOllamaConfig config = JsonUtility.FromJson<CloudOllamaConfig>(asset.text);
            if (config == null) return;
            enabledClient = config.enabled;
            enabledInEditor = config.enabledInEditor;
            if (!string.IsNullOrWhiteSpace(config.editorApiUrl)) editorApiUrl = config.editorApiUrl.Trim();
            if (!string.IsNullOrWhiteSpace(config.deviceApiUrl)) deviceApiUrl = config.deviceApiUrl.Trim();
            if (config.requestTimeoutSeconds > 0) requestTimeoutSeconds = Mathf.Max(15, config.requestTimeoutSeconds);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Cloud Ollama config parse failed: " + exception.Message);
        }
    }

    private static string NormalizeUrl(string value)
    {
        string result = string.IsNullOrWhiteSpace(value) ? DefaultApiUrl : value.Trim().TrimEnd('/');
        return result.EndsWith("/api/v1/ai/chat", StringComparison.OrdinalIgnoreCase)
            ? result
            : result + "/api/v1/ai/chat";
    }

    [Serializable]
    private sealed class CloudOllamaConfig
    {
        public bool enabled = true;
        public bool enabledInEditor;
        public string editorApiUrl;
        public string deviceApiUrl;
        public int requestTimeoutSeconds = 100;
    }

    [Serializable]
    private sealed class FastApiError
    {
        public string detail;
    }
}
