using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Меню «Delivery Robot» в редакторе Unity.
/// Все изменения сцены можно отменить через Ctrl+Z / Cmd+Z.
/// </summary>
public static class DeliveryRobotMenu
{
    private const string MenuRoot = "Delivery Robot/";
    private const string StationMaterialPath = "Assets/Materials/ChargingStation.mat";

    [MenuItem(MenuRoot + "Подготовить текущий уровень", false, 0)]
    private static void PrepareLevel()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Delivery Robot", "Сначала выйдите из режима Play.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("Delivery Robot", "Сначала сохраните сцену в файл.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Delivery Robot: подготовка уровня");

        var report = new StringBuilder();

        AddToBuildSettings(scene.path, report);
        EnsureGameManager(report);

        int duplicates =
            RemoveDuplicates<UpgradePickup>() +
            RemoveDuplicates<ResourcePickup>() +
            RemoveDuplicates<BreakableObstacle>() +
            RemoveDuplicates<FinishZone>() +
            RemoveDuplicates<CameraFollow>() +
            RemoveDuplicates<RobotController>();

        report.AppendLine(duplicates > 0
            ? $"• Удалены повторяющиеся компоненты: {duplicates} (например, два UpgradePickup на одном объекте)."
            : "• Повторяющихся компонентов нет.");

        RobotController robot = Object.FindAnyObjectByType<RobotController>();
        AlignRobot(robot, report);
        SetupCamera(robot, report);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log("[Delivery Robot] Подготовка уровня:\n" + report);

