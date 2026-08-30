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
        ValidateBeaconAnchorJsonParsing(report);
        ValidateRoutes(mapData, report);
        ValidateWalkableProjection(mapData, report);
        ValidateDynamicHazardRerouting(mapData, report);
        ValidateBeaconLocalization(mapData, report);
        ValidateMixedBeaconCalibration(mapData, report);
        ValidateFingerprintPositioning(report);
        ValidateCalibrationStatistics(report);
        ValidateGroundRouteGeometry(report);
        return report;
    }

    private static void ValidateGroundRouteGeometry(LabMapNavigationValidationReport report)
    {
        Vector3 mapLocal = GroundRouteMeshBuilder.MapDeltaToMapLocal(new Vector2(2f, 4f), 2f);
        Require(report, Vector3.Distance(mapLocal, new Vector3(1f, 0f, 2f)) < 0.001f,
            "Ground route map coordinates must not rotate with the camera heading.");

        List<Vector3> rightAnglePath = new List<Vector3>
        {
            Vector3.zero,
            new Vector3(0f, 0f, 2f),
            new Vector3(2f, 0f, 2f)
        };
        List<Vector3> rounded = GroundRouteMeshBuilder.RoundCorners(rightAnglePath, 0.35f, 5);
        Require(report, rounded.Count > rightAnglePath.Count,
            "Ground route right-angle corners must be expanded into a rounded curve.");
        Require(report, Vector3.Distance(rounded[0], rightAnglePath[0]) < 0.001f &&
            Vector3.Distance(rounded[rounded.Count - 1], rightAnglePath[rightAnglePath.Count - 1]) < 0.001f,
            "Ground route rounding must preserve route endpoints.");

        Mesh ribbon = GroundRouteMeshBuilder.BuildRibbon(rounded, 0.56f);
        Require(report, ribbon.vertexCount == rounded.Count * 2,
            "Ground route ribbon must keep a stable world-space width along the rounded path.");
        UnityEngine.Object.DestroyImmediate(ribbon);
    }

    private static void ValidateMapContent(LabMapData mapData, LabMapNavigationValidationReport report)
    {
        int errorsBefore = report.errors.Count;
        if (mapData.mapSize.x < 19f || mapData.mapSize.y < 15f)
        {
            report.Fail($"Unexpected map size: {mapData.mapSize.x:0.##} x {mapData.mapSize.y:0.##}m.");
        }

        int exitCount = mapData.emergencyPoints.Count(point => point.pointType == EmergencyPointType.Exit);
        int extinguisherCount = mapData.emergencyPoints.Count(point => point.pointType == EmergencyPointType.FireExtinguisher);
        int firstAidCount = mapData.emergencyPoints.Count(point => point.pointType == EmergencyPointType.FirstAidKit);
        int mockLocationCount = mapData.nodes.Count(node => node.nodeType == LabNodeType.MockLocation);
        IReadOnlyList<FacilityData> facilities = FacilityManager.BuildFacilities(mapData);
        string beaconOneKey = "01122334-4556-6778-899a-abbccddeeff0-256-1024";
        string beaconTwoKey = "01122334-4556-6778-899a-abbccddeeff0-10008-35607";
        string beaconThreeKey = "01122334-4556-6778-899a-abbccddeeff0-1800-1286";
        string beaconFourKey = "01122334-4556-6778-899a-abbccddeeff0-1800-1287";
        string beaconFiveKey = "01122334-4556-6778-899a-abbccddeeff0-10008-43504";
        string beaconSixKey = "01122334-4556-6778-899a-abbccddeeff0-10008-43160";

        Require(report, exitCount >= 2, $"Expected at least 2 exits, found {exitCount}.");
        Require(report, extinguisherCount >= 2, $"Expected at least 2 fire extinguishers, found {extinguisherCount}.");
        Require(report, firstAidCount >= 1, $"Expected at least 1 first-aid point, found {firstAidCount}.");
        Require(report, mapData.obstacles.Count >= 30, $"Expected at least 30 measured obstacles, found {mapData.obstacles.Count}.");
        Require(report, mockLocationCount >= 4, $"Expected mock/manual localization nodes, found {mockLocationCount}.");
        Require(report, facilities.Count == mapData.emergencyPoints.Count,
            $"Facility index mismatch: expected {mapData.emergencyPoints.Count}, built {facilities.Count}.");
        Require(report, mapData.beaconAnchors != null && mapData.beaconAnchors.Any(anchor => anchor != null && anchor.beaconId == beaconOneKey && anchor.hasMapPosition),
            "Measured map is missing the EW80ECCCD2 iBeacon anchor.");
        Require(report, mapData.beaconAnchors != null && mapData.beaconAnchors.Any(anchor => anchor != null && anchor.beaconId == beaconTwoKey && anchor.hasMapPosition),
            "Measured map is missing the EW80ECCCD3 iBeacon anchor.");
        Require(report, mapData.beaconAnchors != null && mapData.beaconAnchors.Any(anchor => anchor != null && anchor.beaconId == beaconThreeKey && anchor.hasMapPosition),
            "Measured map is missing the RFstar_FA39 iBeacon anchor.");
        Require(report, mapData.beaconAnchors != null && mapData.beaconAnchors.Any(anchor => anchor != null && anchor.beaconId == beaconFourKey && anchor.hasMapPosition),
            "Measured map is missing the RFstar_FA49 iBeacon anchor.");
        Require(report, mapData.beaconAnchors != null && mapData.beaconAnchors.Any(anchor => anchor != null && anchor.beaconId == beaconFiveKey && anchor.hasMapPosition),
            "Measured map is missing the central stair iBeacon anchor 46.");
        Require(report, mapData.beaconAnchors != null && mapData.beaconAnchors.Any(anchor => anchor != null && anchor.beaconId == beaconSixKey && anchor.hasMapPosition),
            "Measured map is missing the central-right aisle iBeacon anchor 52.");
        if (mapData.beaconAnchors != null)
        {
            int uniqueBeaconCount = mapData.beaconAnchors
                .Where(anchor => anchor != null && !string.IsNullOrWhiteSpace(anchor.beaconId))
                .Select(anchor => anchor.beaconId)
                .Distinct()
                .Count();
            Require(report, mapData.beaconAnchors.Count >= 6, $"Expected at least 6 measured beacon anchors, found {mapData.beaconAnchors.Count}.");
            Require(report, uniqueBeaconCount == mapData.beaconAnchors.Count,
                "Measured map beacon anchors must have unique uuid/major/minor identities.");
        }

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

        if (report.errors.Count == errorsBefore)
        {
            report.Pass(
                $"Map content: {mapData.nodes.Count} nodes, {mapData.obstacles.Count} measured obstacles, {exitCount} exits, {extinguisherCount} extinguishers, {firstAidCount} first-aid point(s), {facilities.Count} facilities.",
                LabMapValidationCheckCategory.MapContent);
        }
    }

    private static void ValidateWalkableProjection(LabMapData mapData, LabMapNavigationValidationReport report)
    {
        PathfindingService pathfinding = new PathfindingService(mapData);
        MapObstacle obstacle = mapData.obstacles.FirstOrDefault(item => item != null);
        Vector2 requested = obstacle != null ? obstacle.center : mapData.mapSize * 0.5f;
        if (!pathfinding.TryProjectToNearestWalkablePosition(requested, out Vector2 projected))
        {
            report.Fail("Manual map position projection could not find a walkable point.");
            return;
        }

        Require(report, pathfinding.IsMapPositionWalkable(projected),
            $"Manual map position projection returned a blocked point at ({projected.x:0.00}, {projected.y:0.00}).");
        if (!pathfinding.TryGetNearestReachablePath(requested, new[] { EmergencyPointType.Exit }, out List<LabNode> path, out EmergencyPoint target))
        {
            report.Fail("Route from an off-walkable projected start could not reach an exit.");
            return;
        }

        Require(report, path.Count >= 2, "Route from an off-walkable projected start is too short.");
        Require(report, pathfinding.IsMapPositionWalkable(path[0].mapPosition),
            $"Route from an off-walkable projected start begins on a blocked point at ({path[0].mapPosition.x:0.00}, {path[0].mapPosition.y:0.00}).");
        Require(report, target != null, "Route from an off-walkable projected start did not produce an exit target.");
        report.Pass(
            $"Manual map position projection: ({requested.x:0.00}, {requested.y:0.00}) -> ({projected.x:0.00}, {projected.y:0.00}), exit route {path.Count} points.",
            LabMapValidationCheckCategory.MapContent);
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
            ValidateSpecificFacilityRoutesFromStart(pathfinding, mapData, start, report);
        }

        ValidateRightSideFacilityRoute(pathfinding, report);
        ValidateFirstAidRouteUsesMiddleGap(pathfinding, mapData, report);
    }

    private static void ValidateRightSideFacilityRoute(PathfindingService pathfinding, LabMapNavigationValidationReport report)
    {
        Vector2 rightSideBeaconPosition = new Vector2(18.4f, 12.1f);
        if (!pathfinding.TryGetReachablePathToPoint(rightSideBeaconPosition, "fire_extinguisher_2", out List<LabNode> path, out EmergencyPoint target))
        {
            report.Fail("Right-side beacon position could not route to fire_extinguisher_2.");
            return;
        }

        float distance = pathfinding.CalculatePathDistance(path);
        Require(report, target != null && target.id == "fire_extinguisher_2", "Right-side facility route selected the wrong target.");
        Require(report, distance < 8f, $"Right-side beacon to fire_extinguisher_2 should be a nearby route, got {distance:0.0}m.");
        report.Pass(
            $"Right-side facility route: beacon area -> fire_extinguisher_2 in {distance:0.0}m.",
            LabMapValidationCheckCategory.Route);
    }

    private static void ValidateFirstAidRouteUsesMiddleGap(PathfindingService pathfinding, LabMapData mapData, LabMapNavigationValidationReport report)
    {
        LabNode start = mapData.nodes.FirstOrDefault(node => node != null && node.id == "mock_center_area");
        if (start == null)
        {
            report.Fail("Could not validate first-aid route because mock_center_area is missing.");
            return;
        }

        if (!pathfinding.TryGetReachablePathToPoint(start.mapPosition, "first_aid_1", out List<LabNode> path, out EmergencyPoint target))
        {
            report.Fail("Center area could not route to first_aid_1.");
            return;
        }

        float distance = pathfinding.CalculatePathDistance(path);
        float highestY = path.Max(node => node.mapPosition.y);
        Require(report, target != null && target.id == "first_aid_1", "Center area first-aid route selected the wrong target.");
        Require(report, highestY < 13.1f,
            $"Center-to-first-aid route should use the middle gap below the CNC lathe, but highest waypoint is y={highestY:0.0}m.");
        Require(report, distance < 13f,
            $"Center-to-first-aid route should be a direct indoor route, got {distance:0.0}m.");
        report.Pass(
            $"Center-to-first-aid route uses middle gap: {distance:0.0}m, max y {highestY:0.0}m.",
            LabMapValidationCheckCategory.Route);
    }

    private static void ValidateSpecificFacilityRoutesFromStart(PathfindingService pathfinding, LabMapData mapData, LabNode start, LabMapNavigationValidationReport report)
    {
        if (mapData == null || mapData.emergencyPoints == null)
        {
            return;
        }

        foreach (EmergencyPoint point in mapData.emergencyPoints.Where(point => point != null))
        {
            if (!pathfinding.TryGetReachablePathToPoint(start.mapPosition, point.id, out List<LabNode> path, out EmergencyPoint target))
            {
                report.Fail($"No specific route from {start.id} to {point.id}.");
                continue;
            }

            Require(report, target != null && target.id == point.id, $"Specific route from {start.id} returned the wrong target for {point.id}.");
            Require(report, path.Count >= 2, $"Specific route from {start.id} to {point.id} is too short.");
            Require(report, pathfinding.CalculatePathDistance(path) > 0.1f, $"Specific route from {start.id} to {point.id} has no meaningful distance.");
            ValidateRouteStepGuidance(path, start.mapPosition, true, 0f, start.id, point.DisplayName, report);
            for (int i = 1; i < path.Count; i++)
            {
                ValidateSegmentWalkability(pathfinding, path[i - 1].mapPosition, path[i].mapPosition, start.id, point.DisplayName, report);
            }

            report.Pass(
                $"Specific route {start.id} -> {point.id}: {path.Count} points, {pathfinding.CalculatePathDistance(path):0.0}m.",
                LabMapValidationCheckCategory.Route);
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

        LabNode primary = mockLocations.FirstOrDefault(node => node.id == "mock_center_area") ?? mockLocations[0];
        LabNode secondary = mockLocations.FirstOrDefault(node => node.id != primary.id) ?? primary;
        string mapBeaconUuid = "FDA50693-A4E2-4FB1-AFCF-C6EB07647826";
        EnsureValidationMapBeaconAnchor(mapData, mapBeaconUuid, 2001, 1, primary.mapPosition);

        GameObject validationObject = new GameObject("Beacon Localization Validation");
        try
        {
            BeaconLocalizationBridge bridge = validationObject.AddComponent<BeaconLocalizationBridge>();
            bridge.mapData = mapData;
            bridge.autoRegisterMockNodeAnchors = true;
            int addedAnchors = bridge.EnsureDefaultBeaconAnchors();
            Require(report, bridge.beaconAnchors.Count >= mockLocations.Length,
                $"Expected at least {mockLocations.Length} mock beacon anchors, found {bridge.beaconAnchors.Count}.");
            string mapBeaconKey = (mapBeaconUuid + "-2001-1").ToLowerInvariant();
            Require(report, bridge.beaconAnchors.Any(anchor => anchor != null && anchor.beaconId == mapBeaconKey),
                "Map JSON beacon anchor was not auto-registered.");
            ValidateMapBeaconRegistrationWithoutMockAnchors(mapData, mapBeaconUuid, report);

            BeaconSignalReading[] readings =
            {
                new BeaconSignalReading { beaconId = bridge.mockBeaconIdPrefix + primary.id, rssi = -48f, confidence = 1f },
                new BeaconSignalReading { beaconId = bridge.mockBeaconIdPrefix + secondary.id, rssi = -72f, confidence = 0.65f }
            };

            if (!TryBuildStableBeaconEstimate(bridge, readings, out BeaconLocalizationEstimate estimate))
            {
                report.Fail("Beacon RSSI estimate could not be built from mock beacon readings.");
                return;
            }

            Require(report, estimate.hasMapPosition, "Beacon RSSI estimate did not produce a map position.");
            Require(report, !string.IsNullOrWhiteSpace(estimate.strongestBeaconId), "Beacon RSSI estimate did not record the strongest beacon.");
            Require(report, estimate.confidence > 0.35f, $"Beacon RSSI estimate confidence is too low: {estimate.confidence:0.00}.");
            if (!TryBuildStableBeaconEstimate(bridge, new[]
                {
                    new BeaconSignalReading { uuid = mapBeaconUuid, major = 2001, minor = 1, rssi = -45f, confidence = 1f }
                }, out BeaconLocalizationEstimate mapAnchorEstimate))
            {
                report.Fail("Map-data beacon anchor estimate could not be built.");
                return;
            }

            Require(report, mapAnchorEstimate.hasMapPosition, "Map-data beacon anchor did not produce a map position.");
            Require(report, estimate.mapPosition.x >= 0f && estimate.mapPosition.x <= mapData.mapSize.x &&
                            estimate.mapPosition.y >= 0f && estimate.mapPosition.y <= mapData.mapSize.y,
                $"Beacon RSSI estimate is outside map bounds: ({estimate.mapPosition.x:0.00}, {estimate.mapPosition.y:0.00}).");
            string jsonPayload = "{\"readings\":[" +
                "{\"beaconId\":\"" + bridge.mockBeaconIdPrefix + primary.id + "\",\"rssi\":-50,\"confidence\":1.0}," +
                "{\"beaconId\":\"" + bridge.mockBeaconIdPrefix + secondary.id + "\",\"rssi\":-73,\"confidence\":0.6}" +
                "]}";
            if (!bridge.ApplyBeaconJsonPayload(jsonPayload))
            {
                report.Fail("Beacon JSON payload could not be applied.");
                return;
            }

            Require(report, bridge.lastEstimate.hasMapPosition, "Beacon JSON payload did not produce a map position.");
            Require(report, !string.IsNullOrWhiteSpace(bridge.lastEstimate.strongestBeaconId), "Beacon JSON payload did not record the strongest beacon.");
            string mapPositionPayload = "{\"hasMapPosition\":true,\"mapX\":" + primary.mapPosition.x.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                ",\"mapY\":" + primary.mapPosition.y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                ",\"confidence\":0.8,\"source\":\"Beacon Visual Fusion\"}";
            if (!bridge.ApplyBeaconJsonPayload(mapPositionPayload))
            {
                report.Fail("Beacon JSON map-position payload could not be applied.");
                return;
            }

            Require(report, bridge.lastEstimate.hasMapPosition, "Beacon JSON map-position payload did not produce a map position.");
            Require(report, bridge.lastEstimate.source == "Beacon Visual Fusion", "Beacon JSON map-position payload did not preserve the source label.");
            string ibeaconUuid = "FDA50693-A4E2-4FB1-AFCF-C6EB07647825";
            bridge.RegisterBeaconAnchor(ibeaconUuid, 1001, 1, primary.id);
            string ibeaconPayload = "{\"readings\":[" +
                "{\"uuid\":\"" + ibeaconUuid + "\",\"major\":1001,\"minor\":1,\"rssi\":-49,\"confidence\":0.95}" +
                "]}";
            if (!ApplyStableBeaconJsonPayload(bridge, ibeaconPayload))
            {
                report.Fail("Beacon JSON iBeacon uuid/major/minor payload could not be applied.");
                return;
            }

            Require(report, bridge.lastEstimate.hasMapPosition || bridge.lastEstimate.nodeId == primary.id,
                "Beacon JSON iBeacon payload did not resolve the registered anchor.");

            string runtimeAnchorPayload = "{\"anchors\":[" +
                "{\"beaconId\":\"Runtime-Beacon-A\",\"displayNameEN\":\"Runtime Exit Beacon\",\"displayNameCN\":\"运行时出口信标\",\"mapX\":" + primary.mapPosition.x.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                ",\"mapY\":" + primary.mapPosition.y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ",\"hasMapPosition\":true}" +
                "],\"readings\":[{\"beaconId\":\"Runtime-Beacon-A\",\"rssi\":-44,\"confidence\":1.0}]}";
            if (!ApplyStableBeaconJsonPayload(bridge, runtimeAnchorPayload))
            {
                report.Fail("Beacon JSON runtime anchor payload could not be applied.");
                return;
            }

            BeaconAnchorDefinition runtimeAnchor = bridge.beaconAnchors.FirstOrDefault(anchor => anchor != null && anchor.beaconId == "runtime-beacon-a");
            Require(report, runtimeAnchor != null && runtimeAnchor.displayNameEN == "Runtime Exit Beacon" && runtimeAnchor.displayNameCN == "运行时出口信标",
                "Beacon JSON runtime anchor display names were not preserved.");
            Require(report, bridge.lastEstimate.hasMapPosition && !string.IsNullOrWhiteSpace(bridge.lastEstimate.strongestBeaconId),
                "Beacon JSON runtime anchor did not produce a map-position estimate.");
            report.Pass(
                $"Beacon RSSI mock estimate and JSON payload: {addedAnchors} anchors seeded, strongest {estimate.strongestBeaconId}, confidence {estimate.confidence:0.00}.",
                LabMapValidationCheckCategory.BeaconLocalization);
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

    private static void ValidateMapBeaconRegistrationWithoutMockAnchors(LabMapData mapData, string mapBeaconUuid, LabMapNavigationValidationReport report)
    {
        GameObject validationObject = new GameObject("Map Beacon Registration Without Mock Anchors");
        try
        {
            BeaconLocalizationBridge bridge = validationObject.AddComponent<BeaconLocalizationBridge>();
            bridge.mapData = mapData;
            bridge.autoRegisterMockNodeAnchors = false;
            int addedAnchors = bridge.EnsureDefaultBeaconAnchors();
            string mapBeaconKey = (mapBeaconUuid + "-2001-1").ToLowerInvariant();
            Require(report, addedAnchors >= 1, "Map beacon anchor registration added no anchors when mock anchors were disabled.");
            Require(report, bridge.beaconAnchors.Any(anchor => anchor != null && anchor.beaconId == mapBeaconKey),
                "Map beacon anchor did not register when mock anchors were disabled.");
            if (!TryBuildStableBeaconEstimate(bridge, new[]
                {
                    new BeaconSignalReading { uuid = mapBeaconUuid, major = 2001, minor = 1, rssi = -46f, confidence = 1f }
                }, out BeaconLocalizationEstimate estimate))
            {
                report.Fail("Map beacon reading could not resolve when mock anchors were disabled.");
                return;
            }

            Require(report, estimate.hasMapPosition, "Map beacon reading did not produce a map position when mock anchors were disabled.");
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

    private static void ValidateMixedBeaconCalibration(LabMapData mapData, LabMapNavigationValidationReport report)
    {
        const string uuid = "01122334-4556-6778-899A-ABBCCDDEEFF0";
        string d2Key = (uuid + "-256-1024").ToLowerInvariant();
        string d3Key = (uuid + "-10008-35607").ToLowerInvariant();
        string fa39Key = (uuid + "-1800-1286").ToLowerInvariant();
        string fa49Key = (uuid + "-1800-1287").ToLowerInvariant();
        string beacon46Key = (uuid + "-10008-43504").ToLowerInvariant();
        string beacon52Key = (uuid + "-10008-43160").ToLowerInvariant();
        BeaconAnchorDefinition d2Anchor = mapData.beaconAnchors.FirstOrDefault(anchor => anchor != null && anchor.beaconId == d2Key);
        BeaconAnchorDefinition d3Anchor = mapData.beaconAnchors.FirstOrDefault(anchor => anchor != null && anchor.beaconId == d3Key);
        BeaconAnchorDefinition fa39Anchor = mapData.beaconAnchors.FirstOrDefault(anchor => anchor != null && anchor.beaconId == fa39Key);
        BeaconAnchorDefinition fa49Anchor = mapData.beaconAnchors.FirstOrDefault(anchor => anchor != null && anchor.beaconId == fa49Key);
        BeaconAnchorDefinition beacon46Anchor = mapData.beaconAnchors.FirstOrDefault(anchor => anchor != null && anchor.beaconId == beacon46Key);
        BeaconAnchorDefinition beacon52Anchor = mapData.beaconAnchors.FirstOrDefault(anchor => anchor != null && anchor.beaconId == beacon52Key);
        Require(report, d2Anchor != null && Mathf.Abs(d2Anchor.referenceRssiAtOneMeter + 64f) < 0.01f &&
            Mathf.Abs(d2Anchor.pathLossExponent - 1.5f) < 0.01f,
            "EW80 D2 must use its measured -64 dBm / 1.50 calibration.");
        Require(report, d3Anchor != null && Mathf.Abs(d3Anchor.referenceRssiAtOneMeter + 61f) < 0.01f &&
            Mathf.Abs(d3Anchor.pathLossExponent - 1.8f) < 0.01f && d3Anchor.signalReliability <= 0.3f &&
            d3Anchor.proximityReliability >= 0.8f,
            "EW80 D3 must use conservative weighting for its low-distance-separation calibration.");
        Require(report, d3Anchor != null && Vector2.Distance(d3Anchor.mapPosition, new Vector2(18.4f, 11.04f)) < 0.01f,
            "EW80 D3 must use its corrected installed map position (18.40, 11.04).");
        Require(report, fa39Anchor != null && Mathf.Abs(fa39Anchor.referenceRssiAtOneMeter + 69f) < 0.01f &&
            Mathf.Abs(fa39Anchor.pathLossExponent - 1.75f) < 0.01f,
            "RFstar FA39 must use its measured -69 dBm / 1.75 calibration.");
        Require(report, fa49Anchor != null && Mathf.Abs(fa49Anchor.referenceRssiAtOneMeter + 64f) < 0.01f &&
            Mathf.Abs(fa49Anchor.pathLossExponent - 1.55f) < 0.01f,
            "RFstar FA49 must use its measured -64 dBm / 1.55 calibration.");
        Require(report, beacon46Anchor != null && Vector2.Distance(beacon46Anchor.mapPosition, new Vector2(8f, 4.95f)) < 0.01f,
            "Beacon 46 must use its installed map position (8.00, 4.95).");
        Require(report, beacon52Anchor != null && Vector2.Distance(beacon52Anchor.mapPosition, new Vector2(14.69f, 6.65f)) < 0.01f,
            "Beacon 52 must use its installed map position (14.69, 6.65).");
        Require(report, beacon52Anchor != null && Mathf.Abs(beacon52Anchor.referenceRssiAtOneMeter + 66f) < 0.01f,
            "Beacon 52 must use its measured -66 dBm calibration.");
        Require(report, d2Anchor != null && Mathf.Abs(d2Anchor.verticalSeparationMeters - 0.30f) < 0.01f,
            "EW80 D2 must derive a 0.30 m receiver-height separation.");
        Require(report, d3Anchor != null && Mathf.Abs(d3Anchor.verticalSeparationMeters - 1.05f) < 0.01f,
            "EW80 D3 must derive a 1.05 m receiver-height separation.");
        Require(report, fa39Anchor != null && Mathf.Abs(fa39Anchor.verticalSeparationMeters - 0.55f) < 0.01f,
            "RFstar FA39 must derive a 0.55 m receiver-height separation.");
        Require(report, fa49Anchor != null && Mathf.Abs(fa49Anchor.verticalSeparationMeters - 0.15f) < 0.01f,
            "RFstar FA49 must derive a 0.15 m receiver-height separation.");
        Require(report, beacon46Anchor != null && Mathf.Abs(beacon46Anchor.verticalSeparationMeters - 1.34f) < 0.01f,
            "Beacon 46 must derive a 1.34 m receiver-height separation.");
        Require(report, beacon52Anchor != null && Mathf.Abs(beacon52Anchor.verticalSeparationMeters - 1.34f) < 0.01f,
            "Beacon 52 must derive a 1.34 m receiver-height separation.");
        if (d2Anchor == null || d3Anchor == null || fa39Anchor == null || fa49Anchor == null ||
            beacon46Anchor == null || beacon52Anchor == null)
        {
            return;
        }

        GameObject mixedObject = new GameObject("Mixed Beacon Calibration Validation");
        GameObject farOnlyObject = new GameObject("Far Beacon Initialization Validation");
        try
        {
            BeaconLocalizationBridge mixedBridge = mixedObject.AddComponent<BeaconLocalizationBridge>();
            mixedBridge.autoRegisterMockNodeAnchors = false;
            mixedBridge.Initialize(null, mapData);
            bool mixedApplied = TryBuildStableBeaconEstimate(mixedBridge, new[]
            {
                new BeaconSignalReading { uuid = uuid, major = 256, minor = 1024, rssi = -68f, confidence = 0.9f },
                new BeaconSignalReading { uuid = uuid, major = 1800, minor = 1286, rssi = -70f, confidence = 0.9f }
            }, out BeaconLocalizationEstimate mixedEstimate);
            Require(report, mixedApplied, "Mixed-hardware beacon readings did not produce a calibrated estimate.");
            Require(report, mixedEstimate.strongestBeaconId == fa39Key,
                "Mixed-hardware ranging incorrectly preferred raw RSSI over calibrated distance.");

            BeaconLocalizationBridge farOnlyBridge = farOnlyObject.AddComponent<BeaconLocalizationBridge>();
            farOnlyBridge.autoRegisterMockNodeAnchors = false;
            farOnlyBridge.Initialize(null, mapData);
            bool farOnlyApplied = TryBuildStableBeaconEstimate(farOnlyBridge, new[]
            {
                new BeaconSignalReading { uuid = uuid, major = 1800, minor = 1287, rssi = -70f, confidence = 0.5f }
            }, out _);
            Require(report, !farOnlyApplied,
                "A single distant beacon must not initialize the user directly at its anchor.");
            report.Pass("Mixed EW80/RFstar calibration and distant single-beacon rejection are valid.",
                LabMapValidationCheckCategory.BeaconLocalization);
        }
        finally
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(mixedObject);
                UnityEngine.Object.Destroy(farOnlyObject);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(mixedObject);
                UnityEngine.Object.DestroyImmediate(farOnlyObject);
            }
        }
    }

    private static bool TryBuildStableBeaconEstimate(
        BeaconLocalizationBridge bridge,
        IReadOnlyList<BeaconSignalReading> readings,
        out BeaconLocalizationEstimate estimate)
    {
        estimate = default;
        bool built = false;
        for (int batch = 0; batch < 4; batch++)
        {
            if (bridge.TryBuildEstimateFromReadings(readings, out BeaconLocalizationEstimate current))
            {
                estimate = current;
                built = true;
            }
        }

        return built;
    }

    private static bool ApplyStableBeaconJsonPayload(BeaconLocalizationBridge bridge, string json)
    {
        bool applied = false;
        for (int batch = 0; batch < 4; batch++)
        {
            applied |= bridge.ApplyBeaconJsonPayload(json);
        }

        return applied;
    }

    private static void ValidateFingerprintPositioning(LabMapNavigationValidationReport report)
    {
        const string uuid = "FDA50693-A4E2-4FB1-AFCF-C6EB07647828";
        List<BeaconFingerprintReferencePoint> points = new List<BeaconFingerprintReferencePoint>
        {
            FingerprintPoint("left", new Vector2(2f, 2f), uuid, -45f, -70f, -82f),
            FingerprintPoint("center", new Vector2(10f, 8f), uuid, -65f, -48f, -68f),
            FingerprintPoint("right", new Vector2(18f, 12f), uuid, -82f, -65f, -46f)
        };
        BeaconSignalReading[] readings =
        {
            new BeaconSignalReading { uuid = uuid, major = 4001, minor = 1, rssi = -59f, confidence = 1f },
            new BeaconSignalReading { uuid = uuid, major = 4001, minor = 2, rssi = -42f, confidence = 1f },
            new BeaconSignalReading { uuid = uuid, major = 4001, minor = 3, rssi = -62f, confidence = 1f }
        };

        bool estimated = BeaconFingerprintPositioning.TryEstimate(readings, points, 3, 3, 14f, out BeaconFingerprintEstimate result);
        Require(report, estimated, "BLE fingerprint WKNN did not produce an estimate from three matching signals.");
        Require(report, estimated && Vector2.Distance(result.mapPosition, new Vector2(10f, 8f)) < 0.75f,
            $"BLE fingerprint WKNN did not select the center reference point: ({result.mapPosition.x:0.00}, {result.mapPosition.y:0.00}).");
        Require(report, estimated && result.nearestReferencePointId == "center" && result.matchedBeaconCount == 3,
            "BLE fingerprint WKNN did not preserve nearest-point diagnostics.");
        Require(report, estimated && result.meanRssiErrorDb < 1f,
            "Differential RSSI matching did not remove the simulated phone gain offset.");
        Require(report, estimated && result.confidence >= 0.5f,
            $"BLE fingerprint WKNN confidence was unexpectedly low: {result.confidence:0.00}.");

        Vector2 filtered = BeaconLocalizationBridge.FilterPositionCorrection(
            Vector2.zero,
            new Vector2(8f, 0f),
            0.5f,
            1f,
            0.5f,
            2.4f,
            out bool speedLimited);
        Require(report, speedLimited && filtered.x > 0f && filtered.x <= 1.21f,
            $"BLE continuity filter allowed an implausible position jump: {filtered.x:0.00} m.");

        List<Vector2> stationaryCandidates = new List<Vector2>
        {
            new Vector2(8.0f, 5.0f),
            new Vector2(8.2f, 4.9f),
            new Vector2(7.9f, 5.1f),
            new Vector2(15.5f, 12.0f),
            new Vector2(8.1f, 5.0f)
        };
        bool consensusSolved = BeaconLocalizationBridge.TryCalculateRobustPositionConsensus(
            stationaryCandidates,
            2.4f,
            out Vector2 consensus,
            out float consensusSpread);
        Require(report, consensusSolved && Vector2.Distance(consensus, new Vector2(8.1f, 5f)) < 0.2f,
            $"BLE temporal consensus did not reject a stationary outlier: ({consensus.x:0.00}, {consensus.y:0.00}).");
        Require(report, consensusSolved && consensusSpread < 0.3f,
            $"BLE temporal consensus reported an unexpected stationary spread: {consensusSpread:0.00} m.");
        report.Pass("BLE differential WKNN fingerprint positioning is valid.", LabMapValidationCheckCategory.BeaconLocalization);
    }

    private static BeaconFingerprintReferencePoint FingerprintPoint(
        string id,
        Vector2 position,
        string uuid,
        float firstRssi,
        float secondRssi,
        float thirdRssi)
    {
        return new BeaconFingerprintReferencePoint
        {
            id = id,
            mapPosition = position,
            signals = new List<BeaconFingerprintSignal>
            {
                FingerprintSignal(uuid, 4001, 1, firstRssi),
                FingerprintSignal(uuid, 4001, 2, secondRssi),
                FingerprintSignal(uuid, 4001, 3, thirdRssi)
            }
        };
    }

    private static BeaconFingerprintSignal FingerprintSignal(string uuid, int major, int minor, float meanRssi)
    {
        return new BeaconFingerprintSignal
        {
            uuid = uuid,
            major = major,
            minor = minor,
            meanRssi = meanRssi,
            medianRssi = meanRssi,
            standardDeviation = 3f,
            sampleCount = 30
        };
    }

    private static void ValidateCalibrationStatistics(LabMapNavigationValidationReport report)
    {
        BeaconCalibrationSignal signal = BeaconCalibrationRecorder.SummarizeSignal(
            "test-beacon", "test-uuid", 1, 2, new[] { -58f, -60f, -62f, -60f });
        Require(report, signal.sampleCount == 4 && Mathf.Abs(signal.meanRssi + 60f) < 0.01f,
            "Automated BLE calibration did not calculate the expected RSSI mean.");
        Require(report, Mathf.Abs(signal.medianRssi + 60f) < 0.01f &&
            Mathf.Abs(signal.standardDeviation - 1.4142f) < 0.01f,
            "Automated BLE calibration median or standard deviation is incorrect.");

        BeaconCalibrationSignal missing = BeaconCalibrationRecorder.SummarizeSignal(
            "missing-beacon", "test-uuid", 1, 3, new[] { -100f, -100f });
        Require(report, missing.sampleCount == 0 && missing.rawRssi.Count == 2 && Mathf.Abs(missing.meanRssi + 100f) < 0.01f,
            "Automated BLE calibration must preserve an undetected beacon as -100 dBm.");
        report.Pass("Automated BLE calibration statistics are valid.", LabMapValidationCheckCategory.BeaconLocalization);
    }

    private static void ValidateBeaconAnchorJsonParsing(LabMapNavigationValidationReport report)
    {
        const string uuid = "FDA50693-A4E2-4FB1-AFCF-C6EB07647827";
        string json = "{" +
            "\"mapId\":\"validation_beacon_anchor_map\"," +
            "\"mapSize\":{\"width\":20,\"height\":15.35}," +
            "\"beaconAnchors\":[" +
                "{\"beaconId\":\"Beacon-Custom-A\",\"labelEN\":\"Exit 1 Beacon\",\"labelCN\":\"一号出口信标\",\"mapX\":6.1,\"mapY\":1.6,\"hasMapPosition\":true}," +
                "{\"uuid\":\"" + uuid + "\",\"major\":3001,\"minor\":1,\"labelEN\":\"Center Beacon\",\"labelCN\":\"中心区信标\",\"installationHeightMeters\":2.55,\"receiverHeightMeters\":1.30,\"mapX\":9.8,\"mapY\":8.3,\"hasMapPosition\":true}," +
                "{\"uuid\":\"" + uuid + "\",\"major\":3001,\"minor\":2,\"nodeId\":\"mock_center_area\"}" +
            "]," +
            "\"beaconFingerprints\":[" +
                "{\"id\":\"fp-center\",\"displayName\":\"Center Reference\",\"mapX\":9.8,\"mapY\":8.3,\"signals\":[" +
                    "{\"uuid\":\"" + uuid + "\",\"major\":3001,\"minor\":1,\"meanRssi\":-55,\"medianRssi\":-54,\"standardDeviation\":3.2,\"sampleCount\":30}" +
                "]}" +
            "]" +
        "}";
        LabMapData parsed = LabMapJsonLoader.LoadFromJson(json, "Beacon Anchor Validation Map");
        if (parsed == null)
        {
            report.Fail("Beacon anchor JSON validation map could not be parsed.");
            return;
        }

        Require(report, parsed.beaconAnchors != null && parsed.beaconAnchors.Count == 3,
            $"Beacon anchor JSON expected 3 anchors, found {parsed.beaconAnchors?.Count ?? 0}.");
        Require(report, parsed.beaconAnchors.Any(anchor => anchor != null && anchor.beaconId == "beacon-custom-a" && anchor.hasMapPosition),
            "Beacon anchor JSON custom beaconId was not normalized or parsed.");
        BeaconAnchorDefinition customAnchor = parsed.beaconAnchors.FirstOrDefault(anchor => anchor != null && anchor.beaconId == "beacon-custom-a");
        Require(report, customAnchor != null && customAnchor.displayNameEN == "Exit 1 Beacon" && customAnchor.displayNameCN == "一号出口信标",
            "Beacon anchor JSON bilingual display names were not preserved.");
        string ibeaconKey = (uuid + "-3001-1").ToLowerInvariant();
        BeaconAnchorDefinition ibeaconAnchor = parsed.beaconAnchors.FirstOrDefault(anchor => anchor != null && anchor.beaconId == ibeaconKey);
        Require(report, ibeaconAnchor != null, "Beacon anchor JSON iBeacon uuid/major/minor key was not parsed.");
        Require(report, ibeaconAnchor != null && ibeaconAnchor.hasMapPosition && Vector2.Distance(ibeaconAnchor.mapPosition, new Vector2(9.8f, 8.3f)) < 0.01f,
            "Beacon anchor JSON iBeacon map position was not preserved.");
        Require(report, ibeaconAnchor != null && Mathf.Abs(ibeaconAnchor.verticalSeparationMeters - 1.25f) < 0.01f,
            "Beacon anchor JSON installation and receiver heights did not derive vertical separation.");
        string nodeKey = (uuid + "-3001-2").ToLowerInvariant();
        Require(report, parsed.beaconAnchors.Any(anchor => anchor != null && anchor.beaconId == nodeKey && anchor.nodeId == "mock_center_area" && !anchor.hasMapPosition),
            "Beacon anchor JSON nodeId fallback anchor was not parsed.");
        Require(report, parsed.beaconFingerprints != null && parsed.beaconFingerprints.Count == 1,
            "Beacon fingerprint JSON reference point was not parsed.");
        BeaconFingerprintReferencePoint fingerprint = parsed.beaconFingerprints != null
            ? parsed.beaconFingerprints.FirstOrDefault()
            : null;
        Require(report, fingerprint != null && fingerprint.id == "fp-center" &&
            Vector2.Distance(fingerprint.mapPosition, new Vector2(9.8f, 8.3f)) < 0.01f && fingerprint.signals.Count == 1,
            "Beacon fingerprint JSON position or signal data was not preserved.");

        report.Pass("Beacon anchor and fingerprint JSON parsing are valid.", LabMapValidationCheckCategory.BeaconLocalization);
    }

    private static void EnsureValidationMapBeaconAnchor(LabMapData mapData, string uuid, int major, int minor, Vector2 mapPosition)
    {
        if (mapData == null)
        {
            return;
        }

        if (mapData.beaconAnchors == null)
        {
            mapData.beaconAnchors = new List<BeaconAnchorDefinition>();
        }

        string beaconId = (uuid + "-" + major + "-" + minor).ToLowerInvariant();
        if (mapData.beaconAnchors.Any(anchor => anchor != null && anchor.beaconId == beaconId))
        {
            return;
        }

        mapData.beaconAnchors.Add(new BeaconAnchorDefinition
        {
            beaconId = beaconId,
            mapPosition = mapPosition,
            hasMapPosition = true
        });
    }

    private static void ValidateDynamicHazardRerouting(LabMapData mapData, LabMapNavigationValidationReport report)
    {
        PathfindingService pathfinding = new PathfindingService(mapData);
        LabNode start = mapData.nodes.FirstOrDefault(node => node != null && node.id == "mock_center_area")
            ?? mapData.nodes.FirstOrDefault(node => node != null && node.nodeType == LabNodeType.MockLocation);
        if (start == null)
        {
            report.Fail("No mock start node available for dynamic hazard rerouting validation.");
            return;
        }

        if (!pathfinding.TryGetNearestReachablePath(start.mapPosition, new[] { EmergencyPointType.Exit }, out List<LabNode> baselinePath, out EmergencyPoint baselineTarget) ||
            baselinePath.Count < 3)
        {
            report.Fail("Could not build baseline escape route for dynamic hazard rerouting validation.");
            return;
        }

        if (!TryFindHazardPointOnRoute(pathfinding, baselinePath, start.mapPosition, baselineTarget, mapData.hazardAvoidRadius, out Vector2 hazardPosition))
        {
            report.Fail("Could not place a validation hazard on the baseline escape route.");
            return;
        }

        HazardPoint hazard = new HazardPoint
        {
            id = "validation_hazard",
            mapPosition = hazardPosition,
            radius = Mathf.Max(0.45f, mapData.hazardAvoidRadius),
            createdByUser = true
        };
        pathfinding.SetDynamicHazards(new[] { hazard });

        if (!pathfinding.TryGetNearestReachablePath(start.mapPosition, new[] { EmergencyPointType.Exit }, out List<LabNode> reroutedPath, out EmergencyPoint reroutedTarget))
        {
            report.Fail("Dynamic hazard blocked all escape routes from validation start.");
            return;
        }

        Require(report, reroutedTarget != null, "Dynamic hazard reroute did not produce an exit target.");
        Require(report, reroutedPath.Count >= 2, "Dynamic hazard reroute is too short.");
        ValidateHazardClearance(reroutedPath, hazard, start.id, report);
        report.Pass(
            $"Dynamic hazard reroute {start.id} -> {reroutedTarget?.id ?? "exit"}: {reroutedPath.Count} points, hazard at ({hazardPosition.x:0.00}, {hazardPosition.y:0.00}).",
            LabMapValidationCheckCategory.DynamicHazard);
    }

    private static bool TryFindHazardPointOnRoute(PathfindingService pathfinding, IReadOnlyList<LabNode> path, Vector2 startPosition, EmergencyPoint target, float hazardRadius, out Vector2 hazardPosition)
    {
        hazardPosition = Vector2.zero;
        if (path == null || path.Count < 3)
        {
            return false;
        }

        Vector2 targetPosition = path[path.Count - 1].mapPosition;
        float minEndpointDistance = Mathf.Max(1.2f, hazardRadius * 2f);
        for (int i = path.Count / 2; i < path.Count - 1; i++)
        {
            Vector2 candidate = Vector2.Lerp(path[i].mapPosition, path[i + 1].mapPosition, 0.5f);
            if (Vector2.Distance(candidate, startPosition) < minEndpointDistance ||
                Vector2.Distance(candidate, targetPosition) < minEndpointDistance)
            {
                continue;
            }

            if (pathfinding.IsMapPositionWalkable(candidate))
            {
                hazardPosition = candidate;
                return true;
            }
        }

        for (int i = 1; i < path.Count - 1; i++)
        {
            Vector2 candidate = path[i].mapPosition;
            if (Vector2.Distance(candidate, startPosition) >= minEndpointDistance &&
                Vector2.Distance(candidate, targetPosition) >= minEndpointDistance &&
                pathfinding.IsMapPositionWalkable(candidate))
            {
                hazardPosition = candidate;
                return true;
            }
        }

        return false;
    }

    private static void ValidateHazardClearance(IReadOnlyList<LabNode> path, HazardPoint hazard, string startId, LabMapNavigationValidationReport report)
    {
        float clearance = Mathf.Max(0.1f, hazard.radius);
        for (int i = 1; i < path.Count; i++)
        {
            Vector2 from = path[i - 1].mapPosition;
            Vector2 to = path[i].mapPosition;
            float distance = Vector2.Distance(from, to);
            int samples = Mathf.Max(1, Mathf.CeilToInt(distance / 0.18f));
            for (int sample = 0; sample <= samples; sample++)
            {
                Vector2 point = Vector2.Lerp(from, to, sample / (float)samples);
                if (Vector2.Distance(point, hazard.mapPosition) <= clearance)
                {
                    report.Fail($"Dynamic hazard reroute from {startId} crosses hazard radius near ({point.x:0.00}, {point.y:0.00}).");
                    return;
                }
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
        ValidateRouteStepGuidance(path, start.mapPosition, true, 0f, start.id, targetName, report);

        for (int i = 1; i < path.Count; i++)
        {
            ValidateSegmentWalkability(pathfinding, path[i - 1].mapPosition, path[i].mapPosition, start.id, targetName, report);
        }

        report.Pass(
            $"Route {start.id} -> {target?.id ?? targetName}: {path.Count} points, {pathfinding.CalculatePathDistance(path):0.0}m.",
            LabMapValidationCheckCategory.Route);
    }

    private static void ValidateRouteStepGuidance(
        IReadOnlyList<LabNode> path,
        Vector2 currentMapPosition,
        bool hasHeading,
        float headingDegrees,
        string startId,
        string targetName,
        LabMapNavigationValidationReport report)
    {
        List<RouteStepInfo> steps = RouteStepFormatter.BuildSteps(path, currentMapPosition, hasHeading, headingDegrees, 4);
        Require(report, steps.Count > 0, $"Route step guidance from {startId} to {targetName} generated no steps.");
        for (int i = 0; i < steps.Count; i++)
        {
            RouteStepInfo step = steps[i];
            Require(report, step.stepNumber == i + 1, $"Route step guidance from {startId} to {targetName} has a wrong step number at index {i}.");
            Require(report, step.distanceMeters > 0.05f, $"Route step guidance from {startId} to {targetName} has a zero-length step.");
            Require(report, IsValidDirectionKey(step.directionLocalizationKey),
                $"Route step guidance from {startId} to {targetName} has invalid direction key {step.directionLocalizationKey}.");
        }

        if (steps.Count > 0)
        {
            report.Pass(
                $"Route guidance {startId} -> {targetName}: {steps.Count} step(s), first {steps[0].directionLocalizationKey}, {steps[0].distanceMeters:0.0}m.",
                LabMapValidationCheckCategory.RouteGuidance);
        }
    }

    private static bool IsValidDirectionKey(string directionKey)
    {
        return directionKey == "navigation.forward" ||
            directionKey == "navigation.left" ||
            directionKey == "navigation.right" ||
            directionKey == "navigation.around";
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
    public readonly List<LabMapValidationCheckCategory> passedCheckCategories = new List<LabMapValidationCheckCategory>();
    public readonly List<string> errors = new List<string>();

    public bool IsValid => errors.Count == 0;

    public void Pass(string message)
    {
        Pass(message, LabMapValidationCheckCategory.General);
    }

    public void Pass(string message, LabMapValidationCheckCategory category)
    {
        passedChecks.Add(message);
        passedCheckCategories.Add(category);
    }

    public void Fail(string message)
    {
        errors.Add(message);
    }

    public string ToSummary()
    {
        string summary = IsValid
            ? $"Measured map navigation validation passed ({BuildPassedSummary()})."
            : $"Measured map navigation validation failed ({errors.Count} issue(s)).";
        if (errors.Count == 0)
        {
            return summary;
        }

        return summary + "\n" + string.Join("\n", errors);
    }

    private string BuildPassedSummary()
    {
        if (passedChecks.Count == 0)
        {
            return "0 checks";
        }

        List<string> parts = new List<string>();
        AddCategorySummary(parts, LabMapValidationCheckCategory.MapContent, "map content");
        AddCategorySummary(parts, LabMapValidationCheckCategory.Route, "route");
        AddCategorySummary(parts, LabMapValidationCheckCategory.RouteGuidance, "route guidance");
        AddCategorySummary(parts, LabMapValidationCheckCategory.DynamicHazard, "dynamic hazard");
        AddCategorySummary(parts, LabMapValidationCheckCategory.BeaconLocalization, "beacon");
        AddCategorySummary(parts, LabMapValidationCheckCategory.General, "general");
        return string.Join(", ", parts) + $" / {passedChecks.Count} total checks";
    }

    private void AddCategorySummary(List<string> parts, LabMapValidationCheckCategory category, string label)
    {
        int count = CountCategory(category);
        if (count > 0)
        {
            parts.Add($"{count} {label}");
        }
    }

    private int CountCategory(LabMapValidationCheckCategory category)
    {
        int count = 0;
        for (int i = 0; i < passedCheckCategories.Count; i++)
        {
            if (passedCheckCategories[i] == category)
            {
                count++;
            }
        }

        return count;
    }
}

public enum LabMapValidationCheckCategory
{
    General,
    MapContent,
    Route,
    RouteGuidance,
    DynamicHazard,
    BeaconLocalization
}
