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
    [Tooltip("这个宝箱对应的结局。选 Auto 时会根据所在路线自动判断")]
    public TreasureEnding ending = TreasureEnding.Auto;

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

        manager.TryOpenChest(ResolveEnding());
        if (manager.GameWon && lid != null)
            lid.localRotation = Quaternion.Euler(openedLocalEuler);
    }

    /// <summary>
    /// 场景里的旧宝箱没有手动指定结局时，沿着父物体名称判断它属于哪条路线。
    /// 路线 A（山谷）使用金色宝箱，路线 B（神秘森林）使用蓝色宝箱。
    /// </summary>
    public TreasureEnding ResolveEnding()
    {
        if (ending != TreasureEnding.Auto)
            return ending;

        Transform current = transform;
        while (current != null)
        {
            string objectName = current.name;
            if (objectName.Contains("Route_B") || objectName.Contains("Treasure_B") ||
                objectName.Contains("RouteB"))
            {
                return TreasureEnding.Forest;
            }

            if (objectName.Contains("Route_A") || objectName.Contains("Treasure_A") ||
                objectName.Contains("RouteA"))
            {
                return TreasureEnding.Valley;
            }

            current = current.parent;
        }

        return TreasureEnding.Valley;
    }
}
