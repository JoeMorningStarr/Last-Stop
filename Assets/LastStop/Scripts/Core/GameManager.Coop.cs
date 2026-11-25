using System.Collections.Generic;
using UnityEngine;

// Two-player co-op. At the start of a chapter, before Karim walks off, player 2 presses START (Options)
// on a controller to join; once the first fight starts or Karim leaves the starting area, it is too late.
// Player 2 is the second boxer (Art/Characters/Player2@Idle.fbx with its own colours). Player 1 plays on keyboard + mouse (or controller 1 when two
// controllers are plugged in); player 2 on a controller. Enemies get more health and come in bigger waves
// (Tuning.Players). If one boxer goes down the other fights on: stand next to him and hold INTERACT to get
// him back up, and anyone still down when the fight is won gets up by himself.
public partial class GameManager
{
    Fighter player2;
    Transform camFocus;
    Vector3 camBaseOffset;
    float reviveProgress;
    const float ReviveTime = 2.2f;

    public Fighter Player2 { get { return player2; } }

    // co-op lasts for the chapter: a checkpoint retry brings player 2 back, a new chapter asks again
    static bool coopSession;
    // switched off for now: single player only (set to true to bring player 2 back)
    public static bool CoopEnabled = false;
    public static void LoadPlayers() { Tuning.Players = coopSession ? 2 : 1; }

    bool joinOpen, joinArmed; Vector3 joinFrom; int joinFrame = -1;
    const float JoinRadius = 4f;

    // called when the player is spawned
    void SetupJoin(bool restoring)
    {
        if (Chapter < 1 || !CoopEnabled) { coopSession = false; Tuning.Players = 1; return; }
        if (restoring && coopSession) { Tuning.Players = 2; SpawnPartner(GameAssets.I, player.transform.position); return; }
        coopSession = false; Tuning.Players = 1;
        joinOpen = true; joinArmed = false;
    }

    void UpdateJoin()
    {
        if (!joinOpen || player == null) return;
        if (phase != Phase.Travel) { if (phase == Phase.Fight || phase == Phase.Lost || phase == Phase.Won) CloseJoin(); return; }
        if (!joinArmed) { joinArmed = true; joinFrom = player.transform.position; if (hud != null) hud.ShowJoinPrompt(true); }
        if ((player.transform.position - joinFrom).magnitude > JoinRadius) { CloseJoin(); return; }
        if (!JoinPressed()) return;
        CloseJoin();
        coopSession = true; Tuning.Players = 2;
        joinFrame = Time.frameCount;   // the same START press must not pause the game
        SpawnPartner(GameAssets.I, player.transform.position);
        Sfx.Play(Sfx.Kind.Power);
        Notify(Loc.T("PLAYER 2 JOINED!"), 2f);
    }

    void CloseJoin() { joinOpen = false; if (hud != null) hud.ShowJoinPrompt(false); }
    bool JoinedThisFrame { get { return joinFrame == Time.frameCount; } }

