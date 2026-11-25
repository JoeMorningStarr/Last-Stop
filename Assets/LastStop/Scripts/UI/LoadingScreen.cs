using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Loading screen between scenes: chapter name, a gameplay tip and a progress bar.
// Replaces the frozen frame of SceneManager.LoadScene. Lives across scene loads and hides itself
// once the new scene's player exists.
public class LoadingScreen : MonoBehaviour
{
    static LoadingScreen inst;
    CanvasGroup group; Text chapterText, titleText, tipText; RectTransform bar;
    bool busy;

    static readonly string[] Tips =
    {
        "Press Block just before an enemy's punch lands to stun them and gain energy.",
        "Fill the bar by landing hits, taking hits and parrying. Then press Special for a punch that hits everyone around you.",
        "Collect them from crates and secret areas. Use them any time with their buttons.",
        "Too low to jump? Get down and go under the bar.",
        "Walk up to a blue lantern post and press Place checkpoint. If you are knocked out, CONTINUE starts you there.",
        "Do not stand there. Dodge to slip away.",
    };

    // Load a scene behind the loading screen.
    public static void Load(string scene)
    {
        if (inst == null)
        {
            var go = new GameObject("LoadingScreen");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<LoadingScreen>();
            inst.Build();
        }
        if (!inst.busy) inst.StartCoroutine(inst.Run(scene));
    }

    void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f; group.blocksRaycasts = false;
        BuildContent();
    }

    RectTransform content; bool builtArabic;

    // The screen's contents, rebuilt when the language changes (this object lives across scenes).
    void BuildContent()
    {
        if (content != null) DestroyImmediate(content.gameObject);
        content = Child("Content", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        builtArabic = Loc.Arabic;
        var ga = GameAssets.I;
        Font fallback = ga != null && ga.uiFont != null ? ga.uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var bg = Child("Background", content, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        bg.gameObject.AddComponent<Image>().color = UITheme.Navy;

        chapterText = TextAt("Chapter", new Vector2(120f, 640f), new Vector2(1200f, 40f), 28, UITheme.Amber, UITheme.Body(fallback));
        titleText = TextAt("Title", new Vector2(114f, 520f), new Vector2(1600f, 140f), 120, UITheme.Text, UITheme.Display(fallback));
        var rule = Child("Rule", content, Vector2.zero, Vector2.zero, new Vector2(120f, 500f), new Vector2(520f, 5f));
        rule.pivot = Vector2.zero; rule.gameObject.AddComponent<Image>().color = UITheme.Headband;

        // tip card
        var tip = Child("Tip", content, Vector2.zero, Vector2.zero, new Vector2(120f, 150f), new Vector2(1100f, 150f));
        tip.pivot = Vector2.zero; tip.gameObject.AddComponent<Image>().color = UITheme.PanelSolid;
        var accent = Child("Accent", tip, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(6f, 0f));
        accent.pivot = new Vector2(0f, 0.5f); accent.gameObject.AddComponent<Image>().color = UITheme.Amber;
        var tipLabel = Child("Label", tip, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -18f), new Vector2(600f, 30f));
        tipLabel.pivot = new Vector2(0f, 1f); Txt(tipLabel, "TIP", 22, UITheme.Amber, UITheme.Body(fallback));
        var tipBody = Child("Body", tip, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -54f), new Vector2(1040f, 90f));
        tipBody.pivot = new Vector2(0f, 1f); tipText = Txt(tipBody, "", 28, UITheme.Text, UITheme.Body(fallback));
        tipText.horizontalOverflow = HorizontalWrapMode.Wrap; tipText.alignment = TextAnchor.UpperLeft;
        if (Loc.Arabic) tipText.gameObject.AddComponent<RtlWrap>();

        // progress bar along the bottom
        var track = Child("Track", content, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 70f), new Vector2(-240f, 6f));
        track.pivot = new Vector2(0.5f, 0f); track.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.08f);
        bar = Child("Bar", track, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
        bar.pivot = new Vector2(0f, 0.5f); bar.gameObject.AddComponent<Image>().color = UITheme.Gold;
        var loading = Child("Loading", content, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-120f, 88f), new Vector2(400f, 30f));
        loading.pivot = new Vector2(1f, 0f); var lt = Txt(loading, "Loading...", 22, UITheme.TextDim, UITheme.Body(fallback)); lt.alignment = TextAnchor.MiddleRight;
        track.gameObject.AddComponent<NoMirror>();   // the bar fills left-to-right in both languages
        Rtl.Mirror(content);
    }

    IEnumerator Run(string scene)
    {
        busy = true;
        if (builtArabic != Loc.Arabic) BuildContent();
        int ch = Mathf.Clamp(GameManager.Chapter, 0, 3);
        string[] nums = { "CHAPTER 0", "CHAPTER 1", "CHAPTER 2", "CHAPTER 3" };
        string[] titles = { "TRAINING", "THE OLD MARKET", "THE WORKSHOP", "THE STATION" };
        chapterText.text = Loc.T(nums[ch]);
        titleText.text = Loc.T(titles[ch]);
        tipText.text = Loc.T(Tips[Random.Range(0, Tips.Length)]);
        bar.anchorMax = new Vector2(0f, 1f);
        group.blocksRaycasts = true;

        float t = 0f;
        while (group.alpha < 1f) { group.alpha = Mathf.MoveTowards(group.alpha, 1f, Time.unscaledDeltaTime * 6f); yield return null; }
        yield return null;   // make sure the screen is drawn before the load starts

        float started = Time.unscaledTime;
        var op = SceneManager.LoadSceneAsync(scene);
        while (op != null && !op.isDone) { SetBar(op.progress / 0.9f * 0.8f); yield return null; }
        // wait for the level (built by code) and the player
        t = 0f;
        while ((GameManager.I == null || GameManager.I.Player == null) && t < 6f) { t += Time.unscaledDeltaTime; SetBar(0.8f + 0.15f * (t / 6f)); yield return null; }
        while (Time.unscaledTime - started < 1.4f) { SetBar(Mathf.Lerp(0.95f, 1f, (Time.unscaledTime - started) / 1.4f)); yield return null; }
        SetBar(1f);
        yield return null;
        while (group.alpha > 0f) { group.alpha = Mathf.MoveTowards(group.alpha, 0f, Time.unscaledDeltaTime * 3f); yield return null; }
        group.blocksRaycasts = false;
        busy = false;
    }

    void SetBar(float k) { if (bar != null) bar.anchorMax = new Vector2(Mathf.Max(bar.anchorMax.x, Mathf.Clamp01(k)), 1f); }

    static RectTransform Child(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    Text TextAt(string name, Vector2 pos, Vector2 size, int fontSize, Color color, Font font)
    {
        var rt = Child(name, content, Vector2.zero, Vector2.zero, pos, size);
        rt.pivot = Vector2.zero;
        return Txt(rt, "", fontSize, color, font);
    }

    static Text Txt(RectTransform rt, string text, int size, Color color, Font font)
    {
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font; t.fontSize = size; t.color = color; t.text = Loc.T(text);
        t.alignment = TextAnchor.MiddleLeft; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
}
