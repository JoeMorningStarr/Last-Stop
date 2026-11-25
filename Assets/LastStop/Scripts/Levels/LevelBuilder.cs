using System.Collections.Generic;
using UnityEngine;

// Builds Chapter 1, the old market, at startup: rooms A-E, the passage and the boss court, two boarded-up secret yards.
// Layout follows the level map: wide A -> narrow B -> wide C -> narrow D -> wide E -> boss arena to the north.
// X runs east, Z runs north. The camera looks north, so anything that stands south of a walkable area is kept low.
public static class LevelBuilder
{
    public struct R
    {
        public float x0, z0, x1, z1;
        public R(float x0, float z0, float x1, float z1) { this.x0 = x0; this.z0 = z0; this.x1 = x1; this.z1 = z1; }
        public bool Contains(Vector3 p, float inset = 0f) { return p.x > x0 + inset && p.x < x1 - inset && p.z > z0 + inset && p.z < z1 - inset; }
        public Vector3 Center { get { return new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f); } }
        public float W { get { return x1 - x0; } }
        public float D { get { return z1 - z0; } }
    }

    public static readonly R A = new R(0, -7, 18, 7);
    public static readonly R B = new R(18, -3, 30, 3);
    public static readonly R C = new R(30, -9, 58, 9);
    public static readonly R D = new R(58, -3, 70, 3);
    public static readonly R E = new R(70, -8, 92, 6);
    public static readonly R Passage = new R(78, 6, 84, 15);
    public static readonly R Boss = new R(66, 15, 96, 37);
    public static readonly R Secret1 = new R(21, 4, 28, 9);     // behind boards on the north side of corridor B
    public static readonly R Door1 = new R(23, 3, 26, 4);
    public static readonly R Secret2 = new R(83, -14, 91, -9);  // behind boards on the south side of room E
    public static readonly R Door2 = new R(86, -9, 88, -8);
    static readonly R[] Walkable = { A, B, C, D, E, Passage, Boss, Secret1, Door1, Secret2, Door2 };

    public static readonly Vector3 FountainPos = new Vector3(44f, 0f, 0f);

    // Stalls that can spill their goods, and the two movement obstacles with their hint zones.
    public struct StallInfo { public Vector3 pos; public string goodsMat; public float lastSpill; }
    public static readonly List<StallInfo> Stalls = new List<StallInfo>();
    public static readonly R JumpHintZone = new R(21f, -3f, 26.3f, 3f);
    public static readonly R CrouchHintZone = new R(59.5f, -3f, 63.3f, 3f);
    public const float JumpBarrierX = 27f, CrouchBeamX = 64f;
    public const float FountainRadius = 2.3f;

    const int GX0 = -6, GX1 = 102, GZ0 = -20, GZ1 = 43;
    const float TallWall = 4.6f, LowWall = 0.9f;

    static GameAssets ga;
    static Transform decor;     // static scenery, merged into batches at the end
    static Transform dynamicRoot;
    static System.Random rng;

    // ------------------------------------------------------------------ mesh helpers

    // Box mesh whose texture repeats every 'tile' metres (tile <= 0 stretches the texture once over each face).
    static Mesh BoxMesh(Vector3 s, float tile)
    {
        Vector3 h = s * 0.5f;
        Vector3[] n = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
        Vector3[] u = { Vector3.left, Vector3.right, Vector3.forward, Vector3.back, Vector3.right, Vector3.right };
        Vector3[] v = { Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.forward, Vector3.back };
        var verts = new Vector3[24]; var norms = new Vector3[24]; var uvs = new Vector2[24]; var tris = new int[36];
        for (int f = 0; f < 6; f++)
        {
            float hn = Mathf.Abs(Vector3.Dot(n[f], h)), hu = Mathf.Abs(Vector3.Dot(u[f], h)), hv = Mathf.Abs(Vector3.Dot(v[f], h));
            Vector3 c = n[f] * hn;
            int i = f * 4;
            verts[i] = c - u[f] * hu - v[f] * hv;
            verts[i + 1] = c + u[f] * hu - v[f] * hv;
            verts[i + 2] = c + u[f] * hu + v[f] * hv;
            verts[i + 3] = c - u[f] * hu + v[f] * hv;
            float su = tile > 0f ? 2f * hu / tile : 1f, sv = tile > 0f ? 2f * hv / tile : 1f;
            uvs[i] = new Vector2(0f, 0f); uvs[i + 1] = new Vector2(su, 0f); uvs[i + 2] = new Vector2(su, sv); uvs[i + 3] = new Vector2(0f, sv);
            for (int k = 0; k < 4; k++) norms[i + k] = n[f];
            int t = f * 6;
            tris[t] = i; tris[t + 1] = i + 3; tris[t + 2] = i + 2; tris[t + 3] = i; tris[t + 4] = i + 2; tris[t + 5] = i + 1;
        }
        var m = new Mesh();
        m.vertices = verts; m.normals = norms; m.uv = uvs; m.triangles = tris;
        m.RecalculateBounds();
        return m;
    }

    static Material M(string name) { if (ga == null) ga = GameAssets.I; return ga != null ? ga.M(name) : null; }

    static Transform Node(string name, Transform parent, Vector3 pos, float yaw = 0f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return go.transform;
    }

    // Textured box. Position is the box centre, in the parent's space.
    public static GameObject TB(Transform parent, Vector3 pos, Vector3 size, string mat, float tile = 2f, bool col = false, Vector3 euler = default(Vector3))
    {
        var go = new GameObject("Box");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, tile);
        go.AddComponent<MeshRenderer>().sharedMaterial = M(mat);
        if (col) go.AddComponent<BoxCollider>().size = size;
        return go;
    }

    static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, string mat, Vector3 euler = default(Vector3))
    {
        var go = GameObject.CreatePrimitive(type);
        Kit.Kill(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = M(mat);
        return go;
    }

    // Upright cylinder standing on 'basePos'.
    static GameObject Cyl(Transform parent, Vector3 basePos, float radius, float height, string mat)
    {
        return Prim(PrimitiveType.Cylinder, parent, basePos + Vector3.up * height * 0.5f, new Vector3(radius * 2f, height * 0.5f, radius * 2f), mat);
    }

    static void Blocker(Vector3 center, Vector3 size)
    {
        var go = new GameObject("Blocker");
        go.transform.SetParent(dynamicRoot, false);
        go.transform.position = center;
        go.AddComponent<BoxCollider>().size = size;
    }

    static Light PointLight(Vector3 pos, Color color, float range, float intensity, bool flicker = true)
    {
        var go = new GameObject("Light");
        go.transform.SetParent(dynamicRoot, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point; l.color = color; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
        if (flicker) go.AddComponent<LightFlicker>();
        return l;
    }

    static float Rnd(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
    static string Pick(params string[] names) { return names[rng.Next(names.Length)]; }

    // ------------------------------------------------------------------ build

    public static Transform Build()
    {
        ga = GameAssets.I;
        rng = new System.Random(11);
        var root = new GameObject("Market").transform;
        decor = Node("Scenery", root, Vector3.zero);
        Stalls.Clear();
        dynamicRoot = Node("Dynamic", root, Vector3.zero);

        // one flat collider under everything
        var ground = new GameObject("GroundCollider");
        ground.transform.SetParent(dynamicRoot, false);
        ground.transform.position = new Vector3(48f, -0.5f, 10f);
        ground.AddComponent<BoxCollider>().size = new Vector3(160f, 1f, 110f);

        if (ga == null)
        {
            Debug.LogError("[LastStop] GameAssets not found. Run the menu Last Stop > Build Scene first.");
            return root;
        }

        TB(decor, new Vector3(48f, -0.35f, 10f), new Vector3(220f, 0.5f, 170f), "dark", 8f);
        Floors();
        Walls();
        Arches();
        RoomA();
        RoomB();
        RoomC();
        RoomD();
        RoomE();
        BossCourt();
        Secrets();
        Skyline();
        Obstacles();
        Wildlife();

        StaticBatchingUtility.Combine(decor.gameObject);
        return root;
    }

    static void Floors()
    {
        foreach (var r in Walkable)
        {
            bool boss = r.x0 == Boss.x0 && r.z0 == Boss.z0;
            TB(decor, new Vector3((r.x0 + r.x1) * 0.5f, -0.05f, (r.z0 + r.z1) * 0.5f), new Vector3(r.W, 0.1f, r.D), boss ? "floor_red" : "floor", 2f);
        }
    }

    // Walls come from a 1 m grid: every blocked cell that touches a walkable cell becomes wall.
    // A wall is tall only when nothing walkable lies within 7 m to its north, so walls never hide the fight.
    static void Walls()
    {
        int w = GX1 - GX0, d = GZ1 - GZ0;
        var walk = new bool[w, d];
        foreach (var r in Walkable)
            for (int i = Mathf.RoundToInt(r.x0) - GX0; i < Mathf.RoundToInt(r.x1) - GX0; i++)
                for (int j = Mathf.RoundToInt(r.z0) - GZ0; j < Mathf.RoundToInt(r.z1) - GZ0; j++)
                    if (i >= 0 && j >= 0 && i < w && j < d) walk[i, j] = true;

        var kind = new int[w, d]; // 0 none, 1 low, 2 tall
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
                float len = i - start, cx = GX0 + start + len * 0.5f, cz = GZ0 + j + 0.5f;
                float hgt = k == 2 ? TallWall : LowWall;
                TB(decor, new Vector3(cx, hgt * 0.5f, cz), new Vector3(len, hgt, 1f), k == 2 ? "wall" : "stone", 3f);
                TB(decor, new Vector3(cx, hgt + 0.1f, cz), new Vector3(len + 0.1f, 0.2f, 1.15f), "stone", 3f);
                Blocker(new Vector3(cx, 3f, cz), new Vector3(len, 6f, 1f));
            }
        }
    }

    // ------------------------------------------------------------------ props

    static void Lantern(Transform parent, Vector3 pos, bool red, bool realLight, float range = 10f, float intensity = 1.7f)
    {
        TB(parent, pos, new Vector3(0.26f, 0.34f, 0.26f), red ? "lantern_red" : "lantern", 0f);
        TB(parent, pos + Vector3.up * 0.22f, new Vector3(0.34f, 0.08f, 0.34f), "metal", 0f);
        TB(parent, pos - Vector3.up * 0.2f, new Vector3(0.2f, 0.06f, 0.2f), "metal", 0f);
        if (realLight)
        {
            Vector3 wp = parent.TransformPoint(pos);
            PointLight(wp, red ? new Color(1f, 0.22f, 0.15f) : new Color(1f, 0.74f, 0.42f), range, intensity);
        }
    }

    static void LanternPost(Vector3 pos, bool red = false, bool realLight = true, float armYaw = 0f)
    {
        var t = Node("LanternPost", decor, pos, armYaw);
        Cyl(t, Vector3.zero, 0.16f, 0.35f, "stone");
        Cyl(t, Vector3.zero, 0.06f, 3.3f, "metal");
        TB(t, new Vector3(0.3f, 3.25f, 0f), new Vector3(0.7f, 0.06f, 0.06f), "metal", 0f);
        Lantern(t, new Vector3(0.6f, 2.95f, 0f), red, realLight);
        Blocker(pos + Vector3.up * 1.5f, new Vector3(0.3f, 3f, 0.3f));
    }

    static void Bulbs(Vector3 a, Vector3 b, int count, float sag)
    {
        string[] cols = { "bulb_y", "bulb_r", "bulb_y", "bulb_g", "bulb_y", "bulb_b" };
        for (int i = 0; i <= count; i++)
        {
            float t = i / (float)count;
            Vector3 p = Vector3.Lerp(a, b, t); p.y -= Mathf.Sin(t * Mathf.PI) * sag;
            Prim(PrimitiveType.Sphere, decor, p, Vector3.one * 0.16f, cols[i % cols.Length]);
        }
        TB(decor, a + Vector3.down * (a.y - 0f) * 0.5f, new Vector3(0.07f, a.y, 0.07f), "metal", 0f);
        TB(decor, b + Vector3.down * (b.y - 0f) * 0.5f, new Vector3(0.07f, b.y, 0.07f), "metal", 0f);
    }

    // Market stall facing south (toward the camera). goods: 0 fruit, 1 spices, 2 pottery, 3 bread, 4 carpets
    static void Stall(Vector3 pos, string canopy, string sign, int goods, bool realLight)
    {
        var t = Node("Stall", decor, pos);
        string[] goodsMats = { "c_orange", "c_saffron", "terracotta", "c_bread", "carpet_red" };
        Stalls.Add(new StallInfo { pos = pos, goodsMat = goodsMats[Mathf.Clamp(goods, 0, 4)], lastSpill = -99f });
        if (sign == "sign_tea")
        {
            // a steaming teapot on the counter
            Cyl(t, new Vector3(0.9f, 1.05f, 0.1f), 0.16f, 0.26f, "metal");
            Prim(PrimitiveType.Sphere, t, new Vector3(0.9f, 1.36f, 0.1f), new Vector3(0.22f, 0.12f, 0.22f), "dome_gold");
            Life.Steam(dynamicRoot, pos + new Vector3(0.9f, 1.5f, 0.1f));
        }
        TB(t, new Vector3(0f, 0.5f, 0f), new Vector3(2.7f, 1.0f, 1.0f), "wood", 1.4f);
        Blocker(pos + new Vector3(0f, 1f, 0f), new Vector3(2.9f, 2f, 1.2f));
        float[] sx = { -1.5f, 1.5f }; float[] sz = { -0.95f, 0.75f };
        foreach (float x in sx) foreach (float z in sz) TB(t, new Vector3(x, 1.4f, z), new Vector3(0.1f, 2.8f, 0.1f), "wood", 1.4f);
        TB(t, new Vector3(0f, 2.78f, -0.2f), new Vector3(3.4f, 0.06f, 2.5f), canopy, 1.1f, false, new Vector3(-11f, 0f, 0f));
        TB(t, new Vector3(0f, 2.4f, -1.43f), new Vector3(3.4f, 0.26f, 0.05f), canopy, 1.1f);
        if (sign != null) TB(t, new Vector3(0f, 3.55f, 0.7f), new Vector3(2.6f, 0.65f, 0.08f), sign, 0f);
        Lantern(t, new Vector3(1.25f, 2.1f, -1.2f), false, realLight);

        for (int k = -1; k <= 1; k++)
        {
            float x = k * 0.86f;
            if (goods == 4)
            {
                string c = k == -1 ? "carpet_red" : (k == 0 ? "carpet_blue" : "carpet_green");
                Prim(PrimitiveType.Cylinder, t, new Vector3(x, 1.18f, 0f), new Vector3(0.34f, 0.45f, 0.34f), c, new Vector3(90f, 0f, 0f));
                continue;
            }
            TB(t, new Vector3(x, 1.05f, 0f), new Vector3(0.72f, 0.1f, 0.82f), "wood", 1.4f);
            if (goods != 1 && Props.Has("food__apple")) continue;   // real fruit, bread and pottery come from Dressing.StallGoods
            if (goods == 0)
            {
                string c = k == -1 ? "c_orange" : (k == 0 ? "c_red" : "c_green");
                for (int a = 0; a < 3; a++) for (int b = 0; b < 3; b++)
                    Prim(PrimitiveType.Sphere, t, new Vector3(x - 0.22f + a * 0.22f, 1.2f, -0.24f + b * 0.24f), Vector3.one * 0.21f, c);
                Prim(PrimitiveType.Sphere, t, new Vector3(x, 1.36f, 0f), Vector3.one * 0.21f, c);
            }
            else if (goods == 1)
            {
                string c = k == -1 ? "c_saffron" : (k == 0 ? "c_paprika" : "c_turmeric");
                Prim(PrimitiveType.Sphere, t, new Vector3(x, 1.12f, 0f), new Vector3(0.62f, 0.5f, 0.7f), c);
            }
            else if (goods == 2)
            {
                Cyl(t, new Vector3(x - 0.15f, 1.1f, 0.1f), 0.13f, 0.3f, "terracotta");
                Prim(PrimitiveType.Sphere, t, new Vector3(x + 0.15f, 1.28f, -0.1f), new Vector3(0.3f, 0.36f, 0.3f), "terracotta");
                Prim(PrimitiveType.Sphere, t, new Vector3(x - 0.15f, 1.46f, 0.1f), new Vector3(0.24f, 0.2f, 0.24f), "zellige_blue");
            }
            else
            {
                for (int a = 0; a < 3; a++)
                    Prim(PrimitiveType.Sphere, t, new Vector3(x, 1.14f + a * 0.09f, -0.2f + a * 0.2f), new Vector3(0.42f, 0.12f, 0.42f), "c_bread");
            }
        }
    }

    static readonly string[] RealPots = { "ph__ceramic_pot", "ph__brass_pot_01", "ph__planter_pot_clay", "ph__ceramic_vase_03", "ph__brass_pot_02", "ph__jug_01" };
    static readonly float[] RealPotH = { 0.37f, 0.29f, 0.24f, 0.41f, 0.11f, 0.21f };

    static void Pots(Vector3 pos, int count)
    {
        if (Props.Has("ph__ceramic_pot"))
        {
            // real clay vases and jugs in a loose row against the wall
            for (int i = 0; i < count; i++)
            {
                int k = (i + rng.Next(5)) % RealPots.Length;
                Vector3 p = pos + new Vector3(i * 0.62f - count * 0.31f, 0f, Rnd(-0.12f, 0.12f));
                if (Props.Has(RealPots[k])) Props.PlaceH(RealPots[k], p, Rnd(0f, 360f), RealPotH[k] * Rnd(0.95f, 1.1f), decor);
            }
            return;
        }
        for (int i = 0; i < count; i++)
        {
            Vector3 p = pos + new Vector3(Rnd(-0.7f, 0.7f), 0f, Rnd(-0.5f, 0.5f));
            float s = Rnd(0.35f, 0.6f);
            Prim(PrimitiveType.Sphere, decor, p + Vector3.up * s * 0.45f, new Vector3(s, s * 1.1f, s), Pick("terracotta", "terracotta", "zellige_blue"));
            Cyl(decor, p + Vector3.up * s * 0.85f, s * 0.2f, s * 0.3f, "terracotta");
        }
    }

    static void Sacks(Vector3 pos, int count)
    {
        string[] sp = { "c_saffron", "c_paprika", "c_turmeric", "c_green", "c_bread" };
        if (Props.Has("ph__wooden_bucket_01"))
        {
            // wooden tubs and wicker baskets, each heaped with its spice
            for (int i = 0; i < count; i++)
            {
                Vector3 p = pos + new Vector3(i * 0.62f - count * 0.31f, 0f, Rnd(-0.1f, 0.1f));
                bool tub = i % 2 == 0;
                if (tub) Props.PlaceH("ph__wooden_bucket_01", p, Rnd(0f, 360f), 0.5f, decor);
                else Props.PlaceFit("ph__wooden_crate_01", p, Rnd(-8f, 8f), new Vector3(0.55f, 0.35f, 0.55f), decor);
                float top = tub ? 0.47f : 0.33f;
                Prim(PrimitiveType.Sphere, decor, p + Vector3.up * top, new Vector3(0.42f, 0.2f, 0.42f), sp[(i + rng.Next(5)) % sp.Length]);
            }
            Blocker(pos + Vector3.up * 0.4f, new Vector3(count * 0.62f, 0.8f, 0.7f));
            return;
        }
        for (int i = 0; i < count; i++)
        {
            Vector3 p = pos + new Vector3(i * 0.62f - count * 0.31f, 0f, Rnd(-0.15f, 0.15f));
            Prim(PrimitiveType.Sphere, decor, p + Vector3.up * 0.3f, new Vector3(0.6f, 0.62f, 0.6f), "sack");
            Prim(PrimitiveType.Sphere, decor, p + Vector3.up * 0.5f, new Vector3(0.44f, 0.3f, 0.44f), sp[(i + rng.Next(5)) % sp.Length]);
        }
        Blocker(pos + Vector3.up * 0.4f, new Vector3(count * 0.62f, 0.8f, 0.7f));
    }

    static void Rug(Vector3 pos, string mat, float yaw, float w = 2f, float l = 4f)
    {
        TB(decor, pos + Vector3.up * 0.012f, new Vector3(w, 0.02f, l), mat, 0f, false, new Vector3(0f, yaw, 0f));
    }

    static void WallWindow(float x, float wallZ, float y = 2.9f) { TB(decor, new Vector3(x, y, wallZ - 0.03f), new Vector3(1.7f, 2.0f, 0.06f), "window", 0f); }
    static void WallCarpet(float x, float wallZ, string mat)
    {
        TB(decor, new Vector3(x, 3.95f, wallZ - 0.08f), new Vector3(1.7f, 0.08f, 0.08f), "wood", 0f);
        // hung from the rod, moving slightly in the breeze (not batched, so it can move)
        var pivot = Node("HangingCarpet", dynamicRoot, new Vector3(x, 3.9f, wallZ - 0.12f));
        TB(pivot, new Vector3(0f, -1.4f, 0f), new Vector3(1.4f, 2.8f, 0.06f), mat, 0f);
        var sw = pivot.gameObject.AddComponent<Sway>(); sw.amount = 2.5f; sw.speed = 1.1f;
    }
    static void WallBand(float x0, float x1, float wallZ) { TB(decor, new Vector3((x0 + x1) * 0.5f, 0.55f, wallZ - 0.02f), new Vector3(x1 - x0, 1.1f, 0.05f), "zellige_blue", 1.1f); }

    static void Palm(Vector3 pos, float h)
    {
        var t = Node("Palm", decor, pos, Rnd(0f, 360f));
        Cyl(t, Vector3.zero, 0.22f, h, "trunk");
        for (int i = 0; i < 7; i++)
            TB(t, new Vector3(0f, h, 0f), new Vector3(0.5f, 0.05f, 3.2f), "palm", 0f, false, new Vector3(-24f + (i % 2) * 10f, i * 51f, 0f)).transform.Translate(0f, 0f, 1.5f, Space.Self);
    }

    static void Arch(float x, float z0, float z1, bool lantern)
    {
        float mid = (z0 + z1) * 0.5f, span = z1 - z0;
        TB(decor, new Vector3(x, 2.2f, z0 + 0.3f), new Vector3(0.8f, 4.4f, 0.6f), "stone", 2f);
        TB(decor, new Vector3(x, 2.2f, z1 - 0.3f), new Vector3(0.8f, 4.4f, 0.6f), "stone", 2f);
        Blocker(new Vector3(x, 2f, z0 + 0.3f), new Vector3(0.8f, 4f, 0.6f));
        Blocker(new Vector3(x, 2f, z1 - 0.3f), new Vector3(0.8f, 4f, 0.6f));
        // pointed top: two sloping beams meeting in the middle
        float half = span * 0.5f, rise = 1.3f, len = Mathf.Sqrt(half * half + rise * rise), ang = Mathf.Atan2(rise, half) * Mathf.Rad2Deg;
        TB(decor, new Vector3(x, 4.4f + rise * 0.5f, mid - half * 0.5f), new Vector3(0.8f, 0.5f, len + 0.2f), "stone", 2f, false, new Vector3(-ang, 0f, 0f));
        TB(decor, new Vector3(x, 4.4f + rise * 0.5f, mid + half * 0.5f), new Vector3(0.8f, 0.5f, len + 0.2f), "stone", 2f, false, new Vector3(ang, 0f, 0f));
        TB(decor, new Vector3(x, 4.5f, mid), new Vector3(0.82f, 0.3f, span), "zellige_green", 1f);
        if (lantern)
        {
            TB(decor, new Vector3(x, 4.9f, mid), new Vector3(0.04f, 1.2f, 0.04f), "metal", 0f);
            Lantern(decor, new Vector3(x, 4.1f, mid), false, false);
        }
    }

    static void Arches()
    {
        Arch(18.5f, B.z0, B.z1, true);
        Arch(29.5f, B.z0, B.z1, true);
        Arch(58.5f, D.z0, D.z1, true);
        Arch(69.5f, D.z0, D.z1, true);
    }

    // ------------------------------------------------------------------ rooms

    static void RoomA()
    {
        float n = A.z1;
        TB(decor, new Vector3(9f, 5.3f, n + 0.3f), new Vector3(7f, 1.3f, 0.12f), "sign_market", 0f); // "The Old Market"
        Stall(new Vector3(4f, 0f, n - 1.3f), "canopy_red", "sign_fruit", 0, true);
        Stall(new Vector3(9f, 0f, n - 1.3f), "canopy_blue", "sign_spices", 1, false);
        Stall(new Vector3(14f, 0f, n - 1.3f), "canopy_green", "sign_bakery", 3, true);
        WallWindow(6.5f, n); WallWindow(11.5f, n); WallCarpet(16.6f, n, "carpet_red"); WallBand(0f, 18f, n);
        LanternPost(new Vector3(1.2f, 0f, -5.8f), false, true);
        LanternPost(new Vector3(16.8f, 0f, -5.8f), false, false, 180f);
        Sacks(new Vector3(5f, 0f, -6.3f), 4);
        Pots(new Vector3(11f, 0f, -6.2f), 5);
        Rug(new Vector3(9f, 0f, 0f), "carpet_red", 90f, 3f, 6f);
        Bulbs(new Vector3(2f, 4.4f, n - 0.2f), new Vector3(8f, 3.6f, A.z0 + 0.3f), 14, 0.7f);
        Bulbs(new Vector3(16f, 4.4f, n - 0.2f), new Vector3(10f, 3.6f, A.z0 + 0.3f), 14, 0.7f);
    }

    static void RoomB()
    {
        float n = B.z1;
        WallCarpet(19.8f, n, "carpet_blue"); WallCarpet(29f, n, "carpet_green"); WallWindow(21.6f, n, 3.2f); WallWindow(27.4f, n, 3.2f);
        // (the corridor floor is kept clear: it is the hazard lane)
        for (int i = 0; i < 3; i++)
            Bulbs(new Vector3(20f + i * 4f, 4.3f, n - 0.2f), new Vector3(22f + i * 4f, 3.4f, B.z0 + 0.3f), 9, 0.5f);
        PointLight(new Vector3(24f, 3.4f, 0f), new Color(1f, 0.74f, 0.42f), 9f, 1.4f);
    }

    static void RoomC()
    {
        float n = C.z1;
        string[] can = { "canopy_orange", "canopy_red", "canopy_blue", "canopy_green", "canopy_red" };
        string[] sig = { "sign_tea", "sign_fruit", "sign_carpets", "sign_spices", "sign_bakery" };
        int[] goods = { 2, 0, 4, 1, 3 };
        for (int i = 0; i < 5; i++)
        {
            float x = 34f + i * 5f;
            Stall(new Vector3(x, 0f, n - 1.3f), can[i], sig[i], goods[i], i == 1 || i == 3);
            if (i < 4) WallWindow(x + 2.5f, n, 3.0f);
        }
        WallCarpet(31.2f, n, "carpet_green"); WallCarpet(56.8f, n, "carpet_red"); WallBand(30f, 58f, n);

        // fountain: the landmark of the main square
        var f = Node("Fountain", decor, FountainPos);
        Cyl(f, Vector3.zero, 2.2f, 0.25f, "stone");
        Cyl(f, Vector3.zero, 2.0f, 0.7f, "zellige_blue");
        Cyl(f, new Vector3(0f, 0.6f, 0f), 1.75f, 0.14f, "water");
        Cyl(f, Vector3.zero, 0.28f, 1.7f, "stone");
        Prim(PrimitiveType.Sphere, f, new Vector3(0f, 1.75f, 0f), new Vector3(1.3f, 0.35f, 1.3f), "zellige_green");
        Prim(PrimitiveType.Sphere, f, new Vector3(0f, 2.0f, 0f), new Vector3(0.36f, 0.5f, 0.36f), "dome_gold");
        Blocker(FountainPos + Vector3.up, new Vector3(3.2f, 2f, 3.2f));
        Blocker(FountainPos + Vector3.up, new Vector3(4.2f, 2f, 1.8f));
        Blocker(FountainPos + Vector3.up, new Vector3(1.8f, 2f, 4.2f));
        PointLight(FountainPos + Vector3.up * 2.6f, new Color(0.55f, 0.8f, 1f), 9f, 1.1f, false);
        Life.FountainSpray(dynamicRoot, FountainPos + Vector3.up * 2.15f);

        LanternPost(new Vector3(31.5f, 0f, -7.8f)); LanternPost(new Vector3(56.5f, 0f, -7.8f), false, true, 180f);
        LanternPost(new Vector3(31.5f, 0f, 4.8f), false, false); LanternPost(new Vector3(56.5f, 0f, 4.8f), false, false, 180f);
        Rug(new Vector3(37f, 0f, -4.5f), "carpet_blue", 20f); Rug(new Vector3(51f, 0f, -4.5f), "carpet_green", -15f);
        Rug(new Vector3(40f, 0f, -5.5f), "carpet_red", 70f, 1.6f, 3f);
        Sacks(new Vector3(35f, 0f, -8.2f), 5); Sacks(new Vector3(53f, 0f, -8.2f), 4);
        Pots(new Vector3(44f, 0f, -8.2f), 6); Pots(new Vector3(48.5f, 0f, -8.3f), 3);
        Bulbs(new Vector3(33f, 4.4f, n - 0.2f), new Vector3(44f, 2.4f, 0f), 18, 0.5f);
        Bulbs(new Vector3(55f, 4.4f, n - 0.2f), new Vector3(44f, 2.4f, 0f), 18, 0.5f);
        Bulbs(new Vector3(33f, 3.8f, C.z0 + 0.3f), new Vector3(44f, 2.4f, 0f), 18, 0.5f);
        Bulbs(new Vector3(55f, 3.8f, C.z0 + 0.3f), new Vector3(44f, 2.4f, 0f), 18, 0.5f);
    }

    static void RoomD()
    {
        float n = D.z1;
        WallCarpet(59.6f, n, "carpet_red"); WallWindow(62f, n, 3.2f); WallCarpet(64.4f, n, "carpet_blue"); WallWindow(66.8f, n, 3.2f); WallCarpet(69f, n, "carpet_green");
        // (the corridor floor is kept clear: it is the hazard lane)
        for (int i = 0; i < 3; i++)
            Bulbs(new Vector3(60f + i * 4f, 4.3f, n - 0.2f), new Vector3(62f + i * 4f, 3.4f, D.z0 + 0.3f), 9, 0.5f);
        PointLight(new Vector3(64f, 3.4f, 0f), new Color(1f, 0.74f, 0.42f), 9f, 1.4f);
    }

    static void RoomE()
    {
        float n = E.z1;
        Stall(new Vector3(73.5f, 0f, n - 1.3f), "canopy_blue", "sign_carpets", 4, true);
        Stall(new Vector3(88.5f, 0f, n - 1.3f), "canopy_orange", "sign_tea", 2, true);
        WallWindow(76.5f, n); WallWindow(85.5f, n); WallCarpet(91f, n, "carpet_blue"); WallCarpet(71f, n, "carpet_red");
        WallBand(70f, 78f, n); WallBand(84f, 92f, n);
        LanternPost(new Vector3(71.2f, 0f, -6.8f)); LanternPost(new Vector3(90.8f, 0f, 4.5f), false, false, 180f);
        Rug(new Vector3(81f, 0f, -1f), "carpet_green", 90f, 3f, 6f);
        Sacks(new Vector3(75f, 0f, -7.3f), 4);
        Pots(new Vector3(80f, 0f, -7.2f), 5);
        Bulbs(new Vector3(72f, 4.4f, n - 0.2f), new Vector3(80f, 3.6f, E.z0 + 0.3f), 15, 0.7f);
        Bulbs(new Vector3(90f, 4.4f, n - 0.2f), new Vector3(82f, 3.6f, E.z0 + 0.3f), 15, 0.7f);
        // passage to the boss: red lanterns warn what is ahead
        LanternPost(new Vector3(78.5f, 0f, 8f), true, false); LanternPost(new Vector3(83.5f, 0f, 11f), true, true, 180f);
    }

    static void BossCourt()
    {
        float n = Boss.z1; Vector3 c = Boss.Center;
        Cyl(decor, new Vector3(c.x, 0.0f, c.z), 8.2f, 0.012f, "ring_red");
        Cyl(decor, new Vector3(c.x, 0.0f, c.z), 7.7f, 0.02f, "floor_red");
        Cyl(decor, new Vector3(c.x, 0.0f, c.z), 2.2f, 0.028f, "ring_red");
        Cyl(decor, new Vector3(c.x, 0.0f, c.z), 1.9f, 0.036f, "floor_red");
        for (int i = 0; i < 5; i++)
        {
            float x = Boss.x0 + 3.5f + i * 5.75f;
            TB(decor, new Vector3(x, 2.6f, n - 0.04f), new Vector3(1.7f, 3.4f, 0.06f), "banner", 0f);
            TB(decor, new Vector3(x, 4.35f, n - 0.1f), new Vector3(2.0f, 0.1f, 0.1f), "metal", 0f);
        }
        // the boss's platform at the back
        TB(decor, new Vector3(c.x, 0.2f, n - 2f), new Vector3(8f, 0.4f, 3f), "stone", 2f);
        Blocker(new Vector3(c.x, 1f, n - 2f), new Vector3(8f, 2f, 3f));
        TB(decor, new Vector3(c.x, 1.3f, n - 1.6f), new Vector3(2.0f, 1.8f, 1.2f), "wood", 1.4f);
        TB(decor, new Vector3(c.x, 2.6f, n - 1.1f), new Vector3(2.4f, 1.6f, 0.3f), "banner", 0f);
        for (int i = 0; i < 2; i++)
        {
            float x = c.x + (i == 0 ? -3f : 3f);
            Cyl(decor, new Vector3(x, 0.4f, n - 2.6f), 0.5f, 0.9f, "metal");
            Prim(PrimitiveType.Sphere, decor, new Vector3(x, 1.45f, n - 2.6f), new Vector3(0.8f, 0.6f, 0.8f), "lantern_red");
            PointLight(new Vector3(x, 2.4f, n - 3.2f), new Color(1f, 0.3f, 0.15f), 13f, 2.0f);
        }
        LanternPost(new Vector3(Boss.x0 + 1.2f, 0f, Boss.z0 + 1.5f), true, true);
        LanternPost(new Vector3(Boss.x1 - 1.2f, 0f, Boss.z0 + 1.5f), true, true, 180f);
        LanternPost(new Vector3(Boss.x0 + 1.2f, 0f, c.z), true, false);
        LanternPost(new Vector3(Boss.x1 - 1.2f, 0f, c.z), true, false, 180f);
        PointLight(new Vector3(c.x, 5f, c.z), new Color(1f, 0.25f, 0.2f), 16f, 1.3f, false);
    }

    static void Secrets()
    {
        // Secret 1: a carpet seller's back yard
        Rug(new Vector3(24.5f, 0f, 6.5f), "carpet_red", 90f, 3f, 5f);
        WallCarpet(22.5f, Secret1.z1, "carpet_blue"); WallCarpet(26.5f, Secret1.z1, "carpet_green");
        Pots(new Vector3(27f, 0f, 8f), 3);
        PointLight(new Vector3(24.5f, 2.6f, 6.5f), new Color(1f, 0.8f, 0.4f), 6f, 1.3f);
        // Secret 2: a spice store yard
        Sacks(new Vector3(84.6f, 0f, -13.2f), 3); Pots(new Vector3(90f, 0f, -13f), 4);
        Rug(new Vector3(87f, 0f, -11.5f), "carpet_green", 90f, 2.4f, 4f);
        PointLight(new Vector3(87f, 2.6f, -11.5f), new Color(1f, 0.8f, 0.4f), 6f, 1.3f);
    }

    // Roofs, domes and a minaret behind the north walls. Mostly seen from the menu camera.
    static void Skyline()
    {
        // nothing tall may stand south of the boss court, so the row stops at x = 65
        float[] xs = { 2f, 10f, 34f, 42f, 50f, 59.5f };
        float[] zs = { 11f, 12f, 13f, 14f, 13f, 7f };
        for (int i = 0; i < xs.Length; i++)
        {
            float h = Rnd(6.5f, 10f), w = i == 5 ? 5.5f : Rnd(6f, 8f);
            TB(decor, new Vector3(xs[i] + w * 0.5f, h * 0.5f, zs[i] + 3f), new Vector3(w, h, 6f), "wall_far", 4f);
            TB(decor, new Vector3(xs[i] + w * 0.5f, h - 1.6f, zs[i] - 0.03f), new Vector3(1.3f, 1.6f, 0.06f), "window", 0f);
            if (i % 2 == 0)
            {
                Prim(PrimitiveType.Sphere, decor, new Vector3(xs[i] + w * 0.5f, h, zs[i] + 3f), new Vector3(w * 0.7f, w * 0.6f, w * 0.7f), i % 4 == 0 ? "dome_gold" : "zellige_blue");
                Cyl(decor, new Vector3(xs[i] + w * 0.5f, h + w * 0.3f, zs[i] + 3f), 0.06f, 1.0f, "dome_gold");
            }
        }
        // minaret
        var m = Node("Minaret", decor, new Vector3(29f, 0f, 16f));
        Cyl(m, Vector3.zero, 1.3f, 15f, "wall_far");
        Cyl(m, new Vector3(0f, 12f, 0f), 1.9f, 0.4f, "stone");
        Cyl(m, new Vector3(0f, 15f, 0f), 1.0f, 3f, "wall_far");
        Prim(PrimitiveType.Sphere, m, new Vector3(0f, 18f, 0f), new Vector3(2.2f, 2.6f, 2.2f), "dome_gold");
        Cyl(m, new Vector3(0f, 19f, 0f), 0.05f, 1.4f, "dome_gold");
        TB(m, new Vector3(0f, 13.4f, -1.31f), new Vector3(0.8f, 1.4f, 0.06f), "window", 0f);
        Palm(new Vector3(20f, 0f, 12f), 7f); Palm(new Vector3(60f, 0f, 14f), 8f); Palm(new Vector3(17f, 0f, 14f), 6f);
        Prim(PrimitiveType.Sphere, decor, new Vector3(70f, 44f, 150f), Vector3.one * 13f, "moon");
    }

    // ------------------------------------------------------------------ movement obstacles

    static void Obstacles()
    {
        // Corridor B: an overturned cart and spilled sacks block the way. Jump over it (0.7 m high).
        float x = JumpBarrierX;
        var cart = Node("OverturnedCart", decor, new Vector3(x, 0f, 0f));
        TB(cart, new Vector3(0f, 0.32f, -0.6f), new Vector3(0.55f, 0.64f, 4.6f), "wood", 1.2f, false, new Vector3(0f, 0f, 8f));
        Cyl(cart, new Vector3(0.1f, 0.7f, -2.5f), 0.45f, 0.08f, "wood").transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Cyl(cart, new Vector3(0.1f, 0.7f, 1.3f), 0.45f, 0.08f, "wood").transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        for (int i = 0; i < 4; i++)
            Prim(PrimitiveType.Sphere, cart, new Vector3(Rnd(-0.2f, 0.2f), 0.3f, 2.0f + i * 0.28f), new Vector3(0.55f, 0.6f, 0.5f), "sack");
        for (int i = 0; i < 6; i++)
            Prim(PrimitiveType.Sphere, cart, new Vector3(Rnd(-0.9f, -0.4f), 0.1f, Rnd(-2.6f, 2.6f)), Vector3.one * 0.2f, i % 2 == 0 ? "c_orange" : "c_red");
        Blocker(new Vector3(x, 0.35f, 0f), new Vector3(0.6f, 0.7f, B.D));

        // Corridor D: a collapsed awning beam hangs low. Crouch under it (gap is 1.15 m).
        x = CrouchBeamX;
        TB(decor, new Vector3(x, 1.3f, 0f), new Vector3(0.35f, 0.3f, D.D + 0.6f), "wood", 1.2f);
        TB(decor, new Vector3(x + 0.6f, 2.6f, 0f), new Vector3(0.06f, 2.7f, D.D + 0.2f), "canopy_red", 1.1f, false, new Vector3(0f, 0f, -24f));
        TB(decor, new Vector3(x, 0.9f, D.z0 + 0.25f), new Vector3(0.2f, 1.8f, 0.2f), "wood", 1.2f, false, new Vector3(25f, 0f, 0f));
        Lantern(decor, new Vector3(x, 1.05f, D.z0 + 0.45f), false, false);
        var blocker = new GameObject("Beam");
        blocker.transform.SetParent(dynamicRoot, false);
        blocker.transform.position = new Vector3(x, 3.1f, 0f);
        blocker.AddComponent<BoxCollider>().size = new Vector3(0.4f, 3.9f, D.D);
    }

    static void Wildlife()
    {
        Bird.Flock(dynamicRoot, new Vector3(10f, 0f, -3.5f), 4);
        Bird.Flock(dynamicRoot, new Vector3(39f, 0f, -6f), 5);
        Bird.Flock(dynamicRoot, new Vector3(84f, 0f, -3f), 4);
        Cat.Create(dynamicRoot, new Vector3(6.5f, 0f, 4.6f), 180f, "cat_orange");
        Cat.Create(dynamicRoot, new Vector3(46.5f, 0f, -8.3f), 0f, "cat_grey");
        Cat.Create(dynamicRoot, new Vector3(77.5f, 0f, -7.4f), 20f, "cat_orange");
        Cat.Create(dynamicRoot, new Vector3(25.5f, 0f, 8.2f), 200f, "cat_grey"); // in the secret yard
    }

    // ------------------------------------------------------------------ gates and secrets (runtime objects)

    // A closable barricade. 'alongX' means the barricade runs east-west (it blocks north-south movement).
    public static GameObject MakeGate(Transform parent, Vector3 center, float length, bool alongX)
    {
        var gate = new GameObject("Gate");
        gate.transform.SetParent(parent, false);
        gate.transform.position = center;
        gate.transform.rotation = Quaternion.Euler(0f, alongX ? 90f : 0f, 0f);
        var bc = gate.AddComponent<BoxCollider>();
        bc.center = new Vector3(0f, 3f, 0f);
        bc.size = new Vector3(0.6f, 6f, length);
        ga = GameAssets.I;
        if (ga != null)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt(length / 1.5f));
            for (int i = 0; i < n; i++)
            {
                float z = -length * 0.5f + (i + 0.5f) * length / n;
                TB(gate.transform, new Vector3(0f, 0.55f, z), new Vector3(0.14f, 1.1f, 0.14f), "metal", 0f);
            }
            TB(gate.transform, new Vector3(0f, 0.95f, 0f), new Vector3(0.1f, 0.14f, length), "wood", 1.4f);
            TB(gate.transform, new Vector3(0f, 0.5f, 0f), new Vector3(0.1f, 0.14f, length), "wood", 1.4f);
            TB(gate.transform, new Vector3(0f, 1.3f, 0f), new Vector3(0.2f, 0.26f, 0.2f), "lantern_red", 0f);
        }
        gate.SetActive(false);
        return gate;
    }

    // The secret rooms are hidden inside closed buildings: a roofed block covers each room, and the way in is
    // a cracked piece of wall that looks like the rest of the building. Punch it down, walk in, and the roof
    // lifts away so you can see inside.
    public static void MakeSecretDoors(Transform parent, string wallMat = "wall", bool first = true, bool second = true)
    {
        if (first)
        {
            SecretWall(parent, new Vector3(24.5f, 0f, 3.5f), new Vector3(3f, 3f, 0.3f), wallMat, -1f);
            SecretCover.Create(parent, new R(20.6f, 3.65f, 28.4f, 9.4f), 3.3f, wallMat, Secret1, Door1);
        }
        if (second)
        {
            SecretWall(parent, new Vector3(87f, 0f, -8.5f), new Vector3(2f, 3f, 0.3f), wallMat, 1f);
            SecretCover.Create(parent, new R(82.6f, -14.4f, 91.4f, -8.65f), 3.3f, wallMat, Secret2, Door2);
        }
    }

    static void SecretWall(Transform parent, Vector3 groundPos, Vector3 size, string mat, float faceZ)
    {
        var b = Breakable.CreateBarrier(parent, groundPos, size, mat);
        // faint cracks: the only clue
        var t = b.transform;
        foreach (var c in new[] { new Vector4(-0.25f, 0.2f, 0.9f, 25f), new Vector4(0.1f, 0.05f, 0.7f, -40f), new Vector4(0.3f, -0.25f, 0.6f, 70f) })
        {
            var crack = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Kit.Kill(crack.GetComponent<Collider>());
            crack.transform.SetParent(t, false);
            crack.transform.localPosition = new Vector3(c.x * size.x * 0.5f, c.y * size.y, faceZ * (size.z * 0.5f + 0.01f));
            crack.transform.localScale = new Vector3(0.035f, c.z, 0.02f);
            crack.transform.localRotation = Quaternion.Euler(0f, 0f, c.w);
            crack.GetComponent<Renderer>().sharedMaterial = M("dark");
        }
    }
}

// Small candle-like flicker for lantern lights.
public class LightFlicker : MonoBehaviour
{
    Light l; float baseIntensity; float seed;
    void Awake() { l = GetComponent<Light>(); baseIntensity = l != null ? l.intensity : 1f; seed = Random.value * 100f; }
    void Update()
    {
        if (l == null) return;
        l.intensity = baseIntensity * (0.9f + 0.2f * Mathf.PerlinNoise(seed, Time.time * 3f));
    }
}
