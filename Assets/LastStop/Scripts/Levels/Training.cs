using UnityEngine;

// Chapter 0 lessons. Coach Salim explains one move at a time; the next barricade opens when the lesson is done.
// The boxer cannot be knocked out here (health never drops below a small floor).
public class Training : MonoBehaviour
{
    enum L { Intro, Move, Run, Punch, Chain, Heavy, ComboKey, Jump, Crouch, Checkpoint, Block, Dodge, Special, Medkit, Final, Done }

    L lesson = L.Intro;
    float lessonTime; int count;
    Fighter player; Inventory inv; HUD hud;
    Fighter partner; readonly System.Collections.Generic.List<Fighter> finalFoes = new System.Collections.Generic.List<Fighter>();
    GameObject marker; Light markerLight;
    bool ran; FState prevState; float energyGiven = -1f;
    AttackDef lastStruck; float lastStruckAt; AttackDef prevStruck; float prevStruckAt;
    bool started, ringClosed;

    public void Init(Fighter p, Inventory i, HUD h)
    {
        player = p; inv = i; hud = h;
        inv.medkits = 0; inv.powerUps = 0; inv.energy = 0f;
        Breakable.Struck += OnStruck;
        player.Damaged += OnPlayerDamaged;
        player.Parried += OnParriedDuringBlock;
    }

    void OnDestroy()
    {
        Breakable.Struck -= OnStruck;
        if (player != null)
        {
            player.Damaged -= OnPlayerDamaged;
            player.Parried -= OnParriedDuringBlock;
        }
    }

    public void Begin() { started = true; Go(L.Intro); }

    static string K(Act a) { return Controls.KeyLabel(Controls.Key(a)) + " / " + Controls.PadLabel(Controls.PadBinding(a)); }

    // ---------------- lessons ----------------

    void Go(L l)
    {
        lesson = l; lessonTime = 0f; count = 0;
        SetMarker(null);
        switch (l)
        {
            case L.Intro:
                Say("Karim! You came. Good.\nNo one fights in my market before training with me.", null); break;
            case L.Move:
                SetMarker(TrainingLevel.MoveSpot);
                Say("First, your feet. Walk to the glowing circle.", Loc.F("Move: {0} or left stick", "W A S D")); break;
            case L.Run:
                SetMarker(TrainingLevel.RunSpot); ran = false;
                Say("Now hold Run and sprint to the next circle.", Loc.F("Hold {0} and reach the circle", K(Act.Run))); break;
            case L.Punch:
                Open(0);
                Say("The bag. Short, fast punches.\nPress Punch again and again.", Goal("Punch the bag  {0}/{1}  ({2})", 0, 6, K(Act.Punch))); break;
            case L.Chain:
                Say("Faster! Three quick presses make a chain:\njab, cross, uppercut.", Goal("Finish a 3-punch chain  {0}/{1}", 0, 2, null)); break;
            case L.Heavy:
                Say("Heavy punch. Slower, but it hurts.", Goal("Heavy punches on the bag  {0}/{1}  ({2})", 0, 3, K(Act.Heavy))); break;
            case L.ComboKey:
                Say("Lazy? The Combo button throws a whole string for you.", Goal("Use Combo on the bag  {0}/{1}  ({2})", 0, 1, K(Act.Combo))); break;
            case L.Jump:
                Open(1);
                Say("The market is full of junk in the way.\nJump over the bench.", Loc.F("Jump: {0}", K(Act.Jump))); break;
            case L.Crouch:
                Say("Too low to jump? Get down and go under the bar.", Loc.F("Hold Crouch: {0}", K(Act.Crouch))); break;
            case L.Checkpoint:
                Say("In the market you will see lantern posts like this one.\nLight one, and if you fall, you start again there.",
                    Loc.F("Place a checkpoint: {0}", K(Act.Interact))); break;
            case L.Block:
                Open(2);
                Say("Into the ring. My boy will throw punches.\nHold Block and take them on your gloves.", Goal("Block punches  {0}/{1}  ({2})", 0, 3, K(Act.Block))); break;
            case L.Dodge:
                Say("Do not stand there. Dodge to slip away.", Goal("Dodge  {0}/{1}  ({2})", 0, 2, K(Act.Dodge))); break;
            case L.Special:
                inv.energy = 100f; energyGiven = 100f;
                Say("Your blue bar fills when you hit and get hit.\nIt is full now. Let it all out!", Loc.F("Use Special: {0}", K(Act.Special))); break;
            case L.Medkit:
                inv.medkits = 1;
                player.health = Mathf.Min(player.health, player.maxHealth * 0.45f);
                Say("You are hurt. Never fight hurt.\nCrates in the market drop medkits. Use one now.", Loc.F("Use a medkit: {0}", K(Act.Medkit))); break;
            case L.Final:
                StartFinal();
                Say("Last test. Three of them at once, and watch the ceiling.\nShow me everything I taught you.", Goal("Win the sparring  {0}/{1}", 0, 3, null)); break;
            case L.Done:
                if (TrainingLevel.RingGate != null) TrainingLevel.RingGate.SetActive(false);
                Dropper.Stop();
                Say("Good. You are ready, Karim.\nGo to the market. They are waiting for you.", null);
                hud.Message("TRAINING COMPLETE", 3f);
                Sfx.Play(Sfx.Kind.Win);
                if (GameManager.I != null) GameManager.I.SetFightMusic(false);
                Achievements.Unlock("graduate");
                break;
        }
    }

