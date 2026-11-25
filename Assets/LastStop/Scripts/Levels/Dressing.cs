using UnityEngine;

// Extra set dressing with the Kenney models (food on the market stalls, real cars and tools in the workshop,
// furniture and city buildings). Everything here is decoration: if the models are missing nothing breaks.
public static class Dressing
{
    static readonly string[] Fruit = { "food__apple", "food__orange", "food__pear", "food__lemon", "food__tomato", "food__paprika", "food__eggplant", "food__onion" };
    static readonly string[] Veg = { "food__carrot", "food__cabbage", "food__cauliflower", "food__leek", "food__corn", "food__mushroom", "food__pumpkin" };
    static readonly string[] Bread = { "food__bread", "food__loaf-round", "food__croissant", "food__loaf-baguette", "food__bread" };
    static readonly string[] Pottery = { "food__tajine", "food__pot-stew", "food__plate-deep", "food__bowl", "food__cup-tea", "food__mortar-pestle" };
    static readonly string[] Spice = { "food__mortar-pestle", "food__honey", "food__bag", "food__cheese", "food__coconut" };

    // Poly Haven CC0 scanned props (Art/Real, named "ph__<model>"), placed at their real height in metres.
    // Falls back to a Kenney model when the realistic one is missing.
    public static Transform Real(string model, Vector3 p, float yaw, float height, bool collider = false, string fallback = null, float fallbackSize = 1f)
    {
        var t = Props.PlaceH("ph__" + model, p, yaw, height, null, collider);
        if (t == null && fallback != null) t = Props.Place(fallback, p, yaw, fallbackSize, null, collider);
        return t;
    }

    // Two thin cables from the top of a hanging object up to the ceiling or roof beam above it,
    // so screens, pipes and signs read as hung, not floating.
    public static void Hang(Transform t, float ceilY, string mat = "dark")
    {
        if (t == null) return;
        Bounds b = BoundsOf(t);
        float len = ceilY - b.max.y;
        if (len <= 0.05f) return;
        bool alongX = b.size.x >= b.size.z;
        float off = (alongX ? b.size.x : b.size.z) * 0.35f;
        foreach (float s in new[] { -off, off })
        {
            Vector3 p = new Vector3(b.center.x + (alongX ? s : 0f), b.max.y + len * 0.5f, b.center.z + (alongX ? 0f : s));
            Kit.Box(p, new Vector3(0.025f, len, 0.025f), mat, 0f);
        }
    }

    // ------------------------------------------------------------------ market

