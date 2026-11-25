using System.Collections.Generic;
using UnityEngine;

// Limits how many enemies may attack at once so group fights stay readable.
public static class CombatDirector
{
    static readonly List<EnemyAI> holders = new List<EnemyAI>();
    public static void Reset() { holders.Clear(); }
    public static bool TryTake(EnemyAI e)
    {
        holders.RemoveAll(x => x == null);
        if (holders.Contains(e)) return true;
        if (holders.Count >= Tuning.MaxAttackers) return false;
        holders.Add(e);
        return true;
    }
    public static void Release(EnemyAI e) { holders.Remove(e); }
}

public class EnemyAI : MonoBehaviour
{
    public EType type;
    public Fighter f;
    public Fighter target;
    float retargetAt;
    Tuning.Archetype a;

    float cd; bool attacking; bool hasToken; float tokenTime;
    float retreat; float strafeSign = 1f; float strafeFlip;
    int lastMove = -1; int seenSerial = -1;

    // boss
    enum BPhase { Approach, Telegraph, Charge, Recover, Combo1, Combo2, ChainWindup, ChainSweep, Reaction }
    BPhase phase = BPhase.Approach; float phaseTime; float chargeCd = 2.5f; Vector3 chargeDir; bool chargeHit;
    public bool Enraged { get { return Tuning.IsBoss(type) && f != null && f.health <= f.maxHealth * 0.5f; } }

    // Half-health break: the boss backs off to the edge of the yard, untouchable, while his men fight.
    public bool Retreating { get; private set; }
    Vector3 retreatSpot;
    public void Retreat(Vector3 spot) { Retreating = true; retreatSpot = spot; ReleaseToken(); }
    public void EndRetreat()
    {
        Retreating = false;
        if (f == null) return;
        f.invulnerable = false;
        f.Flash(new Color(1f, 0.15f, 0.1f), 0.8f);
        phase = BPhase.Approach; phaseTime = 0f; chargeCd = 0.8f; cd = 0.3f;
    }

    public void Init(EType t, Fighter fighter, Fighter player)
    {
        type = t; f = fighter; target = player; a = Tuning.Get(t);
        float hm = Tuning.EnemyHealthMult[Mathf.Clamp(Controls.Difficulty, 0, 2)];
        int ch = Tuning.Ch(GameManager.Chapter);
        f.maxHealth = a.health * hm * Tuning.ChapterHealth[ch] * Tuning.PlayerHealthScale(t); f.health = f.maxHealth;
        f.damageMult = Tuning.ChapterDamage[ch];
        a.cdMin /= Tuning.ChapterTempo[ch]; a.cdMax /= Tuning.ChapterTempo[ch];
        if (ch >= 2 && !Tuning.IsBoss(t) && t != EType.Thrower)
        {
            a.dodgeChance = Mathf.Min(0.45f, a.dodgeChance + (ch == 2 ? 0.1f : 0.17f));
            a.runsToTarget |= t != EType.Heavy;
        }
        f.walkSpeed = a.walk; f.runSpeed = a.run;
        f.stunScale = a.stunScale; f.lightArmorInAttack = a.lightArmorInAttack;
        f.turnSpeed = t == EType.Heavy ? 360f : (Tuning.IsBoss(t) ? 420f : 720f);
        f.locoAnimSpeed = t == EType.Heavy ? 0.8f : 1f;
        cd = Random.Range(0.4f, 1.4f);
        strafeSign = Random.value < 0.5f ? -1f : 1f;
        if (Tuning.IsBoss(t)) f.armored = true;
    }

    void OnDestroy()
    {
        CombatDirector.Release(this);
        if (thrownObject != null) Destroy(thrownObject.gameObject);
        if (linkMesh != null) Destroy(linkMesh);
    }

