using UnityEngine;

// The boss fight happens in a tighter ring inside the big boss yard: a fence of real props a little wider
// than the red circle, with the crowd watching from behind it. The space between the fence and the walls
// is filled with things that belong to the place (stalls and crates, scrap and gas bottles, luggage).
public static class Arena
{
    // the fight area (the boss stage uses it for triggers, spawns and the boss's retreat corner)
    public static LevelBuilder.R Rect(int chapter)
    {
        return chapter == 3 ? new LevelBuilder.R(71f, 17f, 91f, 33f) : new LevelBuilder.R(71f, 17f, 91f, 35f);
    }

    const float GapX0 = 77.6f, GapX1 = 84.4f;   // the opening from the passage on the south side

    public static void Build(int chapter, Transform root)
    {
        if (chapter < 1) return;
        var r = Rect(chapter);
        // solid fence lines (invisible walls under the props)
        Wall(new Vector3(r.x0, 0f, r.z0), new Vector3(r.x0, 0f, r.z1));
        Wall(new Vector3(r.x1, 0f, r.z0), new Vector3(r.x1, 0f, r.z1));
        Wall(new Vector3(r.x0, 0f, r.z1), new Vector3(r.x1, 0f, r.z1));
        Wall(new Vector3(r.x0, 0f, r.z0), new Vector3(GapX0, 0f, r.z0));
        Wall(new Vector3(GapX1, 0f, r.z0), new Vector3(r.x1, 0f, r.z0));
        // close the outer ring off from the passage mouth, so the crowd's side stays the crowd's
        Wall(new Vector3(r.x0, 0f, LevelBuilder.Boss.z0), new Vector3(r.x0, 0f, r.z0));
        Wall(new Vector3(r.x1, 0f, LevelBuilder.Boss.z0), new Vector3(r.x1, 0f, r.z0));

        // the visible fence
        Line(chapter, new Vector3(r.x0, 0f, r.z0 + 0.6f), new Vector3(r.x0, 0f, r.z1 - 0.6f), 90f);
        Line(chapter, new Vector3(r.x1, 0f, r.z0 + 0.6f), new Vector3(r.x1, 0f, r.z1 - 0.6f), 90f);
        if (chapter != 3) Line(chapter, new Vector3(r.x0 + 0.6f, 0f, r.z1), new Vector3(r.x1 - 0.6f, 0f, r.z1), 0f);
        Line(chapter, new Vector3(r.x0 + 0.6f, 0f, r.z0), new Vector3(GapX0 - 0.4f, 0f, r.z0), 0f);
        Line(chapter, new Vector3(GapX1 + 0.4f, 0f, r.z0), new Vector3(r.x1 - 0.6f, 0f, r.z0), 0f);

        Ring(chapter);
        Crowd(chapter, root, r);
    }

    static void Wall(Vector3 a, Vector3 b)
    {
        Vector3 c = (a + b) * 0.5f; Vector3 d = b - a;
        Kit.Blocker(c + Vector3.up * 1.5f, new Vector3(Mathf.Abs(d.x) + 0.5f, 3f, Mathf.Abs(d.z) + 0.5f));
    }

    // one side of the fence: the chapter's barrier pieces end to end, with taller pieces now and then
    static void Line(int chapter, Vector3 a, Vector3 b, float yaw)
    {
        float len = Vector3.Distance(a, b);
        if (len < 0.8f) return;
        Vector3 dir = (b - a).normalized;
        float step = chapter == 1 ? 1.25f : 1.6f;
        int n = Mathf.Max(1, Mathf.FloorToInt(len / step));
        for (int i = 0; i < n; i++)
        {
            Vector3 p = a + dir * (len * (i + 0.5f) / n);
            bool accent = i % 4 == 2;
            if (chapter == 1)
            {
                // stacked fruit crates, a barrel now and then with a lantern on top
                if (accent)
                {
                    Dressing.Real("wooden_barrel_01a", p, Kit.Rnd(0f, 90f), 0.92f, false, "survival__barrel", 0.92f);
                    Dressing.Real("brass_diya_lantern", p + Vector3.up * 0.92f, 0f, 0.38f);
                }
                else
                {
                    Dressing.Real("wooden_crate_02", p, yaw + Kit.Rnd(-4f, 4f), 0.46f, false, "survival__box", 0.6f);
                    if (i % 2 == 0) Dressing.Real("wooden_crate_01", p + Vector3.up * 0.46f, yaw + Kit.Rnd(-8f, 8f), 0.35f);
                }
            }
            else if (chapter == 2)
            {
                // a scrapyard ring: concrete blocks, oil drums and gas bottles
                if (accent)
                {
                    Dressing.Real("barrel_02", p, Kit.Rnd(0f, 360f), 1.0f, false, "survival__barrel", 1f);
                    Dressing.Real("propane_tank", p + dir * 0.55f, Kit.Rnd(0f, 360f), 0.55f);
                }
                else Dressing.Real("concrete_road_barrier_02", p, yaw, 1.1f, false, "survival__box", 1f);
            }
            else
            {
                // a station cordon: low concrete barriers, suitcases piled at the joints
                if (accent) Dressing.Real("vintage_suitcase", p, yaw + Kit.Rnd(-10f, 10f), 0.55f, false, "survival__chest", 0.6f);
                else Dressing.Real("concrete_road_barrier", p, yaw, 0.83f, false, "survival__box", 0.8f);
            }
        }
    }

