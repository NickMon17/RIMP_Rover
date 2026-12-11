using UnityEngine;

/// <summary>Модуль разрушения препятствий: устанавливается по кнопке за собранные ресурсы.</summary>
public class UpgradePickup : LevelInteractable
{
    [SerializeField] private int requiredResources = 3;
    [SerializeField] private float rotationSpeed = 90f;

    private bool used;

    public int RequiredResources => requiredResources;
    public override string InteractionLabel => $"Установить модуль · {requiredResources} ресурса";

    private void Update()
    {
        transform.Rotate(0f, rotationSpeed * Time.deltaTime, 0f, Space.World);
    }

    public override void Interact(RobotController robot)
    {
        if (used)
            return;

        switch (robot.TryActivateObstacleBreaking(requiredResources))
        {
            case RobotController.UpgradeResult.Activated:
                used = true;
                GameManager.Notify("Модуль установлен. Теперь завалы можно убрать по F", NoticeKind.Good);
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
