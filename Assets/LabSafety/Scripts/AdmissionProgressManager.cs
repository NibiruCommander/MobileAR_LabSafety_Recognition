using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class AdmissionProgressManager : MonoBehaviour
{
    public const int DefaultPassingScore = 80;
    public const string FirstAidCheckpoint = "first_aid_1";
    public const string FireExtinguisherOneCheckpoint = "fire_extinguisher_1";
    public const string FireExtinguisherTwoCheckpoint = "fire_extinguisher_2";
    public const string SafetyExitOne = "safety_exit_1";
    public const string SafetyExitTwo = "safety_exit_2";

    private const string PlayerPrefsKey = "LabSafety.AdmissionProgress";
    private const string IssuedCertificatePlayerPrefsKey = "LabSafety.IssuedAdmissionCertificate";

    public static event Action AdmissionProgressChanged;

    public int highestGeneralExamScore;
    public string generalExamPassedAt;
    public List<string> checkedPointIds = new List<string>();
    public bool exitRouteCompleted;
    public string exitRouteTargetId;
    public string exitRouteCompletedAt;
    public AdmissionProgressSnapshot issuedCertificateSnapshot;

    private static AdmissionProgressManager instance;

    public static readonly string[] RequiredFacilityCheckpoints =
    {
        FirstAidCheckpoint,
        FireExtinguisherOneCheckpoint,
        FireExtinguisherTwoCheckpoint
    };

    public static readonly string[] RequiredExitCheckpoints =
    {
        SafetyExitOne,
        SafetyExitTwo
    };

    public static AdmissionProgressManager EnsureInstance()
    {
        if (instance != null)
        {
            return instance;
        }

        instance = FindObjectOfType<AdmissionProgressManager>();
        if (instance != null)
        {
            return instance;
        }

        GameObject root = new GameObject("AdmissionProgressManager");
        instance = root.AddComponent<AdmissionProgressManager>();
        return instance;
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
        Load();
    }

    public bool GeneralExamPassed => highestGeneralExamScore >= DefaultPassingScore;
    public bool FacilityCheckpointsComplete => RequiredFacilityCheckpoints.All(IsCheckpointCompleted);
    public bool ExitCheckpointsComplete => RequiredExitCheckpoints.All(IsCheckpointCompleted);
    public bool CertificateEligible => GeneralExamPassed && FacilityCheckpointsComplete && ExitCheckpointsComplete;
    public bool CertificateAvailable => AppSessionManager.ActiveCertificateAvailable;

    public AdmissionProgressSnapshot GetIssuedCertificateSnapshot()
    {
        return null;
    }

    public void RecordGeneralExamScore(int score)
    {
        if (!AppSessionManager.CanRecordProgress())
        {
            AppSessionManager.RequireLogin(LocalizationManager.IsChinese
                ? "登录后才能参加正式准入考试。"
                : "Log in to take the formal admission exam.");
            return;
        }

        score = Mathf.Clamp(score, 0, 100);
        if (score <= highestGeneralExamScore && !(score >= DefaultPassingScore && string.IsNullOrWhiteSpace(generalExamPassedAt)))
        {
            return;
        }

        highestGeneralExamScore = Mathf.Max(highestGeneralExamScore, score);
        if (highestGeneralExamScore >= DefaultPassingScore && string.IsNullOrWhiteSpace(generalExamPassedAt))
        {
            generalExamPassedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        SaveAndNotify();
    }

    public bool ReportAdmissionCheckpointDetected(string pointId)
    {
        if (!AppSessionManager.CanRecordProgress())
        {
            return false;
        }

        string normalized = NormalizePointId(pointId);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return false;
        }

        if (!RequiredFacilityCheckpoints.Contains(normalized) && !RequiredExitCheckpoints.Contains(normalized))
        {
            return false;
        }

        if (checkedPointIds.Contains(normalized))
        {
            return false;
        }

        checkedPointIds.Add(normalized);
        RefreshExitCheckpointCompatibilityFields();
        SaveAndNotify();
        return true;
    }

    public void MarkExitRouteCompleted(string exitPointId)
    {
        string normalized = NormalizePointId(exitPointId);
        if (normalized != SafetyExitOne && normalized != SafetyExitTwo)
        {
            return;
        }

        ReportAdmissionCheckpointDetected(normalized);
    }

    private void RefreshExitCheckpointCompatibilityFields()
    {
        bool allExitsChecked = ExitCheckpointsComplete;
        exitRouteCompleted = allExitsChecked;
        if (allExitsChecked)
        {
            exitRouteTargetId = string.Join("+", RequiredExitCheckpoints);
            if (string.IsNullOrWhiteSpace(exitRouteCompletedAt))
            {
                exitRouteCompletedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            }
        }
        else
        {
            exitRouteTargetId = checkedPointIds.FirstOrDefault(id => RequiredExitCheckpoints.Contains(id)) ?? string.Empty;
        }
    }

    public bool IsCheckpointCompleted(string pointId)
    {
        return checkedPointIds.Contains(NormalizePointId(pointId));
    }

    public float GetAdmissionCompletionPercent()
    {
        int done = (GeneralExamPassed ? 1 : 0) +
                   checkedPointIds.Count(id => RequiredFacilityCheckpoints.Contains(id)) +
                   checkedPointIds.Count(id => RequiredExitCheckpoints.Contains(id));
        return done / 6f * 100f;
    }

    [ContextMenu("Reset Admission Progress")]
    public void ResetAdmissionProgress()
    {
        highestGeneralExamScore = 0;
        generalExamPassedAt = string.Empty;
        checkedPointIds.Clear();
        exitRouteCompleted = false;
        exitRouteTargetId = string.Empty;
        exitRouteCompletedAt = string.Empty;
        PlayerPrefs.DeleteKey(PlayerPrefsKey);
        PlayerPrefs.Save();
        AdmissionProgressChanged?.Invoke();
    }

    [ContextMenu("Clear Issued Admission Certificate")]
    public void ClearIssuedCertificate()
    {
        issuedCertificateSnapshot = null;
        PlayerPrefs.DeleteKey(IssuedCertificatePlayerPrefsKey);
        PlayerPrefs.Save();
        AdmissionProgressChanged?.Invoke();
    }

    public void ReplaceProgress(AdmissionProgressSnapshot snapshot, bool persist = true)
    {
        snapshot = snapshot ?? new AdmissionProgressSnapshot();
        NormalizeSnapshot(snapshot);
        highestGeneralExamScore = snapshot.highestGeneralExamScore;
        generalExamPassedAt = snapshot.generalExamPassedAt ?? string.Empty;
        checkedPointIds = new List<string>(snapshot.checkedPointIds ?? new List<string>());
        exitRouteCompleted = snapshot.exitRouteCompleted;
        exitRouteTargetId = snapshot.exitRouteTargetId ?? string.Empty;
        exitRouteCompletedAt = snapshot.exitRouteCompletedAt ?? string.Empty;
        issuedCertificateSnapshot = null;
        RefreshExitCheckpointCompatibilityFields();
        AdmissionProgressChanged?.Invoke();
        if (persist && AppSessionManager.CanRecordProgress())
        {
            AppSessionManager.EnsureInstance().NotifyProgressChanged();
        }
    }

    public void NotifyStateChanged()
    {
        AdmissionProgressChanged?.Invoke();
    }

    private void SaveAndNotify()
    {
        Save();
        AdmissionProgressChanged?.Invoke();
    }

    private void Save()
    {
        if (AppSessionManager.CanRecordProgress())
        {
            AppSessionManager.EnsureInstance().NotifyProgressChanged();
            return;
        }

        AdmissionProgressSnapshot snapshot = CreateCurrentSnapshot(string.Empty);
        PlayerPrefs.SetString(PlayerPrefsKey, JsonUtility.ToJson(snapshot));
        PlayerPrefs.Save();
    }

    private void Load()
    {
        string json = PlayerPrefs.GetString(PlayerPrefsKey, string.Empty);
        if (!string.IsNullOrWhiteSpace(json))
        {
            AdmissionProgressSnapshot snapshot = JsonUtility.FromJson<AdmissionProgressSnapshot>(json);
            if (snapshot != null)
            {
                NormalizeSnapshot(snapshot);
                highestGeneralExamScore = snapshot.highestGeneralExamScore;
                generalExamPassedAt = snapshot.generalExamPassedAt;
                checkedPointIds = snapshot.checkedPointIds;
                exitRouteCompleted = snapshot.exitRouteCompleted;
                exitRouteTargetId = snapshot.exitRouteTargetId;
                exitRouteCompletedAt = snapshot.exitRouteCompletedAt;
                RefreshExitCheckpointCompatibilityFields();
            }
        }

        string certificateJson = PlayerPrefs.GetString(IssuedCertificatePlayerPrefsKey, string.Empty);
        if (!string.IsNullOrWhiteSpace(certificateJson))
        {
            issuedCertificateSnapshot = JsonUtility.FromJson<AdmissionProgressSnapshot>(certificateJson);
            NormalizeSnapshot(issuedCertificateSnapshot);
        }

        issuedCertificateSnapshot = null;
    }

    private AdmissionProgressSnapshot CreateCurrentSnapshot(string certificateIssuedAt)
    {
        return new AdmissionProgressSnapshot
        {
            highestGeneralExamScore = highestGeneralExamScore,
            generalExamPassedAt = generalExamPassedAt,
            checkedPointIds = new List<string>(checkedPointIds),
            exitRouteCompleted = exitRouteCompleted,
            exitRouteTargetId = exitRouteTargetId,
            exitRouteCompletedAt = exitRouteCompletedAt,
            certificateIssuedAt = certificateIssuedAt
        };
    }

    private void IssueCertificateSnapshotIfEligible(bool replaceExisting = true)
    {
        // Certificates are issued only by the backend after synchronized progress is validated.
        issuedCertificateSnapshot = null;
    }

    private static void NormalizeSnapshot(AdmissionProgressSnapshot snapshot)
    {
        if (snapshot == null)
        {
            return;
        }

        snapshot.checkedPointIds = (snapshot.checkedPointIds ?? new List<string>())
            .Select(NormalizePointId)
            .Where(id => RequiredFacilityCheckpoints.Contains(id) || RequiredExitCheckpoints.Contains(id))
            .Distinct()
            .ToList();
    }

    private static bool IsCertificateSnapshotEligible(AdmissionProgressSnapshot snapshot)
    {
        if (snapshot == null || snapshot.highestGeneralExamScore < DefaultPassingScore || snapshot.checkedPointIds == null)
        {
            return false;
        }

        return RequiredFacilityCheckpoints.All(snapshot.checkedPointIds.Contains)
            && RequiredExitCheckpoints.All(snapshot.checkedPointIds.Contains);
    }

    public static string NormalizePointId(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        string value = raw.Trim().ToLowerInvariant().Replace("-", "_").Replace(" ", "_");
        if (value.Contains("first_aid") || value.Contains("firstaid") || value.Contains("急救"))
        {
            return FirstAidCheckpoint;
        }

        if (value.Contains("fire_extinguisher_001") || value.Contains("extinguisher_001") || value.Contains("fire_extinguisher_1") || value.Contains("extinguisher_1") || value.Contains("extinguisher_01") || value.Contains("灭火器_1") || value.Contains("灭火器1"))
        {
            return FireExtinguisherOneCheckpoint;
        }

        if (value.Contains("fire_extinguisher_002") || value.Contains("extinguisher_002") || value.Contains("fire_extinguisher_2") || value.Contains("extinguisher_2") || value.Contains("extinguisher_02") || value.Contains("灭火器_2") || value.Contains("灭火器2"))
        {
            return FireExtinguisherTwoCheckpoint;
        }

        if (value.Contains("safety_exit_1") || value.Contains("exit_1") || value.Contains("exit_a") || value.Contains("出口一") || value.Contains("出口1"))
        {
            return SafetyExitOne;
        }

        if (value.Contains("safety_exit_2") || value.Contains("exit_2") || value.Contains("exit_b") || value.Contains("出口二") || value.Contains("出口2"))
        {
            return SafetyExitTwo;
        }

        if (value == FirstAidCheckpoint || value == FireExtinguisherOneCheckpoint || value == FireExtinguisherTwoCheckpoint || value == SafetyExitOne || value == SafetyExitTwo)
        {
            return value;
        }

        return string.Empty;
    }
}

[Serializable]
public class AdmissionProgressSnapshot
{
    public int highestGeneralExamScore;
    public string generalExamPassedAt;
    public List<string> checkedPointIds = new List<string>();
    public bool exitRouteCompleted;
    public string exitRouteTargetId;
    public string exitRouteCompletedAt;
    public string certificateIssuedAt;
}
