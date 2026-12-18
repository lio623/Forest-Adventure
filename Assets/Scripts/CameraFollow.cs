using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Transform target;

    // 摄像机相对于人物的位置
    public Vector3 offset = new Vector3(0, 6, -8);

    // 摄像机跟随速度
    public float smoothSpeed = 5f;

    void LateUpdate()
    {
        if (target == null)
            return;

        // 计算摄像机目标位置
        Vector3 desiredPosition = target.position + offset;

        // 平滑移动
        Vector3 smoothedPosition = Vector3.Lerp(
            transform.position,
            desiredPosition,
            smoothSpeed * Time.deltaTime
        );

        transform.position = smoothedPosition;

        // 摄像机看向人物
        transform.LookAt(target.position + Vector3.up * 1.5f);
    }
}