using UnityEngine;

public class MovingPlatform : MonoBehaviour
{
    public Vector3 distance = new Vector3(4f, 0f, 0f);
    public float speed = 1f;
    public Vector3 Delta { get; private set; }

    Vector3 start;
    Vector3 lastPos;

    void Start()
    {
        start = transform.position;
        lastPos = start;
    }

    void Update()
    {
        float ping = Mathf.PingPong(Time.time * speed, 1f);
        transform.position = start + distance * ping;
        Delta = transform.position - lastPos;
        lastPos = transform.position;
    }
}
