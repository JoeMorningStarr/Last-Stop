using System.Collections.Generic;
using UnityEngine;

// Something the player can punch apart: a crate (drops a pickup) or a boarded-up doorway (opens a secret).
public class Breakable : MonoBehaviour
{
    public static readonly List<Breakable> All = new List<Breakable>();
    public static int CratesTotal, CratesBroken;
    public int hits = 2;
    public PickKind drop = PickKind.Points;
    public bool dropsPickup = true;
    public bool bag;                       // training punching bag: never breaks, just swings
    public static event System.Action<Breakable, AttackDef> Struck;
    float swing, swingVel;
    Vector3 baseScale; float punch; Collider col;
    public Vector2Int key; // where it stood, so a checkpoint remembers it was broken

    public static Breakable Create(Transform parent, Vector3 pos, PickKind drop)
    {
        var go = LevelBuilder.TB(parent, pos + Vector3.up * 0.45f, Vector3.one * 0.9f, "wood", 0.9f, true,
            new Vector3(0f, Random.Range(-20f, 20f), 0f));
        go.name = "Crate";
        // show a real wooden crate model in place of the plain cube (the cube stays as the hit box)
        if (Props.Has("survival__box"))
        {
            var model = Props.PlaceFit("survival__box", pos, Random.Range(-20f, 20f), new Vector3(0.95f, 0.95f, 0.95f), go.transform);
            if (model != null) go.GetComponent<Renderer>().enabled = false;
        }
        var b = go.AddComponent<Breakable>();
        b.drop = drop;
        CratesTotal++;
        return b;
    }

    // Wooden boards across a doorway. 'size' is width (x), height (y), thickness (z).
    public static Breakable CreateBarrier(Transform parent, Vector3 groundPos, Vector3 size, string mat = "wood")
    {
        var go = LevelBuilder.TB(parent, groundPos + Vector3.up * size.y * 0.5f, size, mat, mat == "wood" ? 0.7f : 3f, true);
        go.name = "Boards";
        var b = go.AddComponent<Breakable>();
        b.hits = 4; b.dropsPickup = false;
        return b;
    }

    // A heavy bag hanging from a frame (training). 'groundPos' is the floor under it.
    public static Breakable CreateBag(Transform parent, Vector3 groundPos, string mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "PunchBag";
        go.transform.SetParent(parent, false);
        go.transform.position = groundPos + Vector3.up * 1.25f;
        go.transform.localScale = new Vector3(0.62f, 0.62f, 0.62f);
        var ga = GameAssets.I;
        if (ga != null) go.GetComponent<Renderer>().sharedMaterial = ga.M(mat);
        var b = go.AddComponent<Breakable>();
        b.bag = true; b.dropsPickup = false; b.hits = 999999;
        return b;
    }

    void Awake() { baseScale = transform.localScale; col = GetComponent<Collider>(); key = Checkpoint.Key(transform.position); }
    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public Vector3 Closest(Vector3 p) { return col != null ? col.ClosestPoint(p) : transform.position; }

    public void Hit(int power, AttackDef def = null)
    {
        if (bag)
        {
            punch = 1f;
            swingVel += (power > 1 ? 14f : 8f) * (Random.value < 0.5f ? 1f : -1f);
            Sfx.Play(power > 1 ? Sfx.Kind.HeavyHit : Sfx.Kind.Hit, 0.8f);
            HitFx.Spark(transform.position + Vector3.up * 0.25f, power > 1, false);
            if (Struck != null) Struck(this, def);
            return;
        }
        hits -= power;
        punch = 1f;
        if (hits > 0) { Sfx.Play(Sfx.Kind.Crate); return; }
        Sfx.Play(Sfx.Kind.Break);
        Checkpoint.LiveGone.Add(key);
        var mat = GetComponent<Renderer>().sharedMaterial;
        Bounds bnd = col != null ? col.bounds : new Bounds(transform.position, Vector3.one);
        int pieces = dropsPickup ? 6 : 12;
        for (int i = 0; i < pieces; i++)
        {
            var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
            d.name = "Debris";
            d.transform.position = new Vector3(Random.Range(bnd.min.x, bnd.max.x), Random.Range(bnd.min.y, bnd.max.y), Random.Range(bnd.min.z, bnd.max.z));
            d.transform.localScale = new Vector3(Random.Range(0.15f, 0.5f), Random.Range(0.08f, 0.2f), Random.Range(0.15f, 0.3f));
            d.transform.rotation = Random.rotation;
            d.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(d.GetComponent<Collider>());
            var rb = d.AddComponent<Rigidbody>();
            rb.velocity = new Vector3(Random.Range(-3f, 3f), Random.Range(3f, 6f), Random.Range(-3f, 3f));
            rb.angularVelocity = Random.insideUnitSphere * 10f;
            Destroy(d, 1.3f);
        }
        if (dropsPickup)
        {
            Pickup.Create(new Vector3(transform.position.x, 0f, transform.position.z), drop);
            CratesBroken++;
            if (CratesTotal > 0 && CratesBroken >= CratesTotal) Achievements.Unlock("crates");
            if (GameManager.I != null) GameManager.I.AddScore(20);
        }
        Destroy(gameObject);
    }

