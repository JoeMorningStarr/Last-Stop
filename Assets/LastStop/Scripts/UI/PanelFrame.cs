using UnityEngine;
using UnityEngine.UI;

// The border of a four-cornered story panel (see PanelShape): one straight stroke per edge, with the
// corners squared off so the outline closes cleanly. corners are 0..1 inside the RectTransform.
public class PanelFrame : MaskableGraphic
{
    public Vector2[] corners = { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
    public float thickness = 4f;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (corners == null || corners.Length != 4) return;
        Rect r = GetPixelAdjustedRect(); Color32 c = color;
        var p = new Vector2[4];
        for (int i = 0; i < 4; i++) p[i] = new Vector2(r.x + corners[i].x * r.width, r.y + corners[i].y * r.height);
        float h = thickness * 0.5f;
        for (int i = 0; i < 4; i++)
        {
            Vector2 a = p[i], b = p[(i + 1) % 4];
            Vector2 d = (b - a).normalized, n = new Vector2(-d.y, d.x) * h;
            a -= d * h; b += d * h;
            int k = vh.currentVertCount;
            vh.AddVert(a - n, c, Vector2.zero); vh.AddVert(a + n, c, Vector2.zero);
            vh.AddVert(b + n, c, Vector2.zero); vh.AddVert(b - n, c, Vector2.zero);
            vh.AddTriangle(k, k + 1, k + 2); vh.AddTriangle(k + 2, k + 3, k);
        }
    }
}
