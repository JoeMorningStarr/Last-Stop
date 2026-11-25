using System;
using UnityEngine;

public enum Act { Punch, Heavy, Combo, Dodge, Block, Jump, Crouch, Run, Medkit, Power, Special, Pause, Up, Down, Left, Right, Interact, Camera }

// Player-editable controls and volumes, saved with PlayerPrefs.
// Keyboard: one KeyCode per action (mouse buttons count as keys).
// Controller: one button per action, or a d-pad direction (DpadLeft..DpadDown below).
public static class Controls
{
    public const int None = -1, DpadLeft = -10, DpadRight = -11, DpadUp = -12, DpadDown = -13;
    public static readonly Act[] Rebindable =
        { Act.Punch, Act.Heavy, Act.Combo, Act.Dodge, Act.Block, Act.Jump, Act.Crouch, Act.Run, Act.Medkit, Act.Power, Act.Special, Act.Pause, Act.Interact, Act.Camera };
    public static readonly Act[] MoveActs = { Act.Up, Act.Down, Act.Left, Act.Right };

    static readonly int Count = Enum.GetValues(typeof(Act)).Length;
    static KeyCode[] keys;
    static int[] pads;
    public static float MusicVolume = 0.8f, SfxVolume = 0.9f;
    public static int StickX = 0, StickY = 0;           // 0 = default Unity axis, otherwise raw axis number 1..10
    public static bool InvertY;
    public static int Difficulty = 1;      // 0 Easy, 1 Normal, 2 Hard
    public static bool HitStop = true;     // tiny freeze on impact
    public static int Language = 0;        // 0 English, 1 Arabic
    public static bool ShoulderView;        // camera: arcade view or close over-the-shoulder view
    public static float LookSensitivity = 1f;

    public static event Action Changed;

    static bool loaded;
    static void Ensure() { if (!loaded) Load(); }

    public static string Name(Act a)
    {
        switch (a)
        {
            case Act.Punch: return "Punch";
            case Act.Heavy: return "Heavy punch";
            case Act.Combo: return "Combo";
            case Act.Dodge: return "Dodge";
            case Act.Block: return "Block / parry";
            case Act.Jump: return "Jump";
            case Act.Crouch: return "Crouch";
            case Act.Run: return "Run (hold)";
            case Act.Medkit: return "Use medkit";
            case Act.Power: return "Use power-up";
            case Act.Special: return "Special";
            case Act.Pause: return "Pause";
            case Act.Up: return "Move up";
            case Act.Down: return "Move down";
            case Act.Left: return "Move left";
            case Act.Right: return "Move right";
            case Act.Interact: return "Place checkpoint";
            case Act.Camera: return "Camera view";
        }
        return a.ToString();
    }

    static KeyCode DefaultKey(Act a)
    {
        switch (a)
        {
            case Act.Punch: return KeyCode.Mouse0;
            case Act.Heavy: return KeyCode.Mouse1;
            case Act.Combo: return KeyCode.F;
            case Act.Dodge: return KeyCode.Q;
            case Act.Block: return KeyCode.E;
            case Act.Jump: return KeyCode.Space;
            case Act.Crouch: return KeyCode.LeftControl;
            case Act.Run: return KeyCode.LeftShift;
            case Act.Medkit: return KeyCode.Alpha1;
            case Act.Power: return KeyCode.Alpha2;
            case Act.Special: return KeyCode.G;
            case Act.Pause: return KeyCode.Escape;
            case Act.Up: return KeyCode.W;
            case Act.Down: return KeyCode.S;
            case Act.Left: return KeyCode.A;
            case Act.Right: return KeyCode.D;
            case Act.Interact: return KeyCode.C;
            case Act.Camera: return KeyCode.V;
        }
        return KeyCode.None;
    }

    static int DefaultPad(Act a, Pad.Layout l)
    {
        switch (a)
        {
            case Act.Punch: return l.punch;
            case Act.Heavy: return l.heavy;
            case Act.Combo: return l.combo;
            case Act.Dodge: return l.dodge;
            case Act.Block: return l.block;
            case Act.Jump: return l.jump;
            case Act.Crouch: return l.crouch;
            case Act.Run: return l.run;
            case Act.Medkit: return DpadLeft;
            case Act.Power: return DpadRight;
            case Act.Special: return l.special;
            case Act.Pause: return l.pause;
            case Act.Interact: return DpadUp;
            case Act.Camera: return l.name == "Xbox" ? None : 8;   // Share / Select
        }
        return None;
    }

