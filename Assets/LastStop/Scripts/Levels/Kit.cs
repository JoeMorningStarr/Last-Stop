using System.Collections.Generic;
using UnityEngine;

// Shared building blocks for the workshop and station chapters: textured boxes, primitives, blockers,
// lamps, and walls generated around a set of walkable rectangles (same rule as the market:
// a wall is tall only when no walkable floor lies within 7 m to its north, so the camera always sees the fight).
public static class Kit
{
    public static Transform Decor, Dyn;
    public static System.Random Rng = new System.Random(5);

    // Destroy that also works outside Play mode (the editor's "Bake level" builds levels in edit mode).
    public static void Kill(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
    }

    public static Material M(string n) { var ga = GameAssets.I; return ga != null ? ga.M(n) : null; }
    public static float Rnd(float a, float b) { return a + (float)Rng.NextDouble() * (b - a); }

    public static void Begin(Transform root, int seed)
    {
        Decor = new GameObject("Scenery").transform; Decor.SetParent(root, false);
        Dyn = new GameObject("Dynamic").transform; Dyn.SetParent(root, false);
        Rng = new System.Random(seed);
    }

    public static GameObject Box(Vector3 pos, Vector3 size, string mat, float tile = 2f, bool col = false, Vector3 euler = default(Vector3), Transform parent = null)
    {
        return LevelBuilder.TB(parent ?? Decor, pos, size, mat, tile, col, euler);
    }

    public static GameObject Prim(PrimitiveType t, Vector3 pos, Vector3 scale, string mat, Vector3 euler = default(Vector3), Transform parent = null)
    {
        var go = GameObject.CreatePrimitive(t);
        Kill(go.GetComponent<Collider>());
        go.transform.SetParent(parent ?? Decor, false);
        go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localRotation = Quaternion.Euler(euler);
        go.GetComponent<Renderer>().sharedMaterial = M(mat);
        return go;
    }

    // Upright cylinder standing on basePos.
    public static GameObject Cyl(Vector3 basePos, float radius, float height, string mat, Transform parent = null)
    {
        return Prim(PrimitiveType.Cylinder, basePos + Vector3.up * height * 0.5f, new Vector3(radius * 2f, height * 0.5f, radius * 2f), mat, default(Vector3), parent);
    }

    public static GameObject Blocker(Vector3 center, Vector3 size)
    {
        var go = new GameObject("Blocker");
        go.transform.SetParent(Dyn, false);
        go.transform.position = center;
        go.AddComponent<BoxCollider>().size = size;
        return go;
    }

