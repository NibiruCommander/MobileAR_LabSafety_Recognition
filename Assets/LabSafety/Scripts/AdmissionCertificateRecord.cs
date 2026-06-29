using System;
using System.Collections.Generic;
using System.Text;

[Serializable]
public class AdmissionCertificateRecord
{
    public string certificateId;
    public string laboratoryId;
    public string laboratoryName;
    public string studentDisplayName;
    public string studentIdentifier;
    public string issuedAtLocal;
    public int completedRequiredCount;
    public int totalRequiredCount;
    public float completionPercent;
    public List<string> trackedEquipmentIds = new List<string>();

    public static AdmissionCertificateRecord Create(SafetyContentManager contentManager, TrainingProgressManager progressManager)
    {
        AdmissionCertificateRecord record = new AdmissionCertificateRecord();
        if (contentManager == null || progressManager == null)
        {
            record.certificateId = "SMARTLAB-DEMO-INCOMPLETE";
            record.issuedAtLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            return record;
        }

        record.laboratoryId = contentManager.laboratoryId;
        record.laboratoryName = contentManager.laboratoryName;
        record.studentDisplayName = contentManager.studentDisplayName;
        record.studentIdentifier = contentManager.studentIdentifier;
        record.completedRequiredCount = progressManager.GetOverallCompletedRequiredCount(contentManager.equipments);
        record.totalRequiredCount = progressManager.GetOverallRequiredCount(contentManager.equipments);
        record.completionPercent = progressManager.GetProgressPercent(contentManager.equipments);
        record.issuedAtLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        if (contentManager.equipments != null)
        {
            foreach (EquipmentData equipment in contentManager.equipments)
            {
                if (equipment == null || equipment.isReferenceOnly || equipment.quizQuestions == null || equipment.quizQuestions.Count == 0)
                {
                    continue;
                }

                record.trackedEquipmentIds.Add(equipment.Id);
            }
        }

        record.certificateId = "SMARTLAB-" + ComputeStableHash(record.ToVerificationPayload()).Substring(0, 10).ToUpperInvariant();
        return record;
    }

    public string ToVerificationPayload()
    {
        StringBuilder builder = new StringBuilder();
        builder.Append("certificateId=").Append(certificateId).Append(';');
        builder.Append("lab=").Append(laboratoryId).Append(';');
        builder.Append("student=").Append(studentIdentifier).Append(';');
        builder.Append("completion=").Append(Math.Round(completionPercent, 1)).Append(';');
        builder.Append("issuedAt=").Append(issuedAtLocal).Append(';');
        builder.Append("equipment=").Append(string.Join(",", trackedEquipmentIds));
        return builder.ToString();
    }

    private static string ComputeStableHash(string value)
    {
        unchecked
        {
            const uint fnvOffset = 2166136261;
            const uint fnvPrime = 16777619;
            uint hash = fnvOffset;
            for (int i = 0; i < value.Length; i++)
            {
                hash ^= value[i];
                hash *= fnvPrime;
            }

            return hash.ToString("x8") + Math.Abs(value.Length).ToString("x2");
        }
    }
}
