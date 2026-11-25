using System.Collections.Generic;
using UnityEngine;

// Chapter 3: the central train station at night. Same room plan as the market, but rooms A-D open to the north
// onto a platform with two tracks: trains run past behind the fights, out of a tunnel at each end.
// A: entrance hall, B: underpass, C: main platform, D: service corridor, E: concourse, boss: the depot platform.
public static class StationLevel
{
    static readonly LevelBuilder.R A = LevelBuilder.A, B = LevelBuilder.B, C = LevelBuilder.C, D = LevelBuilder.D, E = LevelBuilder.E,
        Passage = LevelBuilder.Passage, Boss = LevelBuilder.Boss, S2 = LevelBuilder.Secret2, D2 = LevelBuilder.Door2;

    // platform strip between the rooms and the tracks (not walkable: a railing keeps fighters off it)
    static readonly LevelBuilder.R GapA = new LevelBuilder.R(-3, 7, 18, 10), GapB = new LevelBuilder.R(18, 3, 30, 10),
        GapC = new LevelBuilder.R(30, 9, 58, 10), GapD = new LevelBuilder.R(58, 3, 70, 10);
    public static readonly LevelBuilder.R Tracks = new LevelBuilder.R(-3, 10, 70, 17);
    public const float TrackZ1 = 12.1f, TrackZ2 = 15.1f, VisibleX0 = -3f, VisibleX1 = 66f;

    public static Transform Build()
    {
        var root = new GameObject("Station").transform;
        LevelBuilder.Stalls.Clear();
        Kit.Begin(root, 33);
        Kit.Ground(new Vector3(48f, 0f, 10f), new Vector3(170f, 1f, 120f));
        if (GameAssets.I == null) { Debug.LogError("[LastStop] GameAssets not found. Run Last Stop > Build Scene."); return root; }

        Kit.Box(new Vector3(48f, -0.36f, 10f), new Vector3(220f, 0.5f, 170f), "dark", 8f);
        var rooms = new[] { A, B, C, D, E, Passage, Boss, S2, D2 };
        Kit.Floors(rooms, r => r.x0 == Boss.x0 ? "platform" : (r.W < 13f ? "tiles_green" : "platform"));
        Kit.Floors(new[] { GapA, GapB, GapC, GapD }, r => "platform");
        Kit.Box(new Vector3((Tracks.x0 + Tracks.x1) * 0.5f, -0.25f, (Tracks.z0 + Tracks.z1) * 0.5f), new Vector3(Tracks.W + 24f, 0.1f, Tracks.D), "railbed", 3.5f);
        var wallRooms = new List<LevelBuilder.R>(rooms) { GapA, GapB, GapC, GapD, Tracks };
        Kit.Walls(wallRooms.ToArray(), -6, 102, -20, 50, "tiles_white", "tiles_green", "metal");

        Platform(); Tunnels(); Backdrop();
        HallA(); UnderpassB(); PlatformC(); CorridorD(); ConcourseE(); Depot(); Secret();
        Dressing.Station(root);

        var trains = new GameObject("Trains").AddComponent<TrainService>();
        trains.transform.SetParent(Kit.Dyn, false);
        Kit.Loop(new Vector3(40f, 2f, 10f), Sfx.Kind.AmbHum, 0.25f);
        return root;
    }

    // ---------------------------------------------------------------- platform edge, tunnels

