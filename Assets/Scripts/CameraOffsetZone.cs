using UnityEngine;

/// <summary>
/// 进入某个区域后，把 CameraFollow 的相机偏移切换成更适合该区域的视角。
/// 离开区域时恢复原偏移。适合路线 A 这种与主线方向不同的支路。
/// 需要挂在带 Is Trigger 的 Collider 上。
/// </summary>
[RequireComponent(typeof(Collider))]
public class CameraOffsetZone : MonoBehaviour
{
    [Tooltip("留空会自动查找 Main Camera 上的 CameraFollow")]
    public CameraFollow cameraFollow;

    [Tooltip("进入区域后的相机偏移；水平分量决定镜头朝向，竖直分量保持 6 左右")]
    public Vector3 zoneOffset = new Vector3(0f, 6f, -8f);

    Vector3 savedOffset;
    bool hasSavedOffset;

    void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
            col.isTrigger = true;

        if (GetComponent<Rigidbody>() == null)
        {
            Rigidbody body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }

        if (cameraFollow == null)
        {
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
                cameraFollow = mainCamera.GetComponent<CameraFollow>();
        }

        if (cameraFollow != null)
        {
            savedOffset = cameraFollow.offset;
            hasSavedOffset = true;
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player") || cameraFollow == null)
            return;

        if (!hasSavedOffset)
        {
            savedOffset = cameraFollow.offset;
            hasSavedOffset = true;
        }

        cameraFollow.offset = zoneOffset;
    }

    void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player") || cameraFollow == null || !hasSavedOffset)
            return;

        cameraFollow.offset = savedOffset;
    }
}
