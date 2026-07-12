using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public sealed class LocalSpeechTranscriptionClient : MonoBehaviour
{
    private const string ConfigResource = "AITutor/SpeechConfig";
    private const string DefaultEditorApiUrl = "http://127.0.0.1:8000/api/transcribe";
    private const string DefaultDeviceApiUrl = "http://192.168.10.64:8000/api/transcribe";

    [SerializeField] private bool enabledClient = true;
    [SerializeField] private string editorApiUrl = DefaultEditorApiUrl;
    [SerializeField] private string deviceApiUrl = DefaultDeviceApiUrl;
    [SerializeField, Min(10)] private int requestTimeoutSeconds = 180;
    private UnityWebRequest activeRequest;

    public string CurrentApiUrl => Application.isEditor ? NormalizeUrl(editorApiUrl, DefaultEditorApiUrl) : NormalizeUrl(deviceApiUrl, DefaultDeviceApiUrl);

    public static LocalSpeechTranscriptionClient EnsureInstance()
    {
        LocalSpeechTranscriptionClient client = FindObjectOfType<LocalSpeechTranscriptionClient>();
        if (client != null)
        {
            return client;
        }

        GameObject root = new GameObject("LocalSpeechTranscriptionClient");
        return root.AddComponent<LocalSpeechTranscriptionClient>();
    }

    public void CancelActiveRequest()
    {
        if (activeRequest == null)
        {
            return;
        }

        activeRequest.Abort();
        activeRequest.Dispose();
        activeRequest = null;
    }

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        LoadConfig();
    }

    public IEnumerator TranscribeAudio(byte[] wavBytes, Action<string> onComplete, Action<string> onError)
    {
        if (!enabledClient)
        {
            onError?.Invoke(LocalizationManager.IsChinese ? "本地语音识别当前已关闭。" : "Local speech recognition is disabled.");
            yield break;
        }

        if (wavBytes == null || wavBytes.Length == 0)
        {
            onError?.Invoke(LocalizationManager.IsChinese ? "没有录到语音。" : "No voice was recorded.");
            yield break;
        }

        string language = LocalizationManager.IsChinese ? "zh" : "en";
        string rawApiUrl = CurrentApiUrl.Replace("/api/transcribe", "/api/transcribe-wav")
            + "?language=" + UnityWebRequest.EscapeURL(language);
        CancelActiveRequest();
        using (UnityWebRequest request = new UnityWebRequest(rawApiUrl, UnityWebRequest.kHttpVerbPOST))
        {
            activeRequest = request;
            request.uploadHandler = new UploadHandlerRaw(wavBytes);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "audio/wav");
            request.SetRequestHeader("Accept", "application/json");
            request.timeout = requestTimeoutSeconds;
            yield return request.SendWebRequest();
            if (ReferenceEquals(activeRequest, request)) activeRequest = null;

            string body = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
            if (request.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(BuildError(request, body));
                yield break;
            }

            SpeechTranscriptionResponse response;
            try
            {
                response = JsonUtility.FromJson<SpeechTranscriptionResponse>(body);
            }
            catch (Exception exception)
            {
                onError?.Invoke(LocalizationManager.IsChinese
                    ? "本地语音识别返回格式错误：" + exception.Message
                    : "The local speech response could not be parsed: " + exception.Message);
                yield break;
            }

            if (response == null || string.IsNullOrWhiteSpace(response.text))
            {
                onError?.Invoke(LocalizationManager.IsChinese ? "没有识别到清晰语音。" : "No clear speech was recognized.");
                yield break;
            }

            onComplete?.Invoke(response.text.Trim());
        }
    }

    private void OnDestroy()
    {
        CancelActiveRequest();
    }

    private string BuildError(UnityWebRequest request, string body)
    {
        string detail = request.responseCode + " " + request.error;
        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                FastApiError error = JsonUtility.FromJson<FastApiError>(body);
                if (error != null && !string.IsNullOrWhiteSpace(error.detail)) detail = error.detail;
            }
            catch
            {
                // Keep the HTTP error when the backend returned non-JSON content.
            }
        }

        if (request.responseCode == 422)
        {
            return LocalizationManager.IsChinese
                ? "没有识别到清晰语音。请点一次麦克风开始，说完后再点一次结束，并确认系统输入音量正常。"
                : "No clear speech was detected. Tap once to start, tap again after speaking, and check the system input level.";
        }

        if (request.responseCode >= 400 && request.responseCode < 500)
        {
            return LocalizationManager.IsChinese ? "语音识别请求未完成：" + detail : "The speech request could not be completed: " + detail;
        }

        return LocalizationManager.IsChinese
            ? $"无法连接本地语音服务（{CurrentApiUrl}）：{detail}。请先在 Mac 运行 Backend/start_local.sh。"
            : $"Could not reach the local speech service ({CurrentApiUrl}): {detail}. Start Backend/start_local.sh on the Mac.";
    }

    private void LoadConfig()
    {
        TextAsset asset = Resources.Load<TextAsset>(ConfigResource);
        if (asset == null) return;

        try
        {
            SpeechClientConfig config = JsonUtility.FromJson<SpeechClientConfig>(asset.text);
            if (config == null) return;
            enabledClient = config.enabled;
            if (!string.IsNullOrWhiteSpace(config.editorApiUrl)) editorApiUrl = config.editorApiUrl.Trim();
            if (!string.IsNullOrWhiteSpace(config.deviceApiUrl)) deviceApiUrl = config.deviceApiUrl.Trim();
            if (config.requestTimeoutSeconds > 0) requestTimeoutSeconds = Mathf.Max(10, config.requestTimeoutSeconds);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Speech config parse failed: " + exception.Message);
        }
    }

    private static string NormalizeUrl(string value, string fallback)
    {
        string result = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        result = result.TrimEnd('/');
        return result.EndsWith("/api/transcribe", StringComparison.OrdinalIgnoreCase) ? result : result + "/api/transcribe";
    }

    [Serializable]
    private sealed class SpeechClientConfig
    {
        public bool enabled = true;
        public string editorApiUrl;
        public string deviceApiUrl;
        public int requestTimeoutSeconds;
    }

    [Serializable]
    private sealed class SpeechTranscriptionResponse
    {
        public string text;
        public string language;
        public float languageProbability;
    }

    [Serializable]
    private sealed class FastApiError
    {
        public string detail;
    }
}
