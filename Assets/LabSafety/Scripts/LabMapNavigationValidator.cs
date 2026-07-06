using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class LabMapNavigationValidator
{
    public static LabMapNavigationValidationReport ValidateMeasuredMap()
    {
        return Validate(LabMapJsonLoader.LoadDefaultMap());
    }

    public static LabMapNavigationValidationReport Validate(LabMapData mapData)
    {
        LabMapNavigationValidationReport report = new LabMapNavigationValidationReport();
        if (mapData == null)
        {
            report.Fail("Measured map could not be loaded.");
            return report;
        }

        ValidateMapContent(mapData, report);
        ValidateRoutes(mapData, report);
        ValidateBeaconLocalization(mapData, report);
        return report;
    }

    private static void ValidateMapContent(LabMapData mapData, LabMapNavigationValidationReport report)
    {
        if (mapData.mapSize.x < 19f || mapData.mapSize.y < 15f)
        {
            report.Fail($"Unexpected map size: {mapData.mapSize.x:0.##} x {mapData.mapSize.y:0.##}m.");
        }

        int exitCount = mapData.emergencyPoints.Count(point => point.pointType == EmergencyPointType.Exit);
        int extinguisherCount = mapData.emergencyPoints.Count(point => point.pointType == EmergencyPointType.FireExtinguisher);
        int firstAidCount = mapData.emergencyPoints.Count(point => point.pointType == EmergencyPointType.FirstAidKit);
        int mockLocationCount = mapData.nodes.Count(node => node.nodeType == LabNodeType.MockLocation);
        IReadOnlyList<FacilityData> facilities = FacilityManager.BuildFacilities(mapData);

        Require(report, exitCount >= 2, $"Expected at least 2 exits, found {exitCount}.");
        Require(report, extinguisherCount >= 2, $"Expected at least 2 fire extinguishers, found {extinguisherCount}.");
        Require(report, firstAidCount >= 1, $"Expected at least 1 first-aid point, found {firstAidCount}.");
        Require(report, mapData.obstacles.Count >= 30, $"Expected at least 30 measured obstacles, found {mapData.obstacles.Count}.");
        Require(report, mockLocationCount >= 4, $"Expected mock/manual localization nodes, found {mockLocationCount}.");
        Require(report, facilities.Count == mapData.emergencyPoints.Count,
            $"Facility index mismatch: expected {mapData.emergencyPoints.Count}, built {facilities.Count}.");

        foreach (EmergencyPoint point in mapData.emergencyPoints)
        {
            LabNode node = mapData.GetNode(point.nodeId);
            Require(report, node != null, $"Emergency point {point.id} has no matching node {point.nodeId}.");
            Require(report, !string.IsNullOrWhiteSpace(point.displayNameEN) && !string.IsNullOrWhiteSpace(point.displayNameCN),
                $"Emergency point {point.id} is missing bilingual labels.");
        }

        foreach (MapObstacle obstacle in mapData.obstacles)
        {
            Require(report, !string.IsNullOrWhiteSpace(obstacle.displayNameEN) && !string.IsNullOrWhiteSpace(obstacle.displayNameCN),
                $"Obstacle {obstacle.id} is missing bilingual labels.");
        }

        foreach (FacilityData facility in facilities)
        {
            Require(report, !string.IsNullOrWhiteSpace(facility.displayNameEN) && !string.IsNullOrWhiteSpace(facility.displayNameCN),
                $"Facility {facility.id} is missing bilingual labels.");
            Require(report, mapData.GetNode(facility.nodeId) != null,
                $"Facility {facility.id} points to missing node {facility.nodeId}.");
        }
    }

    private static void ValidateRoutes(LabMapData mapData, LabMapNavigationValidationReport report)
    {
        PathfindingService pathfinding = new PathfindingService(mapData);
        LabNode[] starts = mapData.nodes
            .Where(node => node != null && node.nodeType == LabNodeType.MockLocation)
            .ToArray();

        foreach (LabNode start in starts)
        {
            ValidateRouteFromStart(pathfinding, start, new[] { EmergencyPointType.Exit }, "exit", report);
            ValidateRouteFromStart(pathfinding, start, new[] { EmergencyPointType.FireExtinguisher }, "fire extinguisher", report);
            ValidateRouteFromStart(pathfinding, start, new[] { EmergencyPointType.FirstAidKit }, "first aid", report);
        }
    }

    private static void ValidateBeaconLocalization(LabMapData mapData, LabMapNavigationValidationReport report)
    {
        LabNode[] mockLocations = mapData.nodes
            .Where(node => node != null && node.nodeType == LabNodeType.MockLocation)
            .ToArray();
        if (mockLocations.Length == 0)
        {
            report.Fail("No mock locations available for beacon validation.");
            return;
        }

        GameObject validationObject = new GameObject("Beacon Localization Validation");
        try
        {
            BeaconLocalizationBridge bridge = validationObject.AddComponent<BeaconLocalizationBridge>();
            bridge.mapData = mapData;
            bridge.autoRegisterMockNodeAnchors = true;
            int addedAnchors = bridge.EnsureDefaultBeaconAnchors();
            Require(report, bridge.beaconAnchors.Count >= mockLocations.Length,
                $"Expected at least {mockLocations.Length} mock beacon anchors, found {bridge.beaconAnchors.Count}.");

            LabNode primary = mockLocations.FirstOrDefault(node => node.id == "mock_center_area") ?? mockLocations[0];
            LabNode secondary = mockLocations.FirstOrDefault(node => node.id != primary.id) ?? primary;
            BeaconSignalReading[] readings =
            {
                new BeaconSignalReading { beaconId = bridge.mockBeaconIdPrefix + primary.id, rssi = -48f, confidence = 1f },
                new BeaconSignalReading { beaconId = bridge.mockBeaconIdPrefix + secondary.id, rssi = -72f, confidence = 0.65f }
            };

            if (!bridge.TryBuildEstimateFromReadings(readings, out BeaconLocalizationEstimate estimate))
            {
                report.Fail("Beacon RSSI estimate could not be built from mock beacon readings.");
                return;
            }

            Require(report, estimate.hasMapPosition, "Beacon RSSI estimate did not produce a map position.");
            Require(report, !string.IsNullOrWhiteSpace(estimate.strongestBeaconId), "Beacon RSSI estimate did not record the strongest beacon.");
            Require(report, estimate.confidence > 0.35f, $"Beacon RSSI estimate confidence is too low: {estimate.confidence:0.00}.");
            Require(report, estimate.mapPosition.x >= 0f && estimate.mapPosition.x <= mapData.mapSize.x &&
                            estimate.mapPosition.y >= 0f && estimate.mapPosition.y <= mapData.mapSize.y,
                $"Beacon RSSI estimate is outside map bounds: ({estimate.mapPosition.x:0.00}, {estimate.mapPosition.y:0.00}).");
            report.Pass($"Beacon RSSI mock estimate: {addedAnchors} anchors seeded, strongest {estimate.strongestBeaconId}, confidence {estimate.confidence:0.00}.");
        }
        finally
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(validationObject);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(validationObject);
            }
        }
    }

    private static void ValidateRouteFromStart(PathfindingService pathfinding, LabNode start, EmergencyPointType[] targetTypes, string targetName, LabMapNavigationValidationReport report)
    {
        if (!pathfinding.TryGetNearestReachablePath(start.mapPosition, targetTypes, out List<LabNode> path, out EmergencyPoint target))
        {
            report.Fail($"No route from {start.id} to nearest {targetName}.");
            return;
        }

        Require(report, target != null, $"Route from {start.id} to {targetName} did not produce a target.");
        Require(report, path.Count >= 2, $"Route from {start.id} to {targetName} is too short.");
        Require(report, pathfinding.CalculatePathDistance(path) > 0.1f, $"Route from {start.id} to {targetName} has no meaningful distance.");

        for (int i = 1; i < path.Count; i++)
        {
            ValidateSegmentWalkability(pathfinding, path[i - 1].mapPosition, path[i].mapPosition, start.id, targetName, report);
        }

        report.Pass($"Route {start.id} -> {target?.id ?? targetName}: {path.Count} points, {pathfinding.CalculatePathDistance(path):0.0}m.");
    }

    private static void ValidateSegmentWalkability(PathfindingService pathfinding, Vector2 from, Vector2 to, string startId, string targetName, LabMapNavigationValidationReport report)
    {
        float distance = Vector2.Distance(from, to);
        int samples = Mathf.Max(1, Mathf.CeilToInt(distance / 0.18f));
        for (int i = 0; i <= samples; i++)
        {
            Vector2 point = Vector2.Lerp(from, to, i / (float)samples);
            if (!pathfinding.IsMapPositionWalkable(point))
            {
                report.Fail($"Route from {startId} to {targetName} crosses a blocked area near ({point.x:0.00}, {point.y:0.00}).");
                return;
            }
        }
    }

    private static void Require(LabMapNavigationValidationReport report, bool condition, string failure)
    {
        if (!condition)
        {
            report.Fail(failure);
        }
    }
}

[Serializable]
public class LabMapNavigationValidationReport
{
    public readonly List<string> passedChecks = new List<string>();
    public readonly List<string> errors = new List<string>();

    public bool IsValid => errors.Count == 0;

    public void Pass(string message)
    {
        passedChecks.Add(message);
    }

    public void Fail(string message)
    {
        errors.Add(message);
    }

    public string ToSummary()
    {
        string summary = IsValid
            ? $"Measured map navigation validation passed ({passedChecks.Count} route checks)."
            : $"Measured map navigation validation failed ({errors.Count} issue(s)).";
        if (errors.Count == 0)
        {
            return summary;
        }

        return summary + "\n" + string.Join("\n", errors);
    }
}