    static void Platform()
    {
        // yellow safety line along the platform edge, a railing between the fight rooms and the platform
        Kit.Box(new Vector3((Tracks.x0 + Tracks.x1) * 0.5f, 0.01f, 9.75f), new Vector3(Tracks.W, 0.03f, 0.45f), "hazard", 1f);
        Kit.Box(new Vector3((Tracks.x0 + Tracks.x1) * 0.5f, -0.1f, 10.1f), new Vector3(Tracks.W, 0.3f, 0.25f), "metal", 0f);
        Railing(0f, 18f, A.z1); Railing(18f, 30f, B.z1); Railing(30f, 58f, C.z1 - 0.05f); Railing(58f, 70f, D.z1);
        Kit.Blocker(new Vector3(33.5f, 2f, 10.2f), new Vector3(Tracks.W + 4f, 4f, 0.4f)); // nobody falls onto the tracks
        // The platform strips beside the corridors are fenced off at both ends, so the only way on is
        // through the corridor (and its hazards), never round it along the platform.
        RailingZ(B.x0, B.z1, A.z1); RailingZ(B.x1, B.z1, C.z1); RailingZ(D.x0, D.z1, C.z1); RailingZ(D.x1, D.z1, E.z1);
        Kit.Blocker(new Vector3((GapB.x0 + GapB.x1) * 0.5f, 2f, (B.z1 + 0.3f + GapB.z1) * 0.5f), new Vector3(GapB.W, 4f, GapB.z1 - B.z1 - 0.3f));
        Kit.Blocker(new Vector3((GapD.x0 + GapD.x1) * 0.5f, 2f, (D.z1 + 0.3f + GapD.z1) * 0.5f), new Vector3(GapD.W, 4f, GapD.z1 - D.z1 - 0.3f));
        // rails (the Kenney track tiles replace these when they are available)
        if (!Props.Has("train__track"))
        foreach (float z in new[] { TrackZ1, TrackZ2 })
            foreach (float dz in new[] { -0.72f, 0.72f })
                Kit.Box(new Vector3((Tracks.x0 + Tracks.x1) * 0.5f, -0.12f, z + dz), new Vector3(Tracks.W + 24f, 0.12f, 0.1f), "metal", 0f);
    }

    static void Railing(float x0, float x1, float z)
    {
        Kit.Box(new Vector3((x0 + x1) * 0.5f, 1.0f, z), new Vector3(x1 - x0, 0.07f, 0.07f), "metal", 0f);
        Kit.Box(new Vector3((x0 + x1) * 0.5f, 0.55f, z), new Vector3(x1 - x0, 0.05f, 0.05f), "metal", 0f);
        for (float x = x0 + 0.5f; x < x1; x += 2f) Kit.Box(new Vector3(x, 0.5f, z), new Vector3(0.06f, 1.0f, 0.06f), "metal", 0f);
        Kit.Blocker(new Vector3((x0 + x1) * 0.5f, 2f, z + 0.25f), new Vector3(x1 - x0, 4f, 0.3f));
    }

    // a railing running along z (across the end of a platform strip), from z0 to z1 at x
    static void RailingZ(float x, float z0, float z1)
    {
        Kit.Box(new Vector3(x, 1.0f, (z0 + z1) * 0.5f), new Vector3(0.07f, 0.07f, z1 - z0), "metal", 0f);
        Kit.Box(new Vector3(x, 0.55f, (z0 + z1) * 0.5f), new Vector3(0.05f, 0.05f, z1 - z0), "metal", 0f);
        for (float z = z0 + 0.4f; z < z1; z += 1.6f) Kit.Box(new Vector3(x, 0.5f, z), new Vector3(0.06f, 1.0f, 0.06f), "metal", 0f);
        Kit.Blocker(new Vector3(x, 2f, (z0 + z1) * 0.5f), new Vector3(0.3f, 4f, z1 - z0));
    }

    static void Tunnels()
    {
        // solid tunnel buildings at both ends of the tracks hide the trains coming and going
        foreach (var x in new[] { -9f, 72f })
        {
            Kit.Box(new Vector3(x, 3.5f, 13.5f), new Vector3(12f, 7f, 8f), "brick", 3f);
            Kit.Box(new Vector3(x + (x < 0f ? 6.02f : -6.02f), 1.9f, TrackZ1), new Vector3(0.02f, 3.6f, 2.8f), "dark", 0f);
            Kit.Box(new Vector3(x + (x < 0f ? 6.02f : -6.02f), 1.9f, TrackZ2), new Vector3(0.02f, 3.6f, 2.8f), "dark", 0f);
            Kit.Box(new Vector3(x + (x < 0f ? 6.05f : -6.05f), 4.4f, 13.6f), new Vector3(0.05f, 0.6f, 6.5f), "metal", 0f);
            Kit.Lamp(new Vector3(x + (x < 0f ? 7f : -7f), 4.3f, 13.6f), new Color(1f, 0.35f, 0.25f), 6f, 1.2f, true);
        }
    }

