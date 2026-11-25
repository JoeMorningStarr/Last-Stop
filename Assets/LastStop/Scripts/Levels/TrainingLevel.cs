using System.Collections.Generic;
using UnityEngine;

// Chapter 0: Coach Salim's open-air gym in the old neighbourhood, at night under string lights.
// One long courtyard (x 0..74, z -5..5) split into four lesson zones by barricades:
//   A  x 0-22   moving and running
//   B  x 22-36  punching bags
//   C  x 36-53  bench to jump, bar to crouch under, checkpoint post
//   D  x 53-74  the sparring ring
public static class TrainingLevel
{
    public const float X0 = -2f, X1 = 76f, Z0 = -5.5f, Z1 = 5.5f;
    public const float BenchX = 40f, BarX = 46f;
    public static readonly Vector3 Start = new Vector3(2f, 0.05f, 0f);
    public static readonly Vector3 MoveSpot = new Vector3(9f, 0f, 2f);
    public static readonly Vector3 RunSpot = new Vector3(19f, 0f, -2f);
    public static readonly Vector3 PostPos = new Vector3(50.5f, 0f, -2.6f);
    public static readonly Vector3 RingCenter = new Vector3(65f, 0f, 0f);

    const float RingHalf = 5f;
    public static LevelBuilder.R RingArea => new LevelBuilder.R(
        RingCenter.x - RingHalf, RingCenter.z - RingHalf,
        RingCenter.x + RingHalf, RingCenter.z + RingHalf);
    public static GameObject RingGate { get; private set; }
    public static GameObject[] Gates;
    public static readonly List<Breakable> Bags = new List<Breakable>();
    public static Checkpoint Post;

    static Transform decor, dyn;
    static Material M(string n) { var ga = GameAssets.I; return ga != null ? ga.M(n) : null; }

    static GameObject Box(Vector3 pos, Vector3 size, string mat, float tile = 2f, bool col = false, Vector3 euler = default(Vector3))
    {
        return LevelBuilder.TB(decor, pos, size, mat, tile, col, euler);
    }

    static GameObject Prim(PrimitiveType t, Vector3 pos, Vector3 scale, string mat, Vector3 euler = default(Vector3))
    {
        var go = GameObject.CreatePrimitive(t);
        Kit.Kill(go.GetComponent<Collider>());
        go.transform.SetParent(decor, false);
        go.transform.position = pos; go.transform.localScale = scale; go.transform.rotation = Quaternion.Euler(euler);
        go.GetComponent<Renderer>().sharedMaterial = M(mat);
        return go;
    }

    static void Blocker(Vector3 center, Vector3 size)
    {
        var go = new GameObject("Blocker");
        go.transform.SetParent(dyn, false);
        go.transform.position = center;
        go.AddComponent<BoxCollider>().size = size;
    }

