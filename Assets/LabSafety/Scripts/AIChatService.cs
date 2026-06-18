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

        if (normalizedQuestion.Contains("risk"))
        {
            return $"Main risk for {equipmentData.DisplayName}: {equipmentData.RiskDescription}";
        }

        if (normalizedQuestion.Contains("emergency"))
        {
            return $"Emergency response: {equipmentData.EmergencyResponse}";
        }

        if (normalizedQuestion.Contains("safe") || normalizedQuestion.Contains("use") || normalizedQuestion.Contains("operation"))
        {
            return $"Safe use guidance: {equipmentData.OperationGuide}";
        }

        return $"Mock AI tutor answer for {equipmentData.DisplayName}: review the risk, follow the operation guide, and complete the quiz before training is marked complete.";
    }
}
