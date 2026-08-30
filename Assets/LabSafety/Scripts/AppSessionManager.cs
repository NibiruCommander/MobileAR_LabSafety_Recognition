using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public enum AccountSyncState
{
    Guest,
    Offline,
    Syncing,
    Synced,
    Error
}

[Serializable]
public class LocalAccountState
{
    public int version = 1;
    public UserProfile user;
    public ProgressSnapshotDto progress = new ProgressSnapshotDto();
    public CertificateSummary certificate = new CertificateSummary();
    public bool pendingSync;
    public string savedAt;
}

public sealed class AppSessionManager : MonoBehaviour
{
    private const string CachedProfileKey = "LabSafety.ActiveProfile";
    private const string SessionExpiryKey = "LabSafety.ActiveSessionExpiry";
    private const string LegacyCapturedKey = "LabSafety.LegacyProgressCaptured";
    private const string LegacyDecisionKey = "LabSafety.LegacyProgressDecision";
    private const float SyncDebounceSeconds = 1.25f;

    public static event Action SessionChanged;
    public static event Action SyncStateChanged;
    public static event Action LegacyImportAvailable;

    public UserProfile CurrentUser { get; private set; }
    public CertificateSummary CurrentCertificate { get; private set; } = new CertificateSummary();
    public AccountSyncState SyncState { get; private set; } = AccountSyncState.Guest;
    public string LastSyncError { get; private set; } = string.Empty;
    public bool GuestModeChosen { get; private set; }
    public bool IsAuthenticated => CurrentUser != null && !string.IsNullOrWhiteSpace(sessionToken);
    public bool HasActiveCertificate => IsAuthenticated && CurrentCertificate != null && CurrentCertificate.IsActive;
    public bool HasPendingSync { get; private set; }
    public bool HasLegacyProgress => File.Exists(LegacyProgressPath) && string.IsNullOrWhiteSpace(PlayerPrefs.GetString(LegacyDecisionKey, string.Empty));

    private static AppSessionManager instance;
    private LabSafetyBackendClient backendClient;
    private string sessionToken = string.Empty;
    private string sessionExpiresAt = string.Empty;
    private bool applyingProgress;
    private Coroutine syncDebounce;

    public static AppSessionManager EnsureInstance()
    {
        if (instance != null)
        {
            return instance;
        }

        instance = FindObjectOfType<AppSessionManager>();
        if (instance != null)
        {
            return instance;
        }

        GameObject root = new GameObject("AppSessionManager");
        instance = root.AddComponent<AppSessionManager>();
        return instance;
    }

    public static bool CanRecordProgress()
    {
        return instance != null && instance.IsAuthenticated;
    }

    public static bool ActiveCertificateAvailable => instance != null && instance.HasActiveCertificate;

    public static void RequireLogin(string reason = "")
    {
        AccountAccessUI.EnsureInstance().ShowAuthenticationRequired(reason);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        backendClient = gameObject.GetComponent<LabSafetyBackendClient>() ?? gameObject.AddComponent<LabSafetyBackendClient>();
        CaptureLegacyProgressOnce();
        RestoreCachedSessionOrGuest();
    }

    public void EnterGuestMode()
    {
        GuestModeChosen = true;
        ClearActiveSession(true);
        SetSyncState(AccountSyncState.Guest);
        ClearRuntimeProgress();
        ApplyIdentityToContentManagers();
        SessionChanged?.Invoke();
    }

    public void Register(RegisterAccountRequest request, Action<string> completed)
    {
        if (request == null)
        {
            completed?.Invoke(Localize("注册信息不完整。", "Registration details are incomplete."));
            return;
        }

        StartCoroutine(backendClient.Register(request, (response, error) =>
        {
            if (!string.IsNullOrWhiteSpace(error) || response == null || response.user == null)
            {
                completed?.Invoke(error);
                return;
            }

            ActivateSession(response);
            completed?.Invoke(string.Empty);
        }));
    }

    public void Login(string email, string password, Action<string> completed)
    {
        LoginAccountRequest request = new LoginAccountRequest
        {
            email = email?.Trim(),
            password = password ?? string.Empty
        };
        StartCoroutine(backendClient.Login(request, (response, error) =>
        {
            if (!string.IsNullOrWhiteSpace(error) || response == null || response.user == null)
            {
                completed?.Invoke(error);
                return;
            }

            ActivateSession(response);
            completed?.Invoke(string.Empty);
        }));
    }

