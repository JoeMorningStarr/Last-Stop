using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The whole interface, built in code: player card, score/combo, boss bar, enemy bars, notices,
// main menu, pause menu, end screen and settings (in HUD.Settings.cs).
[DefaultExecutionOrder(30)]
public partial class HUD : MonoBehaviour
{
    // colors come from UITheme (modern, simple, warm like the market at night)
    static readonly Color Orange = UITheme.Amber;
    static readonly Color Cream = UITheme.Text;
    static readonly Color Dark = UITheme.Panel;
    static readonly Color HpGreen = UITheme.Teal;
    static readonly Color EnergyBlue = UITheme.Energy;

    Font font, fontDisplay, fontBody; GameAssets ga;
    RectTransform canvasRect;
    RectTransform bossFill, bossRoot, energyFill;
    Text scoreText, comboText, comboLabel, messageText, goText, bossName, endTitle, endScore, noticeText, warnText;
    Text medkitCount, powerCount, specialText, medkitKey, powerKey, hintText;
    GameObject endPanel, menuPanel, gameplayRoot, pausePanel, noticeBack;
    Button continueButton; RectTransform endRestart, endMenu;
    RawImage bossPortrait;
    public void SetBossPortrait(Texture t) { if (bossPortrait != null && t != null) { bossPortrait.texture = t; bossPortrait.color = Color.white; } }
    Image[] hpSegs; Image energyImg; RawImage boltIcon, medIcon;
    Fighter player, boss; Inventory inv;
    float messageUntil, noticeUntil, comboPop; bool goOn;
    const int Segments = 12;
    System.Action onRestartCb, onMenuCb, onPauseCb;

    class EnemyBar { public Fighter f; public RectTransform root, fill; }
    class Floater { public Text t; public Vector3 world; public float age; }
    readonly List<Floater> floaters = new List<Floater>();
    Text endRank, toastTitle, toastName; RectTransform toastRoot; float toastUntil;
    readonly List<EnemyBar> bars = new List<EnemyBar>();

    public static HUD Create(System.Action onRestart, System.Action onStart, System.Action onExit, System.Action onMenu, System.Action onPause)
    {
        var go = new GameObject("HUD");
        var hud = go.AddComponent<HUD>();
        hud.BuildUI(onRestart, onStart, onExit, onMenu, onPause);
        return hud;
    }

    // ---------------- builders ----------------

    static readonly Vector2 TL = new Vector2(0f, 1f), TR = new Vector2(1f, 1f), CC = new Vector2(0.5f, 0.5f),
                            BL = new Vector2(0f, 0f), BC = new Vector2(0.5f, 0f), TC = new Vector2(0.5f, 1f);

    RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = anchor;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    RectTransform Panel(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Sprite sprite = null)
    {
        var rt = Rect(name, parent, anchor, pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; }
        return rt;
    }

    RectTransform Stretch(string name, Transform parent, Color color, Sprite sprite = null, float inset = 0f)
    {
        var rt = Panel(name, parent, CC, Vector2.zero, Vector2.zero, color, sprite);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = CC;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        return rt;
    }

    RectTransform Fill(RectTransform back, Color color, float inset = 3f)
    {
        var rt = Panel("Fill", back, CC, Vector2.zero, Vector2.zero, color, ga != null ? ga.spBarFill : null);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        return rt;
    }

