using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Settings screen: full-screen page with tabs (General / Keyboard / Controller), scrolling lists,
// volume sliders, controller stick setup and rebinding. A small dialog appears while waiting for a key.
public partial class HUD
{
    GameObject settingsPanel, captureModal;
    readonly Dictionary<Act, Text> keyCells = new Dictionary<Act, Text>();
    readonly Dictionary<Act, Text> padCells = new Dictionary<Act, Text>();
    Text difficultyLabel, hitStopLabel, achSummary, languageLabel, cameraLabel, lookPct;
    Slider lookSlider;
    public static bool ReopenSettingsAfterLoad;  // language changed: open Settings again after the scene reloads
    readonly List<Text> achStatus = new List<Text>();
    Text layoutLabel, stickXLabel, stickYLabel, invertLabel, fullscreenLabel, stickLive, connectedLabel, captureText, musicPct, sfxPct;
    Slider musicSlider, sfxSlider;
    GameObject[] pages; Text[] tabTexts; Image[] tabLines; ScrollRect[] scrolls;
    Image[][] tabSymbols;
    int tab;
    bool capturing, capturePad; Act captureAct; float captureStart;

    static readonly Color SettingsRule = new Color(0.63f, 0.47f, 0.34f, 0.58f);
    static readonly Color Muted = new Color(1f, 1f, 1f, 0.55f);
    static readonly Color BindColor = new Color(0.17f, 0.17f, 0.22f);

    public bool SettingsOpen { get { return settingsPanel != null && settingsPanel.activeSelf; } }

    // ---------------- building blocks ----------------

    RectTransform StretchRect(string name, Transform parent, float left, float right, float top, float bottom)
    {
        var rt = Rect(name, parent, CC, Vector2.zero, Vector2.zero);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = CC;
        rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }

    // Vertical scrolling list. Returns the content object rows are added to.
    RectTransform ScrollList(Transform parent, out ScrollRect sr)
    {
        var sv = StretchRect("Scroll", parent, 0f, 0f, 0f, 0f);
        var hit = sv.gameObject.AddComponent<Image>(); hit.color = new Color(0f, 0f, 0f, 0f);
        var viewport = StretchRect("Viewport", sv, 0f, 26f, 0f, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Rect("Content", viewport, TC, Vector2.zero, Vector2.zero);
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;
        var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 1f; vlg.padding = new RectOffset(0, 0, 4, 16);
        vlg.childControlHeight = true; vlg.childControlWidth = true; vlg.childForceExpandHeight = false; vlg.childForceExpandWidth = true;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // scrollbar on the right
        var bar = Rect("Scrollbar", sv, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(10f, 0f));
        bar.anchorMin = new Vector2(1f, 0f); bar.anchorMax = new Vector2(1f, 1f); bar.pivot = new Vector2(1f, 0.5f);
        bar.sizeDelta = new Vector2(10f, -8f);
        var track = bar.gameObject.AddComponent<Image>(); track.color = new Color(1f, 1f, 1f, 0.08f);
        if (ga != null && ga.spBarBg != null) { track.sprite = ga.spBarBg; track.type = Image.Type.Sliced; }
        var area = StretchRect("Area", bar, 0f, 0f, 0f, 0f);
        var handle = Rect("Handle", area, CC, Vector2.zero, Vector2.zero);
        var hImg = handle.gameObject.AddComponent<Image>(); hImg.color = Orange;
        if (ga != null && ga.spBarFill != null) { hImg.sprite = ga.spBarFill; hImg.type = Image.Type.Sliced; }
        var sb = bar.gameObject.AddComponent<Scrollbar>();
        sb.handleRect = handle; sb.targetGraphic = hImg; sb.direction = Scrollbar.Direction.BottomToTop;

        sr = sv.gameObject.AddComponent<ScrollRect>();
        sr.content = content; sr.viewport = viewport; sr.horizontal = false; sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 45f; sr.inertia = true;
        sr.verticalScrollbar = sb; sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return content;
    }

    RectTransform Row(Transform content, string label, ref int index, float height = 64f, string sub = null)
    {
        var rt = Rect("Row", content, TL, Vector2.zero, new Vector2(0f, height));
        index++;
        var rule = Panel("Row Rule", rt, BL, Vector2.zero, new Vector2(0f, 1f), new Color(0.65f, 0.52f, 0.42f, 0.12f));
        rule.anchorMax = new Vector2(1f, 0f);
        var le = rt.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = height; le.minHeight = height;
        if (sub == null)
            Label(label, rt, new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(600f, 40f), 25, TextAnchor.MiddleLeft, Cream, false);
        else
        {
            Label(label, rt, new Vector2(0f, 0.5f), new Vector2(28f, 11f), new Vector2(600f, 32f), 25, TextAnchor.MiddleLeft, Cream, false);
            Label(sub, rt, new Vector2(0f, 0.5f), new Vector2(28f, -16f), new Vector2(700f, 24f), 17, TextAnchor.MiddleLeft, Muted, false);
        }
        return rt;
    }

    void Section(Transform content, string title, ref int index)
    {
        var rt = Rect("Section", content, TL, Vector2.zero, new Vector2(0f, 58f));
        var le = rt.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 58f; le.minHeight = 58f;
        Label(title, rt, new Vector2(0f, 0f), new Vector2(8f, 8f), new Vector2(600f, 36f), 22, TextAnchor.LowerLeft, Orange, false);
        var line = Panel("Line", rt, new Vector2(0f, 0f), Vector2.zero, new Vector2(0f, 2f), new Color(0.95f, 0.58f, 0.2f, 0.45f));
        line.anchorMax = new Vector2(1f, 0f); line.sizeDelta = new Vector2(0f, 2f);
        index = 0;
    }

    Text RowButton(RectTransform row, System.Action onClick, float width = 340f)
    {
        var region = Rect("Setting Value", row, new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(width, 46f));
        var b = FlatChoice("", region, CC, Vector2.zero, new Vector2(width, 46f), onClick, 22);
        var t = b.GetComponentInChildren<Text>();
        t.alignment = TextAnchor.MiddleCenter;
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = CC;
        t.rectTransform.pivot = CC;
        t.rectTransform.anchoredPosition = Vector2.zero;
        Label("›", region, TR, new Vector2(-5f, 0f), new Vector2(32f, 46f), 31, TextAnchor.MiddleCenter, MenuAccent, false);
        return t;
    }

    Slider RowSlider(RectTransform row, float value, System.Action<float> onChange, out Text pct)
    {
        var rt = Rect("Slider", row, new Vector2(1f, 0.5f), new Vector2(-110f, 0f), new Vector2(420f, 30f));
        var track = Rect("Track", rt, CC, Vector2.zero, Vector2.zero);
        track.anchorMin = new Vector2(0f, 0.5f); track.anchorMax = new Vector2(1f, 0.5f); track.sizeDelta = new Vector2(0f, 10f);
        var ti = track.gameObject.AddComponent<Image>(); ti.color = new Color(0f, 0f, 0f, 0.6f); ti.raycastTarget = true;
        if (ga != null && ga.spBarBg != null) { ti.sprite = ga.spBarBg; ti.type = Image.Type.Sliced; }
        var fillArea = Rect("FillArea", rt, CC, Vector2.zero, Vector2.zero);
        fillArea.anchorMin = new Vector2(0f, 0.5f); fillArea.anchorMax = new Vector2(1f, 0.5f); fillArea.sizeDelta = new Vector2(-14f, 10f);
        var fill = Panel("Fill", fillArea, CC, Vector2.zero, Vector2.zero, Orange, ga != null ? ga.spBarFill : null);
        fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0f, 1f); fill.offsetMin = Vector2.zero; fill.offsetMax = Vector2.zero;
        var handleArea = StretchRect("HandleArea", rt, 14f, 14f, 0f, 0f);
        var handle = Rect("Handle", handleArea, CC, Vector2.zero, new Vector2(28f, 0f));
        var hi = handle.gameObject.AddComponent<Image>(); hi.color = Cream; hi.raycastTarget = true;
        if (ga != null && ga.spBadge != null) { hi.sprite = ga.spBadge; hi.type = Image.Type.Simple; hi.preserveAspect = true; }
        var s = rt.gameObject.AddComponent<Slider>();
        s.fillRect = fill; s.handleRect = handle; s.targetGraphic = hi;
        s.direction = Slider.Direction.LeftToRight; s.minValue = 0f; s.maxValue = 1f; s.value = value;
        var cb = s.colors; cb.highlightedColor = Color.white; cb.pressedColor = new Color(1f, 0.85f, 0.6f); s.colors = cb;
        Text p = Label(Mathf.RoundToInt(value * 100f) + "%", row, new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(80f, 40f), 23, TextAnchor.MiddleRight, Cream, false);
        s.onValueChanged.AddListener(v => { onChange(v); p.text = Mathf.RoundToInt(v * 100f) + "%"; });
        pct = p;
        return s;
    }