    public static void ResetKeys() { keys = new KeyCode[Count]; for (int i = 0; i < Count; i++) keys[i] = DefaultKey((Act)i); }
    public static void ResetPad() { pads = new int[Count]; var l = Pad.Current; for (int i = 0; i < Count; i++) pads[i] = DefaultPad((Act)i, l); }

    public static void Load()
    {
        loaded = true;
        ResetKeys(); ResetPad();
        for (int i = 0; i < Count; i++)
        {
            string n = ((Act)i).ToString();
            if (PlayerPrefs.HasKey("key_" + n)) keys[i] = (KeyCode)PlayerPrefs.GetInt("key_" + n);
            if (PlayerPrefs.HasKey("pad_" + n)) pads[i] = PlayerPrefs.GetInt("pad_" + n);
        }
        MusicVolume = PlayerPrefs.GetFloat("vol_music", 0.8f);
        SfxVolume = PlayerPrefs.GetFloat("vol_sfx", 0.9f);
        StickX = PlayerPrefs.GetInt("stick_x", 0);
        StickY = PlayerPrefs.GetInt("stick_y", 0);
        InvertY = PlayerPrefs.GetInt("stick_inv", 0) == 1;
        Difficulty = Mathf.Clamp(PlayerPrefs.GetInt("difficulty", 1), 0, 2);
        HitStop = PlayerPrefs.GetInt("hitstop", 1) == 1;
        Language = Mathf.Clamp(PlayerPrefs.GetInt("language", 0), 0, 1);
        ShoulderView = PlayerPrefs.GetInt("firstperson", 0) == 1;
        LookSensitivity = PlayerPrefs.GetFloat("look_sens", 1f);
    }

    public static void Save()
    {
        Ensure();
        for (int i = 0; i < Count; i++)
        {
            string n = ((Act)i).ToString();
            PlayerPrefs.SetInt("key_" + n, (int)keys[i]);
            PlayerPrefs.SetInt("pad_" + n, pads[i]);
        }
        PlayerPrefs.SetFloat("vol_music", MusicVolume);
        PlayerPrefs.SetFloat("vol_sfx", SfxVolume);
        PlayerPrefs.SetInt("stick_x", StickX);
        PlayerPrefs.SetInt("stick_y", StickY);
        PlayerPrefs.SetInt("stick_inv", InvertY ? 1 : 0);
        PlayerPrefs.SetInt("difficulty", Difficulty);
        PlayerPrefs.SetInt("hitstop", HitStop ? 1 : 0);
        PlayerPrefs.SetInt("language", Language);
        PlayerPrefs.SetInt("firstperson", ShoulderView ? 1 : 0);
        PlayerPrefs.SetFloat("look_sens", LookSensitivity);
        PlayerPrefs.Save();
        if (Changed != null) Changed();
    }

    public static KeyCode Key(Act a) { Ensure(); return keys[(int)a]; }
    public static int PadBinding(Act a) { Ensure(); return pads[(int)a]; }
    public static void SetKey(Act a, KeyCode k) { Ensure(); keys[(int)a] = k; Save(); }
    public static void SetPad(Act a, int b) { Ensure(); pads[(int)a] = b; Save(); }

    // ---------------- reading input ----------------

    static float dpadX, dpadY, prevDpadX, prevDpadY; static int dpadFrame = -1;
    static void Dpad()
    {
        if (dpadFrame == Time.frameCount) return;
        dpadFrame = Time.frameCount;
        prevDpadX = dpadX; prevDpadY = dpadY;
        dpadX = Pad.Axis(Pad.Current.dpadX);
        dpadY = Pad.Axis(Pad.Current.dpadY);
    }

    static bool PadHeld(int b)
    {
        if (b >= 0) return Pad.Held(b);
        if (b == None) return false;
        Dpad();
        if (b == DpadLeft) return dpadX < -0.5f;
        if (b == DpadRight) return dpadX > 0.5f;
        if (b == DpadUp) return dpadY > 0.5f;
        if (b == DpadDown) return dpadY < -0.5f;
        return false;
    }

