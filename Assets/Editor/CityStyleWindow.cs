using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Окно «Город»: меняет высоту (этажность) и цвет зданий-кубов, не трогая планировку улиц.
/// Меню: Delivery Robot → Город: высота и цвет зданий…
/// </summary>
public class CityStyleWindow : EditorWindow
{
    private const string MaterialFolder = "Assets/Materials/City";

    private static readonly Color[] Palette =
    {
        new Color(0.91f, 0.86f, 0.76f), // песочный
        new Color(0.80f, 0.82f, 0.84f), // светло-серый
        new Color(0.78f, 0.52f, 0.42f), // терракота
        new Color(0.62f, 0.72f, 0.80f), // серо-голубой
        new Color(0.93f, 0.80f, 0.55f), // охра
        new Color(0.68f, 0.78f, 0.66f), // шалфей
        new Color(0.85f, 0.70f, 0.72f)  // пыльная роза
    };

    [SerializeField] private float minFloors = 3f;
    [SerializeField] private float maxFloors = 9f;
    [SerializeField] private float floorHeight = 3f;
    [SerializeField] private float minFootprint = 1.5f;
    [SerializeField] private float minHeight = 4f;
    [SerializeField] private bool recolor = true;
    [SerializeField] private int seed = 42;

    [MenuItem("Delivery Robot/Город: высота и цвет зданий…", false, 40)]
    private static void Open()
    {
        CityStyleWindow window = GetWindow<CityStyleWindow>();
        window.titleContent = new GUIContent("Город");
        window.minSize = new Vector2(360f, 320f);
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Меняет только высоту и цвет зданий — улицы и проезды остаются как были.\n" +
            "Отменить: Ctrl+Z (Windows) / Cmd+Z (macOS).",
            MessageType.Info);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Этажность",
            $"{Mathf.RoundToInt(minFloors)}–{Mathf.RoundToInt(maxFloors)} этажей " +
            $"({Mathf.RoundToInt(minFloors) * floorHeight:0}–{Mathf.RoundToInt(maxFloors) * floorHeight:0} м)");
        EditorGUILayout.MinMaxSlider(ref minFloors, ref maxFloors, 2f, 25f);
        floorHeight = EditorGUILayout.Slider("Высота этажа, м", floorHeight, 2.5f, 4.5f);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Что считать зданием", EditorStyles.boldLabel);
        minFootprint = EditorGUILayout.Slider(
            new GUIContent("Мин. толщина, м", "Объекты тоньше — заборы и стены, их не трогаем"),
            minFootprint, 0.5f, 6f);
        minHeight = EditorGUILayout.Slider(
            new GUIContent("Мин. текущая высота, м", "Объекты ниже — бордюры и барьеры"),
            minHeight, 1f, 10f);

        EditorGUILayout.Space();
        recolor = EditorGUILayout.Toggle("Покрасить в разные цвета", recolor);

        using (new EditorGUILayout.HorizontalScope())
        {
            seed = EditorGUILayout.IntField("Вариант (зерно)", seed);
            if (GUILayout.Button("Случайно", GUILayout.Width(90f)))
                seed = Random.Range(1, 100000);
        }

        List<Renderer> buildings = FindBuildings();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"Найдено зданий: {buildings.Count}", EditorStyles.boldLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Выделить", GUILayout.Height(28f)))
                Selection.objects = buildings.Select(r => (Object)r.gameObject).ToArray();

            using (new EditorGUI.DisabledScope(buildings.Count == 0 || EditorApplication.isPlaying))
            {
                if (GUILayout.Button("Применить", GUILayout.Height(28f)))
                    Apply(buildings);
            }
        }
    }

    private List<Renderer> FindBuildings()
    {
        var result = new List<Renderer>();

        foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>())
        {
            if (mf.sharedMesh == null || mf.sharedMesh.name != "Cube")
                continue;

            if (mf.GetComponent<BoxCollider>() == null)
                continue;

            // Игровые объекты не трогаем.
            if (mf.GetComponentInParent<RobotController>() != null ||
                mf.GetComponentInParent<ChargingStation>() != null ||
                mf.GetComponent<BreakableObstacle>() != null ||
                mf.GetComponent<FinishZone>() != null)
                continue;

            Renderer r = mf.GetComponent<Renderer>();
            if (r == null)
                continue;

            Bounds b = r.bounds;
            if (Mathf.Min(b.size.x, b.size.z) < minFootprint || b.size.y < minHeight)
                continue;

            result.Add(r);
        }

        // Стабильный порядок — один и тот же «вариант» всегда даёт один и тот же город.
        result.Sort((a, b) =>
        {
            int byName = string.CompareOrdinal(a.name, b.name);
            return byName != 0 ? byName : a.transform.position.x.CompareTo(b.transform.position.x);
        });

        return result;
    }

    private void Apply(List<Renderer> buildings)
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Город: высота и цвет зданий");

        var rng = new System.Random(seed);
        int minF = Mathf.RoundToInt(minFloors);
        int maxF = Mathf.Max(minF, Mathf.RoundToInt(maxFloors));
        Material[] palette = recolor ? GetPaletteMaterials(buildings[0].sharedMaterial) : null;

        foreach (Renderer r in buildings)
        {
            Transform t = r.transform;
            Bounds b = r.bounds;
            float baseY = b.min.y;

            int floors = rng.Next(minF, maxF + 1);
            float height = floors * floorHeight;

            MeshFilter mf = r.GetComponent<MeshFilter>();
            float meshHeight = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.size.y : 1f;
            float parentScaleY = t.parent != null ? t.parent.lossyScale.y : 1f;

            Undo.RecordObject(t, "Высота здания");
            Vector3 scale = t.localScale;
            scale.y = height / Mathf.Max(parentScaleY * meshHeight, 0.0001f);
            t.localScale = scale;

            // Основание остаётся на месте, здание растёт вверх.
            Vector3 position = t.position;
            position.y = baseY + height * 0.5f;
            t.position = position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);

            if (palette != null)
            {
                Undo.RecordObject(r, "Цвет здания");
                r.sharedMaterial = palette[rng.Next(palette.Length)];
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"[Delivery Robot] Город обновлён: {buildings.Count} зданий, {minF}–{maxF} этажей. Не забудьте сохранить сцену.");
    }

    private static Material[] GetPaletteMaterials(Material template)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Materials", "City");

        var materials = new Material[Palette.Length];

        for (int i = 0; i < Palette.Length; i++)
        {
            string path = $"{MaterialFolder}/Building_{i + 1}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);

            if (material == null)
            {
                material = template != null
                    ? new Material(template)
                    : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", Palette[i]);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", Palette[i]);

            EditorUtility.SetDirty(material);
            materials[i] = material;
        }

        AssetDatabase.SaveAssets();
        return materials;
    }
}
