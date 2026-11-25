using System.Collections.Generic;
using UnityEngine;

// Small things that make the market feel alive: swaying cloth, steam, fountain spray, pigeons, cats, spilled fruit.
public static class Life
{
    static Material M(string name) { var ga = GameAssets.I; return ga != null ? ga.M(name) : null; }

    public static GameObject Part(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, string mat, Vector3 euler = default(Vector3))
    {
        var go = GameObject.CreatePrimitive(t);
        Kit.Kill(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localRotation = Quaternion.Euler(euler);
        go.GetComponent<Renderer>().sharedMaterial = M(mat);
        return go;
    }

    // Looping particle emitter pointing up.
    public static ParticleSystem Particles(Transform parent, Vector3 pos, Color color, float rate, float speed, float size, float life,
        float gravity, float spread, int max = 120)
    {
        var go = new GameObject("Particles");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.7f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        var em = ps.emission; em.rateOverTime = rate;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = spread; sh.radius = 0.06f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        var sz = ps.sizeOverLifetime; sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.7f));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = M("soft");
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }

    public static void Steam(Transform parent, Vector3 pos)
    {
        Particles(parent, pos, new Color(1f, 1f, 1f, 0.35f), 6f, 0.5f, 0.35f, 2.2f, -0.02f, 12f);
    }

    public static void FountainSpray(Transform parent, Vector3 pos)
    {
        Particles(parent, pos, new Color(0.7f, 0.9f, 1f, 0.6f), 40f, 3.2f, 0.16f, 1.0f, 0.9f, 10f, 200);
    }

    // Fruit or goods tumbling off a stall when a fighter is knocked into it.
    public static void Spill(Vector3 pos, string mat)
    {
        for (int i = 0; i < 7; i++)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Spill";
            Kit.Kill(go.GetComponent<Collider>());
            go.transform.position = pos + new Vector3(Random.Range(-0.8f, 0.8f), 1.2f, Random.Range(-0.3f, 0.3f));
            go.transform.localScale = Vector3.one * Random.Range(0.16f, 0.24f);
            go.GetComponent<Renderer>().sharedMaterial = M(mat);
            var sc = go.AddComponent<SphereCollider>(); sc.radius = 0.5f;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.2f;
            rb.velocity = new Vector3(Random.Range(-2f, 2f), Random.Range(1.5f, 3.5f), Random.Range(-3.5f, -1.5f));
            Object.Destroy(go, 7f);
        }
        Sfx.Play(Sfx.Kind.Break, 0.5f);
    }
}

// Hanging cloth that moves gently in the evening breeze.
public class Sway : MonoBehaviour
{
    public float amount = 4f, speed = 1.3f;
    float phase; Quaternion baseRot;
    void Start() { phase = Random.value * 10f; baseRot = transform.localRotation; }
    void Update()
    {
        float t = Time.time * speed + phase;
        transform.localRotation = baseRot * Quaternion.Euler(Mathf.Sin(t) * amount + Mathf.Sin(t * 2.3f) * amount * 0.3f, 0f, Mathf.Sin(t * 0.7f) * amount * 0.25f);
    }
}

// A pigeon that pecks at the ground and flies off when someone comes close, then comes back later.
public class Bird : MonoBehaviour
{
    Transform wingL, wingR, head;
    Vector3 home; Vector3 vel; float phase; int mode; float timer; static float lastFlap;

