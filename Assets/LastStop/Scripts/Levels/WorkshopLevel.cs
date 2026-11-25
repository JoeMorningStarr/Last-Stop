using UnityEngine;

// Chapter 2: Dirgham's auto workshop. Same room plan as the market (A-E, passage, boss court, two secret rooms),
// dressed as a scrap yard, a garage hall with car lifts and welding, a paint corridor, a parts warehouse,
// and Dirgham's scrapyard with stacked wrecks and burning barrels.
public static class WorkshopLevel
{
    static readonly LevelBuilder.R A = LevelBuilder.A, B = LevelBuilder.B, C = LevelBuilder.C, D = LevelBuilder.D, E = LevelBuilder.E,
        Passage = LevelBuilder.Passage, Boss = LevelBuilder.Boss, S1 = LevelBuilder.Secret1, D1 = LevelBuilder.Door1,
        S2 = LevelBuilder.Secret2, D2 = LevelBuilder.Door2;

    static readonly string[] CarMats = { "car_red", "car_blue", "car_teal", "car_white", "car_yellow" };

    public static Transform Build()
    {
        var root = new GameObject("Workshop").transform;
        LevelBuilder.Stalls.Clear();
        Kit.Begin(root, 21);
        Kit.Ground(new Vector3(48f, 0f, 10f), new Vector3(170f, 1f, 120f));
        if (GameAssets.I == null) { Debug.LogError("[LastStop] GameAssets not found. Run Last Stop > Build Scene."); return root; }

        Kit.Box(new Vector3(48f, -0.36f, 10f), new Vector3(220f, 0.5f, 170f), "dark", 8f);
        var rooms = new[] { A, B, C, D, E, Passage, Boss, S1, D1, S2, D2 };
        Kit.Floors(rooms, r => r.x0 == Boss.x0 ? "grease" : (r.x0 == A.x0 ? "concrete" : (r.W < 13f ? "metal_panel" : "concrete")));
        Kit.Walls(rooms, -6, 102, -20, 43, "corrugated", "brick", "metal");
        Backdrop();
        YardA(); CorridorB(); GarageC(); CorridorD(); WarehouseE(); PassageAndBoss(); Secrets();
        Dressing.Workshop(root);
        return root;
    }

    // ---------------------------------------------------------------- pieces

    // A simple car: body, cabin, glass, four wheels, lights. Facing +x.
    public static Transform Car(Vector3 pos, float yaw, string paint, bool wrecked = false, Transform parent = null)
    {
        var real = Dressing.Car(pos, yaw, parent);
        if (real != null)
        {
            if (wrecked) real.rotation = Quaternion.Euler(Kit.Rnd(-4f, 4f), real.rotation.eulerAngles.y, Kit.Rnd(-7f, 7f));
            return real;
        }
        var t = new GameObject("Car").transform;
        t.SetParent(parent ?? Kit.Decor, false);
        t.position = pos; t.rotation = Quaternion.Euler(0f, yaw, 0f);
        Kit.Box(new Vector3(0f, 0.62f, 0f), new Vector3(4.2f, 0.7f, 1.8f), paint, 0f, false, default(Vector3), t);
        Kit.Box(new Vector3(-0.3f, 1.22f, 0f), new Vector3(2.2f, 0.6f, 1.6f), paint, 0f, false, default(Vector3), t);
        Kit.Box(new Vector3(-0.3f, 1.24f, 0f), new Vector3(2.0f, 0.5f, 1.64f), "glass", 0f, false, default(Vector3), t);
        foreach (var wp in new[] { new Vector3(1.35f, 0.33f, 0.86f), new Vector3(1.35f, 0.33f, -0.86f), new Vector3(-1.35f, 0.33f, 0.86f), new Vector3(-1.35f, 0.33f, -0.86f) })
        {
            if (wrecked && wp.x < 0f && wp.z > 0f) continue; // a missing wheel
            Kit.Prim(PrimitiveType.Cylinder, wp, new Vector3(0.66f, 0.12f, 0.66f), "tire", new Vector3(90f, 0f, 0f), t);
        }
        Kit.Box(new Vector3(2.11f, 0.7f, 0.55f), new Vector3(0.04f, 0.16f, 0.32f), "bulb_y", 0f, false, default(Vector3), t);
        Kit.Box(new Vector3(2.11f, 0.7f, -0.55f), new Vector3(0.04f, 0.16f, 0.32f), "bulb_y", 0f, false, default(Vector3), t);
        Kit.Box(new Vector3(-2.11f, 0.72f, 0f), new Vector3(0.04f, 0.14f, 1.4f), "bulb_r", 0f, false, default(Vector3), t);
        if (wrecked) { t.localRotation *= Quaternion.Euler(Kit.Rnd(-4f, 4f), 0f, Kit.Rnd(-6f, 6f)); }
        return t;
    }

