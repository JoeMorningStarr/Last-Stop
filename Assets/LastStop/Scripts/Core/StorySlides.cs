using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

// Story cutscenes made of pictures and text (a comic-style slideshow), edited without touching Unity:
//   Assets/StreamingAssets/Cutscenes/<name>/01.png, 02.jpg, ...   the pictures, shown in name order
//   Assets/StreamingAssets/Cutscenes/<name>/text_en.txt            the English captions
//   Assets/StreamingAssets/Cutscenes/<name>/text_ar.txt            the Arabic captions
// In the text files every slide's caption is separated by a line with three dashes (---).
// A caption whose first line starts with @ shows that line as the speaker's name (e.g. "@Karim").
// A slide with text but no picture is shown on black; a picture with no text is shown alone.
// BACK / NEXT / SKIP buttons on screen (mouse), and keys: Enter, Space, Right or Cross = next (the first press
// finishes the typing), Backspace or Left = back, Esc or Options = skip.
public class StorySlides : MonoBehaviour
{
    public static string FolderFor(string name) { return Path.Combine(Application.streamingAssetsPath, "Cutscenes", name); }

    public static bool Exists(string name)
    {
        string d = FolderFor(name);
        if (!Directory.Exists(d)) return false;
        return Images(d).Count > 0 || Captions(d).Count > 0;
    }

    struct Slide { public string image, speaker, text; }

    List<Slide> slides; int index = -1; System.Action done; bool finished;
    RawImage picture; AspectRatioFitter fit; Text caption, speaker, hint; Image band; Texture2D tex;
    float slideStart, typed; string full = ""; bool arabic;

    public static StorySlides Play(string name, System.Action onDone)
    {
        var go = new GameObject("StorySlides");
        var s = go.AddComponent<StorySlides>();
        s.Begin(FolderFor(name), onDone);
        return s;
    }

    static List<string> Images(string dir)
    {
        var list = new List<string>();
        foreach (var f in Directory.GetFiles(dir))
        {
            string e = Path.GetExtension(f).ToLowerInvariant();
            if (e == ".png" || e == ".jpg" || e == ".jpeg") list.Add(f);
        }
        list.Sort(System.StringComparer.OrdinalIgnoreCase);
        return list;
    }

    static List<string> Captions(string dir)
    {
        var list = new List<string>();
        string file = Path.Combine(dir, Loc.Arabic ? "text_ar.txt" : "text_en.txt");
        if (!File.Exists(file)) file = Path.Combine(dir, "text_en.txt");
        if (!File.Exists(file)) return list;
        var block = new System.Text.StringBuilder();
        foreach (var raw in File.ReadAllLines(file, System.Text.Encoding.UTF8))
        {
            if (raw.Trim() == "---") { list.Add(block.ToString().Trim()); block.Length = 0; continue; }
            block.AppendLine(raw);
        }
        if (block.ToString().Trim().Length > 0) list.Add(block.ToString().Trim());
        return list;
    }

    void Begin(string dir, System.Action onDone)
    {
        done = onDone; arabic = Loc.Arabic;
        var imgs = Images(dir); var caps = Captions(dir);
        slides = new List<Slide>();
        for (int i = 0; i < Mathf.Max(imgs.Count, caps.Count); i++)
        {
            var s = new Slide { image = i < imgs.Count ? imgs[i] : null, text = i < caps.Count ? caps[i] : "" };
            if (s.text.StartsWith("@"))
            {
                int nl = s.text.IndexOf('\n');
                s.speaker = (nl < 0 ? s.text : s.text.Substring(0, nl)).Substring(1).Trim();
                s.text = nl < 0 ? "" : s.text.Substring(nl + 1).Trim();
            }
            slides.Add(s);
        }
        try { BuildUI(); Next(); }
        catch (System.Exception ex) { Debug.LogException(ex); Finish(); }
    }

