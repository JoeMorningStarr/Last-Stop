using System.Collections.Generic;
using UnityEngine;

// Designed obstacles for the workshop and the station (see Hazards.cs for the base and the simpler ones).
//  Press:    a hydraulic press across the corridor; red light and hiss, then it slams down. Pass while it is up.
//  Conveyor: a belt across the corridor carrying crates or suitcases; jump the loads (they are low).
//  Mover:    a cart / forklift driving back and forth across a passage; wait for it.
//  Gates:    automatic gates that slide shut every few seconds; get through while they are open.
//  Sparks:   an electrified floor plate that crackles, then shocks.

public class Press : Hazard
{
    Transform head; float cycle, offset, top, bottom, width; Light warn; float lastSlam = -1f;

    public static Press Create(Vector3 groundPos, float width, float cycle, float offset = 0f)
    {
        var go = new GameObject("HydraulicPress");
        go.transform.SetParent(Kit.Dyn, false);
        go.transform.position = groundPos;
        var p = go.AddComponent<Press>();
        p.cycle = cycle; p.offset = offset; p.width = width; p.top = 2.6f; p.bottom = 0.15f;
        // frame: two machine columns and a top beam
        foreach (float s in new[] { -1f, 1f })
        {
            var col = groundPos + new Vector3(0f, 0f, s * (width * 0.5f + 0.45f));
            if (Props.Has("factory__machine-fortified")) Props.PlaceFit("factory__machine-fortified", col, 0f, new Vector3(1.4f, 3.6f, 0.9f));
            else Kit.Box(col + Vector3.up * 1.8f, new Vector3(1.4f, 3.6f, 0.9f), "metal_panel", 1f);
            Kit.Blocker(col + Vector3.up * 1.8f, new Vector3(1.4f, 3.6f, 0.9f));
        }
        Kit.Box(groundPos + Vector3.up * 3.75f, new Vector3(1.5f, 0.5f, width + 1.8f), "hazard", 1f);
        Kit.Box(groundPos + Vector3.up * 0.02f, new Vector3(1.6f, 0.04f, width), "hazard", 1f);
        // the moving head with its piston rods
        p.head = new GameObject("Head").transform; p.head.SetParent(go.transform, false);
        Kit.Box(Vector3.zero, new Vector3(1.3f, 0.5f, width - 0.1f), "metal_panel", 1f, false, default(Vector3), p.head);
        Kit.Box(new Vector3(0f, -0.27f, 0f), new Vector3(1.32f, 0.06f, width - 0.1f), "hazard", 1f, false, default(Vector3), p.head);
        foreach (float s in new[] { -1f, 1f }) Kit.Box(new Vector3(0f, 1.4f, s * width * 0.25f), new Vector3(0.22f, 2.6f, 0.22f), "metal", 0f, false, default(Vector3), p.head);
        p.warn = Kit.Lamp(groundPos + new Vector3(-0.9f, 3.4f, 0f), new Color(1f, 0.15f, 0.1f), 7f, 0f);
        p.hintKey = "Hydraulic press!  Run through while it is up";
        p.damage = 18f;
        return p;
    }

    void Update()
    {
        float t = Mathf.Repeat(Time.time + offset, cycle);
        float down = 0.18f, hold = 0.45f, up = 0.8f;
        float slamAt = cycle - (down + hold + up);
        float y;
        if (t < slamAt) y = top;
        else if (t < slamAt + down) y = Mathf.Lerp(top, bottom, (t - slamAt) / down);
        else if (t < slamAt + down + hold) y = bottom;
        else y = Mathf.Lerp(bottom, top, (t - slamAt - down - hold) / up);
        head.localPosition = new Vector3(0f, y + 0.25f, 0f);
        bool warning = t > slamAt - 0.9f && t < slamAt + down;
        if (warn != null) warn.intensity = warning ? (Mathf.Sin(Time.time * 30f) > 0f ? 3f : 0.3f) : 0f;
        if (t >= slamAt + down && t < slamAt + down + 0.05f && Time.time - lastSlam > 0.5f)
        {
            lastSlam = Time.time;
            Sfx.PlayAt(Sfx.Kind.AmbMetal, transform.position + Vector3.up, 0.9f, 6f, 40f, 0.05f);
            if (GameManager.I != null && GameManager.I.Player != null && (GameManager.I.Player.transform.position - transform.position).magnitude < 9f) GameManager.I.Shake(0.15f);
        }
        if (y < 1.9f)   // low enough to hit anyone under it, crouching or not
            foreach (var f in Fighter.All.ToArray())
            {
                if (f == null || !f.Alive) continue;
                Vector3 d = f.transform.position - transform.position;
                if (Mathf.Abs(d.x) < 0.65f + f.Radius && Mathf.Abs(d.z) < width * 0.5f)
                    f.HazardHit(f.team == 0 ? damage : damage * 2f, new Vector3(Mathf.Sign(d.x == 0f ? 1f : d.x) * 6f, 0f, 0f));
            }
        Hint(transform.position);
    }
}