    // ---------------- the screen ----------------

    void BuildSettings(Sprite spPanel, Sprite spBar)
    {
        var root = Stretch("Settings", transform, new Color(0.024f, 0.016f, 0.015f, 0.99f));
        root.GetComponent<Image>().raycastTarget = true;
        settingsPanel = root.gameObject;
        var lowerBand = Panel("Lower Wash", root, BC, Vector2.zero, new Vector2(0f, 60f), new Color(0.22f, 0.075f, 0.052f, 0.34f));
        lowerBand.anchorMin = BL;
        lowerBand.anchorMax = new Vector2(1f, 0f);

        var frame = Rect("Settings Frame", root, CC, Vector2.zero, new Vector2(1240f, 938f));
        Label("SETTINGS", frame, TL, new Vector2(8f, 0f), new Vector2(620f, 65f), 47, TextAnchor.MiddleLeft, Cream, false);
        var rail = Panel("Tab Rail", frame, TC, new Vector2(0f, -66f), new Vector2(1240f, 100f),
            new Color(0.087f, 0.058f, 0.045f));
        SettingsOutline(rail);

        string[] names = { "GENERAL", "KEYBOARD", "CONTROLLER", "ACHIEVEMENTS" };
        int tabCount = names.Length;
        tabTexts = new Text[tabCount];
        tabLines = new Image[tabCount];
        tabSymbols = new Image[tabCount][];
        const float tabWidth = 286f;
        for (int i = 0; i < tabCount; i++)
        {
            int idx = i;
            var button = FlatChoice("", rail, CC, new Vector2((i - 1.5f) * tabWidth, 0f),
                new Vector2(tabWidth - 6f, 95f), () => ShowTab(idx), 22);
            var rt = button.transform as RectTransform;
            tabTexts[i] = Label(names[i], rt, BC, new Vector2(0f, 13f), new Vector2(252f, 24f), 19,
                TextAnchor.MiddleCenter, Muted, false);
            var icon = Rect("Category Symbol", rt, TC, new Vector2(0f, -15f), new Vector2(44f, 34f));
            DrawSettingsSymbol(icon, i);
            tabSymbols[i] = icon.GetComponentsInChildren<Image>();
            tabLines[i] = Panel("Active Tab", rt, BC, Vector2.zero, new Vector2(72f, 3f), MenuAccent).GetComponent<Image>();
        }

        var body = Panel("Options Frame", frame, TC, new Vector2(0f, -184f), new Vector2(1240f, 660f),
            new Color(0.039f, 0.028f, 0.024f));
        SettingsOutline(body);
        var content = StretchRect("Options List", body, 25f, 22f, 15f, 16f);

        var footer = Rect("Footer", frame, BC, Vector2.zero, new Vector2(1240f, 77f));
        connectedLabel = Label("", footer, new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(480f, 35f),
            18, TextAnchor.MiddleLeft, Muted, false);
        FlatChoice("RESET ALL", footer, new Vector2(1f, 0.5f), new Vector2(-404f, 0f), new Vector2(235f, 54f), () =>
        {
            Controls.ResetKeys(); Controls.ResetPad();
            Controls.MusicVolume = 0.8f; Controls.SfxVolume = 0.9f; Controls.StickX = 0; Controls.StickY = 0; Controls.InvertY = false;
            Controls.Save(); RefreshSettings();
        }, 21);
        if (GameManager.I != null && GameManager.I.DeveloperToolsAvailable)
            FlatChoice("CHEATS", footer, new Vector2(1f, 0.5f), new Vector2(-201f, 0f), new Vector2(196f, 54f),
                () => GameManager.I.OpenDeveloperPanel(), 21);
        FlatChoice("BACK", footer, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(192f, 54f), CloseSettings, 24);

        pages = new GameObject[tabCount]; scrolls = new ScrollRect[tabCount];
        BuildGeneralPage(content);
        BuildKeyboardPage(content);
        BuildControllerPage(content);
        BuildAchievementsPage(content);

        // "press a key" dialog
        var modal = Stretch("CaptureModal", root, new Color(0f, 0f, 0f, 0.6f));
        modal.GetComponent<Image>().raycastTarget = true;
        captureModal = modal.gameObject;
        var mc = Panel("Card", modal, CC, Vector2.zero, new Vector2(820f, 260f), Dark, spPanel);
        captureText = Label("", mc, CC, new Vector2(0f, 22f), new Vector2(780f, 120f), 34, TextAnchor.MiddleCenter, Cream, false);
        Label("Esc to cancel", mc, CC, new Vector2(0f, -70f), new Vector2(780f, 40f), 20, TextAnchor.MiddleCenter, Muted, false);
        captureModal.SetActive(false);

        settingsPanel.SetActive(false);
    }

