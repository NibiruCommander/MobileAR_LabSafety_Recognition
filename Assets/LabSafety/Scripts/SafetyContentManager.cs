using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class SafetyContentManager : MonoBehaviour
{
    public TextAsset equipmentCatalogJson;
    public string resourcesCatalogPath = "LabSafetyEquipmentCatalog";
    public bool loadCatalogOnAwake = true;
    public bool preferCatalogOverSerializedData = true;
    public string laboratoryId = "lab_safety_demo";
    public string laboratoryName = "Demo Lab Safety Training";
    public string studentDisplayName = "Demo Student";
    public string studentIdentifier = "Not linked to real login";
    public List<EquipmentData> equipments = new List<EquipmentData>();

    private void Awake()
    {
        if (loadCatalogOnAwake)
        {
            LoadCatalog();
        }

        EnsureDataIntegrity();
    }

    private void OnValidate()
    {
        EnsureDataIntegrity();
    }

    public static List<EquipmentData> CreateDefaultEquipments()
    {
        return new List<EquipmentData>
        {
            CreateCentrifugeBookData(),
            CreateBottleData(),
            CreateUmbrellaPlaceholderData(),
            CreateCupPlaceholderData()
        };
    }

    private static EquipmentData CreateCentrifugeBookData()
    {
        return new EquipmentData
        {
            deviceId = "centrifuge_01",
            equipmentId = "centrifuge_01",
            deviceName = "Centrifuge",
            name = "Centrifuge",
            nameCN = "离心机",
            riskLevel = "High",
            riskLevelCN = "高",
            risk = "High-speed rotation and sample leakage.",
            riskDescription = "High-speed rotation and sample leakage.",
            riskDescriptionCN = "高速旋转可能导致转子振动、试管破裂、样品泄漏和气溶胶暴露。",
            operationRule = "Balance tubes before running and close the lid securely.",
            operationGuide = "Balance tubes before running and close the lid securely.",
            operationGuideCN = "运行前对称配平试管并检查转子，确认机盖锁紧；运行中不得开盖或移动设备。",
            precautions = "Check tube symmetry, inspect the rotor, and do not open the lid while spinning.",
            precautionsCN = "检查试管对称性和转子状态，不得超速运行，旋转过程中不得打开机盖，并按要求佩戴防护用品。",
            emergencyAction = "Stop immediately if abnormal vibration occurs.",
            emergencyResponse = "Stop immediately if abnormal vibration occurs. Keep the lid closed until rotation fully stops.",
            emergencyResponseCN = "出现异常振动、噪声或泄漏时立即停止，保持机盖关闭直至转子完全停止，并通知实验室负责人。",
            trainingTip = "Always check tube balance before starting.",
            trainingTipCN = "启动前最重要的检查是试管配平。",
            assessmentPlaceholder = "What should be checked before starting the centrifuge?",
            assessmentPlaceholderCN = "启动离心机前应检查什么？",
            targetNames = new List<string> { "book_face", "book_back" },
            quizQuestions = new List<QuizQuestion>
            {
                new QuizQuestion
                {
                    question = "What should be checked before starting the centrifuge?",
                    questionCN = "启动离心机前应检查什么？",
                    options = new List<string> { "Tube balance", "Room temperature only", "Floor color" },
                    optionsCN = new List<string> { "试管配平和转子状态", "只检查室温", "检查地面颜色" },
                    correctOptionIndex = 0,
                    explanation = "Centrifuge tubes must be balanced before running to reduce vibration and leakage risk."
                    ,explanationCN = "运行前必须将离心管配平，以降低振动和泄漏风险。"
                },
                new QuizQuestion
                {
                    question = "What should you do if abnormal vibration occurs?",
                    questionCN = "出现异常振动时应怎么做？",
                    options = new List<string> { "Stop immediately", "Open the lid at once", "Increase the speed" },
                    optionsCN = new List<string> { "立即停止并等待转子停稳", "立刻打开机盖", "提高转速" },
                    correctOptionIndex = 0,
                    explanation = "Abnormal vibration can indicate imbalance or rotor problems. Stop the run and keep the lid closed until rotation fully stops."
                    ,explanationCN = "异常振动可能表示配平或转子存在问题，应停止运行并保持机盖关闭直至转子完全停止。"
                }
            }
        };
    }

    private static EquipmentData CreateBottleData()
    {
        return new EquipmentData
        {
            deviceId = "bottle_01",
            equipmentId = "bottle_01",
            deviceName = "Bottle Test Target",
            name = "Bottle Test Target",
            nameCN = "瓶体测试目标",
            riskLevel = "Medium",
            riskLevelCN = "中",
            risk = "Stand-in target for testing recognition on a small labeled object.",
            riskDescription = "Stand-in target for testing recognition on a small labeled object.",
            riskDescriptionCN = "用于验证小型带标签物体识别稳定性的测试目标。",
            operationRule = "Use the printed label area as the Image Target and keep lighting even.",
            operationGuide = "Use the printed label area as the Image Target and keep lighting even.",
            operationGuideCN = "将印刷标签区域朝向摄像头，保持光照均匀并减少反光。",
            precautions = "Avoid glare and rotate the bottle so the label faces the camera as directly as possible.",
            precautionsCN = "避免眩光和反射，尽量让瓶身标签正对摄像头。",
            emergencyAction = "Move the bottle back into view if tracking is lost.",
            emergencyResponse = "Move the bottle back into view if tracking is lost.",
            emergencyResponseCN = "演示中跟踪丢失时将标签重新移入画面；真实试剂泄漏应遵守实验室泄漏处置流程。",
            trainingTip = "Labels with text, logos, and varied colors track better than plain surfaces.",
            trainingTipCN = "包含文字、图案和颜色变化的标签通常比纯色表面更容易稳定跟踪。",
            assessmentPlaceholder = "Which bottle area should be used for stable recognition?",
            assessmentPlaceholderCN = "瓶体哪个区域更适合稳定识别？",
            targetNames = new List<string> { "bottle_face", "bottle_back" },
            quizQuestions = new List<QuizQuestion>
            {
                new QuizQuestion
                {
                    question = "Which bottle area is best for Image Target recognition?",
                    questionCN = "瓶体哪个区域最适合作为 Image Target？",
                    options = new List<string> { "Detailed printed label", "Transparent side", "Plain cap" },
                    optionsCN = new List<string> { "细节丰富的印刷标签", "透明侧面", "纯色瓶盖" },
                    correctOptionIndex = 0,
                    explanation = "A detailed printed label provides more stable natural feature points."
                    ,explanationCN = "细节丰富的印刷标签可提供更稳定的自然特征点。"
                },
                new QuizQuestion
                {
                    question = "What should you reduce when tracking a bottle label?",
                    questionCN = "跟踪瓶身标签时应尽量减少什么？",
                    options = new List<string> { "Glare and reflection", "Printed text", "Camera distance only" },
                    optionsCN = new List<string> { "眩光和反射", "印刷文字", "只减少摄像头距离" },
                    correctOptionIndex = 0,
                    explanation = "Glare and reflection reduce visible feature points, so tracking becomes less stable."
                    ,explanationCN = "眩光和反射会减少可见特征点，使跟踪稳定性下降。"
                }
            }
        };
    }

    private static EquipmentData CreateUmbrellaPlaceholderData()
    {
        return new EquipmentData
        {
            deviceId = "umbrella_01",
            equipmentId = "umbrella_01",
            deviceName = "Umbrella Test Target",
            name = "Umbrella Test Target",
            nameCN = "雨伞测试目标",
            riskLevel = "Low",
            riskLevelCN = "低",
            risk = "Stand-in target for testing recognition under different shapes and textures.",
            riskDescription = "Stand-in target for testing recognition under different shapes and textures.",
            riskDescriptionCN = "用于测试不同形状和纹理下识别效果的占位目标。",
            operationRule = "Use a textured label, tag, or package image rather than a plain curved surface.",
            operationGuide = "Use a textured label, tag, or package image rather than a plain curved surface.",
            operationGuideCN = "优先使用有纹理的标签或包装图像，避免纯色曲面。",
            precautions = "Avoid plain, curved, reflective, or repetitive umbrella surfaces.",
            precautionsCN = "避免纯色、弯曲、反光或重复纹理表面。",
            emergencyAction = "Move the target back into view if tracking is lost.",
            emergencyResponse = "Move the target back into view if tracking is lost.",
            emergencyResponseCN = "跟踪丢失时将目标重新移入画面。",
            trainingTip = "Prefer flat, detailed areas for Image Target testing.",
            trainingTipCN = "Image Target 测试应优先选择平整且细节丰富的区域。",
            assessmentPlaceholder = "Which part of the umbrella is best for Image Target recognition?",
            assessmentPlaceholderCN = "雨伞哪个区域更适合作为 Image Target？",
            targetNames = new List<string> { "umbrella_face", "umbrella_back", "umbrella_top", "umbrella_bottom" }
        };
    }

    private static EquipmentData CreateCupPlaceholderData()
    {
        return new EquipmentData
        {
            deviceId = "cup_01",
            equipmentId = "cup_01",
            deviceName = "Cup Test Target",
            name = "Cup Test Target",
            nameCN = "杯子测试目标",
            riskLevel = "Low",
            riskLevelCN = "低",
            risk = "Stand-in target for testing small object recognition and tracking stability.",
            riskDescription = "Stand-in target for testing small object recognition and tracking stability.",
            riskDescriptionCN = "用于测试小物体识别和跟踪稳定性的占位目标。",
            operationRule = "Use the cup label or a textured printed area as the Image Target.",
            operationGuide = "Use the cup label or a textured printed area as the Image Target.",
            operationGuideCN = "使用杯体标签或有纹理的印刷区域作为 Image Target。",
            precautions = "Avoid plain, reflective, or transparent cup surfaces.",
            precautionsCN = "避免纯色、反光或透明的杯体表面。",
            emergencyAction = "Improve lighting or reduce reflection if recognition is unstable.",
            emergencyResponse = "Improve lighting or reduce reflection if recognition is unstable.",
            emergencyResponseCN = "识别不稳定时改善光照并减少反射。",
            trainingTip = "Avoid plain, reflective, or transparent cup surfaces.",
            trainingTipCN = "小物体需要清晰特征点和稳定的摄像头距离。",
            assessmentPlaceholder = "What cup surface is most suitable for recognition?",
            assessmentPlaceholderCN = "哪种杯体表面最适合识别？",
            targetNames = new List<string> { "cup_face", "cup_back" }
        };
    }

    public EquipmentData GetDeviceInfo(string deviceId)
    {
        EnsureDataIntegrity();
        return equipments.Find(equipment => equipment.Id == deviceId);
    }

    public EquipmentData GetEquipmentByTargetName(string targetName)
    {
        EnsureDataIntegrity();
        return equipments.FirstOrDefault(equipment =>
            equipment.targetNames != null &&
            equipment.targetNames.Contains(targetName)
        );
    }

    private void EnsureDataIntegrity()
    {
        if (equipments == null)
        {
            equipments = new List<EquipmentData>();
        }

        if (equipments.Count == 0)
        {
            equipments.AddRange(CreateDefaultEquipments());
        }

        EnsureEquipmentExists("centrifuge_01", CreateCentrifugeBookData());
        EnsureEquipmentExists("bottle_01", CreateBottleData());
        EnsureEquipmentExists("umbrella_01", CreateUmbrellaPlaceholderData());
        EnsureEquipmentExists("cup_01", CreateCupPlaceholderData());

        EnsureTargetNames("centrifuge_01", "book_face", "book_back");
        EnsureTargetNames("bottle_01", "bottle_face", "bottle_back");
        EnsureTargetNames("umbrella_01", "umbrella_face", "umbrella_back", "umbrella_top", "umbrella_bottom");
        EnsureTargetNames("cup_01", "cup_face", "cup_back");

        EnsureMinimumQuizQuestions("centrifuge_01", CreateCentrifugeBookData());
        EnsureMinimumQuizQuestions("bottle_01", CreateBottleData());
    }

    [ContextMenu("Reload Equipment Catalog")]
    public void LoadCatalog()
    {
        TextAsset catalogAsset = equipmentCatalogJson;
        if (catalogAsset == null && !string.IsNullOrWhiteSpace(resourcesCatalogPath))
        {
            catalogAsset = Resources.Load<TextAsset>(resourcesCatalogPath);
        }

        if (catalogAsset == null || string.IsNullOrWhiteSpace(catalogAsset.text))
        {
            return;
        }

        LabSafetyCatalog catalog = JsonUtility.FromJson<LabSafetyCatalog>(catalogAsset.text);
        if (catalog == null || catalog.equipments == null || catalog.equipments.Count == 0)
        {
            Debug.LogWarning("Lab safety equipment catalog is empty or invalid.");
            return;
        }

        if (preferCatalogOverSerializedData || equipments == null || equipments.Count == 0)
        {
            equipments = catalog.equipments;
        }

        if (!string.IsNullOrWhiteSpace(catalog.laboratoryId))
        {
            laboratoryId = catalog.laboratoryId;
        }

        if (!string.IsNullOrWhiteSpace(catalog.laboratoryName))
        {
            laboratoryName = catalog.laboratoryName;
        }

        if (!string.IsNullOrWhiteSpace(catalog.studentDisplayName))
        {
            studentDisplayName = catalog.studentDisplayName;
        }

        if (!string.IsNullOrWhiteSpace(catalog.studentIdentifier))
        {
            studentIdentifier = catalog.studentIdentifier;
        }
    }

    private void EnsureEquipmentExists(string equipmentId, EquipmentData defaultData)
    {
        bool exists = equipments.Any(item => item != null && item.Id == equipmentId);
        if (!exists)
        {
            equipments.Add(defaultData);
        }
    }

    private void EnsureTargetNames(string equipmentId, params string[] targetNames)
    {
        EquipmentData equipment = equipments.Find(item => item.Id == equipmentId);
        if (equipment == null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(equipment.equipmentId))
        {
            equipment.equipmentId = equipment.deviceId;
        }

        if (string.IsNullOrWhiteSpace(equipment.name))
        {
            equipment.name = equipment.deviceName;
        }

        if (equipment.targetNames == null)
        {
            equipment.targetNames = new List<string>();
        }

        foreach (string targetName in targetNames)
        {
            if (!equipment.targetNames.Contains(targetName))
            {
                equipment.targetNames.Add(targetName);
            }
        }
    }

    private void EnsureMinimumQuizQuestions(string equipmentId, EquipmentData defaultData)
    {
        EquipmentData equipment = equipments.Find(item => item.Id == equipmentId);
        if (equipment == null)
        {
            return;
        }

        if (equipment.quizQuestions == null)
        {
            equipment.quizQuestions = new List<QuizQuestion>();
        }

        for (int i = equipment.quizQuestions.Count; i < defaultData.quizQuestions.Count; i++)
        {
            equipment.quizQuestions.Add(defaultData.quizQuestions[i]);
        }
    }
}
