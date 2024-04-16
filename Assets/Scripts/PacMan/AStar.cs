#define C_SPACE_OBSTACLE_MAP
// #define DEBUG_BOUNDS
using System.Collections.Generic;
using UnityEngine;
using System;
using System.Linq;
using System.Numerics;
using Scripts.Map;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;

public class Node
{
    public Vector2 GridPosition { get; set; }
    public List<Node> Neighbors { get; set; }

    public Node(Vector2 gridPos)
    {
        GridPosition = gridPos;
        Neighbors = new List<Node>();
    }

    public static float Distance(Node a, Node b)
    {
        return Vector2.Distance(a.GridPosition, b.GridPosition);
    }

    public static Vector2 RoundVector2(Vector2 vector)
    {
        return new Vector2((float)Math.Round(vector.x, 3), (float)Math.Round(vector.y, 3));
    }
}

public class State
{
    public Node CurrentNode;
    public float Cost;
    public State Parent;
    public float TotalEstimate;

    public State(Node node, float cost, State parent)
    {
        CurrentNode = node;
        Cost = cost;
        Parent = parent;
    }
}

public class StatePriorityQueue
{
    private List<State> elements = new List<State>();

    public int Count => elements.Count;

    public void Add(State state)
    {
        elements.Add(state);
        elements.Sort((a, b) => a.TotalEstimate.CompareTo(b.TotalEstimate));
    }

    public State Pop()
    {
        var item = elements[0];
        elements.RemoveAt(0);
        return item;
    }
}

public class AStar
{
    private Dictionary<Vector2, Node> m_Graph;
    private Vector2 m_StartPosition;    //local
    private Vector2 m_GoalPosition;
    private MapManager m_MapManager;
    private ObstacleMap m_ObstacleMap;
    private bool m_Initialized = false;
    private List<Node> m_Path;
    private float m_Clearance = .75f;
    public float[] velocities = null;
    //private int m_LookAhead = 3;
    //private float m_TriggerTurningAngle = 20f;

    private void DrawBounds(Bounds bounds, Color color, float delay)
    {
        Vector3 v3FrontTopLeft = m_MapManager.grid.LocalToWorld(new Vector3(bounds.min.x, bounds.max.y, bounds.min.z));
        Vector3 v3FrontTopRight = m_MapManager.grid.LocalToWorld(new Vector3(bounds.max.x, bounds.max.y, bounds.min.z));
        Vector3 v3FrontBottomLeft = m_MapManager.grid.LocalToWorld(new Vector3(bounds.min.x, bounds.min.y, bounds.min.z));
        Vector3 v3FrontBottomRight = m_MapManager.grid.LocalToWorld(new Vector3(bounds.max.x, bounds.min.y, bounds.min.z));
        Vector3 v3BackTopLeft = m_MapManager.grid.LocalToWorld(new Vector3(bounds.min.x, bounds.max.y, bounds.max.z));
        Vector3 v3BackTopRight = m_MapManager.grid.LocalToWorld(new Vector3(bounds.max.x, bounds.max.y, bounds.max.z));
        Vector3 v3BackBottomLeft = m_MapManager.grid.LocalToWorld(new Vector3(bounds.min.x, bounds.min.y, bounds.max.z));
        Vector3 v3BackBottomRight = m_MapManager.grid.LocalToWorld(new Vector3(bounds.max.x, bounds.min.y, bounds.max.z));


        Debug.DrawLine(v3FrontTopLeft, v3FrontTopRight, color, delay);
        Debug.DrawLine(v3FrontTopRight, v3FrontBottomRight, color, delay);
        Debug.DrawLine(v3FrontBottomRight, v3FrontBottomLeft, color, delay);
        Debug.DrawLine(v3FrontBottomLeft, v3FrontTopLeft, color, delay);

        Debug.DrawLine(v3BackTopLeft, v3BackTopRight, color, delay);
        Debug.DrawLine(v3BackTopRight, v3BackBottomRight, color, delay);
        Debug.DrawLine(v3BackBottomRight, v3BackBottomLeft, color, delay);
        Debug.DrawLine(v3BackBottomLeft, v3BackTopLeft, color, delay);

        Debug.DrawLine(v3FrontTopLeft, v3BackTopLeft, color, delay);
        Debug.DrawLine(v3FrontTopRight, v3BackTopRight, color, delay);
        Debug.DrawLine(v3FrontBottomRight, v3BackBottomRight, color, delay);
        Debug.DrawLine(v3FrontBottomLeft, v3BackBottomLeft, color, delay);
    }


