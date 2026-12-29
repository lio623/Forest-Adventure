using UnityEngine;

/// <summary>
/// 地下区域摄像机区域。
/// 玩家进入触发器时把 CameraFollow 切换为地下偏移，离开时恢复。
/// 挂在带 Is Trigger 的 Collider 物体上。
/// </summary>
[RequireComponent(typeof(Collider))]
public class UndergroundCameraZone : MonoBehaviour
{
    [Tooltip("留空会自动找 Main Camera 上的 CameraFollow")]
    public CameraFollow cameraFollow;

    [Tooltip("地下视角相对玩家的摄像机偏移")]
    public Vector3 undergroundOffset = new Vector3(0f, 2.5f, -4.5f);

    Vector3 surfaceOffset;
    bool hasSurfaceOffset;
    bool isUndergroundView;

    void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
            col.isTrigger = true;

        EnsureKinematicRigidbody();

        if (cameraFollow == null)
        {
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
                cameraFollow = mainCamera.GetComponent<CameraFollow>();
        }

        if (cameraFollow != null)
        {
            surfaceOffset = cameraFollow.offset;
            hasSurfaceOffset = true;
        }
    }

    void EnsureKinematicRigidbody()
    {
        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null)
            body = gameObject.AddComponent<Rigidbody>();

        body.isKinematic = true;
        body.useGravity = false;
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
            EnterZone();
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
            ExitZone();
    }

    /// <summary>
    /// 切换到地下摄像机偏移。HiddenTrap 传送后也可以调用。
    /// </summary>
    public void EnterZone()
    {
        if (cameraFollow == null)
            return;

        if (!hasSurfaceOffset)
        {
            surfaceOffset = cameraFollow.offset;
            hasSurfaceOffset = true;
        }

        cameraFollow.offset = undergroundOffset;
        isUndergroundView = true;
    }

    /// <summary>
    /// 恢复地面摄像机偏移。
    /// </summary>
    public void ExitZone()
    {
        if (cameraFollow == null)
            return;

        if (hasSurfaceOffset)
            cameraFollow.offset = surfaceOffset;

        isUndergroundView = false;
    }

    public bool IsUndergroundView
    {
        get { return isUndergroundView; }
    }
}