    static void Backdrop()
    {
        // the far platform wall: big station sign, posters, clocks; a city skyline beyond
        // the station name stands on top of the platform canopy, where the camera can see it
        Kit.Box(new Vector3(33f, 8.3f, 16.9f), new Vector3(11f, 2.75f, 0.2f), "glow_sign_station", 0f);
        Kit.Box(new Vector3(29f, 6.75f, 16.95f), new Vector3(0.15f, 0.7f, 0.15f), "metal", 0f);
        Kit.Box(new Vector3(37f, 6.75f, 16.95f), new Vector3(0.15f, 0.7f, 0.15f), "metal", 0f);
        Kit.Box(new Vector3(8f, 2.4f, 17.45f), new Vector3(1.8f, 2.7f, 0.05f), "poster", 0f);
        Kit.Box(new Vector3(52f, 2.4f, 17.45f), new Vector3(1.8f, 2.7f, 0.05f), "poster_box", 0f);
        Kit.Box(new Vector3(20f, 2.4f, 17.45f), new Vector3(1.8f, 2.7f, 0.05f), "poster_box", 0f);
        for (int i = 0; i < 10; i++)
        {
            float x = -6f + i * 11f, h = 12f + (i * 17 % 7);
            Kit.Box(new Vector3(x, h * 0.5f, 56f + (i % 2) * 4f), new Vector3(9f, h, 8f), "wall_far", 3f);
            for (int w = 0; w < 4; w++) Kit.Box(new Vector3(x - 3f + w * 2f, h * 0.35f + (w % 2) * 2f, 51.9f + (i % 2) * 4f), new Vector3(1f, 1.2f, 0.05f), "window", 0f);
        }
        for (float x = 4f; x < 66f; x += 12f)
        {
            Kit.Box(new Vector3(x, 3.4f, 17.5f), new Vector3(0.3f, 6.8f, 0.3f), "metal", 0f);
            Kit.Lamp(new Vector3(x, 5.5f, 13.5f), new Color(0.85f, 0.95f, 1f), 14f, 1.4f, x > 50f);
            Kit.Box(new Vector3(x, 5.6f, 15f), new Vector3(0.2f, 0.1f, 5f), "metal", 0f);
            Kit.Box(new Vector3(x, 5.5f, 13.5f), new Vector3(0.5f, 0.12f, 1.6f), "bulb_b", 0f);
        }
    }

    // ---------------------------------------------------------------- rooms

    static void Bench(Vector3 p, float yaw)
    {
        if (Props.PlaceH("ph__modular_street_seating", p, yaw, 0.95f, null, true) != null) return;
        var t = new GameObject("Bench").transform; t.SetParent(Kit.Decor, false); t.position = p; t.rotation = Quaternion.Euler(0f, yaw, 0f);
        Kit.Box(new Vector3(0f, 0.45f, 0f), new Vector3(2.2f, 0.08f, 0.5f), "wood", 1f, false, default(Vector3), t);
        Kit.Box(new Vector3(0f, 0.8f, -0.22f), new Vector3(2.2f, 0.5f, 0.06f), "wood", 1f, false, default(Vector3), t);
        Kit.Box(new Vector3(-0.9f, 0.22f, 0f), new Vector3(0.08f, 0.44f, 0.45f), "metal", 0f, false, default(Vector3), t);
        Kit.Box(new Vector3(0.9f, 0.22f, 0f), new Vector3(0.08f, 0.44f, 0.45f), "metal", 0f, false, default(Vector3), t);
    }

    static void Pillar(Vector3 p, float h = 4.6f)
    {
        Kit.Box(p + Vector3.up * h * 0.5f, new Vector3(0.8f, h, 0.8f), "tiles_white", 1.2f, true);
        Kit.Box(p + Vector3.up * 0.6f, new Vector3(0.84f, 1.2f, 0.84f), "tiles_green", 1f);
    }

