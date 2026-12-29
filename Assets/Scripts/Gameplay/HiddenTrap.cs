using System.Collections;
using UnityEngine;

/// <summary>
/// 隐藏陷阱：玩家踩中后传送到地下区域。
/// 挂在带 Is Trigger 的 Collider 物体上。
/// </summary>
[RequireComponent(typeof(Collider))]
public class HiddenTrap : MonoBehaviour
{
    [Tooltip("玩家传送到的地下入口位置")]
    public Transform teleportTarget;

    [Tooltip("可选：进入地下后切换到地下摄像机视角")]
    public UndergroundCameraZone undergroundCameraZone;

    [Tooltip("踩中后延迟多久传送，制造一点掉落感")]
    public float fallDelay = 0.12f;

    [Tooltip("传送后是否暂时锁定移动，避免玩家落地瞬间又冲出去；0 表示不锁")]
    public float inputLockSeconds = 0f;

    [Tooltip("触发后是否禁用这个陷阱，避免重复触发")]
    public bool disableAfterTrigger = true;

    bool triggered;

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
        if (triggered)
            return;

        if (!other.CompareTag("Player"))
            return;

        if (GameManager.Instance != null && GameManager.Instance.GameEnded)
            return;

        if (teleportTarget == null)
        {
            Debug.LogWarning("[HiddenTrap] " + name + " 没有设置 teleportTarget。");
            return;
        }

        PlayerMove playerMove = other.GetComponentInParent<PlayerMove>();
        if (playerMove == null)
            return;

        triggered = true;

        if (disableAfterTrigger)
        {
            foreach (Collider col in GetComponents<Collider>())
                col.enabled = false;
        }

        StartCoroutine(TeleportRoutine(playerMove));
    }

    IEnumerator TeleportRoutine(PlayerMove playerMove)
    {
        if (fallDelay > 0f)
            yield return new WaitForSeconds(fallDelay);

        if (playerMove == null)
            yield break;

        if (GameManager.Instance != null && GameManager.Instance.GameEnded)
            yield break;

        playerMove.TeleportTo(teleportTarget.position);

        if (inputLockSeconds > 0f)
            playerMove.LockInputUntilReleased(inputLockSeconds);

        if (undergroundCameraZone != null)
            undergroundCameraZone.EnterZone();
    }
}
