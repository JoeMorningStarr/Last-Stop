using System;
using UnityEngine;
using UnityEngine.UI;

public partial class HUD
{
    static readonly Color MenuInk = UITheme.PanelSolid;
    static readonly Color MenuSurface = UITheme.Surface;
    static readonly Color MenuAccent = UITheme.Amber;
    static readonly Color MenuQuiet = UITheme.TextDim;
    static readonly string[] ChapterLabels = { "THE MARKET", "THE WORKSHOP", "THE STATION" };
    static readonly string[] ResultLabels = { "TIME", "ENEMIES DEFEATED", "BEST COMBO", "DAMAGE TAKEN", "PARRIES", "SECRETS" };

    GameObject chaptersPanel, cheatsPanel;
    RectTransform resultsCard, rankBadge;
    CanvasGroup resultsOpacity;
    Text[] resultValues;
    Text cheatHealth, cheatDestination;
    Button cheatDefeat;
    int cheatChapter, resultScore;
    float resultsOpened;

    void BuildMenus(Action restart, Action start, Action exit, Action menu, Action pause)
    {
        var pauseShade = Stretch("Pause", transform, new Color(0.039f, 0.023f, 0.020f, 0.72f));
        pauseShade.GetComponent<Image>().raycastTarget = true;
        pausePanel = pauseShade.gameObject;
        var pauseCard = MenuCard(pauseShade, "PAUSED", new Vector2(570, 620));
        SettingsOutline(pauseCard);
        pauseCard.sizeDelta = new Vector2(570, 700);
        MenuAction("RESUME", pauseCard, 150, pause, true);
        MenuAction("HOW TO PLAY", pauseCard, 230, () => ShowHowTo(true));
        MenuAction("SETTINGS", pauseCard, 310, OpenSettings);
        MenuAction("RESTART STAGE", pauseCard, 390, restart);
        MenuAction("MAIN MENU", pauseCard, 470, menu);
        if (GameManager.I != null && GameManager.I.DeveloperToolsAvailable)
            MenuAction("CHEATS", pauseCard, 550, () => GameManager.I.OpenDeveloperPanel());
        pausePanel.SetActive(false);

        var main = Stretch("Main Menu", transform, new Color(0.041f, 0.036f, 0.035f, 0.80f));
        menuPanel = main.gameObject;
        if (ga != null && ga.spVignette != null) Stretch("Vignette", main, Color.white, ga.spVignette);
        var composition = Rect("Menu Composition", main, CC, Vector2.zero, new Vector2(1470, 870));
        var nader = Resources.Load<Texture2D>("NaderMenuArt");
        var cutout = Resources.Load<Shader>("MenuCutout");
        if (nader != null && cutout != null)
        {
            float height = 654f;
            float width = height * nader.width / nader.height;
            var image = Picture(nader, composition, BC, new Vector2(495f, 18f), new Vector2(width, height));
            menuCutoutMaterial = new Material(cutout);
            image.material = menuCutoutMaterial;
        }
        if (ga != null && ga.menuHero != null)
            Picture(ga.menuHero, composition, BC, new Vector2(245, 0), new Vector2(405, 860));

        Label("LAST STOP", composition, TL, new Vector2(23, -96), new Vector2(645, 140), 132, TextAnchor.MiddleLeft, Cream);   // «آخر محطة» in Arabic
        Label("A BOXER FROM THE OLD NEIGHBOURHOOD", composition, TL, new Vector2(28, -238), new Vector2(640, 34), 24, TextAnchor.MiddleLeft, MenuQuiet, false);
        string[] items = { "START GAME", "CHAPTER SELECT", "HOW TO PLAY", "SETTINGS", "CREDITS", "EXIT" };
        Action[] acts = { start, () => ShowChapters(true), () => ShowHowTo(true), OpenSettings, () => ShowCredits(true), exit };
        for (int i = 0; i < items.Length; i++)
            FlatChoice(items[i], composition, TL, new Vector2(24, -300 - i * 70), new Vector2(500, 66), acts[i], i == 0 ? 40 : 34);
        // footer: how to navigate, and the build
        Panel("Footer Rule", main, BL, new Vector2(0f, 64f), new Vector2(0f, 1f), UITheme.Line).anchorMax = new Vector2(1f, 0f);
        Label("Arrows / D-pad / stick to choose      Enter / Cross to select", main, BL, new Vector2(60f, 18f), new Vector2(1200f, 30f), 20, TextAnchor.MiddleLeft, MenuQuiet, false);
        Label("v" + Application.version, main, new Vector2(1f, 0f), new Vector2(-60f, 18f), new Vector2(300f, 30f), 20, TextAnchor.MiddleRight, MenuQuiet, false);
        menuPanel.SetActive(false);

        var select = Stretch("Chapter Select", transform, new Color(0.023f, 0.03f, 0.05f, 0.94f));
        select.GetComponent<Image>().raycastTarget = true;
        chaptersPanel = select.gameObject;
        var chapterCard = MenuCard(select, "CHAPTER SELECT", new Vector2(780, 530));
        SettingsOutline(chapterCard);
        for (int i = 0; i < ChapterLabels.Length; i++)
        {
            int chapter = i + 1;
            FlatChoice(ChapterLabels[i], chapterCard, TC, new Vector2(0, -140 - i * 62), new Vector2(480, 60),
                () => { if (GameManager.I != null) GameManager.I.StartChapter(chapter); }, 31);
        }
        MenuAction("BACK", chapterCard, 408, () => ShowChapters(false));
        chaptersPanel.SetActive(false);

        BuildCheats();
        BuildResults(restart, menu);
    }