    static void HallA()
    {
        // entrance hall: ticket machines, turnstiles at the side, benches on the platform strip
        // ticket machines (real steel cabinets with a lit screen), else blue boxes
        foreach (float tx in new[] { 1.4f, 2.6f })
        {
            if (Props.PlaceH("ph__utility_box_02", new Vector3(tx, 0f, -6.35f), 180f, 1.6f, null, true) == null)
                Kit.Box(new Vector3(tx, 1f, -6.2f), new Vector3(0.9f, 2f, 0.6f), "car_blue", 0f, true);
        }
        Kit.Box(new Vector3(2f, 2.05f, -6.6f), new Vector3(2.2f, 0.4f, 0.05f), "glow_sign_exit", 0f);
        for (int i = 0; i < 4; i++) Kit.Box(new Vector3(9f + i * 1.4f, 0.5f, -6.4f), new Vector3(0.3f, 1f, 0.9f), "metal_panel", 0f, true);
        Bench(new Vector3(5f, 0f, 8.6f), 180f); Bench(new Vector3(13f, 0f, 8.6f), 180f);
        Kit.Box(new Vector3(17f, 2.6f, -6.95f), new Vector3(1.4f, 0.7f, 0.05f), "glow_sign_exit", 0f);
        Kit.Lamp(new Vector3(9f, 4f, 0f), new Color(0.9f, 0.95f, 1f), 14f, 1.4f);
    }

    static void UnderpassB()
    {
        // a luggage trolley and suitcases block the underpass (jump)
        float x = LevelBuilder.JumpBarrierX;
        Kit.Box(new Vector3(x, 0.25f, 0f), new Vector3(0.9f, 0.06f, 5.4f), "metal", 0f);
        string[] bags = { "survival__chest", "furniture__cardboardBoxClosed", "ph__cardboard_box_01", "survival__box" };
        for (int i = 0; i < 6; i++)
        {
            var lp = new Vector3(x + Kit.Rnd(-0.1f, 0.1f), 0.28f, -2.4f + i * 0.95f);
            if (!Props.Has(bags[i % bags.Length]) || Props.PlaceFit(bags[i % bags.Length], lp, Kit.Rnd(-12f, 12f), new Vector3(0.75f, 0.5f, 0.75f)) == null)
                Kit.Box(lp + Vector3.up * 0.22f, new Vector3(0.7f, 0.45f, 0.75f), i % 3 == 0 ? "car_red" : i % 3 == 1 ? "sack" : "car_teal", 0f, false, new Vector3(0f, Kit.Rnd(-12f, 12f), 0f));
        }
        Kit.Blocker(new Vector3(x, 0.35f, 0f), new Vector3(0.9f, 0.7f, B.D));
        Bench(new Vector3(22f, 0f, 6f), 180f);
        Kit.Lamp(new Vector3(24f, 3.6f, 0f), new Color(0.85f, 0.95f, 1f), 9f, 1.3f, true);
    }

    static void PlatformC()
    {
        // main platform: pillars along the railing, benches and signs on the platform strip, vending machine
        for (float x = 33f; x < 57f; x += 6f) Pillar(new Vector3(x, 0f, 9.45f), 5.4f);
        Bench(new Vector3(36f, 0f, -8.4f), 0f); Bench(new Vector3(51f, 0f, -8.4f), 0f);
        Kit.Box(new Vector3(57.2f, 1f, -8.3f), new Vector3(0.9f, 2f, 0.8f), "car_red", 0f, true);
        Kit.Box(new Vector3(57.2f, 1.3f, -7.88f), new Vector3(0.7f, 1f, 0.05f), "glass", 0f);
        Kit.Box(new Vector3(44f, 4.7f, 9.4f), new Vector3(3f, 0.9f, 0.2f), "glow_sign_station", 0f);
        Kit.Box(new Vector3(30.6f, 0.45f, 8.4f), new Vector3(0.5f, 0.9f, 0.5f), "tiles_green", 0f); // bin
    }

