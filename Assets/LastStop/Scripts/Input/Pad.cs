using UnityEngine;

// Gamepad button layouts. Unity's classic input reports different button numbers per controller type,
// so the layout is picked from the controller's name and can be cycled with F1 while playing.
public static class Pad
{
    public class Layout
    {
        public string name;
        public int punch, heavy, combo, jump, dodge, run, block, crouch, special, pause;
        public int dpadX = 7, dpadY = 8;   // raw axis numbers (1-based) of the d-pad
        public string labels;              // shown in the hint line
    }

    public static readonly Layout[] Layouts =
    {
        new Layout { name = "PS4", punch = 0, heavy = 3, combo = 2, jump = 1, run = 4, block = 5, crouch = 6, dodge = 7, special = 11, pause = 9,
            dpadX = 7, dpadY = 8,
            labels = "Square punch, Triangle heavy, Circle combo, Cross jump, R2 dodge, L1 run, R1 block, L2 crouch, R3 special, D-pad left medkit, D-pad right power, Options pause" },
        new Layout { name = "Generic PS-style", punch = 3, heavy = 0, combo = 1, jump = 2, run = 6, block = 7, crouch = 4, dodge = 5, special = 11, pause = 9,
            dpadX = 6, dpadY = 7,
            labels = "Square punch, Triangle heavy, Circle combo, Cross jump, R2 dodge, L1 run, R1 block, L2 crouch, R3 special, D-pad left medkit, D-pad right power, Start pause" },
        new Layout { name = "Xbox", punch = 2, heavy = 3, combo = 1, jump = 0, run = 4, block = 5, crouch = 8, dodge = 9, special = 6, pause = 7,
            dpadX = 6, dpadY = 7,
            labels = "X punch, Y heavy, B combo, A jump, RS-click dodge, LB run, RB block, LS-click crouch, Back special, D-pad left medkit, D-pad right power, Start pause" },
    };

    static int index = -1;
    public static Layout Current
    {
        get
        {
            if (index < 0) Detect();
            return Layouts[index];
        }
    }

    public static string ControllerName
    {
        get
        {
            foreach (var n in Input.GetJoystickNames()) if (!string.IsNullOrEmpty(n)) return n;
            return "";
        }
    }

    public static Layout LayoutForName(string name) => Layouts[LayoutIndex(name)];

    static int LayoutIndex(string name)
    {
        string n = name.ToLowerInvariant();
        if (n.Contains("xbox") || n.Contains("xinput")) return 2;
        if (n.Contains("wireless controller") || n.Contains("dualshock") || n.Contains("dualsense") ||
            n.Contains("sony") || n.Contains("ps4") || n.Contains("ps5")) return 0;
        return n.Length > 0 ? 1 : 0;
    }

    public static void Detect() { index = LayoutIndex(ControllerName); }

    public static void Cycle() { if (index < 0) Detect(); index = (index + 1) % Layouts.Length; }

    // Raw joystick axis 1..10 (axes "JoyAxis1".."JoyAxis10" are added to the Input Manager by the editor setup).
    static readonly bool[] axisMissing = new bool[11];
    public static float Axis(int n)
    {
        if (n < 1 || n > 10 || axisMissing[n]) return 0f;
        try { return Input.GetAxisRaw("JoyAxis" + n); }
        catch (System.Exception) { axisMissing[n] = true; return 0f; }
    }

    public static bool Down(int button) { return button >= 0 && button < 20 && Input.GetKeyDown(KeyCode.JoystickButton0 + button); }
    public static bool Held(int button) { return button >= 0 && button < 20 && Input.GetKey(KeyCode.JoystickButton0 + button); }

    // D-pad presses as one-frame events. Call DpadUpdate() once per frame before reading them.
    static int lastFrame = -1; static float prevX, curX;
    public static void DpadUpdate()
    {
        if (Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        prevX = curX;
        curX = Axis(Current.dpadX);
    }
    public static bool DpadLeftDown { get { DpadUpdate(); return curX < -0.5f && prevX >= -0.5f; } }
    public static bool DpadRightDown { get { DpadUpdate(); return curX > 0.5f && prevX <= 0.5f; } }
}
