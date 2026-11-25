using System.Collections.Generic;
using UnityEngine;

// Kenney CC0 3D models (kenney.nl), converted to FBX in Art/Props and named "<kit>__<model>", e.g. "food__apple".
// Place() puts one in the level at a given size, so the original scale of each kit does not matter.
// Textured kits all share one colour-map per kit (material "kit_<kit>"); furniture keeps its own colours.
public static class Props
{
    static Dictionary<string, GameObject> lookup;

    public static GameObject Get(string name)
    {
        var ga = GameAssets.I;
        if (ga == null || ga.props == null) return null;
        if (lookup == null || lookup.Count != ga.props.Length)
        {
            lookup = new Dictionary<string, GameObject>();
            foreach (var p in ga.props) if (p != null) lookup[p.name] = p;
        }
        GameObject g; lookup.TryGetValue(name, out g);
        return g;
    }

    public static bool Has(string name) { return Get(name) != null; }

    // size: the target length of the model's largest side in metres (0 keeps the imported scale).
    // yaw: for vehicles (car__*, train__*) yaw 0 means "front points to +X"; other models just turn by yaw.
    public static Transform Place(string name, Vector3 pos, float yaw, float size, Transform parent = null, bool collider = false)
    {
        return Make(name, pos, yaw, parent, collider, b =>
        {
            float big = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            return Vector3.one * (size > 0f && big > 0.0001f ? size / big : 1f);
        });
    }

    // Height fixed instead of the largest side.
    public static Transform PlaceH(string name, Vector3 pos, float yaw, float height, Transform parent = null, bool collider = false)
    {
        return Make(name, pos, yaw, parent, collider, b => Vector3.one * (b.size.y > 0.0001f ? height / b.size.y : 1f));
    }

    // Stretched to exact dimensions: length along the model's front (x), height (y), width (z).
    // Used for the chunky Kenney cars and trains so they fit real tracks and lanes.
    public static Transform PlaceFit(string name, Vector3 pos, float yaw, Vector3 dims, Transform parent = null, bool collider = false)
    {
        return Make(name, pos, yaw, parent, collider, b => new Vector3(
            b.size.x > 0.0001f ? dims.x / b.size.x : 1f, b.size.y > 0.0001f ? dims.y / b.size.y : 1f, b.size.z > 0.0001f ? dims.z / b.size.z : 1f));
    }

    static Transform Make(string name, Vector3 pos, float yaw, Transform parent, bool collider, System.Func<Bounds, Vector3> scaleFor)
    {
        var src = Get(name);
        if (src == null) return null;
        // a holder with no rotation does the scaling and turning; the model inside only gets its front aligned,
        // so stretching never shears it
        var root = new GameObject(name).transform;
        root.SetParent(parent ?? Kit.Decor, false);
        root.position = pos; root.rotation = Quaternion.identity; root.localScale = Vector3.one;
        var m = Object.Instantiate(src, root).transform;
        m.localPosition = Vector3.zero; m.localRotation = Quaternion.identity; m.localScale = Vector3.one;

        string kit = name.Contains("__") ? name.Substring(0, name.IndexOf("__")) : "";
        var rs = m.GetComponentsInChildren<Renderer>();
        if (kit != "furniture" && kit != "ph")
        {
            var mat = Kit.M("kit_" + kit);
            if (mat != null)
                foreach (var r in rs) { var mats = new Material[r.sharedMaterials.Length]; for (int i = 0; i < mats.Length; i++) mats[i] = mat; r.sharedMaterials = mats; }
        }

        Transform front = null;
        foreach (var c in m.GetComponentsInChildren<Transform>()) if (c.name == "Front") { front = c; break; }
        if (front != null)
        {
            Bounds b0 = Bounds(rs, pos);
            Vector3 d = front.position - b0.center; d.y = 0f;
            if (d.sqrMagnitude > 0.0001f)
            {
                // snap to the nearest quarter turn so the bounds stay tight
                float ang = Vector3.SignedAngle(d, Vector3.right, Vector3.up);
                m.localRotation = Quaternion.Euler(0f, Mathf.Round(ang / 90f) * 90f, 0f);
            }
        }
        Bounds b = Bounds(rs, pos);
        m.localPosition = new Vector3(pos.x - b.center.x, pos.y - b.min.y, pos.z - b.center.z);
        root.localScale = scaleFor(b);
        root.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (collider)
        {
            var bc = root.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, b.size.y * 0.5f, 0f);
            bc.size = b.size * 0.92f;
        }
        return root;
    }

    static Bounds Bounds(Renderer[] rs, Vector3 fallback)
    {
        if (rs.Length == 0) return new Bounds(fallback, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    // A row of small items (fruit on a counter, cans on a shelf).
    public static void Row(string[] names, Vector3 start, Vector3 step, int count, float size, Transform parent = null)
    {
        for (int i = 0; i < count; i++)
            Place(names[i % names.Length], start + step * i + new Vector3(Kit.Rnd(-0.03f, 0.03f), 0f, Kit.Rnd(-0.03f, 0.03f)), Kit.Rnd(0f, 360f), size, parent);
    }
}