    static void CorridorD()
    {
        // service corridor: a security shutter stuck half down (crouch)
        float x = LevelBuilder.CrouchBeamX;
        if (Props.Has("factory__door-wide-half"))
            Props.PlaceFit("factory__door-wide-half", new Vector3(x, 1.2f, 0f), 90f, new Vector3(D.D + 0.4f, 2.6f, 0.25f));
        else
        {
            Kit.Box(new Vector3(x, 2.9f, 0f), new Vector3(0.18f, 3.4f, D.D + 0.4f), "corrugated", 1f);
            Kit.Box(new Vector3(x, 1.22f, 0f), new Vector3(0.24f, 0.12f, D.D + 0.4f), "hazard", 1f);
        }
        Kit.Blocker(new Vector3(x, 3.1f, 0f), new Vector3(0.4f, 3.9f, D.D));
        Kit.Lamp(new Vector3(61f, 3.4f, 0f), new Color(1f, 0.4f, 0.3f), 7f, 1.2f, true);
        Kit.Lamp(new Vector3(67.5f, 3.4f, 0f), new Color(0.85f, 0.95f, 1f), 8f, 1.2f);
    }

    static void ConcourseE()
    {
        // concourse: departures board, ticket office, benches, pillars
        Kit.Box(new Vector3(74f, 3.4f, 5.9f), new Vector3(4.5f, 1.4f, 0.15f), "dark", 0f);
        for (int r = 0; r < 4; r++) Kit.Box(new Vector3(74f, 3.85f - r * 0.3f, 5.8f), new Vector3(4.1f, 0.18f, 0.03f), r % 2 == 0 ? "bulb_y" : "pickup_points", 0f);
        Kit.Box(new Vector3(88.5f, 1.3f, 5.6f), new Vector3(5f, 2.6f, 0.8f), "car_blue", 0f, true);
        Kit.Box(new Vector3(88.5f, 1.6f, 5.15f), new Vector3(4.4f, 1f, 0.05f), "glass", 0f);
        Bench(new Vector3(76f, 0f, -7.2f), 0f); Bench(new Vector3(85f, 0f, -7.2f), 0f);
        Pillar(new Vector3(74f, 0f, -2f)); Pillar(new Vector3(88f, 0f, -2f));
        for (float x = 73f; x < 92f; x += 6.5f) Kit.Lamp(new Vector3(x, 4.2f, -1f), new Color(0.9f, 0.95f, 1f), 11f, 1.3f, x > 85f);
        Kit.Emitter(new Vector3(80f, 3f, 5f), Sfx.Kind.TrainHorn, 25f, 45f, 0.18f, 15f, 80f); // distant horns
    }

    static void Depot()
    {
        // the depot platform: a parked train along the back, a track bed under it, signal lights
        Kit.Box(new Vector3(81f, -0.08f, 34.5f), new Vector3(30f, 0.06f, 4.6f), "railbed", 3.5f);
        if (!Props.Has("train__train-carriage-container-blue"))
            for (int i = 0; i < 3; i++) TrainService.Car(Kit.Decor, new Vector3(70.5f + i * 10.4f, 0f, 34.5f), true);
        Kit.Blocker(new Vector3(81f, 2f, 33.6f), new Vector3(30f, 4f, 0.4f));
        foreach (var x in new[] { 67.5f, 94.5f })
        {
            Kit.Box(new Vector3(x, 1.8f, 31.5f), new Vector3(0.18f, 3.6f, 0.18f), "metal", 0f);
            Kit.Box(new Vector3(x, 3.7f, 31.5f), new Vector3(0.4f, 0.8f, 0.3f), "dark", 0f);
            Kit.Prim(PrimitiveType.Sphere, new Vector3(x, 3.9f, 31.33f), Vector3.one * 0.18f, "bulb_r");
            Kit.Lamp(new Vector3(x, 3.9f, 31f), new Color(1f, 0.25f, 0.2f), 6f, 1.4f, true);
        }
        Pillar(new Vector3(72f, 0f, 22f)); Pillar(new Vector3(90f, 0f, 22f));
        for (float x = 70f; x < 95f; x += 8f) Kit.Lamp(new Vector3(x, 5f, 25f), new Color(0.85f, 0.95f, 1f), 15f, 1.5f, x > 85f);
        Kit.Lamp(new Vector3(81f, 3.5f, 10.5f), new Color(1f, 0.6f, 0.4f), 8f, 1.2f, true);
    }

