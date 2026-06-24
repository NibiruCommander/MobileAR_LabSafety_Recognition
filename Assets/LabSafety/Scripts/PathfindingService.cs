using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class PathfindingService
{
    private readonly LabMapData mapData;
    private readonly List<HazardPoint> dynamicHazards = new List<HazardPoint>();

    public IReadOnlyList<HazardPoint> DynamicHazards => dynamicHazards;

    public PathfindingService(LabMapData data)
    {
        mapData = data;
    }

    public void SetDynamicHazards(IReadOnlyList<HazardPoint> hazards)
    {
        dynamicHazards.Clear();
        if (hazards != null)
        {
            dynamicHazards.AddRange(hazards.Where(hazard => hazard != null));
        }
    }

    public bool IsNodeBlockedByHazard(LabNode node)
    {
        if (node == null || node.blockedByHazard || !node.isWalkable)
        {
            return true;
        }

        return dynamicHazards.Any(hazard =>
            Vector2.Distance(node.mapPosition, hazard.mapPosition) <= Mathf.Max(0.1f, hazard.radius));
    }

    public List<LabNode> GetPathAvoidingHazards(string startNodeId, string targetNodeId)
    {
        LabNode start = mapData != null ? mapData.GetNode(startNodeId) : null;
        LabNode target = mapData != null ? mapData.GetNode(targetNodeId) : null;
        if (start == null || target == null || (start != target && IsNodeBlockedByHazard(target)))
        {
            return new List<LabNode>();
        }

        Dictionary<string, float> gScore = mapData.nodes.ToDictionary(node => node.id, _ => float.PositiveInfinity);
        Dictionary<string, string> cameFrom = new Dictionary<string, string>();
        List<LabNode> open = new List<LabNode> { start };
        gScore[start.id] = 0f;

        while (open.Count > 0)
        {
            LabNode current = open.OrderBy(node => gScore[node.id] + Heuristic(node, target)).First();
            if (current.id == target.id)
            {
                return ReconstructPath(cameFrom, current.id);
            }

            open.Remove(current);
            foreach (Neighbour neighbour in GetNeighbours(current))
            {
                // A user may start inside a marked danger radius, but routing cannot enter another blocked node.
                if (neighbour.node.id != start.id && IsNodeBlockedByHazard(neighbour.node))
                {
                    continue;
                }

                if (IsEdgeBlockedByHazard(current, neighbour.node, start))
                {
                    continue;
                }

                float tentative = gScore[current.id] + neighbour.cost + Mathf.Max(0f, neighbour.node.dangerCost);
                if (tentative >= gScore[neighbour.node.id])
                {
                    continue;
                }

                cameFrom[neighbour.node.id] = current.id;
                gScore[neighbour.node.id] = tentative;
                if (!open.Contains(neighbour.node))
                {
                    open.Add(neighbour.node);
                }
            }
        }

        return new List<LabNode>();
    }

    public List<LabNode> GetNearestReachablePath(string startNodeId, EmergencyPointType[] targetTypes)
    {
        TryGetNearestReachablePath(startNodeId, targetTypes, out List<LabNode> path, out _);
        return path;
    }

    public bool TryGetNearestReachablePath(string startNodeId, EmergencyPointType[] targetTypes, out List<LabNode> bestPath, out EmergencyPoint targetPoint)
    {
        bestPath = new List<LabNode>();
        targetPoint = null;
        float bestCost = float.PositiveInfinity;

        if (mapData == null || targetTypes == null)
        {
            return false;
        }

        foreach (EmergencyPoint point in mapData.emergencyPoints.Where(point => point != null && targetTypes.Contains(point.pointType)))
        {
            List<LabNode> path = GetPathAvoidingHazards(startNodeId, point.nodeId);
            if (path.Count == 0)
            {
                continue;
            }

            float cost = CalculatePathCost(path);
            if (cost < bestCost)
            {
                bestCost = cost;
                bestPath = path;
                targetPoint = point;
            }
        }

        return targetPoint != null;
    }

    public float CalculatePathDistance(IReadOnlyList<LabNode> path)
    {
        float total = 0f;
        if (path == null)
        {
            return total;
        }

        for (int i = 1; i < path.Count; i++)
        {
            total += Vector2.Distance(path[i - 1].mapPosition, path[i].mapPosition);
        }

        return total;
    }

    public float CalculatePathCost(IReadOnlyList<LabNode> path)
    {
        float total = 0f;
        if (path == null)
        {
            return total;
        }

        for (int i = 1; i < path.Count; i++)
        {
            LabNode from = path[i - 1];
            LabNode to = path[i];
            LabEdge edge = FindEdge(from.id, to.id);
            float multiplier = edge != null ? Mathf.Max(0.01f, edge.costMultiplier) : 1f;
            total += Vector2.Distance(from.mapPosition, to.mapPosition) * multiplier + Mathf.Max(0f, to.dangerCost);
        }

        return total;
    }

    public bool IsEdgeBlockedByHazard(LabNode from, LabNode to, LabNode startNode = null)
    {
        if (from == null || to == null)
        {
            return true;
        }

        foreach (HazardPoint hazard in dynamicHazards)
        {
            float radius = Mathf.Max(0.1f, hazard.radius);
            bool fromInside = Vector2.Distance(from.mapPosition, hazard.mapPosition) <= radius;
            bool toInside = Vector2.Distance(to.mapPosition, hazard.mapPosition) <= radius;

            // Do not trap a user whose simulated start node is already inside a newly marked hazard.
            if (startNode != null && from.id == startNode.id && fromInside && !toInside)
            {
                continue;
            }

            if (DistancePointToSegment(hazard.mapPosition, from.mapPosition, to.mapPosition) <= radius)
            {
                return true;
            }
        }

        return false;
    }

    private IEnumerable<Neighbour> GetNeighbours(LabNode node)
    {
        foreach (LabEdge edge in mapData.edges)
        {
            string neighbourId = null;
            if (edge.fromNodeId == node.id)
            {
                neighbourId = edge.toNodeId;
            }
            else if (edge.bidirectional && edge.toNodeId == node.id)
            {
                neighbourId = edge.fromNodeId;
            }

            LabNode neighbour = neighbourId != null ? mapData.GetNode(neighbourId) : null;
            if (neighbour != null)
            {
                yield return new Neighbour
                {
                    node = neighbour,
                    cost = Vector2.Distance(node.mapPosition, neighbour.mapPosition) * Mathf.Max(0.01f, edge.costMultiplier)
                };
            }
        }
    }

    private LabEdge FindEdge(string fromId, string toId)
    {
        return mapData.edges.FirstOrDefault(edge =>
            (edge.fromNodeId == fromId && edge.toNodeId == toId) ||
            (edge.bidirectional && edge.fromNodeId == toId && edge.toNodeId == fromId));
    }

    private static float DistancePointToSegment(Vector2 point, Vector2 segmentStart, Vector2 segmentEnd)
    {
        Vector2 segment = segmentEnd - segmentStart;
        if (segment.sqrMagnitude < 0.0001f)
        {
            return Vector2.Distance(point, segmentStart);
        }

        float t = Mathf.Clamp01(Vector2.Dot(point - segmentStart, segment) / segment.sqrMagnitude);
        return Vector2.Distance(point, segmentStart + segment * t);
    }

    private List<LabNode> ReconstructPath(Dictionary<string, string> cameFrom, string currentId)
    {
        List<LabNode> path = new List<LabNode>();
        while (!string.IsNullOrWhiteSpace(currentId))
        {
            LabNode node = mapData.GetNode(currentId);
            if (node != null)
            {
                path.Add(node);
            }

            currentId = cameFrom.TryGetValue(currentId, out string previousId) ? previousId : null;
        }

        path.Reverse();
        return path;
    }

    private static float Heuristic(LabNode from, LabNode to)
    {
        return Vector2.Distance(from.mapPosition, to.mapPosition);
    }

    private struct Neighbour
    {
        public LabNode node;
        public float cost;
    }
}