    static void Barrel(Vector3 p, string mat = "rust", bool fire = false)
    {
        Kit.Cyl(p, 0.3f, 0.9f, mat);
        Kit.Prim(PrimitiveType.Cylinder, p + Vector3.up * 0.3f, new Vector3(0.62f, 0.02f, 0.62f), "dark");
        if (fire)
        {
            Life.Particles(Kit.Dyn, p + Vector3.up * 0.95f, new Color(1f, 0.55f, 0.15f), 26f, 1.4f, 0.28f, 0.7f, -0.4f, 12f);
            Life.Particles(Kit.Dyn, p + Vector3.up * 1.3f, new Color(0.25f, 0.22f, 0.2f, 0.5f), 6f, 1.0f, 0.6f, 2.2f, -0.15f, 10f);
            Kit.Lamp(p + Vector3.up * 1.4f, new Color(1f, 0.55f, 0.2f), 7f, 1.6f, true);
        }
    }

    static void TireStack(Vector3 p, int n)
    {
        for (int i = 0; i < n; i++)
            Kit.Prim(PrimitiveType.Cylinder, p + new Vector3(Kit.Rnd(-0.05f, 0.05f), 0.14f + i * 0.26f, Kit.Rnd(-0.05f, 0.05f)), new Vector3(0.8f, 0.12f, 0.8f), "tire");
    }

    static void Workbench(Vector3 p, float len)
    {
        Kit.Box(p + new Vector3(0f, 0.9f, 0f), new Vector3(len, 0.08f, 0.8f), "wood", 1f);
        Kit.Box(p + new Vector3(0f, 0.45f, 0f), new Vector3(len - 0.2f, 0.9f, 0.7f), "metal_panel", 1f);
        Kit.Box(p + new Vector3(0f, 2.0f, 0.4f), new Vector3(len, 1.6f, 0.06f), "pegboard", 0f);
        Kit.Box(p + new Vector3(-len * 0.3f, 1.05f, 0f), new Vector3(0.5f, 0.22f, 0.3f), "car_red", 0f);   // toolbox
        Kit.Prim(PrimitiveType.Cylinder, p + new Vector3(len * 0.25f, 1.0f, 0f), new Vector3(0.14f, 0.1f, 0.14f), "metal"); // vice
    }

    // A two-post car lift with a car that slowly rises and lowers.
    static void Lift(Vector3 p, string paint, float phase)
    {
        Kit.Box(p + new Vector3(0f, 1.6f, 1.2f), new Vector3(0.3f, 3.2f, 0.3f), "hazard", 1f);
        Kit.Box(p + new Vector3(0f, 1.6f, -1.2f), new Vector3(0.3f, 3.2f, 0.3f), "hazard", 1f);
        var car = Car(p, 0f, paint);
        var arm = Kit.Box(p + new Vector3(0f, 0.2f, 0f), new Vector3(3.6f, 0.08f, 2.6f), "metal", 0f);
        var bob = car.gameObject.AddComponent<LiftMotion>();
        bob.Init(arm.transform, phase);
        Kit.Blocker(p + new Vector3(0f, 1.5f, 0f), new Vector3(4.2f, 3f, 2.6f));
    }

    // Welding spot: sparks and a blue-white flicker in time with the hammer and grinder sounds.
    static void WeldSpot(Vector3 p)
    {
        var sparks = Life.Particles(Kit.Dyn, p, new Color(1f, 0.8f, 0.35f), 0f, 4f, 0.05f, 0.5f, 1.6f, 70f, 80);
        var l = Kit.Lamp(p + Vector3.up * 0.3f, new Color(0.6f, 0.8f, 1f), 6f, 0f);
        var flick = l.gameObject.AddComponent<WeldFlicker>();
        var e1 = Kit.Emitter(p, Sfx.Kind.AmbGrind, 5f, 11f, 0.45f, 6f, 40f);
        e1.onPlay = () => { flick.Burst(2.2f); };
        var e2 = Kit.Emitter(p, Sfx.Kind.AmbHammer, 1.2f, 3.5f, 0.55f, 6f, 40f);
        e2.onPlay = () => { sparks.Emit(18); flick.Burst(0.15f); };
        flick.sparks = sparks;
    }