public class Conveyor : Hazard
{
    Vector3 from, to; float interval, speed; string[] loads; float loadSize, next; int n;
    readonly List<Transform> items = new List<Transform>();
    readonly List<Transform> rollers = new List<Transform>();

    public static Conveyor Create(Vector3 start, Vector3 end, float interval, float speed, string[] loadModels, float loadSize, float delay = 0f)
    {
        var go = new GameObject("Conveyor");
        go.transform.SetParent(Kit.Dyn, false);
        go.transform.position = (start + end) * 0.5f;
        var c = go.AddComponent<Conveyor>();
        c.from = start; c.to = end; c.interval = interval; c.speed = speed; c.loads = loadModels; c.loadSize = loadSize;
        c.next = Time.time + 0.5f + delay;
        Vector3 dir = (end - start); float len = dir.magnitude; dir /= len;
        float yaw = Quaternion.LookRotation(dir).eulerAngles.y;
        // belt bed, side rails and rollers
        Kit.Box(go.transform.position + Vector3.up * 0.09f, new Vector3(1.1f, 0.18f, len), "metal_panel", 1f, false, new Vector3(0f, yaw, 0f));
        Kit.Box(go.transform.position + Vector3.up * 0.185f, new Vector3(0.9f, 0.01f, len), "dark", 0f, false, new Vector3(0f, yaw, 0f));
        foreach (float s in new[] { -1f, 1f })
            Kit.Box(go.transform.position + Vector3.Cross(Vector3.up, dir) * s * 0.55f + Vector3.up * 0.22f, new Vector3(0.08f, 0.12f, len), "hazard", 1f, false, new Vector3(0f, yaw, 0f));
        c.hintKey = "A conveyor belt!  JUMP over the loads";
        c.damage = 9f;
        return c;
    }

    void Update()
    {
        Vector3 dir = to - from; float total = dir.magnitude; dir /= Mathf.Max(0.001f, total);
        if (Time.time >= next)
        {
            next = Time.time + interval * (0.85f + 0.3f * Mathf.Repeat(n * 0.618f, 1f));
            string m = loads[n % loads.Length]; n++;
            Transform it = Props.Has(m) ? Props.Place(m, from + Vector3.up * 0.19f, Quaternion.LookRotation(dir).eulerAngles.y + (n % 2) * 90f, loadSize, transform) : null;
            if (it == null)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Kit.Kill(g.GetComponent<Collider>());
                g.transform.SetParent(transform, false); g.transform.localScale = Vector3.one * loadSize * 0.8f;
                g.transform.position = from + Vector3.up * (0.19f + loadSize * 0.4f);
                g.GetComponent<Renderer>().sharedMaterial = Kit.M("wood");
                it = g.transform;
            }
            items.Add(it);
        }
        for (int i = items.Count - 1; i >= 0; i--)
        {
            var t = items[i];
            if (t == null) { items.RemoveAt(i); continue; }
            t.position += dir * speed * Time.deltaTime;
            HitTest(t.position, loadSize * 0.5f, 0f, 0.19f + loadSize * 0.8f, dir * 5f);
            if (Vector3.Dot(t.position - from, dir) > total) { Destroy(t.gameObject); items.RemoveAt(i); }
        }
        // the belt also carries anyone standing on it a little
        foreach (var f in Fighter.All.ToArray())
        {
            if (f == null || !f.Alive || f.FeetY > 0.4f) continue;
            Vector3 p = f.transform.position - from;
            float along = Vector3.Dot(p, dir), side = Vector3.Cross(dir, p).y;
            if (along > 0f && along < total && Mathf.Abs(side) < 0.55f) f.transform.position += dir * speed * 0.5f * Time.deltaTime;
        }
        Hint(transform.position);
    }
}

public class Mover : Hazard
{
    Vector3 a, b; float speed, wait; Transform body; bool toB = true; float waitUntil; Vector3 size;
    public Transform Body { get { return body; } }

