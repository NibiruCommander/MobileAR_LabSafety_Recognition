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
    public int generalExamScore;
    public bool generalExamPassed;
    public bool firstAidChecked;
    public bool extinguisher1Checked;
    public bool extinguisher2Checked;
    public bool safetyExit1Checked;
    public bool safetyExit2Checked;
    public bool exitRouteCompleted;
    public bool admissionCertificateEligible;
    public string exitRouteTargetId;
    public List<string> trackedEquipmentIds = new List<string>();

    public static AdmissionCertificateRecord Create(SafetyContentManager contentManager, TrainingProgressManager progressManager)
    {
        return Create(contentManager, progressManager, AdmissionProgressManager.EnsureInstance());
    }

    public static AdmissionCertificateRecord Create(SafetyContentManager contentManager, TrainingProgressManager progressManager, AdmissionProgressManager admissionProgressManager)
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
        AdmissionProgressSnapshot certificateSnapshot = admissionProgressManager?.GetIssuedCertificateSnapshot();
        if (certificateSnapshot != null)
        {
            List<string> checkedPoints = certificateSnapshot.checkedPointIds ?? new List<string>();
            record.generalExamScore = certificateSnapshot.highestGeneralExamScore;
            record.generalExamPassed = record.generalExamScore >= AdmissionProgressManager.DefaultPassingScore;
            record.firstAidChecked = checkedPoints.Contains(AdmissionProgressManager.FirstAidCheckpoint);
            record.extinguisher1Checked = checkedPoints.Contains(AdmissionProgressManager.FireExtinguisherOneCheckpoint);
            record.extinguisher2Checked = checkedPoints.Contains(AdmissionProgressManager.FireExtinguisherTwoCheckpoint);
            record.safetyExit1Checked = checkedPoints.Contains(AdmissionProgressManager.SafetyExitOne);
            record.safetyExit2Checked = checkedPoints.Contains(AdmissionProgressManager.SafetyExitTwo);
            record.exitRouteCompleted = record.safetyExit1Checked && record.safetyExit2Checked;
            record.exitRouteTargetId = certificateSnapshot.exitRouteTargetId;
            record.admissionCertificateEligible = record.generalExamPassed
                && record.firstAidChecked
                && record.extinguisher1Checked
                && record.extinguisher2Checked
                && record.exitRouteCompleted;
            record.issuedAtLocal = !string.IsNullOrWhiteSpace(certificateSnapshot.certificateIssuedAt)
                ? certificateSnapshot.certificateIssuedAt
                : certificateSnapshot.exitRouteCompletedAt;
        }
        else if (admissionProgressManager != null)
        {
            record.generalExamScore = admissionProgressManager.highestGeneralExamScore;
            record.generalExamPassed = admissionProgressManager.GeneralExamPassed;
            record.firstAidChecked = admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.FirstAidCheckpoint);
            record.extinguisher1Checked = admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.FireExtinguisherOneCheckpoint);
            record.extinguisher2Checked = admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.FireExtinguisherTwoCheckpoint);
            record.safetyExit1Checked = admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.SafetyExitOne);
            record.safetyExit2Checked = admissionProgressManager.IsCheckpointCompleted(AdmissionProgressManager.SafetyExitTwo);
            record.exitRouteCompleted = admissionProgressManager.ExitCheckpointsComplete;
            record.exitRouteTargetId = admissionProgressManager.exitRouteTargetId;
            record.admissionCertificateEligible = admissionProgressManager.CertificateEligible;
        }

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
        builder.Append("SMARTLAB-CERTIFICATE;version=1;");
        builder.Append("certificateId=").Append(certificateId).Append(';');
        builder.Append("lab=").Append(laboratoryId).Append(';');
        builder.Append("student=").Append(studentIdentifier).Append(';');
        builder.Append("generalExamScore=").Append(generalExamScore).Append(';');
        builder.Append("generalExamPassed=").Append(generalExamPassed).Append(';');
        builder.Append("firstAidChecked=").Append(firstAidChecked).Append(';');
        builder.Append("extinguisher1Checked=").Append(extinguisher1Checked).Append(';');
        builder.Append("extinguisher2Checked=").Append(extinguisher2Checked).Append(';');
        builder.Append("safetyExit1Checked=").Append(safetyExit1Checked).Append(';');
        builder.Append("safetyExit2Checked=").Append(safetyExit2Checked).Append(';');
        builder.Append("exitCheckpointsCompleted=").Append(exitRouteCompleted).Append(';');
        builder.Append("eligible=").Append(admissionCertificateEligible).Append(';');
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