    void Update()
    {
        if (punch > 0f)
        {
            punch = Mathf.Max(0f, punch - Time.deltaTime * 6f);
            transform.localScale = baseScale * (1f + 0.08f * punch);
        }
        if (bag)
        {
            // damped swing after a punch
            swingVel += -swing * 60f * Time.deltaTime - swingVel * 4f * Time.deltaTime;
            swing += swingVel * Time.deltaTime;
            transform.localRotation = Quaternion.Euler(swing, 0f, swing * 0.6f);
        }
    }
}

public enum PickKind { Medkit, Points, Power, Pipe }

// Keeps a quad turned toward the camera.
public class Billboard : MonoBehaviour
{
    void LateUpdate()
    {
        var c = Camera.main;
        if (c != null) transform.rotation = Quaternion.LookRotation(transform.position - c.transform.position, Vector3.up);
    }
}

// Medkit (goes into the bag), power-up (goes into the bag) or points. Walk over it to collect.
public class Pickup : MonoBehaviour
{
    public PickKind kind;
    public const int Points = 250;
    public static readonly List<Pickup> All = new List<Pickup>();
    public Vector2Int key;
    void OnDestroy() { All.Remove(this); }
    float age; Transform visual;

    static GameObject Part(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, string mat, Vector3 euler = default(Vector3))
    {
        var go = GameObject.CreatePrimitive(t);
        Kit.Kill(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localRotation = Quaternion.Euler(euler);
        var ga = GameAssets.I;
        if (ga != null) go.GetComponent<Renderer>().sharedMaterial = ga.M(mat);
        return go;
    }

    public static Pickup Create(Vector3 groundPos, PickKind kind)
    {
        var root = new GameObject(kind + "Pickup");
        root.transform.position = groundPos;
        var vis = new GameObject("Visual").transform;
        vis.SetParent(root.transform, false);
        Color glow;
        if (kind == PickKind.Pipe)
        {
            // a metal pipe lying across, slowly turning
            Part(PrimitiveType.Cylinder, vis, Vector3.zero, new Vector3(0.07f, 0.45f, 0.07f), "metal", new Vector3(0f, 0f, 75f));
            glow = new Color(0.7f, 0.85f, 1f);
        }
        else if (kind == PickKind.Points)
        {
            // gold coin spinning on its edge
            Part(PrimitiveType.Cylinder, vis, Vector3.zero, new Vector3(0.42f, 0.035f, 0.42f), "pickup_points", new Vector3(90f, 0f, 0f));
            glow = new Color(1f, 0.8f, 0.2f);
        }
        else
        {
            // a floating picture of the item (same icon as the HUD), always facing the camera
            var icon = Part(PrimitiveType.Quad, vis, Vector3.zero, Vector3.one * 0.7f, kind == PickKind.Medkit ? "icon_medkit" : "icon_bolt");
            icon.AddComponent<Billboard>();
            glow = kind == PickKind.Medkit ? new Color(1f, 0.3f, 0.3f) : new Color(1f, 0.85f, 0.25f);
        }
        // soft glowing circle on the ground so it reads as "pick me up"
        var halo = Part(PrimitiveType.Quad, root.transform, new Vector3(0f, 0.04f, 0f), Vector3.one * 1.3f, "soft", new Vector3(90f, 0f, 0f));
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor("_TintColor", new Color(glow.r, glow.g, glow.b, 0.5f));
        halo.GetComponent<Renderer>().SetPropertyBlock(mpb);
        var l = new GameObject("Glow").AddComponent<Light>();
        l.transform.SetParent(root.transform, false); l.transform.localPosition = new Vector3(0f, 0.8f, 0f);
        l.type = LightType.Point; l.color = glow; l.range = 2.5f; l.intensity = 1.2f; l.shadows = LightShadows.None;
        var p = root.AddComponent<Pickup>();
        p.kind = kind; p.visual = vis;
        p.key = Checkpoint.Key(groundPos); All.Add(p);
        return p;
    }

    float lastFullNote = -10f;
    void TellFull(string msg)
    {
        if (Time.time - lastFullNote < 3f || GameManager.I == null) return;
        lastFullNote = Time.time;
        GameManager.I.Notify(msg, 2.5f);
    }

    void Update()
    {
        age += Time.deltaTime;
        if (visual != null)
        {
            if (kind == PickKind.Points || kind == PickKind.Pipe) visual.Rotate(0f, (kind == PickKind.Pipe ? 70f : 150f) * Time.deltaTime, 0f, Space.World);
            visual.localPosition = new Vector3(0f, 0.7f + Mathf.Sin(age * 4f) * 0.1f, 0f);
        }
        if (age < 0.4f || GameManager.I == null) return;
        var pl = GameManager.I.Player;
        if (pl == null || !pl.Alive) return;
        Vector3 d = pl.transform.position - transform.position; d.y = 0f;
        if (d.magnitude > 1.1f) return;
        var inv = pl.GetComponent<Inventory>();
        if (kind == PickKind.Medkit)
        {
            if (inv != null && inv.AddMedkit()) GameManager.I.Notify("MEDKIT  +1   (1 / D-pad left)");
            else if (pl.health < pl.maxHealth) pl.health = Mathf.Min(pl.maxHealth, pl.health + Tuning.MedkitHeal); // bag full: use it now
            else { TellFull(Loc.F("MEDKIT BAG FULL ({0}/{0}) - it will wait here", Tuning.MaxMedkits)); return; }
            Sfx.Play(Sfx.Kind.Medkit);
        }
        else if (kind == PickKind.Power)
        {
            if (inv == null || !inv.AddPower()) { TellFull(Loc.F("You already carry a power-up - use it first ({0})", Controls.KeyLabel(Controls.Key(Act.Power)))); return; }
            GameManager.I.Notify("POWER-UP  +1   (2 / D-pad right)");
            Sfx.Play(Sfx.Kind.Pickup);
        }
        else if (kind == PickKind.Pipe)
        {
            if (pl.weaponHits > 0) { TellFull("You already hold a pipe"); return; }
            pl.EquipWeapon(Tuning.PipeHits);
            GameManager.I.Notify(Loc.F("PIPE!  Longer reach and harder hits for {0} hits", Tuning.PipeHits), 2.5f);
            Sfx.Play(Sfx.Kind.Pickup);
        }
        else
        {
            GameManager.I.AddScore(Points);
            Sfx.Play(Sfx.Kind.Coins);
        }
        Checkpoint.LiveGone.Add(key);
        Destroy(gameObject);
    }
}

// Roof and walls over a secret room: from outside it is just another closed building.
// When the player steps into the doorway or the room, the block disappears so the room can be seen.
public class SecretCover : MonoBehaviour
{
    LevelBuilder.R[] reveal; Renderer[] rs; bool shown = true;