    void Update()
    {
        if (BossIntro.Playing) return;   // everyone waits while the boss is introduced
        if (f == null || a == null) return;
        if (!f.Alive)
        {
            ReleaseToken();
            if (thrownObject != null) Destroy(thrownObject.gameObject);
            ShowChain(false);
            return;
        }
        if (Time.deltaTime <= 0f) return;
        UpdateThrownObject();
        // two boxers: go after the nearest one still standing
        if ((target == null || !target.Alive || Time.time > retargetAt) && GameManager.I != null && GameManager.I.Player2 != null)
        {
            var t = GameManager.I.NearestPlayer(transform.position);
            if (t != null && t != target) { ReleaseToken(); target = t; }
            retargetAt = Time.time + 1.5f;
        }
        if (target == null || !target.Alive) { ReleaseToken(); ShowChain(false); return; }

        float dt = Time.deltaTime;
        Vector3 to = target.transform.position - transform.position; to.y = 0f;
        float dist = to.magnitude;
        Vector3 dirTo = dist > 0.001f ? to / dist : transform.forward;
        float gap = dist - target.Radius - f.Radius;

        if (Retreating)
        {
            f.invulnerable = true;
            Vector3 d = retreatSpot - transform.position; d.y = 0f;
            if (d.magnitude > 0.5f) { if (f.state == FState.Free) f.Move(d.normalized, true); }
            else { f.Move(Vector3.zero, false); f.Face(dirTo); }
            return;
        }
        if (Tuning.IsBoss(type)) { BossUpdate(dt, dirTo, dist, gap); return; }
        if (type == EType.Thrower) { ThrowerUpdate(dt, dirTo, dist); return; }

        cd -= dt;

        // An attack that just ended (finished or interrupted).
        if (attacking && f.state != FState.Attack)
        {
            attacking = false;
            ReleaseToken();
            cd = Random.Range(a.cdMin, a.cdMax);
            retreat = a.retreatTime;
            if (f.state == FState.Free && a.recoverPause > 0f) f.Busy(a.recoverPause, Vector3.zero, "Idle");
        }

        if (f.state != FState.Free) return;

        // Fast enemies sometimes slip away from the player's punches.
        if (a.dodgeChance > 0f && target.state == FState.Attack && target.attackSerial != seenSerial)
        {
            seenSerial = target.attackSerial;
            if (dist < 2.4f && Random.value < a.dodgeChance)
            {
                Vector3 side = Vector3.Cross(Vector3.up, dirTo) * strafeSign;
                if (f.Dodge((-dirTo + side * 0.6f).normalized, 7.5f, 0.3f)) return;
            }
        }

        strafeFlip -= dt;
        if (strafeFlip <= 0f) { strafeFlip = Random.Range(1.5f, 3.5f); if (Random.value < 0.4f) strafeSign = -strafeSign; }
        Vector3 perp = Vector3.Cross(Vector3.up, dirTo) * strafeSign;
        Vector3 sep = Separation();

        if (retreat > 0f)
        {
            retreat -= dt;
            f.Move((-dirTo * 0.8f + perp * 0.7f + sep).normalized, true);
            f.Face(dirTo);
            return;
        }

        if (hasToken) { tokenTime += dt; if (tokenTime > 5f) { ReleaseToken(); cd = 1f; } }

        if (cd <= 0f && (hasToken || TakeToken()))
        {
            if (gap > a.attackRange)
            {
                f.Move((dirTo + sep * 0.5f).normalized, a.runsToTarget || gap > 6f);
            }
            else
            {
                f.SnapFace(dirTo);
                int idx = Random.Range(0, a.moves.Length);
                if (idx == lastMove && a.moves.Length > 1 && Random.value < 0.7f) idx = (idx + 1) % a.moves.Length;
                lastMove = idx;
                if (f.StartAttack(a.moves[idx]))
                {
                    attacking = true;
                    f.Flash(new Color(1f, 0.75f, 0.2f), 0.9f); // attack tell
                }
            }
        }
        else
        {
            // Wait on a ring around the player and circle slowly.
            Vector3 mv = perp * 0.45f + sep;
            if (gap > a.holdDist + 0.6f) mv += dirTo;
            else if (gap < a.holdDist - 0.6f) mv -= dirTo * 0.8f;
            if (mv.sqrMagnitude > 1f) mv.Normalize();
            f.Move(mv, gap > a.holdDist + 4f);
            f.Face(dirTo);
        }
    }

    bool TakeToken()
    {
        if (CombatDirector.TryTake(this)) { hasToken = true; tokenTime = 0f; return true; }
        return false;
    }

