using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Единая точка ввода игры на новом Input System.
///
/// Действия создаются прямо в коде, поэтому не зависят от ассетов и настроек сцены.
/// Привязки вида "&lt;Keyboard&gt;/w" означают ФИЗИЧЕСКУЮ клавишу, так что управление
/// одинаково работает при русской и английской раскладке, на Windows и на macOS.
/// При потере фокуса окна Input System сам «отпускает» клавиши — робот не уедет сам.
/// </summary>
public static class GameInput
{
    private static InputActionMap map;

    private static InputAction move;
    private static InputAction lookMouse;
    private static InputAction lookStick;
    private static InputAction zoomScroll;
    private static InputAction zoomAxis;
    private static InputAction brake;
    private static InputAction restart;
    private static InputAction pause;
    private static InputAction help;
    private static InputAction recenter;
    private static InputAction orbit;
    private static InputAction click;
    private static InputAction interact;

    /// <summary>Газ/тормоз (y) и поворот (x), каждая ось от -1 до 1.</summary>
    public static Vector2 Move { get { Ensure(); return move.ReadValue<Vector2>(); } }

    /// <summary>Смещение мыши за кадр в пикселях.</summary>
    public static Vector2 LookMouse { get { Ensure(); return lookMouse.ReadValue<Vector2>(); } }

    /// <summary>Правый стик геймпада, -1..1.</summary>
    public static Vector2 LookStick { get { Ensure(); return lookStick.ReadValue<Vector2>(); } }

    /// <summary>
    /// Прокрутка колеса за кадр, приведённая к -1..1.
    /// На Windows один щелчок колеса даёт 120, на macOS (трекпад) — дробные значения,
    /// поэтому значение ограничивается, чтобы зум вёл себя одинаково.
    /// </summary>
    public static float ZoomScroll
    {
        get
        {
            Ensure();
            return Mathf.Clamp(zoomScroll.ReadValue<float>(), -1f, 1f);
        }
    }

    /// <summary>Плавный зум клавишами +/- или крестовиной геймпада, -1..1.</summary>
    public static float ZoomAxis { get { Ensure(); return zoomAxis.ReadValue<float>(); } }

    public static bool BrakeHeld { get { Ensure(); return brake.IsPressed(); } }
    public static bool OrbitHeld { get { Ensure(); return orbit.IsPressed(); } }

    public static bool RestartPressed { get { Ensure(); return restart.WasPressedThisFrame(); } }
    public static bool PausePressed { get { Ensure(); return pause.WasPressedThisFrame(); } }
    public static bool HelpPressed { get { Ensure(); return help.WasPressedThisFrame(); } }
    public static bool RecenterPressed { get { Ensure(); return recenter.WasPressedThisFrame(); } }
    public static bool ClickPressed { get { Ensure(); return click.WasPressedThisFrame(); } }
    public static bool InteractPressed { get { Ensure(); return interact.WasPressedThisFrame(); } }

    // Сброс статики нужен, если в проекте отключена перезагрузка домена (Enter Play Mode Options).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        if (map != null)
        {
            map.Disable();
            map.Dispose();
        }

        map = null;
    }

    private static void Ensure()
    {
        if (map != null)
            return;

        map = new InputActionMap("Gameplay");

        // Движение: WASD, стрелки, левый стик. Режим Digital (mode=1) не урезает диагональ,
        // поэтому газ и поворот можно жать одновременно на полную.
        move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
        move.AddCompositeBinding("2DVector(mode=1)")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");
        move.AddCompositeBinding("2DVector(mode=1)")
            .With("Up", "<Keyboard>/upArrow")
            .With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow")
            .With("Right", "<Keyboard>/rightArrow");
        move.AddBinding("<Gamepad>/leftStick");

        lookMouse = map.AddAction("LookMouse", InputActionType.PassThrough, "<Mouse>/delta", expectedControlLayout: "Vector2");
        lookStick = map.AddAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick", expectedControlLayout: "Vector2");

        zoomScroll = map.AddAction("ZoomScroll", InputActionType.PassThrough, "<Mouse>/scroll/y", expectedControlLayout: "Axis");

        zoomAxis = map.AddAction("ZoomAxis", InputActionType.Value, expectedControlLayout: "Axis");
        zoomAxis.AddCompositeBinding("1DAxis")
            .With("Positive", "<Keyboard>/equals")
            .With("Negative", "<Keyboard>/minus");
        zoomAxis.AddCompositeBinding("1DAxis")
            .With("Positive", "<Keyboard>/numpadPlus")
            .With("Negative", "<Keyboard>/numpadMinus");
        zoomAxis.AddCompositeBinding("1DAxis")
            .With("Positive", "<Gamepad>/dpad/up")
            .With("Negative", "<Gamepad>/dpad/down");

        brake = map.AddAction("Brake", InputActionType.Button, "<Keyboard>/space");
        brake.AddBinding("<Gamepad>/buttonSouth");

        restart = map.AddAction("Restart", InputActionType.Button, "<Keyboard>/r");
        restart.AddBinding("<Gamepad>/select");

        pause = map.AddAction("Pause", InputActionType.Button, "<Keyboard>/escape");
        pause.AddBinding("<Keyboard>/p");
        pause.AddBinding("<Gamepad>/start");

        help = map.AddAction("Help", InputActionType.Button, "<Keyboard>/h");
        help.AddBinding("<Keyboard>/f1");

        recenter = map.AddAction("Recenter", InputActionType.Button, "<Keyboard>/c");
        recenter.AddBinding("<Mouse>/middleButton");
        recenter.AddBinding("<Gamepad>/rightStickPress");

        orbit = map.AddAction("Orbit", InputActionType.Button, "<Mouse>/rightButton");
        click = map.AddAction("Click", InputActionType.Button, "<Mouse>/leftButton");
        interact = map.AddAction("Interact", InputActionType.Button, "<Keyboard>/f");
        interact.AddBinding("<Gamepad>/buttonWest");

        map.Enable();
    }
}
