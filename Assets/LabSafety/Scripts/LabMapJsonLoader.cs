using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

#pragma warning disable 0649

public static class LabMapJsonLoader
{
    public const string DefaultResourcePath = "LabMaps/lab_001_main_lab_map_draft";
    private static readonly Dictionary<string, string> EnglishLabels = new Dictionary<string, string>
    {
        { "safety_exit_1", "Emergency Exit 1" },
        { "safety_exit_2", "Emergency Exit 2" },
        { "storage_door", "Storage Room Door" },
        { "electric_room_door", "Electrical Room Door" },
        { "tool_wall_1", "Tool Wall 1" },
        { "tool_wall_2", "Tool Wall 2" },
        { "tool_wall_3", "Tool Wall 3" },
        { "tool_wall_4", "Tool Wall 4" },
        { "tool_wall_5", "Tool Wall 5" },
        { "electric_storage_zone", "Electrical / Storage Restricted Zone" },
        { "table_1_1", "Table 1-1" },
        { "table_1_2", "Table 1-2" },
        { "table_1_3", "Table 1-3" },
        { "table_1_4", "Table 1-4" },
        { "belt_sander_1", "Belt Sander 1" },
        { "belt_sander_2", "Belt Sander 2" },
        { "belt_sander_3", "Belt Sander 3" },
        { "belt_sander_4", "Belt Sander 4" },
        { "four_axis_cnc", "Four-Axis CNC Machining Center" },
        { "cnc_engraver", "CNC Engraving Machine" },
        { "drill_tap_1", "Bench Drilling and Tapping Machine 1" },
        { "drill_tap_2", "Bench Drilling and Tapping Machine 2" },
        { "drill_tap_3", "Bench Drilling and Tapping Machine 3" },
        { "uv_laser_marker", "UV Laser Marking Machine" },
        { "shearing_machine", "Shearing Machine" },
        { "radial_drill_tap", "Radial Drilling and Tapping Machine" },
        { "cnc_lathe", "CNC Lathe" },
        { "smart_cutting", "Smart Cutting Machine" },
        { "bending_machine", "Press Brake" },
        { "stair_to_floor2", "Stair / Platform to Floor 2" },
        { "measuring_platform", "Measurement Platform" },
        { "computer_desk_2_1", "Computer Desk 2-1" },
        { "computer_desk_2_2", "Computer Desk 2-2" },
        { "computer_desk_2_3", "Computer Desk 2-3" },
        { "middle_table_group", "Central Table Group" },
        { "fire_extinguisher_1", "Fire Extinguisher 1" },
        { "fire_extinguisher_2", "Fire Extinguisher 2" },
        { "first_aid_1", "First Aid Kit" }
    };

    public static LabMapData LoadDefaultMap()
    {
        return LoadFromResources(DefaultResourcePath);
    }

    public static LabMapData LoadFromResources(string resourcePath)
    {
        TextAsset jsonAsset = Resources.Load<TextAsset>(resourcePath);
        if (jsonAsset == null)
        {
            Debug.LogWarning("Lab map JSON was not found in Resources: " + resourcePath);
            return null;
        }

        return LoadFromJson(jsonAsset.text, jsonAsset.name);
    }

    public static LabMapData LoadFromJson(string json, string mapName = "Runtime Lab Map")
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        LabMapJsonRoot root = JsonUtility.FromJson<LabMapJsonRoot>(json);
        if (root == null)
        {
            return null;
        }

        LabMapData data = ScriptableObject.CreateInstance<LabMapData>();
        data.name = string.IsNullOrWhiteSpace(root.mapId) ? mapName : root.mapId;
        data.mapSize = new Vector2(
            root.mapSize != null && root.mapSize.width > 0f ? root.mapSize.width : 20f,
            root.mapSize != null && root.mapSize.height > 0f ? root.mapSize.height : 15.35f);
        data.mapNorthYawOffsetDegrees = root.coordinateSystem != null
            ? root.coordinateSystem.mapNorthYawOffsetDegrees
            : 0f;
        if (root.walkability != null)
        {
            data.gridCellSize = root.walkability.gridCellSize > 0f ? root.walkability.gridCellSize : data.gridCellSize;
            data.humanClearanceRadius = root.walkability.humanClearanceRadius > 0f ? root.walkability.humanClearanceRadius : data.humanClearanceRadius;
            data.minimumWalkableGap = root.walkability.minimumWalkableGap > 0f ? root.walkability.minimumWalkableGap : data.minimumWalkableGap;
        }

