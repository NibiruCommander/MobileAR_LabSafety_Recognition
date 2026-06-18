using System;
using System.Collections.Generic;

[Serializable]
public class QuizQuestion
{
    public string question;
    public List<string> options = new List<string>();
    public int correctOptionIndex;
    public string explanation;
}

[Serializable]
public class EquipmentData
{
    public string deviceId;
    public string equipmentId;
    public string deviceName;
    public string name;
    public string riskLevel;
    public string risk;
    public string riskDescription;
    public string operationRule;
    public string operationGuide;
    public string precautions;
    public string emergencyAction;
    public string emergencyResponse;
    public string trainingTip;
    public string assessmentPlaceholder;
    public string aiContextNote;
    public bool isDemoPlaceholder;
    public List<string> targetNames = new List<string>();
    public List<QuizQuestion> quizQuestions = new List<QuizQuestion>();

    public string Id => string.IsNullOrWhiteSpace(equipmentId) ? deviceId : equipmentId;
    public string DisplayName => string.IsNullOrWhiteSpace(name) ? deviceName : name;
    public string RiskDescription => string.IsNullOrWhiteSpace(riskDescription) ? risk : riskDescription;
    public string OperationGuide => string.IsNullOrWhiteSpace(operationGuide) ? operationRule : operationGuide;
    public string EmergencyResponse => string.IsNullOrWhiteSpace(emergencyResponse) ? emergencyAction : emergencyResponse;
    public string SafetyTraining => trainingTip;
    public string SafetyQuiz => assessmentPlaceholder;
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
