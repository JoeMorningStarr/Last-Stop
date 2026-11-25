using System;
using System.Collections.Generic;
using UnityEngine;

public enum FState { Free, Attack, Hit, Dodge, Block, Busy, Dead }

// Shared body for the player and every enemy: movement, attack timing, damage, reactions.
// Controllers (PlayerController / EnemyAI) give it orders; it runs after them each frame.
[DefaultExecutionOrder(10)]
public class Fighter : MonoBehaviour
{
    public static readonly List<Fighter> All = new List<Fighter>();

    public int team;
    public float maxHealth = 100f;
    public float health = 100f;
    public float walkSpeed = 2.4f;
    public float runSpeed = 5f;
    public float turnSpeed = 900f;
    public float stunScale = 1f;
    public bool armored;                // no stagger at all while true
    public bool lightArmorInAttack;     // light hits do not interrupt this fighter's own attack
    public float locoAnimSpeed = 1f;
    public Color tint = Color.white;
    public float damageMult = 1f;       // raised by the power-up
    public float speedMult = 1f;
    public float jumpSpeed = 7f;
    public const float ParryWindow = 0.22f;
    public bool footsteps;              // the player plays step sounds
    public int weaponHits;              // hits left on a carried pipe
    GameObject weaponObj;
    float stepTimer;
    AudioSource runLoop;
    AudioClip runLoopClip;
    bool runLoopChecked;

    // Running sound: a looping recording that fades in while the player runs and out when they stop.
    void UpdateRunLoop(bool on, float dt)
    {
        if (!runLoopChecked) { runLoopChecked = true; runLoopClip = Sfx.Clip(Sfx.Kind.RunLoop); }
        if (runLoopClip == null) return;
        if (runLoop == null)
        {
            runLoop = gameObject.AddComponent<AudioSource>();
            runLoop.clip = runLoopClip; runLoop.loop = true; runLoop.playOnAwake = false; runLoop.spatialBlend = 0f; runLoop.volume = 0f;
        }
        float target = on && Time.timeScale > 0.01f ? 0.55f * Controls.SfxVolume : 0f;
        runLoop.volume = Mathf.MoveTowards(runLoop.volume, target, Time.unscaledDeltaTime * 4f);
        if (runLoop.volume > 0.001f) { if (!runLoop.isPlaying) { runLoop.time = UnityEngine.Random.Range(0f, runLoopClip.length * 0.8f); runLoop.Play(); } }
        else if (runLoop.isPlaying) runLoop.Pause();
    }

    public FState state = FState.Free;
    public bool invulnerable;
    public int attackSerial;

    public event Action<Fighter, float, Fighter> Damaged;   // victim, damage, attacker
    public event Action<Fighter> Died;
    public event Action<Fighter, Fighter, AttackDef> LandedHit; // attacker, victim, attack
    public event Action<Fighter, Fighter> Parried;               // parrier, attacker

    public float Radius { get { return cc != null ? cc.radius : 0.3f; } }
    public bool Alive { get { return state != FState.Dead; } }
    public AttackDef CurrentAttack { get { return cur; } }
    public bool PastLastContact { get { return state != FState.Attack || cur == null || hitIdx >= cur.contacts.Length; } }
    public float SinceLastContact { get { return Time.time - lastContactTime; } }
    public bool Airborne { get { return airborne; } }
    public bool Crouching { get { return crouching; } }
    public bool Grounded { get { return grounded; } }

    CharacterController cc;
    Animator anim;
    Renderer[] rends;
    MaterialPropertyBlock mpb;
    readonly Dictionary<string, float> clipLen = new Dictionary<string, float>();
    readonly HashSet<int> states = new HashSet<int>();

    float stateTime, stateDur;
    AttackDef cur; int hitIdx; float atkLen, atkSpeed, atkDur; float lastContactTime = -10f;
    readonly HashSet<Fighter> hitThisContact = new HashSet<Fighter>();

    Vector3 wish; bool wishRun; Vector3 faceDir;
    Vector3 vel, knock, forcedVel; float forcedTime; float vy;
    string curAnim = ""; string busyAnim;
    float nextDodge;
    bool airborne, crouching, grounded = true; float standHeight; float blockStart = -10f;
    bool leaping; Vector3 leapFrom, leapTo; float leapDur;
    Color flashColor = Color.white; float flash; Color lastApplied = Color.clear;
    static readonly int ColorId = Shader.PropertyToID("_Color");

