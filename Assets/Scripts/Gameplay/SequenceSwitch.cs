using UnityEngine;

/// <summary>
/// 机关触发点：挂在带 Is Trigger 的 Collider 物体上。
/// 玩家进入后通知 SequenceGateController 记录这次选择。
/// </summary>
[RequireComponent(typeof(Collider))]
public class SequenceSwitch : MonoBehaviour
{
    [Tooltip("这个开关属于哪个机关")]
    public SequenceGateController controller;

    [Tooltip("在机关里的编号；必须与 correctSequence 中使用的编号一致")]
    public int index;

    [Tooltip("可选：触发成功后亮起的灯光或指示物")]
    public GameObject indicator;

    void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
            col.isTrigger = true;

        EnsureKinematicRigidbody();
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
        if (!other.CompareTag("Player"))
            return;

        if (GameManager.Instance != null && GameManager.Instance.GameEnded)
            return;

        if (controller != null)
            controller.Press(index);
    }

    public void SetIndicator(bool on)
    {
        if (indicator != null)
            indicator.SetActive(on);
    }
}
