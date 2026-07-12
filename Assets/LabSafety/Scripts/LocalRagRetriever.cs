using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class LocalRagRetriever
{
    private const string KnowledgeResource = "AITutor/Lab001Knowledge";
    private const int MaxEquipmentScopes = 4;
    private const int ChunksPerEquipment = 2;
    private const int MaxChunkCharacters = 700;

    private static readonly string[] RiskTerms = { "风险", "危险", "危害", "伤害", "防护", "risk", "hazard", "danger", "injury", "ppe" };
    private static readonly string[] OperationTerms = { "操作", "使用", "步骤", "流程", "启动", "关闭", "怎么用", "operation", "operate", "workflow", "step", "start", "shutdown" };
    private static readonly string[] PrecautionTerms = { "注意", "禁止", "不能", "避免", "规则", "precaution", "forbidden", "avoid", "rule" };
    private static readonly string[] EmergencyTerms = { "应急", "事故", "受伤", "冒烟", "着火", "异常", "急停", "emergency", "accident", "smoke", "fire", "abnormal", "stop" };
    private static readonly string[] ScopeTerms = { "用途", "作用", "区别", "对比", "不同", "是什么", "purpose", "difference", "compare", "what is" };
    private static readonly string[] StopBigrams = { "什么", "怎么", "如何", "这个", "那个", "一下", "可以", "设备", "机器", "区别" };

    private static AiTutorKnowledgeLibrary library;
    private static bool loadAttempted;

    public static void EnrichRequest(AiTutorRequest request, IReadOnlyList<EquipmentData> availableEquipments)
    {
        if (request == null)
        {
            return;
        }

        List<EquipmentData> available = availableEquipments == null
            ? new List<EquipmentData>()
            : availableEquipments.Where(item => item != null && !string.IsNullOrWhiteSpace(item.Id)).ToList();

        string[] mentionedIds = FindExplicitMentions(request.question, available, request.activeEquipmentId);
        request.mentionedEquipmentIds = mentionedIds;
        request.availableEquipmentIds = available.Select(item => item.Id).Distinct().ToArray();

        HashSet<string> allowedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(request.activeEquipmentId))
        {
            allowedIds.Add(request.activeEquipmentId);
        }

        for (int i = 0; i < mentionedIds.Length && allowedIds.Count < MaxEquipmentScopes; i++)
        {
            allowedIds.Add(mentionedIds[i]);
        }

        if (allowedIds.Count == 0)
        {
            request.retrievedChunks = Array.Empty<AiTutorRetrievedChunk>();
            return;
        }

        EnsureLoaded();
        if (library == null || library.chunks == null)
        {
            request.retrievedChunks = Array.Empty<AiTutorRetrievedChunk>();
            return;
        }

        List<AiTutorRetrievedChunk> selected = new List<AiTutorRetrievedChunk>();
        foreach (string equipmentId in allowedIds)
        {
            selected.AddRange(library.chunks
                .Where(chunk => chunk != null && string.Equals(chunk.equipmentId, equipmentId, StringComparison.OrdinalIgnoreCase))
                .Select(chunk => new ScoredChunk(chunk, ScoreChunk(chunk, request.question)))
                .OrderByDescending(item => item.score)
                .ThenBy(item => SectionPriority(item.chunk.section))
                .Take(ChunksPerEquipment)
                .Select(item => ToRuntimeChunk(item.chunk)));
        }

        request.retrievedChunks = selected.ToArray();
    }

    private static string[] FindExplicitMentions(string question, IReadOnlyList<EquipmentData> available, string activeEquipmentId)
    {
        if (string.IsNullOrWhiteSpace(question))
        {
            return Array.Empty<string>();
        }

        List<string> matches = new List<string>();
        foreach (EquipmentData equipment in available)
        {
            if (string.Equals(equipment.Id, activeEquipmentId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string[] aliases =
            {
                equipment.Id,
                equipment.nameCN,
                equipment.name,
                equipment.deviceName,
                equipment.DisplayName
            };

            if (aliases.Any(alias => !string.IsNullOrWhiteSpace(alias) && question.IndexOf(alias, StringComparison.OrdinalIgnoreCase) >= 0))
            {
                matches.Add(equipment.Id);
            }
        }

        return matches.Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxEquipmentScopes).ToArray();
    }

    private static int ScoreChunk(AiTutorKnowledgeChunk chunk, string question)
    {
        string normalizedQuestion = (question ?? string.Empty).ToLowerInvariant();
        string section = (chunk.section ?? string.Empty).ToLowerInvariant();
        string searchable = ((chunk.text ?? string.Empty) + " " + section).ToLowerInvariant();
        int score = section == "metadata" || section.Contains("rag boundary") ? -20 : 0;

        score += SectionTermScore(normalizedQuestion, section, RiskTerms, "risk");
        score += SectionTermScore(normalizedQuestion, section, OperationTerms, "operation");
        score += SectionTermScore(normalizedQuestion, section, PrecautionTerms, "precaution");
        score += SectionTermScore(normalizedQuestion, section, EmergencyTerms, "emergency");
        score += SectionTermScore(normalizedQuestion, section, ScopeTerms, "scope");

        foreach (string token in Tokenize(normalizedQuestion))
        {
            if (token.Length >= 2 && searchable.Contains(token))
            {
                score += token.Length >= 4 ? 5 : 2;
            }
        }

        return score;
    }

    private static int SectionTermScore(string question, string section, IEnumerable<string> terms, string sectionKey)
    {
        if (!terms.Any(question.Contains))
        {
            return 0;
        }

        return section.Contains(sectionKey) ||
               (sectionKey == "risk" && section.Contains("main risks")) ||
               (sectionKey == "operation" && section.Contains("flow")) ||
               (sectionKey == "precaution" && section.Contains("precaution")) ||
               (sectionKey == "emergency" && section.Contains("emergency")) ||
               (sectionKey == "scope" && section.Contains("scope"))
            ? 40
            : 3;
    }

    private static IEnumerable<string> Tokenize(string question)
    {
        char[] separators = { ' ', '\t', '\r', '\n', ',', '.', '?', '!', '，', '。', '？', '！', '、', ':', '：', ';', '；', '(', ')', '（', '）' };
        foreach (string token in question.Split(separators, StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Length >= 2)
            {
                yield return token;
            }

            for (int i = 0; i + 1 < token.Length; i++)
            {
                string bigram = token.Substring(i, 2);
                if (!StopBigrams.Contains(bigram))
                {
                    yield return bigram;
                }
            }
        }
    }

    private static int SectionPriority(string section)
    {
        string value = (section ?? string.Empty).ToLowerInvariant();
        if (value.Contains("scope")) return 0;
        if (value.Contains("risk")) return 1;
        if (value.Contains("operation")) return 2;
        if (value.Contains("precaution")) return 3;
        if (value.Contains("emergency")) return 4;
        return 10;
    }

    private static AiTutorRetrievedChunk ToRuntimeChunk(AiTutorKnowledgeChunk chunk)
    {
        string text = chunk.text ?? string.Empty;
        if (text.Length > MaxChunkCharacters)
        {
            text = text.Substring(0, MaxChunkCharacters) + "...";
        }

        return new AiTutorRetrievedChunk
        {
            chunkId = chunk.chunkId,
            equipmentId = chunk.equipmentId,
            equipmentName = LocalizationManager.IsChinese ? chunk.displayNameCN : chunk.displayNameEN,
            section = chunk.section,
            text = text,
            status = chunk.status,
            sourceDocuments = chunk.sourceDocuments ?? Array.Empty<string>()
        };
    }

    private static void EnsureLoaded()
    {
        if (loadAttempted)
        {
            return;
        }

        loadAttempted = true;
        TextAsset asset = Resources.Load<TextAsset>(KnowledgeResource);
        if (asset == null)
        {
            Debug.LogWarning("AI tutor knowledge resource is missing: " + KnowledgeResource);
            return;
        }

        try
        {
            library = JsonUtility.FromJson<AiTutorKnowledgeLibrary>(asset.text);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("AI tutor knowledge resource could not be parsed: " + exception.Message);
        }
    }

    private readonly struct ScoredChunk
    {
        public readonly AiTutorKnowledgeChunk chunk;
        public readonly int score;

        public ScoredChunk(AiTutorKnowledgeChunk chunk, int score)
        {
            this.chunk = chunk;
            this.score = score;
        }
    }

    [Serializable]
    private sealed class AiTutorKnowledgeLibrary
    {
        public string labId;
        public AiTutorKnowledgeChunk[] chunks;
    }

    [Serializable]
    private sealed class AiTutorKnowledgeChunk
    {
        public string chunkId;
        public string labId;
        public string equipmentId;
        public string displayNameCN;
        public string displayNameEN;
        public string riskLevel;
        public string status;
        public string section;
        public string[] sourceDocuments;
        public string language;
        public string text;
    }
}