        if (EditorUtility.DisplayDialog("Delivery Robot — уровень подготовлен",
                report + "\nСохранить сцену?", "Сохранить", "Позже"))
        {
            EditorSceneManager.SaveScene(scene);
        }
    }

    private static void AddToBuildSettings(string path, StringBuilder report)
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        int index = scenes.FindIndex(s => s.path == path);

        if (index == 0 && scenes[0].enabled)
        {
            report.AppendLine("• Уровень уже стоит первым в Build Settings.");
            return;
        }

        if (index >= 0)
            scenes.RemoveAt(index);

        scenes.Insert(0, new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        report.AppendLine("• Уровень добавлен первым в Build Settings — собранная игра стартует с него.");
    }

    private static void EnsureGameManager(StringBuilder report)
    {
        if (Object.FindAnyObjectByType<GameManager>() != null)
        {
            report.AppendLine("• GameManager уже есть на сцене.");
            return;
        }

        var go = new GameObject("GameManager");
        go.AddComponent<GameManager>();
        Undo.RegisterCreatedObjectUndo(go, "GameManager");
        report.AppendLine("• Добавлен объект GameManager — настройки заказа и звёзд теперь видны в Inspector.");
    }

    private static int RemoveDuplicates<T>() where T : Component
    {
        int removed = 0;
        var objects = Object.FindObjectsByType<T>()
            .Select(c => c.gameObject)
            .Distinct()
            .ToList();

        foreach (GameObject go in objects)
        {
            T[] components = go.GetComponents<T>();
            for (int i = 1; i < components.Length; i++)
            {
                Undo.DestroyObjectImmediate(components[i]);
                removed++;
            }
        }

        return removed;
    }

    /// <summary>Если робот смотрит в стену, разворачивает его в сторону самой длинной свободной дороги.</summary>
    private static void AlignRobot(RobotController robot, StringBuilder report)
    {
        if (robot == null)
        {
            report.AppendLine("• Робот (RobotController) на сцене не найден.");
            return;
        }

        Physics.SyncTransforms();
        Transform t = robot.transform;
        Vector3 origin = t.position + Vector3.up * 0.6f;

        float FreeDistance(Vector3 dir)
        {
            float best = 60f;
            foreach (RaycastHit hit in Physics.SphereCastAll(origin, 0.25f, dir, 60f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance <= 0f || hit.collider.transform.IsChildOf(t))
                    continue;

                best = Mathf.Min(best, hit.distance);
            }

            return best;
        }

        Vector3 forward = t.forward;
        forward.y = 0f;
        float current = FreeDistance(forward.normalized);

        if (current >= 8f)
        {
            report.AppendLine($"• Робот смотрит на свободную дорогу ({current:0} м) — поворачивать не нужно.");
            return;
        }

        float bestYaw = t.eulerAngles.y;
        float bestFree = current;
        for (int i = 0; i < 8; i++)
        {
            float yaw = i * 45f;
            float free = FreeDistance(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            if (free > bestFree + 0.5f)
            {
                bestFree = free;
                bestYaw = yaw;
            }
        }

        if (bestFree <= current + 0.5f)
        {
            report.AppendLine($"• Робот стоит в тесном месте ({current:0.0} м свободно) — лучшего направления не нашлось.");
            return;
        }

        Undo.RecordObject(t, "Поворот робота");
        Vector3 euler = t.eulerAngles;
        t.rotation = Quaternion.Euler(euler.x, bestYaw, euler.z);
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);

        report.AppendLine($"• Робот смотрел в стену ({current:0.0} м до препятствия) — развёрнут на {bestYaw:0}°, " +
                          $"впереди {bestFree:0} м свободной дороги.");
    }

    private static void SetupCamera(RobotController robot, StringBuilder report)
    {
        CameraFollow follow = Object.FindAnyObjectByType<CameraFollow>();

        if (follow == null)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                report.AppendLine("• Не найдена главная камера (тег MainCamera).");
                return;
            }

            follow = Undo.AddComponent<CameraFollow>(cam.gameObject);
            report.AppendLine("• На главную камеру добавлен CameraFollow.");
        }

        var so = new SerializedObject(follow);
        SerializedProperty target = so.FindProperty("target");
        if (target != null && target.objectReferenceValue == null && robot != null)
        {
            target.objectReferenceValue = robot.transform;
            so.ApplyModifiedProperties();
            report.AppendLine("• Камере назначена цель — робот.");
        }
        else
        {
            report.AppendLine("• Камера уже следит за роботом (ракурс без стен выбирается при старте).");
        }
    }

    [MenuItem(MenuRoot + "Добавить зарядную станцию", false, 20)]
    private static void AddChargingStation()
    {
        Vector3 position = Vector3.zero;
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
            position = view.pivot;

        Physics.SyncTransforms();
        if (Physics.Raycast(position + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 200f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            position = hit.point;
        }

        var root = new GameObject("ChargingStation");
        root.transform.position = position;

        BoxCollider trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(2.6f, 2f, 2.6f);
        trigger.center = new Vector3(0f, 1f, 0f);

        ChargingStation station = root.AddComponent<ChargingStation>();
        Material glow = GetOrCreateStationMaterial();

        GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pad.name = "Pad";
        pad.transform.SetParent(root.transform, false);
        pad.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        pad.transform.localScale = new Vector3(2.4f, 0.02f, 2.4f);
        Object.DestroyImmediate(pad.GetComponent<Collider>());
        pad.GetComponent<Renderer>().sharedMaterial = glow;

        GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pole.name = "Pole";
        pole.transform.SetParent(root.transform, false);
        pole.transform.localPosition = new Vector3(1.4f, 0.8f, 0f);
        pole.transform.localScale = new Vector3(0.2f, 1.6f, 0.4f);

        GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        lamp.name = "Lamp";
        lamp.transform.SetParent(root.transform, false);
        lamp.transform.localPosition = new Vector3(1.4f, 1.75f, 0f);
        lamp.transform.localScale = Vector3.one * 0.35f;
        Object.DestroyImmediate(lamp.GetComponent<Collider>());
        lamp.GetComponent<Renderer>().sharedMaterial = glow;

        var so = new SerializedObject(station);
        so.FindProperty("indicator").objectReferenceValue = pad.GetComponent<Renderer>();
        so.ApplyModifiedPropertiesWithoutUndo();

        Undo.RegisterCreatedObjectUndo(root, "Зарядная станция");
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);

        Debug.Log("[Delivery Robot] Зарядная станция создана в центре окна Scene. Перетащите её на нужное место.");
    }

    private static Material GetOrCreateStationMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(StationMaterialPath);
        if (material != null)
            return material;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");

        var green = new Color(0.2f, 0.85f, 0.4f);
        material = new Material(shader) { name = "ChargingStation" };
        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", green);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", green);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", green * 1.5f);
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");

        AssetDatabase.CreateAsset(material, StationMaterialPath);
        AssetDatabase.SaveAssets();
        return material;
    }
}