        data.hazardAvoidRadius = Mathf.Max(0.5f, data.humanClearanceRadius * 1.8f);
        data.obstacles = ConvertObstacles(root.obstacles);
        data.nodes = BuildNavigationNodes(root, data.mapSize);
        data.emergencyPoints = BuildEmergencyPoints(root, data.nodes);
        data.beaconAnchors = ConvertBeaconAnchors(root.beaconAnchors);
        data.beaconFingerprints = ConvertBeaconFingerprints(root.beaconFingerprints);
        data.edges = new List<LabEdge>();
        return data;
    }

    private static List<MapObstacle> ConvertObstacles(List<LabMapJsonObstacle> source)
    {
        List<MapObstacle> result = new List<MapObstacle>();
        if (source == null)
        {
            return result;
        }

        foreach (LabMapJsonObstacle item in source.Where(item => item != null && item.width > 0f && item.height > 0f))
        {
            result.Add(new MapObstacle
            {
                id = item.id,
                displayNameCN = item.label,
                displayNameEN = ToEnglishLabel(item.id, item.label),
                obstacleType = item.type,
                center = new Vector2(item.x + item.width * 0.5f, item.y + item.height * 0.5f),
                size = new Vector2(item.width, item.height),
                navigationClearance = item.navigationClearance > 0f ? item.navigationClearance : -1f
            });
        }

        return result;
    }

    private static List<BeaconAnchorDefinition> ConvertBeaconAnchors(List<LabMapJsonBeaconAnchor> source)
    {
        List<BeaconAnchorDefinition> result = new List<BeaconAnchorDefinition>();
        if (source == null)
        {
            return result;
        }

        foreach (LabMapJsonBeaconAnchor item in source.Where(item => item != null))
        {
            string beaconId = BuildBeaconKey(item);
            if (string.IsNullOrWhiteSpace(beaconId))
            {
                continue;
            }

            bool hasMapPosition = item.hasMapPosition || item.x > 0f || item.y > 0f || item.mapX > 0f || item.mapY > 0f;
            float verticalSeparation = item.installationHeightMeters > 0f && item.receiverHeightMeters > 0f
                ? Mathf.Abs(item.installationHeightMeters - item.receiverHeightMeters)
                : Mathf.Max(0f, item.verticalSeparationMeters);
            result.Add(new BeaconAnchorDefinition
            {
                beaconId = beaconId,
                nodeId = item.nodeId,
                displayNameEN = FirstNonEmpty(item.labelEN, item.displayNameEN, item.label),
                displayNameCN = FirstNonEmpty(item.labelCN, item.displayNameCN, item.label),
                referenceRssiAtOneMeter = item.referenceRssiAtOneMeter < 0f ? item.referenceRssiAtOneMeter : -59f,
                pathLossExponent = item.pathLossExponent > 0f ? item.pathLossExponent : 2.2f,
                signalReliability = item.signalReliability > 0f ? Mathf.Clamp01(item.signalReliability) : 1f,
                proximityReliability = item.proximityReliability > 0f ? Mathf.Clamp01(item.proximityReliability) : 1f,
                verticalSeparationMeters = verticalSeparation,
                mapPosition = new Vector2(item.mapX != 0f ? item.mapX : item.x, item.mapY != 0f ? item.mapY : item.y),
                hasMapPosition = hasMapPosition
            });
        }

        return result;
    }

    private static List<BeaconFingerprintReferencePoint> ConvertBeaconFingerprints(List<LabMapJsonBeaconFingerprint> source)
    {
        List<BeaconFingerprintReferencePoint> result = new List<BeaconFingerprintReferencePoint>();
        if (source == null)
        {
            return result;
        }

        foreach (LabMapJsonBeaconFingerprint item in source.Where(
            item => IsTrainingFingerprint(item) && item.signals != null))
        {
            List<BeaconFingerprintSignal> signals = new List<BeaconFingerprintSignal>();
            foreach (LabMapJsonFingerprintSignal signal in item.signals.Where(signal => signal != null && signal.meanRssi < 0f))
            {
                signals.Add(new BeaconFingerprintSignal
                {
                    beaconId = BeaconFingerprintPositioning.BuildBeaconId(
                        signal.beaconId, signal.uuid, signal.proximityUuid, signal.major, signal.minor),
                    uuid = signal.uuid,
                    proximityUuid = signal.proximityUuid,
                    major = signal.major,
                    minor = signal.minor,
                    meanRssi = signal.meanRssi,
                    medianRssi = signal.medianRssi < 0f ? signal.medianRssi : signal.meanRssi,
                    standardDeviation = signal.standardDeviation > 0f ? signal.standardDeviation : 4f,
                    sampleCount = Mathf.Max(0, signal.sampleCount)
                });
            }

            if (signals.Count > 0)
            {
                result.Add(new BeaconFingerprintReferencePoint
                {
                    id = item.id,
                    displayName = FirstNonEmpty(item.displayName, item.label),
                    mapPosition = new Vector2(item.mapX != 0f ? item.mapX : item.x, item.mapY != 0f ? item.mapY : item.y),
                    signals = signals
                });
            }
        }

        return result;
    }

    private static bool IsTrainingFingerprint(LabMapJsonBeaconFingerprint item)
    {
        if (item == null ||
            (!string.IsNullOrWhiteSpace(item.id) &&
             item.id.StartsWith("validation_", StringComparison.OrdinalIgnoreCase)) ||
            !string.IsNullOrWhiteSpace(item.sourceValidationSessionId) ||
            item.mustNotBeUsedForTraining)
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(item.datasetRole) ||
            string.Equals(item.datasetRole, "training", StringComparison.OrdinalIgnoreCase);
    }

    private static List<LabNode> BuildNavigationNodes(LabMapJsonRoot root, Vector2 mapSize)
    {
        List<LabNode> nodes = new List<LabNode>();
        if (root == null)
        {
            return nodes;
        }

        if (root.doors != null)
        {
            foreach (LabMapJsonDoor door in root.doors.Where(IsUsableExit))
            {
                Vector2 position = DoorInteriorPosition(door, mapSize);
                nodes.Add(Node(door.id, EnglishDoorName(door), door.label, LabNodeType.Exit, position));
            }
        }

        if (root.safetyFacilities != null)
        {
            foreach (LabMapJsonSafetyFacility facility in root.safetyFacilities.Where(item => item != null))
            {
                LabNodeType nodeType = facility.type == "first_aid" ? LabNodeType.FirstAidKit : LabNodeType.FireExtinguisher;
                nodes.Add(Node(facility.id, ToEnglishLabel(facility.id, facility.label), facility.label, nodeType, new Vector2(facility.x, facility.y)));
            }
        }

        AddMockLocation(nodes, "mock_exit_1_area", "Exit 1 Area", "安全出口一区域", 6.1f, 1.6f, mapSize);
        AddMockLocation(nodes, "mock_exit_2_area", "Exit 2 Area", "安全出口二区域", 15.4f, 1.6f, mapSize);
        AddMockLocation(nodes, "mock_left_work_area", "Left Work Area", "左侧工位区", 3.2f, 6.0f, mapSize);
        AddMockLocation(nodes, "mock_cnc_area", "CNC Area", "数控加工区", 6.9f, 12.4f, mapSize);
        AddMockLocation(nodes, "mock_center_area", "Central Area", "中部通道区", 9.8f, 8.3f, mapSize);
        AddMockLocation(nodes, "mock_right_facility_area", "Right Emergency Facility Area", "右侧应急设施区", 18.0f, 11.0f, mapSize);

        return nodes;
    }

    private static List<EmergencyPoint> BuildEmergencyPoints(LabMapJsonRoot root, List<LabNode> nodes)
    {
        List<EmergencyPoint> points = new List<EmergencyPoint>();
        if (root == null)
        {
            return points;
        }

        if (root.doors != null)
        {
            foreach (LabMapJsonDoor door in root.doors.Where(IsUsableExit))
            {
                points.Add(new EmergencyPoint
                {
                    id = door.id,
                    pointType = EmergencyPointType.Exit,
                    nodeId = door.id,
                    displayNameEN = EnglishDoorName(door),
                    displayNameCN = door.label,
                    descriptionEN = "Verified emergency exit from the measured lab map.",
                    descriptionCN = "来自实测实验室地图的确认安全出口。",
                    locationEN = "On the lower wall of the main lab.",
                    locationCN = "位于主实验室下边墙体。",
                    usageGuideEN = "Follow the planned route and evacuate in order.",
                    usageGuideCN = "沿规划路线有序撤离，请勿奔跑或逆行。"
                });
            }
        }

        if (root.safetyFacilities != null)
        {
            foreach (LabMapJsonSafetyFacility facility in root.safetyFacilities.Where(item => item != null))
            {
                bool firstAid = facility.type == "first_aid";
                points.Add(new EmergencyPoint
                {
                    id = facility.id,
                    pointType = firstAid ? EmergencyPointType.FirstAidKit : EmergencyPointType.FireExtinguisher,
                    nodeId = facility.id,
                    displayNameEN = ToEnglishLabel(facility.id, facility.label),
                    displayNameCN = facility.label,
                    descriptionEN = firstAid ? "First-aid supply point from the measured lab map." : "Fire extinguisher point from the measured lab map.",
                    descriptionCN = firstAid ? "来自实测实验室地图的急救用品点位。" : "来自实测实验室地图的灭火器点位。",
                    locationEN = $"Map coordinate ({facility.x:0.##}, {facility.y:0.##}) m.",
                    locationCN = $"地图坐标（{facility.x:0.##}, {facility.y:0.##}）米。",
                    usageGuideEN = firstAid ? "Call for assistance and use supplies according to trained procedures." : "Use only when safe. Pull the pin, aim at the base, squeeze and sweep.",
                    usageGuideCN = firstAid ? "先呼叫支援，并按照受训流程使用急救用品。" : "仅在确保安全时使用。拔出保险销，对准火焰根部，压下手柄并左右扫射。"
                });
            }
        }

        return points.Where(point => nodes.Any(node => node.id == point.nodeId)).ToList();
    }

    private static bool IsUsableExit(LabMapJsonDoor door)
    {
        return door != null && !string.IsNullOrWhiteSpace(door.id) && door.id.StartsWith("safety_exit", StringComparison.OrdinalIgnoreCase) && door.width > 0f;
    }

    private static Vector2 DoorInteriorPosition(LabMapJsonDoor door, Vector2 mapSize)
    {
        float x = door.x + door.width * 0.5f;
        float y = door.y;
        if (door.wall == "bottom")
        {
            y = Mathf.Max(0.45f, y + 0.45f);
        }
        else if (door.wall == "top")
        {
            y = mapSize.y - 0.45f;
        }

        return new Vector2(Mathf.Clamp(x, 0.1f, mapSize.x - 0.1f), Mathf.Clamp(y, 0.1f, mapSize.y - 0.1f));
    }

    private static void AddMockLocation(List<LabNode> nodes, string id, string english, string chinese, float x, float y, Vector2 mapSize)
    {
        nodes.Add(Node(id, english, chinese, LabNodeType.MockLocation, new Vector2(Mathf.Clamp(x, 0.1f, mapSize.x - 0.1f), Mathf.Clamp(y, 0.1f, mapSize.y - 0.1f))));
    }

    private static LabNode Node(string id, string english, string chinese, LabNodeType type, Vector2 position)
    {
        return new LabNode
        {
            id = id,
            displayNameEN = english,
            displayNameCN = chinese,
            nodeType = type,
            mapPosition = position,
            descriptionEN = english,
            descriptionCN = chinese,
            isWalkable = true
        };
    }

    private static string EnglishDoorName(LabMapJsonDoor door)
    {
        if (door == null) return "Emergency Exit";
        if (door.id == "safety_exit_1") return "Emergency Exit 1";
        if (door.id == "safety_exit_2") return "Emergency Exit 2";
        return ToEnglishLabel(door.id, door.label);
    }

    private static string ToEnglishLabel(string id, string fallback)
    {
        if (!string.IsNullOrWhiteSpace(id) && EnglishLabels.TryGetValue(id, out string label))
        {
            return label;
        }

        if (string.IsNullOrWhiteSpace(id))
        {
            return string.IsNullOrWhiteSpace(fallback) ? "Map Item" : fallback;
        }

        string[] words = id.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
        return string.Join(" ", words.Select(word => char.ToUpperInvariant(word[0]) + word.Substring(1)));
    }

    private static string BuildBeaconKey(LabMapJsonBeaconAnchor item)
    {
        if (item == null)
        {
            return string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(item.beaconId))
        {
            return item.beaconId.Trim().ToLowerInvariant();
        }

        string uuid = !string.IsNullOrWhiteSpace(item.uuid) ? item.uuid : item.proximityUuid;
        if (string.IsNullOrWhiteSpace(uuid))
        {
            return string.Empty;
        }

        return $"{uuid}-{item.major}-{item.minor}".Trim().ToLowerInvariant();
    }

    private static string FirstNonEmpty(params string[] values)
    {
        if (values == null)
        {
            return string.Empty;
        }

        foreach (string value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return string.Empty;
    }

    [Serializable]
    private class LabMapJsonRoot
    {
        public string mapId;
        public LabMapJsonCoordinateSystem coordinateSystem;
        public LabMapJsonMapSize mapSize;
        public LabMapJsonWalkability walkability;
        public List<LabMapJsonDoor> doors;
        public List<LabMapJsonObstacle> obstacles;
        public List<LabMapJsonSafetyFacility> safetyFacilities;
        public List<LabMapJsonBeaconAnchor> beaconAnchors;
        public List<LabMapJsonBeaconFingerprint> beaconFingerprints;
    }

    [Serializable]
    private class LabMapJsonCoordinateSystem
    {
        public float mapNorthYawOffsetDegrees;
    }

    [Serializable]
    private class LabMapJsonMapSize
    {
        public float width;
        public float measuredWidth;
        public float height;
    }

    [Serializable]
    private class LabMapJsonWalkability
    {
        public float humanClearanceRadius;
        public float minimumWalkableGap;
        public float gridCellSize;
    }

    [Serializable]
    private class LabMapJsonDoor
    {
        public string id;
        public string label;
        public string wall;
        public float x;
        public float y;
        public float width;
    }

    [Serializable]
    private class LabMapJsonObstacle
    {
        public string id;
        public string label;
        public string type;
        public float x;
        public float y;
        public float width;
        public float height;
        public float navigationClearance;
    }

    [Serializable]
    private class LabMapJsonSafetyFacility
    {
        public string id;
        public string label;
        public string type;
        public float x;
        public float y;
    }

    [Serializable]
    private class LabMapJsonBeaconAnchor
    {
        public string beaconId;
        public string uuid;
        public string proximityUuid;
        public int major;
        public int minor;
        public string nodeId;
        public string label;
        public string labelEN;
        public string labelCN;
        public string displayNameEN;
        public string displayNameCN;
        public float referenceRssiAtOneMeter = -59f;
        public float pathLossExponent = 2.2f;
        public float signalReliability = 1f;
        public float proximityReliability = 1f;
        public float installationHeightMeters;
        public float receiverHeightMeters;
        public float verticalSeparationMeters;
        public float x;
        public float y;
        public float mapX;
        public float mapY;
        public bool hasMapPosition;
    }

    [Serializable]
    private class LabMapJsonBeaconFingerprint
    {
        public string id;
        public string label;
        public string displayName;
        public float x;
        public float y;
        public float mapX;
        public float mapY;
        public string datasetRole;
        public string sourceValidationSessionId;
        public bool mustNotBeUsedForTraining;
        public List<LabMapJsonFingerprintSignal> signals;
    }

    [Serializable]
    private class LabMapJsonFingerprintSignal
    {
        public string beaconId;
        public string uuid;
        public string proximityUuid;
        public int major;
        public int minor;
        public float meanRssi;
        public float medianRssi;
        public float standardDeviation;
        public int sampleCount;
    }
}
