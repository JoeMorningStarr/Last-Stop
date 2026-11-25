using UnityEngine;
using UnityEngine.UI;

// Right-to-left layout for the Arabic version. Every screen is built left-to-right (as in English) and then mirrored
// once: anchors, pivots and x positions flip around the parent's centre, left/right text alignment swaps, and tilted
// pieces lean the other way. Pictures are moved, never flipped. Things that follow characters on screen or fill like a
// bar keep their inside left-to-right: mark their root with NoMirror.
public static class Rtl
{
    public static bool On { get { return Loc.Arabic; } }

    // +1 in English, -1 in Arabic: multiply x offsets that code sets while the game runs.
    public static float Dir { get { return On ? -1f : 1f; } }

    public static void Mirror(Transform root)
    {
        if (!On || root == null) return;
        var rt = root as RectTransform;
        if (rt != null) MirrorOne(rt);
        else foreach (Transform c in root) { var crt = c as RectTransform; if (crt != null) MirrorOne(crt); }
    }

    static void MirrorOne(RectTransform rt)
    {
        if (rt.GetComponent<KeepPlace>() != null) return;   // e.g. the GO arrow: the way through the level is always to the right
        if (rt.GetComponent<Mirrored>() == null)
        {
            rt.gameObject.AddComponent<Mirrored>();
            Vector2 aMin = rt.anchorMin, aMax = rt.anchorMax;
            rt.anchorMin = new Vector2(1f - aMax.x, aMin.y);
            rt.anchorMax = new Vector2(1f - aMin.x, aMax.y);
            rt.pivot = new Vector2(1f - rt.pivot.x, rt.pivot.y);
            rt.anchoredPosition = new Vector2(-rt.anchoredPosition.x, rt.anchoredPosition.y);
            var e = rt.localEulerAngles;
            if (Mathf.Abs(Mathf.DeltaAngle(0f, e.z)) > 0.01f) rt.localRotation = Quaternion.Euler(e.x, e.y, -e.z);
            var t = rt.GetComponent<Text>();
            if (t != null) t.alignment = Flip(t.alignment);
            var img = rt.GetComponent<Image>();
            if (img != null && img.type == Image.Type.Filled && img.fillMethod == Image.FillMethod.Horizontal) img.fillOrigin = 1 - img.fillOrigin;
        }
        if (rt.GetComponent<NoMirror>() != null) return;   // its own place is mirrored, its inside is not
        foreach (Transform c in rt) { var crt = c as RectTransform; if (crt != null) MirrorOne(crt); }
    }

    public static TextAnchor Flip(TextAnchor a)
    {
        switch (a)
        {
            case TextAnchor.UpperLeft: return TextAnchor.UpperRight;
            case TextAnchor.UpperRight: return TextAnchor.UpperLeft;
            case TextAnchor.MiddleLeft: return TextAnchor.MiddleRight;
            case TextAnchor.MiddleRight: return TextAnchor.MiddleLeft;
            case TextAnchor.LowerLeft: return TextAnchor.LowerRight;
            case TextAnchor.LowerRight: return TextAnchor.LowerLeft;
            default: return a;
        }
    }
}