    // ---------------------------------------------------------------- areas

    static void Backdrop()
    {
        // corrugated sheds and a water tower beyond the north walls, a big sign
        for (int i = 0; i < 9; i++)
        {
            float x = -2f + i * 12f, h = 7f + (i * 13 % 5);
            Kit.Box(new Vector3(x, h * 0.5f, 49f + (i % 2) * 3f), new Vector3(11f, h, 8f), i % 3 == 0 ? "brick" : "corrugated", 3f);
        }
        Kit.Cyl(new Vector3(40f, 0f, 30f), 0.25f, 9f, "metal");
        Kit.Cyl(new Vector3(40f, 9f, 30f), 2.2f, 3f, "rust");
        Kit.Box(new Vector3(44f, 6.2f, 10.2f), new Vector3(10f, 2.5f, 0.2f), "sign_garage", 0f);
        Kit.Lamp(new Vector3(44f, 5f, 8.5f), new Color(1f, 0.75f, 0.45f), 12f, 1.4f);
    }

    static void YardA()
    {
        // scrap yard: wrecks against the back fence, tire stacks, barrels, an oil puddle
        Car(new Vector3(5f, 0f, 5.2f), 8f, CarMats[3], true);
        Car(new Vector3(12.5f, 0f, 5.6f), -12f, CarMats[4], true);
        TireStack(new Vector3(9f, 0f, 6.2f), 4); TireStack(new Vector3(9.9f, 0f, 6.0f), 3);
        TireStack(new Vector3(1.2f, 0f, -6f), 3);
        Barrel(new Vector3(16.6f, 0f, 6.1f)); Barrel(new Vector3(17.2f, 0f, 5.3f), "car_blue");
        Barrel(new Vector3(0.9f, 0f, -1.5f), "rust", true);
        Kit.Box(new Vector3(7f, 0.01f, -2f), new Vector3(3.2f, 0.02f, 2.2f), "dark", 0f, false, new Vector3(0f, 25f, 0f));
        Kit.HangingLamp(new Vector3(9f, 4.2f, 0f), new Color(1f, 0.85f, 0.6f), 13f, 1.5f, true);
        Kit.Emitter(new Vector3(12f, 1f, 9f), Sfx.Kind.AmbMetal, 3f, 7f, 0.4f);
    }

    static void CorridorB()
    {
        // garage entrance: a pile of engine parts and tires blocks the way (jump), lit by a work lamp
        float x = LevelBuilder.JumpBarrierX;
        if (Props.Has("car__debris-drivetrain"))
        {
            // a real scrap pile: an engine block, oil drums lying in the way and old tyres
            Props.Place("car__debris-drivetrain", new Vector3(x, 0f, -1.4f), 80f, 1.3f);
            Props.Place("car__debris-bumper", new Vector3(x + 0.1f, 0f, 1.0f), 95f, 1.4f);
            foreach (float z in new[] { -2.6f, 0.0f, 2.4f })
                if (Props.PlaceH("ph__old_tyre", new Vector3(x + 0.05f, 0f, z), 90f + Kit.Rnd(-8f, 8f), 0.62f) == null)
                    Props.Place("car__debris-tire", new Vector3(x, 0f, z), Kit.Rnd(0f, 360f), 0.62f);
        }
        else
        {
            Kit.Box(new Vector3(x, 0.3f, -1.2f), new Vector3(0.9f, 0.6f, 1.2f), "metal_panel", 1f, false, new Vector3(0f, 12f, 0f));
            Kit.Box(new Vector3(x + 0.1f, 0.25f, 1.2f), new Vector3(0.8f, 0.5f, 1.4f), "rust", 1f, false, new Vector3(0f, -9f, 0f));
            for (int i = 0; i < 3; i++) Kit.Prim(PrimitiveType.Cylinder, new Vector3(x, 0.32f, -2.6f + i * 2.4f), new Vector3(0.62f, 0.1f, 0.62f), "tire", new Vector3(90f, 90f, 0f));
        }
        Kit.Blocker(new Vector3(x, 0.35f, 0f), new Vector3(0.9f, 0.7f, B.D));
        Kit.HangingLamp(new Vector3(23f, 3.8f, 0f), new Color(1f, 0.8f, 0.55f), 9f, 1.4f, true);
        Kit.Box(new Vector3(21f, 2.4f, B.z1 + 0.45f), new Vector3(1.6f, 0.8f, 0.05f), "hazard", 1f);
    }

