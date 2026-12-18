using UnityEngine;

/// <summary>
/// 玩家移动与跳跃（使用 CharacterController）。
/// 移动：WASD / 方向键；跳跃：空格键。
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerMove : MonoBehaviour
{
    [Header("移动")]
    public float speed = 6f;

    [Header("跳跃")]
    public float jumpForce = 7f;
    public float gravity = -20f;

    [Header("动画")]
    [Tooltip("留空会自动在 Player 及其子物体中查找 Animator")]
    public Animator animator;
    [Tooltip("Animator Controller 里的走路 Bool 参数名")]
    public string walkParameter = "isWalk";

    CharacterController cc;
    float verticalVelocity;
    int walkParamHash;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (cc == null)
            enabled = false;

        SetupAnimator();
        walkParamHash = Animator.StringToHash(walkParameter);
    }

    void Update()
    {
        if (cc == null) return;

        // 1. 读取移动输入（WASD / 方向键）
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        // 2. 计算水平移动方向（斜向移动不会更快）
        Vector3 moveDir = new Vector3(h, 0f, v);
        if (moveDir.sqrMagnitude > 1f)
            moveDir.Normalize();

        bool isMoving = moveDir.sqrMagnitude > 0.01f;

        // 3. 地面检测：落地后压住竖直速度，避免在斜坡上飘起来
        bool grounded = cc.isGrounded;
        if (grounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        // 4. 空格跳跃（只在站在地面上且按下的那一帧触发）
        if (grounded && Input.GetKeyDown(KeyCode.Space))
            verticalVelocity = jumpForce;

        // 5. 重力
        verticalVelocity += gravity * Time.deltaTime;

        // 6. 合并水平与竖直位移，一次 Move 完成
        Vector3 velocity = moveDir * speed + Vector3.up * verticalVelocity;
        cc.Move(velocity * Time.deltaTime);

        // 7. 角色朝向移动方向
        if (isMoving)
            transform.rotation = Quaternion.LookRotation(moveDir, Vector3.up);

        // 8. 驱动动画：走路时 isWalk = true，停下时 isWalk = false
        if (animator != null)
            animator.SetBool(walkParamHash, isMoving);
    }

    /// <summary>
    /// 当前场景里 Player 父物体上的 Animator 没有 Avatar，而模型子物体上的
    /// Animator 才有 Avatar。人形动画必须用带 Avatar 的那个 Animator 播放，
    /// 所以这里自动把 Controller 交给带 Avatar 的 Animator，并关闭多余的 Animator。
    /// </summary>
    void SetupAnimator()
    {
        Animator[] animators = GetComponentsInChildren<Animator>(true);
        if (animators.Length == 0)
        {
            animator = null;
            return;
        }

        // 优先找带有效 Avatar 的 Animator（通常在人物模型的 FBX 根节点上）
        Animator avatarAnimator = null;
        foreach (Animator a in animators)
        {
            if (a.avatar != null && a.avatar.isValid)
            {
                avatarAnimator = a;
                break;
            }
        }

        // 再找挂着 Animator Controller 的 Animator
        Animator controllerAnimator = null;
        foreach (Animator a in animators)
        {
            if (a.runtimeAnimatorController != null)
            {
                controllerAnimator = a;
                break;
            }
        }

        // 最终用于播放的 Animator：优先带 Avatar 的那个
        Animator chosen = avatarAnimator != null ? avatarAnimator : animator;
        if (chosen == null) chosen = controllerAnimator;
        if (chosen == null)
        {
            animator = null;
            return;
        }

        // 把 Controller 交给带 Avatar 的 Animator，否则人形动画不会动
        if (chosen.runtimeAnimatorController == null && controllerAnimator != null)
            chosen.runtimeAnimatorController = controllerAnimator.runtimeAnimatorController;

        // 位移由脚本控制，动画不要带根运动，否则模型会在 Player 下自己漂移
        chosen.applyRootMotion = false;

        // 其它 Animator 全部禁用，避免多个 Animator 抢同一套骨骼
        foreach (Animator a in animators)
            a.enabled = (a == chosen);

        animator = chosen;
    }
}
