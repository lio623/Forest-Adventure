using UnityEngine;

/// <summary>
/// 普通障碍物：玩家从侧面碰到时扣除生命并返回检查点。
/// 挂在带普通 Collider（不要勾选 Is Trigger）的障碍物上。
/// 顶部可以安全站立；跳跃越过的木箱、石块可以挂这个脚本。
/// </summary>
public class DamageObstacle : MonoBehaviour
{
    public int damage = 1;
    [Tooltip("勾选：受伤后回到最近检查点；取消勾选：回到碰撞前最后站立的位置")]
    public bool returnToCheckpoint = true;

    void Awake()
    {
        // 同一物体同时挂了 HazardZone 和 DamageObstacle 时，只让 HazardZone 生效
        if (GetComponent<HazardZone>() != null)
            enabled = false;
    }
}