    void SettingsOutline(RectTransform box)
    {
        var top = Panel("Upper Rule", box, TL, Vector2.zero, new Vector2(0f, 1f), SettingsRule);
        top.anchorMax = TR;
        var foot = Panel("Lower Rule", box, BL, Vector2.zero, new Vector2(0f, 1f), SettingsRule);
        foot.anchorMax = new Vector2(1f, 0f);
        var left = Panel("Left Rail", box, BL, Vector2.zero, new Vector2(1f, 0f), SettingsRule);
        left.anchorMax = TL;
        var right = Panel("Right Rail", box, new Vector2(1f, 0f), Vector2.zero, new Vector2(1f, 0f), SettingsRule);
        right.anchorMax = TR;
    }

    void DrawSettingsSymbol(RectTransform icon, int category)
    {
        void Stroke(float x, float y, float width, float height)
        {
            Panel("Stroke", icon, CC, new Vector2(x, y), new Vector2(width, height), MenuQuiet);
        }

        if (category == 0)
        {
            for (int i = 0; i < 3; i++)
            {
                float y = 10f - i * 10f;
                Stroke(0f, y, 36f, 2f);
                Stroke(i == 1 ? -8f : 8f, y, 5f, 8f);
            }
        }
        else if (category == 1)
        {
            Stroke(0f, 11f, 40f, 2f);
            Stroke(0f, -11f, 40f, 2f);
            Stroke(-19f, 0f, 2f, 22f);
            Stroke(19f, 0f, 2f, 22f);
            for (int i = 0; i < 4; i++) Stroke(-12f + i * 8f, 4f, 4f, 3f);
            Stroke(0f, -4f, 22f, 3f);
        }
        else if (category == 2)
        {
            Stroke(0f, 10f, 35f, 2f);
            Stroke(0f, -9f, 26f, 2f);
            Stroke(-17f, 0f, 3f, 21f);
            Stroke(17f, 0f, 3f, 21f);
            Stroke(-8f, 1f, 10f, 2f);
            Stroke(-8f, 1f, 2f, 10f);
            Stroke(8f, 4f, 4f, 4f);
            Stroke(12f, -2f, 3f, 3f);
        }
        else
        {
            Stroke(0f, -12f, 38f, 2f);
            Stroke(-12f, -6f, 6f, 11f);
            Stroke(0f, -1f, 6f, 21f);
            Stroke(12f, 4f, 6f, 31f);
        }
    }

    GameObject Page(Transform content, int i)
    {
        var p = StretchRect("Page" + i, content, 0f, 0f, 0f, 0f).gameObject;
        pages[i] = p;
        return p;
    }

