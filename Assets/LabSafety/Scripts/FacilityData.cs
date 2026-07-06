using System;
using UnityEngine;

public enum FacilityCategory
{
    Exit,
    FireExtinguisher,
    FirstAidKit
}

[Serializable]
public class FacilityData
{
    public string id;
    public FacilityCategory category;
    public string nodeId;
    public Vector2 mapPosition;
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

    public EmergencyPointType EmergencyPointType => ToEmergencyPointType(category);

    public string MapIconLabel
    {
        get
        {
            if (category == FacilityCategory.Exit) return "E";
            if (category == FacilityCategory.FireExtinguisher) return "F";
            return "+";
        }
    }

    public Color MarkerColor
    {
        get
        {
            if (category == FacilityCategory.Exit) return LabSafetyUIFactory.Gold;
            if (category == FacilityCategory.FireExtinguisher) return LabSafetyUIFactory.Red;
            return LabSafetyUIFactory.TechBlue;
        }
    }

    public static FacilityData FromEmergencyPoint(EmergencyPoint point, LabNode node)
    {
        if (point == null)
        {
            return null;
        }

        return new FacilityData
        {
            id = point.id,
            category = FromEmergencyPointType(point.pointType),
            nodeId = point.nodeId,
            mapPosition = node != null ? node.mapPosition : Vector2.zero,
            displayNameEN = point.displayNameEN,
            displayNameCN = point.displayNameCN,
            descriptionEN = point.descriptionEN,
            descriptionCN = point.descriptionCN,
            locationEN = point.locationEN,
            locationCN = point.locationCN,
            usageGuideEN = point.usageGuideEN,
            usageGuideCN = point.usageGuideCN
        };
    }

    public static FacilityCategory FromEmergencyPointType(EmergencyPointType type)
    {
        if (type == EmergencyPointType.FireExtinguisher) return FacilityCategory.FireExtinguisher;
        if (type == EmergencyPointType.FirstAidKit) return FacilityCategory.FirstAidKit;
        return FacilityCategory.Exit;
    }

    public static EmergencyPointType ToEmergencyPointType(FacilityCategory category)
    {
        if (category == FacilityCategory.FireExtinguisher) return EmergencyPointType.FireExtinguisher;
        if (category == FacilityCategory.FirstAidKit) return EmergencyPointType.FirstAidKit;
        return EmergencyPointType.Exit;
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
}
