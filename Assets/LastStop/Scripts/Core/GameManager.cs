using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Runs the chapter: main menu, the market, the four fights (A, C, E, boss), secrets, score, win and lose.
[DefaultExecutionOrder(-10)]
public partial class GameManager : MonoBehaviour
{
    public static GameManager I;
    static bool skipMenu; // set when restarting so the player goes straight back into the level
    public static int Chapter = 1; // 0 training, 1 market (the main menu always sits in the market), 2 workshop, 3 station
    public int sceneChapter = 1;   // set in the Workshop and Station scenes: those start straight into their chapter
    Training training;

    class Gate { public Vector3 pos; public float length; public bool alongX; public GameObject go; }
    class Stage
    {
        public string title; public LevelBuilder.R area; public float triggerInset = 3f; public EType[][] waves;
        public Gate[] gates; public Vector3 bossSpawn;
    }
    class Secret { public LevelBuilder.R area; public bool found; public string name; }

    enum Phase { Menu, Travel, Fight, Won, Lost }

    Stage[] stages; Secret[] secrets;
    int stageIdx; int waveIdx; Phase phase = Phase.Menu;
    readonly List<Fighter> alive = new List<Fighter>();
    Fighter player; HUD hud; CameraFollow cam; Transform levelRoot;
    int score; int combo; float comboTimer;
    bool paused; bool ended; float nextWaveAt = -1f;
    Inventory inv; Ambience amb; bool hintJump, hintCrouch;
    // run statistics (end screen, rank, achievements)
    float runStart, damageTaken, stageDamageStart; int maxCombo, parries, specialHits, secretsFound, koCount;
    // time control: hit-stop and slow motion share one place so they never fight each other
    float stopUntil, slowUntil, slowScale = 1f;

    public bool InputLocked { get { return Cutscene.Playing || BossIntro.Playing || ReactionPlaying || devPanel || paused || ended || phase == Phase.Menu || (hud != null && hud.SettingsOpen); } }
    public Fighter Player { get { return player; } }

    void Awake()
    {
        I = this;
        LoadPlayers();
        BossIntro.ResetState(); Cutscene.ResetState();   // never start a scene locked by an old intro or video
        editRoots = LevelEdits.HideAll();   // hand-edit copies are only for the editor
        Time.timeScale = 1f;
        CombatDirector.Reset();
        Application.targetFrameRate = 120;
    }

    static Gate G(float x, float z, float length, bool alongX) { return new Gate { pos = new Vector3(x, 0f, z), length = length, alongX = alongX }; }

    void Start()
    {
        var ga = GameAssets.I;
        if (sceneChapter >= 2) { Chapter = sceneChapter; skipMenu = true; }
        else if (!skipMenu || Chapter >= 2) Chapter = 1; // the main menu always stands in the market
        bool restoring = Checkpoint.Restoring && Checkpoint.Saved && Chapter >= 1 && Checkpoint.SavedChapter == Chapter;
        if (!restoring) Checkpoint.Clear();
        Checkpoint.Restoring = false;
        Checkpoint.LiveGone.Clear();
        Breakable.CratesTotal = 0; Breakable.CratesBroken = 0;
        Sfx.Create();
        SetupLighting();
        BuildLevel();
        // apply the hand edits made in the scene (Last Stop > Level Editing), then drop the copies
        if (editRoots != null)
            foreach (var er in editRoots)
            {
                if (er == null) continue;
                if (er.chapter == Chapter) LevelEdits.Apply(levelRoot, er);
                Destroy(er.gameObject);
            }

        SpawnPlayerAndCamera(ga, restoring);
        EnterDeveloperDestination();
    }

    EditRoot[] editRoots;

    void BuildLevel()
    {
        Random.InitState(1000 + Chapter);   // same random choices every time, so hand edits find their objects
        if (Chapter == 0)
        {
            levelRoot = TrainingLevel.Build();
            stages = new Stage[0];
            secrets = new Secret[0];
        }
        else BuildMarket();
    }

    // Used by the editor tool to build a level outside Play mode.
    public Transform BuildLevelForEditor(int chapter)
    {
        Chapter = chapter;
        BuildLevel();
        return levelRoot;
    }

