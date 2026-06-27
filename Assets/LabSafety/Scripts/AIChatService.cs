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
        IReadOnlyList<EquipmentData> availableEquipments = null)
    {
        if (equipmentData == null)
        {
            return LocalizationManager.IsChinese ? "请先选择一个已识别设备。" : "Please select a recognized equipment first.";
        }

        List<EquipmentData> mentionedEquipments = ResolveMentionedEquipments(
            equipmentData,
            question,
            availableEquipments
        );

        if (mentionedEquipments.Count > 0)
        {
            return BuildExpandedScopeAnswer(equipmentData, mentionedEquipments, question);
        }

        if (IsAmbiguousOtherEquipmentQuestion(question))
        {
            return LocalizationManager.IsChinese
                ? $"当前只使用 {equipmentData.LocalizedDisplayName} 的资料。你如果想问另一台设备，请直接说出设备名称，例如“砂带机”和“数控雕刻机”。"
                : $"I am only using {equipmentData.LocalizedDisplayName} right now. If you want to include another device, please name it explicitly, for example “belt sander” or “CNC engraving machine.”";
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

    private static bool IsAmbiguousOtherEquipmentQuestion(string question)
    {
        if (string.IsNullOrWhiteSpace(question))
        {
            return false;
        }

        string normalized = question.ToLowerInvariant();
        return normalized.Contains("another") ||
               normalized.Contains("other device") ||
               normalized.Contains("other equipment") ||
               normalized.Contains("另一台") ||
               normalized.Contains("其他设备") ||
               normalized.Contains("别的设备") ||
               normalized.Contains("那个设备");
    }

    private static bool IsRelationshipQuestion(string question)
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

    private static List<EquipmentData> ResolveMentionedEquipments(
        EquipmentData activeEquipment,
        string question,
        IReadOnlyList<EquipmentData> availableEquipments)
    {
        List<EquipmentData> matches = new List<EquipmentData>();
        if (availableEquipments == null || activeEquipment == null)
        {
            return matches;
        }

        if (string.IsNullOrWhiteSpace(question))
        {
            return matches;
        }

        string normalizedQuestion = NormalizeForMatching(question);
        return availableEquipments.Where(equipment =>
            equipment != null &&
            equipment.Id != activeEquipment.Id &&
            !equipment.isDemoPlaceholder &&
            (
                ContainsToken(normalizedQuestion, equipment.Id) ||
                ContainsToken(normalizedQuestion, equipment.DisplayName) ||
                ContainsToken(normalizedQuestion, equipment.nameCN) ||
                ContainsToken(normalizedQuestion, equipment.deviceName)
            ))
            .Take(3)
            .ToList();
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

    private static string BuildExpandedScopeAnswer(EquipmentData activeEquipment, List<EquipmentData> mentionedEquipments, string question)
    {
        if (mentionedEquipments.Count == 1 && IsRelationshipQuestion(question))
        {
            return BuildTwoEquipmentAnswer(activeEquipment, mentionedEquipments[0]);
        }

        return LocalizationManager.IsChinese
            ? BuildChineseMultiEquipmentAnswer(activeEquipment, mentionedEquipments)
            : BuildEnglishMultiEquipmentAnswer(activeEquipment, mentionedEquipments);
    }

    private static string BuildTwoEquipmentAnswer(EquipmentData a, EquipmentData b)
    {
        return LocalizationManager.IsChinese ? BuildChineseTwoEquipmentAnswer(a, b) : BuildEnglishTwoEquipmentAnswer(a, b);
    }

    private static string BuildChineseTwoEquipmentAnswer(EquipmentData a, EquipmentData b)
    {
        return
            $"已同时参考：{a.LocalizedDisplayName}、{b.LocalizedDisplayName}\n\n" +
            $"用途/定位：\n- {a.LocalizedDisplayName}：{a.LocalizedTrainingTip}\n- {b.LocalizedDisplayName}：{b.LocalizedTrainingTip}\n\n" +
            $"主要风险差异：\n- {a.LocalizedDisplayName}：{a.LocalizedRiskDescription}\n- {b.LocalizedDisplayName}：{b.LocalizedRiskDescription}\n\n" +
            $"操作前与安全检查：\n- {a.LocalizedDisplayName}：{a.LocalizedOperationGuide}\n- {b.LocalizedDisplayName}：{b.LocalizedOperationGuide}\n\n" +
            $"应急处置差异：\n- {a.LocalizedDisplayName}：{a.LocalizedEmergencyResponse}\n- {b.LocalizedDisplayName}：{b.LocalizedEmergencyResponse}\n\n" +
            $"待确认内容：{BuildReviewNotice(a, b, true)}\n\n" +
            $"边界：本回答只使用 {a.Id} 和 {b.Id} 两台设备的资料，不扩展到其他设备。";
    }

    private static string BuildEnglishTwoEquipmentAnswer(EquipmentData a, EquipmentData b)
    {
        return
            $"Using records for: {a.LocalizedDisplayName}, {b.LocalizedDisplayName}\n\n" +
            $"Use / training focus:\n- {a.LocalizedDisplayName}: {a.LocalizedTrainingTip}\n- {b.LocalizedDisplayName}: {b.LocalizedTrainingTip}\n\n" +
            $"Main risk difference:\n- {a.LocalizedDisplayName}: {a.LocalizedRiskDescription}\n- {b.LocalizedDisplayName}: {b.LocalizedRiskDescription}\n\n" +
            $"Pre-operation and safety checks:\n- {a.LocalizedDisplayName}: {a.LocalizedOperationGuide}\n- {b.LocalizedDisplayName}: {b.LocalizedOperationGuide}\n\n" +
            $"Emergency response difference:\n- {a.LocalizedDisplayName}: {a.LocalizedEmergencyResponse}\n- {b.LocalizedDisplayName}: {b.LocalizedEmergencyResponse}\n\n" +
            $"Review status: {BuildReviewNotice(a, b, false)}\n\n" +
            $"Boundary: this answer only uses records for {a.Id} and {b.Id}; it does not search the full lab library.";
    }

    private static string BuildChineseMultiEquipmentAnswer(EquipmentData activeEquipment, List<EquipmentData> mentionedEquipments)
    {
        string equipmentList = string.Join("、", mentionedEquipments.Select(equipment => equipment.LocalizedDisplayName));
        string details = string.Join("\n\n", mentionedEquipments.Select(equipment =>
            $"{equipment.LocalizedDisplayName}：\n风险：{equipment.LocalizedRiskDescription}\n操作：{equipment.LocalizedOperationGuide}\n应急：{equipment.LocalizedEmergencyResponse}"));

        return $"已同时参考当前设备 {activeEquipment.LocalizedDisplayName}，以及问题中明确提到的 {equipmentList}。\n\n当前设备：\n风险：{activeEquipment.LocalizedRiskDescription}\n操作：{activeEquipment.LocalizedOperationGuide}\n应急：{activeEquipment.LocalizedEmergencyResponse}\n\n提到的其他设备：\n{details}\n\n边界：本回答只使用当前设备和问题中明确提到的设备资料。{BuildReviewNotice(activeEquipment, mentionedEquipments, true)}";
    }

    private static string BuildEnglishMultiEquipmentAnswer(EquipmentData activeEquipment, List<EquipmentData> mentionedEquipments)
    {
        string equipmentList = string.Join(", ", mentionedEquipments.Select(equipment => equipment.LocalizedDisplayName));
        string details = string.Join("\n\n", mentionedEquipments.Select(equipment =>
            $"{equipment.LocalizedDisplayName}:\nRisk: {equipment.LocalizedRiskDescription}\nOperation: {equipment.LocalizedOperationGuide}\nEmergency: {equipment.LocalizedEmergencyResponse}"));

        return $"Using the active equipment record for {activeEquipment.LocalizedDisplayName}, plus explicitly mentioned equipment: {equipmentList}.\n\nActive equipment:\nRisk: {activeEquipment.LocalizedRiskDescription}\nOperation: {activeEquipment.LocalizedOperationGuide}\nEmergency: {activeEquipment.LocalizedEmergencyResponse}\n\nMentioned equipment:\n{details}\n\nBoundary: this answer only uses the active equipment and equipment explicitly named in the question. {BuildReviewNotice(activeEquipment, mentionedEquipments, false)}";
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

    private static string BuildReviewNotice(EquipmentData activeEquipment, List<EquipmentData> mentionedEquipments, bool chinese)
    {
        bool draft = activeEquipment.IsDraftContent || mentionedEquipments.Any(equipment => equipment.IsDraftContent);
        if (!draft)
        {
            return chinese ? "这些设备资料均标记为已审核。" : "All referenced equipment records are marked as reviewed.";
        }

        return chinese
            ? "至少一个设备条目仍为草稿/待审核内容，正式操作和考核必须以老师或实验室负责人确认为准。"
            : "At least one referenced equipment record is still draft/review pending. Formal operation and assessment must follow teacher or lab owner approval.";
    }
}
