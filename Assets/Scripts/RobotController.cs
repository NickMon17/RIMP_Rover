using System;
using UnityEngine;

/// <summary>
/// Робот-курьер: движение на физике (через скорость Rigidbody), батарея и улучшения.
/// Ввод берётся из <see cref="GameInput"/> (новый Input System).
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class RobotController : MonoBehaviour
{
    public enum UpgradeResult
    {
        Activated,
        AlreadyActive,
        NotEnoughResources
    }

    [Header("Движение")]
    [SerializeField, Tooltip("Максимальная скорость вперёд, м/с")]
    private float moveSpeed = 5f;

    [SerializeField, Tooltip("Максимальная скорость назад, м/с")]
    private float reverseSpeed = 2.5f;

    [SerializeField, Tooltip("Скорость поворота, градусов в секунду")]
    private float turnSpeed = 100f;

    [SerializeField, Tooltip("Разгон, м/с²")]
    private float acceleration = 10f;

    [SerializeField, Tooltip("Замедление, когда газ отпущен, м/с²")]
    private float deceleration = 14f;

    [SerializeField, Tooltip("Торможение пробелом или при смене направления, м/с²")]
    private float brakeDeceleration = 28f;

    [SerializeField, Tooltip("Разрешить разворот на месте (как у настоящего робота-доставщика)")]
    private bool turnInPlace = true;

    [SerializeField, Tooltip("Высота уступа, на который робот заезжает сам (бордюры, края дорог), м")]
    private float stepHeight = 0.3f;

    [Header("Батарея")]
    [SerializeField, Tooltip("Ёмкость батареи, %")]
    private float maxCharge = 100f;

    [SerializeField, Tooltip("Расход заряда на каждый метр пути")]
    private float drainPerMeter = 0.3f;

    [SerializeField, Tooltip("Расход заряда в секунду, даже если робот стоит")]
    private float idleDrainPerSecond = 0.05f;

    [SerializeField, Tooltip("Порог низкого заряда, % — ниже включается режим экономии")]
    private float lowChargePercent = 20f;

    [SerializeField, Range(0.2f, 1f), Tooltip("Множитель скорости в режиме экономии")]
    private float lowChargeSpeedFactor = 0.6f;

    private Rigidbody rb;
    private Collider bodyCollider;
    private RoverScissors scissors;

    private Vector2 moveInput;
    private bool brakeInput;
    private bool controlsEnabled = true;

    private float charge;
    private bool lowChargeNotified;
    private bool depleted;

    private int resourcesCollected;
    private int totalResourcesCollected;
    private bool canBreakObstacles;
    private int obstaclesBroken;

    private float distanceTravelled;
    private Vector3 lastPosition;
    private float stuckTimer;

    /// <summary>Батарея села до нуля.</summary>
    public event Action ChargeDepleted;

    /// <summary>Заряд опустился ниже порога «низкого заряда».</summary>
    public event Action LowCharge;

    public int ResourcesCollected => resourcesCollected;
    public int TotalResourcesCollected => totalResourcesCollected;
    public bool CanBreakObstacles => canBreakObstacles;
    public int ObstaclesBroken => obstaclesBroken;

    public float Charge => charge;
    public float MaxCharge => maxCharge;
    public float Charge01 => maxCharge > 0f ? charge / maxCharge : 0f;
    public bool IsLowCharge => Charge01 * 100f <= lowChargePercent;

    public float DistanceTravelled => distanceTravelled;
    public bool ControlsEnabled => controlsEnabled;

    /// <summary>Горизонтальная скорость, м/с.</summary>
    public float Speed
    {
        get
        {
            if (rb == null)
                return 0f;

            Vector3 v = rb.linearVelocity;
            v.y = 0f;
            return v.magnitude;
        }
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        rb.constraints =
            RigidbodyConstraints.FreezeRotationX |
            RigidbodyConstraints.FreezeRotationZ;

        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger)
                continue;

            // Без трения робот скользит вдоль стен, а не «прилипает» к ним.
            if (c.sharedMaterial == null)
            {
                c.sharedMaterial = new PhysicsMaterial("Robot (no friction)")
                {
                    dynamicFriction = 0f,
                    staticFriction = 0f,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                    bounciness = 0f,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                };
            }

            if (bodyCollider == null)
                bodyCollider = c;
        }

        charge = maxCharge;
        lastPosition = rb.position;
    }

    private void Update()
    {
        if (!controlsEnabled)
        {
            moveInput = Vector2.zero;
            brakeInput = true;
            return;
        }

        moveInput = GameInput.Move;
        brakeInput = GameInput.BrakeHeld;
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        Vector3 forward = rb.rotation * Vector3.forward;
        forward.y = 0f;
        forward.Normalize();

        Vector3 velocity = rb.linearVelocity;
        float forwardSpeed = Vector3.Dot(velocity, forward);

        float throttle = depleted ? 0f : moveInput.y;
        float steer = moveInput.x;

        float speedFactor = IsLowCharge ? lowChargeSpeedFactor : 1f;
        float targetSpeed = throttle >= 0f
            ? throttle * moveSpeed * speedFactor
            : throttle * reverseSpeed * speedFactor;

        float rate;
        if (brakeInput)
        {
            targetSpeed = 0f;
            rate = brakeDeceleration;
        }
        else if (Mathf.Abs(throttle) < 0.01f)
        {
            rate = deceleration;
        }
        else if (Mathf.Abs(forwardSpeed) > 0.1f && Mathf.Sign(targetSpeed) != Mathf.Sign(forwardSpeed))
        {
            rate = brakeDeceleration;
        }
        else
        {
            rate = acceleration;
        }

        // Отталкиваемся от реальной скорости: если робот упёрся в стену,
        // скорость не «копится» и он не выстреливает, когда препятствие исчезает.
        float newSpeed = Mathf.MoveTowards(forwardSpeed, targetSpeed, rate * dt);

        Vector3 newVelocity = forward * newSpeed;
        newVelocity.y = velocity.y;
        rb.linearVelocity = newVelocity;

        // Поворот. При езде назад руль инвертируется, как у машины.
        bool reversing = throttle < -0.01f || newSpeed < -0.1f;
        bool canTurn = controlsEnabled && (turnInPlace || Mathf.Abs(newSpeed) > 0.1f);
        float yawRate = canTurn ? steer * turnSpeed * (reversing ? -1f : 1f) : 0f;
        rb.angularVelocity = new Vector3(0f, yawRate * Mathf.Deg2Rad, 0f);

        HandleSteps(forward, targetSpeed, forwardSpeed, dt);
        UpdateBattery(dt);
    }

    /// <summary>
    /// Помогает заехать на невысокий уступ (край дороги, бордюр),
    /// если робот хочет ехать, но стоит на месте.
    /// </summary>
    private void HandleSteps(Vector3 forward, float targetSpeed, float forwardSpeed, float dt)
    {
        if (bodyCollider == null || Mathf.Abs(targetSpeed) < 0.5f)
        {
            stuckTimer = 0f;
            return;
        }

        bool blocked = Mathf.Abs(forwardSpeed) < Mathf.Abs(targetSpeed) * 0.3f;
        stuckTimer = blocked ? stuckTimer + dt : 0f;

        if (stuckTimer < 0.08f)
            return;

        Bounds b = bodyCollider.bounds;
        Vector3 dir = forward * Mathf.Sign(targetSpeed);
        float reach = Mathf.Max(b.extents.x, b.extents.z) + 0.15f;
        float footY = b.min.y;

        Vector3 probe = new Vector3(b.center.x, footY + stepHeight + 0.05f, b.center.z) + dir * reach;

        if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, stepHeight + 0.1f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return;

        if (hit.collider.transform.IsChildOf(transform))
            return;

        float rise = hit.point.y - footY;
        if (rise > 0.01f && rise <= stepHeight)
        {
            rb.position += Vector3.up * (rise + 0.02f) + dir * 0.05f;
            stuckTimer = 0f;
        }
    }

    private void UpdateBattery(float dt)
    {
        Vector3 position = rb.position;
        Vector3 delta = position - lastPosition;
        delta.y = 0f;
        lastPosition = position;

        if (!controlsEnabled)
            return;

        float metres = delta.magnitude;

        // Большой скачок — это телепорт, а не езда: не считаем.
        if (metres < 2f)
        {
            distanceTravelled += metres;
            Drain(metres * drainPerMeter);
        }

        Drain(idleDrainPerSecond * dt);
    }

    private void Drain(float amount)
    {
        if (amount <= 0f || depleted)
            return;

        charge = Mathf.Max(0f, charge - amount);

        if (!lowChargeNotified && IsLowCharge)
        {
            lowChargeNotified = true;
            LowCharge?.Invoke();
        }

        if (charge <= 0f)
        {
            depleted = true;
            ChargeDepleted?.Invoke();
        }
    }

    /// <summary>Подзарядка (ресурсы, зарядные станции).</summary>
    public void AddCharge(float amount)
    {
        if (amount <= 0f || depleted)
            return;

        charge = Mathf.Min(maxCharge, charge + amount);

        // Уведомление о низком заряде сработает снова, если заряд опять упадёт.
        if (Charge01 * 100f > lowChargePercent + 5f)
            lowChargeNotified = false;
    }

    public void CollectResource(int amount)
    {
        resourcesCollected += amount;
        totalResourcesCollected += amount;

        Debug.Log("Собрано ресурсов: " + resourcesCollected);
    }

    /// <summary>Пытается купить модуль разрушения препятствий за ресурсы.</summary>
    public UpgradeResult TryActivateObstacleBreaking(int resourceCost)
    {
        // Если улучшение уже получено, ресурсы повторно не списываем.
        if (canBreakObstacles)
            return UpgradeResult.AlreadyActive;

        if (resourcesCollected < resourceCost)
        {
            Debug.Log("Недостаточно ресурсов! Нужно: " + resourceCost);
            return UpgradeResult.NotEnoughResources;
        }

        resourcesCollected -= resourceCost;
        canBreakObstacles = true;
        scissors = RoverScissors.Install(transform, bodyCollider);

        Debug.Log("Улучшение получено! Разрушение препятствий разблокировано. Осталось ресурсов: " + resourcesCollected);
        return UpgradeResult.Activated;
    }

    public void PlayScissorsCut()
    {
        if (scissors != null)
            scissors.PlayCut();
    }

    public void RegisterObstacleBroken()
    {
        obstaclesBroken++;
    }

    /// <summary>Включает/выключает управление. Без управления робот плавно тормозит до нуля.</summary>
    public void SetControlsEnabled(bool value)
    {
        controlsEnabled = value;

        if (!value)
        {
            moveInput = Vector2.zero;
            brakeInput = true;
        }
    }
}
