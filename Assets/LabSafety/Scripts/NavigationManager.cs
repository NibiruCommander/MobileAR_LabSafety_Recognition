using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum EmergencyNavigationState
{
    Idle,
    NavigatingToExit,
    NavigatingToTool,
    Arrived,
    NoSafeRoute
}

public enum NavigationRouteKind
{
    None,
    Escape,
    FireExtinguisher,
    EmergencyKit
}

public class NavigationManager : MonoBehaviour
{
    public EmergencyNavigationState state = EmergencyNavigationState.Idle;
    public string targetPointId;

    public event Action NavigationChanged;

    public LabMapData MapData { get; private set; }
    public UserPoseProvider UserPose { get; private set; }
    public PathfindingService Pathfinding { get; private set; }
    public IReadOnlyList<LabNode> CurrentPath => currentPath;
    public EmergencyPoint CurrentTarget => MapData != null ? MapData.GetEmergencyPoint(targetPointId) : null;
    public LabNode NextNode => currentPath.Count > 1 ? currentPath[1] : currentPath.FirstOrDefault();
    public float CurrentPathDistance => Pathfinding != null ? Pathfinding.CalculatePathDistance(currentPath) : 0f;
    public string StatusMessage { get; private set; }
    public NavigationRouteKind ActiveRouteKind { get; private set; }

    private readonly List<LabNode> currentPath = new List<LabNode>();
    private readonly List<HazardPoint> hazards = new List<HazardPoint>();
    private EmergencyNavigationState requestedNavigationState = EmergencyNavigationState.Idle;
    private EmergencyPointType[] requestedTargetTypes = Array.Empty<EmergencyPointType>();
    private string requestedTargetPointId = string.Empty;

    public void Initialize(LabMapData mapData, UserPoseProvider userPose)
    {
        if (UserPose != null)
        {
            UserPose.LocationChanged -= HandleLocationChanged;
        }

        MapData = mapData;
        UserPose = userPose;
        Pathfinding = new PathfindingService(mapData);
        if (UserPose != null)
        {
            UserPose.LocationChanged += HandleLocationChanged;
        }

        SetIdle();
    }

    private void OnDestroy()
    {
        if (UserPose != null)
        {
            UserPose.LocationChanged -= HandleLocationChanged;
        }
    }

    public void StartEscapeRoute()
    {
        ActiveRouteKind = NavigationRouteKind.Escape;
        PlanNearest(EmergencyNavigationState.NavigatingToExit, new[] { EmergencyPointType.Exit });
    }

    public void StartEmergencyToolRoute()
    {
        PlanNearest(EmergencyNavigationState.NavigatingToTool, new[] { EmergencyPointType.FireExtinguisher, EmergencyPointType.FirstAidKit });
    }

    public void StartFireExtinguisherRoute()
    {
        ActiveRouteKind = NavigationRouteKind.FireExtinguisher;
        PlanNearest(EmergencyNavigationState.NavigatingToTool, new[] { EmergencyPointType.FireExtinguisher });
    }

    public void StartEmergencyKitRoute()
    {
        ActiveRouteKind = NavigationRouteKind.EmergencyKit;
        PlanNearest(EmergencyNavigationState.NavigatingToTool, new[] { EmergencyPointType.FirstAidKit });
    }

    public void StartRouteToPoint(string emergencyPointId)
    {
        EmergencyPoint point = MapData != null ? MapData.GetEmergencyPoint(emergencyPointId) : null;
        if (point == null)
        {
            state = EmergencyNavigationState.NoSafeRoute;
            targetPointId = string.Empty;
            currentPath.Clear();
            requestedNavigationState = EmergencyNavigationState.Idle;
            requestedTargetPointId = string.Empty;
            StatusMessage = LocalizationManager.T("navigation.noRoute");
            Notify();
            return;
        }

        ActiveRouteKind = GetRouteKind(point.pointType);
        EmergencyNavigationState navigationState = point.pointType == EmergencyPointType.Exit
            ? EmergencyNavigationState.NavigatingToExit
            : EmergencyNavigationState.NavigatingToTool;
        PlanSpecific(navigationState, point.id);
    }

    public void ToggleEscapeRoute()
    {
        if (ActiveRouteKind == NavigationRouteKind.Escape) SetIdle();
        else StartEscapeRoute();
    }

    public void ToggleFireExtinguisherRoute()
    {
        if (ActiveRouteKind == NavigationRouteKind.FireExtinguisher) SetIdle();
        else StartFireExtinguisherRoute();
    }

    public void ToggleEmergencyKitRoute()
    {
        if (ActiveRouteKind == NavigationRouteKind.EmergencyKit) SetIdle();
        else StartEmergencyKitRoute();
    }

    public void SetDynamicHazards(IReadOnlyList<HazardPoint> updatedHazards)
    {
        hazards.Clear();
        if (updatedHazards != null)
        {
            hazards.AddRange(updatedHazards);
        }

        Pathfinding?.SetDynamicHazards(hazards);
        if (!string.IsNullOrWhiteSpace(requestedTargetPointId) ||
            requestedNavigationState == EmergencyNavigationState.NavigatingToExit ||
            requestedNavigationState == EmergencyNavigationState.NavigatingToTool)
        {
            ReplanRequestedRoute();
        }
        else
        {
            Notify();
        }
    }