    Material menuCutoutMaterial;

    RectTransform MenuCard(Transform parent, string title, Vector2 size)
    {
        var card = Panel(title, parent, CC, Vector2.zero, size, MenuInk);
        Panel("Heading Rule", card, TC, new Vector2(0, -110), new Vector2(size.x - 120, 1), MenuQuiet);
        Label(title, card, TC, new Vector2(0, -28), new Vector2(size.x - 74, 86), 63,
            TextAnchor.MiddleCenter, Cream, false);
        return card;
    }

    Button MenuAction(string caption, Transform card, float top, Action action, bool primary = false)
        => FlatChoice(caption, card, TC, new Vector2(0, -top), new Vector2(480, 72), action, primary ? 34 : 28);

    Button FlatChoice(string caption, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Action action, int fontSize)
    {
        var row = Rect("MenuChoice", parent, anchor, position, size);
        var image = row.gameObject.AddComponent<Image>();
        var button = row.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = Color.clear;
        colors.highlightedColor = new Color(UITheme.Amber.r, UITheme.Amber.g, UITheme.Amber.b, 0.16f);   // hover = selected: one look
        colors.fadeDuration = 0.08f;
        colors.selectedColor = new Color(UITheme.Amber.r, UITheme.Amber.g, UITheme.Amber.b, 0.16f);
        colors.pressedColor = new Color(UITheme.Amber.r, UITheme.Amber.g, UITheme.Amber.b, 0.28f);
        colors.disabledColor = Color.clear;
        button.colors = colors;
        Label(caption, row, new Vector2(0f, 0.5f), new Vector2(30, 0), new Vector2(size.x - 46, size.y),
            fontSize, TextAnchor.MiddleLeft, Cream, false);
        button.onClick.AddListener(() => { Sfx.Play(Sfx.Kind.Click); action(); });
        return button;
    }

    void ShowChapters(bool open)
    {
        chaptersPanel.SetActive(open);
        if (open) chaptersPanel.transform.SetAsLastSibling();
    }

    void BuildCheats()
    {
        var shade = Stretch("Cheats", transform, new Color(0.024f, 0.035f, 0.059f, 0.94f));
        shade.GetComponent<Image>().raycastTarget = true;
        cheatsPanel = shade.gameObject;
        var card = MenuCard(shade, "CHEATS", new Vector2(1110, 745));
        SettingsOutline(card);
        cheatDestination = Label("", card, TC, new Vector2(0, -118), new Vector2(940, 44), 28, TextAnchor.MiddleCenter, MenuAccent, false);

        for (int i = 0; i < ChapterLabels.Length; i++)
        {
            int chapter = i;
            MakeButton(ChapterLabels[i], card, TC, new Vector2((i - 1) * 334, -170), new Vector2(304, 64), MenuSurface,
                () => { cheatChapter = chapter; UpdateCheatLabels(); }, 23);
        }

        string[] encounters = { "FIRST FIGHT", "SECOND FIGHT", "THIRD FIGHT", "BOSS FIGHT" };
        for (int i = 0; i < encounters.Length; i++)
        {
            int destination = i;
            MakeButton(encounters[i], card, TC, new Vector2((i - 1.5f) * 250, -263), new Vector2(231, 76),
                i == 3 ? MenuAccent : MenuSurface,
                () => GameManager.I.DeveloperGo(cheatChapter, destination), 23);
        }

        var health = MakeButton("UNLIMITED HEALTH", card, TC, new Vector2(-252, -388), new Vector2(480, 76), MenuSurface,
            () => { GameManager.I.DeveloperToggleHealth(); UpdateCheatLabels(); }, 25);
        cheatHealth = health.GetComponentInChildren<Text>();
        MakeButton("HEAL / REVIVE PLAYERS", card, TC, new Vector2(252, -388), new Vector2(480, 76), MenuSurface,
            () => GameManager.I.DeveloperHeal(), 25);
        MakeButton("RESTOCK SUPPLIES AND SPECIAL", card, TC, new Vector2(-252, -482), new Vector2(480, 76), MenuSurface,
            () => GameManager.I.DeveloperRestock(), 23);
        cheatDefeat = MakeButton("DEFEAT ALL ENEMIES", card, TC, new Vector2(252, -482), new Vector2(480, 76), MenuSurface,
            () => { GameManager.I.DeveloperDefeatEnemies(); UpdateCheatLabels(); }, 25);
        MenuAction("BACK", card, 620, () => GameManager.I.CloseDeveloperPanel());
        cheatsPanel.SetActive(false);
        Rtl.Mirror(shade);   // Arabic: right-to-left
    }

