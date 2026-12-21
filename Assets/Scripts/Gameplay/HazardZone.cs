using UnityEngine;

/// <summary>
/// 危险区域（例如河水）：玩家碰到时扣血并回到最近检查点。
/// 需要 Collider 勾选 Is Trigger。
/// </summary>
public class HazardZone : MonoBehaviour
{
    public int damage = 1;
    [Tooltip("勾选：受伤后回到最近检查点（河水）；取消勾选：回到踩中前最后站立的位置（尖刺陷阱）")]
    public bool returnToCheckpoint = true;

    void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col == null)
        {
            Debug.LogWarning("[HazardZone] " + name +
                             " 上没有 Collider，危险区域不会生效。请在同一个物体上添加 Box Collider 并勾选 Is Trigger。");
        }
        else
        {
            col.isTrigger = true;
        }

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

        GameManager manager = GameManager.Instance;
        if (manager == null)
            return;

        if (returnToCheckpoint)
        {
            manager.HurtAndRespawn(damage);
        }
        else
        {
            PlayerMove playerMove = other.GetComponentInParent<PlayerMove>();
            if (playerMove != null)
                manager.HurtAndRespawnAt(playerMove.LastGroundedPosition, damage);
            else
                manager.HurtAndRespawn(damage);
        }
    }
}