    static void Secret()
    {
        // lost-and-found room behind boards south of the concourse
        for (int i = 0; i < 5; i++) Kit.Box(new Vector3(84.5f + i * 1.1f, 0.35f, -13.4f), new Vector3(0.8f, 0.6f, 0.6f), i % 2 == 0 ? "car_red" : "sack", 0f);
        Kit.Lamp(new Vector3(87f, 2.6f, -11.5f), new Color(1f, 0.8f, 0.5f), 6f, 1.2f, true);
    }
}

// Runs trains along the two tracks: every so often a train comes out of one tunnel, runs past the platform
// with its horn and rumble, and disappears into the other.
public class TrainService : MonoBehaviour
{
    class Train { public Transform root; public List<Transform> cars = new List<Transform>(); public float speed; public float dir; public AudioSource rumble; }
    readonly List<Train> running = new List<Train>();
    float next;
    const float CarLen = 10f, Gap = 0.4f;

    void Start() { next = Time.time + 3f; }

    // One carriage: body, roof, lit windows on both sides, wheels. Pivot at its centre on the rails.
    public static Transform Car(Transform parent, Vector3 pos, bool parked)
    {
        var t = new GameObject("Carriage").transform;
        t.SetParent(parent, false); t.position = pos;
        Kit.Box(new Vector3(0f, 1.95f, 0f), new Vector3(CarLen, 3.1f, 2.9f), "train", 0f, false, default(Vector3), t);
        Kit.Box(new Vector3(0f, 3.6f, 0f), new Vector3(CarLen - 0.2f, 0.25f, 2.6f), "metal", 0f, false, default(Vector3), t);
        Kit.Box(new Vector3(0f, 2.35f, -1.46f), new Vector3(CarLen - 1.2f, 0.75f, 0.02f), "glow_trainwin", 0f, false, default(Vector3), t);
        Kit.Box(new Vector3(0f, 2.35f, 1.46f), new Vector3(CarLen - 1.2f, 0.75f, 0.02f), "glow_trainwin", 0f, false, default(Vector3), t);
        foreach (float x in new[] { -3.6f, 3.6f })
            Kit.Box(new Vector3(x, 0.3f, 0f), new Vector3(2.2f, 0.5f, 2.4f), "dark", 0f, false, default(Vector3), t);
        if (parked) Kit.Lamp(pos + new Vector3(0f, 2.3f, -2.2f), new Color(1f, 0.85f, 0.6f), 6f, 0.8f);
        return t;
    }

