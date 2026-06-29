using System;
using System.Collections.Generic;

[Serializable]
public class QuizQuestion
{
    public string question;
    public string questionCN;
    public List<string> options = new List<string>();
    public List<string> optionsCN = new List<string>();
    public int correctOptionIndex;
    public string explanation;
    public string explanationCN;

    public string DisplayQuestion => LocalizationManager.Choose(question, questionCN);
    public IReadOnlyList<string> DisplayOptions => LocalizationManager.IsChinese && optionsCN != null && optionsCN.Count == options.Count
        ? optionsCN
        : options;
    public string DisplayExplanation => LocalizationManager.Choose(explanation, explanationCN);
}

[Serializable]
public class LearningPoint
{
    public string title;
    public string titleCN;
    public string body;
    public string bodyCN;
    public string severity;

    public string DisplayTitle => LocalizationManager.Choose(title, titleCN);
    public string DisplayBody => LocalizationManager.Choose(body, bodyCN);
}

[Serializable]
public class LearningModuleContent
{
    public string moduleId;
    public string title;
    public string titleCN;
    public string summary;
    public string summaryCN;
    public List<LearningPoint> points = new List<LearningPoint>();

    public string DisplayTitle => LocalizationManager.Choose(title, titleCN);
    public string DisplaySummary => LocalizationManager.Choose(summary, summaryCN);
}

[Serializable]
public class SourceAssetData
{
    public string assetId;
    public string assetType;
    public string title;
    public string titleCN;
    public string filePath;
    public string resourcesPath;
    public string url;
    public string pageRange;
    public List<string> pageImageResources = new List<string>();

    public string DisplayTitle => LocalizationManager.Choose(title, titleCN);
}

[Serializable]
public class EquipmentData
{
    public string deviceId;
    public string equipmentId;
    public string deviceName;
    public string name;
    public string nameCN;
    public string riskLevel;
    public string riskLevelCN;
    public string risk;
    public string riskDescription;
    public string riskDescriptionCN;
    public string operationRule;
    public string operationGuide;
    public string operationGuideCN;
    public string precautions;
    public string precautionsCN;
    public string emergencyAction;
    public string emergencyResponse;
    public string emergencyResponseCN;
    public string trainingTip;
    public string trainingTipCN;
    public string assessmentPlaceholder;
    public string assessmentPlaceholderCN;
    public string aiContextNote;
    public string contentReviewStatus;
    public string sourceSummary;
    public string sourceSummaryCN;
    public List<string> sourceDocuments = new List<string>();
    public List<LearningModuleContent> learningModules = new List<LearningModuleContent>();
    public List<SourceAssetData> sourceAssets = new List<SourceAssetData>();
    public bool isDemoPlaceholder;
    public bool isReferenceOnly;
    public List<string> targetNames = new List<string>();
    public List<QuizQuestion> quizQuestions = new List<QuizQuestion>();

    public string Id => string.IsNullOrWhiteSpace(equipmentId) ? deviceId : equipmentId;
    public string DisplayName => string.IsNullOrWhiteSpace(name) ? deviceName : name;
    public string RiskDescription => string.IsNullOrWhiteSpace(riskDescription) ? risk : riskDescription;
    public string OperationGuide => string.IsNullOrWhiteSpace(operationGuide) ? operationRule : operationGuide;
    public string EmergencyResponse => string.IsNullOrWhiteSpace(emergencyResponse) ? emergencyAction : emergencyResponse;
    public string SafetyTraining => trainingTip;
    public string SafetyQuiz => assessmentPlaceholder;

    public string LocalizedDisplayName => LocalizationManager.Choose(DisplayName, nameCN);
    public string LocalizedRiskLevel => LocalizationManager.Choose(riskLevel, riskLevelCN);
    public string LocalizedRiskDescription => LocalizationManager.Choose(RiskDescription, riskDescriptionCN);
    public string LocalizedOperationGuide => LocalizationManager.Choose(OperationGuide, operationGuideCN);
    public string LocalizedPrecautions => LocalizationManager.Choose(precautions, precautionsCN);
    public string LocalizedEmergencyResponse => LocalizationManager.Choose(EmergencyResponse, emergencyResponseCN);
    public string LocalizedTrainingTip => LocalizationManager.Choose(trainingTip, trainingTipCN);
    public string LocalizedAssessmentPlaceholder => LocalizationManager.Choose(assessmentPlaceholder, assessmentPlaceholderCN);
    public string LocalizedSourceSummary => LocalizationManager.Choose(sourceSummary, sourceSummaryCN);
    public bool HasRecognitionTargets => targetNames != null && targetNames.Count > 0;
    public bool IsDraftContent => string.IsNullOrWhiteSpace(contentReviewStatus) ||
                                  contentReviewStatus.ToLowerInvariant().Contains("draft") ||
                                  contentReviewStatus.ToLowerInvariant().Contains("pending");
}

[Serializable]
public class DeviceInfo : EquipmentData
{
}

[Serializable]
public class LabSafetyCatalog
{
    public string laboratoryId;
    public string laboratoryName;
    public string studentDisplayName;
    public string studentIdentifier;
    public List<EquipmentData> equipments = new List<EquipmentData>();
}