    public static void Market(Transform root)
    {
        Kit.Begin(root, 41);
        if (!Props.Has("food__apple")) return;
        // goods along the front edge of every stall counter (kinds match LevelBuilder: 0 fruit, 1 spices, 2 pottery, 3 bread, 4 carpets)
        StallGoods(new Vector3(4f, 0f, LevelBuilder.A.z1 - 1.3f), 0);
        StallGoods(new Vector3(9f, 0f, LevelBuilder.A.z1 - 1.3f), 1);
        StallGoods(new Vector3(14f, 0f, LevelBuilder.A.z1 - 1.3f), 3);
        int[] cg = { 2, 0, 4, 1, 3 };
        for (int i = 0; i < 5; i++) StallGoods(new Vector3(34f + i * 5f, 0f, LevelBuilder.C.z1 - 1.3f), cg[i]);
        StallGoods(new Vector3(73.5f, 0f, LevelBuilder.E.z1 - 1.3f), 4);
        StallGoods(new Vector3(88.5f, 0f, LevelBuilder.E.z1 - 1.3f), 2);

        // produce crates and baskets on the ground by the stalls
        Props.Place("mini-market__display-fruit", new Vector3(6.5f, 0f, 5.5f), 180f, 1.1f, null, true);
        Props.Place("mini-market__display-fruit", new Vector3(41.5f, 0f, 7.6f), 180f, 1.1f, null, true);
        Props.Place("mini-market__display-bread", new Vector3(56.4f, 0f, 7.6f), 180f, 1.1f, null, true);
        Props.Place("food__watermelon", new Vector3(2.6f, 0f, 5.9f), 20f, 0.42f);
        Props.Place("food__watermelon", new Vector3(3.1f, 0f, 6.2f), 70f, 0.4f);
        Props.Place("food__pineapple", new Vector3(10.7f, 0f, 6.2f), 0f, 0.45f);
        Props.Place("mini-market__shopping-basket", new Vector3(12f, 0f, 4.4f), 30f, 0.5f);
        Props.Place("mini-market__shopping-basket", new Vector3(46.8f, 0f, 6.9f), -20f, 0.5f);
        foreach (var p in new[] { new Vector3(17.3f, 0f, 3.6f), new Vector3(57.2f, 0f, 5.2f), new Vector3(91.2f, 0f, 3.3f) })
        {
            Real("wooden_barrel_01a", p, Kit.Rnd(0f, 90f), 0.95f, true, "survival__barrel", 0.95f);
            Props.Place("food__bag", p + new Vector3(-0.2f, 0f, -0.9f), Kit.Rnd(0f, 90f), 0.55f);
            Real("metal_trash_can_rust", p + new Vector3(0.95f, 0f, 0.15f), Kit.Rnd(0f, 360f), 0.85f, true);
        }

        // a tea corner: round tables and stools near the tea stall in the square, a rug and plants
        foreach (var p in new[] { new Vector3(31.6f, 0f, 7.4f), new Vector3(85.4f, 0f, 3.4f) })
        {
            Props.Place("furniture__tableRound", p, 0f, 0.95f);
            Props.Place("food__cup-tea", p + new Vector3(0.1f, 0.74f, 0.05f), 0f, 0.14f);
            Real("jug_01", p + new Vector3(-0.18f, 0.74f, -0.1f), Kit.Rnd(0f, 360f), 0.2f);
        }
        Props.Place("furniture__rugRectangle", new Vector3(9f, 0.01f, -2.5f), 0f, 3.6f);
        Props.Place("furniture__rugRound", new Vector3(80.5f, 0.01f, -2f), 0f, 3.2f);
        foreach (var p in new[] { new Vector3(0.7f, 0f, 6.4f), new Vector3(29.2f, 0f, 2.4f), new Vector3(57.9f, 0f, 2.6f), new Vector3(69.4f, 0f, -2.6f), new Vector3(66.7f, 0f, 36.2f), new Vector3(95.3f, 0f, 36.2f) })
            Real("potted_plant_02", p, Kit.Rnd(0f, 360f), 1.0f, false, "furniture__pottedPlant", 1.3f);
        Real("cardboard_box_01", new Vector3(93.6f, 0f, 35.6f), 10f, 0.52f, true, "survival__box-large", 1f);
        Real("cardboard_box_01b", new Vector3(94.2f, 0f, 35.3f), -25f, 0.5f, true);
        Real("cardboard_box_01b", new Vector3(93.8f, 0.52f, 35.6f), 40f, 0.5f);
        Real("cardboard_box_01", new Vector3(68.2f, 0f, 35.4f), -15f, 0.52f, true, "survival__box", 0.7f);
    }

