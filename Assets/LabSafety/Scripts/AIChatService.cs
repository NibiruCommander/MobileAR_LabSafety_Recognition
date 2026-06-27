using System.Collections.Generic;
using System.Linq;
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

    public string Ask(
        EquipmentData equipmentData,
        string question,
        IReadOnlyList<EquipmentData> availableEquipments = null,
        string comparisonEquipmentId = null)
    {
        if (equipmentData == null)
        {
            return LocalizationManager.IsChinese ? "请先选择一个已识别设备。" : "Please select a recognized equipment first.";
        }

        bool isComparisonQuestion = IsComparisonQuestion(question);
        EquipmentData comparisonEquipment = ResolveComparisonEquipment(
            equipmentData,
            question,
            availableEquipments,
            comparisonEquipmentId
        );

        if (isComparisonQuestion || comparisonEquipment != null)
        {
            if (comparisonEquipment == null)
            {
                return BuildComparisonSelectionPrompt(equipmentData, availableEquipments);
            }

            return BuildComparisonAnswer(equipmentData, comparisonEquipment);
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

    private static bool IsComparisonQuestion(string question)
    {
        if (string.IsNullOrWhiteSpace(question))
        {
            return false;
        }

        string normalized = question.ToLowerInvariant();
        return normalized.Contains("compare") ||
               normalized.Contains("comparison") ||
               normalized.Contains("different") ||
               normalized.Contains("difference") ||
               normalized.Contains("versus") ||
               normalized.Contains(" vs ") ||
               normalized.Contains("区别") ||
               normalized.Contains("不同") ||
               normalized.Contains("对比") ||
               normalized.Contains("比较") ||
               normalized.Contains("哪个更");
    }

    private static EquipmentData ResolveComparisonEquipment(
        EquipmentData activeEquipment,
        string question,
        IReadOnlyList<EquipmentData> availableEquipments,
        string explicitComparisonEquipmentId)
    {
        if (availableEquipments == null || activeEquipment == null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(explicitComparisonEquipmentId))
        {
            EquipmentData explicitMatch = availableEquipments.FirstOrDefault(equipment =>
                equipment != null &&
                equipment.Id == explicitComparisonEquipmentId &&
                equipment.Id != activeEquipment.Id);

            if (explicitMatch != null)
            {
                return explicitMatch;
            }
        }

        if (string.IsNullOrWhiteSpace(question))
        {
            return null;
        }

        string normalizedQuestion = NormalizeForMatching(question);
        return availableEquipments.FirstOrDefault(equipment =>
            equipment != null &&
            equipment.Id != activeEquipment.Id &&
            (
                ContainsToken(normalizedQuestion, equipment.Id) ||
                ContainsToken(normalizedQuestion, equipment.DisplayName) ||
                ContainsToken(normalizedQuestion, equipment.nameCN) ||
                ContainsToken(normalizedQuestion, equipment.deviceName)
            ));
    }

    private static bool ContainsToken(string normalizedQuestion, string candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        return normalizedQuestion.Contains(NormalizeForMatching(candidate));
    }

    private static string NormalizeForMatching(string text)
    {
        return string.IsNullOrWhiteSpace(text)
            ? string.Empty
            : text.Trim().ToLowerInvariant().Replace("-", "_").Replace(" ", string.Empty);
    }

    private static string BuildComparisonSelectionPrompt(EquipmentData activeEquipment, IReadOnlyList<EquipmentData> availableEquipments)
    {
        List<EquipmentData> candidates = availableEquipments == null
            ? new List<EquipmentData>()
            : availableEquipments
                .Where(equipment => equipment != null && equipment.Id != activeEquipment.Id && !equipment.isDemoPlaceholder)
                .ToList();

        if (candidates.Count == 0)
        {
            return LocalizationManager.IsChinese
                ? $"当前标签只包含 {activeEquipment.LocalizedDisplayName} 的资料。暂时没有可对比设备。"
                : $"The current tag only contains {activeEquipment.LocalizedDisplayName}. No comparison equipment is available yet.";
        }

        string candidateList = string.Join(
            LocalizationManager.IsChinese ? "\n" : "\n",
            candidates.Select(item => LocalizationManager.IsChinese
                ? $"- {item.LocalizedDisplayName}（{item.Id}）"
                : $"- {item.LocalizedDisplayName} ({item.Id})"));

        return LocalizationManager.IsChinese
            ? $"请选择或明确说出要与 {activeEquipment.LocalizedDisplayName} 对比的设备。\n\n可对比设备：\n{candidateList}\n\n安全边界：AI 只会使用当前设备和被指定设备的资料，不会检索全实验室。"
            : $"Please select or name the equipment to compare with {activeEquipment.LocalizedDisplayName}.\n\nAvailable comparison equipment:\n{candidateList}\n\nSafety boundary: the AI only uses the active equipment and the selected comparison equipment, not the full lab library.";
    }

    private static string BuildComparisonAnswer(EquipmentData activeEquipment, EquipmentData comparisonEquipment)
    {
        return LocalizationManager.IsChinese
            ? BuildChineseComparison(activeEquipment, comparisonEquipment)
            : BuildEnglishComparison(activeEquipment, comparisonEquipment);
    }

    private static string BuildChineseComparison(EquipmentData a, EquipmentData b)
    {
        return
            $"受控设备对比：{a.LocalizedDisplayName} vs {b.LocalizedDisplayName}\n\n" +
            $"用途/定位：\n- {a.LocalizedDisplayName}：{a.LocalizedTrainingTip}\n- {b.LocalizedDisplayName}：{b.LocalizedTrainingTip}\n\n" +
            $"主要风险差异：\n- {a.LocalizedDisplayName}：{a.LocalizedRiskDescription}\n- {b.LocalizedDisplayName}：{b.LocalizedRiskDescription}\n\n" +
            $"操作前与安全检查：\n- {a.LocalizedDisplayName}：{a.LocalizedOperationGuide}\n- {b.LocalizedDisplayName}：{b.LocalizedOperationGuide}\n\n" +
            $"应急处置差异：\n- {a.LocalizedDisplayName}：{a.LocalizedEmergencyResponse}\n- {b.LocalizedDisplayName}：{b.LocalizedEmergencyResponse}\n\n" +
            $"待确认内容：{BuildReviewNotice(a, b, true)}\n\n" +
            $"边界：本回答只使用 {a.Id} 和 {b.Id} 两台设备的资料，不扩展到其他设备。";
    }

    private static string BuildEnglishComparison(EquipmentData a, EquipmentData b)
    {
        return
            $"Controlled equipment comparison: {a.LocalizedDisplayName} vs {b.LocalizedDisplayName}\n\n" +
            $"Use / training focus:\n- {a.LocalizedDisplayName}: {a.LocalizedTrainingTip}\n- {b.LocalizedDisplayName}: {b.LocalizedTrainingTip}\n\n" +
            $"Main risk difference:\n- {a.LocalizedDisplayName}: {a.LocalizedRiskDescription}\n- {b.LocalizedDisplayName}: {b.LocalizedRiskDescription}\n\n" +
            $"Pre-operation and safety checks:\n- {a.LocalizedDisplayName}: {a.LocalizedOperationGuide}\n- {b.LocalizedDisplayName}: {b.LocalizedOperationGuide}\n\n" +
            $"Emergency response difference:\n- {a.LocalizedDisplayName}: {a.LocalizedEmergencyResponse}\n- {b.LocalizedDisplayName}: {b.LocalizedEmergencyResponse}\n\n" +
            $"Review status: {BuildReviewNotice(a, b, false)}\n\n" +
            $"Boundary: this answer only uses records for {a.Id} and {b.Id}; it does not search the full lab library.";
    }

    private static string BuildReviewNotice(EquipmentData a, EquipmentData b, bool chinese)
    {
        bool draft = a.IsDraftContent || b.IsDraftContent;
        if (!draft)
        {
            return chinese ? "两台设备资料均标记为已审核。" : "Both equipment records are marked as reviewed.";
        }

        return chinese
            ? "至少一台设备仍为草稿/待审核内容，正式操作和考核必须以老师或实验室负责人确认为准。"
            : "At least one equipment record is still draft/review pending. Formal operation and assessment must follow teacher or lab owner approval.";
    }
}