    public static void Flock(Transform parent, Vector3 center, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 p = center + new Vector3(Random.Range(-1.2f, 1.2f), 0f, Random.Range(-0.8f, 0.8f));
            var go = new GameObject("Pigeon");
            go.transform.SetParent(parent, false);
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var b = go.AddComponent<Bird>();
            b.home = p;
            Life.Part(PrimitiveType.Sphere, go.transform, new Vector3(0f, 0.14f, 0f), new Vector3(0.16f, 0.15f, 0.26f), "pigeon");
            b.head = Life.Part(PrimitiveType.Sphere, go.transform, new Vector3(0f, 0.24f, 0.12f), Vector3.one * 0.1f, "pigeon").transform;
            Life.Part(PrimitiveType.Cube, b.head, new Vector3(0f, -0.1f, 0.55f), new Vector3(0.25f, 0.2f, 0.5f), "c_saffron");
            b.wingL = new GameObject("WingL").transform; b.wingL.SetParent(go.transform, false); b.wingL.localPosition = new Vector3(-0.07f, 0.18f, 0f);
            b.wingR = new GameObject("WingR").transform; b.wingR.SetParent(go.transform, false); b.wingR.localPosition = new Vector3(0.07f, 0.18f, 0f);
            Life.Part(PrimitiveType.Cube, b.wingL, new Vector3(-0.1f, 0f, 0f), new Vector3(0.2f, 0.02f, 0.16f), "pigeon_wing");
            Life.Part(PrimitiveType.Cube, b.wingR, new Vector3(0.1f, 0f, 0f), new Vector3(0.2f, 0.02f, 0.16f), "pigeon_wing");
            Life.Part(PrimitiveType.Cube, go.transform, new Vector3(0f, 0.15f, -0.17f), new Vector3(0.08f, 0.02f, 0.14f), "pigeon_wing");
        }
    }

    void Start() { phase = Random.value * 10f; }

    void Update()
    {
        var gm = GameManager.I;
        Fighter pl = gm != null ? gm.Player : null;
        float dt = Time.deltaTime;
        if (mode == 0)
        {
            // pecking
            if (head != null) head.localPosition = new Vector3(0f, 0.24f - Mathf.Max(0f, Mathf.Sin(Time.time * 3f + phase)) * 0.08f, 0.12f);
            if (pl != null && (pl.transform.position - transform.position).sqrMagnitude < 3.5f * 3.5f)
            {
                mode = 1; timer = 0f;
                Vector3 away = transform.position - pl.transform.position; away.y = 0f;
                away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                vel = (away * 2.5f + Random.insideUnitSphere * 0.8f + Vector3.up * 3f);
                if (Time.time - lastFlap > 0.3f) { Sfx.Play(Sfx.Kind.Flap, 0.8f); lastFlap = Time.time; }
            }
        }
        else if (mode == 1)
        {
            timer += dt;
            vel += Vector3.up * 1.5f * dt;
            transform.position += vel * dt;
            Vector3 flat = new Vector3(vel.x, 0f, vel.z);
            if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat);
            float flap = Mathf.Sin(Time.time * 30f + phase) * 55f;
            if (wingL != null) wingL.localRotation = Quaternion.Euler(0f, 0f, flap);
            if (wingR != null) wingR.localRotation = Quaternion.Euler(0f, 0f, -flap);
            if (timer > 4f) { mode = 2; timer = 0f; SetVisible(false); }
        }
        else
        {
            timer += dt;
            if (timer > 20f && (pl == null || (pl.transform.position - home).sqrMagnitude > 14f * 14f))
            {
                transform.position = home; mode = 0; SetVisible(true);
                if (wingL != null) wingL.localRotation = Quaternion.identity;
                if (wingR != null) wingR.localRotation = Quaternion.identity;
            }
        }
    }

    void SetVisible(bool on) { foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = on; }
}

// A street cat that sits and watches, then bolts when the fight gets close.
public class Cat : MonoBehaviour
{
    Transform tail; Vector3 home; Quaternion homeRot; int mode; float timer; Vector3 runDir;

