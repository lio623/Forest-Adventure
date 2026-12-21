using UnityEngine;

/// <summary>
/// 拾取物的外观动画：上下浮动并缓慢旋转。
/// 挂在模型显示用的子物体上，不要挂在带触发碰撞体的根物体上。
/// </summary>
public class ItemFloat : MonoBehaviour
{
    public float bobHeight = 0.15f;
    public float bobSpeed = 2f;
    public float rotateSpeed = 90f;

    Vector3 startLocalPosition;

    void Awake()
    {
        startLocalPosition = transform.localPosition;
    }

    void Update()
    {
        float t = Time.time;
        transform.localPosition = startLocalPosition +
                                  Vector3.up * (Mathf.Sin(t * bobSpeed) * bobHeight);
        transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
    }
}