    static bool PadDown(int b)
    {
        if (b >= 0) return Pad.Down(b);
        if (b == None) return false;
        Dpad();
        if (b == DpadLeft) return dpadX < -0.5f && prevDpadX >= -0.5f;
        if (b == DpadRight) return dpadX > 0.5f && prevDpadX <= 0.5f;
        if (b == DpadUp) return dpadY > 0.5f && prevDpadY <= 0.5f;
        if (b == DpadDown) return dpadY < -0.5f && prevDpadY >= -0.5f;
        return false;
    }

    public static bool Held(Act a) { Ensure(); return Input.GetKey(keys[(int)a]) || PadHeld(pads[(int)a]); }
    public static bool Down(Act a) { Ensure(); return Input.GetKeyDown(keys[(int)a]) || PadDown(pads[(int)a]); }
    public static bool KeyDown(Act a) { Ensure(); return Input.GetKeyDown(keys[(int)a]); }
    public static bool PadPressed(Act a) { Ensure(); return PadDown(pads[(int)a]); }

    // Left stick, using the axes chosen in Settings (some controllers report up/down on another axis).
    public static Vector2 Stick()
    {
        Ensure();
        float x = 0f, y = 0f;
        if (StickX > 0) x = Pad.Axis(StickX);
        else { try { x = Input.GetAxisRaw("Horizontal"); } catch (Exception) { } }
        if (StickY > 0) y = -Pad.Axis(StickY); // raw axes report up as negative on most controllers
        else { try { y = Input.GetAxisRaw("Vertical"); } catch (Exception) { } }
        if (InvertY) y = -y;
        return new Vector2(x, y);
    }

    // ---------------- labels and capture ----------------

    public static string KeyLabel(KeyCode k)
    {
        switch (k)
        {
            case KeyCode.Mouse0: return "Left mouse";
            case KeyCode.Mouse1: return "Right mouse";
            case KeyCode.Mouse2: return "Middle mouse";
            case KeyCode.LeftControl: return "Left Ctrl";
            case KeyCode.RightControl: return "Right Ctrl";
            case KeyCode.LeftShift: return "Left Shift";
            case KeyCode.RightShift: return "Right Shift";
            case KeyCode.Escape: return "Esc";
            case KeyCode.None: return "-";
        }
        string s = k.ToString();
        if (s.StartsWith("Alpha")) return s.Substring(5);
        return s;
    }

    public static string PadLabel(int b)
    {
        if (b == None) return "-";
        if (b == DpadLeft) return "D-pad left";
        if (b == DpadRight) return "D-pad right";
        if (b == DpadUp) return "D-pad up";
        if (b == DpadDown) return "D-pad down";
        string n = Pad.Current.name;
        if (n == "PS4")
        {
            string[] ps = { "Square", "Cross", "Circle", "Triangle", "L1", "R1", "L2", "R2", "Share", "Options", "L3", "R3", "PS", "Touchpad" };
            if (b < ps.Length) return ps[b];
        }
        else if (n == "Xbox")
        {
            string[] xb = { "A", "B", "X", "Y", "LB", "RB", "Back", "Start", "LS click", "RS click" };
            if (b < xb.Length) return xb[b];
        }
        return "Button " + b;
    }

    static Array allKeys;
    // The keyboard/mouse key pressed this frame (ignores controller buttons), or KeyCode.None.
    public static KeyCode CaptureKey()
    {
        if (allKeys == null) allKeys = Enum.GetValues(typeof(KeyCode));
        foreach (KeyCode k in allKeys)
        {
            if (k >= KeyCode.JoystickButton0) continue;
            if (Input.GetKeyDown(k)) return k;
        }
        return KeyCode.None;
    }

    // The controller button or d-pad direction pressed this frame, or None.
    public static int CapturePad()
    {
        for (int b = 0; b < 20; b++) if (Pad.Down(b)) return b;
        Dpad();
        if (dpadX < -0.5f && prevDpadX >= -0.5f) return DpadLeft;
        if (dpadX > 0.5f && prevDpadX <= 0.5f) return DpadRight;
        if (dpadY > 0.5f && prevDpadY <= 0.5f) return DpadUp;
        if (dpadY < -0.5f && prevDpadY >= -0.5f) return DpadDown;
        return None;
    }
}
