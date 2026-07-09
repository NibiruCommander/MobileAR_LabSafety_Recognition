using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class GeneralAdmissionExamBank
{
    public string examId = "lab_001_general_admission";
    public string title = "General Lab Safety Exam";
    public string titleCN = "实验室通识安全考试";
    public int passingScore = 80;
    public List<QuizQuestion> questions = new List<QuizQuestion>();

    public string DisplayTitle => LocalizationManager.Choose(title, titleCN);

    public static GeneralAdmissionExamBank LoadDefault()
    {
        TextAsset asset = Resources.Load<TextAsset>("GeneralAdmissionExam");
        if (asset != null && !string.IsNullOrWhiteSpace(asset.text))
        {
            try
            {
                GeneralAdmissionExamBank parsed = JsonUtility.FromJson<GeneralAdmissionExamBank>(asset.text);
                if (parsed != null && parsed.questions != null && parsed.questions.Count > 0)
                {
                    parsed.passingScore = parsed.passingScore <= 0 ? 80 : parsed.passingScore;
                    return parsed;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("General admission exam JSON could not be parsed: " + exception.Message);
            }
        }

        return CreateFallback();
    }

    private static GeneralAdmissionExamBank CreateFallback()
    {
        return new GeneralAdmissionExamBank
        {
            questions = new List<QuizQuestion>
            {
                new QuizQuestion
                {
                    question = "What should you do before using emergency equipment?",
                    questionCN = "使用应急设施前应先确认什么？",
                    options = new List<string> { "Confirm safety and call for help if needed", "Run without checking", "Ignore nearby people" },
                    optionsCN = new List<string> { "确认自身安全，必要时呼叫支援", "不检查直接奔跑", "忽略周围人员" },
                    correctOptionIndex = 0,
                    explanation = "Emergency equipment should be used only when it is safe and appropriate.",
                    explanationCN = "应急设施应在确保安全且适用的情况下使用。"
                },
                new QuizQuestion
                {
                    question = "Why should you know the exits and first-aid points?",
                    questionCN = "为什么需要知道安全出口和急救点位？",
                    options = new List<string> { "To respond quickly during an emergency", "To decorate the lab", "To replace equipment training" },
                    optionsCN = new List<string> { "为了在紧急情况下快速响应", "为了装饰实验室", "为了替代设备培训" },
                    correctOptionIndex = 0,
                    explanation = "Knowing emergency points reduces delay during incidents.",
                    explanationCN = "熟悉应急点位可以减少事故处置延迟。"
                }
            }
        };
    }
}
