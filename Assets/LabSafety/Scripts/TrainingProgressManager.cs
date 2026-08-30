using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class TrainingProgressManager : MonoBehaviour
{
    public const string OverviewItem = "Overview";
    public const string RiskItem = "Risk";
    public const string OperationItem = "Operation";
    public const string SafetyRulesItem = "SafetyRules";
    public const string EmergencyItem = "Emergency";
    public const string QuizItem = "Quiz";

    private const string PlayerPrefsKey = "LabSafety.RequiredLearningProgress";
    private const string PlayerPrefsVersionKey = "LabSafety.RequiredLearningProgress.Version";
    private const int CurrentProgressDataVersion = 3;

    public static event Action ProgressChanged;

    public bool persistToPlayerPrefs = true;
    public bool resetProgressOnPlayInEditor;
    public List<EquipmentProgressRecord> progressRecords = new List<EquipmentProgressRecord>();

    private static TrainingProgressManager instance;
#if UNITY_EDITOR
    private static bool editorResetPerformedThisPlay;
#endif

    public static readonly string[] RequiredItems =
    {
        OverviewItem,
        RiskItem,
        OperationItem,
        SafetyRulesItem,
        EmergencyItem,
        QuizItem
    };

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

#if UNITY_EDITOR
        if (resetProgressOnPlayInEditor && !editorResetPerformedThisPlay)
        {
            editorResetPerformedThisPlay = true;
            ResetProgress();
            return;
        }
#endif

        if (persistToPlayerPrefs)
        {
            EnsureProgressDataVersion();
            LoadProgress();
        }
    }

    public static TrainingProgressManager EnsureInstance()
    {
        if (instance != null)
        {
            return instance;
        }

        TrainingProgressManager manager = FindObjectOfType<TrainingProgressManager>();
        if (manager != null)
        {
            instance = manager;
            return instance;
        }

        GameObject managerObject = new GameObject("TrainingProgressManager");
        instance = managerObject.AddComponent<TrainingProgressManager>();
        return instance;
    }

    public void MarkLearningItemCompleted(string equipmentId, string itemId)
    {
        if (!AppSessionManager.CanRecordProgress())
        {
            AppSessionManager.RequireLogin(LocalizationManager.IsChinese
                ? "登录后才能保存设备学习进度。"
                : "Log in to save equipment training progress.");
            return;
        }

        if (string.IsNullOrWhiteSpace(equipmentId) || string.IsNullOrWhiteSpace(itemId))
        {
            return;
        }

        EquipmentProgressRecord record = GetOrCreateRecord(equipmentId);
        if (!record.completedItems.Contains(itemId))
        {
            record.completedItems.Add(itemId);
            SaveProgress();
            ProgressChanged?.Invoke();
        }
    }

    public void MarkQuizPassed(string equipmentId)
    {
        MarkLearningItemCompleted(equipmentId, QuizItem);
    }

    public bool IsLearningItemCompleted(string equipmentId, string itemId)
    {
        EquipmentProgressRecord record = progressRecords.FirstOrDefault(item => item.equipmentId == equipmentId);
        return record != null && record.completedItems.Contains(itemId);
    }

    public float GetEquipmentProgress(string equipmentId)
    {
        if (string.IsNullOrWhiteSpace(equipmentId))
        {
            return 0f;
        }

        EquipmentProgressRecord record = progressRecords.FirstOrDefault(item => item.equipmentId == equipmentId);
        if (record == null)
        {
            return 0f;
        }

        int completedRequiredCount = GetCompletedRequiredCount(equipmentId);
        int requiredCount = GetRequiredLearningItems(null).Count;
        return requiredCount <= 0 ? 0f : completedRequiredCount / (float)requiredCount;
    }

    public int GetCompletedRequiredCount(string equipmentId)
    {
        EquipmentProgressRecord record = progressRecords.FirstOrDefault(item => item.equipmentId == equipmentId);
        if (record == null)
        {
            return 0;
        }

        return RequiredItems.Count(record.completedItems.Contains);
    }

    public IReadOnlyList<string> GetRequiredLearningItems(EquipmentData equipment)
    {
        return RequiredItems;
    }

    public bool IsProgressRequiredItem(string itemId)
    {
        return RequiredItems.Contains(itemId);
    }

    public int GetCompletedRequiredItemCount(EquipmentData equipment)
    {
        return equipment == null ? 0 : GetCompletedRequiredCount(equipment.Id);
    }

    public float GetEquipmentProgressPercent(EquipmentData equipment)
    {
        if (equipment == null)
        {
            return 0f;
        }

        int requiredCount = GetRequiredLearningItems(equipment).Count;
        if (requiredCount <= 0)
        {
            return 0f;
        }

        return Mathf.Clamp01(GetCompletedRequiredItemCount(equipment) / (float)requiredCount) * 100f;
    }

    public void MarkEquipmentCompleted(string equipmentId)
    {
        foreach (string itemId in RequiredItems)
        {
            MarkLearningItemCompleted(equipmentId, itemId);
        }
    }

    public bool IsEquipmentCompleted(string equipmentId)
    {
        return GetCompletedRequiredCount(equipmentId) >= RequiredItems.Length;
    }

    public float GetCompletionPercent(List<EquipmentData> equipments)
    {
        List<EquipmentData> trackedEquipments = GetTrackedEquipments(equipments);
        if (trackedEquipments.Count == 0)
        {
            return 0f;
        }

        float totalProgress = trackedEquipments.Sum(equipment => GetEquipmentProgressPercent(equipment) / 100f);
        return totalProgress / trackedEquipments.Count;
    }

    public float GetProgressPercent(List<EquipmentData> equipments)
    {
        return Mathf.Clamp01(GetCompletionPercent(equipments)) * 100f;
    }

    public int GetOverallCompletedRequiredCount(List<EquipmentData> equipments)
    {
        return GetTrackedEquipments(equipments).Sum(GetCompletedRequiredItemCount);
    }

    public int GetOverallRequiredCount(List<EquipmentData> equipments)
    {
        return GetTrackedEquipments(equipments).Sum(equipment => GetRequiredLearningItems(equipment).Count);
    }

    [ContextMenu("Reset Training Progress")]
    public void ResetProgress()
    {
        progressRecords.Clear();
        PlayerPrefs.DeleteKey(PlayerPrefsKey);
        PlayerPrefs.Save();
        ProgressChanged?.Invoke();
        if (AppSessionManager.CanRecordProgress())
        {
            AppSessionManager.EnsureInstance().NotifyProgressChanged();
        }
    }

    public void ReplaceProgressRecords(List<EquipmentProgressRecord> records, bool persist = true)
    {
        progressRecords = records ?? new List<EquipmentProgressRecord>();
        ProgressChanged?.Invoke();
        if (persist && AppSessionManager.CanRecordProgress())
        {
            AppSessionManager.EnsureInstance().NotifyProgressChanged();
        }
    }

    private EquipmentProgressRecord GetOrCreateRecord(string equipmentId)
    {
        EquipmentProgressRecord record = progressRecords.FirstOrDefault(item => item.equipmentId == equipmentId);
        if (record != null)
        {
            return record;
        }

        record = new EquipmentProgressRecord
        {
            equipmentId = equipmentId,
            completedItems = new List<string>()
        };
        progressRecords.Add(record);
        return record;
    }

    private static List<EquipmentData> GetTrackedEquipments(List<EquipmentData> equipments)
    {
        if (equipments == null)
        {
            return new List<EquipmentData>();
        }

        return equipments
            .Where(equipment => equipment != null &&
                                !equipment.isReferenceOnly &&
                                equipment.quizQuestions != null &&
                                equipment.quizQuestions.Count > 0)
            .ToList();
    }

    private void SaveProgress()
    {
        if (AppSessionManager.CanRecordProgress())
        {
            AppSessionManager.EnsureInstance().NotifyProgressChanged();
            return;
        }

        if (!persistToPlayerPrefs)
        {
            return;
        }

        List<string> serializedRecords = new List<string>();
        foreach (EquipmentProgressRecord record in progressRecords)
        {
            serializedRecords.Add(record.equipmentId + ":" + string.Join(",", record.completedItems));
        }

        PlayerPrefs.SetString(PlayerPrefsKey, string.Join("|", serializedRecords));
        PlayerPrefs.Save();
    }

    private void LoadProgress()
    {
        progressRecords.Clear();

        string savedValue = PlayerPrefs.GetString(PlayerPrefsKey, string.Empty);
        if (string.IsNullOrWhiteSpace(savedValue))
        {
            return;
        }

        string[] serializedRecords = savedValue.Split('|');
        foreach (string serializedRecord in serializedRecords)
        {
            string[] parts = serializedRecord.Split(':');
            if (parts.Length == 0 || string.IsNullOrWhiteSpace(parts[0]))
            {
                continue;
            }

            EquipmentProgressRecord record = new EquipmentProgressRecord
            {
                equipmentId = parts[0],
                completedItems = new List<string>()
            };

            if (parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]))
            {
                record.completedItems.AddRange(parts[1].Split(',').Where(item => !string.IsNullOrWhiteSpace(item)));
            }

            progressRecords.Add(record);
        }
    }

    private void EnsureProgressDataVersion()
    {
        if (PlayerPrefs.GetInt(PlayerPrefsVersionKey, 0) >= CurrentProgressDataVersion)
        {
            return;
        }

        progressRecords.Clear();
        PlayerPrefs.DeleteKey(PlayerPrefsKey);
        PlayerPrefs.SetInt(PlayerPrefsVersionKey, CurrentProgressDataVersion);
        PlayerPrefs.Save();
    }
}

[Serializable]
public class EquipmentProgressRecord
{
    public string equipmentId;
    public List<string> completedItems = new List<string>();
}
