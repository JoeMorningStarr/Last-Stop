using UnityEngine;

// Short in-engine boss introduction: black bars slide in, the camera swoops in front of the boss,
// he warms up / poses, and a card slides in with his face, name, crimes and territory. About 4 seconds,
// any attack button skips it. Nothing moves in the meantime (input and enemy AI wait).
public class BossIntro : MonoBehaviour
{
    public static bool Playing { get; private set; }
    // a scene reload in the middle of an intro must not leave the game locked
    public static void ResetState() { Playing = false; }
    void OnDestroy() { if (!ended) { Playing = false; if (cam != null) cam.enabled = true; if (hud != null) hud.HideBossIntro(); } }

    public struct Info { public string name, title, crimes, territory; public Texture portrait; }

    Fighter boss; Info info; HUD hud; CameraFollow cam; float t; System.Action done;
    Vector3 camFrom; Quaternion camFromRot; bool ended;
    const float Total = 4.2f;

    public static Info For(int chapter)
    {
        var ga = GameAssets.I;
        if (chapter == 2) return new Info { name = "DIRGHAM", title = "THE WORKSHOP BOSS", crimes = "Stolen cars, a chop shop, beatings for hire", territory = "The industrial workshops", portrait = ga != null ? ga.portraitDirgham : null };
        if (chapter == 3) return new Info { name = "NADER", title = "THE GANG LEADER", crimes = "Runs the whole gang: protection money, threats, smuggling", territory = "The central station and the whole city", portrait = ga != null ? ga.portraitNader : null };
        return new Info { name = "SHAHEEN", title = "THE MARKET BOSS", crimes = "Takes protection money from every stall keeper", territory = "The old market", portrait = ga != null ? ga.portraitBoss : null };
    }

    public static void Play(Fighter boss, Info info, HUD hud, System.Action onDone)
    {
        if (boss == null || hud == null || Camera.main == null) { if (onDone != null) onDone(); return; }
        var go = new GameObject("BossIntro");
        var b = go.AddComponent<BossIntro>();
        b.boss = boss; b.info = info; b.hud = hud; b.done = onDone;
        b.cam = Camera.main.GetComponent<CameraFollow>();
        b.camFrom = Camera.main.transform.position; b.camFromRot = Camera.main.transform.rotation;
        Playing = true;
        if (b.cam != null) b.cam.enabled = false;
        boss.Busy(Total, Vector3.zero, "WarmUp");
        hud.ShowBossIntro(info);
        Sfx.Play(Sfx.Kind.Warning, 0.8f);
    }

    void Update()
    {
        if (ended) return;
        if (Cutscene.Playing) return;   // a story video plays first
        t += Time.unscaledDeltaTime;
        var c = Camera.main;
        if (c != null && boss != null)
        {
            Vector3 head = boss.transform.position + Vector3.up * 1.75f;
            Vector3 fwd = boss.transform.forward; fwd.y = 0f; fwd.Normalize();
            // in front of the boss, a little to the side and below eye level: a heroic low angle
            Vector3 shot = boss.transform.position + fwd * 3.4f + Vector3.Cross(Vector3.up, fwd) * 1.1f + Vector3.up * 1.25f;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.7f));
            float back = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - (Total - 0.6f)) / 0.6f));
            Vector3 pos = Vector3.Lerp(camFrom, shot + fwd * (0.4f * Mathf.Sin(t * 0.6f)), k);
            Quaternion rot = Quaternion.Slerp(camFromRot, Quaternion.LookRotation(head - shot), k);
            c.transform.position = Vector3.Lerp(pos, camFrom, back);
            c.transform.rotation = Quaternion.Slerp(rot, camFromRot, back);
        }
        if (t > 0.9f && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape)
            || Controls.Down(Act.Punch) || Controls.Down(Act.Heavy) || Controls.PadPressed(Act.Jump)))
            t = Mathf.Max(t, Total - 0.5f);
        if (t >= Total) Finish();
    }

    void Finish()
    {
        if (ended) return;
        ended = true; Playing = false;
        if (cam != null) { cam.enabled = true; cam.Snap(); }
        if (boss != null && boss.state == FState.Busy) boss.EndBusy();
        if (hud != null) hud.HideBossIntro();
        var cb = done; done = null;
        Destroy(gameObject);
        if (cb != null) cb();
    }
}
