using UnityEngine;

/// <summary>
/// Зарядная станция: пока робот стоит в зоне (триггере), батарея заряжается.
/// Создать на сцене: меню Delivery Robot → Добавить зарядную станцию.
/// </summary>
[RequireComponent(typeof(Collider))]
public class ChargingStation : MonoBehaviour
{
    [SerializeField, Tooltip("Сколько % заряда в секунду")]
    private float chargePerSecond = 15f;

    [SerializeField, Tooltip("Необязательно: объект, который мигает во время зарядки")]
    private Renderer indicator;

    [SerializeField] private Color idleColor = new Color(0.2f, 0.8f, 0.4f);
    [SerializeField] private Color chargingColor = new Color(0.4f, 1f, 0.6f);

    private RobotController robotInside;
    private bool fullNotified;
    private MaterialPropertyBlock block;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        RobotController robot = other.GetComponentInParent<RobotController>();
        if (robot == null || robotInside == robot)
            return;

        robotInside = robot;
        fullNotified = false;

        if (robot.Charge01 < 0.999f)
            GameManager.Notify("Зарядка…", NoticeKind.Good);
    }

    private void OnTriggerExit(Collider other)
    {
        RobotController robot = other.GetComponentInParent<RobotController>();
        if (robot != null && robot == robotInside)
            robotInside = null;
    }

    private void Update()
    {
        bool charging = robotInside != null &&
                        robotInside.ControlsEnabled &&
                        robotInside.Charge01 < 0.999f;

        if (charging)
        {
            robotInside.AddCharge(chargePerSecond * Time.deltaTime);

            if (!fullNotified && robotInside.Charge01 >= 0.999f)
            {
                fullNotified = true;
                GameManager.Notify("Батарея заряжена полностью", NoticeKind.Good);
            }
        }

        UpdateIndicator(charging);
    }

    private void UpdateIndicator(bool charging)
    {
        if (indicator == null)
            return;

        if (block == null)
            block = new MaterialPropertyBlock();

        float pulse = charging ? 0.5f + 0.5f * Mathf.Sin(Time.time * 8f) : 0f;
        Color c = Color.Lerp(idleColor, chargingColor, pulse);

        indicator.GetPropertyBlock(block);
        block.SetColor("_BaseColor", c);
        block.SetColor("_EmissionColor", c * (charging ? 2f : 1f));
        indicator.SetPropertyBlock(block);
    }
}
