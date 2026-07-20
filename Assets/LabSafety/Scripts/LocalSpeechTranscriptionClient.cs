using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Networking;

public sealed class LocalSpeechTranscriptionClient : MonoBehaviour
{
    private const string ConfigResource = "AITutor/SpeechConfig";
    private const string DefaultEditorApiUrl = "http://127.0.0.1:8000/api/transcribe";
    private const string DefaultDeviceApiUrl = "http://fansihandeMacBook-Air.local:8000/api/transcribe";

    [SerializeField] private bool enabledClient = true;
    [SerializeField] private bool preferOnDeviceRecognition = true;
    [SerializeField] private bool allowRemoteDeviceFallback;
    [SerializeField] private string editorApiUrl = DefaultEditorApiUrl;
    [SerializeField] private string deviceApiUrl = DefaultDeviceApiUrl;
    [SerializeField, Min(10)] private int requestTimeoutSeconds = 180;
    [SerializeField, Range(1, 5)] private int deviceReconnectAttempts = 3;
    private UnityWebRequest activeRequest;
    private int requestGeneration;
    private bool onDeviceRequestPending;
    private string onDeviceTranscript;
    private string onDeviceError;

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void _LabSafetyTranscribeOnDevice(string wavPath, string language, string gameObjectName);

    [DllImport("__Internal")]
    private static extern void _LabSafetyCancelOnDeviceSpeech();
#endif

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
        requestGeneration++;
#if UNITY_IOS && !UNITY_EDITOR
        if (onDeviceRequestPending)
        {
            _LabSafetyCancelOnDeviceSpeech();
        }
#endif
        onDeviceRequestPending = false;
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

#if UNITY_IOS && !UNITY_EDITOR
        if (preferOnDeviceRecognition)
        {
            string transcript = string.Empty;
            string localError = string.Empty;
            yield return TranscribeOnDevice(wavBytes, value => transcript = value, value => localError = value);
            if (!string.IsNullOrWhiteSpace(transcript))
            {
                onComplete?.Invoke(transcript);
                yield break;
            }
            if (!allowRemoteDeviceFallback)
            {
                onError?.Invoke(string.IsNullOrWhiteSpace(localError)
                    ? LocalizedVoiceFallbackMessage()
                    : localError);
                yield break;
            }
        }
#endif

        yield return TranscribeWithHttp(wavBytes, onComplete, onError);
    }

    private IEnumerator TranscribeWithHttp(byte[] wavBytes, Action<string> onComplete, Action<string> onError)
    {

        string language = LocalizationManager.IsChinese ? "zh" : "en";
        string rawApiUrl = CurrentApiUrl.Replace("/api/transcribe", "/api/transcribe-wav")
            + "?language=" + UnityWebRequest.EscapeURL(language);
        CancelActiveRequest();
        int operationGeneration = requestGeneration;
        int attempts = Application.isEditor ? 1 : Mathf.Max(1, deviceReconnectAttempts);

        for (int attempt = 0; attempt < attempts; attempt++)
        {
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
                if (operationGeneration != requestGeneration) yield break;

                string body = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    if (ShouldRetryConnection(request, attempt, attempts))
                    {
                        Debug.LogWarning($"Speech service connection attempt {attempt + 1}/{attempts} failed; retrying: {request.error}");
                        yield return new WaitForSecondsRealtime(1.5f * (attempt + 1));
                        if (operationGeneration != requestGeneration) yield break;
                        continue;
                    }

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
                yield break;
            }
        }
    }

#if UNITY_IOS && !UNITY_EDITOR
    private IEnumerator TranscribeOnDevice(byte[] wavBytes, Action<string> onComplete, Action<string> onError)
    {
        CancelActiveRequest();
        int operationGeneration = requestGeneration;
        string path = Path.Combine(Application.temporaryCachePath, $"AITutorSpeech-{Guid.NewGuid():N}.wav");
        try
        {
            File.WriteAllBytes(path, wavBytes);
        }
        catch (Exception exception)
        {
            onError?.Invoke(LocalizedVoiceFallbackMessage() + " " + exception.Message);
            yield break;
        }

        onDeviceTranscript = string.Empty;
        onDeviceError = string.Empty;
        onDeviceRequestPending = true;
        _LabSafetyTranscribeOnDevice(path, LocalizationManager.IsChinese ? "zh-CN" : "en-US", gameObject.name);

        float deadline = Time.realtimeSinceStartup + 35f;
        while (onDeviceRequestPending && operationGeneration == requestGeneration && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        if (onDeviceRequestPending && operationGeneration == requestGeneration)
        {
            _LabSafetyCancelOnDeviceSpeech();
            onDeviceRequestPending = false;
            onDeviceError = LocalizedVoiceFallbackMessage();
        }

        try
        {
            File.Delete(path);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not remove temporary speech recording: " + exception.Message);
        }

        if (operationGeneration != requestGeneration)
        {
            yield break;
        }
        if (!string.IsNullOrWhiteSpace(onDeviceTranscript))
        {
            onComplete?.Invoke(onDeviceTranscript.Trim());
        }
        else
        {
            onError?.Invoke(string.IsNullOrWhiteSpace(onDeviceError) ? LocalizedVoiceFallbackMessage() : onDeviceError);
        }
    }

    public void OnLabSafetyOnDeviceSpeechResult(string transcript)
    {
        onDeviceTranscript = transcript ?? string.Empty;
        onDeviceRequestPending = false;
    }

    public void OnLabSafetyOnDeviceSpeechError(string error)
    {
        Debug.LogWarning("On-device speech recognition failed: " + error);
        onDeviceError = LocalizedVoiceFallbackMessage();
        onDeviceRequestPending = false;
    }
#endif

    private static string LocalizedVoiceFallbackMessage()
    {
        return LocalizationManager.IsChinese
            ? "本机语音识别暂时不可用，请切换到键盘输入；文字 AI 仍可正常使用。"
            : "On-device speech recognition is temporarily unavailable. Switch to keyboard input; typed AI remains available.";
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

    private static bool ShouldRetryConnection(UnityWebRequest request, int attempt, int attempts)
    {
        if (attempt + 1 >= attempts || request == null || request.responseCode != 0) return false;
        return string.IsNullOrWhiteSpace(request.error)
            || request.error.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) < 0;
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
            preferOnDeviceRecognition = config.preferOnDeviceRecognition;
            allowRemoteDeviceFallback = config.allowRemoteDeviceFallback;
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
        public bool preferOnDeviceRecognition = true;
        public bool allowRemoteDeviceFallback;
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