    void ReleaseToken()
    {
        if (hasToken) { hasToken = false; CombatDirector.Release(this); }
    }

    Vector3 Separation()
    {
        Vector3 push = Vector3.zero;
        foreach (var o in Fighter.All)
        {
            if (o == null || o == f || o.team != f.team || !o.Alive) continue;
            Vector3 d = transform.position - o.transform.position; d.y = 0f;
            float m = d.magnitude;
            if (m < 1.6f && m > 0.001f) push += d / m * (1.6f - m);
        }
        return push;
    }

    // ---------------- Market boss ----------------
    // Pattern: walk in -> (far) telegraphed straight charge, long recovery if it misses
    //                 -> (close) slow hook, then uppercut, then a shorter recovery.
    // The boss cannot be staggered except during recovery windows.

    void BossUpdate(float dt, Vector3 dirTo, float dist, float gap)
    {
        phaseTime += dt;
        chargeCd -= dt;
        cd -= dt;
        bool rage = Enraged;
        // Phase 2: the first time the boss drops to half health he stops, roars and fights faster.
        if (rage && !rageAnnounced && (type == EType.WorkshopBoss ||
            (phase == BPhase.Approach && f.state == FState.Free)))
        {
            rageAnnounced = true;
            ShowChain(false);
            f.tint = new Color(1f, 0.82f, 0.78f);
            f.Busy(1.1f, Vector3.zero, "Idle");
            f.Flash(new Color(1f, 0.15f, 0.1f), 1f);
            Sfx.Play(Sfx.Kind.Warning);
            if (GameManager.I != null) GameManager.I.BossEnraged();
            chargeCd = 1.2f;
            return;
        }

        switch (phase)
        {
            case BPhase.Approach:
                f.armored = true;
                if (f.state != FState.Free) break;
                if (type == EType.WorkshopBoss && chargeCd <= 0f && dist <= ChainReach)
                {
                    StartChain(dirTo);
                    break;
                }
                if (type == EType.FinalBoss && chargeCd <= 0f && dist < 6f &&
                    GameManager.I != null && GameManager.I.BeginBossReaction(this, target))
                {
                    StartReaction(dirTo);
                    break;
                }
                if ((type == EType.Boss || type == EType.FinalBoss) && chargeCd <= 0f && gap > 4f)
                {
                    SetPhase(BPhase.Telegraph);
                    float tele = rage ? Tuning.BossTelegraphEnraged : Tuning.BossTelegraph;
                    f.Busy(tele + 0.05f, Vector3.zero, "Idle");
                    Sfx.Play(Sfx.Kind.Warning);
                    if (GameManager.I != null) GameManager.I.BossWarning();
                    break;
                }
                if (gap <= a.attackRange && cd <= 0f)
                {
                    f.SnapFace(dirTo);
                    if (f.StartAttack(Tuning.B_Hook)) { SetPhase(BPhase.Combo1); f.Flash(new Color(1f, 0.75f, 0.2f), 1f); }
                    break;
                }
                if (gap > a.attackRange * 0.9f) f.Move(dirTo, false);
                f.Face(dirTo);
                break;

            case BPhase.Telegraph:
                {
                    float tele = rage ? Tuning.BossTelegraphEnraged : Tuning.BossTelegraph;
                    f.Flash(new Color(1f, 0.15f, 0.1f), 0.6f + 0.4f * Mathf.Sin(phaseTime * 30f));
                    if (phaseTime < tele - 0.2f) { f.Face(dirTo); chargeDir = dirTo; } // direction locks 0.2 s before launch
                    if (phaseTime >= tele)
                    {
                        SetPhase(BPhase.Charge);
                        chargeHit = false;
                        f.SnapFace(chargeDir);
                        f.Busy(Tuning.BossChargeTime, chargeDir * a.run, "Run", 1.3f);
                    }
                    break;
                }

            case BPhase.Charge:
                if (!chargeHit && gap < 0.4f && Vector3.Angle(chargeDir, dirTo) < 80f)
                {
                    chargeHit = true;
                    if (target.TakeDamage(Tuning.B_Charge.damage[0], f, Tuning.B_Charge))
                    {
                        if (GameManager.I != null) GameManager.I.Shake(0.35f);
                    }
                }
                if (phaseTime >= Tuning.BossChargeTime || f.state != FState.Busy)
                {
                    BeginRecover(rage ? Tuning.BossRecoverAfterCharge * 0.7f : Tuning.BossRecoverAfterCharge);
                    chargeCd = rage ? Tuning.BossChargeCooldownEnraged : Tuning.BossChargeCooldown;
                    if (rage && Random.value < 0.4f) chargeCd = 0.6f; // sometimes charges twice in a row
                }
                break;

            case BPhase.Combo1:
                if (f.state == FState.Attack && f.PastLastContact && f.SinceLastContact > 0.25f)
                {
                    f.SnapFace(dirTo);
                    if (f.StartAttack(Tuning.B_Uppercut)) { SetPhase(BPhase.Combo2); f.Flash(new Color(1f, 0.75f, 0.2f), 1f); }
                }
                else if (f.state != FState.Attack) BeginRecover(Tuning.BossRecoverAfterCombo);
                break;

            case BPhase.Combo2:
                if (f.state != FState.Attack) BeginRecover(Tuning.BossRecoverAfterCombo);
                break;

            case BPhase.ChainWindup:
                UpdateChainWindup();
                break;

            case BPhase.ChainSweep:
                UpdateChainSweep();
                break;

            case BPhase.Reaction:
                // The game manager resolves input while gameplay is paused.
                break;

            case BPhase.Recover:
                f.armored = false; // punish window
                if (phaseTime >= recoverDur)
                {
                    f.armored = true;
                    f.EndBusy();
                    cd = Random.Range(a.cdMin, a.cdMax) * (rage ? 0.6f : 1f);
                    SetPhase(BPhase.Approach);
                }
                break;
        }
    }

