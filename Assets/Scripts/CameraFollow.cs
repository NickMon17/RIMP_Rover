
using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;

    [Header("Camera Position")]
    [SerializeField] private float distance = 7f;
    [SerializeField] private float height = 4f;
    [SerializeField] private float smoothSpeed = 5f;

    [Header("Zoom")]
    [SerializeField] private float minDistance = 3f;
    [SerializeField] private float maxDistance = 12f;
    [SerializeField] private float zoomSpeed = 3f;
    [SerializeField] private float zoomSmoothSpeed = 5f;

    private float currentDistance;
    private float targetDistance;

    private void Start()
    {
        currentDistance = distance;
        targetDistance = distance;
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        // Получаем прокрутку колесика мыши
        float scroll = Input.GetAxis("Mouse ScrollWheel");

        // Меняем дистанцию камеры
        targetDistance -= scroll * zoomSpeed;

        // Ограничиваем приближение и отдаление
        targetDistance = Mathf.Clamp(
            targetDistance,
            minDistance,
            maxDistance
        );

        // Плавное изменение масштаба камеры
        currentDistance = Mathf.Lerp(
            currentDistance,
            targetDistance,
            zoomSmoothSpeed * Time.deltaTime
        );

        // Рассчитываем положение камеры
        Vector3 desiredPosition =
            target.position
            - target.forward * currentDistance
            + Vector3.up * height;

        // Плавное следование за роботом
        transform.position = Vector3.Lerp(
            transform.position,
            desiredPosition,
            smoothSpeed * Time.deltaTime
        );

        // Камера всегда смотрит на робота
        Vector3 lookPoint =
            target.position + Vector3.up * 0.5f;

        transform.LookAt(lookPoint);
    }
}
