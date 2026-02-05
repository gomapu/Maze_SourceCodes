using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.SideChannels;
using System.Security.Cryptography;
using System.Collections.Specialized;
using System;
using static System.Net.Mime.MediaTypeNames;

public class PlayerMazeAgent2 : Agent
{
    Rigidbody rBody;
    public MazeGenerator mazeGenerator;
    public Transform target;

    public float forceMultiplier= 10f;
    public float rotationSpeed= 100f;

    //特権情報用
    public float initialFadeSteps = 1500000f;
    public float fadeFactor = 1.0f;
    private int prevPathLength = int.MaxValue;

    //Vector3 startPos;
    Vector3 lastPosition;

    Camera agentCamera;
    public float rayDistance= 5f;    

    //タイムアウト
    public int maxStepCount = 75000;
    private int stepCount = 0;

    private HashSet<GameObject> visitedCheckpoints = new HashSet<GameObject>();
    private HashSet<GameObject> seenTargets = new HashSet<GameObject>();

    //新セル探索用
    HashSet<Vector2Int> visitedCells = new HashSet<Vector2Int>();
    int cellSize = 1; //マス目の大きさ
    Dictionary<Vector2Int, CellInfo> exploredMap = new Dictionary<Vector2Int, CellInfo>();
    private Transform visitedRoot;

    [Header("Penalties")]
    public float stagnationPenalty = -0.0005f;
    public float wallContactPenaltyPerSecond = -0.001f;

    public float baseExploreReward = 0.01f;


    class CellInfo
    {
        public bool visited;
        public bool[] walls = new bool[4]; // 上下左右
        public Vector2Int position;
    }

    void Start()
    {
        rBody = GetComponent<Rigidbody>();
        //startPos = this.transform.localPosition;
        lastPosition = transform.localPosition;

        //追加
        agentCamera = GetComponentInChildren<Camera>();

        visitedRoot = new GameObject("VisitedMarkers").transform;
    }

    public override void OnEpisodeBegin()
    {
        // リセット
        rBody.angularVelocity = Vector3.zero;
        rBody.velocity = Vector3.zero;
        stepCount = 0;

        visitedCheckpoints.Clear();
        visitedCells.Clear();
        exploredMap.Clear();
        seenTargets.Clear();

        //迷路再生成
        mazeGenerator.GenerateMaze();
        target = mazeGenerator.goalPrefab.transform;

        lastPosition = this.transform.localPosition;

        //マーカー削除
        if (visitedRoot != null)
        {
            foreach (Transform child in visitedRoot)
            {
                if (UnityEngine.Application.isPlaying)
                    Destroy(child.gameObject);
                else
                    DestroyImmediate(child.gameObject);
            }
        }
        else
        {
            visitedRoot = new GameObject("VisitedMarkers").transform;
        }

        prevPathLength = int.MaxValue;
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        // 特権情報フェード
        fadeFactor = Mathf.Clamp01(
            1f - (Academy.Instance.StepCount / initialFadeSteps)
        );

        // ===== 現在セル（1回だけ計算）=====
        Vector2Int currentCell = new Vector2Int(
            Mathf.FloorToInt(transform.localPosition.x / cellSize),
            Mathf.FloorToInt(transform.localPosition.z / cellSize)
        );

        /* ===== ゴールまでの道のり距離（特権情報）===== */
        float pathDist = 0f;
        if (mazeGenerator.distanceToGoalMap.TryGetValue(currentCell, out int d))
        {
            pathDist = d;
        }

        float normPathDist =
            pathDist / (mazeGenerator.width * mazeGenerator.height);

        sensor.AddObservation(
            fadeFactor > 0f ? normPathDist * fadeFactor : 0f
        );

        /* ===== Raycast 観測 ===== */
        sensor.AddObservation(CheckWall(transform.forward)); // 前
        sensor.AddObservation(CheckWall(-transform.forward)); // 後
        sensor.AddObservation(CheckWall(-transform.right)); // 左
        sensor.AddObservation(CheckWall(transform.right)); // 右

        /* ===== 探索済み隣接セル ===== */
        Vector2Int[] directions =
        {
        new Vector2Int(0, 1),   // 上
        new Vector2Int(1, 0),   // 右
        new Vector2Int(0, -1),  // 下
        new Vector2Int(-1, 0)   // 左
    };

        foreach (Vector2Int dir in directions)
        {
            Vector2Int neighbor = currentCell + dir;
            sensor.AddObservation(
                exploredMap.ContainsKey(neighbor) ? 1f : 0f
            );
        }
    }


