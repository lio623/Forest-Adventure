using UnityEngine;

/// <summary>
/// 金币拾取：挂在金币根物体上（根物体需要有 Is Trigger 的 Collider）。
/// 玩家碰到后给 GameManager 加金币并销毁自己。
/// </summary>
public class Coin : MonoBehaviour
{
    public bool destroyOnCollect = true;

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

        GameManager.Instance.AddCoin();

        if (destroyOnCollect)
            Destroy(gameObject);
    }
}
