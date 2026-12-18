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

    [Header("奔跑")]
    [Tooltip("按住 Shift 移动时的速度倍率")]
    public float runMultiplier = 1.5f;

    [Header("动画")]
    [Tooltip("留空会自动在 Player 及其子物体中查找 Animator")]
    public Animator animator;
    [Tooltip("Animator Controller 里的走路 Bool 参数名")]
    public string walkParameter = "isWalk";
    [Tooltip("Animator Controller 里的奔跑 Bool 参数名")]
    public string runParameter = "isRun";
    [Tooltip("Animator Controller 里的跳跃 Bool 参数名")]
    public string jumpParameter = "isJump";

    CharacterController cc;
    float verticalVelocity;
    bool isJumping;
    int walkParamHash;
    int runParamHash;
    int jumpParamHash;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (cc == null)
            enabled = false;

        SetupAnimator();
        walkParamHash = Animator.StringToHash(walkParameter);
        runParamHash = Animator.StringToHash(runParameter);
        jumpParamHash = Animator.StringToHash(jumpParameter);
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

        // 3. 按住 Shift 奔跑，否则为走路
        bool isRunning = isMoving &&
                         (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        bool isWalking = isMoving && !isRunning;
        float moveSpeed = isRunning ? speed * runMultiplier : speed;

        // 4. 地面检测：落地后压住竖直速度，避免在斜坡上飘起来
        bool grounded = cc.isGrounded;
        if (grounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        // 5. 空格跳跃（只在站在地面上且按下的那一帧触发）
        bool jumpedThisFrame = false;
        if (grounded && Input.GetKeyDown(KeyCode.Space))
        {
            verticalVelocity = jumpForce;
            jumpedThisFrame = true;
        }

        // 6. 重力
        verticalVelocity += gravity * Time.deltaTime;

        // 7. 合并水平与竖直位移，一次 Move 完成
        Vector3 velocity = moveDir * moveSpeed + Vector3.up * verticalVelocity;
        cc.Move(velocity * Time.deltaTime);

        // 8. 角色朝向移动方向
        if (isMoving)
            transform.rotation = Quaternion.LookRotation(moveDir, Vector3.up);

        // 9. 跳跃动画状态：起跳或在空中 → 播放 Jump；落地 → 结束
        if (jumpedThisFrame || !grounded)
            isJumping = true;
        if (grounded && !jumpedThisFrame && verticalVelocity <= 0f)
            isJumping = false;

        // 10. 驱动动画参数：Idle / Walk / Run / Jump
        if (animator != null)
        {
            animator.SetBool(walkParamHash, isWalking);
            animator.SetBool(runParamHash, isRunning);
            animator.SetBool(jumpParamHash, isJumping);
        }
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
