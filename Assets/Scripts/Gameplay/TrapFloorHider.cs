using UnityEngine;

/// <summary>
/// 隐藏陷阱的伪装地面。
/// 挂在带 Is Trigger 的 Collider 物体上，和 HiddenTrap 一起使用。
/// 只负责隐藏画面，传送仍由 HiddenTrap 完成。
/// </summary>
public class TrapFloorHider : MonoBehaviour
{
    [Tooltip("踩中后要隐藏的伪装地面")]
    public GameObject fakeFloor;

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player") || fakeFloor == null)
            return;

        fakeFloor.SetActive(false);
    }
}