    public override void OnActionReceived(ActionBuffers actionBuffers)
    {
        stepCount++;

        //Actions, size=3の場合
        float moveX = actionBuffers.ContinuousActions[0];   // 左右移動
        float moveZ = actionBuffers.ContinuousActions[1];   // 前進後退
        float turn = Mathf.Clamp(actionBuffers.ContinuousActions[2], -1f, 1f); // 首振り制限

        // 移動処理（エージェントの forward/right ベクトルに従う）
        Vector3 move = transform.right * moveX + transform.forward * moveZ;
        rBody.AddForce(move * forceMultiplier);

        // 首振り（Y軸回転）
        transform.Rotate(0, turn * rotationSpeed * Time.fixedDeltaTime, 0);

        // 各報酬関数を呼び出す
        //Reward_View();
        Reward_LookTargets();
        //Reward_Alignment();
        Reward_Distance();
        Reward_Explore();
        Reward_Stagnation();
        //Reward_Checkpoint();
        //Reward_Goal();
        Reward_Timeout();

        UpdateVirtualMap();
        lastPosition = transform.localPosition;
    }

    //1.視界報酬
    private void Reward_LookTargets()
    {
        foreach (GameObject cp in mazeGenerator.checkpoints)
        {
            if (!seenTargets.Contains(cp) && IsInView(cp.transform))
            {
                AddReward(0.5f);
                seenTargets.Add(cp);
                //UnityEngine.Debug.Log("視界_checkpoint");
            }
        }

        if (!seenTargets.Contains(mazeGenerator.goalPrefab) && IsInView(mazeGenerator.goalPrefab.transform))
        {
            AddReward(2.0f);
            seenTargets.Add(mazeGenerator.goalPrefab);
            //UnityEngine.Debug.Log("視界_goal");
        }
    }

    bool IsInView(Transform t)
    {
        // ① ビューポート判定
        Vector3 viewportPoint = agentCamera.WorldToViewportPoint(t.position);
        if (!(viewportPoint.z > 0 &&
              viewportPoint.x > 0 && viewportPoint.x < 1 &&
              viewportPoint.y > 0 && viewportPoint.y < 1))
            return false;

        // ② Raycast による遮蔽判定
        Vector3 origin = agentCamera.transform.position;
        Vector3 dir = (t.position - origin).normalized;
        float dist = Vector3.Distance(origin, t.position);

        if (Physics.Raycast(origin, dir, out RaycastHit hit, dist))
        {
            // 最初に当たったものが対象自身なら「見えている」
            return hit.transform == t;
        }

        return false;
    }

    //2.向き報酬
    private void Reward_Alignment()
    {
        Vector2Int currentCell = new Vector2Int(
            Mathf.FloorToInt(transform.localPosition.x / cellSize),
            Mathf.FloorToInt(transform.localPosition.z / cellSize)
        );

        Vector2Int[] dirs =
        {
            new Vector2Int(0,1),
            new Vector2Int(1,0),
            new Vector2Int(0,-1),
            new Vector2Int(-1,0)
        };

        float bestAlign = 0f;
        bool found = false;

        for (int i = 0; i < dirs.Length; i++)
        {
            Vector2Int d = dirs[i];
            Vector2Int neighbor = currentCell + d;

            if (!exploredMap.ContainsKey(neighbor) &&
                exploredMap.ContainsKey(currentCell) &&
                !exploredMap[currentCell].walls[i])
            {
                Vector3 dirWorld = new Vector3(d.x, 0, d.y).normalized;
                float align = Vector3.Dot(transform.forward, dirWorld);
                bestAlign = Mathf.Max(bestAlign, align);
                found = true;
            }
        }

        if (found)
        {
            UnityEngine.Debug.Log("向き報酬");
            UnityEngine.Debug.Log(0.001f * bestAlign);
            AddReward(0.001f * bestAlign);
        }
            
        //foreach (var d in dirs)
        //{
        //    Vector2Int neighbor = currentCell + d;
        //    if (!exploredMap.ContainsKey(neighbor))
        //    {
        //        Vector3 dirWorld = new Vector3(d.x, 0, d.y).normalized;
        //        float align = Vector3.Dot(transform.forward, dirWorld);
        //        bestAlign = Mathf.Max(bestAlign, align);
        //    }
        //}
        //AddReward(0.001f * bestAlign);
    }