    void BuildMarket()
    {
        // Chapters 1-3 share the room plan (A-E, passage, boss court); each has its own dressing, waves and boss.
        levelRoot = Chapter == 2 ? WorkshopLevel.Build() : Chapter == 3 ? StationLevel.Build() : LevelBuilder.Build();
        if (Chapter == 1) Dressing.Market(levelRoot);
        string[] t = Chapter == 2 ? new[] { "SCRAP YARD", "GARAGE HALL", "PARTS WAREHOUSE", "DIRGHAM'S SCRAPYARD" }
                   : Chapter == 3 ? new[] { "ENTRANCE HALL", "PLATFORM ONE", "CONCOURSE", "THE DEPOT" }
                   : new[] { "MARKET GATE", "FOUNTAIN SQUARE", "CARPET YARD", "MARKET BOSS" };
        EType boss = BossType;
        EType[][] w1, w2, w3;
        if (Chapter == 2)
        {
            w1 = new[] { new[] { EType.Basic, EType.Fast, EType.Heavy } };
            w2 = new[] { new[] { EType.Heavy, EType.Fast, EType.Basic }, new[] { EType.Basic, EType.Basic, EType.Fast, EType.Heavy } };
            w3 = new[] { new[] { EType.Heavy, EType.Heavy, EType.Fast }, new[] { EType.Heavy, EType.Basic, EType.Fast, EType.Fast, EType.Basic } };
        }
        else if (Chapter == 3)
        {
            w1 = new[] { new[] { EType.Fast, EType.Fast, EType.Basic, EType.Heavy } };
            w2 = new[] { new[] { EType.Heavy, EType.Fast, EType.Fast, EType.Basic }, new[] { EType.Heavy, EType.Heavy, EType.Fast, EType.Basic } };
            w3 = new[] { new[] { EType.Heavy, EType.Heavy, EType.Fast, EType.Fast }, new[] { EType.Heavy, EType.Heavy, EType.Basic, EType.Fast, EType.Fast } };
        }
        else
        {
            w1 = new[] { new[] { EType.Basic, EType.Basic, EType.Fast } };
            w2 = new[] { new[] { EType.Basic, EType.Fast, EType.Heavy }, new[] { EType.Basic, EType.Basic, EType.Fast, EType.Fast } };
            w3 = new[] { new[] { EType.Heavy, EType.Basic, EType.Fast }, new[] { EType.Heavy, EType.Heavy, EType.Basic, EType.Fast } };
        }
        stages = new[]
        {
            new Stage { title = t[0], area = LevelBuilder.A, triggerInset = 4.5f, waves = w1,
                gates = new[] { G(18.5f, 0f, 6f, false) } },
            new Stage { title = t[1], area = LevelBuilder.C, waves = w2,
                gates = new[] { G(29.5f, 0f, 6f, false), G(58.5f, 0f, 6f, false) } },
            new Stage { title = t[2], area = LevelBuilder.E, waves = w3,
                gates = new[] { G(69.5f, 0f, 6f, false), G(81f, 6.5f, 6f, true) } },
            new Stage { title = t[3], area = Chapter >= 1 ? Arena.Rect(Chapter) : LevelBuilder.Boss, triggerInset = 3f,
                waves = new[] { new[] { boss } },
                gates = new[] { G(81f, 14.5f, 6f, true) }, bossSpawn = new Vector3(81f, 0f, 30f) },
        };
        foreach (var s in stages)
            foreach (var g in s.gates)
                g.go = LevelBuilder.MakeGate(levelRoot, g.pos, g.length, g.alongX);

        if (Chapter == 3)
        {
            // the station has only the south secret room (the north side is the platform)
            secrets = new[] { new Secret { area = LevelBuilder.Secret2, name = "LOST AND FOUND" } };
            LevelBuilder.MakeSecretDoors(levelRoot, "tiles_white", false, true);
        }
        else
        {
            secrets = new[]
            {
                new Secret { area = LevelBuilder.Secret1, name = "THE CARPET SELLER'S YARD" },
                new Secret { area = LevelBuilder.Secret2, name = "THE SPICE STORE" },
            };
            LevelBuilder.MakeSecretDoors(levelRoot, Chapter == 2 ? "brick" : "wall");
            Pickup.Create(new Vector3(22.5f, 0f, 7.5f), PickKind.Power);
            Pickup.Create(new Vector3(24.5f, 0f, 7.8f), PickKind.Points);
            Pickup.Create(new Vector3(26.5f, 0f, 7.5f), PickKind.Medkit);
        }
        Pickup.Create(new Vector3(85f, 0f, -11.5f), PickKind.Points);
        Pickup.Create(new Vector3(87f, 0f, -12.5f), PickKind.Medkit);
        Pickup.Create(new Vector3(89f, 0f, -11.5f), PickKind.Power);

        // Checkpoint posts, one before each fight after the first. Walk up and press Place checkpoint.
        Checkpoint.Create(levelRoot, new Vector3(19.6f, 0f, -2.3f), 0, 1);
        Checkpoint.Create(levelRoot, new Vector3(66.6f, 0f, -2.3f), 1, 2);
        Checkpoint.Create(levelRoot, new Vector3(79.2f, 0f, 10.5f), 2, 3);

        HazardLayout.Place(Chapter);
        Spectators();
        Arena.Build(Chapter, levelRoot);

        // Breakable crates

        Crate(2f, 5.2f, PickKind.Points); Crate(16.5f, -5.5f, PickKind.Medkit);
        Crate(21f, 2.2f, PickKind.Points); Crate(28.5f, 2.2f, PickKind.Medkit);
        Crate(31.5f, 4.3f, PickKind.Points); Crate(56.5f, -6.5f, PickKind.Medkit); Crate(32f, -7.5f, PickKind.Power); Crate(49f, 3.5f, PickKind.Points);
        Crate(58.6f, 2.4f, PickKind.Medkit); Crate(69.6f, 2.2f, PickKind.Points);
        Crate(71.5f, -5f, PickKind.Points); Crate(90.5f, -6.5f, PickKind.Medkit); Crate(90.5f, 1.5f, PickKind.Power);
        Crate(80f, 13f, PickKind.Medkit); Crate(73.5f, 16f, PickKind.Points); Crate(88.5f, 16f, PickKind.Medkit);
    }

    void SpawnPlayerAndCamera(GameAssets ga, bool restoring)
    {

        // Player
        player = Fighter.Spawn(ga != null ? ga.playerModel : null, ga != null ? ga.fighterController : null, "Player",
            Chapter == 0 ? TrainingLevel.Start : restoring ? Checkpoint.Pos + Vector3.up * 0.05f : new Vector3(2.5f, 0.05f, 0f), 90f, Tuning.PlayerHeight, 0, Color.white, ga != null ? ga.playerMat : null);
        player.maxHealth = Tuning.PlayerHealth; player.health = Tuning.PlayerHealth;
        player.walkSpeed = Tuning.PlayerWalk; player.runSpeed = Tuning.PlayerRun;
        player.footsteps = true;
        player.stunScale = Tuning.PlayerStunScale;
        inv = player.gameObject.AddComponent<Inventory>();
        inv.Init(player);
        inv.medkits = 1; // start with one so the bag is easy to discover
        if (Chapter == 0) training = gameObject.AddComponent<Training>();
        player.gameObject.AddComponent<PlayerController>().Init(player);
        player.Parried += (p, attacker) =>
        {
            inv.AddEnergy(Tuning.EnergyPerParry); Notify("PARRY!"); AddScore(50);
            parries++; if (parries >= 5) Achievements.Unlock("parry5");
            HitStop(Tuning.HitStopHeavy);
        };
        player.LandedHit += OnPlayerLandedHit;
        player.Damaged += OnPlayerDamaged;
        player.Died += OnPlayerDied;

        // Camera
        Camera c = Camera.main;
        if (c == null)
        {
            var cgo = new GameObject("Main Camera");
            cgo.tag = "MainCamera";
            c = cgo.AddComponent<Camera>();
            cgo.AddComponent<AudioListener>();
        }
        c.fieldOfView = 40f; c.nearClipPlane = 0.3f; c.farClipPlane = 400f;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.035f, 0.045f, 0.11f);
        cam = c.GetComponent<CameraFollow>();
        if (cam == null) cam = c.gameObject.AddComponent<CameraFollow>();
        cam.target = player.transform;
        cam.Snap();

