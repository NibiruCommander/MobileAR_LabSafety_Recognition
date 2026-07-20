using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public interface IExternalAITutorProvider
{
    IEnumerator AskAsync(AiTutorRequest request, Action<AiTutorResponse> onComplete);
}

public class AITutorIntegrationAdapter : MonoBehaviour
{
    public AIChatService fallbackService;
    public MonoBehaviour externalProviderBehaviour;
    public CloudOllamaTutorClient cloudOllamaClient;
    public OllamaChatClient ollamaClient;

    private IExternalAITutorProvider externalProvider;

    public static AITutorIntegrationAdapter EnsureInstance()
    {
        AITutorIntegrationAdapter adapter = FindObjectOfType<AITutorIntegrationAdapter>();
        if (adapter != null)
        {
            return adapter;
        }

        GameObject root = new GameObject("AITutorIntegrationAdapter");
        return root.AddComponent<AITutorIntegrationAdapter>();
    }

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        cloudOllamaClient = cloudOllamaClient != null ? cloudOllamaClient : CloudOllamaTutorClient.EnsureInstance();
        ollamaClient = ollamaClient != null ? ollamaClient : OllamaChatClient.EnsureInstance();
        ResolveExternalProvider();
        fallbackService = fallbackService != null ? fallbackService : AIChatService.EnsureInstance();
    }

    public IEnumerator AskAsync(
        EquipmentData activeEquipment,
        string question,
        IReadOnlyList<EquipmentData> availableEquipments,
        string scene,
        Action<AiTutorResponse> onComplete)
    {
        if (string.IsNullOrWhiteSpace(question))
        {
            onComplete?.Invoke(AiTutorResponse.FromError(LocalizationManager.IsChinese ? "请先输入问题。" : "Please enter a question first."));
            yield break;
        }

        ResolveExternalProvider();
        if (externalProvider != null)
        {
            AiTutorRequest request = BuildRequest(activeEquipment, question, availableEquipments, scene);
            LocalRagRetriever.EnrichRequest(request, availableEquipments);
            AiTutorResponse externalResponse = null;
            yield return externalProvider.AskAsync(request, value => externalResponse = value);
            if (externalResponse != null && string.IsNullOrWhiteSpace(externalResponse.error))
            {
                onComplete?.Invoke(externalResponse);
                yield break;
            }

            Debug.LogWarning("AI tutor online provider unavailable; using embedded safety content. "
                + (externalResponse != null ? externalResponse.error : "No response"));
        }

        fallbackService = fallbackService != null ? fallbackService : AIChatService.EnsureInstance();
        if (activeEquipment != null)
        {
            yield return fallbackService.AskAsync(activeEquipment, question, availableEquipments, onComplete);
            yield break;
        }

        onComplete?.Invoke(BuildGeneralOfflineResponse(question));
    }

    private static AiTutorResponse BuildGeneralOfflineResponse(string question)
    {
        string normalized = string.IsNullOrWhiteSpace(question) ? string.Empty : question.ToLowerInvariant();
        string answer;
        if (normalized.Contains("火") || normalized.Contains("fire") || normalized.Contains("灭火"))
        {
            answer = LocalizationManager.IsChinese
                ? "发生火情时应立即停止操作、发出警报并按现场疏散标志撤离。只有受过训练且退路明确时才可尝试使用合适的灭火器；火势扩大时不要停留，立即联系现场负责人和紧急服务。"
                : "If a fire occurs, stop work, raise the alarm, and evacuate using posted routes. Use an appropriate extinguisher only if trained and a safe exit remains available; otherwise leave immediately and contact the responsible staff and emergency services.";
        }
        else if (normalized.Contains("泄漏") || normalized.Contains("spill") || normalized.Contains("chemical") || normalized.Contains("化学"))
        {
            answer = LocalizationManager.IsChinese
                ? "发现不明或危险物质泄漏时，不要直接接触或自行清理。先远离污染区域、提醒周围人员并通知实验室负责人，按物质安全资料和现场应急程序处理。"
                : "For an unknown or hazardous spill, do not touch or clean it without authorization. Keep away, warn others, notify the laboratory supervisor, and follow the relevant safety data and site emergency procedure.";
        }
        else if (normalized.Contains("受伤") || normalized.Contains("急救") || normalized.Contains("injury") || normalized.Contains("first aid"))
        {
            answer = LocalizationManager.IsChinese
                ? "发生人员受伤时，先停止相关设备并确保现场不会继续造成伤害，随后呼叫现场负责人和急救支援。除非现场仍有直接危险，不要随意移动严重受伤人员。"
                : "For an injury, stop the equipment and prevent further harm, then call the responsible staff and first-aid support. Do not move a seriously injured person unless an immediate danger remains.";
        }
        else
        {
            answer = LocalizationManager.IsChinese
                ? "当前使用 App 内置安全资料。你可以询问火情、化学品泄漏、人员受伤等通用应急问题；识别设备后，还可以查询该设备的风险、操作和应急处置。"
                : "Embedded safety guidance is active. Ask about fire, chemical spills, injuries, or other general emergencies. After recognizing equipment, you can also ask about its risks, operation, and emergency response.";
        }

        return new AiTutorResponse
        {
            answer = answer,
            usedEquipmentIds = Array.Empty<string>(),
            citations = Array.Empty<AiTutorCitation>(),
            needsClarification = false
        };
    }

    private void ResolveExternalProvider()
    {
        cloudOllamaClient = cloudOllamaClient != null ? cloudOllamaClient : FindObjectOfType<CloudOllamaTutorClient>();
        if (cloudOllamaClient != null && cloudOllamaClient.IsEnabled)
        {
            externalProvider = cloudOllamaClient;
            return;
        }

        if (externalProviderBehaviour is IExternalAITutorProvider provider)
        {
            externalProvider = provider;
            return;
        }

        ollamaClient = ollamaClient != null ? ollamaClient : FindObjectOfType<OllamaChatClient>();
        if (ollamaClient != null && ollamaClient.IsEnabled)
        {
            externalProvider = ollamaClient;
            return;
        }

        externalProvider = FindObjectsOfType<MonoBehaviour>()
            .OfType<IExternalAITutorProvider>()
            .FirstOrDefault(item => !(item is OllamaChatClient) && !(item is CloudOllamaTutorClient));
    }

    private static AiTutorRequest BuildRequest(EquipmentData activeEquipment, string question, IReadOnlyList<EquipmentData> availableEquipments, string scene)
    {
        return new AiTutorRequest
        {
            labId = "lab_001_main_lab",
            activeEquipmentId = activeEquipment != null ? activeEquipment.Id : string.Empty,
            activeEquipmentName = activeEquipment != null ? activeEquipment.LocalizedDisplayName : string.Empty,
            activeEquipmentRisk = activeEquipment != null ? activeEquipment.LocalizedRiskDescription : string.Empty,
            activeEquipmentOperation = activeEquipment != null ? activeEquipment.LocalizedOperationGuide : string.Empty,
            activeEquipmentPrecautions = activeEquipment != null ? activeEquipment.LocalizedPrecautions : string.Empty,
            activeEquipmentEmergency = activeEquipment != null ? activeEquipment.LocalizedEmergencyResponse : string.Empty,
            question = question,
            language = LocalizationManager.IsChinese ? "zh-CN" : "en-US",
            mentionedEquipmentIds = Array.Empty<string>(),
            availableEquipmentIds = availableEquipments == null ? Array.Empty<string>() : availableEquipments.Where(item => item != null).Select(item => item.Id).ToArray(),
            retrievedChunks = Array.Empty<AiTutorRetrievedChunk>(),
            clientContext = new AiTutorClientContext
            {
                scene = string.IsNullOrWhiteSpace(scene) ? "ARExperience" : scene,
                source = "ar_tutor_panel"
            }
        };
    }
}
