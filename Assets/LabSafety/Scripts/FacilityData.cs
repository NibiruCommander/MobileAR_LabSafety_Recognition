using System;
using System.Collections.Generic;
using UnityEngine;

public enum FacilityType
{
    FireExtinguisher,
    FirstAidKit,
    EyewashStation,
    EmergencyShower,
    EmergencyStop,
    HazardSource
}

[Serializable]
public class FacilityData
{
    public string id;
    public FacilityType type;
    public string title;
    public string description;
    public string location;
    public string usageGuide;
    public Vector2 markerAnchor = new Vector2(0.42f, 0.56f);

    public static List<FacilityData> CreateScaffoldFacilities()
    {
        return new List<FacilityData>
        {
            Create("fire_extinguisher_placeholder", FacilityType.FireExtinguisher, "Fire Extinguisher", "Placeholder emergency facility marker.", "Real lab location pending.", "Usage guide pending lab safety confirmation.", new Vector2(0.42f, 0.56f)),
            Create("first_aid_placeholder", FacilityType.FirstAidKit, "First Aid Kit", "Placeholder first aid facility marker.", "Real lab location pending.", "Usage guide pending lab safety confirmation.", new Vector2(0.36f, 0.48f)),
            Create("eyewash_placeholder", FacilityType.EyewashStation, "Eyewash Station", "Placeholder eyewash station marker.", "Real lab location pending.", "Usage guide pending lab safety confirmation.", new Vector2(0.50f, 0.48f)),
            Create("shower_placeholder", FacilityType.EmergencyShower, "Emergency Shower", "Placeholder emergency shower marker.", "Real lab location pending.", "Usage guide pending lab safety confirmation.", new Vector2(0.46f, 0.62f)),
            Create("emergency_stop_placeholder", FacilityType.EmergencyStop, "Emergency Stop", "Placeholder emergency stop marker.", "Real lab location pending.", "Usage guide pending lab safety confirmation.", new Vector2(0.30f, 0.58f)),
            Create("hazard_placeholder", FacilityType.HazardSource, "Hazard Source", "Placeholder hazard source marker.", "Real lab location pending.", "Handling guidance pending lab safety confirmation.", new Vector2(0.56f, 0.54f))
        };
    }

    private static FacilityData Create(string id, FacilityType type, string title, string description, string location, string usageGuide, Vector2 markerAnchor)
    {
        return new FacilityData
        {
            id = id,
            type = type,
            title = title,
            description = description,
            location = location,
            usageGuide = usageGuide,
            markerAnchor = markerAnchor
        };
    }
}
