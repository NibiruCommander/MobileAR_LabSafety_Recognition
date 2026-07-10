using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public sealed class OpenAIChatClient : MonoBehaviour, IExternalAITutorProvider
{
    private const string DefaultApiUrl = "https://api.openai.com/v1/chat/completions";
    private const string DefaultAudioUrl = "https://api.openai.com/v1/audio/transcriptions";
    private const string DefaultModel = "gpt-4o-mini";
    private const string DefaultTranscriptionModel = "whisper-1";
    private const string CommittedConfigResource = "AITutor/OpenAIConfig";
    private const string LocalConfigResource = "AITutor/OpenAIConfig.local";
    private const string LocalConfigFileName = "openai_config.local.json";

    [Header("OpenAI")]
    [SerializeField] private string apiUrl = DefaultApiUrl;
    [SerializeField] private string audioUrl = DefaultAudioUrl;
    [SerializeField] private string apiKey = string.Empty;
    [SerializeField] private string model = DefaultModel;
    [SerializeField] private string transcriptionModel = DefaultTranscriptionModel;
    [SerializeField, Range(0f, 2f)] private float temperature = 0.35f;
    [SerializeField, Range(64, 4096)] private int maxTokens = 900;

    public bool HasApiKey => !string.IsNullOrWhiteSpace(apiKey);

    public static OpenAIChatClient EnsureInstance()
    {
        OpenAIChatClient client = FindObjectOfType<OpenAIChatClient>();
        if (client != null)
        {
            return client;
        }

        GameObject clientObject = new GameObject("OpenAIChatClient");
        return clientObject.AddComponent<OpenAIChatClient>();
    }

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        LoadConfig();
    }

    public IEnumerator AskAsync(AiTutorRequest request, Action<AiTutorResponse> onComplete)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.question))
        {
            onComplete?.Invoke(AiTutorResponse.FromError(LocalizationManager.IsChinese ? "请先输入问题。" : "Please enter a question first."));
            yield break;
        }

        if (!HasApiKey)
        {
            onComplete?.Invoke(AiTutorResponse.FromError(LocalizationManager.IsChinese
                ? "AI 服务还没有配置本机 OpenAI API Key。请在本机创建 OpenAIConfig.local.json 或运行时配置密钥；真实 Key 不会提交到 Git。"
                : "OpenAI API Key is not configured on this device. Create a local OpenAIConfig.local.json or configure a runtime key; real keys are not committed to Git."));
            yield break;
        }

        OpenAIChatCompletionRequest body = new OpenAIChatCompletionRequest
        {
            model = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim(),
            temperature = temperature,
            max_tokens = maxTokens,
            messages = BuildMessages(request)
        };

        string payload = JsonUtility.ToJson(body);
        using (UnityWebRequest webRequest = new UnityWebRequest(CurrentApiUrl, UnityWebRequest.kHttpVerbPOST))
        {
            webRequest.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload));
            webRequest.downloadHandler = new DownloadHandlerBuffer();
            webRequest.SetRequestHeader("Content-Type", "application/json");
            webRequest.SetRequestHeader("Authorization", "Bearer " + apiKey.Trim());

            yield return webRequest.SendWebRequest();

            string responseBody = webRequest.downloadHandler != null ? webRequest.downloadHandler.text : string.Empty;
            if (webRequest.result != UnityWebRequest.Result.Success)
            {
                onComplete?.Invoke(AiTutorResponse.FromError(BuildNetworkError(responseBody, webRequest.responseCode, webRequest.error, false)));
                yield break;
            }

            OpenAIChatCompletionResponse response = null;
            try
            {
                response = JsonUtility.FromJson<OpenAIChatCompletionResponse>(responseBody);
            }
            catch (Exception exception)
            {
                onComplete?.Invoke(AiTutorResponse.FromError(LocalizationManager.IsChinese
                    ? "AI 返回格式无法解析：" + exception.Message
                    : "AI response could not be parsed: " + exception.Message));
                yield break;
            }

            string answer = response != null &&
                            response.choices != null &&
                            response.choices.Length > 0 &&
                            response.choices[0] != null &&
                            response.choices[0].message != null
                ? response.choices[0].message.content
                : string.Empty;

            if (string.IsNullOrWhiteSpace(answer))
            {
                onComplete?.Invoke(AiTutorResponse.FromError(LocalizationManager.IsChinese
                    ? "AI 服务没有返回可显示的回答。"
                    : "AI service returned no displayable answer."));
                yield break;
            }

            onComplete?.Invoke(new AiTutorResponse
            {
                answer = answer.Trim(),
                usedEquipmentIds = string.IsNullOrWhiteSpace(request.activeEquipmentId)
                    ? Array.Empty<string>()
                    : new[] { request.activeEquipmentId },
                citations = Array.Empty<AiTutorCitation>(),
                needsClarification = false,
                safetyEscalation = false
            });
        }
    }

    public IEnumerator TranscribeAudio(byte[] wavBytes, Action<string> onComplete, Action<string> onError)
    {
        if (!HasApiKey)
        {
            onError?.Invoke(LocalizationManager.IsChinese
                ? "语音识别还没有配置本机 OpenAI API Key。"
                : "OpenAI API Key is not configured for transcription.");
            yield break;
        }

        if (wavBytes == null || wavBytes.Length == 0)
        {
            onError?.Invoke(LocalizationManager.IsChinese ? "没有录到语音。" : "No voice was recorded.");
            yield break;
        }

        List<IMultipartFormSection> form = new List<IMultipartFormSection>
        {
            new MultipartFormDataSection("model", string.IsNullOrWhiteSpace(transcriptionModel) ? DefaultTranscriptionModel : transcriptionModel.Trim()),
            new MultipartFormFileSection("file", wavBytes, "voice.wav", "audio/wav")
        };

        using (UnityWebRequest webRequest = UnityWebRequest.Post(CurrentAudioUrl, form))
        {
            webRequest.SetRequestHeader("Authorization", "Bearer " + apiKey.Trim());
            yield return webRequest.SendWebRequest();

            string responseBody = webRequest.downloadHandler != null ? webRequest.downloadHandler.text : string.Empty;
            if (webRequest.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(BuildNetworkError(responseBody, webRequest.responseCode, webRequest.error, true));
                yield break;
            }

            OpenAITranscriptionResponse response = null;
            try
            {
                response = JsonUtility.FromJson<OpenAITranscriptionResponse>(responseBody);
            }
            catch (Exception exception)
            {
                onError?.Invoke(LocalizationManager.IsChinese
                    ? "语音识别返回格式无法解析：" + exception.Message
                    : "Transcription response could not be parsed: " + exception.Message);
                yield break;
            }

            if (response == null || string.IsNullOrWhiteSpace(response.text))
            {
                onError?.Invoke(LocalizationManager.IsChinese ? "语音识别返回为空。" : "Transcription returned no text.");
                yield break;
            }

            onComplete?.Invoke(response.text.Trim());
        }
    }

    private OpenAIChatMessage[] BuildMessages(AiTutorRequest request)
    {
        string equipment = string.IsNullOrWhiteSpace(request.activeEquipmentName)
            ? (LocalizationManager.IsChinese ? "未识别" : "Not recognized")
            : request.activeEquipmentName;
        string scene = request.clientContext != null && !string.IsNullOrWhiteSpace(request.clientContext.scene)
            ? request.clientContext.scene
            : "ARExperience";
        string availableIds = request.availableEquipmentIds == null || request.availableEquipmentIds.Length == 0
            ? (LocalizationManager.IsChinese ? "暂无" : "None")
            : string.Join(", ", request.availableEquipmentIds);

        string systemPrompt = LocalizationManager.IsChinese
            ? "你是 HKUST(GZ) 实验室安全 AI 导师。请用中文回答，简洁、具体、以学生安全为中心。"
              + "\n当前 AR 模式：" + scene
              + "\n当前设备：" + equipment
              + "\n可用设备 ID：" + availableIds
              + "\n规则：如果有当前设备，优先围绕该设备回答；如果没有当前设备，则作为实验室通用安全助手回答。不要编造实验室制度、设备参数、准入权限或真实地图数据；不确定时说明需要以后接入正式资料。"
            : "You are the HKUST(GZ) lab safety AI tutor. Answer in concise English with practical, student-centered safety guidance."
              + "\nCurrent AR mode: " + scene
              + "\nCurrent equipment: " + equipment
              + "\nAvailable equipment IDs: " + availableIds
              + "\nRules: If equipment is recognized, prioritize that equipment. Otherwise answer as a general lab safety assistant. Do not invent policies, equipment parameters, admission permissions, or real map data.";

        return new[]
        {
            new OpenAIChatMessage { role = "system", content = systemPrompt },
            new OpenAIChatMessage { role = "user", content = request.question.Trim() }
        };
    }

    private void LoadConfig()
    {
        ApplyDefaults();

        TextAsset committedConfig = Resources.Load<TextAsset>(CommittedConfigResource);
        if (committedConfig != null)
        {
            ApplyConfigJson(committedConfig.text);
        }

        TextAsset localResourceConfig = Resources.Load<TextAsset>(LocalConfigResource);
        if (localResourceConfig != null)
        {
            ApplyConfigJson(localResourceConfig.text);
        }

        TryApplyLocalFile(Path.Combine(Application.streamingAssetsPath, LocalConfigFileName));
        TryApplyLocalFile(Path.Combine(Application.persistentDataPath, LocalConfigFileName));
    }

    private void ApplyDefaults()
    {
        apiUrl = DefaultApiUrl;
        audioUrl = DefaultAudioUrl;
        model = DefaultModel;
        transcriptionModel = DefaultTranscriptionModel;
        temperature = 0.35f;
        maxTokens = 900;
    }

    private void TryApplyLocalFile(string configPath)
    {
        if (string.IsNullOrWhiteSpace(configPath) || !File.Exists(configPath))
        {
            return;
        }

        try
        {
            ApplyConfigJson(File.ReadAllText(configPath, Encoding.UTF8));
        }
        catch (Exception exception)
        {
            Debug.LogWarning("OpenAI local config load failed: " + exception.Message);
        }
    }

    private void ApplyConfigJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return;
        }

        try
        {
            OpenAIProviderConfig config = JsonUtility.FromJson<OpenAIProviderConfig>(json);
            if (config == null)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(config.apiUrl)) apiUrl = config.apiUrl.Trim();
            if (!string.IsNullOrWhiteSpace(config.audioUrl)) audioUrl = config.audioUrl.Trim();
            if (!string.IsNullOrWhiteSpace(config.apiKey)) apiKey = config.apiKey.Trim();
            if (!string.IsNullOrWhiteSpace(config.model)) model = config.model.Trim();
            if (!string.IsNullOrWhiteSpace(config.transcriptionModel)) transcriptionModel = config.transcriptionModel.Trim();
            if (config.temperature > 0f) temperature = Mathf.Clamp(config.temperature, 0f, 2f);
            if (config.maxTokens > 0) maxTokens = Mathf.Clamp(config.maxTokens, 64, 4096);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("OpenAI config parse failed: " + exception.Message);
        }
    }

    private string CurrentApiUrl => string.IsNullOrWhiteSpace(apiUrl) ? DefaultApiUrl : apiUrl.Trim();
    private string CurrentAudioUrl => string.IsNullOrWhiteSpace(audioUrl) ? DefaultAudioUrl : audioUrl.Trim();

    private static string BuildNetworkError(string responseBody, long responseCode, string unityError, bool transcription)
    {
        string apiMessage = TryReadApiError(responseBody);
        if (!string.IsNullOrWhiteSpace(apiMessage))
        {
            return transcription
                ? (LocalizationManager.IsChinese ? "语音识别失败：" : "Transcription failed: ") + apiMessage
                : (LocalizationManager.IsChinese ? "AI 请求失败：" : "AI request failed: ") + apiMessage;
        }

        string detail = responseCode + " " + unityError;
        return transcription
            ? (LocalizationManager.IsChinese ? "语音识别失败：" : "Transcription failed: ") + detail
            : (LocalizationManager.IsChinese ? "AI 请求失败：" : "AI request failed: ") + detail;
    }

    private static string TryReadApiError(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return string.Empty;
        }

        try
        {
            OpenAIErrorResponse error = JsonUtility.FromJson<OpenAIErrorResponse>(json);
            return error != null && error.error != null ? error.error.message : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    [Serializable]
    private sealed class OpenAIProviderConfig
    {
        public string apiUrl;
        public string audioUrl;
        public string apiKey;
        public string model;
        public string transcriptionModel;
        public float temperature;
        public int maxTokens;
    }

    [Serializable]
    private sealed class OpenAIChatCompletionRequest
    {
        public string model;
        public OpenAIChatMessage[] messages;
        public float temperature;
        public int max_tokens;
    }

    [Serializable]
    private sealed class OpenAIChatMessage
    {
        public string role;
        public string content;
    }

    [Serializable]
    private sealed class OpenAIChatCompletionResponse
    {
        public OpenAIChoice[] choices;
    }

    [Serializable]
    private sealed class OpenAIChoice
    {
        public OpenAIChatMessage message;
    }

    [Serializable]
    private sealed class OpenAITranscriptionResponse
    {
        public string text;
    }

    [Serializable]
    private sealed class OpenAIErrorResponse
    {
        public OpenAIError error;
    }

    [Serializable]
    private sealed class OpenAIError
    {
        public string message;
    }
}
