using UnityEngine;

/// <summary>
/// 金币外观动画：上下浮动 + 横向缩放模拟翻转。
/// 挂在金币下带 SpriteRenderer 的子物体上，不要挂在带碰撞体的根物体上。
/// </summary>
public class CoinVisual : MonoBehaviour
{
    public float bobHeight = 0.15f;
    public float bobSpeed = 2f;
    public float flipSpeed = 3f;

    Vector3 startLocalPosition;
    Vector3 baseScale;
    float phase;

    void Awake()
    {
        startLocalPosition = transform.localPosition;
        baseScale = transform.localScale;
        phase = Random.Range(0f, Mathf.PI * 2f);
    }

    void Update()
    {
        float t = Time.time + phase;

        // 上下浮动
        transform.localPosition = startLocalPosition +
                                  Vector3.up * (Mathf.Sin(t * bobSpeed) * bobHeight);

        // 用横向缩放模拟金币翻转
        float flip = Mathf.Abs(Mathf.Cos(t * flipSpeed));
        transform.localScale = new Vector3(baseScale.x * flip, baseScale.y, baseScale.z);
    }
}
