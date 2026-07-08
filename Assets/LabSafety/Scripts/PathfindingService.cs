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

    public bool TryGetNearestReachablePath(Vector2 startMapPosition, EmergencyPointType[] targetTypes, out List<LabNode> bestPath, out EmergencyPoint targetPoint)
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
            LabNode targetNode = mapData.GetNode(point.nodeId);
            if (targetNode == null)
            {
                continue;
            }

            List<LabNode> path = GetGridPath(startMapPosition, targetNode.mapPosition, point.id);
            if (path.Count == 0)
            {
                continue;
            }

            float cost = CalculatePathDistance(path);
            if (cost < bestCost)
            {
                bestCost = cost;
                bestPath = path;
                targetPoint = point;
            }
        }

        return targetPoint != null;
    }

    public bool TryGetReachablePathToPoint(Vector2 startMapPosition, string emergencyPointId, out List<LabNode> path, out EmergencyPoint targetPoint)
    {
        path = new List<LabNode>();
        targetPoint = mapData != null ? mapData.GetEmergencyPoint(emergencyPointId) : null;
        if (mapData == null || targetPoint == null)
        {
            return false;
        }

        LabNode targetNode = mapData.GetNode(targetPoint.nodeId);
        if (targetNode == null)
        {
            return false;
        }

        path = GetGridPath(startMapPosition, targetNode.mapPosition, targetPoint.id);
        return path.Count > 0;
    }

    public List<LabNode> GetGridPath(Vector2 startMapPosition, Vector2 targetMapPosition, string targetId = "target")
    {
        if (mapData == null)
        {
            return new List<LabNode>();
        }

        float cellSize = Mathf.Clamp(mapData.gridCellSize, 0.1f, 1f);
        int columns = Mathf.Max(1, Mathf.CeilToInt(mapData.mapSize.x / cellSize));
        int rows = Mathf.Max(1, Mathf.CeilToInt(mapData.mapSize.y / cellSize));
        if (columns * rows > 40000)
        {
            cellSize = Mathf.Sqrt(mapData.mapSize.x * mapData.mapSize.y / 30000f);
            columns = Mathf.Max(1, Mathf.CeilToInt(mapData.mapSize.x / cellSize));
            rows = Mathf.Max(1, Mathf.CeilToInt(mapData.mapSize.y / cellSize));
        }

        bool[] walkable = BuildWalkabilityGrid(columns, rows, cellSize);
        if (!TryFindNearestWalkableCell(startMapPosition, walkable, columns, rows, cellSize, out int startIndex, targetMapPosition) ||
            !TryFindNearestWalkableCell(targetMapPosition, walkable, columns, rows, cellSize, out int targetIndex, startMapPosition))
        {
            return new List<LabNode>();
        }

        List<int> cellPath = RunGridAStar(startIndex, targetIndex, walkable, columns, rows, cellSize);
        if (cellPath.Count == 0)
        {
            return new List<LabNode>();
        }

        Vector2 projectedStart = IsMapPositionWalkable(startMapPosition) ? ClampToMap(startMapPosition) : CellCenter(startIndex, columns, cellSize);
        Vector2 projectedTarget = IsMapPositionWalkable(targetMapPosition) ? ClampToMap(targetMapPosition) : CellCenter(targetIndex, columns, cellSize);
        List<Vector2> points = cellPath.Select(index => CellCenter(index, columns, cellSize)).ToList();
        if (points.Count == 0 || Vector2.Distance(projectedStart, points[0]) > cellSize * 0.2f)
        {
            points.Insert(0, projectedStart);
        }

        if (points.Count == 0 || Vector2.Distance(projectedTarget, points[points.Count - 1]) > cellSize * 0.2f)
        {
            points.Add(projectedTarget);
        }
        points = SimplifyPolyline(points, cellSize * 0.75f);
        points = SmoothLineOfSightPath(points);

        List<LabNode> nodes = new List<LabNode>();
        for (int i = 0; i < points.Count; i++)
        {
            nodes.Add(new LabNode
            {
                id = i == points.Count - 1 ? "route_" + targetId : "route_" + i,
                displayNameEN = i == 0 ? "Current Position" : i == points.Count - 1 ? "Destination" : "Waypoint",
                displayNameCN = i == 0 ? "当前位置" : i == points.Count - 1 ? "目的地" : "路径点",
                nodeType = i == points.Count - 1 ? LabNodeType.Exit : LabNodeType.Walkway,
                mapPosition = points[i],
                isWalkable = true
            });
        }

        return nodes;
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

    private bool[] BuildWalkabilityGrid(int columns, int rows, float cellSize)
    {
        bool[] walkable = new bool[columns * rows];
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                Vector2 position = CellCenterXY(x, y, cellSize);
                walkable[CellIndex(x, y, columns)] = IsMapPositionWalkable(position);
            }
        }

        return walkable;
    }

    public bool IsMapPositionWalkable(Vector2 position)
    {
        if (position.x < 0f || position.y < 0f || position.x > mapData.mapSize.x || position.y > mapData.mapSize.y)
        {
            return false;
        }

        float clearance = Mathf.Max(0.05f, mapData.humanClearanceRadius);
        foreach (MapObstacle obstacle in mapData.obstacles)
        {
            if (obstacle == null)
            {
                continue;
            }

            float obstacleClearance = GetObstacleClearance(obstacle, clearance);
            Vector2 half = obstacle.size * 0.5f + Vector2.one * obstacleClearance;
            Vector2 delta = position - obstacle.center;
            if (Mathf.Abs(delta.x) <= half.x && Mathf.Abs(delta.y) <= half.y)
            {
                return false;
            }
        }

        foreach (HazardPoint hazard in dynamicHazards)
        {
            if (Vector2.Distance(position, hazard.mapPosition) <= Mathf.Max(0.1f, hazard.radius))
            {
                return false;
            }
        }

        return true;
    }

    private static float GetObstacleClearance(MapObstacle obstacle, float defaultClearance)
    {
        if (obstacle == null)
        {
            return defaultClearance;
        }

        string type = obstacle.obstacleType ?? string.Empty;
        if (type == "wall" || type == "wall_or_storage")
        {
            return Mathf.Min(defaultClearance, 0.08f);
        }

        if (type == "stair_or_platform" || type == "platform")
        {
            return Mathf.Min(defaultClearance, 0.12f);
        }

        return defaultClearance;
    }

    public bool TryProjectToNearestWalkablePosition(Vector2 mapPosition, out Vector2 walkablePosition)
    {
        walkablePosition = mapPosition;
        if (mapData == null)
        {
            return false;
        }

        float cellSize = Mathf.Clamp(mapData.gridCellSize, 0.1f, 1f);
        int columns = Mathf.Max(1, Mathf.CeilToInt(mapData.mapSize.x / cellSize));
        int rows = Mathf.Max(1, Mathf.CeilToInt(mapData.mapSize.y / cellSize));
        bool[] walkable = BuildWalkabilityGrid(columns, rows, cellSize);
        if (!TryFindNearestWalkableCell(mapPosition, walkable, columns, rows, cellSize, out int index))
        {
            return false;
        }

        walkablePosition = CellCenter(index, columns, cellSize);
        return true;
    }

    private static List<int> RunGridAStar(int startIndex, int targetIndex, bool[] walkable, int columns, int rows, float cellSize)
    {
        int total = columns * rows;
        float[] gScore = Enumerable.Repeat(float.PositiveInfinity, total).ToArray();
        int[] cameFrom = Enumerable.Repeat(-1, total).ToArray();
        bool[] closed = new bool[total];
        List<int> open = new List<int> { startIndex };
        gScore[startIndex] = 0f;

        while (open.Count > 0)
        {
            int current = open.OrderBy(index => gScore[index] + GridHeuristic(index, targetIndex, columns, cellSize)).First();
            if (current == targetIndex)
            {
                return ReconstructCellPath(cameFrom, current);
            }

            open.Remove(current);
            closed[current] = true;
            GetCell(current, columns, out int cx, out int cy);

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                    {
                        continue;
                    }

                    int nx = cx + dx;
                    int ny = cy + dy;
                    if (nx < 0 || ny < 0 || nx >= columns || ny >= rows)
                    {
                        continue;
                    }

                    int neighbour = CellIndex(nx, ny, columns);
                    if (!walkable[neighbour] || closed[neighbour])
                    {
                        continue;
                    }

                    if (dx != 0 && dy != 0 &&
                        (!walkable[CellIndex(cx + dx, cy, columns)] || !walkable[CellIndex(cx, cy + dy, columns)]))
                    {
                        continue;
                    }

                    float movementCost = dx != 0 && dy != 0 ? cellSize * 1.4142f : cellSize;
                    float tentative = gScore[current] + movementCost;
                    if (tentative >= gScore[neighbour])
                    {
                        continue;
                    }

                    cameFrom[neighbour] = current;
                    gScore[neighbour] = tentative;
                    if (!open.Contains(neighbour))
                    {
                        open.Add(neighbour);
                    }
                }
            }
        }

        return new List<int>();
    }

    private bool TryFindNearestWalkableCell(Vector2 mapPosition, bool[] walkable, int columns, int rows, float cellSize, out int index)
    {
        return TryFindNearestWalkableCell(mapPosition, walkable, columns, rows, cellSize, out index, null);
    }

    private bool TryFindNearestWalkableCell(Vector2 mapPosition, bool[] walkable, int columns, int rows, float cellSize, out int index, Vector2? preferredFrom)
    {
        Vector2 clamped = ClampToMap(mapPosition);
        int cx = Mathf.Clamp(Mathf.FloorToInt(clamped.x / cellSize), 0, columns - 1);
        int cy = Mathf.Clamp(Mathf.FloorToInt(clamped.y / cellSize), 0, rows - 1);
        int centerIndex = CellIndex(cx, cy, columns);
        if (walkable[centerIndex])
        {
            index = centerIndex;
            return true;
        }

        int maxRadius = Mathf.Max(columns, rows);
        float bestDistance = float.PositiveInfinity;
        int bestIndex = -1;
        for (int radius = 1; radius <= maxRadius; radius++)
        {
            for (int y = Mathf.Max(0, cy - radius); y <= Mathf.Min(rows - 1, cy + radius); y++)
            {
                for (int x = Mathf.Max(0, cx - radius); x <= Mathf.Min(columns - 1, cx + radius); x++)
                {
                    if (Mathf.Abs(x - cx) != radius && Mathf.Abs(y - cy) != radius)
                    {
                        continue;
                    }

                    int candidate = CellIndex(x, y, columns);
                    if (!walkable[candidate])
                    {
                        continue;
                    }

                    Vector2 candidatePosition = CellCenter(candidate, columns, cellSize);
                    float distance = Vector2.Distance(clamped, candidatePosition);
                    if (preferredFrom.HasValue)
                    {
                        distance += Vector2.Distance(preferredFrom.Value, candidatePosition) * 0.08f;
                    }

                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        bestIndex = candidate;
                    }
                }
            }

            if (bestIndex >= 0)
            {
                index = bestIndex;
                return true;
            }
        }

        index = -1;
        return false;
    }

    private Vector2 ClampToMap(Vector2 position)
    {
        return new Vector2(Mathf.Clamp(position.x, 0f, mapData.mapSize.x), Mathf.Clamp(position.y, 0f, mapData.mapSize.y));
    }

    private static List<Vector2> SimplifyPolyline(List<Vector2> points, float tolerance)
    {
        if (points == null || points.Count <= 2)
        {
            return points ?? new List<Vector2>();
        }

        List<Vector2> simplified = new List<Vector2> { points[0] };
        Vector2 previousDirection = (points[1] - points[0]).normalized;
        for (int i = 1; i < points.Count - 1; i++)
        {
            Vector2 nextDirection = (points[i + 1] - points[i]).normalized;
            if (Vector2.Distance(points[i], simplified[simplified.Count - 1]) >= tolerance &&
                Mathf.Abs(Vector2.Dot(previousDirection, nextDirection)) < 0.985f)
            {
                simplified.Add(points[i]);
            }

            if (nextDirection.sqrMagnitude > 0.001f)
            {
                previousDirection = nextDirection;
            }
        }

        simplified.Add(points[points.Count - 1]);
        return simplified;
    }

    private List<Vector2> SmoothLineOfSightPath(List<Vector2> points)
    {
        if (points == null || points.Count <= 2)
        {
            return points ?? new List<Vector2>();
        }

        List<Vector2> smoothed = new List<Vector2> { points[0] };
        int anchor = 0;
        while (anchor < points.Count - 1)
        {
            int next = points.Count - 1;
            while (next > anchor + 1 && !IsSegmentWalkable(points[anchor], points[next]))
            {
                next--;
            }

            smoothed.Add(points[next]);
            anchor = next;
        }

        return smoothed;
    }

    private bool IsSegmentWalkable(Vector2 from, Vector2 to)
    {
        float distance = Vector2.Distance(from, to);
        if (distance < 0.01f)
        {
            return IsMapPositionWalkable(from);
        }

        float step = Mathf.Max(0.08f, Mathf.Clamp(mapData.gridCellSize, 0.1f, 1f) * 0.5f);
        int samples = Mathf.Max(2, Mathf.CeilToInt(distance / step));
        for (int i = 0; i <= samples; i++)
        {
            Vector2 point = Vector2.Lerp(from, to, i / (float)samples);
            if (!IsMapPositionWalkable(point))
            {
                return false;
            }
        }

        return true;
    }

    private static List<int> ReconstructCellPath(int[] cameFrom, int current)
    {
        List<int> path = new List<int>();
        while (current >= 0)
        {
            path.Add(current);
            current = cameFrom[current];
        }

        path.Reverse();
        return path;
    }

    private static float GridHeuristic(int from, int to, int columns, float cellSize)
    {
        return Vector2.Distance(CellCenter(from, columns, cellSize), CellCenter(to, columns, cellSize));
    }

    private static Vector2 CellCenter(int index, int columns, float cellSize)
    {
        GetCell(index, columns, out int x, out int y);
        return CellCenterXY(x, y, cellSize);
    }

    private static Vector2 CellCenterXY(int x, int y, float cellSize)
    {
        return new Vector2((x + 0.5f) * cellSize, (y + 0.5f) * cellSize);
    }

    private static int CellIndex(int x, int y, int columns)
    {
        return y * columns + x;
    }

    private static void GetCell(int index, int columns, out int x, out int y)
    {
        x = index % columns;
        y = index / columns;
    }

    private struct Neighbour
    {
        public LabNode node;
        public float cost;
    }
}
