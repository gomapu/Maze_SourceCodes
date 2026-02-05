//using System.Collections;
//using System.Collections.Generic;
//using UnityEngine;
//using Random = UnityEngine.Random;
//using Unity.MLAgents;
//using Unity.MLAgents.Sensors;
//using Unity.MLAgents.Actuators;
//using System.Security.Cryptography;

//public class PlayerMazeAgent : Agent
//{
//    Rigidbody rBody;

//    public Transform target;
//    public float forceMultiplier;
//    public float rotationSpeed;

//    //Vector3 startPos;
//    Vector3 lastPosition;

//    public MazeGenerator mazeGenerator;

//    //追加
//    Camera agentCamera;
//    public float rayDistance;

//    //新セル探索用
//    HashSet<Vector2Int> visitedCells = new HashSet<Vector2Int>();
//    int cellSize = 2; //マス目の大きさ

//    void Start()
//    {
//        rBody = GetComponent<Rigidbody>();
//        //startPos = this.transform.localPosition;
//        lastPosition = this.transform.localPosition;

//        //追加
//        agentCamera = GetComponentInChildren<Camera>();
//    }

//    public override void OnEpisodeBegin()
//    {
//        // リセット
//        rBody.angularVelocity = Vector3.zero;
//        rBody.velocity = Vector3.zero;

//        mazeGenerator.GenerateMaze();
//        mazeGenerator.PlacePlayerRandomly();
//        //mazeGenerator.PlaceGoalRandomly();
//        target = mazeGenerator.goalPrefab.transform;

//        // エージェントをランダム配置（落下時もここで戻す）
//        //this.transform.localPosition = new Vector3(Random.Range(-25f, 25f), 0.5f, Random.Range(-25f, 25f));
//        //this.transform.localRotation = Quaternion.identity; //首振りリセット
//        // ターゲットをランダム配置
//        //target.localPosition = new Vector3(Random.Range(-25f, 25f), 0.5f, Random.Range(-25f, 25f));

//        lastPosition = this.transform.localPosition;

//        visitedCells.Clear();
//    }

//    public override void CollectObservations(VectorSensor sensor)
//    {
//        // 追加の数値観測: ターゲットまでの相対ベクトル
//        Vector3 relativePos = target.localPosition - this.transform.localPosition;
//        sensor.AddObservation(relativePos.normalized); // 向きだけ
//        sensor.AddObservation(relativePos.magnitude);  // 距離

//        // Agent velocity
//        sensor.AddObservation(rBody.velocity.x);
//        sensor.AddObservation(rBody.velocity.z);

//        //Raycast観測
//        sensor.AddObservation(CheckWall(Vector3.forward));   // 前方
//        sensor.AddObservation(CheckWall(Quaternion.Euler(0, 30, 0) * Vector3.forward));  // 右前
//        sensor.AddObservation(CheckWall(Quaternion.Euler(0, -30, 0) * Vector3.forward)); // 左前
//        sensor.AddObservation(CheckWall(Quaternion.Euler(0, 45, 0) * Vector3.forward));  // 右前
//        sensor.AddObservation(CheckWall(Quaternion.Euler(0, -45, 0) * Vector3.forward)); // 左前
//        sensor.AddObservation(CheckWall(Vector3.right));     // 右
//        sensor.AddObservation(CheckWall(Vector3.left));      // 左
//    }

//    public override void OnActionReceived(ActionBuffers actionBuffers)
//    {

//        //Actions, size=3の場合
//        float moveX = actionBuffers.ContinuousActions[0];   // 左右移動
//        float moveZ = actionBuffers.ContinuousActions[1];   // 前進後退
//        float turn = Mathf.Clamp(actionBuffers.ContinuousActions[2], -1f, 1f); // 首振り制限

//        // 移動処理（エージェントの forward/right ベクトルに従う）
//        Vector3 move = transform.right * moveX + transform.forward * moveZ;
//        rBody.AddForce(move * forceMultiplier);

//        // 首振り（Y軸回転）
//        transform.Rotate(0, turn * rotationSpeed * Time.fixedDeltaTime, 0);

//        //移動距離差分
//        //float distanceToTarget = Vector3.Distance(this.transform.localPosition, target.localPosition);
//        //float previousDistance = Vector3.Distance(lastPosition, target.localPosition);
//        float euclideanDist = Vector3.Distance(this.transform.localPosition, target.localPosition);
//        float prevEuclidean = Vector3.Distance(lastPosition, target.localPosition);

