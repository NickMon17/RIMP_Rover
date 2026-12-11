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

    public abstract string InteractionLabel { get; }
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

        Vector3 offset = interactionCollider.ClosestPoint(origin) - origin;
        distance = offset.magnitude;
        if (distance > interactionRange)
            return false;

        // Триггеры ресурсов и дверей не загораживают цель. Стены и завалы загораживают.
        if (distance < 0.01f)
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
