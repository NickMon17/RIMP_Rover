using System.Collections;
using UnityEngine;

/// <summary>Крепит ножницы на корпусе и поворачивает оба лезвия вокруг общего шарнира.</summary>
public sealed class RoverScissors : MonoBehaviour
{
    private const string ModelFolder = "RoverScissors/";
    private const float BladeSweep = 28f;
    private const float CloseDuration = 0.12f;
    private const float OpenDuration = 0.20f;

    private Transform upperArm;
    private Transform lowerArm;
    private float upperClosingAngle;
    private float closure;
    private Coroutine cutAnimation;

    public static RoverScissors Install(Transform rover, Collider bodyCollider)
    {
        GameObject mountModel = Resources.Load<GameObject>(ModelFolder + "RoverScissors");
        GameObject upperModel = Resources.Load<GameObject>(ModelFolder + "ScissorsUpperArm");
        GameObject lowerModel = Resources.Load<GameObject>(ModelFolder + "ScissorsLowerArm");
        if (mountModel == null || upperModel == null || lowerModel == null)
        {
            Debug.LogWarning("Не найдены все части модели ножниц.", rover);
            return null;
        }

        if (!TryGetModelBounds(rover, out Bounds roverBounds))
            return null;

        GameObject scissors = Instantiate(mountModel, rover, false);
        scissors.name = "Ножницы";
        Transform mount = scissors.transform;
        mount.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        mount.localScale = Vector3.one;

        if (!TryGetModelBounds(mount, out Bounds baseBounds))
        {
            Destroy(scissors);
            return null;
        }

        // У всех трёх моделей начало координат находится на оси шарнира.
        Transform upper = Instantiate(upperModel, mount, false).transform;
        Transform lower = Instantiate(lowerModel, mount, false).transform;
        upper.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        lower.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

        if (!TryGetModelBounds(mount, out Bounds toolBounds) || toolBounds.size.x < 0.001f ||
            !TryGetModelBounds(upper, out Bounds upperBounds))
        {
            Destroy(scissors);
            return null;
        }

        // Крепление находится позади шарнира. Учитываем возможное отражение осей при импорте OBJ.
        bool reversed = baseBounds.center.z > 0f;
        if (reversed)
        {
            mount.localRotation = Quaternion.Euler(0f, 180f, 0f);
            toolBounds.center = new Vector3(-toolBounds.center.x, toolBounds.center.y, -toolBounds.center.z);
        }

        float scale = roverBounds.size.x * 0.76f / toolBounds.size.x;
        float overlap = Mathf.Min(roverBounds.size.z, toolBounds.size.z * scale) * 0.16f;
        // Центр основного коллайдера задаёт высоту крепления на корпусе.
        float mountHeight = roverBounds.center.y;
        if (bodyCollider != null)
            mountHeight = Mathf.Min(mountHeight, rover.InverseTransformPoint(bodyCollider.bounds.center).y);

        mount.localScale = Vector3.one * scale;
        mount.localPosition = new Vector3(
            roverBounds.center.x - toolBounds.center.x * scale,
            mountHeight - toolBounds.center.y * scale,
            roverBounds.max.z - overlap - toolBounds.min.z * scale);

        RoverScissors tool = scissors.AddComponent<RoverScissors>();
        tool.upperArm = upper;
        tool.lowerArm = lower;
        tool.upperClosingAngle = (reversed ? BladeSweep : -BladeSweep) * Mathf.Sign(upperBounds.center.x);
        return tool;
    }

    public void PlayCut()
    {
        // При повторном нажатии продолжаем движение от текущего положения без скачка.
        if (cutAnimation != null)
            StopCoroutine(cutAnimation);

        cutAnimation = StartCoroutine(Cut());
    }

    private IEnumerator Cut()
    {
        yield return MoveBlades(1f, CloseDuration);
        yield return MoveBlades(0f, OpenDuration);
        cutAnimation = null;
    }

    private IEnumerator MoveBlades(float target, float duration)
    {
        float start = closure;
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            SetClosure(Mathf.SmoothStep(start, target, time / duration));
            yield return null;
        }

        SetClosure(target);
    }

    private void SetClosure(float amount)
    {
        closure = amount;
        float angle = upperClosingAngle * amount;
        upperArm.localRotation = Quaternion.Euler(0f, angle, 0f);
        lowerArm.localRotation = Quaternion.Euler(0f, -angle, 0f);
    }

    private static bool TryGetModelBounds(Transform root, out Bounds bounds)
    {
        bool hasBounds = false;
        bounds = default;

        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled)
                continue;

            Bounds localBounds = renderer.localBounds;
            Matrix4x4 toRoot = root.worldToLocalMatrix * renderer.localToWorldMatrix;

            // Углы локального меша дают границы в системе ровера независимо от его поворота на карте.
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = new Vector3(
                    (corner & 1) == 0 ? localBounds.min.x : localBounds.max.x,
                    (corner & 2) == 0 ? localBounds.min.y : localBounds.max.y,
                    (corner & 4) == 0 ? localBounds.min.z : localBounds.max.z);
                point = toRoot.MultiplyPoint3x4(point);

                if (hasBounds)
                    bounds.Encapsulate(point);
                else
                {
                    bounds = new Bounds(point, Vector3.zero);
                    hasBounds = true;
                }
            }
        }

        return hasBounds;
    }
}
