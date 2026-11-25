using System.Collections.Generic;
using UnityEngine;

// Moving hazards in the corridors between fights. They hurt anyone they touch, enemies included.
//  Pendulum: a heavy load swinging across the way at head height  -> crouch under it (or time it)
//  Roller:   barrels / tyres / suitcases rolling across the floor   -> jump over them (or time it)
//  Vent:     a steam pipe that bursts every few seconds             -> wait for it to stop
//  Sweeper:  a bar turning back and forth at knee height             -> jump it
// Height decides who is hit: a fighter is touched only when the hazard overlaps his body height
// (crouching lowers the head to 1.1 m, jumping lifts the feet).
public abstract class Hazard : MonoBehaviour
{
    public float damage = 12f;
    public string hintKey;
    // hazards hurt more in later chapters (market 1.2x, workshop 1.35x, station 1.5x)
    public static float Scale = 1f;
    static readonly HashSet<string> hinted = new HashSet<string>();
    public static void ResetHints() { hinted.Clear(); }

    protected void HitTest(Vector3 center, float radius, float yMin, float yMax, Vector3 push)
    {
        foreach (var f in Fighter.All.ToArray())
        {
            if (f == null || !f.Alive) continue;
            Vector3 d = f.transform.position - center; d.y = 0f;
            if (d.magnitude > radius + f.Radius) continue;
            if (f.HeadY < yMin || f.FeetY > yMax) continue;
            Vector3 p = push.sqrMagnitude > 0.01f ? push : (d.sqrMagnitude > 0.001f ? d.normalized * 5f : Vector3.back * 5f);
            if (f.HazardHit(f.team == 0 ? damage * Scale : damage * 2f, p) && f.team == 0 && GameManager.I != null) GameManager.I.Shake(0.25f);
        }
    }

    protected void Hint(Vector3 at)
    {
        if (string.IsNullOrEmpty(hintKey) || hinted.Contains(hintKey) || GameManager.I == null || GameManager.I.Player == null) return;
        Vector3 d = GameManager.I.Player.transform.position - at; d.y = 0f;
        if (d.magnitude > 5.5f) return;
        hinted.Add(hintKey);
        GameManager.I.Notify(hintKey, 3f);
    }
}

// Load on a chain, swinging across the corridor (along z). Bottom of the load at about 1.3 m: crouch passes.
public class Pendulum : Hazard
{
    Transform arm; float len, amp, period, phase; float bobRadius = 0.45f;

    public static Pendulum Create(Vector3 groundPos, float pivotHeight, float bottomHeight, float amplitude, float period, string bobMat, Vector3 bobSize, float phase = 0f)
    {
        var go = new GameObject("Pendulum");
        go.transform.SetParent(Kit.Dyn, false);
        go.transform.position = groundPos + Vector3.up * pivotHeight;
        var p = go.AddComponent<Pendulum>();
        p.len = pivotHeight - bottomHeight - bobSize.y * 0.5f; p.amp = amplitude; p.period = period; p.phase = phase;
        p.bobRadius = Mathf.Max(bobSize.x, bobSize.z) * 0.55f;
        p.arm = new GameObject("Arm").transform; p.arm.SetParent(go.transform, false);
        Kit.Box(new Vector3(0f, -p.len * 0.5f, 0f), new Vector3(0.05f, p.len, 0.05f), "dark", 0f, false, default(Vector3), p.arm);
        Kit.Box(new Vector3(0f, -p.len, 0f), bobSize, bobMat, 1f, false, default(Vector3), p.arm);
        Kit.Box(Vector3.zero, new Vector3(0.3f, 0.2f, 0.3f), "metal", 0f, false, default(Vector3), go.transform);
        p.hintKey = "Watch out!  Hold CROUCH to duck under the swinging load";
        p.damage = 14f;
        return p;
    }

    void Update()
    {
        float a = amp * Mathf.Sin((Time.time / period + phase) * Mathf.PI * 2f);
        arm.localRotation = Quaternion.Euler(a, 0f, 0f);       // swings in the y-z plane, across the corridor
        Vector3 bob = arm.TransformPoint(new Vector3(0f, -len, 0f));
        float halfH = 0.35f;
        HitTest(bob, bobRadius, bob.y - halfH, bob.y + halfH, new Vector3(0f, 0f, Mathf.Sign(Mathf.Cos((Time.time / period + phase) * Mathf.PI * 2f)) * 6f));
        Hint(transform.position);
    }
}

// Things rolling across the corridor from one side wall to the other, one after another.
public class Roller : Hazard
{
    Vector3 from, to; float interval, speed, size; string mat; float next;
    readonly List<Transform> items = new List<Transform>();