    Text Label(string text, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color color, bool shadow = true)
    {
        var rt = Rect("Text", parent, anchor, pos, size);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = fontSize >= UITheme.DisplaySize ? (fontDisplay ?? font) : (fontBody ?? font); t.fontSize = fontSize; t.alignment = align; t.color = color; t.text = Loc.T(text);
        if (Loc.Arabic) t.gameObject.AddComponent<RtlWrap>();   // multi-line Arabic keeps its lines in reading order
        t.fontStyle = FontStyle.Normal;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        if (shadow)
        {
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f); sh.effectDistance = new Vector2(2f, -2f);
        }
        return t;
    }

    RawImage Picture(Texture tex, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = Rect("Picture", parent, anchor, pos, size);
        var raw = rt.gameObject.AddComponent<RawImage>();
        raw.texture = tex; raw.raycastTarget = false;
        if (tex == null) raw.color = new Color(1f, 1f, 1f, 0f);
        return raw;
    }

    Button MakeButton(string text, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color, System.Action onClick, int fontSize = 32)
    {
        var rt = Rect("Button", parent, anchor, pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = Color.white;
        if (ga != null && ga.spButton != null) { img.sprite = ga.spButton; img.type = Image.Type.Sliced; }
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var cb = b.colors;
        cb.normalColor = color;
        cb.highlightedColor = Color.Lerp(color, Color.white, 0.12f);   // a gentle lift, the amber border does the rest
        cb.selectedColor = Color.Lerp(color, Color.white, 0.12f);
        cb.pressedColor = color * 0.75f;
        cb.colorMultiplier = 1f; cb.fadeDuration = 0.08f;
        b.colors = cb;
        bool light = color.grayscale > 0.6f;
        Label(text, rt, CC, Vector2.zero, size, fontSize, TextAnchor.MiddleCenter, light ? new Color(0.1f, 0.08f, 0.06f) : Color.white, !light);
        b.onClick.AddListener(() => { Sfx.Play(Sfx.Kind.Click); if (onClick != null) onClick(); });
        return b;
    }

    // ---------------- layout ----------------

    void BuildUI(System.Action onRestart, System.Action onStart, System.Action onExit, System.Action onMenu, System.Action onPause)
    {
        ga = GameAssets.I;
        onRestartCb = onRestart; onMenuCb = onMenu; onPauseCb = onPause;
        font = ga != null && ga.uiFont != null ? ga.uiFont : null;
        if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI", "Tahoma" }, 32);
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        fontDisplay = UITheme.Display(font); fontBody = UITheme.Body(font);

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        canvasRect = GetComponent<RectTransform>();
        if (FindObjectOfType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        Sprite spPanel = ga != null ? ga.spPanel : null, spBar = ga != null ? ga.spBarBg : null, spSlot = ga != null ? ga.spSlot : null, spBadge = ga != null ? ga.spBadge : null;

        gameplayRoot = Stretch("Gameplay", transform, new Color(0f, 0f, 0f, 0f)).gameObject;
        Transform root = gameplayRoot.transform;

        // ---- player card ----
        var card = Panel("PlayerCard", root, TL, new Vector2(22f, -18f), new Vector2(610f, 176f), Dark, spPanel);
        Picture(ga != null ? ga.portrait : null, card, TL, new Vector2(8f, -10f), new Vector2(156f, 156f));
        Label("KARIM", card, TL, new Vector2(178f, -8f), new Vector2(260f, 38f), 32, TextAnchor.MiddleLeft, Orange);
        Label("THE BOXER", card, TL, new Vector2(330f, -12f), new Vector2(258f, 30f), 17, TextAnchor.MiddleRight, Muted, false);

        var hpBack = Panel("HealthBack", card, TL, new Vector2(178f, -50f), new Vector2(410f, 30f), new Color(0f, 0f, 0f, 0.75f), spBar);
        hpSegs = new Image[Segments];
        float gap = 3f, segW = (410f - 8f - gap * (Segments - 1)) / Segments;
        for (int i = 0; i < Segments; i++)
        {
            var seg = Panel("HP" + i, hpBack, new Vector2(0f, 0.5f), new Vector2(4f + i * (segW + gap), 0f), new Vector2(segW, 22f), HpGreen, ga != null ? ga.spBarFill : null);
            hpSegs[i] = seg.GetComponent<Image>();
        }

        Label("SPECIAL", card, TL, new Vector2(178f, -86f), new Vector2(96f, 22f), 18, TextAnchor.MiddleLeft, EnergyBlue);
        var eBack = Panel("EnergyBack", card, TL, new Vector2(272f, -86f), new Vector2(316f, 22f), new Color(0f, 0f, 0f, 0.75f), spBar);
        energyFill = Fill(eBack, EnergyBlue, 3f);
        eBack.gameObject.AddComponent<NoMirror>();   // the bar fills left-to-right in both languages
        energyImg = energyFill.GetComponent<Image>();
        specialText = Label("", eBack, CC, Vector2.zero, new Vector2(316f, 22f), 15, TextAnchor.MiddleCenter, Color.white);

        // item slots
        var slot1 = Panel("MedkitSlot", card, TL, new Vector2(178f, -114f), new Vector2(118f, 52f), new Color(1f, 1f, 1f, 0.95f), spSlot);
        medIcon = Picture(ga != null ? ga.iconMedkit : null, slot1, new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(42f, 42f));
        medkitCount = Label("x0", slot1, new Vector2(0f, 0.5f), new Vector2(54f, 0f), new Vector2(60f, 40f), 26, TextAnchor.MiddleLeft, Color.white);
        var k1 = Panel("Key", slot1, TR, new Vector2(4f, 10f), new Vector2(44f, 22f), Orange, spBadge);
        medkitKey = Label("1", k1, CC, Vector2.zero, new Vector2(44f, 22f), 14, TextAnchor.MiddleCenter, new Color(0.1f, 0.06f, 0.02f), false);
        var slot2 = Panel("PowerSlot", card, TL, new Vector2(312f, -114f), new Vector2(118f, 52f), new Color(1f, 1f, 1f, 0.95f), spSlot);
        boltIcon = Picture(ga != null ? ga.iconBolt : null, slot2, new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(42f, 42f));
        powerCount = Label("x0", slot2, new Vector2(0f, 0.5f), new Vector2(54f, 0f), new Vector2(60f, 40f), 26, TextAnchor.MiddleLeft, Color.white);
        var k2 = Panel("Key", slot2, TR, new Vector2(4f, 10f), new Vector2(44f, 22f), Orange, spBadge);
        powerKey = Label("2", k2, CC, Vector2.zero, new Vector2(44f, 22f), 14, TextAnchor.MiddleCenter, new Color(0.1f, 0.06f, 0.02f), false);

        // ---- score, combo, pause ----
        // score box: same height and top line as the pause button, with a clear gap between them
        var scoreBack = Panel("ScoreBack", root, TR, new Vector2(-110f, -22f), new Vector2(300f, 72f), Dark, spPanel);
        Panel("Score Accent", scoreBack, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(3f, 40f), Orange);
        Label("SCORE", scoreBack, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(90f, 30f), 18, TextAnchor.MiddleLeft, Orange, false);
        scoreText = Label("0", scoreBack, new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(190f, 60f), 38, TextAnchor.MiddleRight, Cream, false);
        comboText = Label("", root, TR, new Vector2(-110f, -100f), new Vector2(300f, 80f), 72, TextAnchor.MiddleRight, new Color(1f, 0.82f, 0.25f));
        comboLabel = Label("", root, TR, new Vector2(-112f, -176f), new Vector2(300f, 30f), 24, TextAnchor.MiddleRight, Orange);
        var pbtn = MakeButton("", root, TR, new Vector2(-22f, -22f), new Vector2(72f, 72f), UITheme.Panel, onPause);
        Picture(ga != null ? ga.iconPause : null, pbtn.transform, CC, Vector2.zero, new Vector2(64f, 64f));

        // ---- boss bar ----
        bossRoot = Panel("BossCard", root, BC, new Vector2(30f, 36f), new Vector2(1060f, 92f), Dark, spPanel);
        bossPortrait = Picture(ga != null ? ga.portraitBoss : null, bossRoot, new Vector2(0f, 0.5f), new Vector2(-70f, 8f), new Vector2(132f, 132f));
        bossName = Label("MARKET BOSS", bossRoot, TL, new Vector2(80f, -8f), new Vector2(960f, 36f), 28, TextAnchor.MiddleLeft, Cream);
        var bossBack = Panel("BossBack", bossRoot, BL, new Vector2(76f, 14f), new Vector2(962f, 30f), new Color(0f, 0f, 0f, 0.75f), spBar);
        bossFill = Fill(bossBack, new Color(0.92f, 0.28f, 0.16f));
        bossBack.gameObject.AddComponent<NoMirror>();
        bossRoot.gameObject.SetActive(false);

        // ---- centre messages ----
        messageText = Label("", root, CC, new Vector2(0f, 230f), new Vector2(1400f, 120f), 76, TextAnchor.MiddleCenter, Cream);
        var mo = messageText.gameObject.AddComponent<Outline>(); mo.effectColor = new Color(0f, 0f, 0f, 0.6f); mo.effectDistance = new Vector2(3f, -3f);
        goText = Label("GO  >>", root, new Vector2(1f, 0.5f), new Vector2(-60f, 120f), new Vector2(360f, 100f), 72, TextAnchor.MiddleRight, UITheme.Gold);
        if (Loc.Arabic)
        {
            // the hint points the way through the level, which runs to the right: keep it right, arrow after the word
            goText.text = ArabicText.Shape("تقدم") + "  >>";
            goText.gameObject.AddComponent<KeepPlace>();
        }
        goText.gameObject.SetActive(false);
        noticeBack = Panel("NoticeBack", root, BC, new Vector2(0f, 150f), new Vector2(900f, 56f), Dark, spPanel).gameObject;
        noticeText = Label("", noticeBack.transform, CC, Vector2.zero, new Vector2(880f, 56f), 26, TextAnchor.MiddleCenter, Cream);
        noticeBack.SetActive(false);
        hintText = Label("", root, BL, new Vector2(24f, 16f), new Vector2(1200f, 26f), 18, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.55f));
        warnText = Label("", transform, TC, new Vector2(0f, -6f), new Vector2(1800f, 36f), 24, TextAnchor.MiddleCenter, new Color(1f, 0.35f, 0.3f));
        toastRoot = Panel("Toast", transform, TC, new Vector2(0f, 120f), new Vector2(560f, 92f), Dark, spPanel);
        toastTitle = Label("", toastRoot, TC, new Vector2(0f, -12f), new Vector2(540f, 28f), 18, TextAnchor.MiddleCenter, Orange, false);
        toastName = Label("", toastRoot, TC, new Vector2(0f, -44f), new Vector2(540f, 40f), 30, TextAnchor.MiddleCenter, Cream, false);
        if (ga == null || ga.setupVersion < GameAssets.RequiredVersion)
            warnText.text = Loc.T("PROJECT SETUP IS OUT OF DATE  -  stop Play and use the menu  Last Stop > Build Scene");

        BuildMenus(onRestart, onStart, onExit, onMenu, onPause);

        BuildSettings(spPanel, spBar);
        BuildNav();
        Rtl.Mirror(transform);   // Arabic: the whole layout right-to-left
        RefreshKeyBadges();
        Controls.Changed += RefreshKeyBadges;
    }

    void OnDestroy()
    {
        if (fxHooked != null) { fxHooked.Damaged -= OnPlayerDamaged; fxHooked.Parried -= OnPlayerParried; }
        Controls.Changed -= RefreshKeyBadges;
        if (menuCutoutMaterial != null) Destroy(menuCutoutMaterial);
    }

    void RefreshKeyBadges()
    {
        if (medkitKey != null) medkitKey.text = Controls.KeyLabel(Controls.Key(Act.Medkit));
        if (powerKey != null) powerKey.text = Controls.KeyLabel(Controls.Key(Act.Power));
        SetPadHint();
    }

    // ---------------- API used by the game ----------------

    public void ShowMenu(bool on)
    {
        if (menuPanel != null) menuPanel.SetActive(on);
        if (!on && chaptersPanel != null) chaptersPanel.SetActive(false);
        if (gameplayRoot != null) gameplayRoot.SetActive(!on);
    }

    public void SetPlayer(Fighter f) { player = f; inv = f != null ? f.GetComponent<Inventory>() : null; }

    public void Notify(string text, float seconds = 2f)
    {
        if (noticeText == null) return;
        noticeText.text = Loc.T(text); noticeUntil = Time.unscaledTime + seconds;
        noticeBack.SetActive(true);
    }

    public void SetPadHint()
    {
        if (hintText == null) return;
        hintText.text = Loc.F("Controller: {0}   |   {1} / {2}: pause & settings", Pad.Current.name,
                        Controls.KeyLabel(Controls.Key(Act.Pause)), Controls.PadLabel(Controls.PadBinding(Act.Pause)));
    }

    public void SetBoss(Fighter f, string name)
    {
        boss = f;
        if (bossRoot != null) bossRoot.gameObject.SetActive(f != null);
        if (bossName != null && name != null) bossName.text = Loc.T(name);
    }

    public void SetScore(int s) { SetScoreSmooth(s); }   // the number counts up smoothly (HUD.Fx.cs)

    public void SetCombo(int c)
    {
        if (comboText == null) return;
        comboText.text = c >= 2 ? "x" + c : "";
        comboLabel.text = c >= 2 ? Loc.T(ComboWord(c)) : "";
        comboText.color = c >= 20 ? UITheme.Coral : c >= 10 ? UITheme.Gold : UITheme.Text;
        if (c >= 2) comboPop = 1f;
    }

    public void Message(string text, float seconds) { if (messageText != null) { messageText.text = Loc.T(text); messageUntil = Time.unscaledTime + seconds; } }
    public void ShowGo(bool on) { goOn = on; if (goText != null) goText.gameObject.SetActive(on); }
    public void ShowPause(bool on) { if (pausePanel != null) pausePanel.SetActive(on); if (!on) CloseSettings(); }

    public void ShowEnd(bool win, int score, string[] stats, string rank, bool canContinue = false)
    {
        if (endPanel == null) return;
        bool continued = canContinue && !win;
        continueButton.gameObject.SetActive(continued);
        endRestart.anchoredPosition = new Vector2(Rtl.Dir * (continued ? 0f : -200f), 61f);
        endMenu.anchoredPosition = new Vector2(Rtl.Dir * (continued ? 400f : 200f), 61f);

        rankBadge.gameObject.SetActive(!string.IsNullOrEmpty(rank));
        endRank.text = rank ?? "";
        endRank.color = rank == "S" ? MenuAccent : rank == "A" ? HpGreen : rank == "B" ? EnergyBlue : Cream;
        endTitle.text = Loc.T(!win ? "KNOCKED OUT" : GameManager.Chapter == 2 ? "WORKSHOP CLEARED" : GameManager.Chapter == 3 ? "STATION CLEARED" : "MARKET CLEARED");
        endTitle.color = win ? Cream : new Color(1f, 0.52f, 0.45f);
        for (int i = 0; i < resultValues.Length; i++) resultValues[i].text = i < stats.Length ? stats[i] : "";
        resultScore = score;
        resultsOpened = Time.unscaledTime;
        endPanel.SetActive(true);
        UpdateResultsMotion();
        ShowGo(false);
    }

    // Floating damage number at a world position (orange on enemies, red on the player, blue when blocked).
    public void DamageNumber(Vector3 world, float dmg, bool onPlayer, bool blocked)
    {
        if (gameplayRoot == null || dmg < 0.5f) return;
        Color c = blocked ? new Color(0.6f, 0.85f, 1f) : (onPlayer ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.85f, 0.35f));
        var t = Label(Mathf.RoundToInt(dmg).ToString(), gameplayRoot.transform, CC, Vector2.zero, new Vector2(140f, 60f), dmg >= 15f ? 44 : 32, TextAnchor.MiddleCenter, c);
        var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0f, 0f, 0f, 0.7f); o.effectDistance = new Vector2(2f, -2f);
        floaters.Add(new Floater { t = t, world = world + new Vector3(Random.Range(-0.2f, 0.2f), 0f, 0f), age = 0f });
    }

    public void Toast(string title, string name)
    {
        if (toastRoot == null) return;
        toastTitle.text = Loc.T(title); toastName.text = Loc.T(name);
        toastUntil = Time.unscaledTime + 3.2f;
        toastRoot.SetAsLastSibling();
    }

    public void AddEnemyBar(Fighter f)
    {
        var back = Panel("EnemyHP", gameplayRoot.transform, CC, Vector2.zero, new Vector2(96f, 13f), new Color(0f, 0f, 0f, 0.7f), ga != null ? ga.spBarBg : null);
        back.SetAsFirstSibling();
        var fill = Fill(back, new Color(0.95f, 0.3f, 0.25f), 2f);
        bars.Add(new EnemyBar { f = f, root = back, fill = fill });
    }

    // ---------------- per frame ----------------

    void LateUpdate()
    {
        UpdatePlayer2();
        UpdateCoach();
        UpdateBossIntro();
        UpdatePro();
        UpdateFx();
        UpdateTitle();
        if (player != null && hpSegs != null)
        {
            float frac = Mathf.Clamp01(player.health / Mathf.Max(1f, player.maxHealth));
            Color full = frac > 0.3f ? HpGreen : Color.Lerp(new Color(0.95f, 0.25f, 0.2f), new Color(1f, 0.5f, 0.4f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f));
            Color empty = new Color(0.16f, 0.16f, 0.2f, 0.9f);
            for (int i = 0; i < hpSegs.Length; i++)
            {
                float segFill = Mathf.Clamp01(frac * hpSegs.Length - i);
                hpSegs[i].color = segFill <= 0f ? empty : Color.Lerp(empty, full, 0.3f + 0.7f * segFill);
            }
        }
        if (inv != null)
        {
            energyFill.anchorMax = new Vector2(Mathf.Clamp01(inv.energy / 100f), 1f);
            energyImg.color = inv.SpecialReady ? Color.Lerp(EnergyBlue, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f)) : EnergyBlue;
            specialText.text = inv.SpecialReady ? Loc.F("READY!  press  {0} / {1}", Controls.KeyLabel(Controls.Key(Act.Special)), Controls.PadLabel(Controls.PadBinding(Act.Special))) : "";
            medkitCount.text = "x" + inv.medkits;
            medIcon.color = inv.medkits > 0 ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            powerCount.text = inv.PowerActive ? Mathf.CeilToInt(inv.powerLeft) + "s" : "x" + inv.powerUps;
            boltIcon.color = inv.PowerActive ? Color.Lerp(Color.white, new Color(1f, 0.9f, 0.3f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f))
                                             : (inv.powerUps > 0 ? Color.white : new Color(1f, 1f, 1f, 0.35f));
        }
        if (boss != null) bossFill.anchorMax = new Vector2(Mathf.Clamp01(boss.health / Mathf.Max(1f, boss.maxHealth)), 1f);
        if (comboText != null && comboPop > 0f)
        {
            comboPop = Mathf.Max(0f, comboPop - Time.unscaledDeltaTime * 4f);
            comboText.transform.localScale = Vector3.one * (1f + 0.35f * comboPop);
        }
        if (messageText != null && Time.unscaledTime > messageUntil && messageText.text.Length > 0) messageText.text = "";
        if (noticeBack != null && noticeBack.activeSelf && Time.unscaledTime > noticeUntil) noticeBack.SetActive(false);
        if (goOn && goText != null) { var c = goText.color; c.a = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 8f); goText.color = c; }

        // achievement banner slides down from the top, waits, then slides back up
        if (toastRoot != null)
        {
            bool show = Time.unscaledTime < toastUntil;
            float y = toastRoot.anchoredPosition.y;
            y = Mathf.MoveTowards(y, show ? -20f : 120f, Time.unscaledDeltaTime * 600f);
            toastRoot.anchoredPosition = new Vector2(0f, y);
        }

        var cam = Camera.main;
        for (int i = floaters.Count - 1; i >= 0; i--)
        {
            var fl = floaters[i];
            fl.age += Time.unscaledDeltaTime;
            if (fl.t == null || fl.age > 0.8f || cam == null) { if (fl.t != null) Destroy(fl.t.gameObject); floaters.RemoveAt(i); continue; }
            Vector3 sp = cam.WorldToScreenPoint(fl.world + Vector3.up * fl.age * 1.2f);
            if (sp.z <= 0f) { fl.t.enabled = false; continue; }
            Vector2 lp;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out lp);
            fl.t.rectTransform.anchoredPosition = lp;
            var col = fl.t.color; col.a = 1f - Mathf.Clamp01((fl.age - 0.45f) / 0.35f); fl.t.color = col;
            fl.t.transform.localScale = Vector3.one * (fl.age < 0.08f ? 1.4f - fl.age * 5f : 1f);
        }
        for (int i = bars.Count - 1; i >= 0; i--)
        {
            var b = bars[i];
            if (b.f == null || !b.f.Alive)
            {
                if (b.root != null) Destroy(b.root.gameObject);
                bars.RemoveAt(i);
                continue;
            }
            if (cam == null) continue;
            Vector3 sp = cam.WorldToScreenPoint(b.f.transform.position + Vector3.up * 2.4f);
            bool visible = sp.z > 0f;
            if (b.root.gameObject.activeSelf != visible) b.root.gameObject.SetActive(visible);
            if (!visible) continue;
            Vector2 lp;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out lp);
            b.root.anchoredPosition = lp;
            b.fill.anchorMax = new Vector2(Mathf.Clamp01(b.f.health / Mathf.Max(1f, b.f.maxHealth)), 1f);
        }
    }
}
