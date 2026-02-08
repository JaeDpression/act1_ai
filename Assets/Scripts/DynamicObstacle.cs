using UnityEngine;

public class DynamicObstacle : MonoBehaviour
{
    public Vector3 movementAxis = Vector3.right;
    public float distance = 5f;
    public float speed = 2f;

    private Vector3 startPos;

    void Start()
    {
        startPos = transform.position;
    }

    void Update()
    {
        float offset = Mathf.PingPong(Time.time * speed, distance);
        transform.position = startPos + movementAxis.normalized * offset;
    }
}
