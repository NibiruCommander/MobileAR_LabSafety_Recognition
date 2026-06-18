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
            riskLevel = "High",
            risk = "High-speed rotation and sample leakage.",
            riskDescription = "High-speed rotation and sample leakage.",
            operationRule = "Balance tubes before running and close the lid securely.",
            operationGuide = "Balance tubes before running and close the lid securely.",
            precautions = "Check tube symmetry, inspect the rotor, and do not open the lid while spinning.",
            emergencyAction = "Stop immediately if abnormal vibration occurs.",
            emergencyResponse = "Stop immediately if abnormal vibration occurs. Keep the lid closed until rotation fully stops.",
            trainingTip = "Always check tube balance before starting.",
            assessmentPlaceholder = "What should be checked before starting the centrifuge?",
            targetNames = new List<string> { "book_face", "book_back" },
            quizQuestions = new List<QuizQuestion>
            {
                new QuizQuestion
                {
                    question = "What should be checked before starting the centrifuge?",
                    options = new List<string> { "Tube balance", "Room temperature only", "Floor color" },
                    correctOptionIndex = 0,
                    explanation = "Centrifuge tubes must be balanced before running to reduce vibration and leakage risk."
                },
                new QuizQuestion
                {
                    question = "What should you do if abnormal vibration occurs?",
                    options = new List<string> { "Stop immediately", "Open the lid at once", "Increase the speed" },
                    correctOptionIndex = 0,
                    explanation = "Abnormal vibration can indicate imbalance or rotor problems. Stop the run and keep the lid closed until rotation fully stops."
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
            riskLevel = "Medium",
            risk = "Stand-in target for testing recognition on a small labeled object.",
            riskDescription = "Stand-in target for testing recognition on a small labeled object.",
            operationRule = "Use the printed label area as the Image Target and keep lighting even.",
            operationGuide = "Use the printed label area as the Image Target and keep lighting even.",
            precautions = "Avoid glare and rotate the bottle so the label faces the camera as directly as possible.",
            emergencyAction = "Move the bottle back into view if tracking is lost.",
            emergencyResponse = "Move the bottle back into view if tracking is lost.",
            trainingTip = "Labels with text, logos, and varied colors track better than plain surfaces.",
            assessmentPlaceholder = "Which bottle area should be used for stable recognition?",
            targetNames = new List<string> { "bottle_face", "bottle_back" },
            quizQuestions = new List<QuizQuestion>
            {
                new QuizQuestion
                {
                    question = "Which bottle area is best for Image Target recognition?",
                    options = new List<string> { "Detailed printed label", "Transparent side", "Plain cap" },
                    correctOptionIndex = 0,
                    explanation = "A detailed printed label provides more stable natural feature points."
                },
                new QuizQuestion
                {
                    question = "What should you reduce when tracking a bottle label?",
                    options = new List<string> { "Glare and reflection", "Printed text", "Camera distance only" },
                    correctOptionIndex = 0,
                    explanation = "Glare and reflection reduce visible feature points, so tracking becomes less stable."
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
            riskLevel = "Low",
            risk = "Stand-in target for testing recognition under different shapes and textures.",
            riskDescription = "Stand-in target for testing recognition under different shapes and textures.",
            operationRule = "Use a textured label, tag, or package image rather than a plain curved surface.",
            operationGuide = "Use a textured label, tag, or package image rather than a plain curved surface.",
            precautions = "Avoid plain, curved, reflective, or repetitive umbrella surfaces.",
            emergencyAction = "Move the target back into view if tracking is lost.",
            emergencyResponse = "Move the target back into view if tracking is lost.",
            trainingTip = "Prefer flat, detailed areas for Image Target testing.",
            assessmentPlaceholder = "Which part of the umbrella is best for Image Target recognition?",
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
            riskLevel = "Low",
            risk = "Stand-in target for testing small object recognition and tracking stability.",
            riskDescription = "Stand-in target for testing small object recognition and tracking stability.",
            operationRule = "Use the cup label or a textured printed area as the Image Target.",
            operationGuide = "Use the cup label or a textured printed area as the Image Target.",
            precautions = "Avoid plain, reflective, or transparent cup surfaces.",
            emergencyAction = "Improve lighting or reduce reflection if recognition is unstable.",
            emergencyResponse = "Improve lighting or reduce reflection if recognition is unstable.",
            trainingTip = "Avoid plain, reflective, or transparent cup surfaces.",
            assessmentPlaceholder = "What cup surface is most suitable for recognition?",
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
