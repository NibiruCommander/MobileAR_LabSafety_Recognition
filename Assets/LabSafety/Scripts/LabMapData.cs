using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum LabNodeType
{
    Entrance,
    Walkway,
    WorkArea,
    Exit,
    FireExtinguisher,
    FirstAidKit,
    MockLocation
}

public enum EmergencyPointType
{
    Exit,
    FireExtinguisher,
    FirstAidKit
}

[Serializable]
public class LabNode
{
    public string id;
    public string displayNameEN;
    public string displayNameCN;
    public LabNodeType nodeType;
    public Vector2 mapPosition;
    [TextArea] public string descriptionEN;
    [TextArea] public string descriptionCN;
    public bool isWalkable = true;
    public float dangerCost;
    public bool blockedByHazard;

    public string DisplayName => LocalizationManager.IsChinese
        ? FirstNonEmpty(displayNameCN, displayNameEN, id)
        : FirstNonEmpty(displayNameEN, displayNameCN, id);

    private static string FirstNonEmpty(params string[] values)
    {
        return values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;
    }
}

[Serializable]
public class LabEdge
{
    public string fromNodeId;
    public string toNodeId;
    public bool bidirectional = true;
    [Min(0.01f)] public float costMultiplier = 1f;
}

[Serializable]
public class EmergencyPoint
{
    public string id;
    public EmergencyPointType pointType;
    public string nodeId;
    public string displayNameEN;
    public string displayNameCN;
    [TextArea] public string descriptionEN;
    [TextArea] public string descriptionCN;
    [TextArea] public string locationEN;
    [TextArea] public string locationCN;
    [TextArea] public string usageGuideEN;
    [TextArea] public string usageGuideCN;

    public string DisplayName => LocalizationManager.IsChinese
        ? FirstNonEmpty(displayNameCN, displayNameEN, id)
        : FirstNonEmpty(displayNameEN, displayNameCN, id);
    public string Description => LocalizationManager.IsChinese
        ? FirstNonEmpty(descriptionCN, descriptionEN)
        : FirstNonEmpty(descriptionEN, descriptionCN);
    public string Location => LocalizationManager.IsChinese
        ? FirstNonEmpty(locationCN, locationEN)
        : FirstNonEmpty(locationEN, locationCN);
    public string UsageGuide => LocalizationManager.IsChinese
        ? FirstNonEmpty(usageGuideCN, usageGuideEN)
        : FirstNonEmpty(usageGuideEN, usageGuideCN);

    private static string FirstNonEmpty(params string[] values)
    {
        return values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;
    }
}

[Serializable]
public class HazardPoint
{
    public string id;
    public Vector2 mapPosition;
    [Min(0.1f)] public float radius = 0.65f;
    public bool createdByUser = true;
    public string displayNameEN = "Hazard";
    public string displayNameCN = "危险源";

    public string DisplayName => LocalizationManager.IsChinese ? displayNameCN : displayNameEN;
}

[Serializable]
public class MapObstacle
{
    public string id;
    public string displayNameEN;
    public string displayNameCN;
    public string obstacleType;
    public Vector2 center;
    public Vector2 size = Vector2.one;
    public float navigationClearance = -1f;

    public string DisplayName => LocalizationManager.IsChinese
        ? FirstNonEmpty(displayNameCN, displayNameEN, id)
        : FirstNonEmpty(displayNameEN, displayNameCN, id);

    private static string FirstNonEmpty(params string[] values)
    {
        return values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;
    }
}

[CreateAssetMenu(fileName = "MockLabMap", menuName = "Lab Safety/Lab Map Data")]
public class LabMapData : ScriptableObject
{
    public Vector2 mapSize = new Vector2(12f, 8f);
    public float mapNorthYawOffsetDegrees;
    [Min(0.1f)] public float hazardAvoidRadius = 0.65f;
    [Min(0.05f)] public float gridCellSize = 0.25f;
    [Min(0.05f)] public float humanClearanceRadius = 0.35f;
    [Min(0.05f)] public float minimumWalkableGap = 0.75f;
    public List<LabNode> nodes = new List<LabNode>();
    public List<LabEdge> edges = new List<LabEdge>();
    public List<EmergencyPoint> emergencyPoints = new List<EmergencyPoint>();
    public List<MapObstacle> obstacles = new List<MapObstacle>();
    public List<BeaconAnchorDefinition> beaconAnchors = new List<BeaconAnchorDefinition>();
    public List<BeaconFingerprintReferencePoint> beaconFingerprints = new List<BeaconFingerprintReferencePoint>();

    private void OnEnable()
    {
        if (nodes == null || nodes.Count == 0)
        {
            PopulateMockData();
        }
    }

    public LabNode GetNode(string nodeId)
    {
        return nodes.FirstOrDefault(node => node != null && node.id == nodeId);
    }

    public EmergencyPoint GetEmergencyPoint(string pointId)
    {
        return emergencyPoints.FirstOrDefault(point => point != null && point.id == pointId);
    }

    public static LabMapData CreateRuntimeMock()
    {
        LabMapData data = CreateInstance<LabMapData>();
        data.name = "Runtime Mock Lab Map";
        data.PopulateMockData();
        return data;
    }

