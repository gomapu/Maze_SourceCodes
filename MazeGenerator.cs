using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using static System.Net.Mime.MediaTypeNames;

public class MazeGenerator : MonoBehaviour
{
    public int width, height;
    public int intervalvalue;
    private System.Random random = new System.Random();

    private MazeCellModel[,] maze;
    
    public GameObject mazeCellPrefab;
    public GameObject goalPrefab;
    public GameObject playerObject;

    //チェックポイント用
    public GameObject checkpointPrefab;
    public List<GameObject> checkpoints = new List<GameObject>();

    [SerializeField] private Transform root;
    [SerializeField] private Transform cp_root;
    [SerializeField] public float cellScale = 5.0f;

    public PlayerMazeAgent2 playerMazeAgent;
    public Dictionary<Vector2Int, int> distanceToGoalMap = new Dictionary<Vector2Int, int>();

    public int maxDistanceToGoal;


    public void Start()
    {
        GenerateMaze();
    }

    public void ClearMaze()
    {
        List<GameObject> tempList = new List<GameObject>();
        foreach (Transform child in root)
        {
            tempList.Add(child.gameObject);
        }
        for (int i = 0; i < tempList.Count; i++)
        {
            if (UnityEngine.Application.isPlaying)
            {
                Destroy(tempList[i]);
            }
            else
            {
                DestroyImmediate(tempList[i]);
            }
        }
    }

