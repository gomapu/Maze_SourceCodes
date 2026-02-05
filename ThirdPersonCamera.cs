using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ThirdPersonCamera : MonoBehaviour
{
    public Transform target;          // 追従するターゲット
    public Vector3 offset = new Vector3(0f, 5f, -10f);  // 相対位置
    public float smoothSpeed = 5f;    // 追従の滑らかさ

    void LateUpdate()
    {
        if (target != null)
        {
            Vector3 desiredPosition = target.position + offset;
            Vector3 smoothedPosition = Vector3.Lerp(transform.position, desiredPosition, smoothSpeed * Time.deltaTime);
            transform.position = smoothedPosition;

            transform.LookAt(target);  // 常にターゲットを注視
        }
    }
}
