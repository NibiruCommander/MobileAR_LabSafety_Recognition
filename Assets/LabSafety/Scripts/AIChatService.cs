using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class AIChatService : MonoBehaviour
{
    private const string EndpointPlayerPrefsKey = "LabSafety.AITutor.Endpoint";
    private const string DefaultLabId = "lab_001_main_lab";

    [Tooltip("Leave empty to use the local mock tutor. Set this to the backend endpoint when the agent service is ready.")]
    public string backendEndpoint = string.Empty;
    public int requestTimeoutSeconds = 30;
    public bool forceLocalMock;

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

    private void Awake()
    {
        if (string.IsNullOrWhiteSpace(backendEndpoint))
        {
            backendEndpoint = PlayerPrefs.GetString(EndpointPlayerPrefsKey, string.Empty);
        }
    }

    public void SetBackendEndpoint(string endpoint)
    {
        backendEndpoint = string.IsNullOrWhiteSpace(endpoint) ? string.Empty : endpoint.Trim();
        PlayerPrefs.SetString(EndpointPlayerPrefsKey, backendEndpoint);
        PlayerPrefs.Save();
    }

    public IEnumerator AskAsync(
        EquipmentData equipmentData,
        string question,
        IReadOnlyList<EquipmentData> availableEquipments,
        Action<AiTutorResponse> onComplete)
    {
        if (equipmentData == null)
        {
            onComplete?.Invoke(AiTutorResponse.FromError(LocalizationManager.IsChinese ? "请先选择一个已识别设备。" : "Please select a recognized equipment first."));
            yield break;
        }

        if (string.IsNullOrWhiteSpace(question))
        {
            onComplete?.Invoke(AiTutorResponse.FromError(LocalizationManager.IsChinese ? "请先输入问题。" : "Please enter a question first."));
            yield break;
        }

        if (forceLocalMock || string.IsNullOrWhiteSpace(backendEndpoint))
        {
            onComplete?.Invoke(new AiTutorResponse
            {
                answer = Ask(equipmentData, question, availableEquipments),
                usedEquipmentIds = new[] { equipmentData.Id },
                needsClarification = false,
                safetyEscalation = false
            });
            yield break;
        }

        AiTutorRequest request = BuildRequest(equipmentData, question, availableEquipments);
        string payload = JsonUtility.ToJson(request);
        byte[] body = Encoding.UTF8.GetBytes(payload);

        using (UnityWebRequest webRequest = new UnityWebRequest(backendEndpoint, UnityWebRequest.kHttpVerbPOST))
        {
            webRequest.uploadHandler = new UploadHandlerRaw(body);
            webRequest.downloadHandler = new DownloadHandlerBuffer();
            webRequest.timeout = requestTimeoutSeconds;
            webRequest.SetRequestHeader("Content-Type", "application/json");
            webRequest.SetRequestHeader("Accept", "application/json");

            yield return webRequest.SendWebRequest();

            if (webRequest.result != UnityWebRequest.Result.Success)
            {
                string message = LocalizationManager.IsChinese
                    ? $"AI 服务暂时不可用：{webRequest.error}"
                    : $"AI service is unavailable: {webRequest.error}";
                onComplete?.Invoke(AiTutorResponse.FromError(message));
                yield break;
            }

            AiTutorResponse response;
            try
            {
                response = JsonUtility.FromJson<AiTutorResponse>(webRequest.downloadHandler.text);
            }
            catch (Exception exception)
            {
                string message = LocalizationManager.IsChinese
                    ? $"AI 返回格式无法解析：{exception.Message}"
                    : $"AI response could not be parsed: {exception.Message}";
                onComplete?.Invoke(AiTutorResponse.FromError(message));
                yield break;
            }

            if (response == null || string.IsNullOrWhiteSpace(response.answer))
            {
                string message = LocalizationManager.IsChinese
                    ? "AI 服务没有返回可显示的回答。"
                    : "AI service returned no displayable answer.";
                onComplete?.Invoke(AiTutorResponse.FromError(message));
                yield break;
            }

            onComplete?.Invoke(response);
        }
    }

    private AiTutorRequest BuildRequest(
        EquipmentData equipmentData,
        string question,
        IReadOnlyList<EquipmentData> availableEquipments)
    {
        List<EquipmentData> mentionedEquipments = ResolveMentionedEquipments(equipmentData, question, availableEquipments);
        string[] availableIds = availableEquipments == null
            ? Array.Empty<string>()
            : availableEquipments
                .Where(equipment => equipment != null && !string.IsNullOrWhiteSpace(equipment.Id))
                .Select(equipment => equipment.Id)
                .ToArray();

        return new AiTutorRequest
        {
            labId = DefaultLabId,
            activeEquipmentId = equipmentData.Id,
            activeEquipmentName = equipmentData.LocalizedDisplayName,
            question = question,
            language = LocalizationManager.IsChinese ? "zh-CN" : "en-US",
            mentionedEquipmentIds = mentionedEquipments.Select(equipment => equipment.Id).ToArray(),
            availableEquipmentIds = availableIds,
            clientContext = new AiTutorClientContext
            {
                scene = "ARTraining",
                source = "equipment_detail_panel"
            }
        };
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
            ? "This answer uses the currently selected equipment record."
            : equipmentData.aiContextNote;

        if (normalizedQuestion.Contains("risk") || normalizedQuestion.Contains("danger") || normalizedQuestion.Contains("hazard"))
        {
            return $"AI Safety Tutor - {equipmentData.DisplayName}\nMain risk: {equipmentData.RiskDescription}\n\nScope: {scopeNote}";
        }

        if (normalizedQuestion.Contains("emergency") || normalizedQuestion.Contains("spill") || normalizedQuestion.Contains("accident"))
        {
            return $"AI Safety Tutor - {equipmentData.DisplayName}\nEmergency response: {equipmentData.EmergencyResponse}\n\nScope: {scopeNote}";
        }

        if (normalizedQuestion.Contains("safe") || normalizedQuestion.Contains("use") || normalizedQuestion.Contains("operation") || normalizedQuestion.Contains("operate"))
        {
            return $"AI Safety Tutor - {equipmentData.DisplayName}\nSafe use guidance: {equipmentData.OperationGuide}\n\nPrecautions: {equipmentData.precautions}\n\nScope: {scopeNote}";
        }

        int quizCount = equipmentData.quizQuestions == null ? 0 : equipmentData.quizQuestions.Count;
        return
            $"AI Safety Tutor - {equipmentData.DisplayName}\n" +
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
        string scope = "本回答仅依据当前选择设备的资料生成。";

        if (normalizedQuestion.Contains("风险") || normalizedQuestion.Contains("危险") || normalizedQuestion.Contains("risk"))
        {
            return $"AI 安全问答 - {equipmentData.LocalizedDisplayName}\n主要风险：{equipmentData.LocalizedRiskDescription}\n\n范围：{scope}";
        }

        if (normalizedQuestion.Contains("应急") || normalizedQuestion.Contains("事故") || normalizedQuestion.Contains("emergency"))
        {
            return $"AI 安全问答 - {equipmentData.LocalizedDisplayName}\n应急处置：{equipmentData.LocalizedEmergencyResponse}\n\n范围：{scope}";
        }

        return $"AI 安全问答 - {equipmentData.LocalizedDisplayName}\n风险等级：{equipmentData.LocalizedRiskLevel}\n风险：{equipmentData.LocalizedRiskDescription}\n操作：{equipmentData.LocalizedOperationGuide}\n注意事项：{equipmentData.LocalizedPrecautions}\n应急：{equipmentData.LocalizedEmergencyResponse}\n\n范围：{scope}";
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
            $"Boundary: this answer only uses records for {a.Id} and {b.Id}; it does not search the full lab library.";
    }

    private static string BuildChineseMultiEquipmentAnswer(EquipmentData activeEquipment, List<EquipmentData> mentionedEquipments)
    {
        string equipmentList = string.Join("、", mentionedEquipments.Select(equipment => equipment.LocalizedDisplayName));
        string details = string.Join("\n\n", mentionedEquipments.Select(equipment =>
            $"{equipment.LocalizedDisplayName}：\n风险：{equipment.LocalizedRiskDescription}\n操作：{equipment.LocalizedOperationGuide}\n应急：{equipment.LocalizedEmergencyResponse}"));

        return $"已同时参考当前设备 {activeEquipment.LocalizedDisplayName}，以及问题中明确提到的 {equipmentList}。\n\n当前设备：\n风险：{activeEquipment.LocalizedRiskDescription}\n操作：{activeEquipment.LocalizedOperationGuide}\n应急：{activeEquipment.LocalizedEmergencyResponse}\n\n提到的其他设备：\n{details}\n\n边界：本回答只使用当前设备和问题中明确提到的设备资料。";
    }

    private static string BuildEnglishMultiEquipmentAnswer(EquipmentData activeEquipment, List<EquipmentData> mentionedEquipments)
    {
        string equipmentList = string.Join(", ", mentionedEquipments.Select(equipment => equipment.LocalizedDisplayName));
        string details = string.Join("\n\n", mentionedEquipments.Select(equipment =>
            $"{equipment.LocalizedDisplayName}:\nRisk: {equipment.LocalizedRiskDescription}\nOperation: {equipment.LocalizedOperationGuide}\nEmergency: {equipment.LocalizedEmergencyResponse}"));

        return $"Using the active equipment record for {activeEquipment.LocalizedDisplayName}, plus explicitly mentioned equipment: {equipmentList}.\n\nActive equipment:\nRisk: {activeEquipment.LocalizedRiskDescription}\nOperation: {activeEquipment.LocalizedOperationGuide}\nEmergency: {activeEquipment.LocalizedEmergencyResponse}\n\nMentioned equipment:\n{details}\n\nBoundary: this answer only uses the active equipment and equipment explicitly named in the question.";
    }
}

