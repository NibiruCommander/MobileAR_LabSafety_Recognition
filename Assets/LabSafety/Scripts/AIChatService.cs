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
            return LocalizationManager.IsChinese ? "请先选择一个已识别设备。" : "Please select a recognized equipment first.";
        }

        if (LocalizationManager.IsChinese)
        {
            return AskChinese(equipmentData, question);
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

    private string AskChinese(EquipmentData equipmentData, string question)
    {
        string normalizedQuestion = string.IsNullOrWhiteSpace(question) ? string.Empty : question.ToLowerInvariant();
        string scope = equipmentData.isDemoPlaceholder
            ? "该内容为演示占位信息，正式部署前必须替换为审核后的实验室资料。"
            : "本回答仅依据当前设备的本地审核资料生成。";

        if (normalizedQuestion.Contains("风险") || normalizedQuestion.Contains("危险") || normalizedQuestion.Contains("risk"))
        {
            return $"模拟 AI 导师 - {equipmentData.LocalizedDisplayName}\n主要风险：{equipmentData.LocalizedRiskDescription}\n\n范围：{scope}";
        }

        if (normalizedQuestion.Contains("应急") || normalizedQuestion.Contains("事故") || normalizedQuestion.Contains("emergency"))
        {
            return $"模拟 AI 导师 - {equipmentData.LocalizedDisplayName}\n应急处置：{equipmentData.LocalizedEmergencyResponse}\n\n范围：{scope}";
        }

        return $"模拟 AI 导师 - {equipmentData.LocalizedDisplayName}\n风险等级：{equipmentData.LocalizedRiskLevel}\n风险：{equipmentData.LocalizedRiskDescription}\n操作：{equipmentData.LocalizedOperationGuide}\n注意事项：{equipmentData.LocalizedPrecautions}\n应急：{equipmentData.LocalizedEmergencyResponse}\n\n范围：{scope}";
    }
}