    void Spawn()
    {
        bool east = Random.value < 0.5f;
        float z = east ? StationLevel.TrackZ1 : StationLevel.TrackZ2;
        int count = Random.Range(3, 6);
        var tr = new Train { dir = east ? 1f : -1f, speed = Random.Range(14f, 20f) };
        tr.root = new GameObject("Train").transform;
        tr.root.SetParent(transform, false);
        float startX = east ? StationLevel.VisibleX0 - 8f : StationLevel.VisibleX1 + 8f;
        tr.root.position = new Vector3(startX, 0f, z);
        bool kenney = Props.Has("train__train-electric-subway-a");
        string[] kinds = { "subway", "city", "bullet", "double", "subway" };
        string kind = kinds[Random.Range(0, kinds.Length)];
        if (!Props.Has("train__train-electric-" + kind + "-a")) kind = "subway";
        // now and then a freight train on the far track: a diesel engine pulling wagons
        bool freight = !east && Props.Has("train__train-diesel-a") && Random.value < 0.4f;
        string[] wagons = { "train__train-carriage-tank", "train__train-carriage-coal", "train__train-carriage-lumber",
                            "train__train-carriage-container-blue", "train__train-carriage-container-red", "train__train-carriage-flatbed" };
        if (freight) count = Random.Range(4, 7);
        for (int i = 0; i < count; i++)
        {
            Vector3 at = tr.root.position + new Vector3(-tr.dir * i * (CarLen + Gap), 0f, 0f);
            Transform c;
            if (kenney)
            {
                // cab cars at both ends (the last one turned round), passenger cars between
                string n = i == 0 || i == count - 1 ? "a" : (i % 2 == 1 ? "b" : "c");
                float yaw = (i == count - 1 && count > 1) ? (tr.dir > 0f ? 180f : 0f) : (tr.dir > 0f ? 0f : 180f);
                string model = "train__train-electric-" + kind + "-" + n;
                Vector3 dims = new Vector3(CarLen, kind == "double" ? 4.3f : 3.6f, 2.9f);
                if (freight)
                {
                    model = i == 0 ? "train__train-diesel-a" : wagons[(i * 5 + count) % wagons.Length];
                    yaw = tr.dir > 0f ? 0f : 180f;
                    dims = new Vector3(CarLen, i == 0 ? 3.9f : 3.3f, 2.9f);
                }
                c = Props.Has(model) ? Props.PlaceFit(model, at, yaw, dims, tr.root) : Props.PlaceFit("train__train-electric-subway-b", at, yaw, new Vector3(CarLen, 3.6f, 2.9f), tr.root);
            }
            else
            {
                c = Car(tr.root, Vector3.zero, false);
                c.position = at;
            }
            tr.cars.Add(c);
        }
        // headlight on the lead car
        var hl = new GameObject("Headlight").AddComponent<Light>();
        hl.transform.SetParent(tr.root, false);
        hl.transform.localPosition = new Vector3(tr.dir * (CarLen * 0.5f + 0.5f), 1.5f, 0f); // root sits at the lead car
        hl.type = LightType.Point; hl.range = 12f; hl.intensity = 2.5f; hl.color = new Color(1f, 0.95f, 0.8f); hl.shadows = LightShadows.None;
        // rumble travels with the train; the horn sounds as it leaves the tunnel
        var clip = Sfx.Pick(Sfx.Kind.TrainPass);
        if (clip != null)
        {
            var src = tr.cars[Mathf.Min(1, tr.cars.Count - 1)].gameObject.AddComponent<AudioSource>();
            src.clip = clip; src.loop = true; src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 10f; src.maxDistance = 70f;
            src.dopplerLevel = 0.6f; src.volume = 0.75f * Controls.SfxVolume; src.time = Random.Range(2.5f, 4f); src.Play();
            tr.rumble = src;
        }
        Sfx.PlayAt(Sfx.Kind.TrainHorn, new Vector3(east ? StationLevel.VisibleX0 : StationLevel.VisibleX1, 3f, z), 0.7f, 12f, 80f, 0.03f);
        UpdateVisibility(tr);
        running.Add(tr);
    }

    void UpdateVisibility(Train tr)
    {
        foreach (var c in tr.cars)
        {
            float x = c.position.x;
            bool vis = x + CarLen * 0.5f > StationLevel.VisibleX0 - 0.5f && x - CarLen * 0.5f < StationLevel.VisibleX1 + 0.5f;
            foreach (var r in c.GetComponentsInChildren<Renderer>()) r.enabled = vis;
        }
    }

    void Update()
    {
        if (Time.time >= next && running.Count < 2)
        {
            Spawn();
            next = Time.time + Random.Range(9f, 18f);
        }
        for (int i = running.Count - 1; i >= 0; i--)
        {
            var tr = running[i];
            tr.root.position += Vector3.right * tr.dir * tr.speed * Time.deltaTime;
            UpdateVisibility(tr);
            float tail = tr.cars[tr.cars.Count - 1].position.x;
            bool gone = tr.dir > 0f ? tail - CarLen > StationLevel.VisibleX1 + 6f : tail + CarLen < StationLevel.VisibleX0 - 6f;
            if (tr.rumble != null)
            {
                float k = gone ? 0f : 1f;
                tr.rumble.volume = Mathf.MoveTowards(tr.rumble.volume, 0.75f * k * Controls.SfxVolume, Time.deltaTime);
            }
            if (gone) { Destroy(tr.root.gameObject); running.RemoveAt(i); }
        }
    }
}
