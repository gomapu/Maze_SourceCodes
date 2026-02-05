using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CameraManager : MonoBehaviour
{
    public GameObject mainCamera;
    public GameObject subCamera;
    public GameObject player;

    public float subCamHeight = 50f;   // 天カメの高度
    public float moveSpeed = 10f;        // サブカメラ移動速度
    public float zoomSpeed = 10f;        // マウスホイール拡大縮小速度
    public static bool isSubCameraControl = false;  // サブカメラ操作モードのフラグ

    void Start()
    {
        /*カメラ切り替え用*/
        //// 各カメラオブジェクトを取得
        ////mainCamera = GameObject.Find("Main Camera");
        ////subCamera = GameObject.Find("Sub Camera");

        /*カメラ分割*/
        mainCamera.SetActive(true);
        subCamera.SetActive(true);

        // サブカメラのビューポートを右上小窓に設定 (例: 右上 30%サイズ)
        Camera subCamComp = subCamera.GetComponent<Camera>();
        subCamComp.rect = new Rect(0.5f, 0f, 0.6f, 0.6f);  // x, y, width, height

        // サブカメラの初期位置（プレイヤーの真上）
        UpdateSubCameraPosition();
    }

    void Update()
    {
        /*カメラ分割*/
        // プレイヤー追従
        UpdateSubCameraPosition();
    }

    void UpdateSubCameraPosition()
    {
        if (player != null)
        {
            Vector3 playerPos = player.transform.position;
            subCamera.transform.position = new Vector3(playerPos.x, playerPos.y + subCamHeight, playerPos.z);
            subCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);  // 真下を向く
        }
    }
}
