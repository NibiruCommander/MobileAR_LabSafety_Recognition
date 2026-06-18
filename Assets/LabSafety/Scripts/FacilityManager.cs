using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class FacilityManager : MonoBehaviour
{
    public List<FacilityData> facilities = FacilityData.CreateScaffoldFacilities();

    public IReadOnlyList<FacilityData> Facilities => facilities;

    private void Awake()
    {
        EnsureScaffoldData();
    }

    private void OnValidate()
    {
        EnsureScaffoldData();
    }

    public FacilityData GetFirstFacility(FacilityType type)
    {
        EnsureScaffoldData();
        return facilities.FirstOrDefault(facility => facility != null && facility.type == type);
    }

    public string GetDisplayName(FacilityType type)
    {
        FacilityData facility = GetFirstFacility(type);
        return facility != null ? facility.title : SplitTypeName(type);
    }

    private void EnsureScaffoldData()
    {
        if (facilities == null)
        {
            facilities = new List<FacilityData>();
        }

        if (facilities.Count == 0)
        {
            facilities.AddRange(FacilityData.CreateScaffoldFacilities());
        }
    }

    private static string SplitTypeName(FacilityType type)
    {
        switch (type)
        {
            case FacilityType.FireExtinguisher:
                return "Fire Extinguisher";
            case FacilityType.FirstAidKit:
                return "First Aid Kit";
            case FacilityType.EyewashStation:
                return "Eyewash Station";
            case FacilityType.EmergencyShower:
                return "Emergency Shower";
            case FacilityType.EmergencyStop:
                return "Emergency Stop";
            case FacilityType.HazardSource:
                return "Hazard Source";
            default:
                return type.ToString();
        }
    }
}
