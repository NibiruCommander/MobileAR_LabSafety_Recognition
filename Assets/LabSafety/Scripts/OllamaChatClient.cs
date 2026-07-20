using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public sealed class OllamaChatClient : MonoBehaviour, IExternalAITutorProvider
{
    private const string DefaultEditorApiUrl = "http://127.0.0.1:11434/api/chat";
    private const string DefaultDeviceApiUrl = "http://fansihandeMacBook-Air.local:11434/api/chat";
    private const string DefaultModel = "minicpm-v4.6:q4_0";
    private const string CommittedConfigResource = "AITutor/OllamaConfig";
    private const string LocalConfigResource = "AITutor/OllamaConfig.local";
    private const string LocalConfigFileName = "ollama_config.local.json";

    [Header("Ollama")]
    [SerializeField] private bool enabledProvider = true;
    [SerializeField] private bool enabledOnDevice;
    [SerializeField] private string editorApiUrl = DefaultEditorApiUrl;
    [SerializeField] private string deviceApiUrl = DefaultDeviceApiUrl;
    [SerializeField] private string model = DefaultModel;
    [SerializeField, Range(0f, 2f)] private float temperature = 0.25f;
    [SerializeField, Range(64, 4096)] private int maxTokens = 700;
    [SerializeField, Range(512, 32768)] private int contextLength = 4096;
    [SerializeField, Min(5)] private int requestTimeoutSeconds = 120;
    [SerializeField] private string keepAlive = "10m";
    [SerializeField, Range(1, 5)] private int deviceReconnectAttempts = 3;

    public bool IsEnabled => enabledProvider && (Application.isEditor || enabledOnDevice);
    public string CurrentApiUrl => Application.isEditor ? NormalizedEditorApiUrl : NormalizedDeviceApiUrl;
    public string ModelName => string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim();

    public static OllamaChatClient EnsureInstance()
    {
        OllamaChatClient client = FindObjectOfType<OllamaChatClient>();
        if (client != null)
        {
            return client;
        }

        GameObject clientObject = new GameObject("OllamaChatClient");
        return clientObject.AddComponent<OllamaChatClient>();
    }

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        LoadConfig();
    }

    public IEnumerator AskAsync(AiTutorRequest request, Action<AiTutorResponse> onComplete)
    {
        if (!enabledProvider)
        {
            onComplete?.Invoke(AiTutorResponse.FromError(LocalizationManager.IsChinese
                ? "本地 Ollama 服务当前已关闭。"
                : "The local Ollama provider is disabled."));
            yield break;
        }

        if (request == null || string.IsNullOrWhiteSpace(request.question))
        {
            onComplete?.Invoke(AiTutorResponse.FromError(LocalizationManager.IsChinese ? "请先输入问题。" : "Please enter a question first."));
            yield break;
        }

        OllamaChatRequest payload = new OllamaChatRequest
        {
            model = ModelName,
            stream = false,
            think = false,
            keep_alive = string.IsNullOrWhiteSpace(keepAlive) ? "10m" : keepAlive.Trim(),
            messages = BuildMessages(request),
            options = new OllamaOptions
            {
                temperature = temperature,
                num_predict = maxTokens,
                num_ctx = contextLength
            }
        };

        byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));
        int attempts = Application.isEditor ? 1 : Mathf.Max(1, deviceReconnectAttempts);
        string lastResponseBody = string.Empty;
        string lastError = string.Empty;

        for (int attempt = 0; attempt < attempts; attempt++)
        {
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
                    lastResponseBody = responseBody;
                    lastError = BuildNetworkError(responseBody, webRequest);
                    if (!ShouldRetryConnection(webRequest, attempt, attempts))
                    {
                        onComplete?.Invoke(AiTutorResponse.FromError(lastError));
                        yield break;
                    }

                    Debug.LogWarning($"Ollama connection attempt {attempt + 1}/{attempts} failed; retrying: {webRequest.error}");
                    yield return new WaitForSecondsRealtime(1.5f * (attempt + 1));
                    continue;
                }

                OllamaChatResponse response;
                try
                {
                    response = JsonUtility.FromJson<OllamaChatResponse>(responseBody);
                }
                catch (Exception exception)
                {
                    onComplete?.Invoke(AiTutorResponse.FromError(LocalizationManager.IsChinese
                        ? "Ollama 返回格式无法解析：" + exception.Message
                        : "The Ollama response could not be parsed: " + exception.Message));
                    yield break;
                }

                string answer = response != null && response.message != null ? response.message.content : string.Empty;
                if (string.IsNullOrWhiteSpace(answer))
                {
                    string error = response != null ? response.error : string.Empty;
                    onComplete?.Invoke(AiTutorResponse.FromError(string.IsNullOrWhiteSpace(error)
                        ? (LocalizationManager.IsChinese ? "Ollama 没有返回可显示的回答。" : "Ollama returned no displayable answer.")
                        : error));
                    yield break;
                }

                onComplete?.Invoke(new AiTutorResponse
                {
                    answer = answer.Trim(),
                    usedEquipmentIds = BuildUsedEquipmentIds(request),
                    citations = BuildCitations(request),
                    needsClarification = false,
                    safetyEscalation = false
                });
                yield break;
            }
        }

        onComplete?.Invoke(AiTutorResponse.FromError(string.IsNullOrWhiteSpace(lastError)
            ? BuildNetworkError(lastResponseBody, null)
            : lastError));
    }

    private static OllamaChatMessage[] BuildMessages(AiTutorRequest request)
    {
        string equipmentName = string.IsNullOrWhiteSpace(request.activeEquipmentName)
            ? (LocalizationManager.IsChinese ? "未识别" : "Not recognized")
            : request.activeEquipmentName;
        string scene = request.clientContext != null && !string.IsNullOrWhiteSpace(request.clientContext.scene)
            ? request.clientContext.scene
            : "ARExperience";
        string retrievedContext = BuildRetrievedContext(request.retrievedChunks);
        bool hasRetrievedContext = request.retrievedChunks != null && request.retrievedChunks.Length > 0;
        string communicationSkill = AITutorPromptSkill.GetInstructions(LocalizationManager.IsChinese);

        string systemPrompt = LocalizationManager.IsChinese
            ? ("你是 HKUST(GZ) 实验室安全 AI 导师。使用清楚、自然、便于学生理解的中文回答；根据问题需要充分展开，并把学生安全放在首位。"
              + "\n当前 AR 模式：" + scene
              + "\n当前设备：" + equipmentName
              + "\n设备风险资料：" + SafeContext(request.activeEquipmentRisk)
              + "\n设备操作资料：" + SafeContext(request.activeEquipmentOperation)
              + "\n设备注意事项：" + SafeContext(request.activeEquipmentPrecautions)
              + "\n设备应急资料：" + SafeContext(request.activeEquipmentEmergency)
              + "\n运行时检索资料：\n" + retrievedContext
              + (hasRetrievedContext
                  ? "\n规则：回答当前或明确点名设备的问题时，必须以运行时检索资料为主要依据。可以比较检索资料中出现的设备，但不得扩展到未检索设备。"
                  : "\n规则：当前没有命中设备资料，只能回答实验室通用安全常识；不得声称已经查询本地文件或网络。")
              + "\n如果检索资料不能回答问题，请明确说“本地实验室资料中暂未找到”，不要自行假装联网。不要编造学校制度、准入权限、设备参数、设施位置或真实路线。"
              + "\n\n回答表达技能（必须遵守）：\n" + communicationSkill)
            : ("You are the HKUST(GZ) laboratory safety AI tutor. Give clear, natural, student-centered guidance and expand as needed to make the answer understandable."
              + "\nCurrent AR mode: " + scene
              + "\nCurrent equipment: " + equipmentName
              + "\nRisk context: " + SafeContext(request.activeEquipmentRisk)
              + "\nOperation context: " + SafeContext(request.activeEquipmentOperation)
              + "\nPrecautions: " + SafeContext(request.activeEquipmentPrecautions)
              + "\nEmergency context: " + SafeContext(request.activeEquipmentEmergency)
              + "\nRuntime retrieved material:\n" + retrievedContext
              + (hasRetrievedContext
                  ? "\nRules: Ground equipment answers in the runtime retrieved material. Compare only equipment present in that material."
                  : "\nRules: No equipment material was retrieved, so provide general laboratory safety guidance only and do not claim to have searched files or the web.")
              + "\nIf the material is insufficient, say that the local laboratory material does not contain the answer. Never pretend to have searched the internet. Do not invent institutional policy, permissions, specifications, facility locations, or real routes."
              + "\n\nCommunication skill (mandatory):\n" + communicationSkill);

        return new[]
        {
            new OllamaChatMessage { role = "system", content = systemPrompt },
            new OllamaChatMessage { role = "user", content = request.question.Trim() }
        };
    }

    private static string SafeContext(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? (LocalizationManager.IsChinese ? "暂无" : "Not available") : value.Trim();
    }

    private static string BuildRetrievedContext(AiTutorRetrievedChunk[] chunks)
    {
        if (chunks == null || chunks.Length == 0)
        {
            return LocalizationManager.IsChinese ? "未命中设备知识分块。" : "No equipment knowledge chunks were retrieved.";
        }

        StringBuilder builder = new StringBuilder();
        for (int i = 0; i < chunks.Length; i++)
        {
            AiTutorRetrievedChunk chunk = chunks[i];
            if (chunk == null) continue;
            builder.Append("[").Append(chunk.equipmentName).Append(" · ").Append(chunk.section).Append("]\n");
            builder.Append(chunk.text).Append("\n");
        }

        return builder.ToString().Trim();
    }

    private static string[] BuildUsedEquipmentIds(AiTutorRequest request)
    {
        HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (request.retrievedChunks != null)
        {
            foreach (AiTutorRetrievedChunk chunk in request.retrievedChunks)
            {
                if (chunk != null && !string.IsNullOrWhiteSpace(chunk.equipmentId)) ids.Add(chunk.equipmentId);
            }
        }

        if (ids.Count == 0 && !string.IsNullOrWhiteSpace(request.activeEquipmentId)) ids.Add(request.activeEquipmentId);
        string[] result = new string[ids.Count];
        ids.CopyTo(result);
        return result;
    }

    private static AiTutorCitation[] BuildCitations(AiTutorRequest request)
    {
        List<AiTutorCitation> citations = new List<AiTutorCitation>();
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (request.retrievedChunks == null) return citations.ToArray();

        foreach (AiTutorRetrievedChunk chunk in request.retrievedChunks)
        {
            if (chunk == null || chunk.sourceDocuments == null) continue;
            foreach (string source in chunk.sourceDocuments)
            {
                if (string.IsNullOrWhiteSpace(source)) continue;
                string key = chunk.equipmentId + "|" + source + "|" + chunk.section;
                if (!seen.Add(key)) continue;
                citations.Add(new AiTutorCitation
                {
                    sourceType = "local",
                    equipmentId = chunk.equipmentId,
                    sourceDocument = source,
                    page = 0,
                    section = chunk.section
                });
            }
        }

        return citations.ToArray();
    }

    private static bool ShouldRetryConnection(UnityWebRequest webRequest, int attempt, int attempts)
    {
        if (attempt + 1 >= attempts || webRequest == null || webRequest.responseCode != 0) return false;
        return string.IsNullOrWhiteSpace(webRequest.error)
            || webRequest.error.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) < 0;
    }

    private string BuildNetworkError(string responseBody, UnityWebRequest webRequest)
    {
        string apiError = string.Empty;
        try
        {
            OllamaErrorResponse parsed = JsonUtility.FromJson<OllamaErrorResponse>(responseBody);
            apiError = parsed != null ? parsed.error : string.Empty;
        }
        catch
        {
            apiError = string.Empty;
        }

        string detail = !string.IsNullOrWhiteSpace(apiError)
            ? apiError
            : webRequest != null ? webRequest.responseCode + " " + webRequest.error : "network unavailable";
        return LocalizationManager.IsChinese
            ? $"无法连接 Ollama（{CurrentApiUrl}）：{detail}。请确认电脑和手机在同一网络、Ollama 正在运行，并且 Mac 防火墙允许连接。"
            : $"Could not reach Ollama ({CurrentApiUrl}): {detail}. Confirm that both devices share a network, Ollama is running, and the Mac firewall allows the connection.";
    }

    private void LoadConfig()
    {
        ApplyDefaults();
        TextAsset committedConfig = Resources.Load<TextAsset>(CommittedConfigResource);
        if (committedConfig != null) ApplyConfigJson(committedConfig.text);
        TextAsset localResourceConfig = Resources.Load<TextAsset>(LocalConfigResource);
        if (localResourceConfig != null) ApplyConfigJson(localResourceConfig.text);
        TryApplyLocalFile(Path.Combine(Application.streamingAssetsPath, LocalConfigFileName));
        TryApplyLocalFile(Path.Combine(Application.persistentDataPath, LocalConfigFileName));
    }

    private void ApplyDefaults()
    {
        enabledProvider = true;
        editorApiUrl = DefaultEditorApiUrl;
        deviceApiUrl = DefaultDeviceApiUrl;
        model = DefaultModel;
        temperature = 0.25f;
        maxTokens = 700;
        contextLength = 4096;
        requestTimeoutSeconds = 120;
        keepAlive = "10m";
        deviceReconnectAttempts = 3;
    }

    private void TryApplyLocalFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
        try
        {
            ApplyConfigJson(File.ReadAllText(path, Encoding.UTF8));
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Ollama local config load failed: " + exception.Message);
        }
    }

    private void ApplyConfigJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return;
        try
        {
            OllamaProviderConfig config = JsonUtility.FromJson<OllamaProviderConfig>(json);
            if (config == null) return;
            enabledProvider = config.enabled;
            enabledOnDevice = config.enabledOnDevice;
            if (!string.IsNullOrWhiteSpace(config.editorApiUrl)) editorApiUrl = config.editorApiUrl.Trim();
            if (!string.IsNullOrWhiteSpace(config.deviceApiUrl)) deviceApiUrl = config.deviceApiUrl.Trim();
            if (!string.IsNullOrWhiteSpace(config.model)) model = config.model.Trim();
            if (config.temperature >= 0f) temperature = Mathf.Clamp(config.temperature, 0f, 2f);
            if (config.maxTokens > 0) maxTokens = Mathf.Clamp(config.maxTokens, 64, 4096);
            if (config.contextLength > 0) contextLength = Mathf.Clamp(config.contextLength, 512, 32768);
            if (config.requestTimeoutSeconds > 0) requestTimeoutSeconds = Mathf.Max(5, config.requestTimeoutSeconds);
            if (!string.IsNullOrWhiteSpace(config.keepAlive)) keepAlive = config.keepAlive.Trim();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Ollama config parse failed: " + exception.Message);
        }
    }

    private string NormalizedEditorApiUrl => NormalizeApiUrl(editorApiUrl, DefaultEditorApiUrl);
    private string NormalizedDeviceApiUrl => NormalizeApiUrl(deviceApiUrl, DefaultDeviceApiUrl);

    private static string NormalizeApiUrl(string value, string fallback)
    {
        string result = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        result = result.TrimEnd('/');
        return result.EndsWith("/api/chat", StringComparison.OrdinalIgnoreCase) ? result : result + "/api/chat";
    }

    [Serializable]
    private sealed class OllamaProviderConfig
    {
        public bool enabled = true;
        public bool enabledOnDevice;
        public string editorApiUrl;
        public string deviceApiUrl;
        public string model;
        public float temperature = 0.25f;
        public int maxTokens;
        public int contextLength;
        public int requestTimeoutSeconds;
        public string keepAlive;
    }

    [Serializable]
    private sealed class OllamaChatRequest
    {
        public string model;
        public OllamaChatMessage[] messages;
        public bool stream;
        public bool think;
        public string keep_alive;
        public OllamaOptions options;
    }

    [Serializable]
    private sealed class OllamaOptions
    {
        public float temperature;
        public int num_predict;
        public int num_ctx;
    }

    [Serializable]
    private sealed class OllamaChatMessage
    {
        public string role;
        public string content;
    }

    [Serializable]
    private sealed class OllamaChatResponse
    {
        public OllamaChatMessage message;
        public bool done;
        public string error;
    }

    [Serializable]
    private sealed class OllamaErrorResponse
    {
        public string error;
    }
}
