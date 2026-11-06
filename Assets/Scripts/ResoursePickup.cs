
using UnityEngine;

public class ResourcePickup : MonoBehaviour
{
    [SerializeField] private int resourceValue = 1;
    [SerializeField] private float rotationSpeed = 90f;

    private void Update()
    {
        // Вращение ресурса
        transform.Rotate(
            0f,
            rotationSpeed * Time.deltaTime,
            0f
        );
    }

    private void OnTriggerEnter(Collider other)
    {
        // Проверяем, что ресурс коснулся робота
        RobotController robot =
            other.GetComponentInParent<RobotController>();

        if (robot == null)
            return;

        // Добавляем ресурс
        robot.CollectResource(resourceValue);

        // Удаляем подобранный объект
        Destroy(gameObject);
    }
}