    public static Roller Create(Vector3 start, Vector3 end, float interval, float speed, float size, string mat, float delay = 0f)
    {
        var go = new GameObject("Roller");
        go.transform.SetParent(Kit.Dyn, false);
        go.transform.position = (start + end) * 0.5f;
        var r = go.AddComponent<Roller>();
        r.from = start; r.to = end; r.interval = interval; r.speed = speed; r.size = size; r.mat = mat;
        r.next = Time.time + 1f + delay;
        r.hintKey = "Rolling barrels!  JUMP over them";
        r.damage = 10f;
        return r;
    }

    void Update()
    {
        if (Time.time >= next)
        {
            next = Time.time + interval * Random.Range(0.8f, 1.2f);
            var it = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(it.GetComponent<Collider>());
            it.transform.SetParent(transform, false);
            it.transform.localScale = new Vector3(size, size * 0.5f * 0.9f, size);
            it.GetComponent<Renderer>().sharedMaterial = Kit.M(mat);
            it.transform.position = from + Vector3.up * size * 0.5f;
            items.Add(it.transform);
        }
        Vector3 dir = (to - from); float total = dir.magnitude; dir /= Mathf.Max(0.001f, total);
        Vector3 axis = Vector3.Cross(Vector3.up, dir);
        for (int i = items.Count - 1; i >= 0; i--)
        {
            var t = items[i];
            t.position += dir * speed * Time.deltaTime;
            // lying on its side, rolling
            t.rotation = Quaternion.AngleAxis(Vector3.Dot(t.position - from, dir) / (size * 0.5f) * Mathf.Rad2Deg, axis) * Quaternion.FromToRotation(Vector3.up, axis);
            HitTest(t.position, size * 0.5f, 0f, size * 0.85f, dir * 6f);
            if (Vector3.Dot(t.position - from, dir) > total) { Destroy(t.gameObject); items.RemoveAt(i); }
        }
        Hint(transform.position);
    }
}

// Steam pipe: a warning hiss and wisps, then a burst that hurts, then quiet.
public class Vent : Hazard
{
    float cycle, burst, offset; ParticleSystem wisps, jet; Light glow; bool wasOn;

    public static Vent Create(Vector3 groundPos, float cycle, float burst, float offset = 0f)
    {
        var go = new GameObject("SteamVent");
        go.transform.SetParent(Kit.Dyn, false);
        go.transform.position = groundPos;
        var v = go.AddComponent<Vent>();
        v.cycle = cycle; v.burst = burst; v.offset = offset;
        Kit.Box(groundPos + new Vector3(0f, 0.03f, 0f), new Vector3(1.6f, 0.06f, 1.6f), "metal_panel", 1f);
        Kit.Box(groundPos + new Vector3(0f, 0.04f, 0f), new Vector3(1.2f, 0.06f, 1.2f), "hazard", 1f);
        v.wisps = Life.Particles(go.transform, groundPos + Vector3.up * 0.1f, new Color(0.9f, 0.9f, 0.95f, 0.35f), 0f, 0.8f, 0.5f, 1.2f, -0.2f, 25f, 60);
        v.jet = Life.Particles(go.transform, groundPos + Vector3.up * 0.1f, new Color(1f, 1f, 1f, 0.7f), 0f, 7f, 0.9f, 0.6f, -0.5f, 12f, 200);
        v.glow = Kit.Lamp(groundPos + Vector3.up * 0.6f, new Color(1f, 0.45f, 0.2f), 4f, 0f);
        v.hintKey = "Steam!  Wait for the burst to stop, then run past";
        v.damage = 12f;
        return v;
    }

    void Update()
    {
        float t = Mathf.Repeat(Time.time + offset, cycle);
        bool warn = t > cycle - burst - 1.0f && t < cycle - burst;
        bool on = t >= cycle - burst;
        if (warn) wisps.Emit(1);
        if (on) jet.Emit(6);
        if (glow != null) glow.intensity = on ? 2.2f : warn ? 0.6f + 0.4f * Mathf.Sin(Time.time * 20f) : 0f;
        if (on && !wasOn) Sfx.PlayAt(Sfx.Kind.AmbGrind, transform.position, 0.45f, 5f, 30f, 0.2f);
        wasOn = on;
        if (on) HitTest(transform.position, 0.85f, 0f, 2.6f, Vector3.zero);
        Hint(transform.position);
    }
}

// A bar on a post that swings back and forth over the corridor at knee height: jump it.
public class Sweeper : Hazard
{
    Transform bar; float len, amp, period, height;

