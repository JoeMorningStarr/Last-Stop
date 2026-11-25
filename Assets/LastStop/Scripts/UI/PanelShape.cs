using UnityEngine;
using UnityEngine.UI;

// A story-panel picture cut to any four-cornered shape (slanted manga-style panels).
// corners are 0..1 inside the RectTransform, in the order bottom-left, top-left, top-right, bottom-right.
// The picture keeps its place: each corner samples the texture at the same spot it covers, so uvRect
// (crop and push-in) works the same as on a plain RawImage.
public class PanelShape : RawImage
{
    public Vector2[] corners = { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (corners == null || corners.Length != 4) return;
        Rect r = GetPixelAdjustedRect(); Rect uv = uvRect; Color32 c = color;
        for (int i = 0; i < 4; i++)
        {
            Vector2 n = corners[i];
            vh.AddVert(new Vector3(r.x + n.x * r.width, r.y + n.y * r.height), c, new Vector2(uv.x + n.x * uv.width, uv.y + n.y * uv.height));
        }
        vh.AddTriangle(0, 1, 2); vh.AddTriangle(2, 3, 0);
    }
}
