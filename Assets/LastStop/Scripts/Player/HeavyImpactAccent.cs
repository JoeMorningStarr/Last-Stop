using UnityEngine;

// Short, camera-facing ink strokes around strong contacts, independent of hit-stop.
public class HeavyImpactAccent : MonoBehaviour
{
    const int RayCount = 8;
    const float Duration = 0.21f;
    static Material ink;
    readonly LineRenderer[] rays = new LineRenderer[RayCount];
    Color color;
    float age;

    public void Build(Color tint)
    {
        color = tint;
        if (ink == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) { Destroy(gameObject); return; }
            ink = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        for (int i = 0; i < rays.Length; i++)
        {
            var stroke = new GameObject("Impact Stroke").AddComponent<LineRenderer>();
            stroke.transform.SetParent(transform, false);
            stroke.sharedMaterial = ink;
            stroke.useWorldSpace = false;
            stroke.positionCount = 2;
            stroke.alignment = LineAlignment.TransformZ;
            stroke.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rays[i] = stroke;
        }
        Animate(0f);
    }

    void LateUpdate()
    {
        age += Time.unscaledDeltaTime;
        if (age >= Duration) { Destroy(gameObject); return; }
        Animate(age / Duration);
    }

    void Animate(float progress)
    {
        var camera = Camera.main;
        if (camera != null) transform.rotation = camera.transform.rotation;
        float travel = 1f - Mathf.Pow(1f - progress, 3f);
        for (int i = 0; i < rays.Length; i++)
        {
            var ray = rays[i];
            if (ray == null) continue;
            float angle = (i * 45f + (i % 2 == 0 ? 8f : 20f)) * Mathf.Deg2Rad;
            var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            ray.SetPosition(0, direction * (0.22f + 0.55f * travel));
            ray.SetPosition(1, direction * (0.54f + (i % 2 == 0 ? 0.85f : 0.6f) * travel));
            ray.startWidth = 0.024f * (1f - progress);
            ray.endWidth = 0.10f * (1f - progress);
            ray.startColor = new Color(1f, 0.96f, 0.82f, 1f - progress);
            ray.endColor = new Color(color.r, color.g * 0.84f, color.b, 0.82f * (1f - progress));
        }
    }
}

