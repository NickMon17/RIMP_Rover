
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class RobotController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float reverseSpeed = 2.5f;
    [SerializeField] private float turnSpeed = 100f;

    private Rigidbody rb;

    private float moveInput;
    private float turnInput;
    private int resourcesCollected = 0;

    private bool canBreakObstacles = false;

    public int ResourcesCollected => resourcesCollected;

    public bool CanBreakObstacles => canBreakObstacles;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        rb.constraints =
            RigidbodyConstraints.FreezeRotationX |
            RigidbodyConstraints.FreezeRotationZ;

        rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    private void Update()
    {
        moveInput = 0f;
        turnInput = 0f;

        // Движение вперёд
        if (Input.GetKey(KeyCode.W) ||
            Input.GetKey(KeyCode.UpArrow))
            moveInput = 1f;

        // Движение назад
        if (Input.GetKey(KeyCode.S) ||
            Input.GetKey(KeyCode.DownArrow))
            moveInput = -1f;

        // Поворот налево
        if (Input.GetKey(KeyCode.A) ||
            Input.GetKey(KeyCode.LeftArrow))
            turnInput = -1f;

        // Поворот направо
        if (Input.GetKey(KeyCode.D) ||
            Input.GetKey(KeyCode.RightArrow))
            turnInput = 1f;
    }
    public void CollectResource(int amount)
    {
        resourcesCollected += amount;

        Debug.Log("Собрано ресурсов: " + resourcesCollected);
    }

    public bool ActivateObstacleBreaking(int resourceCost)
    {
        // Если улучшение уже получено,
        // повторно ресурсы не списываем
        if (canBreakObstacles)
            return true;

        if (resourcesCollected < resourceCost)
        {
            Debug.Log("Недостаточно ресурсов! Нужно: " + resourceCost);
            return false;
        }

        resourcesCollected -= resourceCost;

        canBreakObstacles = true;

        Debug.Log("Улучшение получено! Разрушение препятствий разблокировано навсегда.");
        Debug.Log("Осталось ресурсов: " + resourcesCollected);

        return true;
    }

    private void FixedUpdate()
    {
        float speed = moveInput >= 0f
            ? moveSpeed
            : reverseSpeed;

        Vector3 movement =
            transform.forward *
            moveInput *
            speed *
            Time.fixedDeltaTime;

        rb.MovePosition(rb.position + movement);

        if (Mathf.Abs(moveInput) > 0.01f)
        {
            float direction = moveInput >= 0f ? 1f : -1f;

            Quaternion rotation = Quaternion.Euler(
                0f,
                turnInput * turnSpeed *
                direction * Time.fixedDeltaTime,
                0f
            );

            rb.MoveRotation(rb.rotation * rotation);
        }
    }
}