    void BuildGeneralPage(Transform content)
    {
        var page = Page(content, 0);
        ScrollRect sr; var list = ScrollList(page.transform, out sr); scrolls[0] = sr;
        int n = 0;
        Section(list, "LANGUAGE", ref n);
        languageLabel = RowButton(Row(list, "Language", ref n, 76f, "The game restarts at the main menu in the new language."), () =>
        {
            Controls.Language = 1 - Controls.Language; Controls.Save();
            ReopenSettingsAfterLoad = true;
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        });
        Section(list, "AUDIO", ref n);
        musicSlider = RowSlider(Row(list, "Music volume", ref n), Controls.MusicVolume, v => Controls.MusicVolume = v, out musicPct);
        sfxSlider = RowSlider(Row(list, "Effects volume", ref n), Controls.SfxVolume, v => { Controls.SfxVolume = v; }, out sfxPct);
        Section(list, "GAMEPLAY", ref n);
        difficultyLabel = RowButton(Row(list, "Difficulty", ref n, 76f, "Easy: enemies hit softer and have less health. Hard: the opposite, and a better rank."),
            () => { Controls.Difficulty = (Controls.Difficulty + 1) % 3; Controls.Save(); RefreshSettings(); });
        hitStopLabel = RowButton(Row(list, "Hit freeze", ref n, 76f, "A tiny pause when a punch lands, so hits feel heavy. Turn off if it feels like lag."),
            () => { Controls.HitStop = !Controls.HitStop; Controls.Save(); RefreshSettings(); });
        Section(list, "DISPLAY", ref n);
        fullscreenLabel = RowButton(Row(list, "Fullscreen", ref n), () => { Screen.fullScreen = !Screen.fullScreen; fullscreenPending = !Screen.fullScreen; RefreshSettings(); });
        cameraLabel = RowButton(Row(list, "Camera", ref n, 76f, "Shoulder view: use the mouse or right stick to look around. Switch views with the Camera button."),
            () => { Controls.ShoulderView = !Controls.ShoulderView; Controls.Save(); RefreshSettings(); });
        lookSlider = RowSlider(Row(list, "Look sensitivity", ref n), Mathf.InverseLerp(0.3f, 3f, Controls.LookSensitivity),
            v => { Controls.LookSensitivity = Mathf.Lerp(0.3f, 3f, v); Controls.Save(); }, out lookPct);
        Section(list, "HOW TO PLAY", ref n);
        Row(list, "Special (blue bar)", ref n, 76f, "Fill the bar by landing hits, taking hits and parrying. Then press Special for a punch that hits everyone around you.");
        Row(list, "Medkit and power-up", ref n, 76f, "Collect them from crates and secret areas. Use them any time with their buttons.");
        Row(list, "Parry", ref n, 76f, "Press Block just before an enemy's punch lands to stun them and gain energy.");
        Row(list, "Checkpoints", ref n, 76f, "Walk up to a blue lantern post and press Place checkpoint. If you are knocked out, CONTINUE starts you there.");
    }
    bool fullscreenPending;

    void BuildKeyboardPage(Transform content)
    {
        var page = Page(content, 1);
        ScrollRect sr; var list = ScrollList(page.transform, out sr); scrolls[1] = sr;
        int n = 0;
        var groups = new[]
        {
            new { title = "MOVEMENT", acts = new[] { Act.Up, Act.Down, Act.Left, Act.Right, Act.Run, Act.Jump, Act.Crouch, Act.Dodge } },
            new { title = "COMBAT", acts = new[] { Act.Punch, Act.Heavy, Act.Combo, Act.Block, Act.Special } },
            new { title = "ITEMS AND MENU", acts = new[] { Act.Medkit, Act.Power, Act.Interact, Act.Camera, Act.Pause } },
        };
        foreach (var g in groups)
        {
            Section(list, g.title, ref n);
            foreach (var act in g.acts)
            {
                Act a = act;
                keyCells[a] = RowButton(Row(list, Controls.Name(a), ref n), () => StartCapture(a, false));
            }
        }
    }

