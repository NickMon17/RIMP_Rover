using UnityEngine;

/// <summary>Ресурс на карте: вращается, покачивается и немного подзаряжает батарею.</summary>
public class ResourcePickup : MonoBehaviour
{
    [SerializeField] private int resourceValue = 1;

    [SerializeField, Tooltip("Сколько % заряда даёт ресурс")]
    private float chargeBonus = 8f;

    [SerializeField] private float rotationSpeed = 90f;

    [SerializeField, Tooltip("Амплитуда покачивания, м")]
    private float bobHeight = 0.15f;

    [SerializeField] private float bobSpeed = 2f;

    private Vector3 basePosition;
    private float bobPhase;
    private bool collected;

    private void Start()
    {
        basePosition = transform.position;
        // Чтобы ресурсы не качались синхронно.
        bobPhase = (basePosition.x + basePosition.z) * 0.37f;
    }

    private void Update()
    {
        transform.Rotate(0f, rotationSpeed * Time.deltaTime, 0f, Space.World);

        if (bobHeight > 0f)
        {
            float offset = Mathf.Sin(Time.time * bobSpeed + bobPhase) * bobHeight;
            transform.position = basePosition + Vector3.up * offset;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected)
            return;

        RobotController robot = other.GetComponentInParent<RobotController>();
        if (robot == null || !robot.ControlsEnabled)
            return;

        collected = true;

        robot.CollectResource(resourceValue);
        robot.AddCharge(chargeBonus);

        string text = chargeBonus > 0f
            ? $"+{resourceValue} ресурс  ·  +{chargeBonus:0}% заряда"
            : $"+{resourceValue} ресурс";
        GameManager.Notify(text, NoticeKind.Good);

        Destroy(gameObject);
    }
}