    public void ChangePassword(string currentPassword, string newPassword, Action<string> completed)
    {
        if (!IsAuthenticated)
        {
            completed?.Invoke(Localize("请先登录。", "Please log in first."));
            return;
        }

        ChangePasswordRequest request = new ChangePasswordRequest
        {
            currentPassword = currentPassword ?? string.Empty,
            newPassword = newPassword ?? string.Empty
        };
        StartCoroutine(backendClient.ChangePassword(sessionToken, request, (profile, error) =>
        {
            if (profile != null)
            {
                CurrentUser = profile;
                CacheSessionProfile();
                SessionChanged?.Invoke();
            }
            completed?.Invoke(error);
        }));
    }

    public void Logout(bool switchingAccount)
    {
        string tokenToRevoke = sessionToken;
        SaveCurrentState(true);
        ClearActiveSession(true);
        GuestModeChosen = !switchingAccount;
        ClearRuntimeProgress();
        ApplyIdentityToContentManagers();
        SetSyncState(AccountSyncState.Guest);
        SessionChanged?.Invoke();

        if (!string.IsNullOrWhiteSpace(tokenToRevoke))
        {
            StartCoroutine(backendClient.Logout(tokenToRevoke, _ => { }));
        }
    }

    public void NotifyProgressChanged()
    {
        if (applyingProgress || !IsAuthenticated)
        {
            return;
        }

        HasPendingSync = true;
        SaveCurrentState(true);
        if (syncDebounce != null)
        {
            StopCoroutine(syncDebounce);
        }
        syncDebounce = StartCoroutine(DebouncedSync());
    }

    public void SynchronizeNow()
    {
        if (!IsAuthenticated)
        {
            return;
        }

        if (syncDebounce != null)
        {
            StopCoroutine(syncDebounce);
            syncDebounce = null;
        }
        StartCoroutine(SynchronizeRoutine());
    }

    public void ImportLegacyProgress()
    {
        if (!IsAuthenticated || !HasLegacyProgress)
        {
            return;
        }

        LocalAccountState legacy = ReadState(LegacyProgressPath);
        if (legacy?.progress != null)
        {
            ProgressSnapshotDto merged = MergeProgress(BuildCurrentSnapshot(), legacy.progress);
            ApplyProgressSnapshot(merged);
            PlayerPrefs.SetString(LegacyDecisionKey, "imported:" + CurrentUser.userId);
            PlayerPrefs.Save();
            NotifyProgressChanged();
        }
    }

    public void DeclineLegacyProgress()
    {
        PlayerPrefs.SetString(LegacyDecisionKey, "declined");
        PlayerPrefs.Save();
    }

    public string GetDisplayIdentity()
    {
        if (!IsAuthenticated)
        {
            return Localize("未登录\n登录可保存进度", "Not signed in\nLog in to save progress");
        }

        string sync = SyncState == AccountSyncState.Synced
            ? Localize("已同步", "Synced")
            : SyncState == AccountSyncState.Syncing
                ? Localize("同步中", "Syncing")
                : Localize("离线 · 待同步", "Offline · Pending sync");
        return $"{CurrentUser.displayName}\n{CurrentUser.schoolPersonId} · {sync}";
    }

    private IEnumerator DebouncedSync()
    {
        yield return new WaitForSecondsRealtime(SyncDebounceSeconds);
        syncDebounce = null;
        yield return SynchronizeRoutine();
    }

    private IEnumerator SynchronizeRoutine()
    {
        if (!IsAuthenticated)
        {
            yield break;
        }

        SetSyncState(AccountSyncState.Syncing);
        ProgressSnapshotDto local = BuildCurrentSnapshot();
        bool finished = false;
        SyncResult result = null;
        string error = string.Empty;
        yield return backendClient.SyncProgress(sessionToken, local, (response, responseError) =>
        {
            result = response;
            error = responseError;
            finished = true;
        });

        if (!finished || !string.IsNullOrWhiteSpace(error) || result?.progress == null)
        {
            LastSyncError = string.IsNullOrWhiteSpace(error) ? "Sync did not complete." : error;
            if (IsAuthenticationFailure(error))
            {
                ClearActiveSession(true);
                ClearRuntimeProgress();
                ApplyIdentityToContentManagers();
                SetSyncState(AccountSyncState.Guest);
                GuestModeChosen = false;
                SessionChanged?.Invoke();
                AccountAccessUI.EnsureInstance().ShowStartupIfNeeded();
                yield break;
            }
            HasPendingSync = true;
            SaveCurrentState(true);
            SetSyncState(AccountSyncState.Offline);
            yield break;
        }

        ApplyProgressSnapshot(result.progress);
        CurrentCertificate = result.certificate ?? CurrentCertificate ?? new CertificateSummary();
        UpdateRenewedSessionExpiry();
        HasPendingSync = false;
        LastSyncError = string.Empty;
        SaveCurrentState(false);
        SetSyncState(AccountSyncState.Synced);
        AdmissionProgressManager.EnsureInstance().NotifyStateChanged();
    }