    //3.距離ベース報酬
    //private float ManhattanDistance(Vector3 a, Vector3 b)
    //{
    //    return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.z - b.z);
    //}

    private void Reward_Distance()
    {
        //float dist = ManhattanDistance(transform.localPosition, target.localPosition);
        //float prevDist = ManhattanDistance(lastPosition, target.localPosition);

        //if (dist < prevDist)
        //{
        //    AddReward(0.004f);
        //}
        //else
        //{
        //    AddReward(-0.01f);
        //}
        Vector2Int currentCell = new Vector2Int(
            Mathf.RoundToInt(transform.localPosition.x / mazeGenerator.cellScale),
            Mathf.RoundToInt(transform.localPosition.z / mazeGenerator.cellScale)
        );

        Vector2Int goalCell = new Vector2Int(
            Mathf.RoundToInt(target.localPosition.x / mazeGenerator.cellScale),
            Mathf.RoundToInt(target.localPosition.z / mazeGenerator.cellScale)+1
        );

        // 迷路構造を考慮した最短経路
        List<Vector2Int> path = mazeGenerator.FindPath(currentCell, goalCell);
        //UnityEngine.Debug.Log(path);

        if (path.Count == 0)
        {
            UnityEngine.Debug.Log("到達付加");
            return; // 到達不能（通常は起きない）
        }

        int currentPathLength = path.Count;

        if (currentPathLength < prevPathLength)
        {
            //UnityEngine.Debug.Log("接近");
            // ゴールに近づいた
            AddReward(0.02f);
        }
        else if (currentPathLength > prevPathLength)
        {
            //UnityEngine.Debug.Log("遠近");
            // 遠ざかった
            AddReward(-0.01f);
        }

        prevPathLength = currentPathLength;
    }

    //4.新セル探索
    private void Reward_Explore()
    {
        Vector2Int currentCell = new Vector2Int(
            Mathf.FloorToInt(transform.localPosition.x / cellSize),
            Mathf.FloorToInt(transform.localPosition.z / cellSize)
        );

        if (!visitedCells.Contains(currentCell))
        {
            //UnityEngine.Debug.Log("新セル探索");
            visitedCells.Add(currentCell);
            AddReward(0.045f);

            // 可視化マーカー
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.transform.localScale = new Vector3(1f, 0.2f, 1f);
            marker.GetComponent<Renderer>().material.color = Color.Lerp(Color.yellow, Color.red, Random.value);
            marker.transform.position = new Vector3(currentCell.x * cellSize, 0.1f, currentCell.y * cellSize);
            Destroy(marker.GetComponent<Collider>());
            marker.transform.SetParent(visitedRoot);
        }
    }

    //5.停滞ペナルティ
    private void Reward_Stagnation()
    {
        float moved = Vector3.Distance(transform.localPosition, lastPosition);
        //UnityEngine.Debug.Log(moved);
        if (moved < 0.005f)
        {
            AddReward(-0.001f);
            //UnityEngine.Debug.Log("停滞ペナ");
        }
    }

