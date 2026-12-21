using UnityEngine;

/// <summary>
/// 检查点：玩家进入 Trigger 后记录重生位置。
/// 检查点物体需要 Collider 勾选 Is Trigger。
/// </summary>
public class Checkpoint : MonoBehaviour
{
    [Tooltip("留空则使用当前物体位置作为重生点")]
    public Transform respawnPoint;

    void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
            col.isTrigger = true;

        EnsureKinematicRigidbody();
    }

    void Reset()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
            col.isTrigger = true;
    }

    void EnsureKinematicRigidbody()
    {
        if (GetComponent<Rigidbody>() != null)
            return;

        Rigidbody body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player"))
            return;

        Vector3 position = respawnPoint != null ? respawnPoint.position : transform.position;
        if (GameManager.Instance != null)
            GameManager.Instance.SetCheckpoint(position);
    }
}
