using UnityEngine;

// The mood of each chapter: light colours and fog, floating dust or embers in the air, and set pieces that make
// the place feel lived in (bunting and laundry over the market, smoke from chimneys, puddles under the lights).
public static class Atmosphere
{
    public static void Add(int chapter, Transform root)
    {
        if (GameAssets.I == null) return;
        Mood(chapter);
        if (chapter == 1) Market();
        else if (chapter == 2) Workshop();
        else if (chapter == 3) Station();
    }

    // ---------------------------------------------------------------- light and fog

    static void Mood(int chapter)
    {
        Light moon = null;
        foreach (var l in Object.FindObjectsOfType<Light>()) if (l.type == LightType.Directional) { moon = l; break; }
        Color amb, fog, moonCol; float moonI, fogStart, fogEnd;
        switch (chapter)
        {
            case 2: // workshop: sodium lamps and smog, warm amber
                amb = new Color(0.31f, 0.27f, 0.24f); fog = new Color(0.10f, 0.07f, 0.045f); moonCol = new Color(1f, 0.82f, 0.62f); moonI = 0.5f; fogStart = 30f; fogEnd = 120f; break;
            case 3: // station: cold blue night, neon
                amb = new Color(0.24f, 0.29f, 0.40f); fog = new Color(0.025f, 0.05f, 0.11f); moonCol = new Color(0.65f, 0.78f, 1f); moonI = 0.6f; fogStart = 40f; fogEnd = 150f; break;
            default: // market: dusk, violet sky and warm lanterns
                amb = new Color(0.36f, 0.30f, 0.38f); fog = new Color(0.12f, 0.07f, 0.12f); moonCol = new Color(0.85f, 0.78f, 1f); moonI = 0.62f; fogStart = 45f; fogEnd = 170f; break;
        }
        RenderSettings.ambientLight = amb;
        RenderSettings.fogColor = fog;
        RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd;
        if (moon != null) { moon.color = moonCol; moon.intensity = moonI; }
        var cam = Camera.main;
        if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = fog; }
    }

    // ---------------------------------------------------------------- floating motes over each room

    static void Motes(Vector3 center, Vector3 size, Color color, float rate, float rise, float pSize)
    {
        var ps = Life.Particles(Kit.Dyn, center, color, rate, 0.05f, pSize, 9f, -rise, 0f, 220);
        ps.transform.rotation = Quaternion.identity;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = size;
        var main = ps.main; main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.15f);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.3f; noise.scrollSpeed = 0.2f;
        main.prewarm = true;
    }

    static void RoomMotes(Color color, float rate, float rise, float size)
    {
        foreach (var r in new[] { LevelBuilder.A, LevelBuilder.C, LevelBuilder.E, LevelBuilder.Boss })
            Motes(new Vector3((r.x0 + r.x1) * 0.5f, 2.2f, (r.z0 + r.z1) * 0.5f), new Vector3(r.W, 3.5f, r.D), color, rate * r.W * r.D / 300f, rise, size);
    }

    // ---------------------------------------------------------------- market

    static readonly string[] Flag = { "c_red", "c_saffron", "c_green", "canopy_blue", "c_red", "c_bread" };

    // A string of little triangular flags between two points, sagging in the middle.
    static void Bunting(Vector3 from, Vector3 to, float sag)
    {
        int n = Mathf.Max(4, Mathf.RoundToInt(Vector3.Distance(from, to) / 0.55f));
        Vector3 prev = from;
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            Vector3 p = Vector3.Lerp(from, to, t) - Vector3.up * sag * 4f * t * (1f - t);
            if (i > 0)
            {
                Vector3 mid = (prev + p) * 0.5f, d = p - prev;
                Kit.Box(mid, new Vector3(0.02f, 0.02f, d.magnitude), "dark", 0f, false, Quaternion.LookRotation(d).eulerAngles);
            }
            if (i < n)
            {
                var flag = new GameObject("Flag").transform;
                flag.SetParent(Kit.Decor, false); flag.position = p;
                flag.rotation = Quaternion.LookRotation(to - from);
                Kit.Box(new Vector3(0f, -0.17f, 0.16f), new Vector3(0.015f, 0.3f, 0.26f), Flag[i % Flag.Length], 0f, false, new Vector3(0f, 0f, 0f), flag);
                var sw = flag.gameObject.AddComponent<Sway>(); sw.amount = 9f; sw.speed = 1.6f + (i % 3) * 0.3f;
            }
            prev = p;
        }
    }

    // A washing line with clothes hanging and moving in the breeze.
    static void Laundry(Vector3 from, Vector3 to)
    {
        Kit.Box((from + to) * 0.5f, new Vector3(0.015f, 0.015f, Vector3.Distance(from, to)), "dark", 0f, false, Quaternion.LookRotation(to - from).eulerAngles);
        string[] cloth = { "c_bread", "carpet_blue", "c_saffron", "c_green", "c_red" };
        int n = Mathf.FloorToInt(Vector3.Distance(from, to) / 0.9f);
        for (int i = 1; i < n; i++)
        {
            var p = Vector3.Lerp(from, to, i / (float)n) - Vector3.up * 0.15f;
            var c = new GameObject("Cloth").transform; c.SetParent(Kit.Decor, false); c.position = p;
            c.rotation = Quaternion.LookRotation(to - from);
            float h = 0.45f + (i % 3) * 0.15f;
            Kit.Box(new Vector3(0f, -h * 0.5f, 0f), new Vector3(0.02f, h, 0.6f), cloth[i % cloth.Length], 0f, false, default(Vector3), c);
            var sw = c.gameObject.AddComponent<Sway>(); sw.amount = 7f; sw.speed = 1.1f + (i % 4) * 0.2f;
        }
    }

    static void Market()
    {
        RoomMotes(new Color(1f, 0.85f, 0.55f, 0.55f), 14f, 0.01f, 0.06f);
        // festive flags across the gate, the square and the carpet yard (high, above the fights)
        Bunting(new Vector3(1f, 4.6f, -7f), new Vector3(17f, 4.6f, 7f), 0.6f);
        Bunting(new Vector3(17f, 4.6f, -7f), new Vector3(1f, 4.6f, 7f), 0.6f);
        Bunting(new Vector3(30.5f, 4.9f, -9f), new Vector3(57.5f, 4.9f, 9f), 0.8f);
        Bunting(new Vector3(57.5f, 4.9f, -9f), new Vector3(30.5f, 4.9f, 9f), 0.8f);
        Bunting(new Vector3(70.5f, 4.7f, -8f), new Vector3(91.5f, 4.7f, 6f), 0.7f);
        Bunting(new Vector3(66.5f, 5f, 16f), new Vector3(95.5f, 5f, 36.5f), 0.9f);
        Bunting(new Vector3(95.5f, 5f, 16f), new Vector3(66.5f, 5f, 36.5f), 0.9f);
        // washing lines over the alleys
        Laundry(new Vector3(19f, 3.9f, -3.2f), new Vector3(19f, 3.9f, 3.2f));
        Laundry(new Vector3(29f, 3.7f, -3.2f), new Vector3(29f, 3.7f, 3.2f));
        Laundry(new Vector3(59f, 3.9f, -3.2f), new Vector3(59f, 3.9f, 3.2f));
        Laundry(new Vector3(70f, 3.8f, 6.5f), new Vector3(70f, 3.8f, 14f));
        // incense smoke curling from the spice stall
        Life.Particles(Kit.Dyn, new Vector3(9f, 1.4f, 5.6f), new Color(0.9f, 0.9f, 0.95f, 0.25f), 3f, 0.25f, 0.35f, 4f, -0.03f, 8f, 30);
    }

    // ---------------------------------------------------------------- workshop

    static void Chimney(Vector3 top, Color smoke)
    {
        var ps = Life.Particles(Kit.Dyn, top, smoke, 5f, 1.2f, 2.2f, 7f, -0.05f, 10f, 60);
        var n = ps.noise; n.enabled = true; n.strength = 0.6f; n.frequency = 0.2f;
    }

    static void Puddle(Vector3 p, float w, float d, float yaw)
    {
        return;   // read as dark boards lying on the floor, not as water
#pragma warning disable 0162
        Kit.Box(p + new Vector3(0f, 0.012f, 0f), new Vector3(w, 0.01f, d), "glass", 0f, false, new Vector3(0f, yaw, 0f));
#pragma warning restore 0162
    }

    static void Workshop()
    {
        RoomMotes(new Color(1f, 0.55f, 0.2f, 0.85f), 6f, -0.05f, 0.05f);   // embers drifting up
        RoomMotes(new Color(0.75f, 0.7f, 0.65f, 0.3f), 8f, 0.0f, 0.12f);    // dust
        Chimney(new Vector3(10f, 15f, 53f), new Color(0.35f, 0.32f, 0.3f, 0.5f));
        Chimney(new Vector3(58f, 13f, 55f), new Color(0.35f, 0.32f, 0.3f, 0.5f));
        Chimney(new Vector3(80f, 18f, 70f), new Color(0.3f, 0.28f, 0.27f, 0.5f));
        Puddle(new Vector3(6f, 0f, 0.5f), 2.4f, 1.4f, 20f); Puddle(new Vector3(48f, 0f, -3f), 3f, 1.8f, -10f);
        Puddle(new Vector3(84f, 0f, 1f), 2.2f, 1.6f, 35f); Puddle(new Vector3(78f, 0f, 24f), 3.4f, 2f, 15f);
        // a neon "OPEN" glow by the garage sign
        Kit.Lamp(new Vector3(44f, 5.2f, 9.2f), new Color(1f, 0.25f, 0.2f), 9f, 1.6f, true);
    }

    // ---------------------------------------------------------------- station

    static void Station()
    {
        RoomMotes(new Color(0.7f, 0.85f, 1f, 0.4f), 10f, 0.01f, 0.05f);
        Chimney(new Vector3(20f, 22f, 72f), new Color(0.3f, 0.32f, 0.38f, 0.45f));
        Chimney(new Vector3(62f, 20f, 70f), new Color(0.3f, 0.32f, 0.38f, 0.45f));
        // rain puddles on the platforms reflecting the lamps, and neon tints
        Puddle(new Vector3(12f, 0f, -2f), 2.6f, 1.5f, 12f); Puddle(new Vector3(44f, 0f, 3f), 3.2f, 1.8f, -15f);
        Puddle(new Vector3(82f, 0f, 1.5f), 2.4f, 1.5f, 30f); Puddle(new Vector3(81f, 0f, 22f), 3.6f, 2.2f, 5f);
        Kit.Lamp(new Vector3(33f, 4.5f, 16.5f), new Color(0.3f, 0.6f, 1f), 12f, 1.8f);     // the blue station sign
        Kit.Lamp(new Vector3(74f, 3.4f, 5.2f), new Color(1f, 0.75f, 0.3f), 7f, 1.2f);       // departures board
    }
}