    public static SecretCover Create(Transform parent, LevelBuilder.R area, float height, string mat, params LevelBuilder.R[] revealWhenInside)
    {
        var go = new GameObject("SecretCover");
        go.transform.SetParent(parent, false);
        var c = go.AddComponent<SecretCover>();
        float cx = (area.x0 + area.x1) * 0.5f, cz = (area.z0 + area.z1) * 0.5f;
        LevelBuilder.TB(go.transform, new Vector3(cx, height * 0.5f, cz), new Vector3(area.W, height, area.D), mat, 3f);
        LevelBuilder.TB(go.transform, new Vector3(cx, height + 0.1f, cz), new Vector3(area.W + 0.3f, 0.2f, area.D + 0.3f), "stone", 3f);
        LevelBuilder.TB(go.transform, new Vector3(cx + area.W * 0.2f, height + 0.6f, cz), new Vector3(0.8f, 1f, 0.8f), "metal", 1f); // a water tank on the roof
        c.reveal = revealWhenInside;
        c.rs = go.GetComponentsInChildren<Renderer>();
        return c;
    }

    void Update()
    {
        var gm = GameManager.I;
        if (gm == null || gm.Player == null || reveal == null) return;
        Vector3 p = gm.Player.transform.position;
        bool inside = false;
        foreach (var r in reveal) if (r.Contains(p, -0.4f)) { inside = true; break; }
        if (inside == !shown) return;
        shown = !inside;
        foreach (var r in rs) if (r != null) r.enabled = shown;
    }
}