        //8.タイムアウト
        private void Reward_Timeout()
    {
        if (stepCount >= maxStepCount)
        {
            AddReward(-5.0f);
            RecordSuccess(0);
            EndEpisode();
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (mazeGenerator == null || mazeGenerator.checkpoints == null)
            return;

        // チェックポイントかどうか判別
        if (!other.CompareTag("Checkpoint"))
            return;

        GameObject cp = other.gameObject;

        // すでに通過済みなら無視
        if (visitedCheckpoints.Contains(cp))
            return;

        // --- ゴールに近いほど報酬を大きくする ---
        //float distToGoal = Vector3.Distance(
        //    cp.transform.position,
        //    mazeGenerator.goalPrefab.transform.position
        //);
        //float maxDist = mazeGenerator.width + mazeGenerator.height;

        //float reward = Mathf.Lerp(0.4f, 5.0f, 1.0f - (distToGoal / maxDist));

        //UnityEngine.Debug.Log(reward);
        //AddReward(reward);
        //visitedCheckpoints.Add(cp);

        ////UnityEngine.Debug.Log($"チェックポイント通過(Trigger): {cp.name}, 報酬 = {reward:F2}");
        // チェックポイントのセル座標を取得
        Vector2Int cpCell = new Vector2Int(
            Mathf.RoundToInt(cp.transform.position.x / mazeGenerator.cellScale),
            Mathf.RoundToInt(cp.transform.position.z / mazeGenerator.cellScale)
        );

        // ゴールまでの迷路距離（BFS距離）
        if (!mazeGenerator.distanceToGoalMap.ContainsKey(cpCell))
            return;

        int distToGoal = mazeGenerator.distanceToGoalMap[cpCell];

        // 正規化用：スタート地点からの最大距離
        int maxDist = mazeGenerator.maxDistanceToGoal;

        // 迷路距離ベースで報酬計算
        float reward = Mathf.Lerp(
            0.2f,
            4.0f,
            1.0f - ((float)distToGoal / maxDist)
        );

        //UnityEngine.Debug.Log(reward);
        AddReward(reward);
        visitedCheckpoints.Add(cp);

    }

    private void RecordSuccess(int value)
    {
        // value = 1 (成功), 0 (失敗)
        Academy.Instance.StatsRecorder.Add("success", value);
    }

    //ゴール報酬&壁接触ペナルティ
    void OnCollisionEnter(Collision other)
    {
        if (other.gameObject.tag=="Goal")
        {
            UnityEngine.Debug.Log("ゴール到達");
            SetReward(8.0f);
            RecordSuccess(1);
            EndEpisode();
        }
        else if (other.gameObject.tag=="Wall")
        {
            //UnityEngine.Debug.Log("壁接触");
            float hitAngle = Vector3.Dot(transform.forward, other.contacts[0].normal);
            AddReward(-0.06f);
        }
    }

    //Raycastで壁との距離を返す
    private float CheckWall(Vector3 dir)
    {
        RaycastHit hit;
        if (Physics.Raycast(transform.position, dir, out hit, rayDistance))
        {
            if (hit.collider.CompareTag("Wall"))
            {
                return hit.distance / rayDistance; // 0-1に正規化
            }
        }
        return 1f; // 壁がない場合は1
    }

    void UpdateVirtualMap()
    {
        Vector2Int currentCell = new Vector2Int(
            Mathf.FloorToInt(transform.localPosition.x / cellSize),
            Mathf.FloorToInt(transform.localPosition.z / cellSize)
        );

        if (!exploredMap.ContainsKey(currentCell))
        {
            exploredMap[currentCell] = new CellInfo();
            exploredMap[currentCell].visited = true;

            // 各方向にRayを飛ばして壁の有無を記録
            exploredMap[currentCell].walls[0] = CheckWall(Vector3.forward) < 0.5f;   // 上
            exploredMap[currentCell].walls[1] = CheckWall(Vector3.back) < 0.5f;     // 下
            exploredMap[currentCell].walls[2] = CheckWall(Vector3.left) < 0.5f;     // 左
            exploredMap[currentCell].walls[3] = CheckWall(Vector3.right) < 0.5f;    // 右
        }
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var continuousActionsOut = actionsOut.ContinuousActions;
        continuousActionsOut[0] = Input.GetAxis("Horizontal");
        continuousActionsOut[1] = Input.GetAxis("Vertical");
        continuousActionsOut[2] = Input.GetAxis("Mouse X");
    }
}
