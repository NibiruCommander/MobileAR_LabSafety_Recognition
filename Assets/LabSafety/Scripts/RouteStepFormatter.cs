using System.Collections.Generic;
using UnityEngine;

public struct RouteStepInfo
{
    public int stepNumber;
    public string directionLocalizationKey;
    public float relativeAngleDegrees;
    public bool hasRelativeAngle;
    public float distanceMeters;
    public Vector2 fromMapPosition;
    public Vector2 toMapPosition;
}

public static class RouteStepFormatter
{
    public static List<RouteStepInfo> BuildSteps(
        IReadOnlyList<LabNode> path,
        Vector2 currentMapPosition,
        bool hasHeading,
        float currentHeadingDegrees,
        int maxSteps)
    {
        List<RouteStepInfo> steps = new List<RouteStepInfo>();
        if (path == null || path.Count <= 1 || maxSteps <= 0)
        {
            return steps;
        }

        Vector2 previous = currentMapPosition;
        float previousBearing = currentHeadingDegrees;
        bool hasPreviousBearing = hasHeading;
        for (int i = 1; i < path.Count && steps.Count < maxSteps; i++)
        {
            LabNode node = path[i];
            if (node == null)
            {
                continue;
            }

            Vector2 delta = node.mapPosition - previous;
            if (delta.magnitude < 0.05f)
            {
                previous = node.mapPosition;
                continue;
            }

            float bearing = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;
            float relativeAngle = hasPreviousBearing
                ? GroundRouteMeshBuilder.GetRelativeTurnDegrees(previousBearing, bearing)
                : 0f;
            steps.Add(new RouteStepInfo
            {
                stepNumber = steps.Count + 1,
                directionLocalizationKey = GetDirectionLocalizationKey(relativeAngle, hasPreviousBearing),
                relativeAngleDegrees = relativeAngle,
                hasRelativeAngle = hasPreviousBearing,
                distanceMeters = delta.magnitude,
                fromMapPosition = previous,
                toMapPosition = node.mapPosition
            });
            previous = node.mapPosition;
            previousBearing = bearing;
            hasPreviousBearing = true;
        }

        return steps;
    }

    public static string GetDirectionLocalizationKey(float relativeAngle, bool hasRelativeAngle = true)
    {
        if (!hasRelativeAngle)
        {
            return "navigation.forward";
        }

        float absolute = Mathf.Abs(relativeAngle);
        if (absolute <= 25f) return "navigation.forward";
        if (absolute >= 145f) return "navigation.around";
        return relativeAngle < 0f ? "navigation.left" : "navigation.right";
    }
}
