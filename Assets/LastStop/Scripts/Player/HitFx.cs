using UnityEngine;

// Impact effects: a burst of sparks and a quick flash right where the punch lands.
public static class HitFx
{
    public static void Spark(Vector3 pos, bool heavy, bool blocked)
    {
        var ga = GameAssets.I;
        if (ga == null) return;
        Color c = blocked ? new Color(0.55f, 0.8f, 1f) : (heavy ? new Color(1f, 0.75f, 0.3f) : new Color(1f, 0.95f, 0.75f));

        var go = new GameObject("HitSpark");
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, heavy ? 0.32f : 0.22f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(heavy ? 4f : 3f, heavy ? 8f : 5.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, heavy ? 0.16f : 0.11f);
        main.startColor = c;
        main.gravityModifier = 0.6f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 40;
        var em = ps.emission; em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(heavy ? 22 : 12)) });
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.05f;
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = ga.M("soft");
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f; r.lengthScale = 1.5f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        if (heavy && !blocked)
        {
            var burst = new GameObject("Heavy Impact Accent");
            burst.transform.position = pos;
            burst.AddComponent<HeavyImpactAccent>().Build(c);
        }
        Object.Destroy(go, 0.8f);

        // flash
        var flash = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.Destroy(flash.GetComponent<Collider>());
        flash.transform.position = pos;
        flash.GetComponent<Renderer>().sharedMaterial = ga.M("soft");
        var f = flash.AddComponent<FlashQuad>();
        f.color = c; f.size = heavy ? 1.3f : 0.8f;
    }
}

public class FlashQuad : MonoBehaviour
{
    public Color color = Color.white; public float size = 1f;
    float t; Renderer r; MaterialPropertyBlock mpb;
    void Awake() { r = GetComponent<Renderer>(); mpb = new MaterialPropertyBlock(); }
    void LateUpdate()
    {
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / 0.12f);
        var cam = Camera.main;
        if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
        transform.localScale = Vector3.one * size * Mathf.Lerp(0.4f, 1f, k);
        r.GetPropertyBlock(mpb);
        mpb.SetColor("_TintColor", new Color(color.r, color.g, color.b, 0.9f * (1f - k)));
        r.SetPropertyBlock(mpb);
        if (k >= 1f) Destroy(gameObject);
    }
}