    static void GarageC()
    {
        // two lifts, a car being worked on, benches along the back wall, a welding spot, a compressor
        Lift(new Vector3(36.5f, 0f, 5.2f), CarMats[0], 0f);
        Lift(new Vector3(52f, 0f, 5.2f), CarMats[1], 2.2f);
        var open = Car(new Vector3(44.5f, 0f, -6.6f), 180f, CarMats[2]);
        Kit.Box(new Vector3(42.4f, 1.25f, -6.6f), new Vector3(0.05f, 0.9f, 1.6f), CarMats[2], 0f, false, new Vector3(0f, 0f, -55f)); // open bonnet
        Kit.Blocker(new Vector3(44.5f, 1f, -6.6f), new Vector3(4.4f, 2f, 2f));
        Workbench(new Vector3(42f, 0f, 8.3f), 5f);
        Workbench(new Vector3(36f, 0f, -8.2f), 2.6f);
        WeldSpot(new Vector3(47.2f, 1.0f, 7.9f));
        Kit.Box(new Vector3(56.9f, 0.6f, 7.7f), new Vector3(1f, 1.2f, 0.7f), "car_red", 1f, true);            // compressor
        Kit.Cyl(new Vector3(56.9f, 1.2f, 7.7f), 0.28f, 0.7f, "metal");
        TireStack(new Vector3(57.1f, 0f, -8.2f), 5); TireStack(new Vector3(56.1f, 0f, -8.3f), 3);
        Barrel(new Vector3(30.8f, 0f, 8.2f)); Barrel(new Vector3(31.5f, 0f, 8.5f), "car_blue");
        for (float x = 34f; x < 57f; x += 7.5f) Kit.HangingLamp(new Vector3(x, 4.6f, 0f), new Color(1f, 0.92f, 0.78f), 14f, 1.5f, x > 48f);
        Kit.Emitter(new Vector3(33f, 1f, 8f), Sfx.Kind.AmbMetal, 4f, 9f, 0.45f);
        Kit.Emitter(new Vector3(55f, 1f, -8f), Sfx.Kind.AmbSaw, 9f, 18f, 0.35f);
    }

    static void CorridorD()
    {
        // paint corridor: a jammed roll-up shutter hangs low (crouch under it)
        float x = LevelBuilder.CrouchBeamX;
        if (Props.Has("factory__door-wide-half"))
            Props.PlaceFit("factory__door-wide-half", new Vector3(x, 1.2f, 0f), 90f, new Vector3(D.D + 0.4f, 2.6f, 0.25f));
        else
        {
            Kit.Box(new Vector3(x, 2.9f, 0f), new Vector3(0.18f, 3.4f, D.D + 0.4f), "corrugated", 1f);
            Kit.Box(new Vector3(x, 1.22f, 0f), new Vector3(0.24f, 0.12f, D.D + 0.4f), "hazard", 1f);
        }
        var blocker = Kit.Blocker(new Vector3(x, 3.1f, 0f), new Vector3(0.4f, 3.9f, D.D));
        blocker.name = "Shutter";
        Kit.Box(new Vector3(61f, 1.6f, D.z1 + 0.45f), new Vector3(2.2f, 1.6f, 0.05f), "poster_box", 0f);
        Kit.HangingLamp(new Vector3(67f, 3.8f, 0f), new Color(0.9f, 1f, 0.9f), 9f, 1.3f, true);
        Kit.Cyl(new Vector3(68.8f, 0f, 2.4f), 0.22f, 0.5f, "car_teal");   // paint cans
        Kit.Cyl(new Vector3(69.3f, 0f, 2.5f), 0.22f, 0.5f, "car_red");
    }