    Transform thrownObject;
    Vector3 throwDirection;
    float throwRemaining;
    bool preparingThrow;
    const float ThrowSpeed = 14f;

    void ThrowerUpdate(float dt, Vector3 direction, float distance)
    {
        cd -= dt;
        if (preparingThrow)
        {
            if (f.state != FState.Busy) { preparingThrow = false; cd = 1f; return; }
            if (cd > 0f) return;

            preparingThrow = false;
            cd = Random.Range(a.cdMin, a.cdMax);
            if (thrownObject != null) Destroy(thrownObject.gameObject);
            Vector3 start = transform.position + Vector3.up * 1.05f + throwDirection * (f.Radius + 0.3f);
            thrownObject = Kit.Box(start, Vector3.one * 0.42f, "hazard").transform;
            throwRemaining = 22f;
            return;
        }
        if (f.state != FState.Free) return;

        f.Move(Vector3.zero, false);
        f.Face(direction);
        if (cd > 0f || distance > 20f) return;
        preparingThrow = true;
        throwDirection = direction;
        cd = 0.62f;
        f.Busy(0.75f, Vector3.zero, "Idle");
        f.Flash(new Color(1f, 0.55f, 0.12f), 1f);
        Sfx.Play(Sfx.Kind.Warning);
    }

    static readonly AttackDef SpecialHit = new AttackDef("Hook", 1f, new[] { 0f }, new[] { 0f }, 1f, 1f, 5f, true);

    void UpdateThrownObject()
    {
        if (thrownObject == null) return;
        Vector3 start = thrownObject.position;
        float travel = Mathf.Min(throwRemaining, ThrowSpeed * Time.deltaTime);
        bool blocked = false;
        foreach (var hit in Physics.RaycastAll(start, throwDirection, travel, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<Fighter>() != null) continue;
            if (hit.distance > travel) continue;
            travel = hit.distance;
            blocked = true;
        }

        Fighter victim = null;
        float firstContact = travel;
        foreach (var other in Fighter.All)
        {
            if (other == null || !other.Alive || other.team != 0 || other.invulnerable ||
                start.y < other.FeetY || start.y > other.HeadY) continue;
            Vector3 offset = other.transform.position - start;
            offset.y = 0f;
            float along = Vector3.Dot(offset, throwDirection);
            float radius = other.Radius + 0.21f;
            float overlap = radius * radius - (offset - along * throwDirection).sqrMagnitude;
            if (overlap <= 0f) continue;
            float reach = Mathf.Sqrt(overlap);
            if (along + reach < 0f || along - reach > firstContact) continue;
            firstContact = Mathf.Max(0f, along - reach);
            victim = other;
        }

        if (victim != null)
        {
            victim.TakeDamage(17f * f.damageMult, f, SpecialHit);
        }
        else
        {
            thrownObject.position = start + throwDirection * travel;
            thrownObject.Rotate(420f * Time.deltaTime, 350f * Time.deltaTime, 0f);
            throwRemaining -= travel;
            if (!blocked && throwRemaining > 0f) return;
        }

        Destroy(thrownObject.gameObject);
        thrownObject = null;
    }

