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
    public Vector3 undergroundOffset = new Vector3(0f, 1.9f, -2.8f);

    [Tooltip("地下相机看向玩家时，在玩家位置基础上额外抬高的高度")]
    public Vector3 undergroundLookAtOffset = new Vector3(0f, 1f, 0f);

    [Tooltip("地下相机的跟随速度。比地面更跟手一点，减少转弯时视角摆动")]
    public float undergroundSmoothSpeed = 7f;

    [Tooltip("把地下相机限制在房间内，避免镜头穿出墙或天花板")]
    public bool clampCameraInsideRoom = true;

    [Tooltip("地下相机的位置下限（世界坐标）")]
    public Vector3 cameraClampMin = new Vector3(17.2f, -2.8f, 9.1f);

    [Tooltip("地下相机的位置上限（世界坐标）")]
    public Vector3 cameraClampMax = new Vector3(31.6f, -0.85f, 18.5f);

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
        cameraFollow.useOverride = true;
        cameraFollow.overrideOffset = undergroundOffset;
        cameraFollow.overrideLookAtOffset = undergroundLookAtOffset;
        cameraFollow.overrideSmoothSpeed = undergroundSmoothSpeed;
        cameraFollow.clampOverridePosition = clampCameraInsideRoom;
        cameraFollow.overrideClampMin = cameraClampMin;
        cameraFollow.overrideClampMax = cameraClampMax;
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

        cameraFollow.useOverride = false;
        cameraFollow.clampOverridePosition = false;
        isUndergroundView = false;
    }

    public bool IsUndergroundView
    {
        get { return isUndergroundView; }
    }
}
