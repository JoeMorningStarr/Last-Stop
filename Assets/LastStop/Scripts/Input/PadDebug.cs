using System.Text;
using UnityEngine;

// F2 shows what the controller is really sending: its name, every axis value and every pressed button number.
public class PadDebug : MonoBehaviour
{
    bool show;
    GUIStyle style;

    void Update() { if (Input.GetKeyDown(KeyCode.F2)) show = !show; }

    void OnGUI()
    {
        if (!show) return;
        if (style == null) { style = new GUIStyle(GUI.skin.box); style.fontSize = 22; style.alignment = TextAnchor.UpperLeft; style.normal.textColor = Color.white; }
        var sb = new StringBuilder();
        sb.AppendLine("CONTROLLER TEST (F2 to close)");
        var names = Input.GetJoystickNames();
        sb.AppendLine("Controllers: " + (names.Length == 0 ? "none" : string.Join(" | ", names)));
        sb.AppendLine("Layout: " + Pad.Current.name);
        float hx = 0f, vy = 0f;
        try { hx = Input.GetAxisRaw("Horizontal"); vy = Input.GetAxisRaw("Vertical"); } catch (System.Exception) { }
        sb.AppendLine("Horizontal " + hx.ToString("0.00") + "   Vertical " + vy.ToString("0.00"));
        for (int a = 1; a <= 10; a++) sb.Append("Axis" + a + " " + Pad.Axis(a).ToString("0.00") + (a == 5 ? "\n" : "   "));
        sb.AppendLine();
        sb.Append("Buttons held: ");
        for (int b = 0; b < 20; b++) if (Input.GetKey(KeyCode.JoystickButton0 + b)) sb.Append(b + " ");
        GUI.Box(new Rect(20, 150, 900, 230), sb.ToString(), style);
    }
}
