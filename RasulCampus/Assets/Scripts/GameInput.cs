using UnityEngine;

/// One place for every control. Keyboard, mouse and the on-screen buttons all end up here.
public static class GameInput
{
    // written by the on-screen buttons while they are held
    public static Vector2 padMove, padLook;
    public static bool padRun, padBrake, padUp, padDown;
    /// True while a menu is open: the world ignores all controls.
    public static bool blocked;
    static bool use, view, horn;

    // one-shot actions for on-screen buttons
    public static void PressUse() => use = true;
    public static void PressView() => view = true;
    public static void PressHorn() => horn = true;

    static float Axis(KeyCode a, KeyCode b, KeyCode c, KeyCode d) => (Input.GetKey(a) || Input.GetKey(b) ? 1 : 0) - (Input.GetKey(c) || Input.GetKey(d) ? 1 : 0);

    /// x is right, y is forward, length up to 1. W A S D and the arrow keys both work.
    public static Vector2 Move => blocked ? Vector2.zero : Vector2.ClampMagnitude(new Vector2(Axis(KeyCode.D, KeyCode.RightArrow, KeyCode.A, KeyCode.LeftArrow), Axis(KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow)) + padMove, 1);
    /// Degrees to turn this frame, before the sensitivity setting. The mouse turns the view directly while the pointer is captured, otherwise with the right button held.
    public static Vector2 Look => blocked ? Vector2.zero : Mouse() + testMouse + padLook * (110f * Time.deltaTime);
    // Fingers never count as a mouse here: Unity reports a second finger as the right button and the point between both fingers as the pointer, which swung the view when a button was tapped while moving.
    static Vector2 Mouse() => settle > 0 || Input.touchCount > 0 || !(Captured || Input.GetMouseButton(1)) ? Vector2.zero : new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 1.6f;

    /// The pointer is hidden and the mouse steers the view, as in other games.
    public static bool Captured { get; private set; }
    /// Set by the self-test: never take the pointer away, and pretend the mouse moved this many degrees each frame.
    public static bool keepPointer, keepFree; public static Vector2 testMouse;
    static int settle; static bool touching;

    /// Called every frame by Explorer. Menus, other windows, touch and the Alt key give the pointer back.
    public static void Capture(bool playing)
    {
        if (Input.touchCount > 0) touching = true;
        else if (touching && Input.anyKeyDown && !Input.GetMouseButton(0) && !Input.GetMouseButton(1)) touching = false;
        bool want = playing && !blocked && !keepPointer && !keepFree && !touching && GameSettings.MouseLook && Application.isFocused && !Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt);
        if (settle > 0) settle--;
        if (want && !Captured) settle = 3;      // the jump to the middle of the screen is not a look movement
        if (want == Captured && (!want || Cursor.lockState == CursorLockMode.Locked)) return;
        Captured = want; Cursor.lockState = want ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !want;
    }
    public static bool Run => !blocked && (Input.GetKey(KeyCode.LeftShift) || padRun);
    /// Handbrake in the car, jump on foot.
    public static bool Brake => !blocked && (Input.GetKey(KeyCode.Space) || padBrake);
    public static float UpDown => blocked ? 0 : (Input.GetKey(KeyCode.E) || padUp ? 1 : 0) - (Input.GetKey(KeyCode.Q) || padDown ? 1 : 0);

    static bool Take(ref bool flag, KeyCode key) { bool r = !blocked && (flag || Input.GetKeyDown(key)); flag = false; return r; }
    /// F: get in or out of the car. Read by Explorer only.
    public static bool TakeUse() => Take(ref use, KeyCode.F);
    /// V: first or third person. Read by Explorer only.
    public static bool TakeView() => Take(ref view, KeyCode.V);
    /// H: horn. Read by the driven car only.
    public static bool TakeHorn() => Take(ref horn, KeyCode.H);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { Input.simulateMouseWithTouches = false; padMove = padLook = Vector2.zero; padRun = padBrake = padUp = padDown = blocked = use = view = horn = keepPointer = keepFree = Captured = touching = false; testMouse = Vector2.zero; settle = 0; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
}
