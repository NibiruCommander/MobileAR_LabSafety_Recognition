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
            yield return externalProvider.AskAsync(request, onComplete);
            yield break;
        }

        fallbackService = fallbackService != null ? fallbackService : AIChatService.EnsureInstance();
        if (activeEquipment != null)
        {
            yield return fallbackService.AskAsync(activeEquipment, question, availableEquipments, onComplete);
            yield break;
        }

        onComplete?.Invoke(new AiTutorResponse
        {
            answer = LocalizationManager.IsChinese
                ? "当前为实验室通用安全助手。你可以询问通识安全、应急设施位置、逃生路线或已识别设备的安全问题。"
                : "General lab safety assistant is active. You can ask about admission safety, emergency facilities, escape routes, or recognized equipment.",
            usedEquipmentIds = Array.Empty<string>(),
            citations = Array.Empty<AiTutorCitation>(),
            needsClarification = false
        });
    }

    private void ResolveExternalProvider()
    {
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
            .FirstOrDefault(item => !(item is OllamaChatClient));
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