    static void WarehouseE()
    {
        // parts shelves along the back wall, a forklift, an engine on a hoist
        for (float x = 71.5f; x < 91f; x += 4.2f)
        {
            if (x > 76f && x < 85f) continue; // passage door
            for (int lvl = 0; lvl < 3; lvl++)
            {
                Kit.Box(new Vector3(x + 1.6f, 0.15f + lvl * 1.2f, 5.4f), new Vector3(3.6f, 0.08f, 1f), "metal", 0f);
                for (int k = 0; k < 3; k++)
                {
                    var bp = new Vector3(x + 0.6f + k * 1.1f, 0.19f + lvl * 1.2f, 5.4f);
                    string[] boxes = { "factory__box-small", "furniture__cardboardBoxClosed", "survival__box", "ph__cardboard_box_01" };
                    string bn = boxes[(k + lvl * 2 + Mathf.RoundToInt(x)) % boxes.Length];
                    if (Props.Has(bn)) Props.PlaceFit(bn, bp, Kit.Rnd(-6f, 6f), new Vector3(0.8f, 0.62f, 0.7f));
                    else Kit.Box(bp + Vector3.up * 0.31f, new Vector3(0.8f, 0.6f, 0.7f), k % 2 == 0 ? "wood" : "sack", 1f);
                }
            }
            Kit.Box(new Vector3(x - 0.2f, 1.8f, 5.4f), new Vector3(0.1f, 3.6f, 1f), "hazard", 1f);
        }
        // forklift
        var fx = new Vector3(85.8f, 0f, -5.6f);
        if (Props.Has("factory__box-wide"))
        {
            // pallets of stock waiting to be shelved
            Props.PlaceFit("factory__box-wide", fx + new Vector3(-0.6f, 0f, 0f), 0f, new Vector3(1.2f, 0.8f, 1.1f));
            Props.PlaceFit("factory__box-wide", fx + new Vector3(0.7f, 0f, 0f), 4f, new Vector3(1.2f, 0.8f, 1.1f));
            Props.PlaceFit("factory__box-large", fx + new Vector3(-0.5f, 0.8f, 0f), -6f, new Vector3(0.8f, 0.75f, 0.8f));
            Props.PlaceH("ph__cardboard_box_01", fx + new Vector3(0.7f, 0.8f, 0.1f), 12f, 0.5f);
        }
        else
        {
            Kit.Box(fx + new Vector3(0f, 0.7f, 0f), new Vector3(2f, 1f, 1.2f), "car_yellow", 0f);
            Kit.Box(fx + new Vector3(-0.4f, 1.7f, 0f), new Vector3(1f, 1f, 1.1f), "glass", 0f);
            Kit.Box(fx + new Vector3(1.2f, 1.4f, 0f), new Vector3(0.1f, 2.6f, 1f), "metal", 0f);
            Kit.Box(fx + new Vector3(1.6f, 0.15f, 0f), new Vector3(0.9f, 0.06f, 0.9f), "metal", 0f);
        }
        Kit.Blocker(fx + new Vector3(0.2f, 1f, 0f), new Vector3(2.6f, 2f, 1.3f));
        for (float x = 73f; x < 92f; x += 6.5f) Kit.HangingLamp(new Vector3(x, 4.4f, -1f), new Color(1f, 0.9f, 0.7f), 12f, 1.4f, x > 85f);
        Kit.Emitter(new Vector3(90f, 1f, 4f), Sfx.Kind.AmbMetal, 5f, 10f, 0.35f);
    }

