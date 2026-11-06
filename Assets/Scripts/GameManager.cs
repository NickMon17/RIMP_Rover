using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

public enum GameState
{
    Playing,
    Paused,
    Won,
    Lost
}

public enum NoticeKind
{
    Info,
    Good,
    Warning
}

/// <summary>
/// Управляет уровнем: таймер, пауза, рестарт, победа и поражение, интерфейс.
///
/// Если на сцене нет GameManager, он создаётся автоматически при запуске любой сцены
/// с роботом. Чтобы менять настройки в Inspector, добавьте его на сцену
/// (меню Delivery Robot → Подготовить текущий уровень).
/// </summary>
[DefaultExecutionOrder(-100)]
public class GameManager : MonoBehaviour
{
    [Header("Заказ")]
    [SerializeField] private string orderName = "Пицца «Маргарита» и какао";

    [SerializeField, Tooltip("0 — случайный номер при каждом запуске")]
    private int orderNumber = 0;

    [Header("Оценка доставки (звёзды)")]
    [SerializeField, Tooltip("Успеть за это время — вторая звезда, с")]
    private float targetTime = 90f;

    [SerializeField, Tooltip("Привезти с таким зарядом — третья звезда, %")]
    private float targetChargePercent = 40f;

    [Header("Прочее")]
    [SerializeField, Tooltip("Если робот упал ниже этой высоты — уровень проигран")]
    private float fallHeight = -10f;

    [SerializeField, Tooltip("Прятать курсор во время игры (мышь вращает камеру)")]
    private bool lockCursor = true;

    private static bool sceneHookInstalled;

    private GameHUD hud;
    private float elapsedTime;
    private float bestTime = -1f;
    private bool newRecord;
    private int stars;
    private string resultReason;

    public static GameManager Instance { get; private set; }

    public GameState State { get; private set; } = GameState.Playing;
    public RobotController Robot { get; private set; }
    public FinishZone Destination { get; private set; }
    public UpgradePickup Upgrade { get; private set; }

    public string OrderName => orderName;
    public int OrderNumber => orderNumber;
    public float ElapsedTime => elapsedTime;
    public float BestTime => bestTime;
    public float TargetTime => targetTime;
    public float TargetChargePercent => targetChargePercent;
    public bool NewRecord => newRecord;
    public int Stars => stars;
    public string ResultReason => resultReason;

    private string BestTimeKey => "DeliveryRobot.BestTime." + SceneManager.GetActiveScene().name;

    // ---------- Автосоздание ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        sceneHookInstalled = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureExists();

