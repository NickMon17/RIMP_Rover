using System.Collections;
using UnityEngine;

/// <summary>Завал, который робот убирает по кнопке после установки модуля разрушения.</summary>
public class BreakableObstacle : LevelInteractable
{
    [SerializeField, Tooltip("Длительность анимации разрушения, с")]
    private float breakDuration = 0.25f;

    private bool broken;

    public override string InteractionLabel => "Убрать завал";

    public override void Interact(RobotController robot)
    {
        if (broken)
            return;

        if (!robot.CanBreakObstacles)
        {
            GameManager.Notify("Чтобы убрать завал, установите модуль разрушения", NoticeKind.Warning);
            return;
        }

        broken = true;
        robot.RegisterObstacleBroken();

        // Сразу убираем коллайдеры, чтобы робот проехал без остановки.
        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = false;

        GameManager.Notify("Проход освобождён", NoticeKind.Good);
        StartCoroutine(BreakRoutine());
    }

    private IEnumerator BreakRoutine()
    {
        Vector3 startScale = transform.localScale;
        float t = 0f;

        while (t < breakDuration)
        {
            t += Time.deltaTime;
            float k = 1f - Mathf.Clamp01(t / breakDuration);
            transform.localScale = startScale * (k * k);
            yield return null;
        }

        Destroy(gameObject);
    }
}