    const float ChainReach = 6.2f;
    const float ChainHeight = 0.62f;
    const float ChainStart = -55f;
    const float ChainWindup = 0.9f;
    const float ChainSweepTime = 0.82f;
    readonly HashSet<Fighter> chainContacts = new HashSet<Fighter>();
    const int ChainLinks = 26;
    Transform chainVisual;
    readonly Transform[] links = new Transform[ChainLinks];
    Mesh linkMesh;
    float chainExtension;
    Vector3 specialDirection;
    float chainSide = -1f;
    float chainAngle;

    void StartChain(Vector3 direction)
    {
        chainSide = -chainSide;
        specialDirection = direction;
        chainAngle = ChainStart * chainSide;
        chainContacts.Clear();
        f.SnapFace(direction);
        f.Busy(ChainWindup + ChainSweepTime + 0.2f, Vector3.zero, "WarmUp");
        f.Flash(new Color(1f, 0.61f, 0.19f), 1f);
        Sfx.Play(Sfx.Kind.Warning);
        SetPhase(BPhase.ChainWindup);
        DrawChain(chainAngle, 0.64f);
    }

    void UpdateChainWindup()
    {
        if (GameManager.I != null)
            GameManager.I.BossAttackPrompt(Loc.Arabic ? ArabicText.Shape("استعد للقفز فوق السلسلة!") : "GET READY TO JUMP THE CHAIN!");
        if (phaseTime < ChainWindup) return;
        Sfx.Play(Sfx.Kind.AmbMetal);
        f.Busy(ChainSweepTime + 0.08f, Vector3.zero, "Hook", 1.25f);
        SetPhase(BPhase.ChainSweep);
    }

    void UpdateChainSweep()
    {
        float angle = chainSide * (ChainStart + 360f * Mathf.Clamp01(phaseTime / ChainSweepTime));
        Vector3 swingDirection = Quaternion.AngleAxis(angle, Vector3.up) * specialDirection;
        f.SnapFace(swingDirection);
        float fromAngle = chainAngle;
        DrawChain(angle, 1f);
        Vector3 origin = transform.position;
        foreach (var other in Fighter.All)
        {
            if (other == null || !other.Alive || other.team != 0 || chainContacts.Contains(other)) continue;
            Vector3 offset = other.transform.position - origin;
            offset.y = 0f;
            if (offset.magnitude > ChainReach + other.Radius) continue;
            float bearing = Vector3.SignedAngle(specialDirection, offset, Vector3.up) * chainSide;
            float padding = Mathf.Atan2(other.Radius + 0.12f, Mathf.Max(0.05f, offset.magnitude)) * Mathf.Rad2Deg;
            float swept = (angle - fromAngle) * chainSide;
            float ahead = Mathf.Repeat(bearing - fromAngle * chainSide + padding, 360f);
            if (ahead > swept + padding * 2f) continue;
            chainContacts.Add(other);
            if (other.FeetY <= origin.y + ChainHeight + 0.09f)
                other.TakeDamage(22f * f.damageMult, f, SpecialHit);
        }
        if (phaseTime < ChainSweepTime) return;
        ShowChain(false);
        chargeCd = Enraged ? 3.8f : 5.2f;
        BeginRecover(1.15f);
    }