    public void GenerateMaze()
    {
        //UnityEngine.Debug.Log("スタート");
        ClearMaze();

        maze = new MazeCellModel[width, height];
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                maze[x, y] = new MazeCellModel();
                maze[x, y].position = new Vector2Int(x, y);
            }
        }
        GenerateMazeRecursive(0, 0);
        //GenerateMaze(-25, -25);

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                float posX = x * cellScale;
                float posZ = y * cellScale;

                MazeCell cell = Instantiate(
                    mazeCellPrefab,
                    new Vector3(posX, 0f, posZ),
                    Quaternion.identity,
                    root).GetComponent<MazeCell>();

                cell.transform.localScale *= cellScale;
                cell.name = $"{x}-{y}";
                cell.Setup(maze[x, y]);
            }
        }
       
        PlaceGoalRandomly();
        PlacePlayerRandomly();

        //UnityEngine.Debug.Log("st確認用:" + playerObject.transform.position.x / cellScale + "," + playerObject.transform.position.z / cellScale);
        //UnityEngine.Debug.Log("go確認用:" + goalPrefab.transform.position.x / cellScale + "," + goalPrefab.transform.position.z / cellScale);
        //UnityEngine.Debug.Log("st確認用:" + Mathf.RoundToInt(playerObject.transform.position.x / cellScale) + "," + Mathf.RoundToInt(playerObject.transform.position.z / cellScale));
        //UnityEngine.Debug.Log("go確認用:" + Mathf.RoundToInt(goalPrefab.transform.position.x / cellScale) + "," + Mathf.RoundToInt(goalPrefab.transform.position.z / cellScale));
        Vector2Int startCell = new Vector2Int(
            Mathf.RoundToInt(playerObject.transform.position.x / cellScale),
            Mathf.RoundToInt(playerObject.transform.position.z / cellScale)
        );
        Vector2Int goalCell = new Vector2Int(
            Mathf.RoundToInt(goalPrefab.transform.position.x / cellScale),
            Mathf.RoundToInt(goalPrefab.transform.position.z / cellScale)+1
        );

        BuildDistanceMap(goalCell);
        PlaceCheckpoints(startCell, goalCell, intervalvalue);
    }

    private void GenerateMazeRecursive(int x, int y)
    {
        MazeCellModel currentCell = maze[x, y];
        currentCell.visited = true;

        foreach (var direction in ShuffleDirections())
        {
            int newX = x + direction.Item1;
            int newY = y + direction.Item2;
            if (newX >= 0 && newY >= 0 && newX < width && newY < height)
            {
                MazeCellModel neighborCell = maze[newX, newY];
                if (!neighborCell.visited)
                {
                    neighborCell.visited = true;
                    currentCell.RemoveWall(direction.Item3);
                    neighborCell.RemoveWall(direction.Item4);
                    GenerateMazeRecursive(newX, newY);
                }
            }
        }
    }

    private List<(int, int, MazeCellModel.Wall, MazeCellModel.Wall)> ShuffleDirections()
    {
        List<(int, int, MazeCellModel.Wall, MazeCellModel.Wall)> directions = new List<(int, int, MazeCellModel.Wall, MazeCellModel.Wall)> {
            (0, 1, MazeCellModel.Wall.Top, MazeCellModel.Wall.Bottom),
            (0, -1, MazeCellModel.Wall.Bottom, MazeCellModel.Wall.Top),
            (-1, 0, MazeCellModel.Wall.Left, MazeCellModel.Wall.Right),
            (1, 0, MazeCellModel.Wall.Right, MazeCellModel.Wall.Left)
        };
        for (int i = 0; i < directions.Count; i++)
        {
            var temp = directions[i];
            int randomIndex = random.Next(i, directions.Count);
            directions[i] = directions[randomIndex];
            directions[randomIndex] = temp;
        }
        return directions;
    }

    public void PlaceGoalRandomly()
    {
        //UnityEngine.Debug.Log("ゴール配置");
        int goalX, goalY;

        //ゴール位置固定用
        int fixgoalX = width-1;
        int fixgoalY = height-1;

        do
        {
            goalX = random.Next(0, width);
            goalY = random.Next(0, height);
            //UnityEngine.Debug.Log("goalX:" + goalX + "　goalY:" + goalY);

        } while (!IsCellOpen(maze[goalX, goalY])); // スタート地点と同じでないように

        //SetObjectPosition(goalPrefab, goalX, goalY);
        SetObjectPosition(goalPrefab, fixgoalX, fixgoalY);
    }

    public void PlacePlayerRandomly()
    {
        //UnityEngine.Debug.Log("プレイヤー配置");
        int playerX, playerY;

        //プレイヤー位置固定用
        int fixplayerX = 0;
        int fixplayerY = 0;

        do
        {
            playerX = random.Next(0, width);
            playerY = random.Next(0, height);
            //UnityEngine.Debug.Log("playerX:" + playerX + "　playerY:" + playerY);

        } while (!IsCellOpen(maze[playerX, playerY]) || (playerX == (int)(goalPrefab.transform.position.x / cellScale) && playerY == (int)(goalPrefab.transform.position.z / cellScale)));

        //SetObjectPosition(playerObject, playerX, playerY);
        SetObjectPosition(playerObject, fixplayerX, fixplayerY);
    }

    private void SetObjectPosition(GameObject obj, int x, int y)
    {
        if (obj == null) return;

        float posX = x * cellScale;
        float posZ = y * cellScale;
        obj.transform.position = new Vector3(posX, 1.0f, posZ - (cellScale/2)); // Yは0.5など好みで調整
        //obj.transform.position = new Vector3(posX, 0.5f, posZ);

    }

    public List<Vector2Int> FindPath(Vector2Int start, Vector2Int goal)
    {
        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        Dictionary<Vector2Int, Vector2Int> cameFrom = new Dictionary<Vector2Int, Vector2Int>();
        queue.Enqueue(start);
        cameFrom[start] = start;

        Vector2Int[] dirs = new Vector2Int[]
        {
            new Vector2Int(0,1),
            new Vector2Int(1,0),
            new Vector2Int(0,-1),
            new Vector2Int(-1,0)
        };

        MazeCellModel.Wall[] wallDir = new MazeCellModel.Wall[]
        {
            MazeCellModel.Wall.Top,
            MazeCellModel.Wall.Right,
            MazeCellModel.Wall.Bottom,
            MazeCellModel.Wall.Left
        };

        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            if (current == goal)
                break;

            MazeCellModel cell = maze[current.x, current.y];
            for (int i = 0; i < dirs.Length; i++)
            {
                // 壁がある方向には進まない
                //if (cell.walls[i]) continue;
                if (cell.HasWall(wallDir[i])) continue;

                Vector2Int next = current + dirs[i];
                if (next.x < 0 || next.y < 0 || next.x > width || next.y > height)
                    continue;
                if (cameFrom.ContainsKey(next))
                    continue;

                //UnityEngine.Debug.Log($"Enqueued: {next}");
                cameFrom[next] = current;
                queue.Enqueue(next);
                //UnityEngine.Debug.Log($"cameFrom[{next}] = {current}");
            }
        }

        //foreach (var kvp in cameFrom)
        //{
        //    UnityEngine.Debug.Log($"Key: {kvp.Key} -> Value: {kvp.Value}");
        //}

        // 経路復元
        List<Vector2Int> path = new List<Vector2Int>();
        Vector2Int node = goal;
        if (!cameFrom.ContainsKey(goal)) return path; // 到達不可

        while (node != start)
        {
            path.Add(node);
            node = cameFrom[node];
        }
        path.Add(start);
        path.Reverse();
        return path;
    }

    public void PlaceCheckpoints(Vector2Int start, Vector2Int goal, int interval)
    {
        // 古いチェックポイント削除
        List<GameObject> tempList = new List<GameObject>();
        foreach (Transform child in cp_root)
        {
            tempList.Add(child.gameObject);
        }
        foreach (var obj in tempList)
        {
            if (obj != null)
            {
                if (UnityEngine.Application.isPlaying)
                    Destroy(obj);
                else
                    DestroyImmediate(obj);
            }
        }
        checkpoints.Clear();

        List<Vector2Int> path = FindPath(start, goal);
        //UnityEngine.Debug.Log($"Path count:{path.Count}");
        foreach (var p in path)
        {
           //UnityEngine.Debug.Log($"Path:{p.x}, {p.y}");
        }

        if (path.Count == 0)
        {
            //UnityEngine.Debug.Log("No path found, skipping checkpoints");
            return;
        }

        //UnityEngine.Debug.Log($"Path length is {path.Count}, interval is {interval}");
        for (int i = interval; i < path.Count - 1; i += interval)
        {
            Vector2Int pos = path[i];

            GameObject cp = Instantiate(
                checkpointPrefab,
                Vector3.zero,
                Quaternion.identity,
                cp_root
            );

            SetObjectPosition(cp, pos.x, pos.y);

            cp.name = $"Checkpoint_{i}";
            cp.tag = "Checkpoint";
            checkpoints.Add(cp);
            ////UnityEngine.Debug.Log($"Creating checkpoint at index {i}, position: {path[i]}");
            //Vector2Int pos = path[i];
            //float posX = pos.x * cellScale;
            //float posZ = pos.y * cellScale;
            //GameObject cp = Instantiate(checkpointPrefab, new Vector3(posX, 0.5f, posZ - cellScale / 2), Quaternion.identity, cp_root);
            ////UnityEngine.Debug.Log($"Checkpointの座標:{posX},{posZ}");
            //cp.name = $"Checkpoint_{i}";
            //cp.tag = "Checkpoint";
            //checkpoints.Add(cp);
        }

        //UnityEngine.Debug.Log($"チェックポイント {checkpoints.Count} 個配置完了");
    }

    private bool IsCellOpen(MazeCellModel cell)
    {
        return !(
            cell.HasWall(MazeCellModel.Wall.Top) &&
            cell.HasWall(MazeCellModel.Wall.Bottom) &&
            cell.HasWall(MazeCellModel.Wall.Left) &&
            cell.HasWall(MazeCellModel.Wall.Right)
        );
    }

    void BuildDistanceMap(Vector2Int goal)
    {
        distanceToGoalMap.Clear();

        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        queue.Enqueue(goal);
        distanceToGoalMap[goal] = 0;

        Vector2Int[] dirs =
        {
            new Vector2Int(0,1),
            new Vector2Int(1,0),
            new Vector2Int(0,-1),
            new Vector2Int(-1,0)
        };

        MazeCellModel.Wall[] wallDir =
        {
            MazeCellModel.Wall.Top,
            MazeCellModel.Wall.Right,
            MazeCellModel.Wall.Bottom,
            MazeCellModel.Wall.Left
        };

        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            MazeCellModel cell = maze[current.x, current.y];

            for (int i = 0; i < dirs.Length; i++)
            {
                if (cell.HasWall(wallDir[i])) continue;

                Vector2Int next = current + dirs[i];
                if (next.x < 0 || next.y < 0 || next.x >= width || next.y >= height)
                    continue;

                if (distanceToGoalMap.ContainsKey(next)) continue;

                distanceToGoalMap[next] = distanceToGoalMap[current] + 1;
                queue.Enqueue(next);
            }
        }

        maxDistanceToGoal = distanceToGoalMap.Values.Max();
    }

}