    // the space between the fence and the walls
    static void Ring(int chapter)
    {
        if (chapter == 1)
        {
            foreach (var p in new[] { new Vector3(68.4f, 0f, 19f), new Vector3(93.6f, 0f, 19f) })
            {
                Dressing.Real("wooden_crate_02", p, 90f, 0.46f);
                Dressing.Real("wicker_basket_02", p + new Vector3(0f, 0.46f, 0.2f), 0f, 0.22f);
                Dressing.Real("wicker_basket_01", p + new Vector3(0f, 0.46f, -0.3f), 30f, 0.12f);
            }
            foreach (var p in new[] { new Vector3(68f, 0f, 31f), new Vector3(94f, 0f, 31f) })
            {
                Dressing.Real("wooden_stool_01", p, 0f, 0.44f);
                Dressing.Real("brass_pot_01", p + new Vector3(0.7f, 0f, 0f), 0f, 0.29f);
            }
            foreach (var p in new[] { new Vector3(67.2f, 0f, 25f), new Vector3(94.8f, 0f, 25f) })
                Dressing.Real("street_lamp_02", p, 0f, 1.7f);
        }
        else if (chapter == 2)
        {
            Dressing.Real("portable_welding_cart", new Vector3(68.2f, 0f, 21f), 90f, 1.56f, true);
            Dressing.Real("small_lpg_tank", new Vector3(68f, 0f, 22.6f), 0f, 0.64f);
            Dressing.Real("small_lpg_tank", new Vector3(68.6f, 0f, 23f), 0f, 0.64f);
            Dressing.Real("tool_cart", new Vector3(93.7f, 0f, 24f), -90f, 0.96f, true);
            Dressing.Real("metal_tool_chest", new Vector3(94f, 0f, 27f), -90f, 0.65f, true);
            for (int i = 0; i < 4; i++) Dressing.Real("rusted_wheel_rim_01", new Vector3(67.8f + i * 0.18f, 0f, 30.5f), 90f, 0.4f);
            Dressing.Real("trashbag", new Vector3(68.4f, 0f, 33f), 30f, 0.57f);
            Dressing.Real("trashbag", new Vector3(69f, 0f, 33.5f), 140f, 0.5f);
            Dressing.Real("hand_truck", new Vector3(94.2f, 0f, 31.5f), -60f, 1.4f);
        }
        else
        {
            for (int i = 0; i < 3; i++)
            {
                Dressing.Real("vintage_suitcase", new Vector3(68.3f, 0.57f * i, 20f), 90f + Kit.Rnd(-6f, 6f), 0.57f);
                Dressing.Real("plastic_crate_02", new Vector3(94f, 0.25f * i, 20.5f), Kit.Rnd(-8f, 8f), 0.25f);
            }
            Dressing.Real("hand_truck", new Vector3(68.6f, 0f, 22.4f), 80f, 1.4f);
            Dressing.Real("modular_street_seating", new Vector3(94.4f, 0f, 26.5f), 90f, 0.95f, true);
            Dressing.Real("modular_street_seating", new Vector3(67.6f, 0f, 27.5f), -90f, 0.95f, true);
            Dressing.Real("trashbag", new Vector3(94f, 0f, 30.5f), 0f, 0.55f);
            foreach (var p in new[] { new Vector3(67.4f, 0f, 31.5f), new Vector3(94.6f, 0f, 22.2f) })
                Dressing.Real("street_lamp_02", p, 0f, 1.7f);
        }
    }

    // people watching from behind the fence, facing the fight; and nobody standing inside the ring
    static void Crowd(int chapter, Transform root, LevelBuilder.R r)
    {
        foreach (var sp in root.GetComponentsInChildren<Spectator>(true))
        {
            Vector3 p = sp.transform.position;
            if (!r.Contains(p, -0.3f)) continue;
            // push out to the nearest side
            float dl = p.x - r.x0, dr = r.x1 - p.x, dn = r.z1 - p.z;
            if (dl <= dr && dl <= dn) p.x = r.x0 - 1.3f; else if (dr <= dn) p.x = r.x1 + 1.3f; else p.z = r.z1 + 1.2f;
            sp.transform.position = p;
            Vector3 look = r.Center - p; look.y = 0f;
            sp.transform.rotation = Quaternion.LookRotation(look);
        }
        Vector3 c = r.Center;
        foreach (float z in new[] { 19.5f, 23.5f, 27.5f, 31f })
        {
            foreach (float x in new[] { r.x0 - 1.4f, r.x1 + 1.4f })
            {
                var pos = new Vector3(x + Kit.Rnd(-0.3f, 0.3f), 0f, z + Kit.Rnd(-0.4f, 0.4f));
                Vector3 look = c - pos; look.y = 0f;
                Spectator.Spawn(root, pos, Quaternion.LookRotation(look).eulerAngles.y, Spectator.Role.Watch);
            }
        }
    }
}
