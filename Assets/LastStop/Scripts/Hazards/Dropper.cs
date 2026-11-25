using System.Collections;
using UnityEngine;

// Danger from above in the middle of a fight: a red circle marks the spot near a player, and a moment later
// something heavy lands there (pots off a balcony in the market, crates off the crane in the workshop,
// luggage off the overhead racks in the station). It hurts anyone under it, enemies included (double).
public class Dropper : MonoBehaviour
{
    static Dropper active;
    LevelBuilder.R area; int chapter; float every, warn, next;
    static bool hinted;

    static readonly string[][] Loads =
    {
        new[] { "ph__ceramic_pot", "ph__brass_pot_01", "ph__planter_pot_clay", "ph__wooden_bucket_01" },
        new[] { "ph__ceramic_pot", "ph__brass_pot_01", "ph__planter_pot_clay", "ph__wooden_bucket_01" },
        new[] { "ph__metal_tool_chest", "ph__wooden_crate_02", "ph__barrel_02", "factory__box-large", "ph__small_lpg_tank" },
        new[] { "ph__vintage_suitcase", "ph__plastic_crate_02", "ph__cardboard_box_01", "survival__chest" },
    };

    public static void Begin(Transform root, LevelBuilder.R area, int chapter, bool boss)
    {
        Stop();
        if (chapter < 1 || root == null) return;
        active = new GameObject("FallingHazards").AddComponent<Dropper>();
        active.transform.SetParent(root, false);
        active.area = area; active.chapter = chapter;
        // more often in later chapters and during the boss fight
        active.every = (chapter == 1 ? 7.5f : chapter == 2 ? 6f : 5f) * (boss ? 0.8f : 1f) / Mathf.Max(1f, 0.75f + 0.25f * Tuning.Players);
        active.warn = chapter == 3 ? 0.85f : 1.0f;
        active.next = Time.time + 4f;
    }

    public static void Stop()
    {
        if (active != null) Destroy(active.gameObject);
        active = null;
    }

    void Update()
    {
        if (BossIntro.Playing || Time.timeScale == 0f || Time.time < next) return;
        next = Time.time + Random.Range(every * 0.8f, every * 1.25f);
        Vector3 t;
        if (PickTarget(out t)) StartCoroutine(Drop(t));
    }

    bool PickTarget(out Vector3 t)
    {
        t = Vector3.zero;
        var players = Fighter.All.FindAll(f => f != null && f.team == 0 && f.Alive);
        if (players.Count == 0) return false;
        var f0 = players[Random.Range(0, players.Count)];
        Vector2 o = Random.insideUnitCircle * 1.6f;
        t = f0.transform.position + new Vector3(o.x, 0f, o.y);
        t.x = Mathf.Clamp(t.x, area.x0 + 1f, area.x1 - 1f);
        t.z = Mathf.Clamp(t.z, area.z0 + 1f, area.z1 - 1f);
        t.y = 0f;
        return true;
    }

    IEnumerator Drop(Vector3 at)
    {
        const float radius = 1.2f;
        if (!hinted && GameManager.I != null)
        {
            hinted = true;
            GameManager.I.Notify(Loc.T("Look out above!  Get out of the red circle"), 2.5f);
        }
        // the warning circle
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.Destroy(ring.GetComponent<Collider>());
        ring.name = "DropWarning";
        ring.transform.SetParent(transform, false);
        ring.transform.position = at + Vector3.up * 0.03f;
        var r = ring.GetComponent<Renderer>(); r.sharedMaterial = Kit.M("ring_red");
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Sfx.PlayAt(Sfx.Kind.Warning, at, 0.35f, 4f, 25f);
        float t = 0f;
        while (t < warn)
        {
            t += Time.deltaTime;
            float s = radius * 2f * Mathf.Lerp(0.35f, 1f, t / warn) * (1f + 0.06f * Mathf.Sin(t * 30f));
            ring.transform.localScale = new Vector3(s, 0.01f, s);
            yield return null;
        }
        // the load falls
        var loads = Loads[Mathf.Clamp(chapter, 0, Loads.Length - 1)];
        string name = loads[Random.Range(0, loads.Length)];
        Transform load = Props.Has(name) ? Props.PlaceFit(name, at + Vector3.up * 9f, Random.Range(0f, 360f), new Vector3(1f, 0.9f, 1f), transform) : null;
        if (load == null)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(box.GetComponent<Collider>());
            box.transform.SetParent(transform, false); box.transform.localScale = new Vector3(0.8f, 0.6f, 0.8f);
            box.GetComponent<Renderer>().sharedMaterial = Kit.M("wood");
            load = box.transform; load.position = at + Vector3.up * 9f;
        }
        foreach (var c in load.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        float y = 9f, v = 0f;
        while (y > 0f)
        {
            v += 45f * Time.deltaTime; y -= v * Time.deltaTime;
            load.position = new Vector3(at.x, Mathf.Max(0f, y), at.z);
            yield return null;
        }
        Object.Destroy(ring);
        // impact
        foreach (var f in Fighter.All.ToArray())
        {
            if (f == null || !f.Alive) continue;
            Vector3 d = f.transform.position - at; d.y = 0f;
            if (d.magnitude > radius + 0.25f) continue;
            float dmg = (chapter == 1 ? 14f : chapter == 2 ? 17f : 20f) * (f.team == 0 ? Hazard.Scale : 2f);
            f.HazardHit(dmg, (d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward) * 4.5f);
        }
        Sfx.PlayAt(chapter == 1 ? Sfx.Kind.Break : Sfx.Kind.AmbMetal, at, 0.9f, 5f, 30f);
        if (GameManager.I != null) GameManager.I.Shake(0.35f);
        // it lies there a moment, then sinks away
        yield return new WaitForSeconds(2.2f);
        float s0 = 0f;
        while (s0 < 0.6f && load != null)
        {
            s0 += Time.deltaTime;
            load.position -= Vector3.up * Time.deltaTime * 1.2f;
            yield return null;
        }
        if (load != null) Object.Destroy(load.gameObject);
    }

    void OnDestroy() { if (active == this) active = null; }
}