[Serializable]
public class AiTutorRequest
{
    public string labId;
    public string activeEquipmentId;
    public string activeEquipmentName;
    public string activeEquipmentRisk;
    public string activeEquipmentOperation;
    public string activeEquipmentPrecautions;
    public string activeEquipmentEmergency;
    public string question;
    public string language;
    public string[] mentionedEquipmentIds;
    public string[] availableEquipmentIds;
    public AiTutorRetrievedChunk[] retrievedChunks;
    public AiTutorClientContext clientContext;
}

[Serializable]
public class AiTutorRetrievedChunk
{
    public string chunkId;
    public string equipmentId;
    public string equipmentName;
    public string section;
    public string text;
    public string status;
    public string[] sourceDocuments;
}

[Serializable]
public class AiTutorClientContext
{
    public string scene;
    public string source;
}

[Serializable]
public class AiTutorResponse
{
    public string answer;
    public string[] usedEquipmentIds;
    public AiTutorCitation[] citations;
    public bool needsClarification;
    public bool safetyEscalation;
    public bool blockedBySafety;
    public string safetyCategory;
    public string moderationAction;
    public string error;

    public static AiTutorResponse FromError(string message)
    {
        return new AiTutorResponse
        {
            answer = message,
            error = message,
            usedEquipmentIds = Array.Empty<string>(),
            citations = Array.Empty<AiTutorCitation>(),
            needsClarification = false,
            safetyEscalation = false,
            blockedBySafety = false,
            safetyCategory = string.Empty,
            moderationAction = string.Empty
        };
    }
}

[Serializable]
public class AiTutorCitation
{
    public string sourceType;
    public string equipmentId;
    public string sourceDocument;
    public int page;
    public string section;
}
