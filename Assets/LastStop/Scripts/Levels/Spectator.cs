using UnityEngine;

// Background people (no collider, never in the way). Each has a role:
//  Watch:  stands and watches, cheers when a fight starts nearby
//  Talk:   chats with someone (three talking animations), turns to cheer at a nearby fight
//  Argue:  argues with someone
//  Sit:    sits and talks (on benches, stools, tea corners)
//  Type:   sits typing (ticket desk, office)
//  Walk:   walks back and forth along a short path, stops to cheer at a fight
public class Spectator : MonoBehaviour
{
    public enum Role { Watch, Talk, Argue, Sit, Type, Walk }

    Animator anim; Role role; string calmState; float nextLook; Quaternion want, home; float excitedUntil; bool excited;
    Vector3 a, b; bool toB = true; float pauseUntil; const float WalkSpeed = 1.15f;
    static int count;

    public static Spectator Spawn(Transform parent, Vector3 pos, float yaw = 180f, Role role = Role.Watch, Vector3 walkTo = default(Vector3))
    {
        var ga = GameAssets.I;
        bool real = ga != null && ga.npcModels != null && ga.npcModels.Length > 0;
        if (ga == null || (!real && ga.npcModel == null) || ga.fighterController == null) return null;
        var root = new GameObject("Spectator");
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        var src = real ? ga.npcModels[(count * 7 + 3) % ga.npcModels.Length] : ga.npcModel;
        var m = Instantiate(src, root.transform);
        m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.identity;
        var rs = m.GetComponentsInChildren<Renderer>();
        // the Mixamo townspeople keep their own clothes; the old stand-in model gets a recoloured outfit
        Material skin = !real && ga.npcMats != null && ga.npcMats.Length > 0 ? ga.npcMats[count % ga.npcMats.Length] : null;
        count++;
        foreach (var r in rs)
        {
            if (skin != null) { var mats = new Material[r.sharedMaterials.Length]; for (int i = 0; i < mats.Length; i++) mats[i] = skin; r.sharedMaterials = mats; }
            var smr = r as SkinnedMeshRenderer; if (smr != null) smr.updateWhenOffscreen = true;
        }
        if (rs.Length > 0)
        {
            Bounds bb = rs[0].bounds; for (int i = 1; i < rs.Length; i++) bb.Encapsulate(rs[i].bounds);
            float h = bb.size.y, height = 1.66f + (count * 37 % 21) / 100f;
            if (h > 0.01f)
            {
                float k = height / h, slim = 0.92f + (count * 53 % 20) / 100f;
                Vector3 ls = m.transform.localScale * k;
                m.transform.localScale = new Vector3(ls.x * slim, ls.y, ls.z * slim);
                m.transform.localPosition = new Vector3(0f, -(bb.min.y - pos.y) * k, 0f);
            }
        }
        var an = m.GetComponent<Animator>(); if (an == null) an = m.AddComponent<Animator>();
        an.runtimeAnimatorController = ga.fighterController; an.applyRootMotion = false;
        an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        var s = root.AddComponent<Spectator>();
        s.anim = an; s.role = role; s.home = root.transform.rotation; s.want = s.home;
        s.a = pos; s.b = walkTo == default(Vector3) ? pos : walkTo;
        switch (role)
        {
            case Role.Talk: s.calmState = new[] { "TalkA", "TalkB", "TalkC" }[count % 3]; break;
            case Role.Argue: s.calmState = "Argue"; break;
            case Role.Sit: s.calmState = "SitTalk"; break;
            case Role.Type: s.calmState = "Typing"; break;
            case Role.Walk: s.calmState = "NpcWalk"; break;
            default: s.calmState = "IdleRelaxed"; break;
        }
        return s;
    }

    bool Has(string state) { return anim != null && anim.runtimeAnimatorController != null && anim.HasState(0, Animator.StringToHash(state)); }

    string Calm()
    {
        if (role == Role.Walk && Time.time < pauseUntil) return Has("IdleRelaxed") ? "IdleRelaxed" : "Idle";
        if (Has(calmState)) return calmState;
        if (Has("IdleRelaxed")) return "IdleRelaxed";
        return Has("Idle") ? "Idle" : null;
    }

    string Excited() { return Has("Cheer") ? "Cheer" : Has("WarmUp") ? "WarmUp" : Calm(); }

    string playing;
    void PlayState(string st, float fade)
    {
        if (st == null || st == playing) return;
        playing = st;
        anim.CrossFade(st, fade, 0, Random.value * 0.5f);
    }

    void Start()
    {
        if (anim == null) return;
        string st = Calm();
        if (st != null) { anim.Play(st, 0, Random.value); playing = st; }
        anim.speed = Random.Range(0.88f, 1.08f);
    }

    void Update()
    {
        var gm = GameManager.I;
        var pl = gm != null ? gm.Player : null;
        if (pl == null || anim == null) return;
        bool seated = role == Role.Sit || role == Role.Type;

        if (Time.time >= nextLook)
        {
            nextLook = Time.time + Random.Range(0.6f, 1.6f);
            if (!seated && gm.FightNear(transform.position, 20f)) excitedUntil = Time.time + 2.5f;
        }
        bool e = !seated && Time.time < excitedUntil;

        if (e)
        {
            // face the action and cheer
            Vector3 to = pl.transform.position - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f) want = Quaternion.LookRotation(to);
            PlayState(Excited(), 0.3f);
        }
        else if (role == Role.Walk)
        {
            Vector3 target = toB ? b : a;
            Vector3 d = target - transform.position; d.y = 0f;
            if (Time.time < pauseUntil) { /* resting at the end of the path */ }
            else if (d.magnitude < 0.15f) { toB = !toB; pauseUntil = Time.time + Random.Range(1f, 3f); }
            else
            {
                transform.position += d.normalized * Mathf.Min(d.magnitude, WalkSpeed * Time.deltaTime);
                want = Quaternion.LookRotation(d);
            }
            PlayState(Calm(), 0.25f);
        }
        else
        {
            // watchers glance at the boxer when he is close; talkers and sitters keep facing their company
            if (role == Role.Watch)
            {
                Vector3 to = pl.transform.position - transform.position; to.y = 0f;
                if (to.magnitude < 24f && to.sqrMagnitude > 0.01f) want = Quaternion.LookRotation(to);
            }
            else want = home;
            PlayState(Calm(), 0.4f);
        }
        if (!seated) transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 160f * Time.deltaTime);
    }
}
