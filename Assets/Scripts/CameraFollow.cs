using UnityEngine;

/// <summary>
/// 相机跟随。默认是地面视角；地下区域可以临时切换到更适合狭窄洞穴的覆盖视角。
/// 覆盖视角由 UndergroundCameraZone 设置，离开区域后自动恢复。
/// </summary>
public class CameraFollow : MonoBehaviour
{
    public Transform target;

    // 摄像机相对于人物的位置
    public Vector3 offset = new Vector3(0, 6, -8);

    // 摄像机跟随速度
    public float smoothSpeed = 5f;

    [Header("区域覆盖（由 UndergroundCameraZone 设置）")]
    public bool useOverride;
    public Vector3 overrideOffset = new Vector3(0f, 1.9f, -2.8f);
    public Vector3 overrideLookAtOffset = new Vector3(0f, 1f, 0f);
    public float overrideSmoothSpeed = 7f;
    public bool clampOverridePosition;
    public Vector3 overrideClampMin;
    public Vector3 overrideClampMax;

    float shakeDuration;
    float shakeTimeLeft;
    float shakeMagnitude;

    /// <summary>
    /// 让镜头短暂抖动，用于机关触发等反馈。
    /// </summary>
    public void Shake(float duration, float magnitude)
    {
        shakeDuration = Mathf.Max(0.01f, duration);
        shakeTimeLeft = shakeDuration;
        shakeMagnitude = Mathf.Max(0f, magnitude);
    }

    void LateUpdate()
    {
        if (target == null)
            return;

        Vector3 usedOffset = useOverride ? overrideOffset : offset;
        float usedSmoothSpeed = useOverride ? overrideSmoothSpeed : smoothSpeed;
        Vector3 lookAtOffset = useOverride ? overrideLookAtOffset : Vector3.up * 1.5f;

        // 计算摄像机目标位置
        Vector3 desiredPosition = target.position + usedOffset;
        if (useOverride && clampOverridePosition)
            desiredPosition = ClampPosition(desiredPosition);

        // 平滑移动
        Vector3 smoothedPosition = Vector3.Lerp(
            transform.position,
            desiredPosition,
            usedSmoothSpeed * Time.deltaTime
        );

        if (useOverride && clampOverridePosition)
            smoothedPosition = ClampPosition(smoothedPosition);

        Vector3 finalPosition = smoothedPosition;
        if (shakeTimeLeft > 0f)
        {
            shakeTimeLeft -= Time.deltaTime;
            float strength = Mathf.Clamp01(shakeTimeLeft / shakeDuration);
            finalPosition += Random.insideUnitSphere * (shakeMagnitude * strength);
        }

        transform.position = finalPosition;

        // 摄像机看向人物
        transform.LookAt(target.position + lookAtOffset);
    }

    Vector3 ClampPosition(Vector3 position)
    {
        position.x = Mathf.Clamp(position.x, overrideClampMin.x, overrideClampMax.x);
        position.y = Mathf.Clamp(position.y, overrideClampMin.y, overrideClampMax.y);
        position.z = Mathf.Clamp(position.z, overrideClampMin.z, overrideClampMax.z);
        return position;
    }
}