    private void ActivateSession(AuthResponse response)
    {
        CurrentUser = response.user;
        sessionToken = response.sessionToken;
        sessionExpiresAt = response.expiresAt;
        GuestModeChosen = false;
        SecureSessionTokenStore.Save(sessionToken);
        CacheSessionProfile();
        LoadCurrentUserState();
        ApplyIdentityToContentManagers();
        SessionChanged?.Invoke();
        if (HasLegacyProgress)
        {
            LegacyImportAvailable?.Invoke();
        }
        SynchronizeNow();
    }

    private void RestoreCachedSessionOrGuest()
    {
        string profileJson = PlayerPrefs.GetString(CachedProfileKey, string.Empty);
        sessionExpiresAt = PlayerPrefs.GetString(SessionExpiryKey, string.Empty);
        sessionToken = SecureSessionTokenStore.Load();
        if (string.IsNullOrWhiteSpace(profileJson) || string.IsNullOrWhiteSpace(sessionToken) || SessionExpired(sessionExpiresAt))
        {
            ClearActiveSession(true);
            ClearRuntimeProgress();
            SetSyncState(AccountSyncState.Guest);
            return;
        }

        try
        {
            CurrentUser = JsonUtility.FromJson<UserProfile>(profileJson);
        }
        catch
        {
            CurrentUser = null;
        }

        if (CurrentUser == null || string.IsNullOrWhiteSpace(CurrentUser.userId))
        {
            ClearActiveSession(true);
            ClearRuntimeProgress();
            return;
        }

        LoadCurrentUserState();
        ApplyIdentityToContentManagers();
        SetSyncState(AccountSyncState.Offline);
        SessionChanged?.Invoke();
        StartCoroutine(ValidateRestoredSession());
    }

    private IEnumerator ValidateRestoredSession()
    {
        UserProfile serverProfile = null;
        string error = string.Empty;
        yield return backendClient.GetCurrentUser(sessionToken, (profile, responseError) =>
        {
            serverProfile = profile;
            error = responseError;
        });

        if (serverProfile != null)
        {
            CurrentUser = serverProfile;
            UpdateRenewedSessionExpiry();
            CacheSessionProfile();
            ApplyIdentityToContentManagers();
            SessionChanged?.Invoke();
            SynchronizeNow();
        }
        else if (IsAuthenticationFailure(error))
        {
            LastSyncError = error;
            ClearActiveSession(true);
            ClearRuntimeProgress();
            ApplyIdentityToContentManagers();
            SetSyncState(AccountSyncState.Guest);
            GuestModeChosen = false;
            SessionChanged?.Invoke();
            AccountAccessUI.EnsureInstance().ShowStartupIfNeeded();
        }
        else
        {
            LastSyncError = error;
            SetSyncState(AccountSyncState.Offline);
        }
    }

