using System.Collections;
using UnityEngine;

/// <summary>Завал, который робот ломает тараном после установки модуля разрушения.</summary>
public class BreakableObstacle : MonoBehaviour
{
    [SerializeField, Tooltip("Длительность анимации разрушения, с")]
    private float breakDuration = 0.25f;

    private bool broken;

    private void OnCollisionEnter(Collision collision)
    {
        if (broken)
            return;

        RobotController robot = collision.collider.GetComponentInParent<RobotController>();
        if (robot == null)
            return;

        if (!robot.CanBreakObstacles)
        {
            GameManager.Notify("Завал не проехать: нужен модуль разрушения", NoticeKind.Warning);
            return;
        }

        broken = true;
        robot.RegisterObstacleBroken();

        // Сразу убираем коллайдеры, чтобы робот проехал без остановки.
        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = false;

        GameManager.Notify("Препятствие разрушено!", NoticeKind.Good);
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