    void BuildControllerPage(Transform content)
    {
        var page = Page(content, 2);
        ScrollRect sr; var list = ScrollList(page.transform, out sr); scrolls[2] = sr;
        int n = 0;
        Section(list, "CONTROLLER", ref n);
        layoutLabel = RowButton(Row(list, "Button layout", ref n, 64f), () => { Pad.Cycle(); Controls.ResetPad(); Controls.Save(); RefreshSettings(); });
        stickXLabel = RowButton(Row(list, "Stick left / right axis", ref n), () => { Controls.StickX = (Controls.StickX + 1) % 11; Controls.Save(); RefreshSettings(); });
        stickYLabel = RowButton(Row(list, "Stick up / down axis", ref n, 76f, "If up/down does not move the boxer, push the stick up and pick the axis that moves below."),
                                () => { Controls.StickY = (Controls.StickY + 1) % 11; Controls.Save(); RefreshSettings(); });
        invertLabel = RowButton(Row(list, "Invert up / down", ref n), () => { Controls.InvertY = !Controls.InvertY; Controls.Save(); RefreshSettings(); });
        var live = Row(list, "Live stick test", ref n, 110f);
        stickLive = Label("", live, new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(640f, 96f), 19, TextAnchor.MiddleRight, Muted, false);

        var groups = new[]
        {
            new { title = "MOVEMENT BUTTONS", acts = new[] { Act.Run, Act.Jump, Act.Crouch, Act.Dodge } },
            new { title = "COMBAT BUTTONS", acts = new[] { Act.Punch, Act.Heavy, Act.Combo, Act.Block, Act.Special } },
            new { title = "ITEMS AND MENU", acts = new[] { Act.Medkit, Act.Power, Act.Interact, Act.Camera, Act.Pause } },
        };
        foreach (var g in groups)
        {
            Section(list, g.title, ref n);
            foreach (var act in g.acts)
            {
                Act a = act;
                padCells[a] = RowButton(Row(list, Controls.Name(a), ref n), () => StartCapture(a, true));
            }
        }
    }

    void BuildAchievementsPage(Transform content)
    {
        var page = Page(content, 3);
        ScrollRect sr; var list = ScrollList(page.transform, out sr); scrolls[3] = sr;
        int n = 0;
        Section(list, "ACHIEVEMENTS", ref n);
        var sum = Row(list, "Unlocked", ref n);
        achSummary = Label("", sum, new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(300f, 40f), 25, TextAnchor.MiddleRight, Orange, false);
        foreach (var e in Achievements.All)
        {
            var row = Row(list, e.title, ref n, 76f, e.desc);
            achStatus.Add(Label("", row, new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(240f, 40f), 22, TextAnchor.MiddleRight, Muted, false));
        }
    }

    void ShowTab(int i)
    {
        tab = i;
        for (int k = 0; k < pages.Length; k++)
        {
            bool on = k == i;
            pages[k].SetActive(on);
            tabTexts[k].color = on ? Cream : Muted;
            tabLines[k].enabled = on;
            foreach (var stroke in tabSymbols[k]) stroke.color = on ? MenuAccent : MenuQuiet;
        }
        if (scrolls[i] != null) scrolls[i].verticalNormalizedPosition = 1f;
    }

    public void OpenSettings()
    {
        if (settingsPanel == null) return;
        settingsPanel.SetActive(true);
        settingsPanel.transform.SetAsLastSibling();
        capturing = false;
        ShowTab(tab);
        RefreshSettings();
        if (scrolls[tab] != null) scrolls[tab].verticalNormalizedPosition = 1f;
    }

    public void CloseSettings()
    {
        if (settingsPanel == null || !settingsPanel.activeSelf) return;
        capturing = false;
        Controls.Save();
        settingsPanel.SetActive(false);
    }