    public static Light Lamp(Vector3 pos, Color c, float range, float intensity, bool flicker = false)
    {
        var go = new GameObject("Light");
        go.transform.SetParent(Dyn, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
        if (flicker) go.AddComponent<LightFlicker>();
        return l;
    }

    // Industrial hanging lamp: cable, shade, bulb and a real light.
    public static void HangingLamp(Vector3 pos, Color c, float range = 11f, float intensity = 1.6f, bool flicker = false)
    {
        Box(pos + Vector3.up * 1.2f, new Vector3(0.03f, 2.4f, 0.03f), "dark", 0f);
        Prim(PrimitiveType.Cylinder, pos, new Vector3(0.7f, 0.12f, 0.7f), "metal");
        Prim(PrimitiveType.Sphere, pos - Vector3.up * 0.12f, Vector3.one * 0.26f, "bulb_y");
        Lamp(pos - Vector3.up * 0.4f, c, range, intensity, flicker);
    }

    public static void Ground(Vector3 center, Vector3 size)
    {
        var g = new GameObject("GroundCollider");
        g.transform.SetParent(Dyn, false);
        g.transform.position = new Vector3(center.x, -0.5f, center.z);
        g.AddComponent<BoxCollider>().size = new Vector3(size.x, 1f, size.z);
    }

    public static void Floors(IEnumerable<LevelBuilder.R> rooms, System.Func<LevelBuilder.R, string> mat, float tile = 2.5f)
    {
        foreach (var r in rooms)
            Box(new Vector3((r.x0 + r.x1) * 0.5f, -0.05f, (r.z0 + r.z1) * 0.5f), new Vector3(r.W, 0.1f, r.D), mat(r), tile);
    }

    // Walls around the walkable rectangles on a 1 m grid.
    public static void Walls(LevelBuilder.R[] walkable, int gx0, int gx1, int gz0, int gz1, string tallMat, string lowMat, string capMat,
        float tall = 4.8f, float low = 0.9f)
    {
        int w = gx1 - gx0, d = gz1 - gz0;
        var walk = new bool[w, d];
        foreach (var r in walkable)
            for (int i = Mathf.RoundToInt(r.x0) - gx0; i < Mathf.RoundToInt(r.x1) - gx0; i++)
                for (int j = Mathf.RoundToInt(r.z0) - gz0; j < Mathf.RoundToInt(r.z1) - gz0; j++)
                    if (i >= 0 && j >= 0 && i < w && j < d) walk[i, j] = true;
        var kind = new int[w, d];
        for (int i = 0; i < w; i++)
            for (int j = 0; j < d; j++)
            {
                if (walk[i, j]) continue;
                bool touch = false;
                for (int a = -1; a <= 1 && !touch; a++)
                    for (int b = -1; b <= 1 && !touch; b++)
                    {
                        int x = i + a, z = j + b;
                        if (x >= 0 && z >= 0 && x < w && z < d && walk[x, z]) touch = true;
                    }
                if (!touch) continue;
                bool northWalk = false;
                for (int k = 1; k <= 7 && !northWalk; k++) if (j + k < d && walk[i, j + k]) northWalk = true;
                kind[i, j] = northWalk ? 1 : 2;
            }
        for (int j = 0; j < d; j++)
        {
            int i = 0;
            while (i < w)
            {
                if (kind[i, j] == 0) { i++; continue; }
                int k = kind[i, j], start = i;
                while (i < w && kind[i, j] == k) i++;
                float len = i - start, cx = gx0 + start + len * 0.5f, cz = gz0 + j + 0.5f;
                float hgt = k == 2 ? tall : low;
                Box(new Vector3(cx, hgt * 0.5f, cz), new Vector3(len, hgt, 1f), k == 2 ? tallMat : lowMat, 3f);
                Box(new Vector3(cx, hgt + 0.08f, cz), new Vector3(len + 0.1f, 0.16f, 1.12f), capMat, 3f);
                Blocker(new Vector3(cx, 3f, cz), new Vector3(len, 6f, 1f));
            }
        }
    }

    // Plays a random sound from a group at a spot every few seconds (hammering, grinding, trains...).
    public static AmbientEmitter Emitter(Vector3 pos, Sfx.Kind kind, float minGap, float maxGap, float volume, float minDist = 8f, float maxDist = 45f)
    {
        var go = new GameObject("Ambient_" + kind);
        go.transform.SetParent(Dyn, false);
        go.transform.position = pos;
        var e = go.AddComponent<AmbientEmitter>();
        e.kind = kind; e.minGap = minGap; e.maxGap = maxGap; e.volume = volume; e.minDist = minDist; e.maxDist = maxDist;
        return e;
    }

    // A quiet looping sound bed (e.g. the station hum).
    public static void Loop(Vector3 pos, Sfx.Kind kind, float volume, float minDist = 30f, float maxDist = 120f)
    {
        var go = new GameObject("Loop_" + kind);
        go.transform.SetParent(Dyn, false);
        go.transform.position = pos;
        go.AddComponent<AmbientLoop>().Setup(kind, volume, minDist, maxDist);
    }
}

public class AmbientEmitter : MonoBehaviour
{
    public Sfx.Kind kind; public float minGap = 2f, maxGap = 5f, volume = 0.6f, minDist = 8f, maxDist = 45f;
    public System.Action onPlay;   // e.g. a spark burst in sync with the hammer
    float next;
    void Start() { next = Time.time + Random.Range(0.5f, maxGap); }
    void Update()
    {
        if (Time.time < next) return;
        next = Time.time + Random.Range(minGap, maxGap);
        Sfx.PlayAt(kind, transform.position, volume, minDist, maxDist);
        if (onPlay != null) onPlay();
    }
}

public class AmbientLoop : MonoBehaviour
{
    AudioSource src; float vol; Sfx.Kind kind; bool ready;
    public void Setup(Sfx.Kind k, float volume, float minD, float maxD)
    {
        kind = k; vol = volume;
        src = gameObject.AddComponent<AudioSource>();
        src.loop = true; src.spatialBlend = 0.6f; src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = minD; src.maxDistance = maxD; src.dopplerLevel = 0f;
    }
    void Update()
    {
        if (!ready)
        {
            var c = Sfx.Pick(kind);
            if (c == null) return;
            src.clip = c; src.time = Random.Range(0f, c.length * 0.8f); src.Play(); ready = true;
        }
        src.volume = vol * Controls.SfxVolume;
    }
}
