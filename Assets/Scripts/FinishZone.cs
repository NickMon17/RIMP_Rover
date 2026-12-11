using UnityEngine;

/// <summary>Точка автоматической доставки в старых сценах, где ещё нет подъездной двери.</summary>
public class FinishZone : MonoBehaviour
{
    [SerializeField, Tooltip("Адрес, который показывается в задании")]
    private string destinationName = "1-я Красноармейская ул., д. 1";

    [SerializeField, Tooltip("Высота метки-указателя над землёй, м")]
    private float markerHeight = 2.5f;

    private bool finished;

    public string DestinationName => destinationName;

    /// <summary>Точка, на которую указывает метка в интерфейсе.</summary>
    public Vector3 MarkerPosition
    {
        get
        {
            Collider c = GetComponent<Collider>();
            if (c == null)
                return transform.position + Vector3.up * markerHeight;

            Bounds b = c.bounds;
            return new Vector3(b.center.x, b.min.y + markerHeight, b.center.z);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (finished || (GameManager.Instance != null && GameManager.Instance.DeliveryDoor != null))
            return;

        RobotController robot = other.GetComponentInParent<RobotController>();
        if (robot == null || !robot.ControlsEnabled)
            return;

        finished = true;

        if (GameManager.Instance != null)
            GameManager.Instance.CompleteDelivery();
        else
            Debug.Log("Заказ доставлен!");
    }
}
