using System;
using UnityEngine;
using UnityEngine.UI;

// Professional UI layer (feature/pro-ui): chapter title cards, area indicator, low-health warning,
// combo ratings, boss enrage marker, message banner, How to Play and Credits screens.
// Modern and simple: flat dark panels, thin amber lines, colors from UITheme.
public partial class HUD
{
    // ---------------- chapter title card ----------------
    RectTransform cardRoot, cardLine; Text cardNum, cardTitle, cardPlace; CanvasGroup cardGroup; float cardTime = -1f;

    static readonly string[] ChapterNums = { "CHAPTER 0", "CHAPTER 1", "CHAPTER 2", "CHAPTER 3" };
    static readonly string[] ChapterTitles = { "TRAINING", "THE OLD MARKET", "THE WORKSHOP", "THE STATION" };
    static readonly string[] ChapterPlaces = { "Coach Salim's gym  ·  Evening", "Shaheen's territory  ·  Night", "Dirgham's chop shop  ·  Late night", "Nader's last stop  ·  Midnight" };

    void BuildChapterCard()
    {
        if (cardRoot != null) return;
        // lower-left third: clear of the HUD at the top and of the player in the middle
        cardRoot = Rect("ChapterCard", transform, new Vector2(0f, 0f), new Vector2(120f, CardY), new Vector2(1100f, 330f));
        cardGroup = cardRoot.gameObject.AddComponent<CanvasGroup>();
        cardGroup.blocksRaycasts = false;
        var shade = Panel("Shade", cardRoot, new Vector2(0f, 0.5f), new Vector2(-120f, 0f), new Vector2(1400f, 330f), new Color(0f, 0f, 0f, 0.32f));
        shade.SetAsFirstSibling();
        cardNum = Label("", cardRoot, TL, new Vector2(0f, -20f), new Vector2(900f, 36f), 26, TextAnchor.MiddleLeft, UITheme.Amber, false);
        cardTitle = Label("", cardRoot, TL, new Vector2(-4f, -58f), new Vector2(1100f, 150f), 132, TextAnchor.MiddleLeft, UITheme.Text);
        cardLine = Panel("Line", cardRoot, TL, new Vector2(0f, -224f), new Vector2(0f, 5f), UITheme.Headband);
        cardPlace = Label("", cardRoot, TL, new Vector2(0f, -248f), new Vector2(900f, 40f), 28, TextAnchor.MiddleLeft, UITheme.TextDim, false);
        cardRoot.gameObject.SetActive(false);
        Rtl.Mirror(cardRoot);   // Arabic: right-to-left
    }

    public void ShowChapterCard(int chapter)
    {
        BuildChapterCard();
        int c = Mathf.Clamp(chapter, 0, 3);
        cardNum.text = Loc.T(ChapterNums[c]);
        cardTitle.text = Loc.T(ChapterTitles[c]);
        cardPlace.text = Loc.T(ChapterPlaces[c]);
        cardRoot.gameObject.SetActive(true);
        cardRoot.SetAsLastSibling();
        cardTime = 0f;
    }

    const float CardY = 120f;
    CanvasGroup coachGroup;

    // The coach's panel waits until the chapter card has gone, then fades in, so the two never overlap.
    void CoachBehindCard(float cardAlpha)
    {
        if (coachRoot == null) return;
        if (coachGroup == null) coachGroup = coachRoot.GetComponent<CanvasGroup>();
        if (coachGroup == null) coachGroup = coachRoot.gameObject.AddComponent<CanvasGroup>();
        coachGroup.alpha = cardTime < 0f ? 1f : Mathf.Clamp01(1f - cardAlpha * 1.5f);
    }