    static void Lamp(Vector3 pos, Color c, float range, float intensity, bool flicker)
    {
        var go = new GameObject("Light");
        go.transform.SetParent(dyn, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
        if (flicker) go.AddComponent<LightFlicker>();
    }

    public static Transform Build()
    {
        var root = new GameObject("TrainingGym").transform;
        decor = new GameObject("Scenery").transform; decor.SetParent(root, false);
        dyn = new GameObject("Dynamic").transform; dyn.SetParent(root, false);
        Bags.Clear();

        var ground = new GameObject("GroundCollider");
        ground.transform.SetParent(dyn, false);
        ground.transform.position = new Vector3(37f, -0.5f, 0f);
        ground.AddComponent<BoxCollider>().size = new Vector3(140f, 1f, 80f);
        if (GameAssets.I == null) { Debug.LogError("[LastStop] GameAssets not found. Run Last Stop > Build Scene."); return root; }

        float cx = (X0 + X1) * 0.5f, len = X1 - X0;
        // ground: dark base, stone courtyard, ring mat
        Box(new Vector3(cx, -0.36f, 0f), new Vector3(200f, 0.5f, 120f), "dark", 8f);
        Box(new Vector3(cx, -0.05f, 0f), new Vector3(len, 0.1f, Z1 - Z0), "floor", 4f);
        Vector3 mat = RingCenter + Vector3.down * 0.02f;
        float outer = RingHalf * 2f + 0.35f;
        float inner = RingHalf * 2f - 0.35f;
        Box(mat, new Vector3(outer, 0.06f, outer), "carpet_blue", 3f);
        Box(mat + Vector3.up * 0.015f, new Vector3(inner, 0.06f, inner), "floor_red", 3f);

        // walls: tall at the back (north), low at the front so the camera sees over it, ends closed
        Box(new Vector3(cx, 2.2f, Z1 + 0.25f), new Vector3(len + 1f, 4.4f, 0.5f), "wall", 3f, true);
        Box(new Vector3(cx, 0.5f, Z1 - 0.02f), new Vector3(len, 1f, 0.06f), "zellige_blue", 1f);
        Box(new Vector3(cx, 0.4f, Z0 - 0.25f), new Vector3(len + 1f, 0.8f, 0.5f), "stone", 2f);
        Blocker(new Vector3(cx, 2f, Z0 - 0.25f), new Vector3(len + 1f, 4f, 0.5f));
        Box(new Vector3(X0 - 0.25f, 2.2f, 0f), new Vector3(0.5f, 4.4f, Z1 - Z0 + 1f), "wall", 3f, true);
        Box(new Vector3(X1 + 0.25f, 2.2f, 0f), new Vector3(0.5f, 4.4f, Z1 - Z0 + 1f), "wall", 3f, true);
        // rooftops and the moon dome beyond the back wall
        for (int i = 0; i < 9; i++)
        {
            float x = X0 + 4f + i * 9.5f;
            float h = 6f + (i * 37 % 5);
            Box(new Vector3(x, h * 0.5f, Z1 + 5f + (i % 2) * 2f), new Vector3(8f, h, 6f), "wall_far", 2f);
            Box(new Vector3(x + 1.5f, h * 0.6f, Z1 + 1.95f + (i % 2) * 2f), new Vector3(1.1f, 1.4f, 0.1f), "window", 1f);
        }
        Prim(PrimitiveType.Sphere, new Vector3(30f, 14f, Z1 + 12f), new Vector3(6f, 6f, 6f), "dome_gold");

        // hanging rugs and a banner on the back wall
        Box(new Vector3(8f, 2.6f, Z1 - 0.05f), new Vector3(3f, 2.2f, 0.06f), "carpet_red", 1f);
        Box(new Vector3(29f, 2.6f, Z1 - 0.05f), new Vector3(3f, 2.2f, 0.06f), "carpet_green", 1f);
        Box(new Vector3(44f, 2.6f, Z1 - 0.05f), new Vector3(2.6f, 2.2f, 0.06f), "carpet_blue", 1f);
        Box(new Vector3(65f, 3.4f, Z1 - 0.05f), new Vector3(8f, 1.4f, 0.06f), "banner", 1f);

        // string lights along the back wall, and warm lamps
        for (float x = X0 + 1f; x < X1; x += 1.6f)
            Prim(PrimitiveType.Sphere, new Vector3(x, 4.15f - Mathf.Abs(Mathf.Sin(x * 0.4f)) * 0.25f, Z1 - 0.15f), Vector3.one * 0.13f, "bulb_y");
        Box(new Vector3(cx, 4.3f, Z1 - 0.15f), new Vector3(len, 0.03f, 0.03f), "metal", 0f);
        for (float x = 4f; x < X1; x += 11f) Lamp(new Vector3(x, 3.4f, 2.5f), new Color(1f, 0.78f, 0.5f), 13f, 1.5f, false);
        Lamp(new Vector3(65f, 5f, 0f), new Color(1f, 0.9f, 0.75f), 16f, 2.2f, false);

        ZoneA(); ZoneB(); ZoneC(); Ring();

        Gates = new[]
        {
            LevelBuilder.MakeGate(root, new Vector3(22f, 0f, 0f), 11f, false),
            LevelBuilder.MakeGate(root, new Vector3(36f, 0f, 0f), 11f, false),
            LevelBuilder.MakeGate(root, new Vector3(53f, 0f, 0f), 11f, false),
        };
        foreach (var g in Gates) g.SetActive(true);
        Post = Checkpoint.Create(root, PostPos, 0, -1);
        // a short gauntlet on the way to the bench: a swinging bag and rolling medicine balls (they only sting here)
        Kit.Begin(root, 7);
        Hazard.ResetHints();
        Hazard.Scale = 0.5f;
        var bagHz = Pendulum.Create(new Vector3(27.5f, 0f, 0f), 4.4f, 1.3f, 55f, 2.2f, "sack", new Vector3(0.7f, 0.8f, 0.7f));
        bagHz.hintKey = "A swinging bag!  Wait for it, then run past";
        Roller.Create(new Vector3(32.5f, 0f, Z1 - 0.3f), new Vector3(32.5f, 0f, Z0 - 0.3f), 1.8f, 4f, 0.6f, "sack");
        return root;
    }

    static void ZoneA()
    {
        // benches, a water barrel, towels, skipping rope on the wall
        Box(new Vector3(5f, 0.25f, -4.3f), new Vector3(3f, 0.12f, 0.8f), "wood", 1f, true);
        Box(new Vector3(3.8f, 0.1f, -4.3f), new Vector3(0.15f, 0.2f, 0.7f), "metal", 0f);
        Box(new Vector3(6.2f, 0.1f, -4.3f), new Vector3(0.15f, 0.2f, 0.7f), "metal", 0f);
        Box(new Vector3(5.4f, 0.34f, -4.3f), new Vector3(0.5f, 0.06f, 0.4f), "c_red", 0f);
        Prim(PrimitiveType.Cylinder, new Vector3(13f, 0.45f, 4.6f), new Vector3(0.8f, 0.45f, 0.8f), "terracotta");
        Prim(PrimitiveType.Cylinder, new Vector3(14.1f, 0.35f, 4.7f), new Vector3(0.6f, 0.35f, 0.6f), "terracotta");
        Box(new Vector3(17f, 0.4f, -4.6f), new Vector3(0.8f, 0.8f, 0.8f), "wood", 1f, true);
        Box(new Vector3(17.2f, 1.1f, -4.6f), new Vector3(0.6f, 0.6f, 0.6f), "wood", 1f, true);
        Prim(PrimitiveType.Cylinder, new Vector3(2f, 2.5f, Z1 - 0.1f), new Vector3(0.05f, 0.5f, 0.05f), "c_saffron");
    }

    static void ZoneB()
    {
        // two heavy bags hanging from beams fixed to the back wall
        foreach (var p in new[] { new Vector3(26.5f, 0f, 1.6f), new Vector3(31.5f, 0f, -1.4f) })
        {
            var bag = Breakable.CreateBag(decor, p, p.z > 0f ? "c_red" : "carpet_red");
            Bags.Add(bag);
            Prim(PrimitiveType.Cylinder, p + new Vector3(0f, 2.35f, 0f), new Vector3(0.05f, 0.42f, 0.05f), "metal");
            float beamLen = Z1 - p.z;
            Box(new Vector3(p.x, 2.85f, p.z + beamLen * 0.5f), new Vector3(0.16f, 0.16f, beamLen), "metal", 0f);
            Prim(PrimitiveType.Cylinder, new Vector3(p.x, 0.02f, p.z), new Vector3(1.4f, 0.01f, 1.4f), "dark");
        }
        Box(new Vector3(34f, 0.6f, 4.6f), new Vector3(0.6f, 1.2f, 0.6f), "wood", 1f, true);
        Prim(PrimitiveType.Sphere, new Vector3(34f, 1.3f, 4.6f), new Vector3(0.35f, 0.25f, 0.3f), "c_red");
    }

    static void ZoneC()
    {
        // a long bench across the yard: jump over it (0.6 m)
        Box(new Vector3(BenchX, 0.48f, 0f), new Vector3(0.7f, 0.1f, Z1 - Z0), "wood", 1.2f);
        for (float z = -4.6f; z <= 4.7f; z += 2.3f) Box(new Vector3(BenchX, 0.22f, z), new Vector3(0.6f, 0.44f, 0.12f), "wood", 1f);
        Blocker(new Vector3(BenchX, 0.3f, 0f), new Vector3(0.7f, 0.6f, Z1 - Z0));
        // a pull-up bar hung low with towels: crouch under it (gap 1.15 m)
        Box(new Vector3(BarX, 1.3f, 0f), new Vector3(0.12f, 0.12f, Z1 - Z0), "metal", 0f);
        Box(new Vector3(BarX, 1.0f, -3f), new Vector3(0.05f, 0.55f, 0.7f), "c_saffron", 0f);
        Box(new Vector3(BarX, 1.0f, 1.5f), new Vector3(0.05f, 0.55f, 0.7f), "c_green", 0f);
        Box(new Vector3(BarX, 0.68f, Z0 + 0.1f), new Vector3(0.14f, 1.4f, 0.14f), "metal", 0f);
        var blocker = new GameObject("Bar");
        blocker.transform.SetParent(dyn, false);
        blocker.transform.position = new Vector3(BarX, 3.1f, 0f);
        blocker.AddComponent<BoxCollider>().size = new Vector3(0.4f, 3.9f, Z1 - Z0);
        Lamp(new Vector3(BarX, 2.6f, 0f), new Color(1f, 0.7f, 0.4f), 6f, 1f, true);
    }

    static void Ring()
    {
        // The west side stays open until both players can enter the ring.
        var area = RingArea;
        float xa = area.x0, xb = area.x1, za = area.z0, zb = area.z1;
        RingGate = new GameObject("Sparring Ring Barriers");
        RingGate.transform.SetParent(dyn, false);
        foreach (var p in new[] { new Vector3(xa, 0f, za), new Vector3(xa, 0f, zb), new Vector3(xb, 0f, za), new Vector3(xb, 0f, zb) })
        {
            Prim(PrimitiveType.Cylinder, p + Vector3.up * 0.7f, new Vector3(0.16f, 0.7f, 0.16f), "metal");
            Prim(PrimitiveType.Cube, p + Vector3.up * 0.85f, new Vector3(0.24f, 0.8f, 0.24f), p.x > 60f ? "c_red" : "carpet_blue");
        }
        foreach (float y in new[] { 0.5f, 0.85f, 1.2f })
        {
            Box(new Vector3((xa + xb) * 0.5f, y, za), new Vector3(xb - xa, 0.05f, 0.05f), "canopy_red", 0f);
            Box(new Vector3((xa + xb) * 0.5f, y, zb), new Vector3(xb - xa, 0.05f, 0.05f), "canopy_red", 0f);
            Box(new Vector3(xb, y, 0f), new Vector3(0.05f, 0.05f, zb - za), "canopy_red", 0f);
            LevelBuilder.TB(RingGate.transform, new Vector3(xa, y, 0f), new Vector3(0.05f, 0.05f, zb - za), "canopy_red", 0f);
        }
        // Tall invisible colliders preserve the low ropes and keep jumps inside the fight.
        foreach (float x in new[] { xa, xb })
        {
            var wall = RingGate.AddComponent<BoxCollider>();
            wall.center = new Vector3(x, 3f, 0f);
            wall.size = new Vector3(0.25f, 6f, area.D + 0.25f);
        }
        foreach (float z in new[] { za, zb })
        {
            var wall = RingGate.AddComponent<BoxCollider>();
            wall.center = new Vector3(RingCenter.x, 3f, z);
            wall.size = new Vector3(area.W + 0.25f, 6f, 0.25f);
        }
        RingGate.SetActive(false);
        // coach's corner: stool, bucket, towel
        Prim(PrimitiveType.Cylinder, new Vector3(55.4f, 0.3f, 3.6f), new Vector3(0.5f, 0.3f, 0.5f), "wood");
        Prim(PrimitiveType.Cylinder, new Vector3(54.6f, 0.2f, 4.2f), new Vector3(0.4f, 0.2f, 0.4f), "metal");
    }
}
