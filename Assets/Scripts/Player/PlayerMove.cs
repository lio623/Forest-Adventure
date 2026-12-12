using UnityEngine;

public class PlayerMove : MonoBehaviour
{
    public float speed = 6f;
    public float jumpForce = 7f;
    public float gravity = -20f;

    CharacterController cc;
    Vector3 velocity;
    MovingPlatform currentPlatform;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (cc == null)
            enabled = false;
    }

    void Update()
    {
        if (cc == null) return;
        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");
        Vector3 move = new Vector3(h, 0f, v);
        if (move.sqrMagnitude > 1f) move.Normalize();

        cc.Move(move * speed * Time.deltaTime);

        if (cc.isGrounded && velocity.y < 0f) velocity.y = -2f;
        if (cc.isGrounded && Input.GetButtonDown("Jump")) velocity.y = jumpForce;
        velocity.y += gravity * Time.deltaTime;
        cc.Move(velocity * Time.deltaTime);

        if (move.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(move);
    }

    void LateUpdate()
    {
        if (currentPlatform != null)
        {
            cc.Move(currentPlatform.Delta);
            currentPlatform = null;
        }
    }

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.collider.GetComponent<Trap>() != null && GameManager.Instance != null)
            GameManager.Instance.Respawn();

        if (hit.normal.y > 0.5f)
        {
            MovingPlatform platform = hit.collider.GetComponent<MovingPlatform>();
            if (platform != null) currentPlatform = platform;
        }
    }
}