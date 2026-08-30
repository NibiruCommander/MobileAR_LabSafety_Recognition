using System;
using System.Linq;
using UnityEngine;

[Serializable]
public class VisualLocalizationAnchorDefinition
{
    public string targetName;
    public bool enabled;
    public float mapX;
    public float mapY;
    [Range(0f, 360f)] public float mapFacingDegrees;
    [Range(-1f, 1f)] public float targetLocalRightSign = 1f;
    [Range(-1f, 1f)] public float targetLocalForwardSign = 1f;
    [Min(0.1f)] public float maximumDetectionDistanceMeters = 5f;
    [Range(0f, 1f)] public float confidence = 0.95f;

    public bool IsUsable =>
        enabled &&
        !string.IsNullOrWhiteSpace(targetName) &&
        maximumDetectionDistanceMeters > 0f &&
        Mathf.Abs(targetLocalRightSign) > 0.5f &&
        Mathf.Abs(targetLocalForwardSign) > 0.5f;
}

[Serializable]
public class VisualLocalizationAnchorCatalog
{
    public int schemaVersion = 1;
    public string coordinateConvention =
        "mapFacingDegrees is the map bearing of target local +Z after targetLocalForwardSign.";
    public VisualLocalizationAnchorDefinition[] anchors = Array.Empty<VisualLocalizationAnchorDefinition>();
}

public static class VisualLocalizationAnchorRegistry
{
    public const string ResourcePath = "Localization/VisualLocalizationAnchors";

    private static VisualLocalizationAnchorCatalog catalog;

    public static VisualLocalizationAnchorDefinition Find(string targetName)
    {
        if (string.IsNullOrWhiteSpace(targetName))
        {
            return null;
        }

        EnsureLoaded();
        return catalog.anchors.FirstOrDefault(anchor =>
            anchor != null &&
            anchor.IsUsable &&
            string.Equals(anchor.targetName, targetName, StringComparison.OrdinalIgnoreCase));
    }

    public static void Reload()
    {
        catalog = null;
        EnsureLoaded();
    }

    private static void EnsureLoaded()
    {
        if (catalog != null)
        {
            return;
        }

        TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
        catalog = asset != null
            ? JsonUtility.FromJson<VisualLocalizationAnchorCatalog>(asset.text)
            : null;
        if (catalog == null)
        {
            catalog = new VisualLocalizationAnchorCatalog();
        }
        if (catalog.anchors == null)
        {
            catalog.anchors = Array.Empty<VisualLocalizationAnchorDefinition>();
        }
    }
}

public static class VisualLocalizationAnchorSolver
{
    public static bool TrySolve(
        Transform targetTransform,
        Transform cameraTransform,
        VisualLocalizationAnchorDefinition definition,
        out Vector2 mapPosition,
        out float mapHeadingDegrees,
        out float targetDistanceMeters)
    {
        mapPosition = Vector2.zero;
        mapHeadingDegrees = 0f;
        targetDistanceMeters = -1f;
        if (targetTransform == null || cameraTransform == null ||
            definition == null || !definition.IsUsable)
        {
            return false;
        }

        Vector3 localCameraPosition = targetTransform.InverseTransformPoint(cameraTransform.position);
        targetDistanceMeters = localCameraPosition.magnitude;
        if (targetDistanceMeters > definition.maximumDetectionDistanceMeters)
        {
            return false;
        }

        float facingRadians = definition.mapFacingDegrees * Mathf.Deg2Rad;
        Vector2 mapForward = new Vector2(
            Mathf.Sin(facingRadians),
            Mathf.Cos(facingRadians));
        Vector2 mapRight = new Vector2(mapForward.y, -mapForward.x);
        mapForward *= Mathf.Sign(definition.targetLocalForwardSign);
        mapRight *= Mathf.Sign(definition.targetLocalRightSign);

        mapPosition =
            new Vector2(definition.mapX, definition.mapY) +
            mapRight * localCameraPosition.x +
            mapForward * localCameraPosition.z;

        Vector3 localCameraForward =
            targetTransform.InverseTransformDirection(cameraTransform.forward);
        Vector2 mapCameraForward =
            mapRight * localCameraForward.x +
            mapForward * localCameraForward.z;
        if (mapCameraForward.sqrMagnitude < 0.0001f)
        {
            return false;
        }

        mapHeadingDegrees = Mathf.Repeat(
            Mathf.Atan2(mapCameraForward.x, mapCameraForward.y) * Mathf.Rad2Deg,
            360f);
        return true;
    }
}