    string Goal(string fmt, int n, int total, string keys)
    {
        return keys == null ? Loc.F(fmt, n, total) : Loc.F(fmt, n, total, keys);
    }

    void Say(string line, string goal) { hud.ShowCoach(line, goal, 0f); }

    void Progress(string fmt, int total, string keys)
    {
        hud.SetGoal(Goal(fmt, Mathf.Min(count, total), total, keys), (float)count / total);
        if (count >= total) Next();
        else Sfx.Play(Sfx.Kind.Pickup, 0.5f);
    }

    void Next()
    {
        Sfx.Play(Sfx.Kind.Clear, 0.7f);
        if (GameManager.I != null) GameManager.I.Notify("GOOD!", 1f);
        Go(lesson + 1);
    }

    void Open(int gate)
    {
        var g = TrainingLevel.Gates;
        if (g != null && gate < g.Length && g[gate] != null && g[gate].activeSelf) { g[gate].SetActive(false); Sfx.Play(Sfx.Kind.Break, 0.6f); }
    }

    // ---------------- events ----------------

    void OnStruck(Breakable b, AttackDef def)
    {
        if (!b.bag || def == null) return;
        prevStruck = lastStruck; prevStruckAt = lastStruckAt;
        lastStruck = def; lastStruckAt = Time.time;
        switch (lesson)
        {
            case L.Punch:
                if (!def.heavy || def == Tuning.P_Uppercut) { count++; Progress("Punch the bag  {0}/{1}  ({2})", 6, K(Act.Punch)); }
                break;
            case L.Chain:
                if (def == Tuning.P_Uppercut && prevStruck == Tuning.P_JabCross && Time.time - prevStruckAt < 1.4f)
                { count++; Progress("Finish a 3-punch chain  {0}/{1}", 2, null); }
                break;
            case L.Heavy:
                if (def == Tuning.P_Hook && prevStruck != Tuning.P_JabCross) { count++; Progress("Heavy punches on the bag  {0}/{1}  ({2})", 3, K(Act.Heavy)); }
                break;
            case L.ComboKey:
                if (def == Tuning.P_Uppercut && prevStruck == Tuning.P_Hook && Time.time - prevStruckAt < 1.6f)
                { count++; Progress("Use Combo on the bag  {0}/{1}  ({2})", 1, K(Act.Combo)); }
                break;
        }
    }

    void OnPlayerDamaged(Fighter victim, float dmg, Fighter from)
    {
        if (lesson == L.Block && player.state == FState.Block) { count++; Progress("Block punches  {0}/{1}  ({2})", 3, K(Act.Block)); }
    }

    void OnParriedDuringBlock(Fighter me, Fighter attacker)
    {
        if (lesson == L.Block) { count++; Progress("Block punches  {0}/{1}  ({2})", 3, K(Act.Block)); }
    }

    // ---------------- sparring partners ----------------

    void SpawnPartner()
    {
        if (partner != null && partner.Alive) return;
        partner = GameManager.I.SpawnEnemy(EType.Basic, TrainingLevel.RingCenter + new Vector3(3f, 0f, 0.5f));
        partner.damageMult = 0.25f;
        partner.maxHealth = partner.health = 9999f; // he does not go down until the final test
        if (GameManager.I != null) GameManager.I.SetFightMusic(true);
    }

    void StartFinal()
    {
        finalFoes.Clear();
        if (partner != null && partner.Alive)
        {
            partner.maxHealth = 70f; partner.health = Mathf.Min(partner.health, 70f);
            partner.damageMult = 0.45f;
            finalFoes.Add(partner);
        }
        var second = GameManager.I.SpawnEnemy(EType.Basic, TrainingLevel.RingCenter + new Vector3(3.6f, 0f, -2.4f));
        second.damageMult = 0.45f;
        finalFoes.Add(second);
        while (finalFoes.Count < 2)
            finalFoes.Add(GameManager.I.SpawnEnemy(EType.Basic, TrainingLevel.RingCenter + new Vector3(3.6f, 0f, 2.4f)));
        // a quick one joins in, and the coach starts dropping things into the ring: keep moving
        var quick = GameManager.I.SpawnEnemy(EType.Fast, TrainingLevel.RingCenter + new Vector3(-4f, 0f, 3f));
        quick.damageMult = 0.4f; quick.maxHealth = 60f; quick.health = 60f;
        finalFoes.Add(quick);
        Dropper.Begin(GameManager.I.transform, TrainingLevel.RingArea, 1, false);
    }