        if (!sceneHookInstalled)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            sceneHookInstalled = true;
        }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureExists();
    }

    private static void EnsureExists()
    {
        if (FindAnyObjectByType<GameManager>() != null)
            return;

        if (FindAnyObjectByType<RobotController>() == null)
            return;

        new GameObject("GameManager (auto)").AddComponent<GameManager>();
    }

    // ---------- Жизненный цикл ----------

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        Time.timeScale = 1f;

        Robot = FindAnyObjectByType<RobotController>();
        Destination = FindAnyObjectByType<FinishZone>();
        Upgrade = FindAnyObjectByType<UpgradePickup>();

        if (orderNumber <= 0)
            orderNumber = Random.Range(1000, 10000);

        bestTime = PlayerPrefs.GetFloat(BestTimeKey, -1f);

        if (Robot != null)
        {
            Robot.ChargeDepleted += OnChargeDepleted;
            Robot.LowCharge += OnLowCharge;
        }
        else
        {
            Debug.LogWarning("GameManager: на сцене нет RobotController.");
        }

        if (Destination == null)
            Debug.LogWarning("GameManager: на сцене нет FinishZone — доставлять некуда.");

        hud = GetComponent<GameHUD>();
        if (hud == null)
            hud = gameObject.AddComponent<GameHUD>();

        hud.Build(this);
    }

    private void Start()
    {
        SetCursorLocked(true);

        string address = Destination != null ? Destination.DestinationName : "точку финиша";
        Notify($"Новый заказ №{orderNumber}: доставьте по адресу {address}");
    }

    private void OnDestroy()
    {
        if (Robot != null)
        {
            Robot.ChargeDepleted -= OnChargeDepleted;
            Robot.LowCharge -= OnLowCharge;
        }

        if (Instance == this)
        {
            Instance = null;
            Time.timeScale = 1f;
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        // Вернувшись в окно игры, снова захватываем курсор (если идёт игра).
        if (hasFocus && State == GameState.Playing)
            SetCursorLocked(true);
    }

    private void Update()
    {
        if (GameInput.RestartPressed)
        {
            Restart();
            return;
        }

        if (GameInput.PausePressed)
        {
            if (State == GameState.Playing)
                SetPaused(true);
            else if (State == GameState.Paused)
                SetPaused(false);
        }

        if (GameInput.HelpPressed && hud != null)
            hud.ToggleHelp();

        if (State != GameState.Playing)
            return;

        elapsedTime += Time.deltaTime;

        if (Robot != null && Robot.transform.position.y < fallHeight)
            Lose("Робот упал с карты");

        // Клик по окну игры снова прячет курсор (например, после Esc в редакторе).
        if (lockCursor && Cursor.lockState != CursorLockMode.Locked && GameInput.ClickPressed)
            SetCursorLocked(true);
    }

    // ---------- Игровые события ----------

    /// <summary>Вызывается из FinishZone, когда робот доехал до адреса.</summary>
    public void CompleteDelivery()
    {
        if (State != GameState.Playing)
            return;

        State = GameState.Won;
        resultReason = "Заказ доставлен";

        if (Robot != null)
            Robot.SetControlsEnabled(false);

        stars = 1;
        if (elapsedTime <= targetTime)
            stars++;
        if (Robot != null && Robot.Charge01 * 100f >= targetChargePercent)
            stars++;

        if (bestTime < 0f || elapsedTime < bestTime)
        {
            newRecord = bestTime >= 0f;
            bestTime = elapsedTime;
            PlayerPrefs.SetFloat(BestTimeKey, bestTime);
            PlayerPrefs.Save();
        }

        SetCursorLocked(false);
        hud.ShowResult();

        Debug.Log($"Заказ доставлен за {GameHUD.FormatTime(elapsedTime)}");
    }

    public void Lose(string reason)
    {
        if (State != GameState.Playing)
            return;

        State = GameState.Lost;
        resultReason = reason;

        if (Robot != null)
            Robot.SetControlsEnabled(false);

        SetCursorLocked(false);
        hud.ShowResult();

        Debug.Log("Уровень проигран: " + reason);
    }

    public void SetPaused(bool paused)
    {
        if (paused && State == GameState.Playing)
        {
            State = GameState.Paused;
            Time.timeScale = 0f;
            SetCursorLocked(false);
            hud.ShowPause();
        }
        else if (!paused && State == GameState.Paused)
        {
            State = GameState.Playing;
            Time.timeScale = 1f;
            SetCursorLocked(true);
            hud.HideOverlay();
        }
    }

    /// <summary>Перезапускает текущий уровень.</summary>
    public void Restart()
    {
        Time.timeScale = 1f;
        Scene scene = SceneManager.GetActiveScene();

#if UNITY_EDITOR
        // В редакторе можно перезапустить и сцену, которой нет в Build Settings.
        EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(scene.buildIndex);
#endif
    }

    private void OnChargeDepleted()
    {
        Lose("Батарея разряжена");
    }

    private void OnLowCharge()
    {
        Notify("Низкий заряд! Включён режим экономии — скорость снижена", NoticeKind.Warning);
    }

    private void SetCursorLocked(bool locked)
    {
        bool doLock = locked && lockCursor;
        Cursor.lockState = doLock ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !doLock;
    }

    /// <summary>Всплывающее сообщение внизу экрана (и в консоль).</summary>
    public static void Notify(string message, NoticeKind kind = NoticeKind.Info)
    {
        Debug.Log(message);

        if (Instance != null && Instance.hud != null)
            Instance.hud.ShowToast(message, kind);
    }
}