    void BuildUI()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1001;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;
        var bg = Make<Image>("Black", transform); Stretch(bg.rectTransform); bg.color = Color.black;
        // the picture fits whole in the space above the caption band (portraits and wide pictures alike)
        var area = Make<RectTransform>("PictureArea", transform); Stretch(area); area.offsetMin = new Vector2(40f, 290f); area.offsetMax = new Vector2(-40f, -30f);
        picture = Make<RawImage>("Picture", area); Stretch(picture.rectTransform);
        fit = picture.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = 16f / 9f;

        band = Make<Image>("CaptionBand", transform);
        var br = band.rectTransform; br.anchorMin = new Vector2(0f, 0f); br.anchorMax = new Vector2(1f, 0f); br.pivot = new Vector2(0.5f, 0f);
        br.sizeDelta = new Vector2(0f, 270f); br.anchoredPosition = Vector2.zero;
        band.color = new Color(0.04f, 0.03f, 0.03f, 0.82f);
        var line = Make<Image>("Line", band.transform); var lr = line.rectTransform;
        lr.anchorMin = new Vector2(0f, 1f); lr.anchorMax = new Vector2(1f, 1f); lr.pivot = new Vector2(0.5f, 1f); lr.sizeDelta = new Vector2(0f, 4f);
        line.color = new Color(0.95f, 0.55f, 0.15f);