    private void InitializeGraph()
    {
        m_Graph = new Dictionary<Vector2, Node>();

        float girdSizeX = m_MapManager.grid.cellSize.x;
        float girdSizeY = m_MapManager.grid.cellSize.y;
        float girdSizeZ = m_MapManager.grid.cellSize.z;

        // Add all the free nodes to the graph

        foreach (var posThreeDimCell in m_ObstacleMap.cellBounds.allPositionsWithin)
        {
            var posThreeDimLocal = m_MapManager.grid.CellToLocal(posThreeDimCell);
            ObstacleMap.Traversability status = m_ObstacleMap.IsCellTraversable(new Vector2Int(posThreeDimCell.x, posThreeDimCell.y));

            if (status != ObstacleMap.Traversability.Blocked)
            {
                Vector3 cellCenterLocal = new Vector3(posThreeDimLocal.x + girdSizeX / 2, posThreeDimLocal.y, posThreeDimLocal.z + girdSizeZ / 2);
                List<GameObject> objectsInCell = m_ObstacleMap.gameGameObjectsPerCell[new Vector2Int((int)posThreeDimCell.x, (int)posThreeDimCell.y)];

                bool isCenterFree = true;
                if (status == ObstacleMap.Traversability.Partial)
                {
                    foreach (GameObject obj in objectsInCell)
                    {
                        // Convert the world bounds of the object to local bounds
                        Bounds worldBounds = obj.GetComponent<Renderer>().bounds;
                        Bounds localBounds = new Bounds(
                            m_ObstacleMap.mapGrid.WorldToLocal(worldBounds.center),
                            m_ObstacleMap.mapGrid.WorldToLocal(worldBounds.size)
                        );

                        if (localBounds.Contains(cellCenterLocal))
                        {
                            isCenterFree = false;
                            break;
                        }
                    }
                }

                if (isCenterFree)
                {
                    Vector2 gridPos = Node.RoundVector2(new Vector2(cellCenterLocal.x, cellCenterLocal.z));

                    if (!m_Graph.ContainsKey(gridPos))
                    {
                        Node node = new Node(gridPos);
                        m_Graph.Add(gridPos, node);
                    }
                }
            }
        }


        if (!m_Graph.ContainsKey(m_StartPosition))
        {
            Node node = new Node(m_StartPosition);
            m_Graph.Add(m_StartPosition, node);
        }
        if (!m_Graph.ContainsKey(m_GoalPosition))
        {
            Node node = new Node(m_GoalPosition);
            m_Graph.Add(m_GoalPosition, node);
        }

        // Remove nodes that lead to collisions with the car
#if C_SPACE_OBSTACLE_MAP

        List<GameObject> obstacleObjects = m_ObstacleMap.obstacleObjects;
        // added some new objectnames so the astar path wont be blocked by them      2024.04.10
        foreach (GameObject obj in obstacleObjects)
        {
            if (
                !obj.name.Contains("startBlock") &&
                !obj.name.Contains("Capsule") &&
                !obj.name.Contains("Food") &&
                !obj.name.Contains("Ghost") &&
                !obj.name.Contains("Sphere") &&
                !obj.name.Contains("Pacman") &&
                !obj.name.Contains("Target") &&
                !obj.name.Contains("ghostModel"))
            {
                Bounds worldBound = obj.GetComponent<Renderer>().bounds;
                Bounds localBound = new Bounds(
                    m_MapManager.grid.WorldToLocal(worldBound.center),
                    m_MapManager.grid.WorldToLocal(new Vector3(worldBound.size.x + m_Clearance, worldBound.size.y + m_Clearance, worldBound.size.z + m_Clearance))
                );
#if DEBUG_BOUNDS
                    DrawBounds(localBound, Color.white, 1500f);
#endif
                for (float x = localBound.min.x; x <= localBound.max.x + girdSizeX; x += girdSizeX)
                {
                    for (float z = localBound.min.z; z <= localBound.max.z + girdSizeX; z += girdSizeZ)
                    {
                        // Debug.DrawLine( mapManager.grid.LocalToWorld(new Vector3(x -halfSize, 0, z + halfSize)), mapManager.grid.LocalToWorld(new Vector3(x+halfSize, 0, z-halfSize)), Color.red, 10000f);
                        // Debug.DrawLine( mapManager.grid.LocalToWorld(new Vector3(x -halfSize, 0, z -halfSize)), mapManager.grid.LocalToWorld(new Vector3(x +halfSize, 0, z +halfSize)), Color.red,10000f);
                        Vector3 pointInside = new Vector3(x, 0, z);
                        Vector3 posLocal = (new Vector3(Mathf.Floor(x / girdSizeX) * girdSizeX + girdSizeX / 2, 0, Mathf.Floor(z / girdSizeZ) * girdSizeZ + girdSizeZ / 2));
                        if (posLocal.x <= localBound.max.x && posLocal.x >= localBound.min.x && posLocal.z <= localBound.max.z && posLocal.z >= localBound.min.z)
                        {
                            Vector2 gridPosS = Node.RoundVector2(new Vector2(posLocal.x, posLocal.z));
                            // Debug.DrawLine( mapManager.grid.LocalToWorld(new Vector3(posLocal.x -halfSize, 0, posLocal.z + halfSize)), mapManager.grid.LocalToWorld(new Vector3(posLocal.x+halfSize, 0, posLocal.z-halfSize)), Color.blue, 10000f);
                            // Debug.DrawLine( mapManager.grid.LocalToWorld(new Vector3(posLocal.x -halfSize, 0, posLocal.z -halfSize)), mapManager.grid.LocalToWorld(new Vector3(posLocal.x +halfSize, 0, posLocal.z +halfSize)), Color.blue,10000f);

                            if (m_Graph.ContainsKey(gridPosS))
                            {
                                m_Graph.Remove(gridPosS);
                            }
                        }
                    }
                }
            }
        }

#endif


    }

