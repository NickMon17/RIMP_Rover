using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Игровой интерфейс. Полностью собирается из кода при старте уровня,
/// поэтому не требует настройки сцены и одинаково работает в любой копии уровня.
///
/// Слева сверху — задание, по центру — таймер, справа — заряд и состояние робота,
/// метка-указатель на адрес доставки, всплывающие сообщения, подсказка по управлению,
/// окна паузы, победы и поражения.
/// </summary>
[DefaultExecutionOrder(100)]
public class GameHUD : MonoBehaviour
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly Color PanelColor = new Color(0.06f, 0.08f, 0.11f, 0.82f);
    private static readonly Color PanelLightColor = new Color(0.20f, 0.24f, 0.30f, 0.95f);
    private static readonly Color AccentColor = new Color(1f, 0.80f, 0.15f);
    private static readonly Color GoodColor = new Color(0.45f, 0.92f, 0.55f);
    private static readonly Color WarnColor = new Color(1f, 0.65f, 0.25f);
    private static readonly Color BadColor = new Color(1f, 0.36f, 0.36f);
    private static readonly Color DimColor = new Color(1f, 1f, 1f, 0.6f);
    private static readonly Color DarkTextColor = new Color(0.08f, 0.08f, 0.10f);

    private const string AccentHex = "#FFCC26";
    private const string GoodHex = "#73EB8C";
    private const string WarnHex = "#FFA640";
    private const string BadHex = "#FF5C5C";
    private const string DimHex = "#FFFFFF99";
    private const string FaintHex = "#FFFFFF66";

    private const float ToastLife = 3f;
    private const int MaxToasts = 4;
    private const float FontSizeScale = 1.12f;

    private class Toast
    {
        public RectTransform Rect;
        public CanvasGroup Group;
        public string Message;
        public float Age;
        public float Y;
    }

    private static TMP_FontAsset hudFont;

    private GameManager game;
    private RobotController robot;
    private Camera cam;
    private Canvas canvas;
    private RectTransform root;

    private int resourcesNeeded;

    private RectTransform objectivePanel;
    private TextMeshProUGUI objectiveText;
    private LevelInteractable interactionTarget;
    private RectTransform interactionPanel;
    private TextMeshProUGUI interactionText;
    private int lastObjectiveKey = -1;

    private TextMeshProUGUI timerText;
    private TextMeshProUGUI timerSubText;
    private int lastTimerTenths = -1;

    private RectTransform statusPanel;
    private TextMeshProUGUI chargeValueText;
    private RectTransform chargeFill;
    private Image chargeFillImage;
    private TextMeshProUGUI statusText;
    private long lastStatusKey = -1;

    private RectTransform marker;
    private RectTransform markerArrow;
    private TextMeshProUGUI markerText;
    private CanvasGroup markerGroup;
    private int lastMarkerMetres = -1;

    private RectTransform toastArea;
    private readonly List<Toast> toasts = new List<Toast>();

    private GameObject helpPanel;

    private GameObject overlay;
    private CanvasGroup overlayGroup;
    private RectTransform overlayCard;
    private TextMeshProUGUI overlayTitle;
    private TextMeshProUGUI overlayBody;
    private GameObject starsRow;
    private Image[] starImages;
    private GameObject continueButton;
    private TextMeshProUGUI restartButtonLabel;
    private float overlayTime;

    // ---------- Построение ----------

    public void Build(GameManager owner)
    {
        game = owner;
        robot = owner.Robot;
        resourcesNeeded = owner.Upgrade != null ? owner.Upgrade.RequiredResources : 0;

        cam = Camera.main;
        if (cam == null)
            cam = FindAnyObjectByType<Camera>();

        EnsureEventSystem();

        RectTransform canvasRect = NewRect("HUD", transform);
        canvas = canvasRect.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasRect.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasRect.gameObject.AddComponent<GraphicRaycaster>();
        root = canvasRect;

        BuildObjective();
        BuildTimer();
        BuildStatus();
        BuildMarker();
        BuildToasts();
        BuildInteractionPrompt();
        BuildHelp();
        BuildOverlay();
    }

    private void BuildObjective()
    {
        objectivePanel = NewImage("Objective", root, PanelSprite, PanelColor).rectTransform;
        Place(objectivePanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -28f), new Vector2(500f, 200f));

        objectiveText = NewText("Text", objectivePanel, 24f, Color.white, TextAlignmentOptions.TopLeft);
        Stretch(objectiveText.rectTransform, 22f, 22f, 18f, 18f);
    }

    private void BuildTimer()
    {
        RectTransform panel = NewImage("Timer", root, PanelSprite, PanelColor).rectTransform;
        Place(panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(320f, 102f));

        timerText = NewText("Time", panel, 46f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        Place(timerText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(300f, 56f));

        timerSubText = NewText("Sub", panel, 18f, DimColor, TextAlignmentOptions.Center);
        Place(timerSubText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(300f, 28f));
    }

    private void BuildStatus()
    {
        statusPanel = NewImage("Status", root, PanelSprite, PanelColor).rectTransform;
        Place(statusPanel, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -28f), new Vector2(380f, 200f));

        TextMeshProUGUI label = NewText("ChargeLabel", statusPanel, 18f, DimColor, TextAlignmentOptions.Left);
        Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -16f), new Vector2(220f, 34f));
        label.text = "ЗАРЯД БАТАРЕИ";

        chargeValueText = NewText("ChargeValue", statusPanel, 32f, Color.white, TextAlignmentOptions.Right, FontStyles.Bold);
        Place(chargeValueText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -10f), new Vector2(160f, 40f));

        RectTransform barBg = NewImage("ChargeBar", statusPanel, BarSprite, new Color(1f, 1f, 1f, 0.12f)).rectTransform;
        barBg.anchorMin = new Vector2(0f, 1f);
        barBg.anchorMax = new Vector2(1f, 1f);
        barBg.pivot = new Vector2(0.5f, 1f);
        barBg.offsetMin = new Vector2(22f, -76f);
        barBg.offsetMax = new Vector2(-22f, -56f);

        chargeFillImage = NewImage("Fill", barBg, BarSprite, GoodColor);
        chargeFill = chargeFillImage.rectTransform;
        chargeFill.anchorMin = Vector2.zero;
        chargeFill.anchorMax = Vector2.one;
        chargeFill.offsetMin = Vector2.zero;
        chargeFill.offsetMax = Vector2.zero;

        statusText = NewText("Status", statusPanel, 22f, Color.white, TextAlignmentOptions.TopLeft);
        statusText.lineSpacing = 8f;
        Stretch(statusText.rectTransform, 22f, 22f, 92f, 18f);
    }

    private void BuildMarker()
    {
        marker = NewRect("DestinationMarker", root);
        Place(marker, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 40f));
        markerGroup = marker.gameObject.AddComponent<CanvasGroup>();
        markerGroup.blocksRaycasts = false;
        markerGroup.interactable = false;

        RectTransform labelBg = NewImage("Label", marker, PanelSprite, PanelColor).rectTransform;
        Place(labelBg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(116f, 38f));

        markerText = NewText("Distance", labelBg, 22f, AccentColor, TextAlignmentOptions.Center, FontStyles.Bold);
        markerText.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(markerText.rectTransform, 4f, 4f, 2f, 2f);

        markerArrow = NewImage("Arrow", marker, ArrowSprite, AccentColor).rectTransform;
        Place(markerArrow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -44f), new Vector2(40f, 40f));
    }

    private void BuildToasts()
    {
        toastArea = NewRect("Toasts", root);
        Place(toastArea, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(1000f, 300f));
    }

    private void BuildInteractionPrompt()
    {
        interactionPanel = NewImage("Interaction", root, PanelSprite, PanelLightColor).rectTransform;
        Place(interactionPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 66f));

        RectTransform key = NewImage("Key", interactionPanel, PanelSprite, AccentColor).rectTransform;
        Place(key, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(50f, 46f));
        TextMeshProUGUI keyText = NewText("F", key, 29f, DarkTextColor, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(keyText.rectTransform, 0f, 0f, 0f, 0f);
        keyText.text = "F";

        interactionText = NewText("Action", interactionPanel, 25f, Color.white, TextAlignmentOptions.Left);
        Stretch(interactionText.rectTransform, 74f, 12f, 4f, 4f);
        interactionPanel.gameObject.SetActive(false);
    }

    /// <summary>Показывает действие для той же цели, с которой сработает клавиша F.</summary>
    public void SetInteractionTarget(LevelInteractable target)
    {
        interactionTarget = target;
        if (target != null)
            interactionText.text = target.InteractionLabel;

        interactionPanel.gameObject.SetActive(target != null);
    }

    private void BuildHelp()
    {
        Image panel = NewImage("Help", root, PanelSprite, PanelColor);
        helpPanel = panel.gameObject;
        RectTransform r = panel.rectTransform;
        Place(r, Vector2.zero, Vector2.zero, new Vector2(28f, 28f), new Vector2(470f, 236f));

        TextMeshProUGUI text = NewText("Text", r, 20f, Color.white, TextAlignmentOptions.TopLeft);
        text.lineSpacing = 6f;
        Stretch(text.rectTransform, 20f, 20f, 16f, 16f);
        text.text =
            $"<color={AccentHex}><b>УПРАВЛЕНИЕ</b></color>\n" +
            "<b>W / S</b>  или  <b>↑ / ↓</b> — вперёд / назад\n" +
            "<b>A / D</b>  или  <b>← / →</b> — поворот\n" +
            "<b>Пробел</b> — тормоз\n" +
            "<b>F</b> — взаимодействовать\n" +
            "<b>Мышь</b> — обзор,  <b>колесо</b> — зум,  <b>C</b> — камера за робота\n" +
            "<b>R</b> — заново   <b>Esc</b> — пауза\n" +
            $"<color={DimHex}><b>H</b> — скрыть подсказку</color>";

        r.sizeDelta = new Vector2(470f, text.GetPreferredValues(text.text, 430f, 0f).y + 32f);
    }

    private void BuildOverlay()
    {
        Image dim = NewImage("Overlay", root, null, new Color(0f, 0f, 0f, 0.6f));
        dim.raycastTarget = true; // блокирует клики по игре под окном
        overlay = dim.gameObject;
        Stretch(dim.rectTransform, 0f, 0f, 0f, 0f);
        overlayGroup = overlay.AddComponent<CanvasGroup>();

        Image card = NewImage("Card", dim.rectTransform, PanelSprite, new Color(0.08f, 0.10f, 0.14f, 0.97f));
        overlayCard = card.rectTransform;
        Place(overlayCard, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 400f));

        VerticalLayoutGroup layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(48, 48, 40, 40);
        layout.spacing = 18f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = card.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        overlayTitle = NewText("Title", overlayCard, 54f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);

        RectTransform stars = NewRect("Stars", overlayCard);
        starsRow = stars.gameObject;
        HorizontalLayoutGroup starsLayout = starsRow.AddComponent<HorizontalLayoutGroup>();
        starsLayout.spacing = 18f;
        starsLayout.childAlignment = TextAnchor.MiddleCenter;
        starsLayout.childControlWidth = false;
        starsLayout.childControlHeight = false;
        starsLayout.childForceExpandWidth = false;
        starsLayout.childForceExpandHeight = false;
        starsRow.AddComponent<LayoutElement>().preferredHeight = 80f;

        starImages = new Image[3];
        for (int i = 0; i < starImages.Length; i++)
        {
            starImages[i] = NewImage("Star" + (i + 1), stars, StarSprite, AccentColor);
            starImages[i].rectTransform.sizeDelta = new Vector2(76f, 76f);
        }

        overlayBody = NewText("Body", overlayCard, 26f, Color.white, TextAlignmentOptions.Center);
        overlayBody.lineSpacing = 10f;

        RectTransform buttons = NewRect("Buttons", overlayCard);
        HorizontalLayoutGroup buttonsLayout = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
        buttonsLayout.spacing = 20f;
        buttonsLayout.childAlignment = TextAnchor.MiddleCenter;
        buttonsLayout.childControlWidth = true;
        buttonsLayout.childControlHeight = true;
        buttonsLayout.childForceExpandWidth = false;
        buttonsLayout.childForceExpandHeight = true;
        LayoutElement buttonsElement = buttons.gameObject.AddComponent<LayoutElement>();
        buttonsElement.preferredHeight = 66f;
        buttonsElement.minHeight = 66f;

        continueButton = NewButton(buttons, "Продолжить  [Esc]", false, () => game.SetPaused(false), out _);
        NewButton(buttons, "Заново  [R]", true, () => game.Restart(), out restartButtonLabel);

        overlay.SetActive(false);
    }

    private GameObject NewButton(Transform parent, string label, bool primary, UnityEngine.Events.UnityAction onClick,
        out TextMeshProUGUI labelText)
    {
        Image bg = NewImage("Button", parent, PanelSprite, primary ? AccentColor : PanelLightColor);
        bg.raycastTarget = true;

        Button button = bg.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.88f, 0.88f, 0.88f);
        colors.pressedColor = new Color(0.72f, 0.72f, 0.72f);
        colors.selectedColor = Color.white;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(onClick);

        LayoutElement element = bg.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = 270f;

        labelText = NewText("Label", bg.rectTransform, 24f, primary ? DarkTextColor : Color.white,
            TextAlignmentOptions.Center, FontStyles.Bold);
        labelText.text = label;
        labelText.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(labelText.rectTransform, 10f, 10f, 4f, 4f);

        return bg.gameObject;
    }

    private static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null)
            return;

        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    // ---------- Обновление ----------

    private void Update()
    {
        if (game == null)
            return;

        float dt = Time.unscaledDeltaTime;

        UpdateObjective();
        UpdateTimer();
        UpdateStatus();
        UpdateMarker(dt);
        UpdateToasts(dt);
        UpdateOverlay(dt);
    }

    private void LateUpdate()
    {
        if (interactionTarget == null || !interactionPanel.gameObject.activeSelf)
            return;

        // Если объект за кадром, подсказка остаётся внизу экрана.
        Rect viewport = root.rect;
        Vector2 position = new Vector2(0f, viewport.yMin + 78f);
        if (cam != null)
        {
            Vector3 screenPoint = cam.WorldToViewportPoint(interactionTarget.InteractionPromptPosition);
            if (screenPoint.z > 0f && screenPoint.x >= 0f && screenPoint.x <= 1f &&
                screenPoint.y >= 0f && screenPoint.y <= 1f)
            {
                float margin = interactionPanel.rect.width * 0.5f + 12f;
                position.x = Mathf.Clamp(Mathf.Lerp(viewport.xMin, viewport.xMax, screenPoint.x),
                    viewport.xMin + margin, viewport.xMax - margin);
                position.y = Mathf.Clamp(Mathf.Lerp(viewport.yMin, viewport.yMax, screenPoint.y) + 35f,
                    viewport.yMin + 78f, viewport.yMax - 148f);
            }
        }

        interactionPanel.anchoredPosition = position;
    }

    private void UpdateObjective()
    {
        int resources = robot != null ? robot.ResourcesCollected : 0;
        bool hasModule = robot != null && robot.CanBreakObstacles;
        bool delivered = game.State == GameState.Won;

        // Пересобираем текст только когда что-то поменялось.
        int key = resources * 4 + (hasModule ? 2 : 0) + (delivered ? 1 : 0);
        if (key == lastObjectiveKey)
            return;
        lastObjectiveKey = key;

        string address = game.DeliveryAddress;

        var sb = new System.Text.StringBuilder(256);
        sb.Append($"<size=18><color={AccentHex}><b>ЗАКАЗ №{game.OrderNumber}</b></color></size>\n");
        sb.Append($"<b>{game.OrderName}</b>\n");
        sb.Append($"<size=20><color={DimHex}>Адрес: {address}</color></size>\n");
        sb.Append("<size=10> </size>\n");

        bool currentMarked = false;

        if (resourcesNeeded > 0)
        {
            bool resourcesDone = hasModule || resources >= resourcesNeeded;
            int shown = hasModule ? resourcesNeeded : Mathf.Min(resources, resourcesNeeded);
            AppendTask(sb, $"Соберите ресурсы для модуля: {shown}/{resourcesNeeded}", resourcesDone, ref currentMarked);
            AppendTask(sb, "Установите модуль разрушения", hasModule, ref currentMarked);
        }

        AppendTask(sb, "Доставьте заказ по адресу", delivered, ref currentMarked);

        string text = sb.ToString().TrimEnd('\n');
        objectiveText.text = text;
        float height = objectiveText.GetPreferredValues(text, objectivePanel.sizeDelta.x - 44f, 0f).y;
        objectivePanel.sizeDelta = new Vector2(objectivePanel.sizeDelta.x, height + 36f);
    }

    private static void AppendTask(System.Text.StringBuilder sb, string text, bool done, ref bool currentMarked)
    {
        if (done)
        {
            sb.Append($"<color={GoodHex}>●</color> <color={FaintHex}><s>{text}</s></color>\n");
        }
        else if (!currentMarked)
        {
            currentMarked = true;
            sb.Append($"<color={AccentHex}>►</color> <b>{text}</b>\n");
        }
        else
        {
            sb.Append($"<color={FaintHex}>○ {text}</color>\n");
        }
    }

    private void UpdateTimer()
    {
        int tenths = Mathf.FloorToInt(game.ElapsedTime * 10f);
        if (tenths == lastTimerTenths)
            return;

        lastTimerTenths = tenths;
        timerText.text = "<mspace=0.6em>" + FormatTime(game.ElapsedTime) + "</mspace>";

        string target = "цель " + FormatTime(game.TargetTime, false);
        timerSubText.text = game.BestTime >= 0f
            ? "рекорд " + FormatTime(game.BestTime) + "  ·  " + target
            : target;

        timerText.color = game.ElapsedTime > game.TargetTime && game.State == GameState.Playing
            ? WarnColor
            : Color.white;
    }

    private void UpdateStatus()
    {
        if (robot == null)
            return;

        float charge01 = robot.Charge01;
        float percent = charge01 * 100f;

        Color levelColor = percent > 50f ? GoodColor : percent > 20f ? WarnColor : BadColor;
        chargeFillImage.color = levelColor;
        chargeFill.anchorMax = new Vector2(Mathf.Clamp01(charge01), 1f);

        chargeValueText.text = Mathf.CeilToInt(percent).ToString(Inv) + "%";
        if (robot.IsLowCharge && game.State == GameState.Playing)
        {
            float blink = Mathf.PingPong(Time.unscaledTime * 2.5f, 1f);
            chargeValueText.color = Color.Lerp(BadColor, Color.white, blink);
        }
        else
        {
            chargeValueText.color = levelColor;
        }

        int kmh = Mathf.RoundToInt(robot.Speed * 3.6f);
        int metres = Mathf.RoundToInt(robot.DistanceTravelled);

        long key = ((long)kmh << 40) ^ ((long)metres << 12) ^ ((long)robot.ResourcesCollected << 2) ^
                   (robot.CanBreakObstacles ? 2L : 0L) ^ (robot.IsLowCharge ? 1L : 0L);
        if (key == lastStatusKey)
            return;
        lastStatusKey = key;

        string module = robot.CanBreakObstacles
            ? $"<color={GoodHex}>установлен</color>"
            : $"<color={FaintHex}>нет</color>";
        string eco = robot.IsLowCharge ? $"  <color={BadHex}>эко-режим</color>" : string.Empty;

        string status =
            $"<color={AccentHex}>●</color> Ресурсы: <b>{robot.ResourcesCollected}</b>\n" +
            $"<color={AccentHex}>●</color> Модуль разрушения: {module}\n" +
            $"<color={DimHex}>{kmh} км/ч  ·  пройдено {metres} м</color>{eco}";

        statusText.text = status;
        float height = statusText.GetPreferredValues(status, statusPanel.sizeDelta.x - 44f, 0f).y;
        statusPanel.sizeDelta = new Vector2(statusPanel.sizeDelta.x, 92f + height + 18f);
    }

    private void UpdateMarker(float dt)
    {
        // Вблизи двери адресную метку заменяет подсказка доставки.
        bool nearDeliveryDoor = interactionTarget != null && interactionTarget == game.DeliveryDoor;
        bool visible = game.State == GameState.Playing && game.HasDestination && cam != null && robot != null &&
                       !nearDeliveryDoor;
        markerGroup.alpha = Mathf.MoveTowards(markerGroup.alpha, visible ? 1f : 0f, dt * 4f);
        if (!visible)
            return;

        Vector3 world = game.DeliveryMarkerPosition;
        Vector3 sp = cam.WorldToScreenPoint(world);

        Vector2 center = new Vector2(Screen.width, Screen.height) * 0.5f;
        Vector2 p = new Vector2(sp.x, sp.y);
        bool behind = sp.z < 0f;
        if (behind)
            p = center - (p - center); // точка за камерой — отражаем

        float scale = canvas.scaleFactor;
        float margin = 80f * scale;
        Rect safe = new Rect(margin, margin, Screen.width - 2f * margin, Screen.height - 2f * margin);

        Vector2 dir;
        if (!behind && safe.Contains(p))
        {
            // Цель на экране: метка висит над ней, стрелка смотрит вниз на точку.
            dir = Vector2.down;
            p += Vector2.up * (70f * scale);
        }
        else
        {
            // Цель за краем экрана: прижимаем метку к краю, стрелка показывает направление.
            Vector2 d = p - center;
            if (d.sqrMagnitude < 1f)
                d = Vector2.down;

            dir = d.normalized;
            float tx = safe.width * 0.5f / Mathf.Max(Mathf.Abs(dir.x), 0.0001f);
            float ty = safe.height * 0.5f / Mathf.Max(Mathf.Abs(dir.y), 0.0001f);
            p = center + dir * Mathf.Min(tx, ty);
        }

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, p, null, out Vector2 local))
            marker.anchoredPosition = local;

        // По эллипсу: сбоку стрелка дальше от подписи, чтобы не налезать на неё.
        markerArrow.anchoredPosition = new Vector2(dir.x * 82f, dir.y * 44f);
        markerArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);

        Vector3 delta = world - robot.transform.position;
        delta.y = 0f;
        int metres = Mathf.RoundToInt(delta.magnitude);
        if (metres != lastMarkerMetres)
        {
            lastMarkerMetres = metres;
            markerText.text = metres.ToString(Inv) + " м";
        }
    }

    // ---------- Всплывающие сообщения ----------

    public void ShowToast(string message, NoticeKind kind)
    {
        if (toastArea == null || string.IsNullOrEmpty(message))
            return;

        // То же сообщение уже на экране — просто продлеваем его.
        foreach (Toast t in toasts)
        {
            if (t.Message == message)
            {
                t.Age = Mathf.Min(t.Age, 0.25f);
                return;
            }
        }

        while (toasts.Count >= MaxToasts)
        {
            Destroy(toasts[0].Rect.gameObject);
            toasts.RemoveAt(0);
        }

        string color = kind == NoticeKind.Good ? GoodHex : kind == NoticeKind.Warning ? WarnHex : AccentHex;
        string text = $"<color={color}>●</color>  {message}";

        Image bg = NewImage("Toast", toastArea, PanelSprite, PanelColor);
        RectTransform rect = bg.rectTransform;

        TextMeshProUGUI label = NewText("Text", rect, 24f, Color.white, TextAlignmentOptions.Center);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.text = text;
        Stretch(label.rectTransform, 22f, 22f, 6f, 6f);

        float width = Mathf.Min(label.GetPreferredValues(text).x + 48f, 1000f);
        Place(rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -20f), new Vector2(width, 54f));

        CanvasGroup group = bg.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        toasts.Add(new Toast { Rect = rect, Group = group, Message = message, Age = 0f, Y = -20f });
    }

    private void UpdateToasts(float dt)
    {
        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            Toast t = toasts[i];
            t.Age += dt;

            if (t.Age >= ToastLife)
            {
                Destroy(t.Rect.gameObject);
                toasts.RemoveAt(i);
                continue;
            }

            float fadeIn = Mathf.Clamp01(t.Age / 0.2f);
            float fadeOut = Mathf.Clamp01((ToastLife - t.Age) / 0.4f);
            t.Group.alpha = Mathf.Min(fadeIn, fadeOut);
        }

        // Новые сообщения снизу, старые поднимаются вверх.
        for (int i = 0; i < toasts.Count; i++)
        {
            Toast t = toasts[i];
            float targetY = (toasts.Count - 1 - i) * 62f;
            t.Y = Mathf.Lerp(t.Y, targetY, 1f - Mathf.Exp(-14f * dt));
            t.Rect.anchoredPosition = new Vector2(0f, t.Y);
        }
    }

    // ---------- Окна паузы / результата ----------

    public void ToggleHelp()
    {
        if (helpPanel != null)
            helpPanel.SetActive(!helpPanel.activeSelf);
    }

    public void ShowPause()
    {
        overlayTitle.text = "Пауза";
        overlayTitle.color = Color.white;
        starsRow.SetActive(false);
        continueButton.SetActive(true);
        restartButtonLabel.text = "Заново  [R]";

        string charge = robot != null ? Mathf.CeilToInt(robot.Charge01 * 100f).ToString(Inv) + "%" : "—";
        overlayBody.text =
            $"Заказ №{game.OrderNumber}  ·  в пути {FormatTime(game.ElapsedTime)}\n" +
            $"Заряд: {charge}\n" +
            $"<size=20><color={DimHex}>Esc — продолжить  ·  R — начать заново</color></size>";

        OpenOverlay();
    }

    public void ShowResult()
    {
        bool won = game.State == GameState.Won;
        continueButton.SetActive(false);

        string charge = robot != null ? Mathf.CeilToInt(robot.Charge01 * 100f).ToString(Inv) + "%" : "—";
        int resources = robot != null ? robot.TotalResourcesCollected : 0;
        int obstacles = robot != null ? robot.ObstaclesBroken : 0;
        int metres = robot != null ? Mathf.RoundToInt(robot.DistanceTravelled) : 0;

        string stats =
            $"Заряд: <b>{charge}</b>   ·   пройдено <b>{metres} м</b>\n" +
            $"Ресурсов собрано: <b>{resources}</b>   ·   завалов разрушено: <b>{obstacles}</b>";

        if (won)
        {
            overlayTitle.text = "Заказ доставлен!";
            overlayTitle.color = GoodColor;
            starsRow.SetActive(true);

            for (int i = 0; i < starImages.Length; i++)
                starImages[i].color = i < game.Stars ? AccentColor : new Color(1f, 1f, 1f, 0.15f);

            string record = game.NewRecord
                ? $"<color={AccentHex}><b>Новый рекорд!</b></color>"
                : "рекорд " + FormatTime(game.BestTime);

            overlayBody.text =
                $"Время: <b>{FormatTime(game.ElapsedTime)}</b>   ·   {record}\n" +
                stats + "\n" +
                $"<size=20><color={DimHex}>Звёзды: доставка  ·  быстрее {FormatTime(game.TargetTime, false)}  ·  " +
                $"заряд от {game.TargetChargePercent:0}%</color></size>";

            restartButtonLabel.text = "Ещё раз  [R]";
        }
        else
        {
            overlayTitle.text = "Доставка сорвана";
            overlayTitle.color = BadColor;
            starsRow.SetActive(false);

            overlayBody.text =
                $"<color={WarnHex}><b>{game.ResultReason}</b></color>\n" +
                $"Время в пути: {FormatTime(game.ElapsedTime)}\n" +
                stats;

            restartButtonLabel.text = "Попробовать снова  [R]";
        }

        OpenOverlay();
    }

    public void HideOverlay()
    {
        overlay.SetActive(false);
    }

    private void OpenOverlay()
    {
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        overlayTime = 0f;
        overlayGroup.alpha = 0f;
        LayoutRebuilder.ForceRebuildLayoutImmediate(overlayCard);
    }

    private void UpdateOverlay(float dt)
    {
        if (overlay == null || !overlay.activeSelf)
            return;

        overlayTime += dt;
        float k = Mathf.Clamp01(overlayTime / 0.25f);
        float ease = 1f - (1f - k) * (1f - k);
        overlayGroup.alpha = k;
        overlayCard.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, ease);
    }

    // ---------- Форматирование ----------

    /// <summary>Время в виде 01:23.4 — одинаково при любой региональной настройке системы.</summary>
    public static string FormatTime(float seconds, bool withTenths = true)
    {
        if (seconds < 0f)
            return withTenths ? "--:--.-" : "--:--";

        seconds = Mathf.Floor(seconds * 10f) / 10f;
        int minutes = (int)(seconds / 60f);
        float rest = seconds - minutes * 60f;

        return withTenths
            ? string.Format(Inv, "{0:00}:{1:00.0}", minutes, rest)
            : string.Format(Inv, "{0:00}:{1:00}", minutes, Mathf.FloorToInt(rest));
    }

    // ---------- Конструктор элементов ----------

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        RectTransform r = NewRect(name, parent);
        Image img = r.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.type = sprite != null && sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, float size, Color color,
        TextAlignmentOptions alignment, FontStyles style = FontStyles.Normal)
    {
        RectTransform r = NewRect(name, parent);
        TextMeshProUGUI t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (hudFont == null)
            hudFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/GameHUD_SDF");

        // Отдельный SDF-атлас 2048×2048 содержит кириллицу и символы HUD,
        // поэтому русский текст не переключается на резервный атлас 512×512.
        if (hudFont != null)
            t.font = hudFont;

        // Небольшой запас размера помогает мелким подписям в оконном режиме.
        t.fontSize = size * FontSizeScale;
        t.color = color;
        t.alignment = alignment;
        t.fontStyle = style;
        t.richText = true;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    private static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        r.anchorMin = anchor;
        r.anchorMax = anchor;
        r.pivot = pivot;
        r.anchoredPosition = position;
        r.sizeDelta = size;
    }

    private static void Stretch(RectTransform r, float left, float right, float top, float bottom)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.offsetMin = new Vector2(left, bottom);
        r.offsetMax = new Vector2(-right, -top);
    }

    // ---------- Процедурные спрайты (без внешних картинок) ----------

    private static Sprite panelSprite;
    private static Sprite barSprite;
    private static Sprite arrowSprite;
    private static Sprite starSprite;

    private static Sprite PanelSprite => panelSprite != null ? panelSprite : (panelSprite = MakeRounded(64, 18));
    private static Sprite BarSprite => barSprite != null ? barSprite : (barSprite = MakeRounded(32, 8));

    private static Sprite ArrowSprite => arrowSprite != null
        ? arrowSprite
        : (arrowSprite = MakePolygon(new[]
        {
            new Vector2(0.5f, 0.96f),
            new Vector2(0.92f, 0.12f),
            new Vector2(0.5f, 0.34f),
            new Vector2(0.08f, 0.12f)
        }));

    private static Sprite StarSprite
    {
        get
        {
            if (starSprite != null)
                return starSprite;

            var points = new Vector2[10];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = (90f + i * 36f) * Mathf.Deg2Rad;
                float radius = i % 2 == 0 ? 0.48f : 0.2f;
                points[i] = new Vector2(0.5f + Mathf.Cos(angle) * radius, 0.5f + Mathf.Sin(angle) * radius);
            }

            starSprite = MakePolygon(points);
            return starSprite;
        }
    }

    private static Texture2D NewTexture(int size, string name)
    {
        return new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
    }

    private static Sprite MakeRounded(int size, int radius)
    {
        Texture2D tex = NewTexture(size, "HUD Rounded " + radius);
        var pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f;
                float py = y + 0.5f;
                float cx = Mathf.Clamp(px, radius, size - radius);
                float cy = Mathf.Clamp(py, radius, size - radius);
                float d = Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy));
                float a = Mathf.Clamp01(radius - d + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }

    private static Sprite MakePolygon(Vector2[] polygon, int size = 64)
    {
        Texture2D tex = NewTexture(size, "HUD Shape");
        var pixels = new Color32[size * size];
        const int samples = 4;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int inside = 0;
                for (int sy = 0; sy < samples; sy++)
                {
                    for (int sx = 0; sx < samples; sx++)
                    {
                        var p = new Vector2((x + (sx + 0.5f) / samples) / size, (y + (sy + 0.5f) / samples) / size);
                        if (Inside(p, polygon))
                            inside++;
                    }
                }

                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * inside / (samples * samples)));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }

    private static bool Inside(Vector2 p, Vector2[] poly)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
            {
                inside = !inside;
            }
        }

        return inside;
    }
}
