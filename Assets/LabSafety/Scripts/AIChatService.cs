using UnityEngine;

public class AIChatService : MonoBehaviour
{
    public static AIChatService EnsureInstance()
    {
        AIChatService service = FindObjectOfType<AIChatService>();
        if (service != null)
        {
            return service;
        }

        GameObject serviceObject = new GameObject("AIChatService");
        return serviceObject.AddComponent<AIChatService>();
    }

    public string Ask(EquipmentData equipmentData, string question)
    {
        if (equipmentData == null)
        {
            return "Please select a recognized equipment first.";
        }

        string normalizedQuestion = string.IsNullOrWhiteSpace(question)
            ? string.Empty
            : question.ToLowerInvariant();

        string scopeNote = string.IsNullOrWhiteSpace(equipmentData.aiContextNote)
            ? "This is a mock tutor answer based only on the reviewed local equipment data."
            : equipmentData.aiContextNote;

        if (equipmentData.isDemoPlaceholder)
        {
            scopeNote += " This entry is marked as a demo placeholder and must be replaced before formal deployment.";
        }

        if (normalizedQuestion.Contains("risk") || normalizedQuestion.Contains("danger") || normalizedQuestion.Contains("hazard"))
        {
            return $"Mock AI tutor - {equipmentData.DisplayName}\nMain risk: {equipmentData.RiskDescription}\n\nScope: {scopeNote}";
        }

        if (normalizedQuestion.Contains("emergency") || normalizedQuestion.Contains("spill") || normalizedQuestion.Contains("accident"))
        {
            return $"Mock AI tutor - {equipmentData.DisplayName}\nEmergency response: {equipmentData.EmergencyResponse}\n\nScope: {scopeNote}";
        }

        if (normalizedQuestion.Contains("safe") || normalizedQuestion.Contains("use") || normalizedQuestion.Contains("operation") || normalizedQuestion.Contains("operate"))
        {
            return $"Mock AI tutor - {equipmentData.DisplayName}\nSafe use guidance: {equipmentData.OperationGuide}\n\nPrecautions: {equipmentData.precautions}\n\nScope: {scopeNote}";
        }

        int quizCount = equipmentData.quizQuestions == null ? 0 : equipmentData.quizQuestions.Count;
        return
            $"Mock AI tutor - {equipmentData.DisplayName}\n" +
            $"Risk level: {equipmentData.riskLevel}\n" +
            $"Risk: {equipmentData.RiskDescription}\n" +
            $"Operation: {equipmentData.OperationGuide}\n" +
            $"Emergency: {equipmentData.EmergencyResponse}\n" +
            $"Quiz items available: {quizCount}\n\n" +
            $"Scope: {scopeNote}";
    }
}