    public static Sweeper Create(Vector3 postPos, float length, float barHeight, float baseYaw, float amplitude, float period, string mat)
    {
        var go = new GameObject("Sweeper");
        go.transform.SetParent(Kit.Dyn, false);
        go.transform.position = postPos;
        go.transform.rotation = Quaternion.Euler(0f, baseYaw, 0f);
        var s = go.AddComponent<Sweeper>();
        s.len = length; s.amp = amplitude; s.period = period; s.height = barHeight;
        Kit.Box(postPos + Vector3.up * 0.6f, new Vector3(0.3f, 1.2f, 0.3f), "hazard", 1f, true);
        s.bar = new GameObject("Bar").transform; s.bar.SetParent(go.transform, false); s.bar.localPosition = Vector3.up * barHeight;
        Kit.Box(new Vector3(0f, 0f, length * 0.5f), new Vector3(0.18f, 0.18f, length), mat, 1f, false, default(Vector3), s.bar);
        s.hintKey = "A swinging bar!  JUMP over it";
        s.damage = 10f;
        return s;
    }

    void Update()
    {
        float a = amp * Mathf.Sin(Time.time / period * Mathf.PI * 2f);
        bar.localRotation = Quaternion.Euler(0f, a, 0f);
        // test a few points along the bar
        Vector3 dir = bar.rotation * Vector3.forward;
        Vector3 push = Vector3.Cross(Vector3.up, dir) * Mathf.Sign(Mathf.Cos(Time.time / period * Mathf.PI * 2f)) * 6f;
        for (float k = 0.4f; k <= len; k += 0.6f)
            HitTest(bar.position + dir * k, 0.2f, height - 0.15f, height + 0.15f, push);
        Hint(transform.position);
    }
}

// Where the hazards go in each chapter: two in each corridor between the fights (next to the old jump and
// crouch obstacles), one across the passage to the boss.
public static class HazardLayout
{
    // a porter's load of fruit crates being pushed back and forth across the alley
    static void CrateCart(Vector3 a, Vector3 b, float speed, float wait)
    {
        var m = Mover.Create(a, b, speed, wait, "ph__wooden_crate_02", new Vector3(1.3f, 0.5f, 0.75f), "wood", false);
        m.hintKey = "A cart!  Slip past behind it";
        if (m.Body == null) return;
        var top = Dressing.Real("wooden_crate_01", m.Body.position + new Vector3(0f, 0.5f, 0f), m.Body.eulerAngles.y + 8f, 0.35f);
        if (top != null) top.SetParent(m.Body, true);
        var fruit = Dressing.Real("wicker_basket_02", m.Body.position + new Vector3(0.1f, 0.85f, 0f), 0f, 0.22f);
        if (fruit != null) fruit.SetParent(m.Body, true);
    }