//        // マンハッタン距離 (XZ平面)
//        float manhattanDist = Mathf.Abs(this.transform.localPosition.x - target.localPosition.x)
//                            + Mathf.Abs(this.transform.localPosition.z - target.localPosition.z);
//        float prevManhattan = Mathf.Abs(lastPosition.x - target.localPosition.x)
//                            + Mathf.Abs(lastPosition.z - target.localPosition.z);

//        //0.視界報酬
//        if (IsTargetInView())
//        {
//            AddReward(0.01f);
//        }

//        //1.ゴール方向に回転したら報酬
//        Vector3 dirToTarget = (target.position - transform.position).normalized;
//        float align = Vector3.Dot(transform.forward.normalized, dirToTarget);
//        AddReward(0.002f * align); // -1から1をそのままスケーリング
//        //if (!IsTargetInView() && Mathf.Abs(actionBuffers.ContinuousActions[2]) > 0.1f)
//        //{
//        //    AddReward(0.007f);
//        //}

//        //2.距離ベース報酬(pattern1)
//        if (euclideanDist < prevEuclidean || manhattanDist < prevManhattan)
//        {
//            AddReward(0.01f);

//            // 両方改善してたらボーナス
//            if (euclideanDist < prevEuclidean && manhattanDist < prevManhattan)
//            {
//                AddReward(0.02f);
//            }
//            if (!Physics.Raycast(transform.position, dirToTarget, euclideanDist, LayerMask.GetMask("Wall")))
//            {
//                AddReward(0.03f);
//            }
//        }
//        else
//        {
//            AddReward(-0.01f);
//        }

//        //3.探索(新セルに入ったら報酬)
//        Vector2Int currentCell = new Vector2Int(Mathf.FloorToInt(transform.localPosition.x / cellSize),
//                                        Mathf.FloorToInt(transform.localPosition.z / cellSize));
//        if (!visitedCells.Contains(currentCell))
//        {
//            visitedCells.Add(currentCell);
//            AddReward(0.05f);
//        }

//        //4.停滞ペナルティ
//        float moved = Vector3.Distance(this.transform.localPosition, lastPosition);
//        if (moved < 0.05f) AddReward(-0.005f);

//        //5.ゴール到達
//        if (euclideanDist < 1.42f)
//        {
//            UnityEngine.Debug.Log("ゴール到達");
//            SetReward(15.0f);
//            EndEpisode();
//        }

//        //6.落下時
//        else if (this.transform.localPosition.y < 0)
//        {
//            UnityEngine.Debug.Log("落下");
//            SetReward(-5f);
//            EndEpisode();
//        }

//        lastPosition = this.transform.localPosition;
//    }

//    bool IsTargetInView()
//    {
//        if (agentCamera == null) return false;

//        Vector3 dir = (target.position - agentCamera.transform.position).normalized;
//        if (Physics.Raycast(agentCamera.transform.position, dir, out RaycastHit hit, rayDistance))
//        {
//            if (hit.collider.transform != target)
//                return false; // 壁や他の物体に遮られている
//        }

//        Vector3 viewportPoint = agentCamera.WorldToViewportPoint(target.position);
//        return (viewportPoint.z > 0 &&
//                viewportPoint.x > 0 && viewportPoint.x < 1 &&
//                viewportPoint.y > 0 && viewportPoint.y < 1);
//    }

//    //Raycastで壁との距離を返す
//    float CheckWall(Vector3 dir)
//    {
//        RaycastHit hit;
//        if (Physics.Raycast(transform.position, transform.TransformDirection(dir), out hit, rayDistance))
//        {
//            if (hit.collider.CompareTag("Wall"))
//            {
//                return hit.distance / rayDistance; // 0-1に正規化
//            }
//        }
//        return 1f; // 壁がない場合は1
//    }

//    //壁接触ペナルティ
//    void OnCollisionEnter(Collision collision)
//    {
//        if (collision.collider.CompareTag("Wall"))
//        {
//            UnityEngine.Debug.Log("壁接触");
//            float hitAngle = Vector3.Dot(transform.forward, collision.contacts[0].normal);
//            AddReward(-0.05f);
//        }

//        float frontWall = CheckWall(Vector3.forward);
//        if (frontWall < 0.2f) // 20%以内に壁がある
//        {
//            UnityEngine.Debug.Log("壁近い");
//            AddReward(-0.01f);
//        }
//    }

//    public override void Heuristic(in ActionBuffers actionsOut)
//    {
//        var continuousActionsOut = actionsOut.ContinuousActions;
//        continuousActionsOut[0] = Input.GetAxis("Horizontal");
//        continuousActionsOut[1] = Input.GetAxis("Vertical");
//        continuousActionsOut[2] = Input.GetAxis("Mouse X");
//    }
//}
