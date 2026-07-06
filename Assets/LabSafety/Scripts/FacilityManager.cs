using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class FacilityManager : MonoBehaviour
{
    private readonly List<FacilityData> facilities = new List<FacilityData>();
    private readonly Dictionary<string, FacilityData> facilitiesById = new Dictionary<string, FacilityData>();
    private LabMapData mapData;

    public IReadOnlyList<FacilityData> Facilities => facilities;

    public void Initialize(LabMapData data)
    {
        mapData = data;
        RebuildFacilityIndex();
    }

    public static IReadOnlyList<FacilityData> BuildFacilities(LabMapData data)
    {
        List<FacilityData> result = new List<FacilityData>();
        if (data == null || data.emergencyPoints == null)
        {
            return result;
        }

        foreach (EmergencyPoint point in data.emergencyPoints.Where(point => point != null))
        {
            FacilityData facility = FacilityData.FromEmergencyPoint(point, data.GetNode(point.nodeId));
            if (facility != null && !string.IsNullOrWhiteSpace(facility.id))
            {
                result.Add(facility);
            }
        }

        return result;
    }

    public IReadOnlyList<FacilityData> GetFacilities(params FacilityCategory[] categories)
    {
        if (categories == null || categories.Length == 0)
        {
            return facilities;
        }

        return facilities.Where(facility => facility != null && categories.Contains(facility.category)).ToArray();
    }

    public bool TryGetFacility(string facilityId, out FacilityData facility)
    {
        if (string.IsNullOrWhiteSpace(facilityId))
        {
            facility = null;
            return false;
        }

        return facilitiesById.TryGetValue(facilityId, out facility);
    }

    public bool TryGetNearestReachableFacility(
        PathfindingService pathfinding,
        Vector2 userMapPosition,
        FacilityCategory[] categories,
        out FacilityData nearestFacility,
        out List<LabNode> route)
    {
        nearestFacility = null;
        route = new List<LabNode>();
        if (pathfinding == null || mapData == null)
        {
            return false;
        }

        EmergencyPointType[] targetTypes = ToEmergencyPointTypes(categories);
        if (!pathfinding.TryGetNearestReachablePath(userMapPosition, targetTypes, out List<LabNode> bestPath, out EmergencyPoint target) ||
            target == null)
        {
            return false;
        }

        if (!TryGetFacility(target.id, out nearestFacility))
        {
            LabNode node = mapData.GetNode(target.nodeId);
            nearestFacility = FacilityData.FromEmergencyPoint(target, node);
        }

        route = bestPath ?? new List<LabNode>();
        return nearestFacility != null;
    }

    public static EmergencyPointType[] ToEmergencyPointTypes(params FacilityCategory[] categories)
    {
        if (categories == null || categories.Length == 0)
        {
            return Enum.GetValues(typeof(EmergencyPointType)).Cast<EmergencyPointType>().ToArray();
        }

        return categories.Select(FacilityData.ToEmergencyPointType).Distinct().ToArray();
    }

    private void RebuildFacilityIndex()
    {
        facilities.Clear();
        facilitiesById.Clear();
        if (mapData == null || mapData.emergencyPoints == null)
        {
            return;
        }

        foreach (FacilityData facility in BuildFacilities(mapData))
        {
            facilities.Add(facility);
            facilitiesById[facility.id] = facility;
        }
    }
}
