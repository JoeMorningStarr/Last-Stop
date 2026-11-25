using System.Collections.Generic;
using UnityEngine;

// Checkpoints: a lantern post before each fight area. The player walks up to it and presses Place checkpoint.
// If the boxer is knocked out later, CONTINUE reloads the market and puts him back at the post with
// the score, items and progress he had when he placed it (full health).
public class Checkpoint : MonoBehaviour
{
    // ---- saved run state (static, so it survives the scene reload) ----
    public static bool Saved;        // a checkpoint was placed in this run
    public static bool Restoring;    // the next scene load continues from it
    public static int Stage;         // index of the next fight
    public static Vector3 Pos;
    public static int Score, Medkits, PowerUps, Ko, MaxCombo, Parries, SecretsMask;
    public static float Energy, Elapsed, DamageTaken;
    public static int PostIndex, SavedChapter;
    public static readonly HashSet<Vector2Int> SavedGone = new HashSet<Vector2Int>();
    // crates, boards and pickups already used up in the current run
    public static readonly HashSet<Vector2Int> LiveGone = new HashSet<Vector2Int>();

    public static Vector2Int Key(Vector3 p) { return new Vector2Int(Mathf.RoundToInt(p.x * 10f), Mathf.RoundToInt(p.z * 10f)); }
    public static void Clear() { Saved = false; Restoring = false; SavedGone.Clear(); }

    // ---- the post in the level ----
    public static readonly List<Checkpoint> Posts = new List<Checkpoint>();
    public int index;        // order along the market
    public int stage;        // it can be placed while this fight is the next one
    public bool placed;
    Light glow; Renderer lamp; ParticleSystem sparks; float pulse;
    static readonly Color Off = new Color(0.35f, 0.55f, 1f), On = new Color(1f, 0.62f, 0.2f);

    public static Checkpoint Create(Transform parent, Vector3 pos, int index, int stage)
    {
        var root = new GameObject("Checkpoint" + index);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        Life.Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.7f, 0.08f, 0.7f), "metal");
        Life.Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 1.1f, 0f), new Vector3(0.09f, 1.05f, 0.09f), "metal");
        Life.Part(PrimitiveType.Cube, root.transform, new Vector3(0.22f, 2.1f, 0f), new Vector3(0.5f, 0.06f, 0.06f), "metal");
        var lampGo = Life.Part(PrimitiveType.Cube, root.transform, new Vector3(0.42f, 1.82f, 0f), new Vector3(0.26f, 0.36f, 0.26f), "lantern");
        Life.Part(PrimitiveType.Cube, root.transform, new Vector3(0.42f, 2.03f, 0f), new Vector3(0.32f, 0.06f, 0.32f), "metal");
        var halo = Life.Part(PrimitiveType.Quad, root.transform, new Vector3(0f, 0.05f, 0f), Vector3.one * 2.2f, "soft", new Vector3(90f, 0f, 0f));
        var c = root.AddComponent<Checkpoint>();
        c.index = index; c.stage = stage; c.lamp = lampGo.GetComponent<Renderer>();
        c.haloR = halo.GetComponent<Renderer>();
        var l = new GameObject("Glow").AddComponent<Light>();
        l.transform.SetParent(root.transform, false); l.transform.localPosition = new Vector3(0.42f, 1.7f, 0f);
        l.type = LightType.Point; l.range = 4f; l.shadows = LightShadows.None;
        c.glow = l;
        c.sparks = Life.Particles(root.transform, pos + new Vector3(0.42f, 1.9f, 0f), On, 0f, 1.2f, 0.07f, 0.9f, -0.2f, 25f);
        c.Apply();
        Posts.Add(c);
        return c;
    }

    Renderer haloR;

    void OnDestroy() { Posts.Remove(this); }

    void Apply()
    {
        Color col = placed ? On : Off;
        if (glow != null) { glow.color = col; glow.intensity = placed ? 2.2f : 0.9f; }
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor("_TintColor", new Color(col.r, col.g, col.b, placed ? 0.45f : 0.25f));
        if (haloR != null) haloR.SetPropertyBlock(mpb);
        var mpb2 = new MaterialPropertyBlock();
        mpb2.SetColor("_Color", placed ? Color.white : new Color(0.45f, 0.5f, 0.65f));
        mpb2.SetColor("_EmissionColor", placed ? new Color(2.2f, 1.45f, 0.55f) : new Color(0.15f, 0.28f, 0.7f));
        if (lamp != null) lamp.SetPropertyBlock(mpb2);
    }

    public void SetPlaced(bool on, bool burst)
    {
        placed = on;
        Apply();
        if (burst && sparks != null) sparks.Emit(40);
    }

    void Update()
    {
        if (glow == null) return;
        pulse += Time.deltaTime;
        float baseI = placed ? 2.2f : 0.9f;
        glow.intensity = baseI + Mathf.Sin(pulse * (placed ? 3f : 1.6f)) * (placed ? 0.25f : 0.3f);
    }
}