    // Goods neatly heaped on the three trays of a stall counter (trays at x -0.86 / 0 / +0.86, top at 1.1 m).
    static void StallGoods(Vector3 stall, int kind)
    {
        const float top = 1.1f;
        Vector2[] heap = { new Vector2(-0.2f, -0.18f), new Vector2(0.2f, -0.18f), new Vector2(-0.2f, 0.18f), new Vector2(0.2f, 0.18f), new Vector2(0f, 0f) };
        bool tea = Mathf.Abs(stall.x - 88.5f) < 0.1f;   // the tea seller keeps his teapot on the right tray
        for (int k = -1; k <= 1; k++)
        {
            Vector3 c = stall + new Vector3(k * 0.86f, top, 0f);
            if (kind == 0)
            {
                // a wicker basket per tray, heaped with real apples, pomegranates or limes
                string[] real = { "ph__food_apple_01", "ph__food_pomegranate_01", "ph__food_lime_01" };
                string f = real[(k + 1 + (int)stall.x) % real.Length];
                if (Props.Has(f))
                {
                    Real("wicker_basket_01", c, 90f, 0.12f);
                    float s = f.Contains("lime") ? 0.075f : 0.1f;
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * 2.4f, rr = i == 0 ? 0f : 0.07f + 0.035f * (i % 3);
                        Props.PlaceH(f, c + new Vector3(Mathf.Cos(a) * rr * 1.6f, 0.05f + (i == 0 ? 0.06f : 0f), Mathf.Sin(a) * rr), Kit.Rnd(0f, 360f), s);
                    }
                }
                else
                {
                    string kf = Fruit[(k + 1 + (int)stall.x) % Fruit.Length];
                    for (int i = 0; i < heap.Length; i++)
                        Props.Place(kf, c + new Vector3(heap[i].x, i == 4 ? 0.13f : 0f, heap[i].y), Kit.Rnd(0f, 360f), 0.2f);
                }
            }
            else if (kind == 3)
            {
                string b = Bread[(k + 1) % Bread.Length];
                for (int i = 0; i < 3; i++) Props.Place(b, c + new Vector3(-0.2f + i * 0.2f, 0f, -0.1f + i * 0.1f), Kit.Rnd(-20f, 20f), 0.26f);
            }
            else if (kind == 2)
            {
                if (tea && k == 1) continue;
                // brass and clay on the trays
                if (k == -1) { Real("brass_pot_01", c + new Vector3(-0.12f, 0f, 0.05f), 0f, 0.26f, false, "food__tajine", 0.3f); Real("brass_pot_02", c + new Vector3(0.2f, 0f, -0.15f), 40f, 0.1f); }
                else if (k == 0) { Real("ceramic_vase_03", c + new Vector3(-0.14f, 0f, 0.05f), 0f, 0.36f); Real("carved_wooden_plate", c + new Vector3(0.16f, 0f, -0.05f), 0f, 0.04f); Real("brass_diya_lantern", c + new Vector3(0.18f, 0.04f, 0.18f), 0f, 0.3f); }
                else { Real("jug_01", c + new Vector3(-0.15f, 0f, 0f), 0f, 0.2f); Real("planter_pot_clay", c + new Vector3(0.17f, 0f, 0.1f), 120f, 0.2f); }
            }
        }
        if (kind == 0) Props.Row(Veg, new Vector3(stall.x - 1.2f, 0f, stall.z - 0.75f), new Vector3(0.5f, 0f, 0f), 5, 0.3f);
    }

    // ------------------------------------------------------------------ workshop

    static readonly string[] Cars = { "car__sedan", "car__taxi", "car__van", "car__suv", "car__hatchback-sports", "car__police", "car__delivery" };
    static int carIdx;

    // A real car model if the Kenney cars are there, else null (the caller then builds a box car).
    public static Transform Car(Vector3 pos, float yaw, Transform parent)
    {
        string n = Cars[carIdx++ % Cars.Length];
        if (!Props.Has(n)) return null;
        bool tall = n == "car__van" || n == "car__delivery";
        return Props.PlaceFit(n, pos, yaw, tall ? new Vector3(4.8f, 2.1f, 1.95f) : new Vector3(4.4f, 1.5f, 1.85f), parent);
    }

    public static void Workshop(Transform root)
    {
        if (!Props.Has("car__sedan")) return;
        // scrap yard: a garbage truck, loose parts, cones
        Props.PlaceFit("car__garbage-truck", new Vector3(14.6f, 0f, -5.2f), 200f, new Vector3(7f, 3.2f, 2.5f), null, true);
        // salvaged parts laid out along the south wall, as a scrap dealer sorts them
        string[] parts = { "car__debris-door", "car__debris-bumper", "car__debris-plate-a", "car__debris-drivetrain", "car__wheel-dark", "car__debris-tire" };
        for (int i = 0; i < parts.Length; i++)
            Props.Place(parts[i], new Vector3(4.6f + i * 1.25f, 0f, -6.3f), 90f + Kit.Rnd(-10f, 10f), i == 3 ? 1.2f : 0.9f);
        foreach (var p in new[] { new Vector3(17.2f, 0f, -2.6f), new Vector3(17.2f, 0f, 2.6f), new Vector3(57.6f, 0f, -2.8f) })
            Props.Place("car__cone", p, 0f, 0.6f);
        // garage: tools on the benches, an anvil and a grinder by the welding spot, a robot arm, pipes and a machine
        Props.Place("survival__tool-hammer", new Vector3(41f, 0.95f, 8.2f), 80f, 0.5f);
        Props.Place("survival__tool-pickaxe", new Vector3(43.3f, 0.95f, 8.1f), 100f, 0.6f);
        Props.Place("survival__workbench-anvil", new Vector3(48.6f, 0f, 7.6f), 180f, 1.0f, null, true);
        Props.Place("survival__workbench-grind", new Vector3(45.6f, 0f, 7.9f), 180f, 1.1f, null, true);
        Props.Place("factory__machine", new Vector3(31.6f, 0f, 2.2f), 90f, 2.0f, null, true);
        Props.Place("factory__screen-panel-wide", new Vector3(38.5f, 2.6f, 8.5f), 180f, 1.6f);
        Props.Place("factory__warning-traffic", new Vector3(58.6f, 0f, -2.2f), 90f, 1.4f);
        foreach (var x in new[] { 33.4f, 50.1f }) Props.Place("car__wheel-default", new Vector3(x, 0f, 7.7f), Kit.Rnd(0f, 360f), 0.7f);
        // realistic shop clutter: sprays and cans on the bench, oil drums, old tyres, a car under a cover
        Real("lubricant_spray", new Vector3(42.2f, 0.94f, 8.15f), 30f, 0.16f);
        Real("multi_cleaner_5_litre", new Vector3(44.1f, 0.94f, 8.1f), 160f, 0.3f);
        Real("can_rusted", new Vector3(39.8f, 0.94f, 8.2f), 0f, 0.15f);
        Real("can_rusted", new Vector3(40.0f, 0.94f, 8.0f), 70f, 0.15f);
        foreach (var p in new[] { new Vector3(31.2f, 0f, -8.2f), new Vector3(32.2f, 0f, -8.3f), new Vector3(31.7f, 0f, -7.3f), new Vector3(71f, 0f, -7.2f), new Vector3(72f, 0f, -7.4f) })
            Real(Kit.Rnd(0f, 1f) < 0.5f ? "barrel_02" : "barrel_03", p, Kit.Rnd(0f, 360f), 1.0f, true, "survival__barrel", 1f);
        for (int i = 0; i < 4; i++) Real("old_tyre", new Vector3(2.4f + i * 0.22f, 0f, -6.5f), Kit.Rnd(-6f, 6f), 0.6f);
        Real("covered_car", new Vector3(52.5f, 0f, -7.5f), 90f, 1.41f, true);
        Real("utility_box_02", new Vector3(76f, 0f, -7.6f), 0f, 1.12f, true);
        Real("barrel_stove", new Vector3(67.4f, 0f, 25.5f), 0f, 0.86f, true);
        Real("metal_trash_can_rust", new Vector3(55.3f, 0f, 8.4f), 0f, 0.85f, true);
        // the garage's south wall: welding gear, gas bottles, tool chests and a hand truck, all against the wall
        Real("tool_cart", new Vector3(38.5f, 0f, -8.3f), 0f, 0.96f, true);
        Real("portable_welding_cart", new Vector3(40.4f, 0f, -8.2f), 0f, 1.56f, true);
        Real("propane_tank", new Vector3(41.5f, 0f, -8.5f), 0f, 0.55f);
        Real("small_lpg_tank", new Vector3(42.1f, 0f, -8.3f), 40f, 0.64f);
        Real("metal_tool_chest", new Vector3(45.4f, 0f, -8.45f), 0f, 0.65f, true);
        Real("hand_truck", new Vector3(47.2f, 0f, -8.3f), 20f, 1.4f);
        for (int i = 0; i < 3; i++) Real("rusted_wheel_rim_01", new Vector3(48.6f + i * 0.17f, 0f, -8.6f), 0f, 0.4f);
        // tools on the workbench
        Real("bench_vice_01", new Vector3(43.3f, 0.94f, 8.2f), 180f, 0.27f);
        Real("pipe_wrench", new Vector3(41.2f, 0.94f, 8.05f), 80f, 0.03f);
        Real("tire_pump", new Vector3(50.9f, 0f, 8.45f), 180f, 0.58f);
        Real("metal_stool_01", new Vector3(44.6f, 0f, 7.4f), 0f, 0.88f);
        // rubbish by the gate, crates by the warehouse door
        Real("trashbag", new Vector3(1.2f, 0f, -6.4f), 20f, 0.57f);
        Real("trashbag", new Vector3(1.9f, 0f, -6.6f), 160f, 0.5f);
        for (int i = 0; i < 3; i++) Real("plastic_crate_02", new Vector3(88.4f, 0.25f * i, -7.6f), Kit.Rnd(-8f, 8f), 0.25f);
        // warehouse: boxes on the floor, a truck being unloaded
        Props.PlaceFit("car__truck", new Vector3(91.2f, 0f, -1.8f), 90f, new Vector3(6.4f, 3f, 2.4f), null, true);
        foreach (var p in new[] { new Vector3(80.5f, 0f, -7.3f), new Vector3(81.6f, 0f, -7.4f), new Vector3(81f, 0.75f, -7.35f) })
            Props.Place("factory__box-large", p, Kit.Rnd(-8f, 8f), 0.75f, null, p.y < 0.1f);
        // scrapyard: a real crane over the wrecks, a magnet, more wrecks
        Props.Place("factory__crane-magnet", new Vector3(88.5f, 0f, 36f), 180f, 7f);
        Props.PlaceFit("car__tractor-shovel", new Vector3(93f, 0f, 18.6f), -120f, new Vector3(4.6f, 3f, 2.2f), null, true);
        CityBackdrop(new Vector3(-10f, 0f, 62f), 9);
        WorkshopHall();
    }

    // The garage hall as a real industrial building: a factory wall with windows behind the cars, steel pillars,
    // roof trusses overhead, hanging screens, a spinning cog, and a conveyor carrying parts in the warehouse.
    static void WorkshopHall()
    {
        if (!Props.Has("factory__structure-wall")) return;
        float z = LevelBuilder.C.z1 - 0.12f;
        for (float x = 31f; x < 57.5f; x += 2f)
        {
            bool win = Mathf.RoundToInt(x) % 4 == 3;
            Props.PlaceFit(win ? "factory__structure-window-wide" : "factory__structure-wall", new Vector3(x, 0f, z), 0f, new Vector3(2f, 4.8f, 0.3f));
            if (win) Kit.Lamp(new Vector3(x, 3.4f, z + 0.6f), new Color(1f, 0.75f, 0.45f), 4f, 0.8f);
        }
        foreach (var x in new[] { 30.6f, 36.6f, 50f, 57.4f }) Props.PlaceFit("factory__structure-tall", new Vector3(x, 0f, z - 0.35f), 0f, new Vector3(0.5f, 5.8f, 0.5f));
        // roof trusses and a ridge beam
        for (float x = 33f; x < 57f; x += 6f)
        {
            Kit.Box(new Vector3(x, 5.9f, 0f), new Vector3(0.25f, 0.35f, LevelBuilder.C.D + 1f), "metal", 0f);
            Kit.Box(new Vector3(x, 5.55f, 0f), new Vector3(0.12f, 0.35f, LevelBuilder.C.D - 2f), "hazard", 1f);
        }
        Kit.Box(new Vector3(44f, 6.1f, 0f), new Vector3(LevelBuilder.C.W, 0.3f, 0.3f), "metal", 0f);
        Kit.Box(new Vector3(82f, 5.6f, -1f), new Vector3(LevelBuilder.E.W, 0.3f, 0.3f), "metal", 0f);
        // screens with the job list, glowing
        foreach (var x in new[] { 38.2f, 51f })
        {
            Hang(Props.Place("factory__screen-hanging-wide", new Vector3(x, 4.2f, 6.8f), 180f, 1.6f), 5.9f);
            Kit.Lamp(new Vector3(x, 4.4f, 6.2f), new Color(0.4f, 0.8f, 1f), 4.5f, 1.1f);
        }
        var cog = Props.Place("factory__cog-b", new Vector3(56.2f, 3.6f, z - 0.25f), 0f, 1.3f);
        if (cog != null) cog.gameObject.AddComponent<Spin>().axis = Vector3.forward;
        // warehouse conveyor with parts moving along it
        for (float x = 85.6f; x < 91.2f; x += 2f) Props.PlaceFit("factory__conveyor-long-stripe-sides", new Vector3(x, 0f, 3.7f), 0f, new Vector3(2f, 0.45f, 1f));
        var belt = new GameObject("PartsBelt").AddComponent<BeltFlow>();
        belt.transform.SetParent(Kit.Dyn, false);
        belt.from = new Vector3(84.8f, 0.45f, 3.7f); belt.to = new Vector3(91.6f, 0.45f, 3.7f); belt.speed = 0.9f; belt.spacing = 1.5f; belt.size = 0.5f;
        belt.models = new[] { "factory__box-small", "car__wheel-dark", "factory__box-small", "car__debris-plate-a" };
        Kit.Blocker(new Vector3(88.4f, 0.4f, 3.7f), new Vector3(6.4f, 0.8f, 1f));
    }

    // ------------------------------------------------------------------ station

    public static void Station(Transform root)
    {
        if (!Props.Has("train__track")) return;
        // rails along both tracks
        foreach (float z in new[] { StationLevel.TrackZ1, StationLevel.TrackZ2 })
        {
            if (Props.Has("train__railroad-straight"))
            {
                for (float x = StationLevel.VisibleX0 - 8f; x < StationLevel.VisibleX1 + 8f; x += 4f)
                    Props.PlaceFit("train__railroad-straight", new Vector3(x, -0.2f, z), 0f, new Vector3(4f, 0.3f, 2.6f));
                continue;
            }
            var probe = Props.Place("train__track", new Vector3(-20f, -0.2f, z), 0f, 3f);
            if (probe == null) break;
            Bounds b = BoundsOf(probe);
            float step = Mathf.Max(0.5f, Mathf.Max(b.size.x, b.size.z));
            bool alongZ = b.size.z > b.size.x;
            Kit.Kill(probe.gameObject);
            for (float x = StationLevel.VisibleX0 - 8f; x < StationLevel.VisibleX1 + 8f; x += step)
                Props.Place("train__track", new Vector3(x, -0.2f, z), alongZ ? 90f : 0f, 3f);
        }
        // platform furniture: benches, bins, plants
        foreach (var x in new[] { 9f, 42f, 57.4f })
        {
            var tp = new Vector3(x, 0f, x < 30f ? 8.7f : (x < 50f ? -8.6f : 8.4f));
            if (Real("metal_trash_can_rust", tp, Kit.Rnd(0f, 360f), 0.85f, x > 30f) == null) Props.Place("furniture__trashcan", tp, 0f, 0.8f, null, x > 30f);
        }
        Real("potted_plant_02", new Vector3(0.8f, 0f, -0.5f), 0f, 1.1f, false, "furniture__pottedPlant", 1.4f);
        Real("potted_plant_02", new Vector3(91.2f, 0f, -6.6f), 0f, 1.1f, false, "furniture__pottedPlant", 1.4f);
        // realistic street furniture: a coffee cart, electrical cabinets, concrete barriers, parcels
        Real("utility_box_01", new Vector3(0.6f, 0f, -6.4f), 90f, 1.12f, true);
        Real("utility_box_02", new Vector3(91.3f, 0f, 2.6f), -90f, 1.12f, true);
        Real("concrete_road_barrier_02", new Vector3(67.6f, 0f, 16.4f), 0f, 1.1f, true);
        Real("concrete_road_barrier", new Vector3(95f, 0f, 16.4f), 0f, 0.84f, true);
        Real("cardboard_box_01", new Vector3(31.2f, 0f, -8.4f), 15f, 0.52f, true);
        Real("cardboard_box_01b", new Vector3(31.8f, 0f, -8.2f), -10f, 0.5f, true);
        // a porter's corner on the concourse: suitcases on a hand truck, crates of goods, lamps along the wall
        Real("hand_truck", new Vector3(56.2f, 0f, -8.1f), -30f, 1.4f);
        Real("vintage_suitcase", new Vector3(55.2f, 0f, -8.5f), 0f, 0.57f, true);
        for (int i = 0; i < 2; i++) Real("plastic_crate_02", new Vector3(89.6f, 0.25f * i, 4.9f), Kit.Rnd(-8f, 8f), 0.25f);
        foreach (float lx in new[] { 40.6f, 46.8f, 57.2f }) Real("street_lamp_02", new Vector3(lx, 0f, -8.7f), 0f, 1.7f);
        Props.Place("mini-market__freezer", new Vector3(30.9f, 0f, -8.4f), 0f, 1.9f, null, true);
        Kit.Box(new Vector3(88.5f, 1.16f, 4.95f), new Vector3(4.6f, 0.08f, 0.5f), "wood", 1f);   // counter in front of the glass
        Props.Place("mini-market__cash-register", new Vector3(88.9f, 1.2f, 4.95f), 180f, 0.45f);
        if (Real("television_01", new Vector3(86.6f, 2.6f, 5.6f), 180f, 0.47f) == null)
            Props.Place("furniture__televisionVintage", new Vector3(86.6f, 2.6f, 5.6f), 180f, 0.6f);
        // depot: real carriages and a locomotive parked along the back track
        Props.PlaceFit("train__train-locomotive-passenger-a", new Vector3(70.5f, 0f, 34.5f), 180f, new Vector3(10f, 3.9f, 2.9f));
        Props.PlaceFit("train__train-carriage-container-blue", new Vector3(81f, 0f, 34.5f), 0f, new Vector3(10f, 3.4f, 2.8f));
        Props.PlaceFit("train__train-carriage-container-red", new Vector3(91.5f, 0f, 34.5f), 0f, new Vector3(10f, 3.4f, 2.8f));
        CityBackdrop(new Vector3(-10f, 0f, 66f), 10);
        StationHall();
    }

    // A canopy roof over the tracks on steel columns, departure screens, and the rails themselves.
    static void StationHall()
    {
        float z0 = 9.3f, z1 = 17.4f, x0 = StationLevel.VisibleX0 - 1f, x1 = StationLevel.VisibleX1 + 1f;
        Kit.Box(new Vector3((x0 + x1) * 0.5f, 6.4f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.2f, z1 - z0), "metal_panel", 2f);
        Kit.Box(new Vector3((x0 + x1) * 0.5f, 6.25f, z0), new Vector3(x1 - x0, 0.35f, 0.25f), "hazard", 1f);
        for (float x = x0 + 2f; x < x1; x += 6f)
        {
            Kit.Box(new Vector3(x, 6.25f, (z0 + z1) * 0.5f), new Vector3(0.25f, 0.3f, z1 - z0), "metal", 0f);
            Kit.Box(new Vector3(x, 6.42f, (z0 + z1) * 0.5f), new Vector3(1.4f, 0.02f, z1 - z0 - 0.6f), "glow_trainwin", 0f);   // skylights
        }
        if (Props.Has("factory__structure-tall"))
            for (float x = x0 + 5f; x < x1; x += 12f) Props.PlaceFit("factory__structure-tall", new Vector3(x, 0f, 17.1f), 0f, new Vector3(0.6f, 6.3f, 0.6f));
        foreach (var x in new[] { 14f, 56f })
        {
            Hang(Props.Place("factory__screen-hanging-wide", new Vector3(x, 4.8f, 9.6f), 180f, 1.7f), 6.3f);
            Kit.Lamp(new Vector3(x, 4.8f, 8.9f), new Color(1f, 0.8f, 0.35f), 4.5f, 1.2f);
        }
    }

    static Bounds BoundsOf(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.zero);
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    // A row of city buildings far beyond the back wall.
    static void CityBackdrop(Vector3 start, int count)
    {
        string[] b = { "city-industrial__building-a", "city-industrial__building-b", "city-industrial__building-c", "city-industrial__building-d",
                       "city-industrial__building-e", "city-industrial__building-f", "city-industrial__building-g", "city-industrial__building-h" };
        for (int i = 0; i < count; i++)
            Props.Place(b[i % b.Length], start + new Vector3(i * 12.5f, 0f, (i % 3) * 4f), Kit.Rnd(-6f, 6f), Kit.Rnd(11f, 16f));
        Props.Place("city-industrial__chimney-large", start + new Vector3(count * 6f, 0f, 10f), 0f, 22f);
        Props.Place("city-industrial__detail-tank", start + new Vector3(count * 3f, 0f, -3f), 0f, 7f);
    }
}