    // START / Options on player 2's controller: controller 2 when two are plugged in, otherwise controller 1
    static bool JoinPressed()
    {
        int pads = InputSource.PadCount();
        if (pads == 0) return false;
        int joy = pads >= 2 ? 2 : 1;
        foreach (int b in new[] { 9, 7 })   // PlayStation Options = 9, Xbox Start = 7
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Joystick1Button0 + (joy - 1) * 20 + b))) return true;
        return false;
    }

    // the boxer an enemy should go after: the nearest one still standing
    public Fighter NearestPlayer(Vector3 from)
    {
        Fighter best = null; float bd = float.MaxValue;
        foreach (var p in new[] { player, player2 })
        {
            if (p == null || !p.Alive) continue;
            float d = (p.transform.position - from).sqrMagnitude;
            if (d < bd) { bd = d; best = p; }
        }
        return best;
    }

    bool AnyPlayerAlive() { return (player != null && player.Alive) || (player2 != null && player2.Alive); }

    void SpawnPartner(GameAssets ga, Vector3 nearP1)
    {
        if (Tuning.Players < 2 || Chapter < 1 || player == null) return;
        var model = ga != null && ga.player2Model != null ? ga.player2Model : (ga != null ? ga.playerModel : null);
        var skin = ga != null && ga.player2Model != null ? ga.player2Mat : (ga != null ? ga.playerMat : null);
        player2 = Fighter.Spawn(model, ga != null ? ga.fighterController : null, "Player2", nearP1 + new Vector3(0f, 0f, -1.6f), 90f,
            Tuning.PlayerHeight, 0, ga != null && ga.player2Model != null ? Color.white : new Color(0.75f, 0.85f, 1f), skin);
        player2.maxHealth = Tuning.PlayerHealth; player2.health = Tuning.PlayerHealth;
        player2.walkSpeed = Tuning.PlayerWalk; player2.runSpeed = Tuning.PlayerRun;
        player2.footsteps = true;
        player2.stunScale = Tuning.PlayerStunScale;
        var inv2 = player2.gameObject.AddComponent<Inventory>();
        inv2.Init(player2);
        inv2.medkits = 1;

        // who plays on what
        int pads = InputSource.PadCount();
        var src1 = pads >= 2 ? new InputSource { keys = true, joy = 1 } : new InputSource { keys = true, joy = -1 };
        var src2 = new InputSource { keys = false, joy = pads >= 2 ? 2 : 1 };
        var pc1 = player.GetComponent<PlayerController>();
        if (pc1 != null) pc1.input = src1;
        player2.gameObject.AddComponent<PlayerController>().Init(player2, src2);

        player2.LandedHit += OnPlayerLandedHit;
        player2.Died += OnPartnerDied;
        if (hud != null) hud.SetPlayer2(player2, src1.Label, src2.Label);

        // the camera keeps both boxers in view
        Controls.ShoulderView = false;
        camFocus = new GameObject("CoopCameraFocus").transform;
        camFocus.position = player.transform.position;
        if (cam != null) { cam.target = camFocus; camBaseOffset = cam.offset; }
    }

    void OnPartnerDied(Fighter f)
    {
        if (phase == Phase.Won) return;
        if (AnyPlayerAlive()) { Notify(Loc.T("Player 2 is down!  Stand next to him and hold INTERACT"), 3f); return; }
        phase = Phase.Lost;
        Invoke("ShowLose", 1.6f);
    }

    // called from OnPlayerDied: with a partner still standing, the game goes on
    bool PartnerCarriesOn()
    {
        if (player2 == null || !player2.Alive) return false;
        Notify(Loc.T("Player 1 is down!  Stand next to him and hold INTERACT"), 3f);
        return true;
    }

    void UpdateCoop()
    {
        if (player2 == null) return;
        // camera focus between the two (only the ones standing), and pull back as they drift apart
        if (camFocus != null)
        {
            Vector3 a = player.transform.position, b = player2.transform.position;
            Vector3 mid = !player.Alive ? b : !player2.Alive ? a : (a + b) * 0.5f;
            camFocus.position = Vector3.Lerp(camFocus.position, mid, Time.deltaTime * 6f);
            if (cam != null)
            {
                float apart = player.Alive && player2.Alive ? Vector3.Distance(a, b) : 0f;
                cam.offset = camBaseOffset * Mathf.Clamp(1f + (apart - 4f) / 14f, 1f, 1.45f);
            }
        }
        // hold INTERACT next to a fallen partner to get him back up
        Fighter down = !player.Alive ? player : !player2.Alive ? player2 : null;
        Fighter helper = down == player ? player2 : player;
        if (down == null || helper == null || !helper.Alive || phase == Phase.Lost || phase == Phase.Won) { reviveProgress = 0f; return; }
        var pc = helper.GetComponent<PlayerController>();
        bool near = (helper.transform.position - down.transform.position).magnitude < 1.8f;
        if (near && pc != null && pc.input.Held(Act.Interact))
        {
            reviveProgress += Time.deltaTime;
            if (hud != null) hud.Message(Loc.T("REVIVING") + "  " + Mathf.RoundToInt(100f * reviveProgress / ReviveTime) + "%", 0.2f);
            if (reviveProgress >= ReviveTime)
            {
                reviveProgress = 0f;
                down.Revive(down.maxHealth * 0.4f);
                Sfx.Play(Sfx.Kind.Medkit);
                Notify(Loc.T("BACK ON HIS FEET!"), 1.6f);
            }
        }
        else reviveProgress = Mathf.Max(0f, reviveProgress - Time.deltaTime * 2f);
    }

    // a won fight brings a fallen partner back (at the side of the one who won it)
    void ReviveAfterFight()
    {
        if (player2 == null) return;
        foreach (var p in new[] { player, player2 })
        {
            if (p == null || p.Alive) continue;
            var other = p == player ? player2 : player;
            if (other == null || !other.Alive) continue;
            p.transform.position = other.transform.position + new Vector3(0f, 0f, -1.2f);
            p.Revive(p.maxHealth * 0.4f);
        }
    }

    // when a fight starts, whoever lagged behind is brought into the room before the gates close
    internal void PullPartnerIn(LevelBuilder.R area)
    {
        if (player2 == null || !player2.Alive || player == null) return;
        if (area.Contains(player2.transform.position, 0.5f)) return;
        var cc = player2.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        Vector3 p = player.transform.position + new Vector3(-1f, 0f, -1.2f);
        p.x = Mathf.Clamp(p.x, area.x0 + 1f, area.x1 - 1f); p.z = Mathf.Clamp(p.z, area.z0 + 1f, area.z1 - 1f);
        player2.transform.position = p;
        if (cc != null) cc.enabled = true;
    }
}