    void UpdateChapterCard()
    {
        if (cardRoot == null || cardTime < 0f) return;
        cardTime += Time.unscaledDeltaTime;
        const float hold = 3.2f;
        float inK = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(cardTime / 0.45f));
        float outK = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((cardTime - hold) / 0.5f));
        cardGroup.alpha = inK * (1f - outK);
        cardRoot.anchoredPosition = new Vector2(Rtl.Dir * (Mathf.Lerp(80f, 120f, inK) - 40f * outK), CardY);
        CoachBehindCard(cardGroup.alpha);
        cardLine.sizeDelta = new Vector2(Mathf.Lerp(0f, 520f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((cardTime - 0.25f) / 0.9f))), 5f);
        if (cardTime > hold + 0.55f) { cardTime = -1f; cardRoot.gameObject.SetActive(false); CoachBehindCard(0f); }
    }

    // ---------------- area / objective indicator (top centre) ----------------
    RectTransform areaRoot; Text areaText; CanvasGroup areaGroup; float areaShown = -10f;

    public void SetArea(string title)
    {
        if (gameplayRoot == null || string.IsNullOrEmpty(title)) return;
        if (areaRoot == null)
        {
            areaRoot = Panel("Area", gameplayRoot.transform, TC, new Vector2(0f, -26f), new Vector2(520f, 50f), UITheme.Panel, ga != null ? ga.spPanel : null);
            Panel("Mark", areaRoot, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(10f, 10f), UITheme.Amber).localRotation = Quaternion.Euler(0f, 0f, 45f);
            areaText = Label("", areaRoot, CC, new Vector2(12f, 0f), new Vector2(470f, 50f), 24, TextAnchor.MiddleCenter, UITheme.Text, false);
            areaGroup = areaRoot.gameObject.AddComponent<CanvasGroup>();
            Rtl.Mirror(areaRoot);
        }
        areaText.text = Loc.T(title);
        areaRoot.sizeDelta = new Vector2(Mathf.Max(300f, areaText.preferredWidth + 90f), 50f);
        areaShown = Time.unscaledTime;
    }

    void UpdateArea()
    {
        if (areaGroup == null) return;
        float age = Time.unscaledTime - areaShown;
        areaGroup.alpha = age < 5f ? 1f : Mathf.Lerp(1f, 0.45f, Mathf.Clamp01((age - 5f) / 1f));   // stays readable, fades back
    }

    // ---------------- low-health warning ----------------
    Image lowVignette;

    void UpdateLowHealth()
    {
        if (gameplayRoot == null || player == null) return;
        if (lowVignette == null)
        {
            var rt = Stretch("LowHealth", gameplayRoot.transform, new Color(0f, 0f, 0f, 0f), ga != null ? ga.spVignette : null);
            rt.SetAsFirstSibling();
            lowVignette = rt.GetComponent<Image>();
        }
        float frac = player.health / Mathf.Max(1f, player.maxHealth);
        bool low = player.Alive && frac <= 0.3f;
        float pulse = low ? 0.35f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f) : 0f;
        var c = UITheme.Coral; c.a = Mathf.MoveTowards(lowVignette.color.a, pulse, Time.unscaledDeltaTime * 2f);
        lowVignette.color = c;
    }

    // ---------------- combo ratings ----------------
    static string ComboWord(int c)
    {
        if (c >= 30) return "LEGENDARY!";
        if (c >= 20) return "BRUTAL!";
        if (c >= 10) return "GREAT!";
        if (c >= 5) return "NICE!";
        return "COMBO";
    }

    // ---------------- boss enrage marker ----------------
    RectTransform bossNotch;
    void EnsureBossNotch()
    {
        if (bossNotch != null || bossFill == null) return;
        var back = bossFill.parent as RectTransform;
        bossNotch = Panel("Enrage", back, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 30f), UITheme.Text);
        bossNotch.anchorMin = bossNotch.anchorMax = new Vector2(0.5f, 0.5f);   // the boss enrages at half health
    }

    // ---------------- message banner (AREA CLEAR, PARRY!, boss calls ...) ----------------
    RectTransform messageBand;
    void UpdateMessageBand()
    {
        if (messageText == null) return;
        if (messageBand == null)
        {
            messageBand = Panel("MessageBand", messageText.transform.parent, CC, new Vector2(0f, 230f), new Vector2(900f, 112f), new Color(0f, 0f, 0f, 0.5f));
            messageBand.SetSiblingIndex(messageText.transform.GetSiblingIndex());   // drawn behind the text
            var top = Panel("Top", messageBand, TC, Vector2.zero, Vector2.zero, UITheme.Amber);
            top.anchorMin = new Vector2(0f, 1f); top.anchorMax = new Vector2(1f, 1f); top.pivot = new Vector2(0.5f, 1f); top.sizeDelta = new Vector2(0f, 2f);
            var bottom = Panel("Bottom", messageBand, BC, Vector2.zero, Vector2.zero, UITheme.Amber);
            bottom.anchorMin = new Vector2(0f, 0f); bottom.anchorMax = new Vector2(1f, 0f); bottom.pivot = new Vector2(0.5f, 0f); bottom.sizeDelta = new Vector2(0f, 2f);
        }
        bool on = messageText.text.Length > 1;   // the single "!" boss warning stays bare
        if (messageBand.gameObject.activeSelf != on) messageBand.gameObject.SetActive(on);
        if (on) messageBand.sizeDelta = new Vector2(Mathf.Min(1800f, messageText.preferredWidth + 160f), 112f);
    }

    // ---------------- How to Play ----------------
    GameObject howToPanel;
    static readonly Act[] HowToActs = { Act.Punch, Act.Heavy, Act.Combo, Act.Block, Act.Dodge, Act.Jump, Act.Run, Act.Crouch, Act.Special, Act.Medkit, Act.Power, Act.Pause };

    void BuildHowTo()
    {
        var shade = Stretch("How To Play", transform, new Color(UITheme.Navy.r, UITheme.Navy.g, UITheme.Navy.b, 0.97f));
        shade.GetComponent<Image>().raycastTarget = true;
        howToPanel = shade.gameObject;
        var frame = Rect("Frame", shade, CC, Vector2.zero, new Vector2(1500f, 900f));
        Label("BEFORE THE FIRST FIGHT", frame, TL, new Vector2(0f, 0f), new Vector2(800f, 30f), 22, TextAnchor.MiddleLeft, UITheme.Amber, false);
        Label("HOW TO PLAY", frame, TL, new Vector2(-4f, -34f), new Vector2(900f, 100f), 92, TextAnchor.MiddleLeft, UITheme.Text, false);
        Panel("Rule", frame, TL, new Vector2(0f, -144f), new Vector2(1500f, 1f), UITheme.Line);
        howToKeys = new Text[HowToActs.Length];
        for (int i = 0; i < HowToActs.Length; i++)
        {
            int col = i % 3, row = i / 3;
            var cell = Panel("Control", frame, TL, new Vector2(col * 506f, -172f - row * 104f), new Vector2(490f, 90f), UITheme.Panel, ga != null ? ga.spPanel : null);
            var keyBack = Panel("Key", cell, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(132f, 58f), UITheme.Surface, ga != null ? ga.spButton : null);
            howToKeys[i] = Label("", keyBack, CC, Vector2.zero, new Vector2(128f, 58f), 24, TextAnchor.MiddleCenter, UITheme.Amber, false);
            Label(Controls.Name(HowToActs[i]), cell, new Vector2(0f, 0.5f), new Vector2(168f, 0f), new Vector2(310f, 60f), 28, TextAnchor.MiddleLeft, UITheme.Text, false);
        }
        string[,] tips =
        {
            { "Parry", "Press Block just before an enemy's punch lands to stun them and gain energy." },
            { "Special (blue bar)", "Fill the bar by landing hits, taking hits and parrying. Then press Special for a punch that hits everyone around you." },
            { "Medkit and power-up", "Collect them from crates and secret areas. Use them any time with their buttons." },
        };
        for (int i = 0; i < 3; i++)
        {
            var tip = Panel("Tip", frame, TL, new Vector2(i * 506f, -600f), new Vector2(490f, 190f), UITheme.Panel, ga != null ? ga.spPanel : null);
            Panel("Accent", tip, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, 190f), UITheme.Amber);
            Label(tips[i, 0], tip, TL, new Vector2(24f, -16f), new Vector2(450f, 34f), 26, TextAnchor.MiddleLeft, UITheme.Gold, false);
            var body = Label(tips[i, 1], tip, TL, new Vector2(24f, -58f), new Vector2(446f, 120f), 20, TextAnchor.UpperLeft, UITheme.TextDim, false);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
        MenuAction("BACK", frame, 840, () => ShowHowTo(false));
        howToPanel.SetActive(false);
        Rtl.Mirror(shade);   // Arabic: right-to-left
    }
    Text[] howToKeys;

    public void ShowHowTo(bool open)
    {
        if (howToPanel == null) BuildHowTo();
        if (open)
            for (int i = 0; i < HowToActs.Length; i++)
                howToKeys[i].text = Controls.KeyLabel(Controls.Key(HowToActs[i]));
        howToPanel.SetActive(open);
        if (open) howToPanel.transform.SetAsLastSibling();
    }

    // ---------------- Credits ----------------
    GameObject creditsPanel;

    void BuildCredits()
    {
        var shade = Stretch("Credits", transform, new Color(UITheme.Navy.r, UITheme.Navy.g, UITheme.Navy.b, 0.97f));
        shade.GetComponent<Image>().raycastTarget = true;
        creditsPanel = shade.gameObject;
        var col = Rect("Column", shade, TC, new Vector2(0f, -70f), new Vector2(1300f, 940f));
        Label("LAST STOP", col, TC, Vector2.zero, new Vector2(1200f, 110f), 96, TextAnchor.MiddleCenter, UITheme.Text, false);
        Panel("Rule", col, TC, new Vector2(0f, -118f), new Vector2(160f, 3f), UITheme.Amber);
        string[,] blocks =
        {
            { "DEVELOPMENT TEAM", "Youssef Wael  ·  Yahya Hallak  ·  Hamza Tabbara  ·  Adel Ugur  ·  Mohamad Hijazi" },
            { "CHARACTERS AND ANIMATION", "Mixamo character animations  ·  Kevin Iglesias" },
            { "ENVIRONMENT", "Kenney City Kit, Building Kit (CC0)  ·  Quaternius Modular Streets (CC0)  ·  Poly Haven props (CC0)  ·  ambientCG textures (CC0)" },
            { "SOUND", "Kenney Impact, RPG, Interface and Music Jingles (CC0)  ·  \"Free Crowd Cheering Sounds\" by Gregor Quendel (CC-BY 4.0)  ·  Music: \"Arabesque\" by brainiac256 (CC-BY 3.0), \"(Cinematic) Arabian Princess\" by Clement Panchout (CC-BY 4.0)" },
            { "FONTS", "Barlow and Barlow Condensed (SIL Open Font License)  ·  DejaVu Sans" },
        };
        for (int i = 0; i < blocks.GetLength(0); i++)
        {
            Label(blocks[i, 0], col, TC, new Vector2(0f, -160f - i * 120f), new Vector2(1200f, 34f), 22, TextAnchor.MiddleCenter, UITheme.Amber, false);
            var t = Label(blocks[i, 1], col, TC, new Vector2(0f, -196f - i * 120f), new Vector2(1200f, 70f), 24, TextAnchor.UpperCenter, UITheme.Text, false);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
        MenuAction("BACK", col, 800, () => ShowCredits(false));
        creditsPanel.SetActive(false);
        Rtl.Mirror(shade);   // Arabic: right-to-left
    }

    public void ShowCredits(bool open)
    {
        if (creditsPanel == null) BuildCredits();
        creditsPanel.SetActive(open);
        if (open) creditsPanel.transform.SetAsLastSibling();
    }

    // called from LateUpdate
    void UpdatePro()
    {
        UpdateChapterCard();
        UpdateArea();
        UpdateLowHealth();
        UpdateMessageBand();
        EnsureBossNotch();
    }
}