        var ga = GameAssets.I;
        Font font = ga != null && ga.uiFont != null ? ga.uiFont : Font.CreateDynamicFontFromOSFont("Arial", 32);
        speaker = Make<Text>("Speaker", band.transform);
        Place(speaker.rectTransform, new Vector2(0f, 1f), new Vector2(arabic ? -120f : 120f, -18f), new Vector2(900f, 50f), arabic);
        speaker.font = font; speaker.fontSize = 34; speaker.color = new Color(1f, 0.72f, 0.3f); speaker.fontStyle = FontStyle.Bold;
        speaker.alignment = arabic ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        caption = Make<Text>("Caption", band.transform);
        Place(caption.rectTransform, new Vector2(0f, 1f), new Vector2(arabic ? -120f : 120f, -70f), new Vector2(1680f, 170f), arabic);
        caption.font = font; caption.fontSize = 38; caption.color = new Color(1f, 0.96f, 0.88f);
        caption.alignment = arabic ? TextAnchor.UpperRight : TextAnchor.UpperLeft; caption.horizontalOverflow = HorizontalWrapMode.Wrap;
        var sh = caption.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.8f);
        hint = Make<Text>("Hint", transform);
        var hr = hint.rectTransform; hr.anchorMin = hr.anchorMax = hr.pivot = new Vector2(1f, 0f); hr.anchoredPosition = new Vector2(-30f, 16f); hr.sizeDelta = new Vector2(900f, 34f);
        hint.font = font; hint.fontSize = 20; hint.alignment = TextAnchor.MiddleRight; hint.color = new Color(1f, 1f, 1f, 0.55f);
        hint.text = Loc.T("Enter / Right: next      Backspace / Left: back      Esc / Options: skip");
        hint.rectTransform.anchoredPosition = new Vector2(-30f, 8f);

        backButton = MakeButton(Loc.T("BACK"), new Vector2(-560f, 300f), font, Back);
        MakeButton(Loc.T("NEXT"), new Vector2(-300f, 300f), font, Advance);
        MakeButton(Loc.T("SKIP"), new Vector2(-40f, 300f), font, Finish);
        if (UnityEngine.EventSystems.EventSystem.current == null)
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule)).transform.SetParent(transform, false);
    }

    Button backButton;
    Button MakeButton(string label, Vector2 pos, Font font, UnityEngine.Events.UnityAction onClick)
    {
        var img = Make<Image>("Button " + label, transform);
        var r = img.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f);
        r.anchoredPosition = pos; r.sizeDelta = new Vector2(230f, 64f);
        img.color = new Color(0.95f, 0.55f, 0.15f, 0.92f);
        var b = img.gameObject.AddComponent<Button>();
        var cb = b.colors; cb.highlightedColor = new Color(1f, 0.85f, 0.6f); cb.pressedColor = new Color(0.7f, 0.4f, 0.1f); b.colors = cb;
        b.onClick.AddListener(onClick);
        var t = Make<Text>("Label", img.transform); Stretch(t.rectTransform);
        t.font = font; t.fontSize = 28; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.color = new Color(0.1f, 0.06f, 0.03f);
        t.text = Loc.Arabic ? ArabicText.Shape(label) : label;
        return b;
    }

    // next: finish the line being typed first, then the next slide
    void Advance()
    {
        if (finished) return;
        if (typed < full.Length) { typed = full.Length; caption.text = full; }
        else Next();
    }

    void Back()
    {
        if (finished || index <= 0) return;
        index -= 2;
        Next();
    }

    static T Make<T>(string name, Transform parent) where T : Component
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var have = go.GetComponent<T>();
        return have != null ? have : go.AddComponent<T>();
    }
    static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size, bool rightToLeft)
    {
        if (rightToLeft) { anchor = new Vector2(1f, anchor.y); }
        r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(rightToLeft ? 1f : 0f, 1f);
        r.anchoredPosition = pos; r.sizeDelta = size;
    }

    void Next()
    {
        index++;
        if (index >= slides.Count) { Finish(); return; }
        var s = slides[index];
        if (tex != null) { Destroy(tex); tex = null; }
        picture.texture = null; picture.color = new Color(1f, 1f, 1f, 0f);
        if (s.image != null)
        {
            try
            {
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (tex.LoadImage(File.ReadAllBytes(s.image)))
                {
                    picture.texture = tex;
                    fit.aspectRatio = tex.height > 0 ? (float)tex.width / tex.height : 16f / 9f;
                }
            }
            catch (System.Exception ex) { Debug.LogWarning("[LastStop] Could not load " + s.image + ": " + ex.Message); }
        }
        speaker.text = string.IsNullOrEmpty(s.speaker) ? "" : (arabic ? ArabicText.Shape(s.speaker) : s.speaker);
        full = string.IsNullOrEmpty(s.text) ? "" : (arabic ? ArabicText.Shape(s.text) : s.text);
        band.gameObject.SetActive(full.Length > 0 || speaker.text.Length > 0);
        typed = arabic ? full.Length : 0f;   // shaped Arabic is shown whole (letters change shape as they join)
        caption.text = arabic ? full : "";
        slideStart = Time.unscaledTime;
        Sfx.Play(Sfx.Kind.Click, 0.4f);
    }

    void Update()
    {
        if (finished) return;
        float t = Time.unscaledTime - slideStart;
        // the picture fades in and drifts slowly
        if (picture.texture != null)
        {
            picture.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t / 0.5f));
            float z = 1f + 0.04f * Mathf.Clamp01(t / 8f);
            picture.rectTransform.localScale = new Vector3(z, z, 1f);
        }
        if (typed < full.Length)
        {
            typed = Mathf.Min(full.Length, typed + Time.unscaledDeltaTime * 48f);
            caption.text = full.Substring(0, (int)typed);
        }
        if (t < 0.3f) return;
        if (backButton != null) backButton.interactable = index > 0;
        if (Input.GetKeyDown(KeyCode.Escape) || Pad.Down(9) || Controls.PadPressed(Act.Pause)) { Finish(); return; }
        if (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.LeftArrow) || Pad.DpadLeftDown) { Back(); return; }
        // (mouse clicks go to the buttons)
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.RightArrow)
            || Pad.Down(0) || Pad.Down(1) || Pad.DpadRightDown)
            Advance();
    }

    void Finish()
    {
        if (finished) return;
        finished = true;
        if (tex != null) Destroy(tex);
        var cb = done; done = null;
        Destroy(gameObject);
        if (cb != null) cb();
    }
}