    private bool IsDiagonal(Vector2 dir)
    {
        return Mathf.Abs(dir.x) == Mathf.Abs(dir.y);
    }

    private bool AreIntermediateNodesPresent(Vector2 start, Vector2 end)
    {
        Vector2 intermediate1 = Node.RoundVector2(new Vector2(start.x, end.y));
        Vector2 intermediate2 = Node.RoundVector2(new Vector2(end.x, start.y));
        return m_Graph.ContainsKey(intermediate1) && m_Graph.ContainsKey(intermediate2);
    }

    private bool IsLineOfSightClear(Vector3 start, Vector3 end)
    {
        RaycastHit hit;
        Vector3 direction = end - start;
        float distance = direction.magnitude;

        if (Physics.Raycast(start, direction.normalized, out hit, distance))
        {
            if (m_ObstacleMap.obstacleObjects.Contains(hit.collider.gameObject))
            {
                return false;
            }
        }
        return true;
    }

    private Node FindClosestNode(Vector3 point)
    {
        // TODO: use a Vector2 input param
        Node closestNode = null;
        Vector2 closestNodePos = new Vector2(point.x, point.z);
        float minDistance = float.MaxValue;
        float distance = float.MaxValue;

        foreach (var node in m_Graph.Values)
        {
            distance = Vector2.Distance(closestNodePos, node.GridPosition);
            if (distance < minDistance && distance != 0)
            {
                minDistance = distance;
                closestNode = node;
            }
        }
        return closestNode;
    }

    private void ConnectToClosestNodes()
    {

        var start = new Vector3(m_StartPosition.x, 0, m_StartPosition.y);
        var goal = new Vector3(m_GoalPosition.x, 0, m_GoalPosition.y);

        Node closestNodeToStart = FindClosestNode(start);
        Node closestNodeToGoal = FindClosestNode(goal);

        Vector3 closestNodeWorldPos = m_MapManager.grid.LocalToWorld(new Vector3(closestNodeToStart.GridPosition.x, 0, closestNodeToStart.GridPosition.y));
        Vector3 startWorldPos = m_MapManager.grid.LocalToWorld(new Vector3(start.x, 0, start.z));

        Vector2 startGridPos = new Vector2(start.x, start.z);
        Vector2 closeStartGridPos = new Vector2(closestNodeToStart.GridPosition.x, closestNodeToStart.GridPosition.y);
        if (!m_Graph.ContainsKey(startGridPos))
        {
            m_Graph.Add(startGridPos, new Node(startGridPos));
        }
        Node startnode = m_Graph[startGridPos];
        startnode.Neighbors.Add(m_Graph[closeStartGridPos]);

        Debug.DrawLine(startWorldPos, closestNodeWorldPos, Color.black, 10f);

        Vector3 closestNodeWorldPosG = m_MapManager.grid.LocalToWorld(new Vector3(closestNodeToGoal.GridPosition.x, 0, closestNodeToGoal.GridPosition.y));
        Vector3 goalWorldPos = m_MapManager.grid.LocalToWorld(new Vector3(goal.x, 0, goal.z));

        Vector2 goalGridPos = new Vector2(goal.x, goal.z);
        Vector2 closeGoalGridPos = new Vector2(closestNodeToGoal.GridPosition.x, closestNodeToGoal.GridPosition.y);
        if (!m_Graph.ContainsKey(goalGridPos))
        {
            m_Graph.Add(goalGridPos, new Node(goalGridPos));
        }
        Node goalNode = m_Graph[goalGridPos];
        goalNode.Neighbors.Add(m_Graph[closeGoalGridPos]);

        Debug.DrawLine(goalWorldPos, closestNodeWorldPosG, Color.black, 10f);

    }


