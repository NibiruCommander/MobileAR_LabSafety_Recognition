using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

public static class LabSafetyFeatureVerification
{
    [MenuItem("Lab Safety/Verify Navigation Core")]
    public static void Run()
    {
        LabMapData map = LabMapData.CreateRuntimeMock();
        try
        {
            PathfindingService pathfinding = new PathfindingService(map);

            Require(
                pathfinding.TryGetNearestReachablePath("entrance", new[] { EmergencyPointType.Exit }, out List<LabNode> baselinePath, out EmergencyPoint baselineExit),
                "The mock map must provide a reachable exit from entrance.");
            Require(baselineExit.id == "exit_a", "The baseline route should select Exit A by path distance.");
            Require(baselinePath.Count > 1, "The baseline route must contain a next navigation node.");

            pathfinding.SetDynamicHazards(new[]
            {
                Hazard("block_lower_route", map.GetNode("extinguisher_01").mapPosition, 0.55f),
                Hazard("block_central_route", map.GetNode("corridor").mapPosition, 0.55f)
            });
            Require(
                pathfinding.TryGetNearestReachablePath("entrance", new[] { EmergencyPointType.Exit }, out List<LabNode> reroutedPath, out EmergencyPoint reroutedExit),
                "A safe alternative route must remain after blocking the lower and central routes.");
            Require(reroutedExit.id == "exit_b", "Hazard avoidance should reroute the user to Exit B.");
            Require(reroutedPath.Exists(node => node.id == "first_aid_01"), "The alternative route should use the upper path.");

            pathfinding.SetDynamicHazards(new[]
            {
                Hazard("block_bench", map.GetNode("bench_area").mapPosition, 0.55f),
                Hazard("block_chemical", map.GetNode("chemical_area").mapPosition, 0.55f)
            });
            Require(
                !pathfinding.TryGetNearestReachablePath("entrance", new[] { EmergencyPointType.Exit }, out _, out _),
                "Blocking both neighbours of the entrance must report no safe route.");

            LabNode extinguisher = map.GetNode("extinguisher_01");
            LabNode exitA = map.GetNode("exit_a");
            pathfinding.SetDynamicHazards(new[]
            {
                Hazard("block_edge_midpoint", Vector2.Lerp(extinguisher.mapPosition, exitA.mapPosition, 0.5f), 0.4f)
            });
            Require(pathfinding.IsEdgeBlockedByHazard(extinguisher, exitA), "A hazard between two nodes must block the intersecting route edge.");
            List<LabNode> edgeAvoidingPath = pathfinding.GetPathAvoidingHazards("entrance", "exit_a");
            Require(edgeAvoidingPath.Count > 0, "The mock map must retain an alternative route around an edge hazard.");
            Require(!ContainsEdge(edgeAvoidingPath, "extinguisher_01", "exit_a"), "The replanned route must not cross the marked hazard.");

            VerifyRuntimeGeneratedUI();
            VerifyHeadingCalibrationAndRouteMesh(map);
            VerifyVisualLocalizationAnchorSolver();
            VerifyLocalizationSensorPreflight();
            Require(
                (LabSafetyIosBatchBuild.LocalizationValidationBuildOptions & BuildOptions.Development) != 0,
                "The localization validation iOS build must be a Development Build.");
            Require(
                (LabSafetyIosBatchBuild.LocalizationValidationBuildOptions & BuildOptions.AllowDebugging) != 0,
                "The localization validation iOS build must keep debugging enabled for sensor diagnostics.");
            VerifyRealEquipmentContent();

            Debug.Log("LabSafetyFeatureVerification passed: navigation algorithms and runtime-generated UI are valid.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(map);
        }
    }

    private static void VerifyHeadingCalibrationAndRouteMesh(LabMapData map)
    {
        GameObject poseObject = new GameObject("HeadingCalibrationVerification");
        GameObject cameraObject = new GameObject("RelativePositionCamera");
        cameraObject.tag = "MainCamera";
        Camera trackingCamera = cameraObject.AddComponent<Camera>();
        try
        {
            UserPoseProvider pose = poseObject.AddComponent<UserPoseProvider>();
            pose.Initialize(map);
            pose.SetDebugHeading(350f);
            pose.CalibrateHeadingToMapNorth();
            Require(pose.isHeadingCalibrated, "Heading calibration must set the calibrated state.");
            Require(Mathf.Abs(Mathf.DeltaAngle(pose.GetCurrentHeadingDegrees(), 0f)) < 0.01f, "North calibration must handle the 360-degree boundary.");
            pose.SetDebugHeading(10f);
            Require(Mathf.Abs(Mathf.DeltaAngle(pose.GetCurrentHeadingDegrees(), 20f)) < 0.01f, "Calibrated heading must track device rotation after calibration.");
            pose.CalibrateHeadingToMapDirection(Vector2.right);
            Require(Mathf.Abs(Mathf.DeltaAngle(pose.GetCurrentHeadingDegrees(), 90f)) < 0.01f, "Direction calibration must align with the selected map bearing.");
            Require(
                Mathf.Abs(Mathf.DeltaAngle(
                    UserPoseProvider.CalculateWorldToMapYawOffsetDegrees(90f, 0f),
                    -90f)) < 0.01f,
                "A camera frame facing world east while map heading is north must produce a -90 degree world-to-map transform.");

            Require(Mathf.Abs(GroundRouteMeshBuilder.GetRelativeTurnDegrees(0f, 0f)) < 0.01f, "Matching heading and target must render a straight route.");
            Require(Mathf.Abs(GroundRouteMeshBuilder.GetRelativeTurnDegrees(90f, 0f) + 90f) < 0.01f, "Facing east toward a north target must render a left turn.");
            Require(Mathf.Abs(GroundRouteMeshBuilder.GetRelativeTurnDegrees(270f, 0f) - 90f) < 0.01f, "Facing west toward a north target must render a right turn.");
            Require(Mathf.Abs(GroundRouteMeshBuilder.GetRelativeTurnDegrees(180f, 0f)) >= 179f, "Facing away from the target must render a turn-around route.");

            pose.SetDebugHeading(0f);
            pose.CalibrateHeadingToMapNorth();
            pose.ApplyManualNodeSelection("entrance");
            pose.SetTrackingCamera(trackingCamera);
            trackingCamera.transform.position = Vector3.zero;
            pose.BeginRelativePositionTracking();
            trackingCamera.transform.position = new Vector3(1f, 0f, 1f);
            pose.RefreshRelativePosition();
            Require(Vector2.Distance(pose.CurrentMapPosition, new Vector2(2f, 2f)) < 0.01f, "One metre of ARCamera motion must map to one map unit from the entrance origin.");

            Mesh straight = GroundRouteMeshBuilder.BuildRibbon(0f, 3f, 0.55f, 10);
            Mesh left = GroundRouteMeshBuilder.BuildRibbon(-90f, 3f, 0.55f, 10);
            Mesh right = GroundRouteMeshBuilder.BuildRibbon(90f, 3f, 0.55f, 10);
            Require(straight.vertexCount > 0 && straight.triangles.Length > 0, "The ground route ribbon must generate renderable geometry.");
            Require(left.bounds.center.x < straight.bounds.center.x, "A left route must curve left of the straight route.");
            Require(right.bounds.center.x > straight.bounds.center.x, "A right route must curve right of the straight route.");
            UnityEngine.Object.DestroyImmediate(straight);
            UnityEngine.Object.DestroyImmediate(left);
            UnityEngine.Object.DestroyImmediate(right);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(poseObject);
            UnityEngine.Object.DestroyImmediate(cameraObject);
        }
    }

    private static void VerifyVisualLocalizationAnchorSolver()
    {
        GameObject targetObject = new GameObject("VisualAnchorTarget");
        GameObject cameraObject = new GameObject("VisualAnchorCamera");
        try
        {
            targetObject.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            cameraObject.transform.SetPositionAndRotation(
                new Vector3(1f, 0f, 2f),
                Quaternion.identity);
            VisualLocalizationAnchorDefinition definition =
                new VisualLocalizationAnchorDefinition
                {
                    targetName = "verification_target",
                    enabled = true,
                    mapX = 10f,
                    mapY = 10f,
                    mapFacingDegrees = 0f,
                    targetLocalRightSign = 1f,
                    targetLocalForwardSign = 1f,
                    maximumDetectionDistanceMeters = 5f,
                    confidence = 0.95f
                };

            Require(
                VisualLocalizationAnchorSolver.TrySolve(
                    targetObject.transform,
                    cameraObject.transform,
                    definition,
                    out Vector2 mapPosition,
                    out float mapHeading,
                    out float distance),
                "A configured visual anchor must produce a map pose.");
            Require(
                Vector2.Distance(mapPosition, new Vector2(11f, 12f)) < 0.001f,
                "Visual anchor target-local position must transform into map coordinates.");
            Require(
                Mathf.Abs(Mathf.DeltaAngle(mapHeading, 0f)) < 0.001f,
                "Visual anchor target orientation must produce a map heading.");
            Require(
                Mathf.Abs(distance - Mathf.Sqrt(5f)) < 0.001f,
                "Visual anchor must report target-to-camera distance.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(targetObject);
            UnityEngine.Object.DestroyImmediate(cameraObject);
        }
    }

    private static void VerifyLocalizationSensorPreflight()
    {
        Require(
            LocalizationValidationRecorder.EvaluateSensorPreflight(
                true,
                true,
                true,
                true,
                2f,
                out string readyReason) &&
            string.IsNullOrEmpty(readyReason),
            "Validation capture must allow recent BLE, gyroscope, and AR camera samples.");
        Require(
            !LocalizationValidationRecorder.EvaluateSensorPreflight(
                true,
                true,
                true,
                false,
                2f,
                out string missingCameraReason) &&
            missingCameraReason.Contains("camera"),
            "Validation capture must reject a missing AR camera heading.");
        Require(
            !LocalizationValidationRecorder.EvaluateSensorPreflight(
                true,
                true,
                true,
                true,
                0.2f,
                out string slowFrameReason) &&
            slowFrameReason.Contains("0.5 Hz"),
            "Validation capture must reject an unusably slow sensor stream.");
    }

    private static void VerifyRuntimeGeneratedUI()
    {
        EmergencyNavigationDemoUI navigationUI = EmergencyNavigationDemoUI.CreateDefaultNavigation();
        try
        {
            Require(navigationUI.panel != null, "Emergency navigation must create its root panel.");
            Require(navigationUI.miniMapController != null && navigationUI.miniMapController.miniMapRoot != null, "Emergency navigation must create the Mini Map.");
            Require(navigationUI.directionMarkerUI != null, "Emergency navigation must create AR direction markers.");
            Require(navigationUI.routeArrowUI != null && navigationUI.routeArrowUI.root != null, "Emergency navigation must create the route arrow layer.");
            Require(navigationUI.routeArrowUI.root.transform.Find("FallbackInstructionCard") == null, "Fallback guidance must not add a blocking black instruction card.");
            Require(navigationUI.groundRouteController != null, "Emergency navigation must create the Vuforia Ground Plane route controller.");
            Require(navigationUI.iosBeaconScannerController != null, "Emergency navigation must create the iOS iBeacon scanner controller.");
            Require(navigationUI.macBeaconScannerController != null, "Emergency navigation must create the Mac BLE scanner controller for Editor preflight.");
            Require(navigationUI.groundRouteController.fallbackActivationDelay > 0f, "Fallback activation must use a finite delay.");
            Require(navigationUI.groundRouteController.routeLength >= 4f && navigationUI.groundRouteController.routeStartDistance > 0f, "The ground route must regenerate ahead of the moving camera.");
            Require(navigationUI.transform.Find("EmergencyNavigationPanel/NavigationChrome/CalibrateDirectionButton") == null, "Emergency navigation must start automatically without a heading calibration action.");
            navigationUI.groundRouteController.BeginSession();
            Require(navigationUI.groundRouteController.state == ARGroundRouteState.SearchingForGround, "Emergency navigation must begin ground detection automatically.");
            Require(navigationUI.navigationActionsRoot.transform.Find("ExtinguisherRouteButton") != null, "Emergency navigation must expose a dedicated extinguisher route.");
            Require(navigationUI.navigationActionsRoot.transform.Find("EmergencyKitRouteButton") != null, "Emergency navigation must expose a dedicated emergency-kit route.");
            navigationUI.userPoseProvider.ApplyManualNodeSelection("mock_center_area");
            navigationUI.navigationManager.ToggleEscapeRoute();
            Require(navigationUI.navigationManager.ActiveRouteKind == NavigationRouteKind.Escape && navigationUI.navigationManager.CurrentPath.Count > 0, "The first escape-button tap must start route planning.");
            Require(navigationUI.routeArrowUI.root.activeSelf, "Route guidance must appear immediately while ground detection continues.");
            navigationUI.navigationManager.ToggleEscapeRoute();
            Require(navigationUI.navigationManager.ActiveRouteKind == NavigationRouteKind.None && navigationUI.navigationManager.CurrentPath.Count == 0, "The second escape-button tap must stop navigation and clear the path.");
            navigationUI.navigationManager.ToggleFireExtinguisherRoute();
            Require(navigationUI.navigationManager.CurrentTarget != null && navigationUI.navigationManager.CurrentTarget.pointType == EmergencyPointType.FireExtinguisher, "The extinguisher toggle must only select extinguisher targets.");
            navigationUI.navigationManager.ToggleEmergencyKitRoute();
            Require(navigationUI.navigationManager.CurrentTarget != null && navigationUI.navigationManager.CurrentTarget.pointType == EmergencyPointType.FirstAidKit, "Switching toggles must replace the active target category.");
            navigationUI.navigationManager.SetIdle();
            Transform exitMarker = navigationUI.navigationChromeRoot.transform.Find("ExitDirectionMarker");
            Require(exitMarker != null, "Emergency navigation must create the exit direction marker.");
            Require(navigationUI.navigationActionsRoot.transform.GetSiblingIndex() > exitMarker.GetSiblingIndex(), "Primary navigation actions must render above AR direction markers.");
            Require(navigationUI.miniMapController.miniMapRoot.transform.GetSiblingIndex() > exitMarker.GetSiblingIndex(), "The Mini Map must render above AR direction markers.");
            Require(navigationUI.navigationChromeRoot.transform.Find("NavigationTitle") == null, "The emergency page must not render a redundant title.");
            navigationUI.miniMapController.OpenExpandedMap();
            Require(!navigationUI.navigationChromeRoot.activeSelf, "Opening the expanded map must hide all navigation chrome.");
            Require(navigationUI.miniMapController.expandedMapRoot.activeSelf, "The expanded map must remain visible in exclusive mode.");
            navigationUI.miniMapController.CloseExpandedMap();
            Require(navigationUI.navigationChromeRoot.activeSelf, "Closing the expanded map must restore navigation chrome.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(navigationUI.gameObject);
        }

        LabHomeDashboardUI dashboard = LabHomeDashboardUI.CreateDefaultDashboard();
        try
        {
            Require(dashboard.panel != null, "Home dashboard must create its root panel.");
            Require(dashboard.languageButtonText != null, "Home dashboard must create the language switch.");
            Require(dashboard.certificatePanelUI != null && dashboard.certificatePanelUI.panelRoot != null, "Home dashboard must create the certificate panel.");
            RectTransform certificateRect = dashboard.certificatePanelUI.panelRoot.GetComponent<RectTransform>();
            Require(certificateRect.anchorMin == Vector2.zero && certificateRect.anchorMax == Vector2.one, "The certificate must use a full-screen exclusive overlay.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(dashboard.gameObject);
        }

        LabTrainingProgressHUD trainingHud = LabTrainingProgressHUD.CreateDefaultHUD();
        try
        {
            Require(trainingHud.homeButtonText != null, "AR Training Home must use TMP so the complete Chinese label renders on iOS.");
            Require(trainingHud.homeButtonText.GetComponent<LocalizedText>() != null, "AR Training Home must remain localized.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(trainingHud.gameObject);
        }

        AdmissionRoutePanelUI admissionUI = AdmissionRoutePanelUI.CreateDefault();
        try
        {
            Require(admissionUI.panelRoot != null, "Admission mode must create its progress panel.");
            Require(admissionUI.panelRoot.transform.Find("AdmissionDebugGlass") == null, "Admission mode must not expose simulated check-in controls.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(admissionUI.gameObject);
        }

        GameObject targetLabelObject = new GameObject("TargetLabelVerification");
        ARTargetInfoCard targetLabel = targetLabelObject.AddComponent<ARTargetInfoCard>();
        try
        {
            Require(targetLabel.cardScale >= 0.00034f, "The AR target label must be large enough for iPhone testing.");
            Require(targetLabel.localOffset.y >= 0.05f, "The AR target label should sit above the tracked target instead of covering the feature image.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(targetLabelObject);
        }
    }

    private static void VerifyRealEquipmentContent()
    {
        string streamingAssets = Application.streamingAssetsPath;
        Require(File.Exists(Path.Combine(streamingAssets, "Vuforia/Lab001_CoreTargets.xml")), "The real-lab Vuforia XML database must be available in StreamingAssets.");
        Require(File.Exists(Path.Combine(streamingAssets, "Vuforia/Lab001_CoreTargets.dat")), "The real-lab Vuforia DAT database must be available in StreamingAssets.");
        string targetDatabaseXml = File.ReadAllText(Path.Combine(streamingAssets, "Vuforia/Lab001_CoreTargets.xml"));
        Require(targetDatabaseXml.Contains("first_aid_kit_001_front"), "The admission database must contain the first-aid target.");
        Require(targetDatabaseXml.Contains("fire_extinguisher_001_front"), "The admission database must contain extinguisher 1.");
        Require(targetDatabaseXml.Contains("fire_extinguisher_002_front"), "The admission database must contain extinguisher 2.");
        Require(AdmissionProgressManager.NormalizePointId("first_aid_kit_001_side") == AdmissionProgressManager.FirstAidCheckpoint, "First-aid target aliases must map to the first-aid checkpoint.");
        Require(AdmissionProgressManager.NormalizePointId("fire_extinguisher_001_front") == AdmissionProgressManager.FireExtinguisherOneCheckpoint, "Extinguisher 001 must map to checkpoint 1.");
        Require(AdmissionProgressManager.NormalizePointId("fire_extinguisher_002_front") == AdmissionProgressManager.FireExtinguisherTwoCheckpoint, "Extinguisher 002 must map to checkpoint 2.");

        GameObject managerObject = new GameObject("ContentVerification");
        try
        {
            SafetyContentManager content = managerObject.AddComponent<SafetyContentManager>();
            EquipmentData equipment = content.GetDeviceInfo("four_axis_001");
            Require(equipment != null, "The four_axis_001 equipment entry must be available.");
            Require(equipment.targetNames != null && equipment.targetNames.Count >= 8, "The four_axis_001 entry must include all Vuforia target names.");
            Require(content.GetEquipmentByTargetName("four-axis_001_front") == equipment, "The Vuforia hyphen target name must map to four_axis_001.");
            Require(content.GetEquipmentByTargetName("Four-Axis_001_FRONT") == equipment, "Target lookup must tolerate case differences.");
            Require(content.GetEquipmentByTargetName("four_axis_001_front") == equipment, "Target lookup must tolerate hyphen/underscore differences.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(managerObject);
        }
    }

    private static HazardPoint Hazard(string id, Vector2 position, float radius)
    {
        return new HazardPoint { id = id, mapPosition = position, radius = radius, createdByUser = true };
    }

    private static bool ContainsEdge(IReadOnlyList<LabNode> path, string firstId, string secondId)
    {
        for (int i = 1; i < path.Count; i++)
        {
            string from = path[i - 1].id;
            string to = path[i].id;
            if ((from == firstId && to == secondId) || (from == secondId && to == firstId))
            {
                return true;
            }
        }

        return false;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
