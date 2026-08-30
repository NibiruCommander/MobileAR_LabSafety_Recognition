using System.Collections.Generic;
using UnityEngine;

public static class GroundRouteMeshBuilder
{
    public static Vector3 MapDeltaToMapLocal(Vector2 mapDelta, float mapUnitsPerMeter)
    {
        float scale = Mathf.Max(0.01f, mapUnitsPerMeter);
        return new Vector3(mapDelta.x / scale, 0f, mapDelta.y / scale);
    }

    public static Vector3 MapDeltaToRouteLocal(Vector2 mapDelta, float headingDegrees, float mapUnitsPerMeter)
    {
        float radians = headingDegrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians);
        float sin = Mathf.Sin(radians);
        float scale = Mathf.Max(0.01f, mapUnitsPerMeter);
        return new Vector3(
            (mapDelta.x * cos - mapDelta.y * sin) / scale,
            0f,
            (mapDelta.x * sin + mapDelta.y * cos) / scale);
    }

    public static float GetRelativeTurnDegrees(float currentHeadingDegrees, float targetBearingDegrees)
    {
        return Mathf.DeltaAngle(currentHeadingDegrees, targetBearingDegrees);
    }

    public static float GetVisualTurnAmount(float relativeTurnDegrees)
    {
        float absolute = Mathf.Abs(relativeTurnDegrees);
        return absolute >= 145f
            ? Mathf.Sign(Mathf.Approximately(relativeTurnDegrees, 0f) ? 1f : relativeTurnDegrees)
            : Mathf.Clamp(relativeTurnDegrees / 55f, -1f, 1f);
    }

    public static Mesh BuildRibbon(float turnDegrees, float length, float width, int segmentCount)
    {
        segmentCount = Mathf.Max(4, segmentCount);
        BuildPath(turnDegrees, length, segmentCount, out Vector3[] centers, out Vector3[] directions);

        List<Vector3> vertices = new List<Vector3>((segmentCount + 1) * 2);
        List<Vector2> uvs = new List<Vector2>((segmentCount + 1) * 2);
        List<int> triangles = new List<int>(segmentCount * 6);
        for (int i = 0; i <= segmentCount; i++)
        {
            Vector3 right = Vector3.Cross(Vector3.up, directions[i]).normalized;
            float halfWidth = width * Mathf.Lerp(0.42f, 0.5f, i / (float)segmentCount);
            vertices.Add(centers[i] - right * halfWidth);
            vertices.Add(centers[i] + right * halfWidth);
            uvs.Add(new Vector2(0f, i / (float)segmentCount));
            uvs.Add(new Vector2(1f, i / (float)segmentCount));

            if (i == segmentCount)
            {
                continue;
            }

            int start = i * 2;
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 1);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        Mesh mesh = new Mesh { name = "AR Ground Route Ribbon" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    public static Mesh BuildChevrons(float turnDegrees, float length, float width, int segmentCount)
    {
        segmentCount = Mathf.Max(6, segmentCount);
        BuildPath(turnDegrees, length, segmentCount, out Vector3[] centers, out Vector3[] directions);
        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();

        int[] arrowIndices = { segmentCount / 4, segmentCount / 2, segmentCount * 3 / 4 };
        foreach (int rawIndex in arrowIndices)
        {
            int index = Mathf.Clamp(rawIndex, 1, segmentCount - 1);
            Vector3 center = centers[index] + Vector3.up * 0.006f;
            Vector3 forward = directions[index].normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            float arrowWidth = width * 0.34f;
            float arrowLength = Mathf.Min(0.34f, length / segmentCount * 1.5f);
            int start = vertices.Count;

            vertices.Add(center + forward * arrowLength);
            vertices.Add(center - forward * arrowLength * 0.35f + right * arrowWidth);
            vertices.Add(center - forward * arrowLength * 0.02f);
            vertices.Add(center - forward * arrowLength * 0.35f - right * arrowWidth);
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        Mesh mesh = new Mesh { name = "AR Ground Route Chevrons" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    public static Mesh BuildRibbon(IReadOnlyList<Vector3> path, float width)
    {
        Mesh mesh = new Mesh { name = "AR Ground Route Ribbon" };
        if (path == null || path.Count < 2)
        {
            return mesh;
        }

        Vector3[] directions = BuildPolylineDirections(path);
        List<Vector3> vertices = new List<Vector3>(path.Count * 2);
        List<Vector2> uvs = new List<Vector2>(path.Count * 2);
        List<int> triangles = new List<int>((path.Count - 1) * 6);
        float totalLength = GetPolylineLength(path);
        float traversed = 0f;
        for (int i = 0; i < path.Count; i++)
        {
            if (i > 0)
            {
                traversed += Vector3.Distance(path[i - 1], path[i]);
            }

            Vector3 right = Vector3.Cross(Vector3.up, directions[i]).normalized;
            float halfWidth = width * 0.5f;
            vertices.Add(path[i] - right * halfWidth);
            vertices.Add(path[i] + right * halfWidth);
            float v = traversed / Mathf.Max(0.01f, totalLength);
            uvs.Add(new Vector2(0f, v));
            uvs.Add(new Vector2(1f, v));
            if (i >= path.Count - 1)
            {
                continue;
            }

            int start = i * 2;
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 1);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    public static List<Vector3> RoundCorners(IReadOnlyList<Vector3> path, float radius, int cornerSegments)
    {
        List<Vector3> rounded = new List<Vector3>();
        if (path == null || path.Count == 0)
        {
            return rounded;
        }

        rounded.Add(path[0]);
        if (path.Count < 3 || radius <= 0.001f)
        {
            for (int i = 1; i < path.Count; i++) rounded.Add(path[i]);
            return rounded;
        }

        cornerSegments = Mathf.Max(2, cornerSegments);
        for (int i = 1; i < path.Count - 1; i++)
        {
            Vector3 corner = path[i];
            Vector3 incoming = corner - path[i - 1];
            Vector3 outgoing = path[i + 1] - corner;
            float incomingLength = incoming.magnitude;
            float outgoingLength = outgoing.magnitude;
            if (incomingLength <= 0.001f || outgoingLength <= 0.001f)
            {
                continue;
            }

            Vector3 incomingDirection = incoming / incomingLength;
            Vector3 outgoingDirection = outgoing / outgoingLength;
            float turnAngle = Vector3.Angle(incomingDirection, outgoingDirection);
            if (turnAngle < 3f || turnAngle > 177f)
            {
                rounded.Add(corner);
                continue;
            }

            float cornerDistance = Mathf.Min(radius, Mathf.Min(incomingLength, outgoingLength) * 0.42f);
            Vector3 entry = corner - incomingDirection * cornerDistance;
            Vector3 exit = corner + outgoingDirection * cornerDistance;
            if (Vector3.Distance(rounded[rounded.Count - 1], entry) > 0.001f)
            {
                rounded.Add(entry);
            }

            for (int segment = 1; segment <= cornerSegments; segment++)
            {
                float t = segment / (float)cornerSegments;
                float inverse = 1f - t;
                Vector3 point = inverse * inverse * entry +
                    2f * inverse * t * corner +
                    t * t * exit;
                rounded.Add(point);
            }
        }

        if (Vector3.Distance(rounded[rounded.Count - 1], path[path.Count - 1]) > 0.001f)
        {
            rounded.Add(path[path.Count - 1]);
        }
        return rounded;
    }

    public static Mesh BuildChevrons(IReadOnlyList<Vector3> path, float width, float spacing = 1.35f)
    {
        Mesh mesh = new Mesh { name = "AR Ground Route Chevrons" };
        if (path == null || path.Count < 2)
        {
            return mesh;
        }

        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();
        float totalLength = GetPolylineLength(path);
        float distance = Mathf.Min(0.75f, totalLength * 0.35f);
        while (distance < totalLength - 0.15f)
        {
            SamplePolyline(path, distance, out Vector3 center, out Vector3 forward);
            center += Vector3.up * 0.006f;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            float arrowWidth = width * 0.34f;
            float arrowLength = Mathf.Min(0.38f, spacing * 0.3f);
            int start = vertices.Count;
            vertices.Add(center + forward * arrowLength);
            vertices.Add(center - forward * arrowLength * 0.35f + right * arrowWidth);
            vertices.Add(center - forward * arrowLength * 0.02f);
            vertices.Add(center - forward * arrowLength * 0.35f - right * arrowWidth);
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
            distance += Mathf.Max(0.7f, spacing);
        }

        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Vector3[] BuildPolylineDirections(IReadOnlyList<Vector3> path)
    {
        Vector3[] directions = new Vector3[path.Count];
        for (int i = 0; i < path.Count; i++)
        {
            Vector3 direction;
            if (i == 0) direction = path[1] - path[0];
            else if (i == path.Count - 1) direction = path[i] - path[i - 1];
            else direction = path[i + 1] - path[i - 1];
            directions[i] = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        }
        return directions;
    }

    private static float GetPolylineLength(IReadOnlyList<Vector3> path)
    {
        float length = 0f;
        for (int i = 1; i < path.Count; i++)
        {
            length += Vector3.Distance(path[i - 1], path[i]);
        }
        return length;
    }

    private static void SamplePolyline(IReadOnlyList<Vector3> path, float distance, out Vector3 point, out Vector3 direction)
    {
        float traversed = 0f;
        for (int i = 1; i < path.Count; i++)
        {
            Vector3 segment = path[i] - path[i - 1];
            float segmentLength = segment.magnitude;
            if (traversed + segmentLength >= distance && segmentLength > 0.0001f)
            {
                direction = segment / segmentLength;
                point = Vector3.Lerp(path[i - 1], path[i], (distance - traversed) / segmentLength);
                return;
            }
            traversed += segmentLength;
        }

        direction = (path[path.Count - 1] - path[path.Count - 2]).normalized;
        point = path[path.Count - 1];
    }

    private static void BuildPath(float turnDegrees, float length, int segmentCount, out Vector3[] centers, out Vector3[] directions)
    {
        float clampedTurn = Mathf.Clamp(Mathf.DeltaAngle(0f, turnDegrees), -165f, 165f);
        centers = new Vector3[segmentCount + 1];
        directions = new Vector3[segmentCount + 1];
        float step = length / segmentCount;
        centers[0] = Vector3.zero;

        for (int i = 0; i <= segmentCount; i++)
        {
            float t = i / (float)segmentCount;
            float eased = t * t * (3f - 2f * t);
            float angle = clampedTurn * eased * Mathf.Deg2Rad;
            directions[i] = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            if (i > 0)
            {
                centers[i] = centers[i - 1] + (directions[i - 1] + directions[i]).normalized * step;
            }
        }
    }
}