    // ---------------- markers ----------------

    void SetMarker(Vector3? at)
    {
        if (at == null) { if (marker != null) marker.SetActive(false); return; }
        if (marker == null)
        {
            marker = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(marker.GetComponent<Collider>());
            marker.name = "GoalCircle";
            marker.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            marker.transform.localScale = Vector3.one * 2.2f;
            var ga = GameAssets.I;
            if (ga != null) marker.GetComponent<Renderer>().sharedMaterial = ga.M("soft");
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_TintColor", new Color(1f, 0.7f, 0.25f, 0.7f));
            marker.GetComponent<Renderer>().SetPropertyBlock(mpb);
            markerLight = new GameObject("GoalLight").AddComponent<Light>();
            markerLight.transform.SetParent(marker.transform, false);
            markerLight.transform.localPosition = new Vector3(0f, 0f, -0.6f);
            markerLight.type = LightType.Point; markerLight.color = new Color(1f, 0.7f, 0.3f); markerLight.range = 4f; markerLight.intensity = 2f;
        }
        marker.SetActive(true);
        marker.transform.position = at.Value + Vector3.up * 0.04f;
    }

    bool AtMarker() { return marker != null && marker.activeSelf && Flat(player.transform.position - marker.transform.position) < 1.2f; }
    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    // ---------------- update ----------------

    void Update()
    {
        if (!started || player == null) return;
        lessonTime += Time.deltaTime;
        if (marker != null && marker.activeSelf)
        {
            float s = 2.2f + Mathf.Sin(Time.time * 4f) * 0.15f;
            marker.transform.localScale = new Vector3(s, s, s);
        }
        // nobody gets knocked out in training
        if (player.Alive && player.health < 12f) player.health = 12f;

        var cc = player.GetComponent<CharacterController>();
        float speed = cc != null ? new Vector3(cc.velocity.x, 0f, cc.velocity.z).magnitude : 0f;
        Vector3 pp = player.transform.position;

        switch (lesson)
        {
            case L.Intro: if (lessonTime > 3.2f) Go(L.Move); break;
            case L.Move: if (AtMarker()) Next(); break;
            case L.Run:
                if (speed > player.walkSpeed * 1.25f) ran = true;
                if (AtMarker())
                {
                    if (ran) Next();
                    else
                    {
                        // walked there: put the circle back across the yard and try again
                        GameManager.I.Notify("Hold Run on the way!", 1.8f);
                        bool atFar = marker.transform.position.x > 14f;
                        SetMarker(atFar ? new Vector3(8f, 0f, -2f) : TrainingLevel.RunSpot);
                    }
                }
                break;
            case L.Jump: if (pp.x > TrainingLevel.BenchX + 0.8f) Next(); break;
            case L.Crouch: if (pp.x > TrainingLevel.BarX + 0.6f) Next(); break;
            case L.Checkpoint:
            {
                var post = TrainingLevel.Post;
                if (post != null && !post.placed && Flat(post.transform.position - pp) < 2.2f && Controls.Down(Act.Interact))
                {
                    post.SetPlaced(true, true);
                    Sfx.Play(Sfx.Kind.Power, 0.8f);
                    hud.Message("CHECKPOINT PLACED", 1.6f);
                    Next();
                }
                break;
            }
            case L.Block: case L.Dodge: case L.Special: case L.Medkit:
                if (!ringClosed)
                {
                    var area = TrainingLevel.RingArea;
                    if (GameManager.I.InputLocked || !area.Contains(pp, 0.8f)) break;
                    GameManager.I.PullPartnerIn(area);
                    TrainingLevel.RingGate.SetActive(true);
                    ringClosed = true;
                }
                if (partner == null || !partner.Alive) SpawnPartner();
                if (lesson == L.Dodge && player.state == FState.Dodge && prevState != FState.Dodge) { count++; Progress("Dodge  {0}/{1}  ({2})", 2, K(Act.Dodge)); }
                else if (lesson == L.Special && energyGiven > 0f && inv.energy < 50f) { energyGiven = -1f; Next(); }
                else if (lesson == L.Medkit && inv.medkits == 0 && lessonTime > 0.3f) Next();
                break;
            case L.Final:
            {
                int down = 0;
                foreach (var f in finalFoes) if (f == null || !f.Alive) down++;
                if (down != count) { count = down; Progress("Win the sparring  {0}/{1}", 3, null); }
                break;
            }
            case L.Done:
                if (lessonTime > 4.5f && GameManager.I != null) { started = false; GameManager.I.GoToMarket(); }
                break;
        }
        prevState = player.state;
    }
}