    static void PassageAndBoss()
    {
        Kit.HangingLamp(new Vector3(81f, 3.8f, 11f), new Color(1f, 0.6f, 0.35f), 9f, 1.2f, true);
        // Dirgham's scrapyard: stacked wrecks around the edges, a crane, burning barrels, floodlights
        int n = 0;
        foreach (var p in new[] { new Vector3(69f, 0f, 35f), new Vector3(75f, 0f, 35.4f), new Vector3(87f, 0f, 35.2f), new Vector3(93f, 0f, 34.8f) })
        {
            for (int k = 0; k < 3; k++)
            {
                // flattened wrecks stacked three high (real car models squashed, else coloured slabs)
                var real = Dressing.Car(p + new Vector3(Kit.Rnd(-0.3f, 0.3f), k * 0.9f, 0f), Kit.Rnd(-8f, 8f), null);
                if (real != null)
                {
                    real.localScale = new Vector3(real.localScale.x, real.localScale.y * 0.6f, real.localScale.z);
                    real.rotation = Quaternion.Euler(0f, real.rotation.eulerAngles.y, Kit.Rnd(-3f, 3f));
                    continue;
                }
                Kit.Box(p + new Vector3(Kit.Rnd(-0.3f, 0.3f), 0.45f + k * 0.9f, 0f), new Vector3(4f, 0.9f, 1.9f), CarMats[(n + k) % CarMats.Length], 0f, false,
                    new Vector3(0f, Kit.Rnd(-8f, 8f), Kit.Rnd(-3f, 3f)));
            }
            n++;
        }
        Car(new Vector3(69f, 0f, 21.5f), 75f, CarMats[2], true);
        Car(new Vector3(94f, 0f, 22f), -100f, CarMats[0], true);
        Kit.Blocker(new Vector3(69f, 1f, 21.5f), new Vector3(2.2f, 2f, 4.4f));
        Kit.Blocker(new Vector3(94f, 1f, 22f), new Vector3(2.2f, 2f, 4.4f));
        // crane with a swinging hook
        Kit.Box(new Vector3(81f, 5f, 39f), new Vector3(0.8f, 10f, 0.8f), "hazard", 1f);
        Kit.Box(new Vector3(81f, 10.2f, 33f), new Vector3(0.5f, 0.5f, 13f), "hazard", 1f);
        var hook = new GameObject("CraneHook").transform;
        hook.SetParent(Kit.Dyn, false); hook.position = new Vector3(81f, 10f, 29f);
        Kit.Box(new Vector3(0f, -2.5f, 0f), new Vector3(0.04f, 5f, 0.04f), "dark", 0f, false, default(Vector3), hook);
        Kit.Box(new Vector3(0f, -5.1f, 0f), new Vector3(0.5f, 0.3f, 0.3f), "metal", 0f, false, default(Vector3), hook);
        hook.gameObject.AddComponent<Sway>();
        Barrel(new Vector3(67.5f, 0f, 30f), "rust", true); Barrel(new Vector3(95f, 0f, 30f), "rust", true); Barrel(new Vector3(80f, 0f, 16f), "rust", true);
        foreach (var x in new[] { 67f, 95f })
        {
            Kit.Box(new Vector3(x, 3f, 36.5f), new Vector3(0.2f, 6f, 0.2f), "metal", 0f);
            Kit.Box(new Vector3(x, 6.1f, 36.2f), new Vector3(1.2f, 0.6f, 0.4f), "bulb_y", 0f);
            Kit.Lamp(new Vector3(x, 5.6f, 33f), new Color(1f, 0.95f, 0.8f), 24f, 2f);
        }
        Kit.Emitter(new Vector3(70f, 1f, 36f), Sfx.Kind.AmbMetal, 4f, 9f, 0.4f);
    }

    static void Secrets()
    {
        // tool store behind boards, and a back office
        Workbench(new Vector3(24.5f, 0f, 8.2f), 4f);
        Kit.Box(new Vector3(87f, 1.2f, -13.6f), new Vector3(3f, 2.4f, 0.1f), "pegboard", 0f);
        Kit.Lamp(new Vector3(24.5f, 2.6f, 6.5f), new Color(1f, 0.8f, 0.5f), 6f, 1.2f, true);
        Kit.Lamp(new Vector3(87f, 2.6f, -11.5f), new Color(1f, 0.8f, 0.5f), 6f, 1.2f, true);
    }
}

// Car lift: the car (and the lift arms) go up, wait, and come down again.
public class LiftMotion : MonoBehaviour
{
    Transform arm; float phase; Vector3 carBase, armBase;
    public void Init(Transform armT, float ph) { arm = armT; phase = ph; carBase = transform.position; armBase = arm.position; }
    void Update()
    {
        float t = (Time.time * 0.12f + phase) % 1f;
        float h = t < 0.35f ? Mathf.SmoothStep(0f, 1.4f, t / 0.35f) : t < 0.6f ? 1.4f : t < 0.95f ? Mathf.SmoothStep(1.4f, 0f, (t - 0.6f) / 0.35f) : 0f;
        transform.position = carBase + Vector3.up * h;
        if (arm != null) arm.position = armBase + Vector3.up * h;
    }
}

// Light that flashes blue-white while someone welds.
public class WeldFlicker : MonoBehaviour
{
    public ParticleSystem sparks;
    Light l; float until;
    void Awake() { l = GetComponent<Light>(); }
    public void Burst(float seconds) { until = Mathf.Max(until, Time.time + seconds); }
    void Update()
    {
        if (l == null) return;
        bool on = Time.time < until;
        l.intensity = on ? Random.Range(0.8f, 3.2f) : Mathf.MoveTowards(l.intensity, 0f, Time.deltaTime * 8f);
        if (on && sparks != null && Random.value < 0.5f) sparks.Emit(3);
    }
}
