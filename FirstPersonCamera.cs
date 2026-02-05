using UnityEngine;

public class FirstPersonCamera : MonoBehaviour
{
    public Transform target;         // 追従する対象（プレイヤーの頭に置くのが理想）
    public Vector3 cameraOffset = new Vector3(0f, 0.6f, 0f); // 目の高さなどに調整
    public float rotationSpeed = 2.0f;

    void LateUpdate()
    {
        if (target != null)
        {
            // カメラ位置をターゲットの「目の位置」に設定
            transform.position = target.position + target.TransformDirection(cameraOffset);

            // 回転を追従
            transform.rotation = target.rotation;
        }
    }
}