    void StartCapture(Act a, bool pad)
    {
        capturing = true; capturePad = pad; captureAct = a; captureStart = Time.unscaledTime;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); // so Space/Enter do not re-click the button
        RefreshSettings();
    }

    void RefreshSettings()
    {
        if (layoutLabel == null) return;
        string cname = Pad.ControllerName;
        layoutLabel.text = Loc.T(Pad.Current.name);
        stickXLabel.text = Controls.StickX == 0 ? Loc.T("Default") : Loc.F("Axis {0}", Controls.StickX);
        stickYLabel.text = Controls.StickY == 0 ? Loc.T("Default") : Loc.F("Axis {0}", Controls.StickY);
        invertLabel.text = Loc.T(Controls.InvertY ? "On" : "Off");
        fullscreenLabel.text = Loc.T((Screen.fullScreen || fullscreenPending) ? "On" : "Off");
        difficultyLabel.text = Loc.T(Tuning.DifficultyNames[Mathf.Clamp(Controls.Difficulty, 0, 2)]);
        hitStopLabel.text = Loc.T(Controls.HitStop ? "On" : "Off");
        if (cameraLabel != null) cameraLabel.text = Loc.T(Controls.ShoulderView ? "Shoulder view" : "Arcade view");
        if (lookSlider != null) { lookSlider.SetValueWithoutNotify(Mathf.InverseLerp(0.3f, 3f, Controls.LookSensitivity)); lookPct.text = Mathf.RoundToInt(Controls.LookSensitivity * 100f) + "%"; }
        if (languageLabel != null) languageLabel.text = Controls.Language == 1 ? ArabicText.Shape("العربية") : "English";
        if (achSummary != null) achSummary.text = Achievements.Count + " / " + Achievements.All.Length;
        for (int i = 0; i < achStatus.Count && i < Achievements.All.Length; i++)
        {
            bool has = Achievements.Has(Achievements.All[i].id);
            achStatus[i].text = Loc.T(has ? "UNLOCKED" : "locked");
            achStatus[i].color = has ? new Color(0.45f, 0.95f, 0.5f) : Muted;
        }
        musicSlider.SetValueWithoutNotify(Controls.MusicVolume); musicPct.text = Mathf.RoundToInt(Controls.MusicVolume * 100f) + "%";
        sfxSlider.SetValueWithoutNotify(Controls.SfxVolume); sfxPct.text = Mathf.RoundToInt(Controls.SfxVolume * 100f) + "%";
        foreach (var kv in keyCells) kv.Value.text = Controls.KeyLabel(Controls.Key(kv.Key));
        foreach (var kv in padCells) kv.Value.text = Controls.PadLabel(Controls.PadBinding(kv.Key));
        connectedLabel.text = cname.Length > 0 ? Loc.F("Controller connected:  {0}", cname) : Loc.T("No controller connected");
        captureModal.SetActive(capturing);
        if (capturing)
            captureText.text = Loc.F(capturePad ? "Press a controller button for\n{0}" : "Press a key or mouse button for\n{0}",
                Loc.Arabic ? Controls.Name(captureAct) : Controls.Name(captureAct).ToUpperInvariant());
    }

    void Update()
    {
        bool wasInCheats = cheatsPanel != null && cheatsPanel.activeSelf;
        UpdateResultsMotion();
        NavUpdate();
        if (wasInCheats) return;
        if (!SettingsOpen) return;
        if (capturing)
        {
            if (Time.unscaledTime - captureStart < 0.15f) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { capturing = false; Sfx.Play(Sfx.Kind.Back); RefreshSettings(); return; }
            if (capturePad)
            {
                int b = Controls.CapturePad();
                if (b != Controls.None)
                {
                    int old = Controls.PadBinding(captureAct);
                    foreach (var other in Controls.Rebindable)
                        if (other != captureAct && Controls.PadBinding(other) == b) Controls.SetPad(other, old); // swap
                    Controls.SetPad(captureAct, b);
                    capturing = false; Sfx.Play(Sfx.Kind.Click); RefreshSettings();
                }
            }
            else
            {
                KeyCode k = Controls.CaptureKey();
                if (k != KeyCode.None)
                {
                    KeyCode old = Controls.Key(captureAct);
                    foreach (Act other in System.Enum.GetValues(typeof(Act)))
                        if (other != captureAct && Controls.Key(other) == k) Controls.SetKey(other, old); // swap
                    Controls.SetKey(captureAct, k);
                    capturing = false; Sfx.Play(Sfx.Kind.Click); RefreshSettings();
                }
            }
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape)) { Sfx.Play(Sfx.Kind.Back); CloseSettings(); return; }
        // Tab key switches tabs
        if (Input.GetKeyDown(KeyCode.Tab)) { ShowTab((tab + 1) % pages.Length); Sfx.Play(Sfx.Kind.Click); }

        if (stickLive != null && pages[2].activeSelf)
        {
            Vector2 st = Controls.Stick();
            var sb = new System.Text.StringBuilder();
            sb.Append("Boxer moves:  X ").Append(st.x.ToString("0.00")).Append("   Y ").Append(st.y.ToString("0.00")).Append('\n');
            for (int i = 1; i <= 10; i++)
            {
                float v = Pad.Axis(i);
                sb.Append(Mathf.Abs(v) > 0.3f ? "<color=#F5A040>" : "").Append("Axis ").Append(i).Append(": ").Append(v.ToString("0.0"))
                  .Append(Mathf.Abs(v) > 0.3f ? "</color>" : "").Append(i == 5 ? "\n" : "    ");
            }
            stickLive.text = sb.ToString();
            stickLive.supportRichText = true;
        }
    }
}
