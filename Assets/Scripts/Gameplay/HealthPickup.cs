using UnityEngine;

/// <summary>
/// 生命恢复道具：玩家生命未满时拾取并恢复生命；满血时不消耗。
/// </summary>
public class HealthPickup : MonoBehaviour
{
    public int amount = 1;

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

        GameManager manager = GameManager.Instance;
        if (manager == null || manager.GameEnded)
            return;

        if (manager.Health >= manager.MaxHealth)
        {
            manager.ShowMessage("生命值已满");
            return;
        }

        if (manager.Heal(amount))
            Destroy(gameObject);
    }
}