    void DrawChain(float angle, float extension)
    {
        if (chainVisual == null)
        {
            chainVisual = new GameObject("Dirgham Chain").transform;
            chainVisual.SetParent(transform, false);
            linkMesh = CreateChainLink();
            for (int i = 0; i < links.Length; i++)
            {
                var link = new GameObject("Iron link");
                link.transform.SetParent(chainVisual, false);
                link.AddComponent<MeshFilter>().sharedMesh = linkMesh;
                link.AddComponent<MeshRenderer>().sharedMaterial = Kit.M("metal");
                links[i] = link.transform;
            }
        }
        chainAngle = angle;
        chainExtension = extension;
        ShowChain(true);
    }

    void LateUpdate()
    {
        if (chainVisual == null || !chainVisual.gameObject.activeSelf) return;
        Vector3 direction = Quaternion.AngleAxis(chainAngle, Vector3.up) * specialDirection;
        Vector3 origin = transform.position;
        Vector3 hand = f.RightHand != null ? f.RightHand.position : origin + Vector3.up * 1.1f + transform.right * 0.45f;
        Vector3 end = origin + direction * (ChainReach * chainExtension) + Vector3.up * ChainHeight;
        for (int i = 0; i < links.Length; i++)
        {
            float t = (i + 0.5f) / links.Length;
            Vector3 point = ChainPoint(hand, end, t);
            Vector3 tangent = ChainPoint(hand, end, t + 0.01f) - point;
            links[i].position = point;
            links[i].rotation = Quaternion.LookRotation(tangent, Vector3.up) *
                Quaternion.AngleAxis(i % 2 == 0 ? 32f : 122f, Vector3.forward);
            links[i].localScale = new Vector3(1f, 1f, chainExtension);
        }
    }

    static Vector3 ChainPoint(Vector3 hand, Vector3 end, float t)
    {
        Vector3 point = Vector3.LerpUnclamped(hand, end, t);
        point.y = Mathf.LerpUnclamped(hand.y, end.y, 1f - Mathf.Pow(1f - t, 4f));
        return point;
    }

    static Mesh CreateChainLink()
    {
        const int major = 16;
        const int minor = 6;
        var vertices = new Vector3[(major + 1) * (minor + 1)];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[major * minor * 6];
        int index = 0;
        for (int i = 0; i <= major; i++)
        for (int j = 0; j <= minor; j++)
        {
            float turn = 2f * Mathf.PI * i / major;
            float tube = 2f * Mathf.PI * j / minor;
            int v = i * (minor + 1) + j;
            float width = 0.065f + 0.018f * Mathf.Cos(tube);
            float length = 0.145f + 0.018f * Mathf.Cos(tube);
            vertices[v] = new Vector3(Mathf.Cos(turn) * width, Mathf.Sin(tube) * 0.018f, Mathf.Sin(turn) * length);
            uv[v] = new Vector2((float)i / major, (float)j / minor);
            if (i == major || j == minor) continue;
            int next = v + minor + 1;
            triangles[index++] = v;
            triangles[index++] = v + 1;
            triangles[index++] = next;
            triangles[index++] = next;
            triangles[index++] = v + 1;
            triangles[index++] = next + 1;
        }
        var mesh = new Mesh { name = "Iron chain link", vertices = vertices, uv = uv, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    void ShowChain(bool visible)
    {
        if (chainVisual != null) chainVisual.gameObject.SetActive(visible);
    }

    void StartReaction(Vector3 direction)
    {
        f.SnapFace(direction);
        f.Busy(2.2f, Vector3.zero, "Idle");
        f.Flash(new Color(1f, 0.25f, 0.14f), 1f);
        Sfx.Play(Sfx.Kind.Warning);
        SetPhase(BPhase.Reaction);
    }

    public void FinishReaction(Fighter victim, bool failed)
    {
        if (failed && victim != null) victim.TakeDamage(26f * f.damageMult, f, SpecialHit, unavoidable: true);
        chargeCd = Enraged ? 4.3f : 5.8f;
        BeginRecover(failed ? 0.9f : 1.4f);
    }

    float recoverDur; bool rageAnnounced;
    void BeginRecover(float dur)
    {
        recoverDur = dur;
        SetPhase(BPhase.Recover);
        f.armored = false;
        if (f.state == FState.Free || f.state == FState.Busy) f.Busy(dur, Vector3.zero, "Idle", 0.6f);
    }

    void SetPhase(BPhase p) { phase = p; phaseTime = 0f; }
}
