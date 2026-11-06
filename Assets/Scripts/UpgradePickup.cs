
using UnityEngine;

public class UpgradePickup : MonoBehaviour
{
    [SerializeField] private int requiredResources = 3;
    [SerializeField] private float rotationSpeed = 90f;

    private void Update()
    {
        transform.Rotate(
            0f,
            rotationSpeed * Time.deltaTime,
            0f
        );
    }

    private void OnTriggerEnter(Collider other)
    {
        RobotController robot =
            other.GetComponentInParent<RobotController>();

        if (robot == null)
            return;

        bool activated = robot.ActivateObstacleBreaking(requiredResources);

        if (activated)
        {
            Debug.Log("Перманентное улучшение активировано!");
            Destroy(gameObject);
        }
    }
}