    public static Mover Create(Vector3 a, Vector3 b, float speed, float wait, string model, Vector3 dims, string fallbackMat, bool beaconLight = true)
    {
        var go = new GameObject("Mover");
        go.transform.SetParent(Kit.Dyn, false);
        go.transform.position = a;
        var m = go.AddComponent<Mover>();
        m.a = a; m.b = b; m.speed = speed; m.wait = wait; m.size = dims;
        float yaw = Quaternion.LookRotation(b - a).eulerAngles.y - 90f;   // vehicles: front is +X
        Transform body = Props.Has(model) ? Props.PlaceFit(model, a, yaw, dims, go.transform) : null;
        if (body == null) body = Kit.Box(a + Vector3.up * dims.y * 0.5f, dims, fallbackMat, 1f, false, new Vector3(0f, yaw, 0f), go.transform).transform;
        m.body = body;
        if (beaconLight)
        {
            var beacon = Kit.Lamp(a + Vector3.up * (dims.y + 0.3f), new Color(1f, 0.6f, 0.1f), 6f, 1.5f, true);
            beacon.transform.SetParent(body, true);
        }
        m.hintKey = "Watch the traffic!  Wait for it to pass";
        m.damage = 14f;
        return m;
    }

    void Update()
    {
        Vector3 target = toB ? b : a;
        Vector3 d = target - body.position; d.y = 0f;
        if (Time.time >= waitUntil)
        {
            if (d.magnitude < 0.1f) { toB = !toB; waitUntil = Time.time + wait; }
            else body.position += d.normalized * Mathf.Min(d.magnitude, speed * Time.deltaTime);
        }
        Vector3 dir = (b - a).normalized * (toB ? 1f : -1f);
        HitTest(body.position, Mathf.Max(size.x, size.z) * 0.5f, 0f, size.y, dir * 7f);
        Hint(body.position);
    }
}

public class Gates : Hazard
{
    Transform left, right; float cycle, width, offset; float openW;

    public static Gates Create(Vector3 center, float width, float cycle, float offset = 0f)
    {
        var go = new GameObject("AutoGates");
        go.transform.SetParent(Kit.Dyn, false);
        go.transform.position = center;
        var g = go.AddComponent<Gates>();
        g.cycle = cycle; g.width = width; g.offset = offset; g.openW = width * 0.5f;
        // posts at the walls and an overhead frame with a light
        foreach (float s in new[] { -1f, 1f })
            Kit.Box(center + new Vector3(0f, 1.2f, s * (width * 0.5f + 0.1f)), new Vector3(0.4f, 2.4f, 0.2f), "metal_panel", 1f);
        Kit.Box(center + new Vector3(0f, 2.45f, 0f), new Vector3(0.45f, 0.18f, width + 0.4f), "hazard", 1f);
        g.left = new GameObject("GateL").transform; g.left.SetParent(go.transform, false);
        g.right = new GameObject("GateR").transform; g.right.SetParent(go.transform, false);
        Kit.Box(new Vector3(0f, 0.75f, 0f), new Vector3(0.12f, 1.1f, width * 0.5f), "glass", 0f, false, default(Vector3), g.left);
        Kit.Box(new Vector3(0f, 0.75f, 0f), new Vector3(0.12f, 1.1f, width * 0.5f), "glass", 0f, false, default(Vector3), g.right);
        Kit.Box(new Vector3(0.07f, 1.0f, 0f), new Vector3(0.02f, 0.1f, width * 0.5f), "bulb_r", 0f, false, default(Vector3), g.left);
        Kit.Box(new Vector3(0.07f, 1.0f, 0f), new Vector3(0.02f, 0.1f, width * 0.5f), "bulb_r", 0f, false, default(Vector3), g.right);
        g.hintKey = "Automatic gates!  Get through while they are open";
        g.damage = 10f;
        return g;
    }