        gameObject.AddComponent<PadDebug>();
        Controls.Load();
        amb = Ambience.Create();
        hud = HUD.Create(Restart, StartTraining, ExitGame, ToMenu, TogglePause);
        hud.SetPlayer(player);
        SetupJoin(restoring);
        Pad.Detect();
        hud.SetPadHint();
        hud.SetScore(0);
        if (training != null) training.Init(player, inv, hud);

        if (restoring) RestoreCheckpoint();
        if (skipMenu)
        {
            skipMenu = false; skipIntro = restoring || devDestination >= 0; StartGame();
            if (restoring) { runStart = Time.time - Checkpoint.Elapsed; hud.Message("BACK AT THE CHECKPOINT", 2.5f); }
        }
        else
        {
            phase = Phase.Menu; cam.menuMode = true; hud.ShowTitleThenMenu();
            if (HUD.ReopenSettingsAfterLoad) { HUD.ReopenSettingsAfterLoad = false; hud.OpenSettings(); }
        }
    }

    public bool FightNear(Vector3 p, float r)
    {
        if (phase != Phase.Fight) return false;
        foreach (var f in alive) if (f != null && f.Alive && (f.transform.position - p).sqrMagnitude < r * r) return true;
        return false;
    }

    // Background people in each area: stall keepers and customers chatting, people at tea, an argument,
    // passers-by walking, office workers typing, and crowds that cheer when a fight starts near them.
    void Spectators()
    {
        var R = levelRoot;
        System.Action<float, float, float, Spectator.Role> S = (x, z, yaw, role) => Spectator.Spawn(R, new Vector3(x, 0f, z), yaw, role);
        System.Action<float, float, float, float> Walk = (x0, z0, x1, z1) => Spectator.Spawn(R, new Vector3(x0, 0f, z0), 0f, Spectator.Role.Walk, new Vector3(x1, 0f, z1));
        System.Action<float, float, bool> Pair = (x, z, argue) =>
        {
            var role = argue ? Spectator.Role.Argue : Spectator.Role.Talk;
            S(x - 0.55f, z, 90f, role); S(x + 0.55f, z, -90f, role);
        };
        var W = Spectator.Role.Watch; var T = Spectator.Role.Talk; var Sit = Spectator.Role.Sit; var Type = Spectator.Role.Type;

        if (Chapter == 2)
        {
            S(3.5f, 3.2f, 200f, W); S(15f, -1.5f, 240f, W);
            Pair(33.7f, -8.4f, false);
            S(57.3f, 1.4f, 0f, Spectator.Role.Argue); S(57.3f, 2.6f, 180f, Spectator.Role.Argue);
            // the garage office: a desk, a chair, someone typing up the stolen-car paperwork
            Kit.Box(new Vector3(33.2f, 0.4f, 7.9f), new Vector3(1.4f, 0.8f, 0.6f), "wood", 1f, true);
            Kit.Box(new Vector3(33.0f, 0.95f, 7.95f), new Vector3(0.5f, 0.32f, 0.04f), "glass", 0f);
            Props.Place("furniture__chair", new Vector3(33.2f, 0f, 7.15f), 180f, 0.95f);
            S(33.2f, 7.2f, 0f, Type);
            Walk(72.5f, -7.4f, 79f, -7.4f);
            S(70f, 27f, 120f, W); S(92.5f, 28f, 240f, W); S(85.5f, 32.5f, 200f, W); S(76f, 32.5f, 160f, W);
        }
        else if (Chapter == 3)
        {
            // waiting passengers on the platform strip behind the railing
            S(3f, 8.6f, 180f, W); Pair(11f, 8.5f, false); S(16f, 8.7f, 180f, W); S(20f, 6.5f, 180f, W); S(26.5f, 7.5f, 180f, T);
            S(34.5f, 9.6f, 180f, W); S(41f, 9.6f, 180f, W); Pair(47.5f, 9.6f, false); S(54f, 9.6f, 180f, W); S(61f, 6.8f, 180f, W);
            // sitting on the benches
            S(5f, 8.6f, 180f, Sit); S(13f, 8.6f, 180f, Sit); S(22f, 6f, 180f, Sit);
            S(36f, -8.4f, 0f, Sit); S(51f, -8.4f, 0f, Sit); S(76f, -7.2f, 0f, Sit); S(85f, -7.2f, 0f, Sit);
            // the information desk
            Kit.Box(new Vector3(80.5f, 0.45f, -6.35f), new Vector3(2.2f, 0.9f, 0.7f), "car_blue", 0f, true);
            Kit.Box(new Vector3(80.5f, 1.05f, -6.1f), new Vector3(0.55f, 0.35f, 0.04f), "glass", 0f);
            S(80.5f, -7.05f, 0f, Type);
            Walk(1.5f, -4.6f, 16f, -4.6f); Walk(72.5f, -3.6f, 89.5f, -3.6f);
            S(68f, 30f, 120f, W); S(94f, 30f, 240f, W);
        }
        else
        {
            // stall keepers behind their counters, customers in front of them
            foreach (var x in new[] { 4f, 9f, 14f }) S(x, LevelBuilder.A.z1 - 0.5f, 180f, T);
            for (int i = 0; i < 5; i++) S(34f + i * 5f, LevelBuilder.C.z1 - 0.5f, 180f, T);
            foreach (var x in new[] { 73.5f, 88.5f }) S(x, LevelBuilder.E.z1 - 0.5f, 180f, T);
            S(4.2f, 4.0f, 0f, T); S(14.3f, 4.1f, 0f, T); S(39.2f, 6.2f, 0f, T); S(49.3f, 6.1f, 0f, T); S(88.8f, 3.0f, 10f, T);
            // tea corners
            S(30.6f, 7.0f, 90f, T); S(32.6f, 7.0f, -90f, T); S(84.4f, 3.0f, 90f, T); S(86.4f, 3.0f, -90f, T);   // standing round the tea tables
            // an argument in the carpet yard
            S(90.4f, -3.4f, 90f, Spectator.Role.Argue); S(91.4f, -3.4f, -90f, Spectator.Role.Argue);
            // passers-by
            Walk(1.5f, -6.4f, 15.5f, -6.4f); Walk(31f, -8.6f, 56f, -8.6f); Walk(72.5f, -7.6f, 82f, -7.6f);
            // the crowd around the boss court
            S(67.2f, 24f, 90f, W); S(95f, 27f, 270f, W); S(70f, 35.8f, 160f, W); S(92f, 35.8f, 200f, W); S(76f, 36f, 180f, W); S(86f, 36f, 180f, W);

            // stall sounds: coins changing hands, tea glasses and pots, a cart creaking
            foreach (var p in new[] { new Vector3(9f, 1f, 5.7f), new Vector3(39f, 1f, 7.7f), new Vector3(49f, 1f, 7.7f), new Vector3(73.5f, 1f, 4.7f) })
                Kit.Emitter(p, Sfx.Kind.AmbCoins, 4f, 9f, 0.35f, 5f, 30f);
            foreach (var p in new[] { new Vector3(34f, 1f, 7.7f), new Vector3(88.5f, 1f, 4.7f) })
                Kit.Emitter(p, Sfx.Kind.AmbPot, 5f, 11f, 0.3f, 5f, 30f);
        }
        Atmosphere.Add(Chapter, levelRoot);
    }

    EType BossType { get { return Chapter == 2 ? EType.WorkshopBoss : Chapter == 3 ? EType.FinalBoss : EType.Boss; } }
    string BossTitle { get { return Chapter == 2 ? "DIRGHAM  -  WORKSHOP BOSS" : Chapter == 3 ? "NADER  -  GANG LEADER" : "SHAHEEN  -  MARKET BOSS"; } }

    static void ModelFor(GameAssets ga, EType t, out GameObject model, out Material skin)
    {
        model = null; skin = null;
        if (ga == null) return;
        switch (t)
        {
            case EType.Thrower:
            case EType.Basic: model = ga.basicModel; skin = ga.basicMat; break;
            case EType.Fast: model = ga.fastModel; skin = ga.fastMat; break;
            case EType.Heavy: model = ga.heavyModel; skin = ga.heavyMat; break;
            case EType.WorkshopBoss: model = ga.workshopBossModel; skin = ga.workshopBossMat; break;
            case EType.FinalBoss: model = ga.finalBossModel; skin = ga.finalBossMat; break;
            default: model = ga.bossModel; skin = ga.bossMat; break;
        }
        if (model == null) { model = ga.bossModel; skin = ga.bossMat; } // setup not rebuilt yet
    }

    void Crate(float x, float z, PickKind drop) { Breakable.Create(levelRoot, new Vector3(x, 0f, z), drop); }

    void SetupLighting()
    {
        Light moon = null;
        foreach (var l in FindObjectsOfType<Light>()) if (l.type == LightType.Directional) moon = l;
        if (moon == null)
        {
            var go = new GameObject("Moon Light");
            moon = go.AddComponent<Light>();
            moon.type = LightType.Directional;
        }
        // cool moonlight from behind the camera so faces and fists stay readable at night
        moon.transform.rotation = Quaternion.Euler(48f, 25f, 0f);
        moon.color = new Color(0.72f, 0.80f, 1f);
        moon.intensity = 0.62f;
        moon.shadows = LightShadows.Soft;
        moon.shadowStrength = 0.75f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.30f, 0.29f, 0.40f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.035f, 0.045f, 0.11f);
        RenderSettings.fogStartDistance = 45f;
        RenderSettings.fogEndDistance = 170f;
        QualitySettings.shadowDistance = 45f;
        QualitySettings.pixelLightCount = 5;
    }

    // ---------------- menu ----------------

    public void StartGame()
    {
        if (amb != null) amb.SetFight(false);
        if (phase != Phase.Menu) return;
        phase = Phase.Travel;
        runStart = Time.time;
        cam.menuMode = false;
        cam.Snap();
        hud.ShowMenu(false);
        if (Chapter == 0)
        {
            if (training != null) training.Begin();
        }
        else
        {
            hud.ShowGo(true);
        }
        // the chapter card comes after the story intro (straight away when there is none)
        int card = Chapter;
        if (!skipIntro) PlayOnce("ch" + Chapter + "_start", () => { if (hud != null) hud.ShowChapterCard(card); });
        else hud.ShowChapterCard(card);
        skipIntro = false;
    }

    bool skipIntro;

    public void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // Main menu "START GAME": training first, then the market follows.
    public void StartTraining()
    {
        Chapter = 0; skipMenu = true;
        Time.timeScale = 1f;
        LoadingScreen.Load(SceneManager.GetActiveScene().name);
    }

    public void StartChapter(int chapter)
    {
        string[] scenes = { "Market", "Workshop", "Station" };
        if (chapter < 1 || chapter > scenes.Length) return;
        Chapter = chapter;
        skipMenu = true;
        Checkpoint.Restoring = false;
        Time.timeScale = 1f;
        LoadingScreen.Load(scenes[chapter - 1]);
    }

    // End of training.
    public void GoToMarket()
    {
        Cutscene.Play("ch0_end", LoadMarketAfterTraining);
    }

    void LoadMarketAfterTraining()
    {
        Chapter = 1; skipMenu = true;
        Checkpoint.Clear();
        Time.timeScale = 1f;
        LoadingScreen.Load(SceneManager.GetActiveScene().name);
    }

    public void SetFightMusic(bool on) { if (amb != null) amb.SetFight(on); }

    public Fighter SpawnEnemy(EType t, Vector3 pos)
    {
        var ga = GameAssets.I;
        var a = Tuning.Get(t);
        GameObject model; Material skin;
        ModelFor(ga, t, out model, out skin);
        Vector3 look = player.transform.position - pos; look.y = 0f;
        float yaw = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look).eulerAngles.y : 0f;
        var f = Fighter.Spawn(model, ga != null ? ga.fighterController : null, a.name, pos + Vector3.up * 0.05f, yaw, a.height, 1, a.tint, skin, 1f);
        f.gameObject.AddComponent<EnemyAI>().Init(t, f, player);
        f.Died += OnEnemyDied;
        hud.AddEnemyBar(f);
        return f;
    }

    public void ToMenu()
    {
        Chapter = 1;
        skipMenu = false;
        Time.timeScale = 1f;
        LoadingScreen.Load("Market");
    }

    public bool CanContinue { get { return Checkpoint.Saved && phase == Phase.Lost; } }

    // Knocked out: reload the market and start again at the last placed checkpoint.
    public void ContinueFromCheckpoint()
    {
        if (!Checkpoint.Saved) { Restart(); return; }
        Checkpoint.Restoring = true;
        skipMenu = true;
        Time.timeScale = 1f;
        LoadingScreen.Load(SceneManager.GetActiveScene().name);
    }

    void PlaceCheckpoint(Checkpoint cp)
    {
        foreach (var other in Checkpoint.Posts) if (other != cp && other.placed) other.SetPlaced(false, false);
        cp.SetPlaced(true, true);
        Checkpoint.Saved = true;
        Checkpoint.SavedChapter = Chapter;
        Checkpoint.Stage = stageIdx;
        Checkpoint.PostIndex = cp.index;
        Checkpoint.Pos = cp.transform.position + new Vector3(0.8f, 0f, 1.2f);
        Checkpoint.Score = score;
        Checkpoint.Medkits = inv != null ? inv.medkits : 0;
        Checkpoint.PowerUps = inv != null ? inv.powerUps : 0;
        Checkpoint.Energy = inv != null ? inv.energy : 0f;
        Checkpoint.Ko = koCount; Checkpoint.MaxCombo = maxCombo; Checkpoint.Parries = parries;
        Checkpoint.DamageTaken = damageTaken;
        Checkpoint.Elapsed = Time.time - runStart;
        int mask = 0; for (int i = 0; i < secrets.Length; i++) if (secrets[i].found) mask |= 1 << i;
        Checkpoint.SecretsMask = mask;
        Checkpoint.SavedGone.Clear();
        foreach (var k in Checkpoint.LiveGone) Checkpoint.SavedGone.Add(k);
        hud.Message("CHECKPOINT PLACED", 1.8f);
        Sfx.Play(Sfx.Kind.Power, 0.8f);
    }

    void RestoreCheckpoint()
    {
        stageIdx = Mathf.Clamp(Checkpoint.Stage, 0, stages.Length - 1);
        score = Checkpoint.Score; hud.SetScore(score);
        koCount = Checkpoint.Ko; maxCombo = Checkpoint.MaxCombo; parries = Checkpoint.Parries; damageTaken = Checkpoint.DamageTaken;
        if (inv != null) { inv.medkits = Checkpoint.Medkits; inv.powerUps = Checkpoint.PowerUps; inv.energy = Checkpoint.Energy; }
        secretsFound = 0;
        for (int i = 0; i < secrets.Length; i++)
            if ((Checkpoint.SecretsMask & (1 << i)) != 0) { secrets[i].found = true; secretsFound++; }
        hintJump = stageIdx >= 1; hintCrouch = stageIdx >= 2;
        // crates, boards and pickups that were already used up stay gone
        foreach (var b in Breakable.All.ToArray())
        {
            if (b == null || !Checkpoint.SavedGone.Contains(b.key)) continue;
            if (b.dropsPickup) Breakable.CratesBroken++;
            Destroy(b.gameObject);
        }
        foreach (var p in Pickup.All.ToArray())
            if (p != null && Checkpoint.SavedGone.Contains(p.key)) Destroy(p.gameObject);
        foreach (var k in Checkpoint.SavedGone) Checkpoint.LiveGone.Add(k);
        foreach (var cp in Checkpoint.Posts) cp.SetPlaced(cp.index == Checkpoint.PostIndex, false);
    }

    public void Restart()
    {
        skipMenu = true;
        Time.timeScale = 1f;
        LoadingScreen.Load(SceneManager.GetActiveScene().name);
    }

    // ---------------- loop ----------------

    void Update()
    {
        // Use unscaled input and timing while the boss reaction freezes the fight.
        if (Cutscene.Playing) { Time.timeScale = 0f; return; }
        if (ReactionPlaying)
        {
            Time.timeScale = 0f;
            UpdateBossReaction();
            return;
        }
        if (UpdateDeveloperPanel()) return;
        UpdateCoop();
        UpdateJoin();
        // time scale: pause > hit-stop > slow motion > normal
        if (!paused)
        {
            float u = Time.unscaledTime;
            float want = u < stopUntil ? 0.05f : (u < slowUntil ? slowScale : 1f);
            if (!Mathf.Approximately(Time.timeScale, want)) Time.timeScale = want;
        }

        if (hud != null && hud.SettingsOpen) return; // the settings screen handles its own input
        if (Input.GetKeyDown(KeyCode.F1))
        {
            Pad.Cycle(); Controls.ResetPad(); Controls.Save();
            hud.Message(Loc.F("CONTROLLER: {0}", Pad.Current.name), 1.5f);
        }

        if (phase == Phase.Menu)
        {
            return;
        }

        if ((Input.GetKeyDown(KeyCode.Escape) || Controls.Down(Act.Pause)) && !ended && !JoinedThisFrame) TogglePause();
        if ((ended || paused) && Input.GetKeyDown(KeyCode.R)) { if (CanContinue) ContinueFromCheckpoint(); else Restart(); return; }
        if (ended && Controls.PadPressed(Act.Pause)) { if (CanContinue) ContinueFromCheckpoint(); else Restart(); return; }
        if (ended || paused || player == null) return;

        if (combo > 0)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f) { combo = 0; hud.SetCombo(0); }
        }

        Vector3 pp = player.transform.position;
        if (Chapter == 0) hintJump = hintCrouch = true;
        if (!hintJump && LevelBuilder.JumpHintZone.Contains(pp)) { hintJump = true; Notify("Blocked!  Jump over it:  SPACE  /  Cross", 3.5f); }
        if (!hintCrouch && LevelBuilder.CrouchHintZone.Contains(pp)) { hintCrouch = true; Notify("Too low!  Crouch under it:  hold CTRL  /  L2", 3.5f); }
        foreach (var sc in secrets)
        {
            if (sc.found || !sc.area.Contains(pp, 0.3f)) continue;
            sc.found = true;
            secretsFound++;
            if (secretsFound >= secrets.Length) Achievements.Unlock("explorer");
            AddScore(500);
            hud.Message("SECRET FOUND  +500", 2.2f);
            Sfx.Play(Sfx.Kind.Clear);
        }

        if (stageIdx >= stages.Length) return;
        var s = stages[stageIdx];

        if (phase == Phase.Travel)
        {
            foreach (var cp in Checkpoint.Posts)
            {
                if (cp.placed || cp.stage != stageIdx) continue;
                Vector3 d = cp.transform.position - pp; d.y = 0f;
                if (d.magnitude > 2.2f) continue;
                if (Controls.Down(Act.Interact)) PlaceCheckpoint(cp);
                else Notify(Loc.F("Press {0} / {1} to PLACE A CHECKPOINT", Controls.KeyLabel(Controls.Key(Act.Interact)),
                    Controls.PadLabel(Controls.PadBinding(Act.Interact))), 0.3f);
                break;
            }
            if (s.area.Contains(pp, s.triggerInset)) BeginStage(s);
        }
        else if (phase == Phase.Fight)
        {
            UpdateBossBreak();
            alive.RemoveAll(f => f == null || !f.Alive);
            if (alive.Count == 0)
            {
                if (waveIdx + 1 < s.waves.Length)
                {
                    if (nextWaveAt < 0f) nextWaveAt = Time.time + 1.0f;
                    else if (Time.time >= nextWaveAt) { nextWaveAt = -1f; waveIdx++; SpawnWave(s); }
                }
                else ClearStage(s);
            }
        }
    }

    void BeginStage(Stage s)
    {
        if (s == stages[stages.Length - 1] && !devSkippingIntro) PlayOnce("ch" + Chapter + "_boss", null);
        stageDamageStart = damageTaken;
        phase = Phase.Fight; waveIdx = 0; nextWaveAt = -1f;
        PullPartnerIn(s.area);
        foreach (var g in s.gates) g.go.SetActive(true);
        hud.ShowGo(false);
        hud.Message(s.title, 2f);
        hud.SetArea(s.title);
        if (amb != null) amb.SetFight(true);
        SpawnWave(s);
        // after the first fight, things start falling from above while you fight
        int si = System.Array.IndexOf(stages, s);
        if (Chapter != 2 && si >= 1) Dropper.Begin(levelRoot, s.area, Chapter, si == stages.Length - 1);
    }

    // A free spot inside the room, away from the player, the fountain and other new enemies.
    Vector3 SpawnPoint(Stage s, List<Vector3> used)
    {
        Vector3 pp = player.transform.position;
        Vector3 best = s.area.Center; float bestScore = -1f;
        for (int i = 0; i < 30; i++)
        {
            Vector3 p = new Vector3(Random.Range(s.area.x0 + 2f, s.area.x1 - 2f), 0f, Random.Range(s.area.z0 + 2.2f, s.area.z1 - 3.2f));
            if ((p - LevelBuilder.FountainPos).magnitude < LevelBuilder.FountainRadius + 1.5f) continue;
            float d = (p - pp).magnitude;
            float nearest = 99f;
            foreach (var u in used) nearest = Mathf.Min(nearest, (u - p).magnitude);
            float sc = Mathf.Min(d, 9f) + Mathf.Min(nearest, 3f) * 2f;
            if (d < 5.5f) sc -= 20f;
            if (sc > bestScore) { bestScore = sc; best = p; }
        }
        used.Add(best);
        return best;
    }

    void SpawnWave(Stage s)
    {
        var ga = GameAssets.I;
        EType[] baseWave = s.waves[waveIdx];
        // more players, more enemies: repeat the regular ones of the wave (bosses come alone)
        var waveList = new List<EType>(baseWave);
        int extra = Tuning.ExtraEnemies(baseWave.Length);
        for (int k = 0, src = 0; k < extra && baseWave.Length > 0; src++)
        {
            var e = baseWave[src % baseWave.Length];
            if (Tuning.IsBoss(e)) { if (src > baseWave.Length * 2) break; continue; }
            waveList.Add(e); k++;
        }
        if (Chapter == 2 && !Tuning.IsBoss(baseWave[0]))
            waveList.Add(EType.Thrower);
        SpawnEnemies(s, waveList.ToArray());
    }

    void SpawnEnemies(Stage s, EType[] wave)
    {
        var ga = GameAssets.I;
        var used = new List<Vector3>();
        Vector3 pp = player.transform.position;
        for (int i = 0; i < wave.Length; i++)
        {
            EType t = wave[i];
            var a = Tuning.Get(t);
            Vector3 pos = Tuning.IsBoss(t) ? s.bossSpawn : SpawnPoint(s, used);

            GameObject model; Material skin; float slim = 1f;
            ModelFor(ga, t, out model, out skin);
            Vector3 look = pp - pos; look.y = 0f;
            float yaw = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look).eulerAngles.y : 0f;
            var f = Fighter.Spawn(model, ga != null ? ga.fighterController : null, a.name, pos + Vector3.up * 0.05f,
                yaw, a.height, 1, a.tint, skin, slim);
            var ai = f.gameObject.AddComponent<EnemyAI>();
            ai.Init(t, f, player);
            f.Died += OnEnemyDied;
            f.Damaged += OnEnemyDamaged;
            // Every other enemy jumps in over the stalls along the back wall instead of just appearing.
            if (!Tuning.IsBoss(t) && t != EType.Thrower && i % 2 == 1)
            {
                Vector3 from = new Vector3(Mathf.Clamp(pos.x + Random.Range(-2f, 2f), s.area.x0 + 1.5f, s.area.x1 - 1.5f), 0.05f, s.area.z1 - 0.45f);
                f.transform.position = from;
                f.Leap(pos + Vector3.up * 0.05f, 0.75f);
            }
            alive.Add(f);
            if (Tuning.IsBoss(t))
            {
                hud.SetBoss(f, BossTitle);
                if (ga != null) hud.SetBossPortrait(Chapter == 2 ? ga.portraitDirgham : Chapter == 3 ? ga.portraitNader : ga.portraitBoss);
                if (!devSkippingIntro) BossIntro.Play(f, BossIntro.For(Chapter), hud, null);
            }
            else hud.AddEnemyBar(f);
        }
    }

    void OnEnemyDamaged(Fighter victim, float dmg, Fighter from)
    {
        if (dmg < 12f || victim == null) return;
        // A hard hit next to a stall knocks its goods onto the street.
        for (int i = 0; i < LevelBuilder.Stalls.Count; i++)
        {
            var st = LevelBuilder.Stalls[i];
            Vector3 d = victim.transform.position - st.pos; d.y = 0f;
            if (Mathf.Abs(d.x) > 1.9f || d.z < -2.6f || d.z > 0.5f) continue;
            if (Time.time - st.lastSpill < 4f) continue;
            st.lastSpill = Time.time;
            LevelBuilder.Stalls[i] = st;
            Life.Spill(st.pos, st.goodsMat);
        }
    }

    void ClearStage(Stage s)
    {
        Dropper.Stop();
        ReviveAfterFight();
        if (damageTaken <= stageDamageStart + 0.01f) Achievements.Unlock("untouchable");
        if (s == stages[stages.Length - 1])
            Achievements.Unlock(Chapter == 2 ? "dirgham" : Chapter == 3 ? "nader" : "champion");
        foreach (var g in s.gates) g.go.SetActive(false);
        stageIdx++;
        if (amb != null) amb.SetFight(false);
        if (stageIdx >= stages.Length)
        {
            phase = Phase.Won;
            Invoke("ShowWin", 2.2f);
        }
        else
        {
            phase = Phase.Travel;
            hud.Message("AREA CLEAR", 1.6f);
            hud.ShowGo(true);
            Sfx.Play(Sfx.Kind.Clear);
        }
    }

    // Each story video plays once per session (not again on every restart or retry).
    static readonly HashSet<string> seenVideos = new HashSet<string>();
    static void PlayOnce(string name, System.Action then)
    {
        if (seenVideos.Contains(name)) { if (then != null) then(); return; }
        seenVideos.Add(name);
        Cutscene.Play(name, then);
    }

    void ShowWin()
    {
        Dropper.Stop();
        ended = true;
        // the boss beaten, then the story going on
        Cutscene.Play("ch" + Chapter + "_win", () => Cutscene.Play("ch" + Chapter + "_end", ShowWinCard));
    }

    void ShowWinCard()
    {
        hud.SetBoss(null, null);
        string rank = Rank();
        if (rank == "S") Achievements.Unlock("rank_s");
        hud.ShowEnd(true, score, Stats(), rank);
        Sfx.Play(Sfx.Kind.Win);
    }

    void ShowLose()
    {
        Dropper.Stop();
        ended = true;
        // who finished Karim decides the scene: the chapter's boss, or one of his men
        string scene = killedByBoss ? "lose_boss" + Chapter : "lose_enemy";
        if (!Cutscene.Exists(scene)) scene = Cutscene.PickVariant("lose_", 3);
        Cutscene.Play(scene, ShowLoseCard);
    }

    void ShowLoseCard()
    {
        hud.ShowEnd(false, score, Stats(), null, Checkpoint.Saved);
        Sfx.Play(Sfx.Kind.Lose);
    }

    void OnPlayerLandedHit(Fighter attacker, Fighter victim, AttackDef def)
    {
        if (inv != null && def != Tuning.P_Special) inv.AddEnergy(Tuning.EnergyPerHit);
        combo++; comboTimer = 2.2f;
        if (combo > maxCombo) maxCombo = combo;
        if (combo >= 15) Achievements.Unlock("combo15");
        if (def == Tuning.P_Special) { specialHits++; if (specialHits >= 3) Achievements.Unlock("blast3"); }
        HitStop(def != null && def.heavy ? Tuning.HitStopHeavy : Tuning.HitStopLight);
        score += 10 + Mathf.Min(combo, 20) * 2;
        hud.SetCombo(combo);
        hud.SetScore(score);
        if (def != null && def.heavy) Shake(0.18f);
    }

    bool killedByBoss;
    void OnPlayerDamaged(Fighter victim, float dmg, Fighter from)
    {
        if (from != null) { var fai = from.GetComponent<EnemyAI>(); killedByBoss = fai != null && Tuning.IsBoss(fai.type); }
        if (inv != null) inv.AddEnergy(Tuning.EnergyPerHitTaken);
        damageTaken += dmg;
        HitStop(Tuning.HitStopTaken);
        combo = 0; hud.SetCombo(0);
        Shake(0.22f);
    }

    void OnPlayerDied(Fighter f)
    {
        if (phase == Phase.Won) return;
        if (PartnerCarriesOn()) return;
        phase = Phase.Lost;
        Invoke("ShowLose", 1.6f);
    }

    void OnEnemyDied(Fighter f)
    {
        var ai = f.GetComponent<EnemyAI>();
        koCount++;
        Achievements.Unlock("first_ko");
        if (Ambience.I != null) Ambience.I.Cheer(ai != null && Tuning.IsBoss(ai.type) ? 1.6f : 1f);
        score += ai != null ? Tuning.Get(ai.type).score : 100;
        hud.SetScore(score);
        if (ai != null && Tuning.IsBoss(ai.type)) Shake(0.5f);
        Destroy(f.gameObject, 4f);
    }

    public void TogglePause()
    {
        if (BossIntro.Playing || Cutscene.Playing || ReactionPlaying || devPanel) return;
        if (ended || phase == Phase.Menu) return;
        paused = !paused;
        Time.timeScale = paused ? 0f : 1f;
        hud.ShowPause(paused);
    }

    public void Notify(string msg, float seconds = 2f) { if (hud != null) hud.Notify(msg, seconds); }

    // Special attack: a shockwave ring, a moment of slow motion and a big camera shake.
    public void SpecialBlast(Vector3 at)
    {
        var ga = GameAssets.I;
        var ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(ring.GetComponent<Collider>());
        ring.transform.position = at + Vector3.up * 0.08f;
        ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        if (ga != null) ring.GetComponent<Renderer>().sharedMaterial = ga.M("ring");
        ring.AddComponent<ShockRing>();
        hud.Message("POWER PUNCH!", 1.2f);
        Shake(0.6f);
        specialHits = 0;
        slowScale = 0.25f; slowUntil = Time.unscaledTime + 0.35f;
    }

    public void HitStop(float seconds)
    {
        if (!Controls.HitStop || paused || seconds <= 0f) return;
        stopUntil = Mathf.Max(stopUntil, Time.unscaledTime + seconds);
    }

    public void DamageNumber(Vector3 world, float dmg, bool onPlayer, bool blocked)
    {
        if (hud != null) hud.DamageNumber(world, dmg, onPlayer, blocked);
    }

    public void AchievementUnlocked(Achievements.Entry e)
    {
        if (hud != null) hud.Toast("ACHIEVEMENT UNLOCKED", e.title);
        Sfx.Play(Sfx.Kind.Power, 0.8f);
    }

    // At half health the boss calls his men: he backs off to a corner of the yard (untouchable) and
    // 5-6 of them jump in. When they are down, he comes back to finish the fight.
    EnemyAI bossBreakAI; readonly List<Fighter> bossMinions = new List<Fighter>(); bool bossBreakDone;

    public void BossEnraged()
    {
        if (hud != null) hud.Message(Chapter == 2 ? "DIRGHAM IS ENRAGED!" : Chapter == 3 ? "NADER IS ENRAGED!" : "SHAHEEN IS ENRAGED!", 2f);
        Shake(0.5f);
        if (bossBreakDone || stageIdx >= stages.Length) return;
        bossBreakDone = true;
        Fighter boss = alive.Find(x => x != null && x.Alive && x.GetComponent<EnemyAI>() != null && Tuning.IsBoss(x.GetComponent<EnemyAI>().type));
        if (boss == null) return;
        bossBreakAI = boss.GetComponent<EnemyAI>();
        var s = stages[stageIdx];
        // the corner of the yard furthest from the player
        Vector3 pp = player.transform.position, best = s.area.Center; float bd = -1f;
        foreach (var c in new[] { new Vector3(s.area.x0 + 2f, 0f, s.area.z1 - 2f), new Vector3(s.area.x1 - 2f, 0f, s.area.z1 - 2f),
                                  new Vector3(s.area.x0 + 2f, 0f, s.area.z0 + 3f), new Vector3(s.area.x1 - 2f, 0f, s.area.z0 + 3f) })
        { float d = (c - pp).magnitude; if (d > bd) { bd = d; best = c; } }
        bossBreakAI.Retreat(best);
        if (Chapter == 2) boss.invulnerable = true;
        bossBreakMin = Time.time + 3f;
        int n = 5 + (Chapter >= 3 ? 1 : 0);
        var list = new List<EType>();
        for (int i = 0; i < n; i++) list.Add(i == 0 || (Chapter >= 2 && i == 3) ? EType.Heavy : i % 2 == 0 ? EType.Basic : EType.Fast);
        StartCoroutine(BossMinions(s, list.ToArray()));
    }

    System.Collections.IEnumerator BossMinions(Stage s, EType[] list)
    {
        yield return new WaitForSeconds(1.4f);
        hud.Message(Chapter == 2 ? "DIRGHAM CALLS HIS MEN!" : Chapter == 3 ? "NADER CALLS HIS MEN!" : "SHAHEEN CALLS HIS MEN!", 2f);
        int before = alive.Count;
        SpawnEnemies(s, list);
        for (int i = before; i < alive.Count; i++) bossMinions.Add(alive[i]);
    }

    void UpdateBossBreak()
    {
        if (bossBreakAI == null || !bossBreakAI.Retreating) return;
        bossMinions.RemoveAll(m => m == null || !m.Alive);
        if (bossMinions.Count > 0 || Time.time < bossBreakMin) return;
        bossBreakAI.EndRetreat();
        hud.Message(Chapter == 2 ? "DIRGHAM IS BACK!" : Chapter == 3 ? "NADER IS BACK!" : "SHAHEEN IS BACK!", 1.6f);
        Sfx.Play(Sfx.Kind.Warning);
    }
    float bossBreakMin;

    string[] Stats()
    {
        float elapsed = Time.time - runStart;
        return new[]
        {
            $"{(int)(elapsed / 60f)}:{(int)(elapsed % 60f):00}",
            koCount.ToString(),
            $"×{maxCombo}",
            Mathf.RoundToInt(damageTaken).ToString(),
            parries.ToString(),
            $"{secretsFound}/{secrets.Length}"
        };
    }

    string Rank()
    {
        float t = Time.time - runStart;
        int pts = 0;
        pts += damageTaken < 25f ? 3 : damageTaken < 70f ? 2 : damageTaken < 140f ? 1 : 0;
        pts += t < 300f ? 2 : t < 480f ? 1 : 0;
        pts += maxCombo >= 15 ? 2 : maxCombo >= 8 ? 1 : 0;
        pts += secretsFound >= secrets.Length ? 1 : 0;
        pts += Controls.Difficulty == 2 ? 1 : 0;
        return pts >= 7 ? "S" : pts >= 5 ? "A" : pts >= 3 ? "B" : "C";
    }

    public void AddScore(int points) { score += points; if (hud != null) hud.SetScore(score); }
    public void BossAttackPrompt(string text) { if (hud != null) hud.Message(text, 0.15f); }

    public void BossWarning() { if (hud != null) hud.Message("!", 0.7f); }
    public void Shake(float amount) { if (cam != null) cam.Shake(amount); }
}
