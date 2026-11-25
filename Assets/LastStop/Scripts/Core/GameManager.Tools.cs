using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class GameManager
{
    static int devDestination = -1;
    static bool devGodMode;
    static readonly string[] DevChapters = { "Market", "Workshop", "Station" };
    const string DevCode = "cheat";
    int devCodeIndex;
    float devKeyUntil;
    bool devPanel;
    bool devSkippingIntro, devTestRun;
    public bool DeveloperTestRun => devTestRun || DeveloperGodMode;
    // The cheat / test panel (type "cheat" in play, or CHEATS in Pause and Settings) is on in every build,
    // so the team can test any chapter from a normal build. Set this to false for a public release.
    public const bool DeveloperToolsInRelease = true;
    public bool DeveloperToolsAvailable => Application.isEditor || Debug.isDebugBuild || DeveloperToolsInRelease;

    bool UpdateDeveloperPanel()
    {
        if (!DeveloperToolsAvailable || Cutscene.Playing || BossIntro.Playing || (!devPanel && hud != null && hud.SettingsOpen)) return false;
        if (Time.unscaledTime > devKeyUntil) devCodeIndex = 0;
        foreach (char typed in Input.inputString)
        {
            char c = char.ToLowerInvariant(typed);
            devCodeIndex = c == DevCode[devCodeIndex] ? devCodeIndex + 1 : c == DevCode[0] ? 1 : 0;
            devKeyUntil = Time.unscaledTime + 1.25f;
            if (devCodeIndex != DevCode.Length) continue;
            devCodeIndex = 0;
            if (devPanel) CloseDeveloperPanel();
            else OpenDeveloperPanel();
        }

        if (devPanel) Time.timeScale = 0f;
        return devPanel;
    }

    public void OpenDeveloperPanel()
    {
        if (!DeveloperToolsAvailable || hud == null) return;
        devPanel = true;
        devTestRun = true;
        hud.ShowCheats(true);
    }

    public void CloseDeveloperPanel()
    {
        devPanel = false;
        if (hud != null) hud.ShowCheats(false);
    }

    public void DeveloperGo(int chapter, int destination)
    {
        if (!devPanel || !DeveloperToolsAvailable || chapter < 0 || chapter >= DevChapters.Length) return;
        devDestination = destination;
        devPanel = false;
        skipMenu = true;
        Checkpoint.Restoring = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(DevChapters[chapter]);
    }

    void EnterDeveloperDestination()
    {
        if (devDestination < 0) return;
        int index = devDestination;
        devDestination = -1;
        if (index >= stages.Length) return;

        Stage stage = stages[index];
        stageIdx = index;
        Vector3 spawn = stage.area.Center + Vector3.up * 0.05f;
        if (index == stages.Length - 1) spawn = new Vector3(stage.bossSpawn.x, 0.05f, stage.area.z0 + 4f);
        MoveTestPlayer(player, spawn);
        MoveTestPlayer(Player2, spawn + Vector3.right * 1.25f);
        cam.Snap();
        devTestRun = true;
        devSkippingIntro = true;
        BeginStage(stage);
        devSkippingIntro = false;
    }

    static void MoveTestPlayer(Fighter fighter, Vector3 point)
    {
        if (fighter == null) return;
        var controller = fighter.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        fighter.transform.position = point;
        if (controller != null) controller.enabled = true;
    }

    public bool DeveloperGodMode => DeveloperToolsAvailable && devGodMode;

    void DevForPlayers(Action<Fighter> action)
    {
        if (player != null) action(player);
        if (Player2 != null) action(Player2);
    }

    public bool DeveloperCanDefeatEnemies => devPanel && phase == Phase.Fight && alive.Exists(f => f != null && f.Alive);

    public void DeveloperToggleHealth()
    {
        if (devPanel) devGodMode = !devGodMode;
    }

    public void DeveloperHeal()
    {
        if (!devPanel) return;
        DevForPlayers(f => { if (!f.Alive) f.Revive(f.maxHealth); else f.health = f.maxHealth; });
    }

    public void DeveloperRestock()
    {
        if (!devPanel) return;
        DevForPlayers(f =>
        {
            var bag = f.GetComponent<Inventory>();
            if (bag == null) return;
            bag.medkits = Tuning.MaxMedkits;
            bag.powerUps = Tuning.MaxPowerUps;
            bag.AddEnergy(100f);
        });
    }

    public void DeveloperDefeatEnemies()
    {
        if (!DeveloperCanDefeatEnemies) return;
        StopAllCoroutines();
        waveIdx = stages[stageIdx].waves.Length - 1;
        foreach (var enemy in alive.ToArray())
            if (enemy != null && enemy.Alive) enemy.DeveloperDefeat();
        bossBreakAI = null;
        bossMinions.Clear();
    }

    const float ReactionDuration = 2f;
    static readonly KeyCode[] ReactionKeys = { KeyCode.A, KeyCode.W, KeyCode.D, KeyCode.S };
    readonly int[] reactionButtons = new int[3];
    readonly int[] previousReaction = { -1, -1, -1 };
    readonly int[] buttonPool = { 0, 1, 2, 3 };
    EnemyAI reactionOwner;
    Fighter reactionPlayer;
    InputSource reactionSource;
    Pad.Layout reactionPad;
    int reactionStep;
    bool reactionIsPad;
    float reactionUntil, reactionFeedback;
    bool reactionFailed;
    Texture2D[] reactionIcons;

    bool ReactionPlaying => reactionOwner != null;

    public bool BeginBossReaction(EnemyAI owner, Fighter target)
    {
        if (ReactionPlaying || target == null || !target.Alive) return false;
        var controls = target.GetComponent<PlayerController>();
        if (controls == null) return false;

        reactionOwner = owner;
        reactionPlayer = target;
        reactionSource = controls.input;
        reactionPad = reactionSource.ReactionLayout;
        reactionIsPad = reactionSource.UsingGamepad;
        reactionStep = 0;
        reactionFailed = false;
        do
        {
            for (int i = 0; i < reactionButtons.Length; i++)
            {
                int pick = UnityEngine.Random.Range(i, buttonPool.Length);
                (buttonPool[pick], buttonPool[i]) = (buttonPool[i], buttonPool[pick]);
                reactionButtons[i] = buttonPool[i];
            }
        }
        while (reactionButtons[0] == previousReaction[0] &&
               reactionButtons[1] == previousReaction[1] && reactionButtons[2] == previousReaction[2]);
        Array.Copy(reactionButtons, previousReaction, reactionButtons.Length);
        reactionUntil = Time.unscaledTime + ReactionDuration;
        reactionFeedback = 0f;
        return true;
    }

    void UpdateBossReaction()
    {
        if (reactionPlayer == null || !reactionPlayer.Alive || reactionOwner.f == null || !reactionOwner.f.Alive)
        {
            EndBossReaction(false, false);
            return;
        }
        if (Time.unscaledTime >= reactionUntil) { EndBossReaction(true); return; }

        int pressed = -1;
        for (int i = 0; i < 4; i++)
        {
            int button = i == 0 ? reactionPad.punch : i == 1 ? reactionPad.heavy : i == 2 ? reactionPad.combo : reactionPad.jump;
            if (!(reactionIsPad ? reactionSource.RawPadDown(button) : Input.GetKeyDown(ReactionKeys[i]))) continue;
            if (pressed >= 0) { EndBossReaction(true); return; }
            pressed = i;
        }
        if (pressed < 0) return;
        if (pressed != reactionButtons[reactionStep]) { EndBossReaction(true); return; }
        reactionStep++;
        if (reactionStep == reactionButtons.Length) EndBossReaction(false);
        else Sfx.Play(Sfx.Kind.Click);
    }

    void EndBossReaction(bool failed, bool feedback = true)
    {
        EnemyAI owner = reactionOwner;
        Fighter victim = reactionPlayer;
        reactionOwner = null;
        reactionPlayer = null;
        reactionFailed = failed;
        reactionFeedback = feedback ? Time.unscaledTime + 0.28f : 0f;
        if (owner != null && owner.f != null && owner.f.Alive) owner.FinishReaction(victim, failed);
    }

    void OnGUI()
    {
        int depth = GUI.depth;
        GUI.depth = -100;
        if (!devPanel && (ReactionPlaying || Time.unscaledTime < reactionFeedback)) DrawBossReaction();
        GUI.depth = depth;
    }

    void DrawBossReaction()
    {
        float scale = Mathf.Clamp(Mathf.Min(Screen.width / 640f, Screen.height / 520f), 0.5f, 1.4f);
        Matrix4x4 before = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width * 0.5f, Screen.height * 0.40f), Quaternion.identity,
            new Vector3(scale, scale, 1f));
        var text = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18, fontStyle = FontStyle.Bold };
        text.normal.textColor = Color.white;
        var red = new Color(0.93f, 0.26f, 0.30f);
        var green = new Color(0.28f, 0.85f, 0.49f);
        Fill(new Rect(-190, -78, 380, 187), new Color(0.036f, 0.047f, 0.071f, 0.96f));
        string heading = reactionFailed ? "MISSED" : reactionStep == 3 ? "COUNTERED" : "PRESS IN ORDER";
        if (Loc.Arabic)
            heading = ArabicText.Shape(reactionFailed ? "فشل التفادي" : reactionStep == 3 ? "تم التفادي" : "اضغط بالترتيب");
        if (ReactionPlaying && Player2 != null) heading += reactionPlayer == Player2 ? "  ·  P2" : "  ·  P1";
        GUI.Label(new Rect(-182, -66, 364, 28), heading, text);

        if (reactionIsPad && reactionPad != Pad.Layouts[2] && reactionIcons == null) CreateReactionIcons();
        for (int i = 0; i < reactionButtons.Length; i++)
        {
            int button = reactionButtons[i];
            float x = -126f + i * 90f;
            bool completed = i < reactionStep;
            bool current = i == reactionStep && ReactionPlaying;
            Color accent = completed ? green : red;
            Fill(new Rect(x, -30, 72, 72), current ? accent : new Color(accent.r, accent.g, accent.b, 0.55f));
            Fill(new Rect(x + 3, -27, 66, 66), new Color(0.085f, 0.102f, 0.145f));
            if (reactionIsPad && reactionPad != Pad.Layouts[2])
            {
                Color old = GUI.color;
                GUI.color = accent;
                GUI.DrawTexture(new Rect(x + 15, -15, 42, 42), reactionIcons[button]);
                GUI.color = old;
            }
            else
            {
                text.normal.textColor = accent;
                text.fontSize = 31;
                string label = reactionIsPad ? "XYBA"[button].ToString() : ReactionKeys[button].ToString();
                GUI.Label(new Rect(x, -30, 72, 72), label, text);
            }
            if (current) Fill(new Rect(x, 48, 72, 3), accent);
        }

        float remaining = Mathf.Max(0f, reactionUntil - Time.unscaledTime);
        float progress = remaining / ReactionDuration;
        Fill(new Rect(-126, 63, 252, 5), new Color(0.21f, 0.24f, 0.30f));
        Fill(new Rect(-126, 63, 252 * progress, 5), reactionStep == 3 ? green : red);
        text.fontSize = 15;
        text.normal.textColor = Color.white;
        if (ReactionPlaying) GUI.Label(new Rect(-126, 73, 252, 23), $"{remaining:0.0}s", text);
        GUI.matrix = before;
    }

    static void Fill(Rect rect, Color color)
    {
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    void CreateReactionIcons()
    {
        const int size = 64;
        reactionIcons = new Texture2D[4];
        for (int icon = 0; icon < reactionIcons.Length; icon++)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var colors = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x - 31.5f, y - 31.5f);
                float distance;
                if (icon == 0) distance = Mathf.Abs(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) - 23f);
                else if (icon == 1)
                {
                    var top = new Vector2(0f, 25f);
                    var left = new Vector2(-25f, -20f);
                    var right = new Vector2(25f, -20f);
                    distance = Mathf.Min(SegmentDistance(p, top, left), SegmentDistance(p, left, right), SegmentDistance(p, right, top));
                }
                else if (icon == 2) distance = Mathf.Abs(p.magnitude - 23f);
                else distance = Mathf.Min(SegmentDistance(p, new Vector2(-24, -24), new Vector2(24, 24)),
                    SegmentDistance(p, new Vector2(-24, 24), new Vector2(24, -24)));
                colors[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(3.5f - distance));
            }
            texture.SetPixels32(colors);
            texture.Apply(false, true);
            reactionIcons[icon] = texture;
        }
    }

    static float SegmentDistance(Vector2 point, Vector2 from, Vector2 to)
    {
        Vector2 line = to - from;
        return (point - from - line * Mathf.Clamp01(Vector2.Dot(point - from, line) / line.sqrMagnitude)).magnitude;
    }

    void OnDestroy()
    {
        if (reactionIcons != null)
            foreach (var icon in reactionIcons) Destroy(icon);
    }
}