    private void ConnectNodes()
    {

        float gridCellSize = m_MapManager.grid.cellSize.x;
        float girdSizeY = m_MapManager.grid.cellSize.y;
        float girdSizeZ = m_MapManager.grid.cellSize.z;
        Vector2[] directions = {
                new Vector2(gridCellSize, 0),
                new Vector2(-gridCellSize, 0),
                new Vector2(0, gridCellSize),
                new Vector2(0, -gridCellSize),
                new Vector2(gridCellSize, gridCellSize),
                new Vector2(-gridCellSize, gridCellSize),
                new Vector2(-gridCellSize, -gridCellSize),
                new Vector2(gridCellSize, -gridCellSize)
            };

        foreach (var grap in m_Graph)
        {

            // key is the current node's Vector2 position, same as node.gridPosition
            Vector2 key = grap.Key;
            Node node = grap.Value;
            Dictionary<Vector2, Node> graphRef = m_Graph;
            // current node's World position
            Vector3 nodeWorldPos = m_MapManager.grid.LocalToWorld(new Vector3(key.x, 0, key.y));

            foreach (var dir in directions)
            {
                Vector2 neighborPos = key + dir;
                Vector2 neighborPos_round = Node.RoundVector2(neighborPos);


                if (m_Graph.ContainsKey(neighborPos_round))
                {
                    Vector3 neighborLocalPos_V3 = new Vector3(neighborPos_round.x, 0, neighborPos_round.y);
                    Vector3 neighborWorldPos = m_MapManager.grid.LocalToWorld(neighborLocalPos_V3);
                    // Perform a raycast to check if the line of sight is clear
                    if (IsLineOfSightClear(nodeWorldPos, neighborWorldPos))
                    {
                        if ((IsDiagonal(dir) ? AreIntermediateNodesPresent(key, neighborPos) : true))
                        {
                            //Debug.DrawLine(nodeWorldPos, neighborWorldPos, Color.green, 70000f);
                            node.Neighbors.Add(m_Graph[neighborPos_round]);
                        }
                    }
                }
            }
        }
        ConnectToClosestNodes();
    }

    private float Heuristic(Node current, Node goal)
    {
        float cost = Vector2.Distance(current.GridPosition, goal.GridPosition);
        return cost;
    }

    private IEnumerable<State> GenerateSuccessorStates(State currentState)
    {
        var successors = new List<State>();
        foreach (var neighbor in currentState.CurrentNode.Neighbors)
        {
            float newCost = currentState.Cost + Node.Distance(currentState.CurrentNode, neighbor);
            successors.Add(new State(neighbor, newCost, currentState));
        }
        return successors;
    }

    private List<Node> AStarSearch()
    {

        if (!m_Initialized)
        {
            Debug.Log("A* was not initialized!");
            return null;
        }

        // Debug.Log("**********  A*  ********************");

        StatePriorityQueue openSet = new StatePriorityQueue();
        HashSet<Node> closedSet = new HashSet<Node>();

        Node startNode = FindClosestNode(new Vector3(m_StartPosition.x, 0, m_StartPosition.y));
        Node goalNode = FindClosestNode(new Vector3(m_GoalPosition.x, 0, m_GoalPosition.y));

        State startState = new State(startNode, 0, null);
        startState.TotalEstimate = startState.Cost + Heuristic(startNode, goalNode);
        openSet.Add(startState);
        State currentState = null;
        State goalState = null;
        while (openSet.Count > 0)
        {
            currentState = openSet.Pop();

            if (currentState.CurrentNode == goalNode)
            {
                goalState = currentState;
                break;
            }

            if (closedSet.Contains(currentState.CurrentNode)) continue;
            closedSet.Add(currentState.CurrentNode);

            foreach (var nextState in GenerateSuccessorStates(currentState))
            {
                nextState.TotalEstimate = nextState.Cost + Heuristic(nextState.CurrentNode, goalNode);
                if (!closedSet.Contains(nextState.CurrentNode))
                {
                    openSet.Add(nextState);
                }
            }
        }

        List<Node> path = new List<Node>();
        while (goalState != null)
        {
            path.Add(goalState.CurrentNode);
            goalState = goalState.Parent;
        }

        path.Reverse();
        // Debug.Log("Path Length: " + path.Count);
        return path;

    }