    public static void Create(Transform parent, Vector3 pos, float yaw, string mat)
    {
        var go = new GameObject("Cat");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        var c = go.AddComponent<Cat>();
        c.home = pos; c.homeRot = go.transform.rotation;
        // sitting cat
        Life.Part(PrimitiveType.Sphere, go.transform, new Vector3(0f, 0.16f, -0.04f), new Vector3(0.24f, 0.3f, 0.3f), mat);
        Life.Part(PrimitiveType.Sphere, go.transform, new Vector3(0f, 0.36f, 0.06f), new Vector3(0.17f, 0.15f, 0.16f), mat);
        Life.Part(PrimitiveType.Cube, go.transform, new Vector3(-0.05f, 0.45f, 0.06f), new Vector3(0.05f, 0.07f, 0.03f), mat, new Vector3(0f, 0f, 15f));
        Life.Part(PrimitiveType.Cube, go.transform, new Vector3(0.05f, 0.45f, 0.06f), new Vector3(0.05f, 0.07f, 0.03f), mat, new Vector3(0f, 0f, -15f));
        Life.Part(PrimitiveType.Sphere, go.transform, new Vector3(-0.035f, 0.38f, 0.135f), Vector3.one * 0.03f, "cat_eye");
        Life.Part(PrimitiveType.Sphere, go.transform, new Vector3(0.035f, 0.38f, 0.135f), Vector3.one * 0.03f, "cat_eye");
        c.tail = new GameObject("Tail").transform;
        c.tail.SetParent(go.transform, false);
        c.tail.localPosition = new Vector3(0f, 0.05f, -0.18f);
        Life.Part(PrimitiveType.Cube, c.tail, new Vector3(0f, 0f, -0.12f), new Vector3(0.04f, 0.04f, 0.26f), mat);
    }

    void Update()
    {
        var gm = GameManager.I;
        Fighter pl = gm != null ? gm.Player : null;
        float dt = Time.deltaTime;
        if (mode == 0)
        {
            if (tail != null) tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 2.2f) * 30f, 0f);
            if (pl != null)
            {
                Vector3 to = pl.transform.position - transform.position; to.y = 0f;
                if (to.sqrMagnitude < 3f * 3f)
                {
                    mode = 1; timer = 0f;
                    runDir = new Vector3(to.x > 0f ? -1f : 1f, 0f, Random.Range(-0.15f, 0.15f)).normalized; // along the wall, never through it
                    transform.rotation = Quaternion.LookRotation(runDir);
                    Sfx.Play(Sfx.Kind.Meow, 0.9f);
                }
                else if (to.sqrMagnitude < 8f * 8f)
                {
                    // watch the player
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), dt * 2f);
                }
            }
        }
        else if (mode == 1)
        {
            timer += dt;
            transform.position += runDir * 5.5f * dt;
            transform.position = new Vector3(transform.position.x, home.y + Mathf.Abs(Mathf.Sin(timer * 18f)) * 0.06f, transform.position.z);
            if (tail != null) tail.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            if (timer > 0.9f) { mode = 2; timer = 0f; SetVisible(false); }
        }
        else
        {
            timer += dt;
            if (timer > 25f && (pl == null || (pl.transform.position - home).sqrMagnitude > 15f * 15f))
            {
                transform.position = home; transform.rotation = homeRot; mode = 0; SetVisible(true);
            }
        }
    }

    void SetVisible(bool on) { foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = on; }
}

// Expanding ring on the ground for the special attack. Uses unscaled time so it plays through the slow motion.
public class ShockRing : MonoBehaviour
{
    float t; Renderer r; MaterialPropertyBlock mpb;
    void Awake() { r = GetComponent<Renderer>(); mpb = new MaterialPropertyBlock(); }
    void Update()
    {
        t += Time.unscaledDeltaTime;
        float k = t / 0.55f;
        transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 6f, Mathf.Sqrt(Mathf.Clamp01(k)));
        if (r != null)
        {
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_TintColor", new Color(0.55f, 0.8f, 1f, 0.6f * (1f - Mathf.Clamp01(k))));
            mpb.SetColor("_Color", new Color(0.55f, 0.8f, 1f, 1f - Mathf.Clamp01(k)));
            r.SetPropertyBlock(mpb);
        }
        if (k >= 1f) Destroy(gameObject);
    }
}
