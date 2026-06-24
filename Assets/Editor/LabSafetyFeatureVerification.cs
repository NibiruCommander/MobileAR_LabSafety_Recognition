using System;
using System.Collections.Generic;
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

            VerifyRuntimeGeneratedUI();

            Debug.Log("LabSafetyFeatureVerification passed: navigation algorithms and runtime-generated UI are valid.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(map);
        }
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
            Transform exitMarker = navigationUI.navigationChromeRoot.transform.Find("ExitDirectionMarker");
            Require(exitMarker != null, "Emergency navigation must create the exit direction marker.");
            Require(navigationUI.navigationActionsRoot.transform.GetSiblingIndex() > exitMarker.GetSiblingIndex(), "Primary navigation actions must render above AR direction markers.");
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
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(dashboard.gameObject);
        }
    }

    private static HazardPoint Hazard(string id, Vector2 position, float radius)
    {
        return new HazardPoint { id = id, mapPosition = position, radius = radius, createdByUser = true };
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
