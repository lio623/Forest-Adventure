using UnityEngine;

/// <summary>
/// 魔法水晶拾取：挂在带 Is Trigger 的 Collider 的根物体上。
/// 玩家碰到后增加水晶数量并销毁自己。
/// </summary>
public class CrystalPickup : MonoBehaviour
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

        if (GameManager.Instance == null || GameManager.Instance.GameEnded)
            return;

        GameManager.Instance.AddCrystal(amount);
        Destroy(gameObject);
    }
}
