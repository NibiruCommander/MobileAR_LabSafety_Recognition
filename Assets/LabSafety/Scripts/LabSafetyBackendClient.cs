using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

[Serializable]
public class AccountBackendConfig
{
    public bool enabled = true;
    public string editorBaseUrl = "http://127.0.0.1:8000";
    public string deviceBaseUrl = "http://127.0.0.1:8000";
    public int requestTimeoutSeconds = 20;
}

[Serializable]
public class UserProfile
{
    public string userId;
    public string displayName;
    public string email;
    public string schoolPersonId;
    public string accountType;
    public bool mustChangePassword;
}

[Serializable]
public class RegisterAccountRequest
{
    public string displayName;
    public string email;
    public string schoolPersonId;
    public string accountType;
    public string password;
}

[Serializable]
public class LoginAccountRequest
{
    public string email;
    public string password;
}

[Serializable]
public class ChangePasswordRequest
{
    public string currentPassword;
    public string newPassword;
}

[Serializable]
public class AuthResponse
{
    public UserProfile user;
    public string sessionToken;
    public string expiresAt;
}

[Serializable]
public class EquipmentProgressDto
{
    public string equipmentId;
    public List<string> completedItems = new List<string>();
}

[Serializable]
public class ProgressSnapshotDto
{
    public int revision;
    public List<EquipmentProgressDto> equipmentRecords = new List<EquipmentProgressDto>();
    public int highestGeneralExamScore;
    public string generalExamPassedAt;
    public List<string> checkedPointIds = new List<string>();
    public string exitRouteTargetId;
    public string exitRouteCompletedAt;
    public string updatedAt;
}

[Serializable]
public class CertificateSummary
{
    public string certificateId;
    public string status;
    public string verificationUrl;
    public string policyVersion;
    public string issuedAt;
    public string expiresAt;

    public bool IsActive => string.Equals(status, "active", StringComparison.OrdinalIgnoreCase)
                            && !string.IsNullOrWhiteSpace(verificationUrl);
}

[Serializable]
public class SyncResult
{
    public ProgressSnapshotDto progress;
    public CertificateSummary certificate;
}

[Serializable]
public class BackendErrorResponse
{
    public string detail;
}

public sealed class LabSafetyBackendClient : MonoBehaviour
{
    private const string ConfigResourcePath = "Account/AccountBackendConfig";

    public AccountBackendConfig config = new AccountBackendConfig();
    public string LastSessionExpiresAt { get; private set; }

    private void Awake()
    {
        LoadConfig();
    }

    public IEnumerator Register(RegisterAccountRequest request, Action<AuthResponse, string> callback)
    {
        yield return SendJson("POST", "/api/v1/auth/register", request, string.Empty, callback);
    }

    public IEnumerator Login(LoginAccountRequest request, Action<AuthResponse, string> callback)
    {
        yield return SendJson("POST", "/api/v1/auth/login", request, string.Empty, callback);
    }

    public IEnumerator GetCurrentUser(string token, Action<UserProfile, string> callback)
    {
        yield return SendWithoutBody("GET", "/api/v1/me", token, callback);
    }

    public IEnumerator SyncProgress(string token, ProgressSnapshotDto progress, Action<SyncResult, string> callback)
    {
        yield return SendJson("PUT", "/api/v1/progress", progress, token, callback);
    }

    public IEnumerator ChangePassword(string token, ChangePasswordRequest request, Action<UserProfile, string> callback)
    {
        yield return SendJson("POST", "/api/v1/auth/change-password", request, token, callback);
    }

    public IEnumerator Logout(string token, Action<bool> callback)
    {
        string url = BuildUrl("/api/v1/auth/logout");
        using (UnityWebRequest webRequest = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
        {
            webRequest.downloadHandler = new DownloadHandlerBuffer();
            webRequest.timeout = Mathf.Max(5, config.requestTimeoutSeconds);
            ApplyHeaders(webRequest, token);
            yield return webRequest.SendWebRequest();
            callback?.Invoke(webRequest.result == UnityWebRequest.Result.Success);
        }
    }

    private IEnumerator SendJson<TRequest, TResponse>(string method, string path, TRequest payload, string token, Action<TResponse, string> callback)
    {
        string body = JsonUtility.ToJson(payload);
        using (UnityWebRequest webRequest = new UnityWebRequest(BuildUrl(path), method))
        {
            webRequest.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            webRequest.downloadHandler = new DownloadHandlerBuffer();
            webRequest.timeout = Mathf.Max(5, config.requestTimeoutSeconds);
            webRequest.SetRequestHeader("Content-Type", "application/json");
            ApplyHeaders(webRequest, token);
            yield return webRequest.SendWebRequest();
            CompleteRequest(webRequest, callback);
        }
    }

    private IEnumerator SendWithoutBody<TResponse>(string method, string path, string token, Action<TResponse, string> callback)
    {
        using (UnityWebRequest webRequest = new UnityWebRequest(BuildUrl(path), method))
        {
            webRequest.downloadHandler = new DownloadHandlerBuffer();
            webRequest.timeout = Mathf.Max(5, config.requestTimeoutSeconds);
            ApplyHeaders(webRequest, token);
            yield return webRequest.SendWebRequest();
            CompleteRequest(webRequest, callback);
        }
    }

    private void CompleteRequest<TResponse>(UnityWebRequest webRequest, Action<TResponse, string> callback)
    {
        string renewedExpiry = webRequest.GetResponseHeader("X-Session-Expires-At");
        if (!string.IsNullOrWhiteSpace(renewedExpiry))
        {
            LastSessionExpiresAt = renewedExpiry;
        }

        if (webRequest.result != UnityWebRequest.Result.Success)
        {
            string message = webRequest.error;
            try
            {
                BackendErrorResponse error = JsonUtility.FromJson<BackendErrorResponse>(webRequest.downloadHandler.text);
                if (error != null && !string.IsNullOrWhiteSpace(error.detail))
                {
                    message = error.detail;
                }
            }
            catch
            {
                // Preserve the transport error when the response is not JSON.
            }

            callback?.Invoke(default, message);
            return;
        }

        try
        {
            callback?.Invoke(JsonUtility.FromJson<TResponse>(webRequest.downloadHandler.text), string.Empty);
        }
        catch (Exception exception)
        {
            callback?.Invoke(default, "Invalid server response: " + exception.Message);
        }
    }

    private void ApplyHeaders(UnityWebRequest request, string token)
    {
        request.SetRequestHeader("Accept", "application/json");
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.SetRequestHeader("Authorization", "Bearer " + token);
        }
    }

    private string BuildUrl(string path)
    {
        string baseUrl;
#if UNITY_EDITOR
        baseUrl = config.editorBaseUrl;
#else
        baseUrl = config.deviceBaseUrl;
#endif
        return (baseUrl ?? string.Empty).TrimEnd('/') + path;
    }

    private void LoadConfig()
    {
        TextAsset asset = Resources.Load<TextAsset>(ConfigResourcePath);
        if (asset == null || string.IsNullOrWhiteSpace(asset.text))
        {
            return;
        }

        try
        {
            AccountBackendConfig loaded = JsonUtility.FromJson<AccountBackendConfig>(asset.text);
            if (loaded != null)
            {
                config = loaded;
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Account backend configuration could not be loaded: " + exception.Message);
        }
    }
}
