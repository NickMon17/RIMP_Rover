using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Объект, с которым робот может взаимодействовать в пределах видимости.</summary>
public abstract class LevelInteractable : MonoBehaviour
{
    [SerializeField, Min(0f)] private float interactionRange = 4f;

    private const float OutlineThickness = 0.035f;
    private static Material outlineMaterial;

    private Collider interactionCollider;
    private List<MeshRenderer> outlines;
    private readonly List<MeshRenderer> highlightRenderers = new List<MeshRenderer>();
    private readonly List<MaterialPropertyBlock> highlightProperties = new List<MaterialPropertyBlock>();

    public abstract string InteractionLabel { get; }
    protected virtual bool RequiresLineOfSight => true;

    public Vector3 InteractionPromptPosition
    {
        get
        {
            Bounds bounds = interactionCollider.bounds;
            return new Vector3(bounds.center.x, bounds.max.y + 0.3f, bounds.center.z);
        }
    }

    protected virtual void Awake()
    {
        interactionCollider = GetComponent<Collider>();

        // У импортированной модели двери уже есть MeshCollider, а для взаимодействия
        // добавлен BoxCollider. GetComponent<Collider>() мог выбрать не тот коллайдер.
        if (interactionCollider is MeshCollider meshCollider && !meshCollider.convex)
        {
            BoxCollider boxCollider = GetComponent<BoxCollider>();
            if (boxCollider != null)
                interactionCollider = boxCollider;
        }
    }

    private void OnDisable()
    {
        SetHighlighted(false);
    }

    public bool TryGetDistance(Vector3 origin, out float distance)
    {
        distance = 0f;
        if (!isActiveAndEnabled || interactionCollider == null || !interactionCollider.enabled)
            return false;

        // ClosestPoint не рассчитывает поверхность невыпуклого MeshCollider и может
        // вернуть origin из любой точки карты. Тогда объект получает дистанцию 0 и
        // вечно перехватывает F. Для таких моделей достаточно дистанции до границ.
        Vector3 closestPoint = interactionCollider is MeshCollider mesh && !mesh.convex
            ? interactionCollider.bounds.ClosestPoint(origin)
            : interactionCollider.ClosestPoint(origin);
        Vector3 offset = closestPoint - origin;
        distance = offset.magnitude;
        if (distance > interactionRange)
            return false;

        // Триггеры ресурсов не загораживают цель. Стены и завалы загораживают,
        // если конкретному типу объекта нужна прямая видимость.
        if (!RequiresLineOfSight || distance < 0.01f)
            return true;

        bool obstructed = Physics.Raycast(origin, offset / distance, out RaycastHit hit, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        return !obstructed || hit.collider.transform.IsChildOf(transform);
    }

    public void SetHighlighted(bool highlighted)
    {
        if (highlighted && outlines == null)
            CreateOutlines();

        if (outlines == null)
            return;

        foreach (MeshRenderer outline in outlines)
            if (outline != null)
                outline.enabled = highlighted;

        // Контур на открытых или очень тонких импортированных мешах может пропадать.
        // Небольшой оттенок исходного материала делает выделение заметным в любом случае.
        for (int i = 0; i < highlightRenderers.Count; i++)
        {
            if (highlightRenderers[i] != null)
                highlightRenderers[i].SetPropertyBlock(highlighted ? highlightProperties[i] : null);
        }
    }

    private void CreateOutlines()
    {
        outlines = new List<MeshRenderer>();
        if (outlineMaterial == null)
            outlineMaterial = Resources.Load<Material>("InteractionOutline");

        if (outlineMaterial == null)
            return;

        foreach (MeshFilter source in GetComponentsInChildren<MeshFilter>())
        {
            Mesh mesh = source.sharedMesh;
            if (mesh == null || !source.TryGetComponent(out MeshRenderer sourceRenderer) || !sourceRenderer.enabled)
                continue;

            Color baseColor = Color.white;
            Material sourceMaterial = sourceRenderer.sharedMaterial;
            if (sourceMaterial != null)
            {
                if (sourceMaterial.HasProperty("_BaseColor"))
                    baseColor = sourceMaterial.GetColor("_BaseColor");
                else if (sourceMaterial.HasProperty("_Color"))
                    baseColor = sourceMaterial.GetColor("_Color");
            }

            Color tint = Color.Lerp(baseColor, new Color(0.25f, 0.9f, 1f, baseColor.a), 0.4f);
            tint.a = baseColor.a;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", tint);
            properties.SetColor("_Color", tint);
            highlightRenderers.Add(sourceRenderer);
            highlightProperties.Add(properties);

            // Дочерняя оболочка повторяет движение меша. Толщина считается в метрах.
            Vector3 extents = Vector3.Scale(mesh.bounds.extents, source.transform.lossyScale);
            Vector3 scale = new Vector3(ExpandedScale(extents.x), ExpandedScale(extents.y), ExpandedScale(extents.z));
            Vector3 center = mesh.bounds.center;

            var shell = new GameObject("Interaction outline");
            shell.layer = source.gameObject.layer;
            shell.transform.SetParent(source.transform, false);
            shell.transform.localScale = scale;
            shell.transform.localPosition = center - Vector3.Scale(center, scale);
            shell.AddComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = shell.AddComponent<MeshRenderer>();
            var materials = new Material[mesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = outlineMaterial;
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            outlines.Add(renderer);
        }
    }

    private static float ExpandedScale(float extent)
    {
        float size = Mathf.Abs(extent);
        return size > 0.001f ? 1f + OutlineThickness / size : 1f;
    }

    public abstract void Interact(RobotController robot);
}
