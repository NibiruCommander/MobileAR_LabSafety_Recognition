using System.Collections.Generic;
using UnityEngine;

public static class GroundRouteMeshBuilder
{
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