    public List<Vector3> AStarRun()
    {
        
        
        m_Path = AStarSearch();

        List<Vector3> pathVector3 = new List<Vector3>();

        for (int i = 0; i < m_Path.Count - 1; i++)
        {
            Vector3 fromPos = new Vector3(m_Path[i].GridPosition.x, 0, m_Path[i].GridPosition.y);
            Vector3 toPos = new Vector3(m_Path[i + 1].GridPosition.x, 0, m_Path[i + 1].GridPosition.y);
            Vector3 worldPos = fromPos;
            pathVector3.Add(worldPos);
        }
        pathVector3.Add(new Vector3(m_GoalPosition.x, 0, m_GoalPosition.y));

        var pathPostProcessed = AStarPost(pathVector3);
        return pathPostProcessed;
    }

    private bool IsLineCrossingObjectBounds(Vector3 start, Vector3 end)
    {

        
        var allObjects = m_ObstacleMap.obstacleObjects;
        var line = new Ray(start, end - start);
        float lineLength = Vector3.Distance(start, end);

        foreach (var obj in allObjects)
        {
            if (!(
                    obj.name.Contains("Target") ||
                  obj.name.Contains("Capsule") ||
                  obj.name.Contains("Food") ||
                  obj.name.Contains("Sphere") ||
                  obj.name.Contains("startBlock") ||
                  obj.name.Contains("Pacman")))
            {
                Bounds worldBound = obj.GetComponent<Renderer>().bounds;
                Bounds localBound = new Bounds(
                    m_MapManager.grid.WorldToLocal(worldBound.center),
                    m_MapManager.grid.WorldToLocal(new Vector3(worldBound.size.x + 3f, worldBound.size.y + 3f, worldBound.size.z + 3f))
                );

                if (obj.GetComponent<Collider>() != null)
                {
                    if (localBound.IntersectRay(line, out float distance))
                    {
                        if (distance <= lineLength)
                        {
                            return true; // Line intersects with the object's bounds
                        }
                    }
                }
            }
        }

        return false; // No intersection with any object's bounds
    }

    private List<Vector3> AStarPost(List<Vector3> myPath)
    {
        int k = 0;
        List<Vector3> t = new List<Vector3>();
        t.Add(myPath[0]);
        for (int i = 1; i < myPath.Count - 1; i++)
        {
            if (IsLineCrossingObjectBounds(t[k], myPath[i + 1]))
            {
                k++;
                t.Add(myPath[i]);
            }
        }
        t.Add(myPath[^1]);
        return t;
    }

    public float[] GenerateVelocityVector(float constantVelocity)
    {
        velocities = new float[m_Path.Count];
        for (int i = 0; i < m_Path.Count; i++)
        {
            velocities[i] = constantVelocity;
        }

        return velocities;
    }

    public static List<Vector3> InterpolatePath(List<Vector3> nodes, float velocity)
    {
        List<Vector3> path = new List<Vector3>();

        for (int i = 0; i < nodes.Count - 1; i++)
        {
            float distance = Vector3.Distance(nodes[i], nodes[i + 1]);
            int pointsBetween = (int)Math.Floor(distance / velocity / Time.fixedDeltaTime);

            path.Add(nodes[i]);

            for (int j = 1; j <= pointsBetween; j++)
            {
                float t = j / (float)(pointsBetween + 1);
                Vector3 interpolatedPoint = Vector3.Lerp(nodes[i], nodes[i + 1], t);
                path.Add(interpolatedPoint);
            }
        }

        path.Add(nodes[^1]);

        return path;
    }

    public AStar(MapManager mapManager, ObstacleMap obstacleMap, Vector2 startPosition, Vector2 goalPosition)
    {
        m_Initialized = true;
        m_StartPosition = startPosition;
        m_GoalPosition = goalPosition;
        m_MapManager = mapManager;
        m_ObstacleMap = obstacleMap;
        InitializeGraph();

        ConnectNodes();
    }

}