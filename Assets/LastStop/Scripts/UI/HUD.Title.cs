using UnityEngine;
using UnityEngine.UI;

// Title screen (feature/pro-ui), taken from the UI prototype: LAST / STOP with the Arabic title آخر محطة
// under it and "PRESS ANY BUTTON". Shown once when the game opens, then it hands over to the main menu.
public partial class HUD
{
    static bool titleSeen;
    GameObject titlePanel;
    CanvasGroup titleGroup;
    RectTransform titleBlock;
    Text titleLast, titleStop, titlePress;
    Graphic titleArabic;
    float titleTime, titleLeaving = -1f;

    public bool TitleOpen { get { return titlePanel != null; } }

    // Called instead of ShowMenu(true) when the game reaches the menu.
    public void ShowTitleThenMenu()
    {
        if (titleSeen || ReopenSettingsAfterLoad) { ShowMenu(true); return; }
        titleSeen = true;
        if (menuPanel != null) menuPanel.SetActive(false);
        if (gameplayRoot != null) gameplayRoot.SetActive(false);
        BuildTitle();
    }

    void BuildTitle()
    {
        var root = Stretch("Title Screen", transform, new Color(UITheme.Navy.r, UITheme.Navy.g, UITheme.Navy.b, 0.94f));
        root.GetComponent<Image>().raycastTarget = true;
        if (ga != null && ga.spVignette != null) Stretch("Vignette", root, new Color(0f, 0f, 0f, 0.85f), ga.spVignette);
        titlePanel = root.gameObject;
        titleGroup = titlePanel.AddComponent<CanvasGroup>();

        titleBlock = Rect("Title Block", root, CC, new Vector2(0f, 40f), new Vector2(900f, 560f));
        titleLast = Label("LAST", titleBlock, CC, new Vector2(0f, 175f), new Vector2(900f, 170f), 176, TextAnchor.MiddleCenter, UITheme.Text, false);
        titleStop = Label("STOP", titleBlock, CC, new Vector2(0f, 25f), new Vector2(900f, 170f), 176, TextAnchor.MiddleCenter, UITheme.Text, false);

        // Arabic title as approved in the scenario (آخر محطة), shaped and drawn in the Arabic font.
        // (The team's title image reads "المحطة الأخيرة", so it is not used here.)
        var ar = Label("", titleBlock, CC, new Vector2(0f, -125f), new Vector2(900f, 150f), 112, TextAnchor.MiddleCenter, UITheme.Amber, false);
        ar.font = font;
        ar.fontStyle = FontStyle.Bold;
        ar.text = ArabicText.Shape("آخر محطة");
        titleArabic = ar;

        titlePress = Label("PRESS ANY BUTTON", root, CC, new Vector2(0f, -330f), new Vector2(900f, 40f), 26, TextAnchor.MiddleCenter, UITheme.TextDim, false);
        titleTime = 0f; titleLeaving = -1f;
        SetTitleAlpha(titleLast, 0f); SetTitleAlpha(titleStop, 0f); SetTitleAlpha(titleArabic, 0f); SetTitleAlpha(titlePress, 0f);
        Rtl.Mirror(root);   // Arabic: right-to-left
    }

    static void SetTitleAlpha(Graphic g, float a) { if (g == null) return; var c = g.color; c.a = a; g.color = c; }

    // Lines rise into place one after another.
    void TitleLine(Graphic g, float delay, float baseY)
    {
        if (g == null) return;
        float k = EaseOut((titleTime - delay) / 0.6f);
        SetTitleAlpha(g, k);
        var rt = g.rectTransform;
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, baseY - (1f - k) * 24f);
    }

    void UpdateTitle()
    {
        if (titlePanel == null) return;
        titleTime += Time.unscaledDeltaTime;

        TitleLine(titleLast, 0.25f, 175f);
        TitleLine(titleStop, 0.40f, 25f);
        TitleLine(titleArabic, 0.70f, -125f);
        // slow breathing on the prompt once everything has landed
        float pk = EaseOut((titleTime - 1.2f) / 0.5f);
        SetTitleAlpha(titlePress, pk * (0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin((titleTime - 1.2f) * 2.6f))));

        if (titleLeaving < 0f)
        {
            if (titleTime > 0.6f && Input.anyKeyDown)
            {
                titleLeaving = 0f;
                Sfx.Play(Sfx.Kind.Click);
            }
            return;
        }

        // leaving: the logo pushes towards the camera while everything fades, then the menu takes over
        titleLeaving += Time.unscaledDeltaTime;
        float k = EaseOut(titleLeaving / 0.45f);
        titleGroup.alpha = 1f - k;
        titleBlock.localScale = Vector3.one * (1f + 0.06f * k);
        if (k >= 1f)
        {
            Destroy(titlePanel);
            titlePanel = null;
            ShowMenu(true);
        }
    }
}