    void Update()
    {
        float t = Mathf.Repeat(Time.time + offset, cycle);
        // open most of the time, then slide shut, stay shut, slide open
        float shutStart = cycle * 0.55f, shutEnd = cycle * 0.68f, openStart = cycle * 0.85f;
        float closed = t < shutStart ? 0f : t < shutEnd ? (t - shutStart) / (shutEnd - shutStart) : t < openStart ? 1f : 1f - (t - openStart) / (cycle - openStart);
        closed = Mathf.SmoothStep(0f, 1f, closed);
        float half = width * 0.25f;   // centre of each half-gate when closed
        float slide = (1f - closed) * openW;
        left.localPosition = new Vector3(0f, 0f, -half - slide);
        right.localPosition = new Vector3(0f, 0f, half + slide);
        if (closed > 0.1f && closed < 0.95f && t < openStart)   // closing on someone
        {
            HitTest(left.position + Vector3.forward * half, 0.35f, 0f, 1.5f, Vector3.left * 5f);
            HitTest(right.position - Vector3.forward * half, 0.35f, 0f, 1.5f, Vector3.left * 5f);
        }
        if (closed > 0.9f)
            foreach (var f in Fighter.All.ToArray())   // closed gates block the way
            {
                if (f == null || !f.Alive) continue;
                Vector3 d = f.transform.position - transform.position;
                if (Mathf.Abs(d.x) < 0.25f + f.Radius && Mathf.Abs(d.z) < width * 0.5f)
                    f.transform.position = new Vector3(transform.position.x + Mathf.Sign(d.x == 0f ? -1f : d.x) * (0.26f + f.Radius), f.transform.position.y, f.transform.position.z);
            }
        Hint(transform.position);
    }
}

public class Sparks : Hazard
{
    float cycle, on, offset; ParticleSystem ps; Light glow;

    public static Sparks Create(Vector3 groundPos, Vector2 size, float cycle, float on, float offset = 0f)
    {
        var go = new GameObject("LiveFloor");
        go.transform.SetParent(Kit.Dyn, false);
        go.transform.position = groundPos;
        var s = go.AddComponent<Sparks>();
        s.cycle = cycle; s.on = on; s.offset = offset;
        Kit.Box(groundPos + Vector3.up * 0.02f, new Vector3(size.x, 0.04f, size.y), "metal_panel", 1f);
        Kit.Box(groundPos + Vector3.up * 0.045f, new Vector3(size.x - 0.2f, 0.01f, size.y - 0.2f), "glass", 0f);
        s.ps = Life.Particles(go.transform, groundPos + Vector3.up * 0.1f, new Color(0.55f, 0.8f, 1f), 0f, 3.5f, 0.06f, 0.35f, 1.2f, 80f, 150);
        var sh = s.ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(size.x, size.y, 0.1f);
        s.glow = Kit.Lamp(groundPos + Vector3.up * 0.8f, new Color(0.45f, 0.7f, 1f), 7f, 0f);
        s.hintKey = "Live wires!  Cross when the sparks stop";
        s.damage = 12f;
        s.size = size;
        return s;
    }
    Vector2 size;

    void Update()
    {
        float t = Mathf.Repeat(Time.time + offset, cycle);
        bool live = t > cycle - on, warn = t > cycle - on - 0.8f && !live;
        if (live) ps.Emit(8); else if (warn && Random.value < 0.3f) ps.Emit(1);
        if (glow != null) glow.intensity = live ? Random.Range(1.5f, 3.5f) : warn ? 0.4f : 0f;
        if (live)
            foreach (var f in Fighter.All.ToArray())
            {
                if (f == null || !f.Alive || f.FeetY > 0.35f) continue;   // jumping over it is safe
                Vector3 d = f.transform.position - transform.position;
                if (Mathf.Abs(d.x) < size.x * 0.5f && Mathf.Abs(d.z) < size.y * 0.5f)
                    f.HazardHit(f.team == 0 ? damage : damage * 2f, new Vector3(Mathf.Sign(d.x == 0f ? -1f : d.x) * 5f, 0f, 0f));
            }
        Hint(transform.position);
    }
}

// Boxes riding a conveyor belt as decoration (no harm), and a spinning cog.
public class BeltFlow : MonoBehaviour
{
    public Vector3 from, to; public float speed = 1f, spacing = 1.6f; public string[] models; public float size = 0.6f;
    readonly List<Transform> items = new List<Transform>(); float acc;
    void Update()
    {
        Vector3 dir = to - from; float len = dir.magnitude; dir /= Mathf.Max(0.001f, len);
        acc += speed * Time.deltaTime;
        if (acc >= spacing || items.Count == 0)
        {
            acc = 0f;
            var m = models[items.Count % models.Length];
            var t = Props.Has(m) ? Props.Place(m, from, Random.Range(0f, 360f), size, transform) : null;
            if (t != null) items.Add(t);
        }
        for (int i = items.Count - 1; i >= 0; i--)
        {
            var t = items[i];
            t.position += dir * speed * Time.deltaTime;
            if (Vector3.Dot(t.position - from, dir) > len) { Destroy(t.gameObject); items.RemoveAt(i); }
        }
    }
}

public class Spin : MonoBehaviour
{
    public float speed = 40f; public Vector3 axis = Vector3.forward;
    void Update() { transform.Rotate(axis, speed * Time.deltaTime, Space.Self); }
}
