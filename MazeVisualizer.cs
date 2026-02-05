using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MazeVisualizer : MonoBehaviour
{
    [Header("参照")]
    public MazeGenerator mazeGenerator;
    public PlayerMazeAgent2 agent;

    [Header("設定")]
    public GameObject cellMarkerPrefab; // セル用のマーカー (Sphereなど)
    public Gradient visitColorGradient; // 進行度に応じて色を変える
    public bool showPathTrail = false;

    private Dictionary<Vector2Int, GameObject> visitedMarkers = new Dictionary<Vector2Int, GameObject>();
    private LineRenderer lineRenderer;
    private float totalVisited = 0f;

    void Start()
    {
        // 軌跡ライン
        //if (showPathTrail)
        //{
        //    lineRenderer = gameObject.AddComponent<LineRenderer>();
        //    lineRenderer.widthMultiplier = 0.2f;
        //    lineRenderer.material = new Material(Shader.Find("Unlit/Color"));
        //    lineRenderer.material.color = Color.cyan;
        //    lineRenderer.positionCount = 0;
        //}

        if (cellMarkerPrefab == null)
        {
            // デフォルトで球を使う
            cellMarkerPrefab = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cellMarkerPrefab.transform.localScale = new Vector3(0.6f, 0.1f, 0.6f);
            cellMarkerPrefab.GetComponent<Collider>().enabled = false;
        }

        if (visitColorGradient == null)
        {
            // デフォルトの色グラデーション（青→緑→赤）
            visitColorGradient = new Gradient();
            visitColorGradient.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(Color.blue, 0f),
                    new GradientColorKey(Color.green, 0.5f),
                    new GradientColorKey(Color.red, 1f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(1, 0f),
                    new GradientAlphaKey(1, 1f)
                }
            );
        }
    }

    void Update()
    {
        if (agent == null || mazeGenerator == null) return;

        Vector2Int currentCell = new Vector2Int(
            Mathf.FloorToInt(agent.transform.localPosition.x / 5f),
            Mathf.FloorToInt(agent.transform.localPosition.z / 5f)
        );

        if (!visitedMarkers.ContainsKey(currentCell))
        {
            totalVisited += 1f;
            Vector3 markerPos = new Vector3(currentCell.x, 0.05f, currentCell.y);

            GameObject marker = Instantiate(cellMarkerPrefab, markerPos, Quaternion.identity, transform);
            marker.name = $"Visited_{currentCell.x}_{currentCell.y}";
            marker.GetComponent<Renderer>().material.color = visitColorGradient.Evaluate(totalVisited / 100f);

            visitedMarkers[currentCell] = marker;
        }

        // 軌跡を追加
        //if (showPathTrail && lineRenderer != null)
        //{
        //    lineRenderer.positionCount += 1;
        //    lineRenderer.SetPosition(lineRenderer.positionCount - 1, agent.transform.position + Vector3.up * 0.1f);
        //}
    }

    public void ResetVisualization()
    {
        // リセット時に呼ぶ
        foreach (var kvp in visitedMarkers)
        {
            Destroy(kvp.Value);
        }
        visitedMarkers.Clear();
        totalVisited = 0f;

        if (lineRenderer != null)
        {
            lineRenderer.positionCount = 0;
        }
    }
}
