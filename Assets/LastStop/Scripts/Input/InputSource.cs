using UnityEngine;

// Where one player's input comes from. Single player: the keyboard and any controller (as before).
// Two players: player 1 on keyboard + mouse (or controller 1 when two controllers are plugged in),
// player 2 on a controller of their own. Bindings are the ones chosen in Settings.
public class InputSource
{
    public bool keys;      // reads the keyboard
    public int joy;        // 0 = any controller, 1..4 = that controller only, -1 = no controller

    public static readonly InputSource Single = new InputSource { keys = true, joy = 0 };

    public string Label { get { return joy <= 0 ? (keys ? "KEYBOARD" : "CONTROLLER") : (keys ? "KEYBOARD + PAD " + joy : "PAD " + joy); } }

    public bool Held(Act a)
    {
        if (keys && Input.GetKey(Controls.Key(a))) return true;
        if (joy == 0) return Controls.Held(a);
        return joy > 0 && PadHeld(Controls.PadBinding(a));
    }

    public bool Down(Act a)
    {
        if (keys && Input.GetKeyDown(Controls.Key(a))) return true;
        if (joy == 0) return Controls.Down(a);
        return joy > 0 && PadDown(Controls.PadBinding(a));
    }

    bool lastWasPad;
    bool stickActive;
    static readonly Act[] deviceActions = (Act[])System.Enum.GetValues(typeof(Act));

    public bool UsingGamepad => joy >= 0 && (!keys || (lastWasPad && !string.IsNullOrEmpty(Pad.ControllerName)));

    public Pad.Layout ReactionLayout
    {
        get
        {
            if (joy <= 1) return Pad.Current;
            string[] names = Input.GetJoystickNames();
            if (names.Length < joy || string.IsNullOrEmpty(names[joy - 1])) return Pad.Current;
            return Pad.LayoutForName(names[joy - 1]);
        }
    }

    public bool RawPadDown(int button) => joy == 0 ? Pad.Down(button) : joy > 0 && PadDown(button);

    public void TrackDevice()
    {
        if (!keys || joy < 0) return;
        if (!string.IsNullOrEmpty(Input.inputString) || Input.GetKeyDown(KeyCode.Mouse0) ||
            Input.GetKeyDown(KeyCode.Mouse1) || Input.GetKeyDown(KeyCode.UpArrow) ||
            Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.LeftArrow) ||
            Input.GetKeyDown(KeyCode.RightArrow))
        {
            lastWasPad = false;
            return;
        }
        foreach (Act action in deviceActions)
        {
            if (!Input.GetKeyDown(Controls.Key(action))) continue;
            lastWasPad = false;
            return;
        }

        for (int button = 0; button < 20; button++)
        {
            if (!RawPadDown(button)) continue;
            lastWasPad = true;
            return;
        }

        bool moved = Stick().sqrMagnitude >= 0.16f;
        if (moved && !stickActive) lastWasPad = true;
        stickActive = moved;
    }

    public Vector2 Stick()
    {
        if (joy == 0) return Controls.Stick();
        if (joy < 0) return Vector2.zero;
        float x = Axis(Controls.StickX > 0 ? Controls.StickX : 1);
        float y = -Axis(Controls.StickY > 0 ? Controls.StickY : 2);
        if (Controls.InvertY) y = -y;
        return new Vector2(x, y);
    }

    // ---- one controller only ----

    KeyCode Button(int b) { return (KeyCode)((int)KeyCode.Joystick1Button0 + (joy - 1) * 20 + b); }

    float Axis(int n)
    {
        if (n < 1 || n > 10) return 0f;
        try { return Input.GetAxisRaw("J" + joy + "Axis" + n); }
        catch (System.Exception) { return 0f; }
    }

    float dx, dy, pdx, pdy; int dFrame = -1;
    void Dpad()
    {
        if (dFrame == Time.frameCount) return;
        dFrame = Time.frameCount;
        pdx = dx; pdy = dy;
        dx = Axis(Pad.Current.dpadX); dy = Axis(Pad.Current.dpadY);
    }

    bool PadHeld(int b)
    {
        if (b >= 0) return b < 20 && Input.GetKey(Button(b));
        Dpad();
        if (b == Controls.DpadLeft) return dx < -0.5f;
        if (b == Controls.DpadRight) return dx > 0.5f;
        if (b == Controls.DpadUp) return dy > 0.5f;
        if (b == Controls.DpadDown) return dy < -0.5f;
        return false;
    }

    bool PadDown(int b)
    {
        if (b >= 0) return b < 20 && Input.GetKeyDown(Button(b));
        Dpad();
        if (b == Controls.DpadLeft) return dx < -0.5f && pdx >= -0.5f;
        if (b == Controls.DpadRight) return dx > 0.5f && pdx <= 0.5f;
        if (b == Controls.DpadUp) return dy > 0.5f && pdy <= 0.5f;
        if (b == Controls.DpadDown) return dy < -0.5f && pdy >= -0.5f;
        return false;
    }

    // how many controllers are plugged in right now
    public static int PadCount()
    {
        int n = 0;
        foreach (var name in Input.GetJoystickNames()) if (!string.IsNullOrEmpty(name)) n++;
        return n;
    }
}
