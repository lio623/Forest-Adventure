using UnityEngine;

/// <summary>
/// 终点宝箱：玩家进入 Trigger 时尝试打开。
/// 宝石数量不足时 GameManager 会显示提示，集齐后再回来即可通关。
/// </summary>
public class TreasureChest : MonoBehaviour
{
    [Tooltip("可选：宝箱盖子的 Transform，通关时会旋转打开")]
    public Transform lid;
    [Tooltip("盖子打开后的本地欧拉角")]
    public Vector3 openedLocalEuler = new Vector3(-70f, 0f, 0f);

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
        if (manager == null)
            return;

        manager.TryOpenChest();
        if (manager.GameWon && lid != null)
            lid.localRotation = Quaternion.Euler(openedLocalEuler);
    }
}