    public void SetIdle()
    {
        state = EmergencyNavigationState.Idle;
        ActiveRouteKind = NavigationRouteKind.None;
        targetPointId = string.Empty;
        currentPath.Clear();
        requestedNavigationState = EmergencyNavigationState.Idle;
        requestedTargetTypes = Array.Empty<EmergencyPointType>();
        requestedTargetPointId = string.Empty;
        StatusMessage = LocalizationManager.T("navigation.ready");
        Notify();
    }

    private void PlanNearest(EmergencyNavigationState navigationState, EmergencyPointType[] targetTypes)
    {
        requestedNavigationState = navigationState;
        requestedTargetTypes = targetTypes != null ? (EmergencyPointType[])targetTypes.Clone() : Array.Empty<EmergencyPointType>();
        requestedTargetPointId = string.Empty;
        if (!HasUsableStartPosition())
        {
            state = EmergencyNavigationState.NoSafeRoute;
            targetPointId = string.Empty;
            currentPath.Clear();
            StatusMessage = LocalizationManager.T("navigation.waitingLocalization");
            Notify();
            return;
        }

        if (Pathfinding == null || UserPose == null ||
            !Pathfinding.TryGetNearestReachablePath(UserPose.CurrentMapPosition, targetTypes, out List<LabNode> path, out EmergencyPoint target))
        {
            state = EmergencyNavigationState.NoSafeRoute;
            targetPointId = string.Empty;
            currentPath.Clear();
            StatusMessage = LocalizationManager.T("navigation.noRoute");
            Notify();
            return;
        }

        state = path.Count <= 1 ? EmergencyNavigationState.Arrived : navigationState;
        targetPointId = target.id;
        currentPath.Clear();
        currentPath.AddRange(path);
        StatusMessage = state == EmergencyNavigationState.Arrived
            ? LocalizationManager.T("navigation.arrived")
            : LocalizationManager.T("navigation.routeUpdated") + " " + target.DisplayName;
        Notify();
    }

    private void PlanSpecific(EmergencyNavigationState navigationState, string emergencyPointId)
    {
        requestedNavigationState = navigationState;
        requestedTargetPointId = emergencyPointId;
        requestedTargetTypes = Array.Empty<EmergencyPointType>();
        if (!HasUsableStartPosition())
        {
            state = EmergencyNavigationState.NoSafeRoute;
            targetPointId = string.Empty;
            currentPath.Clear();
            StatusMessage = LocalizationManager.T("navigation.waitingLocalization");
            Notify();
            return;
        }

        if (Pathfinding == null || UserPose == null ||
            !Pathfinding.TryGetReachablePathToPoint(UserPose.CurrentMapPosition, emergencyPointId, out List<LabNode> path, out EmergencyPoint target))
        {
            state = EmergencyNavigationState.NoSafeRoute;
            targetPointId = string.Empty;
            currentPath.Clear();
            StatusMessage = LocalizationManager.T("navigation.noRoute");
            Notify();
            return;
        }

        state = path.Count <= 1 ? EmergencyNavigationState.Arrived : navigationState;
        targetPointId = target.id;
        currentPath.Clear();
        currentPath.AddRange(path);
        StatusMessage = state == EmergencyNavigationState.Arrived
            ? LocalizationManager.T("navigation.arrived")
            : LocalizationManager.T("navigation.routeUpdated") + " " + target.DisplayName;
        Notify();
    }

    private void HandleLocationChanged()
    {
        if (!HasUsableStartPosition())
        {
            Notify();
            return;
        }

        if (!string.IsNullOrWhiteSpace(requestedTargetPointId) ||
            requestedNavigationState == EmergencyNavigationState.NavigatingToExit ||
            requestedNavigationState == EmergencyNavigationState.NavigatingToTool)
        {
            ReplanRequestedRoute();
        }
        else
        {
            Notify();
        }
    }

    private void ReplanRequestedRoute()
    {
        if (!HasUsableStartPosition())
        {
            currentPath.Clear();
            StatusMessage = LocalizationManager.T("navigation.waitingLocalization");
            Notify();
            return;
        }

        if (!string.IsNullOrWhiteSpace(requestedTargetPointId))
        {
            PlanSpecific(requestedNavigationState, requestedTargetPointId);
            return;
        }

        PlanNearest(requestedNavigationState, requestedTargetTypes);
    }

    private static NavigationRouteKind GetRouteKind(EmergencyPointType pointType)
    {
        if (pointType == EmergencyPointType.Exit)
        {
            return NavigationRouteKind.Escape;
        }

        if (pointType == EmergencyPointType.FireExtinguisher)
        {
            return NavigationRouteKind.FireExtinguisher;
        }

        return NavigationRouteKind.EmergencyKit;
    }

    private void Notify()
    {
        NavigationChanged?.Invoke();
    }

    private bool HasUsableStartPosition()
    {
        return UserPose != null && UserPose.HasLocalizedPosition;
    }
}
