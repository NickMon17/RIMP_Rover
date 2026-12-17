using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Камера от третьего лица: вращение мышью/стиком, зум колесом, плавное следование
/// и защита от стен (камера подъезжает ближе, если между ней и роботом препятствие).
/// При старте выбирается ракурс, который не загораживают здания.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    [Header("Цель")]
    [SerializeField, Tooltip("Робот. Если пусто — найдётся автоматически")]
    private Transform target;

    [SerializeField, Tooltip("Высота точки над роботом, вокруг которой вращается камера, м")]
    private float pivotHeight = 1f;

    [Header("Дистанция и зум")]
    [SerializeField] private float distance = 7f;
    [SerializeField] private float minDistance = 3f;
    [SerializeField] private float maxDistance = 12f;

    [SerializeField, Tooltip("Метров за один щелчок колеса")]
    private float zoomSpeed = 3f;

    [SerializeField] private float zoomSmoothSpeed = 5f;

    [Header("Вращение")]
    [SerializeField, Tooltip("Градусов на пиксель движения мыши")]
    private float mouseSensitivity = 0.15f;

    [SerializeField, Tooltip("Градусов в секунду для стика геймпада")]
    private float gamepadSensitivity = 160f;

    [SerializeField] private bool invertY = false;

    [SerializeField, Tooltip("Наклон камеры при старте, градусы")]
    private float startPitch = 20f;

    [SerializeField] private float minPitch = -5f;
    [SerializeField] private float maxPitch = 70f;

    [Header("Возврат за спину робота")]
    [SerializeField, Tooltip("Камера сама возвращается за робота, если мышь не трогали")]
    private bool autoRecenter = true;

    [SerializeField, Tooltip("Через сколько секунд без движения мыши начинается возврат")]
    private float recenterDelay = 2f;

    [SerializeField] private float recenterSpeed = 2.5f;

    [Header("Следование")]
    [SerializeField, Tooltip("Чем больше, тем плотнее камера держится за роботом")]
    private float followSharpness = 12f;

    [Header("Столкновения камеры со стенами")]
    [SerializeField] private LayerMask collisionMask = Physics.DefaultRaycastLayers;
    [SerializeField] private float collisionRadius = 0.3f;
    [SerializeField] private float collisionPadding = 0.15f;
    [SerializeField] private float minCollisionDistance = 0.6f;

    [SerializeField, Tooltip("При старте повернуть камеру туда, где её не загораживают стены")]
    private bool findClearViewOnStart = true;

    private readonly RaycastHit[] hits = new RaycastHit[16];

    private Transform robotRoot;
    private RobotController robot;

    private float yaw;
    private float pitch;
    private float targetDistance;
    private float currentDistance;
    private float collisionDistance;
    private Vector3 pivot;
    private float lastLookTime = -100f;
    private bool recenterRequested;

    private void Start()
    {
        if (target == null)
        {
            RobotController found = FindAnyObjectByType<RobotController>();
            if (found != null)
                target = found.transform;
        }

        if (target == null)
        {
            Debug.LogWarning("CameraFollow: не назначена цель и робот не найден.");
            enabled = false;
            return;
        }

        robot = target.GetComponentInParent<RobotController>();
        robotRoot = robot != null ? robot.transform : target.root;

        Camera cam = GetComponent<Camera>();
        if (cam != null)
        {
            if (cam.nearClipPlane > 0.1f)
                cam.nearClipPlane = 0.1f;

            // SMAA сглаживает края моделей, тонкие детали и мелкие элементы сцены.
            if (cam.TryGetComponent(out UniversalAdditionalCameraData cameraData))
            {
                cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                cameraData.antialiasingQuality = AntialiasingQuality.High;
            }
        }

        targetDistance = Mathf.Clamp(distance, minDistance, maxDistance);
        currentDistance = targetDistance;
        pitch = Mathf.Clamp(startPitch, minPitch, maxPitch);
        yaw = robotRoot.eulerAngles.y;

        if (findClearViewOnStart)
            yaw = FindClearYaw(yaw);

        SnapToTarget();
    }

    /// <summary>Мгновенно ставит камеру на место, без плавного подлёта.</summary>
    public void SnapToTarget()
    {
        if (target == null)
            return;

        pivot = PivotTarget();
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        collisionDistance = AllowedDistance(rot, currentDistance);
        Apply(rot);
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        float dt = Time.deltaTime;
        if (dt <= 0f)
            return; // пауза

        GameState state = GameManager.Instance != null ? GameManager.Instance.State : GameState.Playing;
        bool playing = state == GameState.Playing;

        if (playing)
            HandleLookInput(dt);

        if (state == GameState.Won)
            yaw += 20f * dt; // победный облёт

        HandleZoom(playing, dt);

        pivot = Vector3.Lerp(pivot, PivotTarget(), Smooth(followSharpness, dt));

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        float allowed = AllowedDistance(rot, currentDistance);

        // К стене — мгновенно (чтобы не заглядывать сквозь неё), от стены — плавно.
        collisionDistance = allowed < collisionDistance
            ? allowed
            : Mathf.Lerp(collisionDistance, allowed, Smooth(4f, dt));

        Apply(rot);
    }

    private void HandleLookInput(float dt)
    {
        Vector2 look = Vector2.zero;

        // Мышь вращает камеру, когда курсор захвачен игрой или зажата правая кнопка.
        if (Cursor.lockState == CursorLockMode.Locked || GameInput.OrbitHeld)
            look += GameInput.LookMouse * mouseSensitivity;

        look += GameInput.LookStick * (gamepadSensitivity * dt);

        if (look.sqrMagnitude > 0.0001f)
        {
            lastLookTime = Time.time;
            recenterRequested = false;
        }

        yaw += look.x;
        pitch += invertY ? look.y : -look.y;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        if (GameInput.RecenterPressed)
            recenterRequested = true;

        float robotYaw = robotRoot.eulerAngles.y;
        bool robotMoving = robot != null && robot.Speed > 0.5f;

        if (recenterRequested)
        {
            yaw = Mathf.LerpAngle(yaw, robotYaw, Smooth(8f, dt));
            pitch = Mathf.Lerp(pitch, startPitch, Smooth(8f, dt));

            if (Mathf.Abs(Mathf.DeltaAngle(yaw, robotYaw)) < 1f)
                recenterRequested = false;
        }
        else if (autoRecenter && robotMoving && Time.time - lastLookTime > recenterDelay)
        {
            yaw = Mathf.LerpAngle(yaw, robotYaw, Smooth(recenterSpeed, dt));
        }
    }

    private void HandleZoom(bool playing, float dt)
    {
        if (playing)
        {
            targetDistance -= GameInput.ZoomScroll * zoomSpeed;
            targetDistance -= GameInput.ZoomAxis * zoomSpeed * 2f * dt;
            targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
        }

        currentDistance = Mathf.Lerp(currentDistance, targetDistance, Smooth(zoomSmoothSpeed, dt));
    }

    private Vector3 PivotTarget()
    {
        return target.position + Vector3.up * pivotHeight;
    }

    private void Apply(Quaternion rot)
    {
        transform.SetPositionAndRotation(pivot - rot * Vector3.forward * collisionDistance, rot);
    }

    /// <summary>Насколько далеко можно отвести камеру, не упираясь в стены.</summary>
    private float AllowedDistance(Quaternion rot, float desired)
    {
        Vector3 dir = -(rot * Vector3.forward);
        int count = Physics.SphereCastNonAlloc(pivot, collisionRadius, dir, hits, desired,
            collisionMask, QueryTriggerInteraction.Ignore);

        float best = desired;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.collider == null)
                continue;

            if (robotRoot != null && hit.collider.transform.IsChildOf(robotRoot))
                continue;

            // distance == 0 — сфера уже внутри коллайдера в начальной точке; такие пропускаем.
            if (hit.distance <= 0f)
                continue;

            best = Mathf.Min(best, hit.distance - collisionPadding);
        }

        return Mathf.Clamp(best, minCollisionDistance, desired);
    }

    /// <summary>
    /// Ищет ракурс, где камеру не загораживают стены: сначала прямо за роботом,
    /// потом всё дальше в стороны.
    /// </summary>
    private float FindClearYaw(float baseYaw)
    {
        float[] offsets = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 135f, -135f, 180f };

        pivot = PivotTarget();
        float bestYaw = baseYaw;
        float bestDistance = -1f;

        foreach (float offset in offsets)
        {
            float candidate = baseYaw + offset;
            float free = AllowedDistance(Quaternion.Euler(pitch, candidate, 0f), currentDistance);

            if (free >= currentDistance * 0.9f)
                return candidate;

            if (free > bestDistance)
            {
                bestDistance = free;
                bestYaw = candidate;
            }
        }

        return bestYaw;
    }

    /// <summary>Коэффициент сглаживания, не зависящий от частоты кадров (60 Гц на Windows, 120 Гц на MacBook).</summary>
    private static float Smooth(float sharpness, float dt)
    {
        return 1f - Mathf.Exp(-sharpness * dt);
    }
}
