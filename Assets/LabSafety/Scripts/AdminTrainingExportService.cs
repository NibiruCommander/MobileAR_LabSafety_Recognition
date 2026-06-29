using System.IO;
using System.Text;
using UnityEngine;

public class AdminTrainingExportService : MonoBehaviour
{
    public SafetyContentManager contentManager;
    public TrainingProgressManager progressManager;
    public string lastExportPath;

    [ContextMenu("Export Training Progress CSV")]
    public void ExportTrainingProgressCsv()
    {
        contentManager = contentManager != null ? contentManager : FindObjectOfType<SafetyContentManager>();
        progressManager = progressManager != null ? progressManager : TrainingProgressManager.EnsureInstance();
        string csv = BuildTrainingProgressCsv(contentManager, progressManager);
        string directory = Path.Combine(Application.persistentDataPath, "SmartLabExports");
        Directory.CreateDirectory(directory);
        lastExportPath = Path.Combine(directory, "smartlab_training_progress.csv");
        File.WriteAllText(lastExportPath, csv, Encoding.UTF8);
        Debug.Log("Smart Lab training progress exported to: " + lastExportPath);
    }

    public static string BuildTrainingProgressCsv(SafetyContentManager content, TrainingProgressManager progress)
    {
        StringBuilder builder = new StringBuilder();
        builder.AppendLine("laboratoryId,laboratoryName,studentDisplayName,studentIdentifier,equipmentId,equipmentNameCN,equipmentNameEN,isReferenceOnly,targetReady,contentReviewStatus,overview,risk,operation,safetyRules,emergency,quiz,completedRequired,totalRequired,progressPercent,certificateEligible");

        if (content == null || progress == null || content.equipments == null)
        {
            return builder.ToString();
        }

        float overallPercent = progress.GetProgressPercent(content.equipments);
        bool certificateEligible = overallPercent >= 100f;
        foreach (EquipmentData equipment in content.equipments)
        {
            if (equipment == null)
            {
                continue;
            }

            int completed = progress.GetCompletedRequiredItemCount(equipment);
            int total = equipment.isReferenceOnly || equipment.quizQuestions == null || equipment.quizQuestions.Count == 0
                ? 0
                : progress.GetRequiredLearningItems(equipment).Count;

            builder.Append(Escape(content.laboratoryId)).Append(',');
            builder.Append(Escape(content.laboratoryName)).Append(',');
            builder.Append(Escape(content.studentDisplayName)).Append(',');
            builder.Append(Escape(content.studentIdentifier)).Append(',');
            builder.Append(Escape(equipment.Id)).Append(',');
            builder.Append(Escape(equipment.nameCN)).Append(',');
            builder.Append(Escape(equipment.DisplayName)).Append(',');
            builder.Append(equipment.isReferenceOnly ? "true" : "false").Append(',');
            builder.Append(equipment.HasRecognitionTargets ? "true" : "false").Append(',');
            builder.Append(Escape(equipment.contentReviewStatus)).Append(',');
            builder.Append(progress.IsLearningItemCompleted(equipment.Id, TrainingProgressManager.OverviewItem) ? "true" : "false").Append(',');
            builder.Append(progress.IsLearningItemCompleted(equipment.Id, TrainingProgressManager.RiskItem) ? "true" : "false").Append(',');
            builder.Append(progress.IsLearningItemCompleted(equipment.Id, TrainingProgressManager.OperationItem) ? "true" : "false").Append(',');
            builder.Append(progress.IsLearningItemCompleted(equipment.Id, TrainingProgressManager.SafetyRulesItem) ? "true" : "false").Append(',');
            builder.Append(progress.IsLearningItemCompleted(equipment.Id, TrainingProgressManager.EmergencyItem) ? "true" : "false").Append(',');
            builder.Append(progress.IsLearningItemCompleted(equipment.Id, TrainingProgressManager.QuizItem) ? "true" : "false").Append(',');
            builder.Append(completed).Append(',');
            builder.Append(total).Append(',');
            builder.Append(Mathf.RoundToInt(progress.GetEquipmentProgressPercent(equipment))).Append(',');
            builder.Append(certificateEligible ? "true" : "false").AppendLine();
        }

        return builder.ToString();
    }

    private static string Escape(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