    public void Init(CharacterController controller, Animator animator, Renderer[] renderers)
    {
        cc = controller; anim = animator; rends = renderers; mpb = new MaterialPropertyBlock();
        standHeight = cc != null ? cc.height : 1.8f;
        health = maxHealth;
        if (anim != null && anim.runtimeAnimatorController != null)
        {
            foreach (var c in anim.runtimeAnimatorController.animationClips)
            {
                if (c == null) continue;
                clipLen[c.name] = c.length;
                states.Add(Animator.StringToHash(c.name));
            }
        }
        ApplyColor(true);
    }

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    // ---------------- orders ----------------

    public void Move(Vector3 dir, bool run)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude > 1f) dir.Normalize();
        wish = dir; wishRun = run;
    }

    public void Face(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f) faceDir = dir.normalized;
    }

    public void SnapFace(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
    }

    public bool StartAttack(AttackDef def, Vector3 lungeVelocity = default(Vector3), float lungeTime = 0f)
    {
        if (def == null || airborne || crouching) return false;
        if (state != FState.Free && state != FState.Attack && state != FState.Block) return false;
        cur = def; hitIdx = 0; attackSerial++;
        atkLen = ClipLength(def.state);
        atkSpeed = Mathf.Max(0.1f, def.speed);
        atkDur = atkLen * def.end / atkSpeed;
        float skip = Mathf.Clamp(def.skip, 0f, 0.5f);
        state = FState.Attack; stateTime = skip * atkLen / atkSpeed; // contacts stay measured on the whole clip
        forcedVel = lungeVelocity; forcedTime = lungeTime > 0f ? stateTime + lungeTime : 0f;
        SetAnimSpeed(atkSpeed);
        Play(def.state, 0.025f, skip);
        return true;
    }

    public void CancelAttack()
    {
        if (state == FState.Attack) ToFree();
    }

    public bool Dodge(Vector3 dir, float speed = 9f, float duration = 0.33f)
    {
        if (Time.time < nextDodge || airborne) return false;
        if (crouching && !SetCrouch(false)) return false;
        bool burst = team == 0 && state == FState.Hit && stateTime >= Tuning.BurstAfter; // escape a hit reaction
        if (state != FState.Free && state != FState.Attack && state != FState.Block && !burst) return false;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = -transform.forward;
        dir.Normalize();
        state = FState.Dodge; stateTime = 0f; stateDur = duration; cur = null;
        forcedVel = dir * speed; forcedTime = duration;
        invulnerable = true; nextDodge = Time.time + duration + 0.45f;
        SetAnimSpeed(1.4f);
        Play("Dodge", 0.05f);
        Sfx.Play(Sfx.Kind.Dodge);
        return true;
    }

    public void SetBlock(bool on)
    {
        if (on && state == FState.Free && !airborne && !crouching) { state = FState.Block; stateTime = 0f; blockStart = Time.time; SetAnimSpeed(1f); Play("Block", 0.08f); }
        else if (!on && state == FState.Block) ToFree();
    }

    // Generic timed action used by the boss (telegraph, charge, recovery).
    public void Busy(float duration, Vector3 velocity, string animState, float animSpeed = 1f)
    {
        if (state == FState.Dead) return;
        state = FState.Busy; stateTime = 0f; stateDur = duration; cur = null;
        forcedVel = velocity; forcedTime = duration; busyAnim = string.IsNullOrEmpty(animState) ? "Idle" : animState;
        SetAnimSpeed(animSpeed);
        Play(busyAnim, 0.12f);
    }

    public void EndBusy() { if (state == FState.Busy && !leaping) ToFree(); }

    public bool Jump()
    {
        if (state != FState.Free || airborne || crouching || !grounded || cc == null || !cc.enabled) return false;
        vy = jumpSpeed; airborne = true; grounded = false;
        SetAnimSpeed(1.5f);
        Play("Jump", 0.05f, 0.18f);
        Sfx.Play(Sfx.Kind.Dodge, 0.6f);
        return true;
    }

    // Crouch on or off. Standing up fails when something is overhead.
    public bool SetCrouch(bool on)
    {
        if (cc == null || on == crouching) return true;
        if (on)
        {
            if (state != FState.Free || airborne) return false;
            crouching = true;
            float h = standHeight * 0.55f;
            cc.height = h; cc.center = new Vector3(0f, h * 0.5f + 0.03f, 0f);
            SetAnimSpeed(1f);
            Play("CrouchIdle", 0.12f);
            return true;
        }
        float probe = standHeight - cc.height + 0.05f;
        Vector3 origin = transform.position + Vector3.up * (cc.height - cc.radius);
        if (Physics.SphereCast(origin, cc.radius * 0.8f, Vector3.up, out RaycastHit hit, probe, ~0, QueryTriggerInteraction.Ignore)) return false;
        crouching = false;
        cc.height = standHeight; cc.center = new Vector3(0f, standHeight * 0.5f + 0.03f, 0f);
        curAnim = "";
        return true;
    }

    // Short stun used when this fighter's attack gets parried.
    public void Stun(float duration)
    {
        if (state == FState.Dead) return;
        state = FState.Hit; stateTime = 0f; stateDur = duration; cur = null; forcedTime = 0f; invulnerable = false;
        SetAnimSpeed(0.8f);
        Play("HitHead", 0.05f);
    }

    // Jump in from somewhere else (enemy entrances). Ignores collisions until it lands.
    public void Leap(Vector3 to, float duration)
    {
        if (state == FState.Dead) return;
        leaping = true; leapFrom = transform.position; leapTo = to; leapDur = Mathf.Max(0.2f, duration);
        state = FState.Busy; stateTime = 0f; stateDur = leapDur + 10f; cur = null; invulnerable = true;
        if (cc != null) cc.enabled = false;
        Vector3 d = to - transform.position; d.y = 0f;
        if (d.sqrMagnitude > 0.01f) SnapFace(d);
        SetAnimSpeed(1.4f);
        Play("Jump", 0.05f, 0.18f);
    }

    public void Flash(Color c, float amount = 1f) { flashColor = c; flash = Mathf.Max(flash, amount); }

    public void AddKnock(Vector3 v) { v.y = 0f; knock = v; }

    // ---------------- damage ----------------

    public Transform RightHand => anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;

    public void DeveloperDefeat()
    {
        if (!Alive) return;
        health = 0f;
        Die(-transform.forward * 2f);
    }

    public bool TakeDamage(float dmg, Fighter from, AttackDef def, bool unavoidable = false)
    {
        if (state == FState.Dead || (invulnerable && !unavoidable)) return false;
        if (team == 0 && GameManager.I != null && GameManager.I.DeveloperGodMode) return false;
        Vector3 away = transform.position - (from != null ? from.transform.position : transform.position - transform.forward);
        away.y = 0f;
        away = away.sqrMagnitude > 0.0001f ? away.normalized : -transform.forward;
        bool heavy = def != null && def.heavy;
        float kb = def != null ? def.knockback : 2f;

        bool facing = !unavoidable && Vector3.Angle(transform.forward, -away) < 75f;
        // Crouching ducks under straight punches; heavy attacks still land.
        if (crouching && def != null && !def.heavy && from != null) return false;
        // Parry: block pressed just before the hit lands.
        if (state == FState.Block && facing && from != null && Time.time - blockStart <= ParryWindow)
        {
            Flash(Color.white, 1f);
            from.Stun(0.9f);
            from.AddKnock(-away * 2.5f);
            Sfx.Play(Sfx.Kind.Parry);
            if (Parried != null) Parried(this, from);
            return false;
        }
        bool blocked = state == FState.Block && facing;
        if (blocked) dmg *= 0.2f;
        if (team == 0 && from != null && from.team != 0) dmg *= Tuning.EnemyDamageMult[Mathf.Clamp(Controls.Difficulty, 0, 2)];
        Vector3 hitPoint = transform.position + Vector3.up * (crouching ? 0.8f : (cc != null ? cc.height * 0.72f : 1.3f)) - away * Radius * 0.9f;
        HitFx.Spark(hitPoint, heavy, blocked);
        if (GameManager.I != null) GameManager.I.DamageNumber(hitPoint + Vector3.up * 0.4f, dmg, team == 0, blocked);

        health = Mathf.Max(0f, health - dmg);
        Flash(blocked ? new Color(0.6f, 0.8f, 1f) : new Color(1f, 0.35f, 0.3f));
        if (Damaged != null) Damaged(this, dmg, from);

        if (health <= 0f) { Die(away * (kb + 2f)); return true; }

        if (blocked)
        {
            knock = away * 1.5f;
            Sfx.Play(Sfx.Kind.Block);
            return true;
        }

        Sfx.Play(heavy ? Sfx.Kind.HeavyHit : Sfx.Kind.Hit);
        bool stagger = !armored && !(lightArmorInAttack && state == FState.Attack && !heavy);
        knock = away * kb * (stagger ? 1f : 0.3f);
        if (stagger)
        {
            state = FState.Hit; stateTime = 0f; stateDur = (heavy ? 0.55f : 0.32f) * stunScale; cur = null;
            forcedTime = 0f; invulnerable = false;
            // start the reaction past its first still frames so the body jolts on the same frame as the hit
            SetAnimSpeed(team == 0 ? 1.45f : 1.25f);
            Play(heavy ? "HitHead" : "HitBody", 0.02f, 0.12f);
        }
        return true;
    }

    // Hit by a level hazard (swinging load, rolling barrel, steam...). Counts as a heavy hit with a push.
    static readonly AttackDef HazardDef = new AttackDef("Hook", 1f, new[] { 0f }, new[] { 0f }, 1f, 1f, 5f, true);
    float hazardSafeUntil;
    public bool HazardHit(float dmg, Vector3 push)
    {
        if (state == FState.Dead || invulnerable || leaping || Time.time < hazardSafeUntil) return false;
        hazardSafeUntil = Time.time + 1.0f;
        bool hit = TakeDamage(dmg, null, HazardDef);
        if (state != FState.Dead) knock = push;
        return hit;
    }

    // Vertical span the fighter occupies right now (lower when crouching, higher while jumping).
    public float FeetY { get { return transform.position.y; } }
    public float HeadY { get { return transform.position.y + (crouching ? 1.1f : (cc != null ? cc.height : 1.8f)); } }

    void Die(Vector3 push)
    {
        state = FState.Dead; cur = null; stateTime = 0f; forcedTime = 0f; invulnerable = true; leaping = false; airborne = false;
        DropWeapon(false);
        knock = Vector3.zero; vel = Vector3.zero;
        SetAnimSpeed(1f);
        Play("KO", 0.1f);
        Sfx.Play(Sfx.Kind.KO);
        if (cc != null) cc.enabled = false; // bodies no longer block anyone
        if (Died != null) Died(this);
    }

    // Back on his feet (co-op revive): a moment of protection, then he fights on.
    public void Revive(float hp)
    {
        if (state != FState.Dead) return;
        state = FState.Free; stateTime = 0f; forcedTime = 0f; cur = null;
        health = Mathf.Clamp(hp, 1f, maxHealth);
        if (cc != null) cc.enabled = true;
        Play("Idle", 0.25f);
        invulnerable = true;
        reviveGuard = 2f;
        Flash(new Color(0.4f, 1f, 0.5f), 0.6f);
    }
    float reviveGuard;

    // ---------------- frame update ----------------

    void Update()
    {
        float dt = Time.deltaTime;
        if (reviveGuard > 0f) { reviveGuard -= dt; if (reviveGuard <= 0f && state != FState.Dead) invulnerable = false; }
        if (dt <= 0f) return;
        stateTime += dt;

        switch (state)
        {
            case FState.Attack: UpdateAttack(); break;
            case FState.Hit: if (stateTime >= stateDur) ToFree(); break;
            case FState.Dodge:
                if (stateTime >= stateDur * 0.8f) invulnerable = false;
                if (stateTime >= stateDur) ToFree();
                break;
            case FState.Busy: if (stateTime >= stateDur) ToFree(); break;
        }

        if (state == FState.Dead) { UpdateColor(dt); wish = Vector3.zero; faceDir = Vector3.zero; return; }

        if (leaping)
        {
            float t = Mathf.Clamp01(stateTime / leapDur);
            Vector3 p = Vector3.Lerp(leapFrom, leapTo, t);
            p.y += 4f * 1.3f * t * (1f - t);
            transform.position = p;
            if (t >= 1f)
            {
                leaping = false; invulnerable = false;
                if (cc != null) cc.enabled = true;
                vy = -2f;
                ToFree();
            }
            UpdateColor(dt); UpdateVisualYaw(dt); wish = Vector3.zero; faceDir = Vector3.zero;
            return;
        }

        Vector3 planar = Vector3.zero;
        if (state == FState.Free)
        {
            float spd = crouching ? walkSpeed * 0.45f : (wishRun ? runSpeed : walkSpeed);
            planar = wish * spd * speedMult;
            vel = Vector3.MoveTowards(vel, planar, 40f * dt);
            Vector3 look = faceDir.sqrMagnitude > 0.01f ? faceDir : wish;
            if (look.sqrMagnitude > 0.01f) RotateToward(look, dt);
        }
        else
        {
            vel = (forcedTime > 0f && stateTime <= forcedTime) ? forcedVel : Vector3.zero;
            if (state == FState.Busy && vel.sqrMagnitude > 0.5f) RotateToward(vel, dt);
            else if ((state == FState.Block || state == FState.Busy) && faceDir.sqrMagnitude > 0.01f) RotateToward(faceDir, dt);
        }

        knock = Vector3.MoveTowards(knock, Vector3.zero, 14f * dt);
        if (cc != null && cc.enabled)
        {
            if (cc.isGrounded && vy < 0f) vy = -2f;
            vy -= 20f * dt;
            cc.Move((vel + knock + Vector3.up * vy) * dt);
            grounded = cc.isGrounded;
            if (airborne && grounded && vy <= 0f)
            {
                airborne = false;
                curAnim = "";
                SetAnimSpeed(1f);
            }
        }

        if (state == FState.Free && !airborne) UpdateLocomotion();
        bool running = false;
        if (footsteps && state == FState.Free && grounded && !airborne)
        {
            float sp = new Vector3(vel.x, 0f, vel.z).magnitude;
            running = sp > walkSpeed * 1.25f && !crouching && runLoopClip != null;
            if (sp > 0.6f && !running)
            {
                stepTimer -= dt;
                if (stepTimer <= 0f) { Sfx.Play(Sfx.Kind.Step, crouching ? 0.25f : 0.5f); stepTimer = 0.44f; }
            }
            else stepTimer = 0.1f;
        }
        if (footsteps) UpdateRunLoop(running, dt);
        UpdateColor(dt);
        UpdateVisualYaw(dt);
        wish = Vector3.zero; faceDir = Vector3.zero;
    }

    void UpdateAttack()
    {
        if (cur == null) { ToFree(); return; }
        while (hitIdx < cur.contacts.Length && stateTime >= cur.contacts[hitIdx] * atkLen / atkSpeed)
        {
            DoHit(hitIdx);
            hitIdx++;
            lastContactTime = Time.time;
            if (state != FState.Attack || cur == null) return;
        }
        if (stateTime >= atkDur) ToFree();
    }

    // The energy special hits with its shockwave, before movement or another hit
    // can interrupt the wind-up. Consume the contact first to prevent a second hit.
    public void ReleaseSpecialHit()
    {
        if (state != FState.Attack || cur != Tuning.P_Special || hitIdx != 0) return;
        hitIdx = cur.contacts.Length;
        lastContactTime = Time.time;
        DoHit(0);
    }

    void DoHit(int index)
    {
        AttackDef def = cur;
        float dmg = def.damage[Mathf.Min(index, def.damage.Length - 1)] * damageMult;
        bool armed = weaponHits > 0;
        float reach = def.reach + (armed ? Tuning.PipeReach : 0f);
        if (armed) dmg *= Tuning.PipeDamage;
        hitThisContact.Clear();
        bool any = false;
        // Copy because a hit can remove fighters from the list.
        var snapshot = All.ToArray();
        foreach (var f in snapshot)
        {
            if (f == null || f == this || f.team == team || !f.Alive) continue;
            if (hitThisContact.Contains(f)) continue;
            Vector3 to = f.transform.position - transform.position; to.y = 0f;
            float dist = to.magnitude - f.Radius;
            if (dist > reach) continue;
            if (!def.wide && to.sqrMagnitude > 0.04f && Vector3.Angle(transform.forward, to) > 70f) continue;
            hitThisContact.Add(f);
            if (f.TakeDamage(dmg, this, def))
            {
                any = true;
                if (LandedHit != null) LandedHit(this, f, def);
            }
        }
        if (team == 0)
        {
            foreach (var br in Breakable.All.ToArray())
            {
                if (br == null) continue;
                Vector3 to = br.Closest(transform.position + Vector3.up * 0.8f) - transform.position; to.y = 0f;
                if (to.magnitude > reach + 0.15f) continue;
                if (to.sqrMagnitude > 0.09f && Vector3.Angle(transform.forward, to) > 75f) continue;
                br.Hit(def.heavy ? 2 : 1, def);
                any = true;
            }
        }
        // (no whoosh on a miss: it got tiring to hear with every swing)
        if (any && armed)
        {
            weaponHits--;
            if (weaponHits <= 0) DropWeapon(true);
        }
    }

    // Carry a pipe in the right hand: longer reach and more damage for a number of hits.
    public void EquipWeapon(int hits)
    {
        DropWeapon(false);
        weaponHits = hits;
        Transform hand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
        var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pipe.name = "Pipe";
        Destroy(pipe.GetComponent<Collider>());
        var ga = GameAssets.I;
        if (ga != null) pipe.GetComponent<Renderer>().sharedMaterial = ga.M("metal");
        pipe.transform.localScale = new Vector3(0.06f, 0.45f, 0.06f); // 0.9 m long
        if (hand != null)
        {
            pipe.transform.position = hand.position + transform.forward * 0.35f;
            pipe.transform.rotation = Quaternion.LookRotation(transform.up, transform.forward) * Quaternion.Euler(90f, 0f, 0f);
            pipe.transform.SetParent(hand, true);
        }
        else
        {
            pipe.transform.SetParent(transform, false);
            pipe.transform.localPosition = new Vector3(0.3f, 1.1f, 0.4f);
            pipe.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
        weaponObj = pipe;
    }

    public void DropWeapon(bool broke)
    {
        if (weaponObj != null)
        {
            if (broke)
            {
                Sfx.Play(Sfx.Kind.Break);
                if (GameManager.I != null && team == 0) GameManager.I.Notify("The pipe broke!", 1.5f);
            }
            Destroy(weaponObj);
        }
        weaponObj = null; weaponHits = 0;
    }

    void ToFree()
    {
        state = FState.Free; cur = null; stateTime = 0f; forcedTime = 0f; invulnerable = false;
        curAnim = ""; // forces locomotion to pick its state again
        SetAnimSpeed(1f);
        UpdateLocomotion();
    }

    void UpdateLocomotion()
    {
        float speed = new Vector3(vel.x, 0f, vel.z).magnitude;
        string want = crouching ? "CrouchIdle" : (speed < 0.25f ? "Idle" : (speed > walkSpeed * 1.25f ? "Run" : "Walk"));
        if (crouching && speed > 0.25f && HasAnim("CrouchWalk"))
        {
            // sideways crouch walk: step to the left when moving right on screen, mirrored the other way,
            // so the boxer keeps his front to the camera
            if (Mathf.Abs(vel.x) > 0.15f) crouchSideLeft = vel.x > 0f;
            want = crouchSideLeft ? "CrouchWalkR" : "CrouchWalk";
        }
        if (want != curAnim) Play(want, 0.15f);
        if (want == "CrouchWalk" || want == "CrouchWalkR") SetAnimSpeed(Mathf.Clamp(speed / 1.05f, 0.6f, 1.6f));
        else SetAnimSpeed(want == "Idle" || want == "CrouchIdle" ? 1f : locoAnimSpeed * speedMult);
    }

    bool crouchSideLeft = true;
    float visualYaw; Quaternion modelBaseRot; bool modelBaseSet;
    bool HasAnim(string s) { return anim != null && anim.runtimeAnimatorController != null && anim.HasState(0, Animator.StringToHash(s)); }

    // Turns only the visible model (not the fighter) sideways during the crouch walk.
    void UpdateVisualYaw(float dt)
    {
        if (anim == null) return;
        if (!modelBaseSet) { modelBaseRot = anim.transform.localRotation; modelBaseSet = true; }
        // body turned so the boxer keeps his front to the camera; the clip choice above makes the steps match
        float target = curAnim == "CrouchWalkR" ? 90f : curAnim == "CrouchWalk" ? -90f : 0f;
        if (Mathf.Abs(visualYaw - target) < 0.01f && target == 0f) return;
        visualYaw = Mathf.MoveTowards(visualYaw, target, 720f * dt);
        anim.transform.localRotation = Quaternion.Euler(0f, visualYaw, 0f) * modelBaseRot;
    }

    void RotateToward(Vector3 dir, float dt)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion target = Quaternion.LookRotation(dir.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * dt);
    }

    // ---------------- animation helpers ----------------

    public float ClipLength(string name)
    {
        float l;
        return clipLen.TryGetValue(name, out l) && l > 0.05f ? l : 0.8f;
    }

    void Play(string stateName, float fade, float startNormalized = 0f)
    {
        if (anim == null || anim.runtimeAnimatorController == null) return;
        int hash = Animator.StringToHash(stateName);
        if (!anim.HasState(0, hash)) { curAnim = stateName; return; }
        if (stateName == curAnim) anim.Play(hash, 0, startNormalized);
        else anim.CrossFade(hash, fade, 0, startNormalized);
        curAnim = stateName;
    }

    void SetAnimSpeed(float s) { if (anim != null) anim.speed = s; }

    void UpdateColor(float dt)
    {
        if (flash > 0f) flash = Mathf.Max(0f, flash - dt * 5f);
        ApplyColor(false);
    }

    void ApplyColor(bool force)
    {
        if (rends == null || mpb == null) return;
        Color c = Color.Lerp(tint, flashColor, flash * 0.8f);
        if (!force && c == lastApplied) return;
        lastApplied = c;
        foreach (var r in rends)
        {
            if (r == null) continue;
            r.GetPropertyBlock(mpb);
            mpb.SetColor(ColorId, c);
            r.SetPropertyBlock(mpb);
        }
    }

    // ---------------- factory ----------------

    public static Fighter Spawn(GameObject model, RuntimeAnimatorController controller, string name, Vector3 pos, float yaw,
        float height, int team, Color tint, Material skin = null, float slim = 1f)
    {
        var root = new GameObject(name);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        Animator animator = null;
        Renderer[] rs = new Renderer[0];
        if (model != null)
        {
            var m = Instantiate(model, root.transform);
            m.name = "Model";
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.identity;
            rs = m.GetComponentsInChildren<Renderer>();
            foreach (var r in rs)
            {
                if (skin != null)
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = skin;
                    r.sharedMaterials = mats;
                }
                var smr = r as SkinnedMeshRenderer;
                if (smr != null) smr.updateWhenOffscreen = true;
            }
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                float h = b.size.y;
                if (h > 0.01f)
                {
                    float k = height / h;
                    Vector3 ls = m.transform.localScale * k;
                    m.transform.localScale = new Vector3(ls.x * slim, ls.y, ls.z * slim);
                    float minY = (b.min.y - pos.y) * k;
                    m.transform.localPosition = new Vector3(0f, -minY, 0f);
                }
            }
            animator = m.GetComponent<Animator>();
            if (animator == null) animator = m.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        else
        {
            Debug.LogWarning("[LastStop] Missing character model for " + name + ". Run Last Stop > Build Scene.");
        }

        var cc = root.AddComponent<CharacterController>();
        cc.height = height;
        cc.radius = 0.32f * height / 1.8f;
        cc.center = new Vector3(0f, height * 0.5f + 0.03f, 0f);
        cc.stepOffset = 0.3f;
        cc.skinWidth = 0.03f;

        var f = root.AddComponent<Fighter>();
        f.team = team; f.tint = tint;
        f.Init(cc, animator, rs);
        return f;
    }
}