    [ContextMenu("Populate Mock Lab Data")]
    public void PopulateMockData()
    {
        mapSize = new Vector2(12f, 8f);
        hazardAvoidRadius = 0.65f;
        nodes = new List<LabNode>
        {
            Node("entrance", "Entrance", "入口", LabNodeType.Entrance, 1f, 1f),
            Node("bench_area", "Bench Area", "实验台区域", LabNodeType.WorkArea, 4f, 1.4f),
            Node("chemical_area", "Chemical Area", "化学品区域", LabNodeType.WorkArea, 3.4f, 6.2f),
            Node("corridor", "Central Corridor", "中央走廊", LabNodeType.Walkway, 7f, 4f),
            Node("exit_a", "Exit A", "安全出口 A", LabNodeType.Exit, 11f, 1f),
            Node("exit_b", "Exit B", "安全出口 B", LabNodeType.Exit, 11f, 7f),
            Node("extinguisher_01", "Fire Extinguisher 01", "灭火器 01", LabNodeType.FireExtinguisher, 6.2f, 1.2f),
            Node("extinguisher_02", "Fire Extinguisher 02", "灭火器 02", LabNodeType.FireExtinguisher, 8.7f, 6.4f),
            Node("first_aid_01", "First Aid Kit", "急救箱", LabNodeType.FirstAidKit, 6.2f, 6f)
        };

        edges = new List<LabEdge>
        {
            Edge("entrance", "bench_area"), Edge("entrance", "chemical_area"),
            Edge("bench_area", "corridor"), Edge("chemical_area", "corridor"),
            Edge("bench_area", "extinguisher_01"), Edge("extinguisher_01", "exit_a"),
            Edge("chemical_area", "first_aid_01"), Edge("first_aid_01", "extinguisher_02"),
            Edge("extinguisher_02", "exit_b"), Edge("corridor", "exit_a"),
            Edge("corridor", "exit_b"), Edge("corridor", "first_aid_01")
        };

        emergencyPoints = new List<EmergencyPoint>
        {
            Point("exit_a", EmergencyPointType.Exit, "exit_a", "Exit A", "安全出口 A", "Primary emergency exit.", "主要安全出口。", "East end of the lower corridor.", "下方走廊东端。", "Follow the marked route and leave without running.", "沿标记路线有序撤离，请勿奔跑。"),
            Point("exit_b", EmergencyPointType.Exit, "exit_b", "Exit B", "安全出口 B", "Alternative emergency exit.", "备用安全出口。", "East end of the upper corridor.", "上方走廊东端。", "Use when it is the nearest safe reachable exit.", "当该出口为最近且安全可达出口时使用。"),
            Point("extinguisher_01", EmergencyPointType.FireExtinguisher, "extinguisher_01", "Fire Extinguisher 01", "灭火器 01", "Mock dry-powder extinguisher point.", "模拟干粉灭火器点位。", "Beside the bench area.", "实验台区域旁。", "Pull the pin, aim at the base, squeeze and sweep. Follow the local SOP.", "拔出保险销，对准火焰根部，压下手柄并左右扫射，同时遵守实验室规程。"),
            Point("extinguisher_02", EmergencyPointType.FireExtinguisher, "extinguisher_02", "Fire Extinguisher 02", "灭火器 02", "Mock backup extinguisher point.", "模拟备用灭火器点位。", "Near Exit B.", "安全出口 B 附近。", "Only use a suitable extinguisher when it is safe to do so.", "仅在确保安全且灭火器类型适用时使用。"),
            Point("first_aid_01", EmergencyPointType.FirstAidKit, "first_aid_01", "First Aid Kit", "急救箱", "Mock first-aid supply point.", "模拟急救用品点位。", "Upper side of the central corridor.", "中央走廊上侧。", "Call for assistance and use supplies according to trained procedures.", "先呼叫支援，并按照受训流程使用急救用品。")
        };

        obstacles = new List<MapObstacle>
        {
            new MapObstacle { id = "bench_block", center = new Vector2(4.6f, 3.5f), size = new Vector2(2.2f, 1.4f) },
            new MapObstacle { id = "storage_block", center = new Vector2(9.3f, 3.4f), size = new Vector2(1.5f, 1.8f) }
        };

        beaconAnchors = new List<BeaconAnchorDefinition>();
        beaconFingerprints = new List<BeaconFingerprintReferencePoint>();
    }

    private static LabNode Node(string id, string en, string cn, LabNodeType type, float x, float y)
    {
        return new LabNode
        {
            id = id,
            displayNameEN = en,
            displayNameCN = cn,
            nodeType = type,
            mapPosition = new Vector2(x, y),
            descriptionEN = en + " mock navigation node.",
            descriptionCN = cn + "模拟导航节点。",
            isWalkable = true
        };
    }

    private static LabEdge Edge(string from, string to)
    {
        return new LabEdge { fromNodeId = from, toNodeId = to, bidirectional = true, costMultiplier = 1f };
    }

    private static EmergencyPoint Point(string id, EmergencyPointType type, string nodeId, string en, string cn, string descriptionEN, string descriptionCN, string locationEN, string locationCN, string usageEN, string usageCN)
    {
        return new EmergencyPoint
        {
            id = id,
            pointType = type,
            nodeId = nodeId,
            displayNameEN = en,
            displayNameCN = cn,
            descriptionEN = descriptionEN,
            descriptionCN = descriptionCN,
            locationEN = locationEN,
            locationCN = locationCN,
            usageGuideEN = usageEN,
            usageGuideCN = usageCN
        };
    }
}
