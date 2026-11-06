using UnityEngine;

/// <summary>Модуль разрушения препятствий: покупается за ресурсы при въезде в зону.</summary>
public class UpgradePickup : MonoBehaviour
{
    [SerializeField] private int requiredResources = 3;
    [SerializeField] private float rotationSpeed = 90f;

    private bool used;

    public int RequiredResources => requiredResources;

    private void Update()
    {
        transform.Rotate(0f, rotationSpeed * Time.deltaTime, 0f, Space.World);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (used)
            return;

        RobotController robot = other.GetComponentInParent<RobotController>();
        if (robot == null || !robot.ControlsEnabled)
            return;

        switch (robot.TryActivateObstacleBreaking(requiredResources))
        {
            case RobotController.UpgradeResult.Activated:
                used = true;
                GameManager.Notify("Модуль разрушения установлен! Теперь завалы можно таранить", NoticeKind.Good);
                Destroy(gameObject);
                break;

            case RobotController.UpgradeResult.AlreadyActive:
                used = true;
                Destroy(gameObject);
                break;

            case RobotController.UpgradeResult.NotEnoughResources:
                int missing = requiredResources - robot.ResourcesCollected;
                GameManager.Notify($"Для модуля не хватает ресурсов: ещё {missing} из {requiredResources}", NoticeKind.Warning);
                break;
        }
    }
}