    // Every corridor is a gauntlet that spans its whole width: three or four moving hazards in a row, so
    // there is no way round them, only through, with timing, jumping and crouching.
    public static void Place(int chapter)
    {
        Hazard.ResetHints();
        Hazard.Scale = chapter <= 1 ? 1.2f : chapter == 2 ? 1.35f : 1.5f;
        float bz0 = LevelBuilder.B.z0, bz1 = LevelBuilder.B.z1, dz0 = LevelBuilder.D.z0, dz1 = LevelBuilder.D.z1;
        if (chapter == 1)
        {
            // corridor B: a sack swinging from a beam, a food cart pushed across the alley, melons rolling off a stall
            Pendulum.Create(new Vector3(20.3f, 0f, 0f), 4.4f, 1.3f, 55f, 2.0f, "sack", new Vector3(0.7f, 0.7f, 0.7f));
            CrateCart(new Vector3(22.9f, 0f, bz0 + 0.75f), new Vector3(22.9f, 0f, bz1 - 0.75f), 2.6f, 0.35f);
            Roller.Create(new Vector3(25.2f, 0f, bz1 - 0.2f), new Vector3(25.2f, 0f, bz0 - 0.4f), 1.4f, 4.8f, 0.55f, "c_green");
            // corridor D: barrels down the alley, a shutter pole sweeping at knee height, the low beam,
            // hot oil spitting from a frying stall, the lantern swinging at head height
            Roller.Create(new Vector3(59.6f, 0f, dz0 + 0.2f), new Vector3(59.6f, 0f, dz1 + 0.4f), 1.5f, 4.8f, 0.7f, "wood", 0.6f);
            Sweeper.Create(new Vector3(61.9f, 0f, dz0 + 0.3f), 5.4f, 0.45f, 0f, 60f, 2.0f, "wood").hintKey = "A swinging pole!  JUMP over it";
            var oil = Vent.Create(new Vector3(66.1f, 0f, 0f), 3.2f, 1.2f, 0.5f);
            oil.hintKey = "Hot oil!  Wait for the splash to stop, then run past";
            Pendulum.Create(new Vector3(68.4f, 0f, 0f), 4.4f, 1.3f, 52f, 1.8f, "lantern_red", new Vector3(0.5f, 0.6f, 0.5f), 0.3f);
            // passage to the boss: barrels and a second cart
            Roller.Create(new Vector3(78.4f, 0f, 8.8f), new Vector3(83.8f, 0f, 8.8f), 2.0f, 4.4f, 0.7f, "wood", 1.1f);
            CrateCart(new Vector3(79.2f, 0f, 12.2f), new Vector3(82.8f, 0f, 12.2f), 2.4f, 0.5f);
        }
        else if (chapter == 2)
        {
            // corridor B: steam, a hydraulic press, a conveyor of crates
            Vent.Create(new Vector3(19.9f, 0f, 0f), 3.0f, 1.2f, 0.4f);
            Press.Create(new Vector3(22.3f, 0f, 0f), bz1 - bz0, 3.0f);
            Conveyor.Create(new Vector3(24.9f, 0f, bz1 - 0.1f), new Vector3(24.9f, 0f, bz0 + 0.1f), 1.3f, 2.9f,
                new[] { "factory__box-small", "survival__box", "factory__box-large" }, 0.6f);
            // corridor D: the robot arm at head height, tyres rolling, the low door, a second press, steam
            var arm = Sweeper.Create(new Vector3(60.4f, 0f, dz0 + 0.35f), 5.2f, 1.5f, 0f, 60f, 2.1f, "hazard");
            arm.hintKey = "A robot arm!  Hold CROUCH to duck under it";
            Roller.Create(new Vector3(62.2f, 0f, dz1 - 0.2f), new Vector3(62.2f, 0f, dz0 - 0.4f), 1.5f, 5f, 0.7f, "tire", 0.3f).hintKey = "Rolling tyres!  JUMP over them";
            Press.Create(new Vector3(66.4f, 0f, 0f), dz1 - dz0, 2.8f, 1.3f);
            Vent.Create(new Vector3(68.7f, 0f, 0f), 3.2f, 1.3f, 0.7f);
            // passage: the loader
            Mover.Create(new Vector3(79.4f, 0f, 9.3f), new Vector3(82.6f, 0f, 9.3f), 2.8f, 1.0f, "car__tractor-shovel", new Vector3(2.4f, 2.2f, 1.6f), "car_yellow");
        }
        else if (chapter == 3)
        {
            // corridor B: suitcases sliding down the ramp, automatic ticket gates, the luggage belt
            Roller.Create(new Vector3(19.9f, 0f, bz0 - 0.2f), new Vector3(19.9f, 0f, bz1 + 0.4f), 1.4f, 5.2f, 0.6f, "car_red", 0.2f).hintKey = "Runaway luggage!  JUMP over it";
            Gates.Create(new Vector3(21.9f, 0f, 0f), bz1 - bz0, 3.6f);
            Conveyor.Create(new Vector3(24.8f, 0f, bz1 - 0.1f), new Vector3(24.8f, 0f, bz0 + 0.1f), 1.2f, 3.1f,
                new[] { "survival__chest", "furniture__cardboardBoxClosed", "survival__box" }, 0.6f);
            // corridor D: the live floor, a cleaning cart, the low sign, a gate arm at knee height
            Sparks.Create(new Vector3(60.4f, 0f, 0f), new Vector2(2.2f, dz1 - dz0), 3.0f, 1.3f);
            Mover.Create(new Vector3(62.4f, 0f, dz0 + 0.8f), new Vector3(62.4f, 0f, dz1 - 0.8f), 2.8f, 0.3f,
                "ph__utility_box_01", new Vector3(1.1f, 1.2f, 0.9f), "car_blue").hintKey = "A service cart!  Slip past behind it";
            Gates.Create(new Vector3(66.3f, 0f, 0f), dz1 - dz0, 3.2f, 1.1f);
            Sweeper.Create(new Vector3(68.6f, 0f, dz0 + 0.25f), 5.4f, 0.45f, 0f, 60f, 1.9f, "hazard");
            // passage: a baggage cart
            Mover.Create(new Vector3(79.4f, 0f, 9.3f), new Vector3(82.6f, 0f, 9.3f), 3.0f, 0.9f, "train__train-carriage-flatbed", new Vector3(2.6f, 1.3f, 1.6f), "car_blue");
        }
    }
}