    private static bool IsAuthenticationFailure(string error)
    {
        return !string.IsNullOrWhiteSpace(error)
               && (error.IndexOf("Session is invalid or expired", StringComparison.OrdinalIgnoreCase) >= 0
                   || error.IndexOf("Account no longer exists", StringComparison.OrdinalIgnoreCase) >= 0
                   || error.IndexOf("Authentication required", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private void UpdateRenewedSessionExpiry()
    {
        if (!string.IsNullOrWhiteSpace(backendClient.LastSessionExpiresAt))
        {
            sessionExpiresAt = backendClient.LastSessionExpiresAt;
            PlayerPrefs.SetString(SessionExpiryKey, sessionExpiresAt);
            PlayerPrefs.Save();
        }
    }

    private void CaptureLegacyProgressOnce()
    {
        if (PlayerPrefs.GetInt(LegacyCapturedKey, 0) == 1)
        {
            return;
        }

        ProgressSnapshotDto legacy = BuildCurrentSnapshot();
        bool hasTraining = legacy.equipmentRecords != null && legacy.equipmentRecords.Any(item => item.completedItems != null && item.completedItems.Count > 0);
        bool hasAdmission = legacy.highestGeneralExamScore > 0 || (legacy.checkedPointIds != null && legacy.checkedPointIds.Count > 0);
        if (hasTraining || hasAdmission)
        {
            WriteState(LegacyProgressPath, new LocalAccountState
            {
                progress = legacy,
                pendingSync = false,
                savedAt = DateTime.UtcNow.ToString("o")
            });
        }

        PlayerPrefs.SetInt(LegacyCapturedKey, 1);
        PlayerPrefs.Save();
    }

    private void LoadCurrentUserState()
    {
        LocalAccountState state = ReadState(CurrentStatePath);
        CurrentCertificate = state?.certificate ?? new CertificateSummary();
        HasPendingSync = state?.pendingSync ?? false;
        ApplyProgressSnapshot(state?.progress ?? new ProgressSnapshotDto());
    }

    private void SaveCurrentState(bool pendingSync)
    {
        if (!IsAuthenticated)
        {
            return;
        }

        HasPendingSync = pendingSync;
        WriteState(CurrentStatePath, new LocalAccountState
        {
            user = CurrentUser,
            progress = BuildCurrentSnapshot(),
            certificate = CurrentCertificate ?? new CertificateSummary(),
            pendingSync = pendingSync,
            savedAt = DateTime.UtcNow.ToString("o")
        });
    }

    private ProgressSnapshotDto BuildCurrentSnapshot()
    {
        TrainingProgressManager training = TrainingProgressManager.EnsureInstance();
        AdmissionProgressManager admission = AdmissionProgressManager.EnsureInstance();
        return new ProgressSnapshotDto
        {
            revision = ReadState(CurrentStatePath)?.progress?.revision ?? 0,
            equipmentRecords = training.progressRecords
                .Where(item => item != null && !string.IsNullOrWhiteSpace(item.equipmentId))
                .Select(item => new EquipmentProgressDto
                {
                    equipmentId = item.equipmentId,
                    completedItems = new List<string>(item.completedItems ?? new List<string>())
                }).ToList(),
            highestGeneralExamScore = admission.highestGeneralExamScore,
            generalExamPassedAt = admission.generalExamPassedAt ?? string.Empty,
            checkedPointIds = new List<string>(admission.checkedPointIds ?? new List<string>()),
            exitRouteTargetId = admission.exitRouteTargetId ?? string.Empty,
            exitRouteCompletedAt = admission.exitRouteCompletedAt ?? string.Empty
        };
    }

    private void ApplyProgressSnapshot(ProgressSnapshotDto snapshot)
    {
        snapshot = snapshot ?? new ProgressSnapshotDto();
        applyingProgress = true;
        try
        {
            TrainingProgressManager.EnsureInstance().ReplaceProgressRecords(
                (snapshot.equipmentRecords ?? new List<EquipmentProgressDto>())
                    .Select(item => new EquipmentProgressRecord
                    {
                        equipmentId = item.equipmentId,
                        completedItems = new List<string>(item.completedItems ?? new List<string>())
                    }).ToList(),
                false);
            AdmissionProgressManager.EnsureInstance().ReplaceProgress(new AdmissionProgressSnapshot
            {
                highestGeneralExamScore = snapshot.highestGeneralExamScore,
                generalExamPassedAt = snapshot.generalExamPassedAt,
                checkedPointIds = new List<string>(snapshot.checkedPointIds ?? new List<string>()),
                exitRouteTargetId = snapshot.exitRouteTargetId,
                exitRouteCompletedAt = snapshot.exitRouteCompletedAt,
                exitRouteCompleted = (snapshot.checkedPointIds ?? new List<string>()).Contains(AdmissionProgressManager.SafetyExitOne)
                                     && (snapshot.checkedPointIds ?? new List<string>()).Contains(AdmissionProgressManager.SafetyExitTwo)
            }, false);
        }
        finally
        {
            applyingProgress = false;
        }
    }

    private void ClearRuntimeProgress()
    {
        applyingProgress = true;
        try
        {
            TrainingProgressManager.EnsureInstance().ReplaceProgressRecords(new List<EquipmentProgressRecord>(), false);
            AdmissionProgressManager.EnsureInstance().ReplaceProgress(new AdmissionProgressSnapshot(), false);
            CurrentCertificate = new CertificateSummary();
            HasPendingSync = false;
        }
        finally
        {
            applyingProgress = false;
        }
    }

    private static ProgressSnapshotDto MergeProgress(ProgressSnapshotDto left, ProgressSnapshotDto right)
    {
        left = left ?? new ProgressSnapshotDto();
        right = right ?? new ProgressSnapshotDto();
        Dictionary<string, HashSet<string>> equipment = new Dictionary<string, HashSet<string>>();
        foreach (EquipmentProgressDto item in (left.equipmentRecords ?? new List<EquipmentProgressDto>()).Concat(right.equipmentRecords ?? new List<EquipmentProgressDto>()))
        {
            if (item == null || string.IsNullOrWhiteSpace(item.equipmentId)) continue;
            if (!equipment.TryGetValue(item.equipmentId, out HashSet<string> items))
            {
                items = new HashSet<string>();
                equipment[item.equipmentId] = items;
            }
            items.UnionWith(item.completedItems ?? new List<string>());
        }

        return new ProgressSnapshotDto
        {
            revision = Mathf.Max(left.revision, right.revision),
            equipmentRecords = equipment.Select(pair => new EquipmentProgressDto { equipmentId = pair.Key, completedItems = pair.Value.ToList() }).ToList(),
            highestGeneralExamScore = Mathf.Max(left.highestGeneralExamScore, right.highestGeneralExamScore),
            generalExamPassedAt = string.IsNullOrWhiteSpace(left.generalExamPassedAt) ? right.generalExamPassedAt : left.generalExamPassedAt,
            checkedPointIds = (left.checkedPointIds ?? new List<string>()).Union(right.checkedPointIds ?? new List<string>()).ToList(),
            exitRouteTargetId = string.IsNullOrWhiteSpace(left.exitRouteTargetId) ? right.exitRouteTargetId : left.exitRouteTargetId,
            exitRouteCompletedAt = string.IsNullOrWhiteSpace(left.exitRouteCompletedAt) ? right.exitRouteCompletedAt : left.exitRouteCompletedAt
        };
    }

    private void ApplyIdentityToContentManagers()
    {
        foreach (SafetyContentManager manager in FindObjectsOfType<SafetyContentManager>())
        {
            manager.studentDisplayName = IsAuthenticated ? CurrentUser.displayName : Localize("游客", "Guest");
            manager.studentIdentifier = IsAuthenticated ? CurrentUser.schoolPersonId : Localize("未登录", "Not signed in");
        }
    }

    private void SetSyncState(AccountSyncState state)
    {
        SyncState = state;
        SyncStateChanged?.Invoke();
    }

    private void CacheSessionProfile()
    {
        PlayerPrefs.SetString(CachedProfileKey, JsonUtility.ToJson(CurrentUser));
        PlayerPrefs.SetString(SessionExpiryKey, sessionExpiresAt ?? string.Empty);
        PlayerPrefs.Save();
    }

    private void ClearActiveSession(bool clearSecureToken)
    {
        CurrentUser = null;
        sessionToken = string.Empty;
        sessionExpiresAt = string.Empty;
        PlayerPrefs.DeleteKey(CachedProfileKey);
        PlayerPrefs.DeleteKey(SessionExpiryKey);
        PlayerPrefs.Save();
        if (clearSecureToken)
        {
            SecureSessionTokenStore.Clear();
        }
    }

    private static bool SessionExpired(string value)
    {
        return !DateTime.TryParse(value, out DateTime expiresAt) || expiresAt.ToUniversalTime() <= DateTime.UtcNow;
    }

    private static LocalAccountState ReadState(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonUtility.FromJson<LocalAccountState>(File.ReadAllText(path));
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Account state could not be read: " + exception.Message);
            return null;
        }
    }

    private static void WriteState(string path, LocalAccountState state)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(state, true));
            if (File.Exists(path)) File.Delete(path);
            File.Move(temporary, path);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Account state could not be saved: " + exception.Message);
        }
    }

    private string CurrentStatePath => CurrentUser == null || string.IsNullOrWhiteSpace(CurrentUser.userId)
        ? string.Empty
        : Path.Combine(Application.persistentDataPath, "Accounts", CurrentUser.userId, "state.json");

    private static string LegacyProgressPath => Path.Combine(Application.persistentDataPath, "Accounts", "legacy-progress.json");

    private static string Localize(string chinese, string english)
    {
        return LocalizationManager.IsChinese ? chinese : english;
    }
}