    public void ShowCheats(bool on)
    {
        if (cheatsPanel == null) return;
        cheatsPanel.SetActive(on);
        if (!on) return;
        cheatChapter = Mathf.Clamp(GameManager.Chapter - 1, 0, ChapterLabels.Length - 1);
        UpdateCheatLabels();
        cheatsPanel.transform.SetAsLastSibling();
    }

    void UpdateCheatLabels()
    {
        cheatDestination.text = Loc.T(ChapterLabels[cheatChapter]);
        cheatHealth.text = Loc.T(GameManager.I.DeveloperGodMode ? "UNLIMITED HEALTH ON" : "UNLIMITED HEALTH OFF");
        cheatDefeat.interactable = GameManager.I.DeveloperCanDefeatEnemies;
    }

    void BuildResults(Action restart, Action menu)
    {
        var backdrop = Stretch("Results", transform, new Color(0.016f, 0.023f, 0.042f, 0.84f));
        backdrop.GetComponent<Image>().raycastTarget = true;
        endPanel = backdrop.gameObject;
        resultsCard = Panel("Results Card", backdrop, CC, Vector2.zero, new Vector2(1450, 720), MenuInk);
        resultsOpacity = resultsCard.gameObject.AddComponent<CanvasGroup>();
        Panel("Results Rule", resultsCard, TL, new Vector2(58, -351), new Vector2(1334, 1), MenuQuiet);

        endTitle = Label("", resultsCard, TL, new Vector2(60, -52), new Vector2(928, 104), 70, TextAnchor.MiddleLeft, Cream, false);
        endTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
        endTitle.resizeTextForBestFit = true;
        endTitle.resizeTextMinSize = 40;
        endTitle.resizeTextMaxSize = 70;
        Label("SCORE", resultsCard, TL, new Vector2(62, -167), new Vector2(390, 34), 23, TextAnchor.MiddleLeft, MenuQuiet, false);
        endScore = Label("", resultsCard, TL, new Vector2(60, -205), new Vector2(820, 111), 100, TextAnchor.MiddleLeft, Cream, false);

        rankBadge = Rect("Rank", resultsCard, TR, new Vector2(-56, -45), new Vector2(345, 288));
        Panel("Rank Divider", rankBadge, TL, new Vector2(-15, -24), new Vector2(1, 240), MenuQuiet);
        Label("RANK", rankBadge, TC, new Vector2(0, -16), new Vector2(300, 48), 26, TextAnchor.MiddleCenter, MenuQuiet, false);
        endRank = Label("", rankBadge, CC, new Vector2(0, -16), new Vector2(330, 205), 180, TextAnchor.MiddleCenter, MenuAccent, false);

        resultValues = new Text[ResultLabels.Length];
        for (int i = 0; i < resultValues.Length; i++)
        {
            var cell = Rect(ResultLabels[i], resultsCard, TL, new Vector2(60 + i * 224, -387), new Vector2(210, 122));
            var label = Label(ResultLabels[i], cell, TC, new Vector2(0, -10), new Vector2(194, 35), 18, TextAnchor.MiddleCenter, MenuQuiet, false);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 18;
            resultValues[i] = Label("", cell, BC, new Vector2(0, 18), new Vector2(195, 55), 37, TextAnchor.MiddleCenter, Cream, false);
        }

        continueButton = MakeButton("CONTINUE", resultsCard, BC, new Vector2(-400, 61), new Vector2(360, 88), MenuAccent,
            () => GameManager.I.ContinueFromCheckpoint(), 29);
        endRestart = MakeButton("RESTART", resultsCard, BC, new Vector2(-200, 61), new Vector2(360, 88), MenuSurface, restart, 29)
            .GetComponent<RectTransform>();
        endMenu = MakeButton("MAIN MENU", resultsCard, BC, new Vector2(200, 61), new Vector2(360, 88), MenuSurface, menu, 29)
            .GetComponent<RectTransform>();
        endPanel.SetActive(false);
    }

    void UpdateResultsMotion()
    {
        if (endPanel == null || !endPanel.activeSelf) return;
        float elapsed = Time.unscaledTime - resultsOpened;
        float slide = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.25f));
        resultsOpacity.alpha = slide;
        resultsCard.anchoredPosition = new Vector2(0, Mathf.Lerp(-30f, 0f, slide));
        float scoreProgress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.65f));
        endScore.text = Mathf.RoundToInt(resultScore * scoreProgress).ToString("N0");
        float pop = Mathf.Clamp01((elapsed - 0.13f) / 0.4f);
        rankBadge.localScale = Vector3.one * Mathf.Lerp(0.88f, 1f, pop);
    }
}

