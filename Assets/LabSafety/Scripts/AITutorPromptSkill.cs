using System;
using UnityEngine;

public static class AITutorPromptSkill
{
    private const string ResourcePath = "AITutor/Skills/PlainLanguageSafetyTutor";
    private const string ChineseFallback = "像现场导师一样先用白话回答，再用例子和分层说明展开。解释专业词和安全要求背后的原因，不要照抄资料或使用公文式总结，不要编造内容。";
    private const string EnglishFallback = "Answer like a hands-on mentor: begin in plain language, then expand with examples and layered explanation. Explain technical terms and reasons, paraphrase sources, avoid bureaucratic wording, and never invent facts.";

    private static SkillDefinition cachedSkill;
    private static bool loadAttempted;

    public static string GetInstructions(bool useChinese)
    {
        EnsureLoaded();
        string instructions = cachedSkill == null
            ? string.Empty
            : (useChinese ? cachedSkill.chineseInstructions : cachedSkill.englishInstructions);
        if (!string.IsNullOrWhiteSpace(instructions))
        {
            return instructions.Trim();
        }

        return useChinese ? ChineseFallback : EnglishFallback;
    }

    private static void EnsureLoaded()
    {
        if (loadAttempted)
        {
            return;
        }

        loadAttempted = true;
        TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
        if (asset == null)
        {
            Debug.LogWarning("AI tutor prompt skill was not found at Resources/" + ResourcePath + ".");
            return;
        }

        try
        {
            cachedSkill = JsonUtility.FromJson<SkillDefinition>(asset.text);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("AI tutor prompt skill could not be parsed: " + exception.Message);
        }
    }

    [Serializable]
    private sealed class SkillDefinition
    {
        public string name;
        public int version;
        public string chineseInstructions;
        public string englishInstructions;
    }
}
