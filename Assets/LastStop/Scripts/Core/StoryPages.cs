using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

// Story cutscene made of rendered story shots (used by the CS1 intro, folder Cutscenes/ch0_start).
// Style "cinematic": every beat is a full-screen 2.39:1 shot with a slow push-in; a face close-up of the speaker
// can cut in part-way through the line; shots crossfade. (Style "pages" lays several panels out on a printed page.)
// The beat's line types into the subtitle bar under the picture.
// Everything comes from shots.json ("player", "music", "beds", "shots", "pages") and text_<lang>.txt.
// Keys: Enter / Space / click / Right / Cross = next (the first press finishes the typing), Backspace / Left = back,
// hold Esc / Options / Circle to skip. The beats also move on by themselves.
public class StoryPages : MonoBehaviour
{
    public static bool IgnoreInput;   // set by automated tests, so the scene only moves on by itself

    public static bool Has(string dir)
    {
        string f = Path.Combine(dir, "shots.json");
        return File.Exists(f) && File.ReadAllText(f).Contains("\"pages\"");
    }

    public static void Play(string dir, System.Action onDone)
    {
        var go = new GameObject("StoryPages");
        go.AddComponent<StoryPages>().Begin(dir, onDone);
    }

    // ---------------- data ----------------

    class Beat
    {
        public string id, speaker, text; public float hold; public object shot;
        public int page; public List<PanelView> panels = new List<PanelView>();
        public int line; public Beat head;   // a panel with several lines gives one beat per line; they share its panels
    }
    class PanelView
    {
        public RectTransform rt; public RawImage img; public CanvasGroup group; public Texture2D tex, alt;
        public Rect area; public float bornAt = -1f; public float pushFrom = 1.0f, pushTo = 1.07f, cutAt;
        public bool shown;
    }

    object data; string dir; System.Action done; bool arabic;
    readonly List<Beat> beats = new List<Beat>();
    readonly List<RectTransform> pages = new List<RectTransform>();
    readonly List<Texture2D> textures = new List<Texture2D>();

    Canvas canvas; RectTransform root, pageArea; CanvasGroup all;
    Text lineText, nameText; Image skipRing; RectTransform nameRule;
    Image black;
    int beat = -1, shownPage = -1;
    float beatStart, typed, typeCps = 40f, lineDoneAt = -1f;
    string full = "";
    bool finished, ready;
    float holdSkip, holdElapsed;
    bool cinema; Color pageColor = Paper, frameColor = Ink; bool pageNumbers = true;

    AudioSource music; readonly List<AudioSource> beds = new List<AudioSource>(); readonly List<AudioSource> sfx = new List<AudioSource>();
    readonly Dictionary<AudioSource, float> muted = new Dictionary<AudioSource, float>();
    float musicVol = 0.7f, duck = 1f;
    readonly HashSet<string> firedSfx = new HashSet<string>();

    static readonly Color Paper = new Color(0.965f, 0.95f, 0.92f);
    static readonly Color Ink = new Color(0.07f, 0.07f, 0.09f);

    // ---------------- set-up ----------------

    void Begin(string folder, System.Action onDone)
    {
        dir = folder; done = onDone; arabic = Loc.Arabic;
        data = MiniJson.Parse(File.ReadAllText(Path.Combine(dir, "shots.json")));
        var pl = MiniJson.Obj(data, "player");
        typeCps = MiniJson.Num(pl, "typeCharsPerSecond", 40f);
        cinema = MiniJson.Str(pl, "layout", "cinematic") == "cinematic";
        pageColor = MiniJson.Col(MiniJson.Str(pl, "pageColor"), Paper);
        frameColor = MiniJson.Col(MiniJson.Str(pl, "frameColor"), Ink);
        pageNumbers = MiniJson.Bool(pl, "pageNumbers", true);
        BuildCanvas();
        StartCoroutine(Load());
    }

    void BuildCanvas()
    {
        var cgo = new GameObject("MangaCanvas"); cgo.transform.SetParent(transform, false);
        canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1100;
        var sc = cgo.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();
        root = (RectTransform)cgo.transform;
        all = cgo.AddComponent<CanvasGroup>();

        var bg = Fill(root, "Desk", Color.black); Stretch(bg.rectTransform, 0, 0, 0, 0);
        // the picture area above the subtitle bar: a 2.39:1 frame for the cinematic style, a page otherwise
        pageArea = new GameObject("Pages", typeof(RectTransform)).GetComponent<RectTransform>();
        pageArea.SetParent(root, false);
        if (cinema) Stretch(pageArea, 0f, 0f, 180f, 97f); else Stretch(pageArea, 70f, 70f, 200f, 36f);

        // subtitle bar
        var bar = Fill(root, "SubtitleBar", new Color(0.055f, 0.065f, 0.09f, 0.97f));
        var br = bar.rectTransform; br.anchorMin = new Vector2(0f, 0f); br.anchorMax = new Vector2(1f, 0f); br.pivot = new Vector2(0.5f, 0f);
        br.sizeDelta = new Vector2(0f, 180f); br.anchoredPosition = Vector2.zero;
        var top = Fill(bar.transform, "TopLine", UITheme.Amber); var tr = top.rectTransform;
        tr.anchorMin = new Vector2(0f, 1f); tr.anchorMax = new Vector2(1f, 1f); tr.pivot = new Vector2(0.5f, 1f); tr.sizeDelta = new Vector2(0f, 3f);

        nameText = Txt(bar.transform, "", 24, UITheme.Amber, TextAnchor.MiddleCenter, UITheme.Display(UiFont()));
        Place(nameText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(900f, 34f));
        nameRule = Fill(bar.transform, "NameRule", UITheme.Amber).rectTransform;
        Place(nameRule, new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(46f, 2f));
        lineText = Txt(bar.transform, "", 32, UITheme.Text, TextAnchor.MiddleCenter, UITheme.Body(UiFont()));
        Place(lineText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(1560f, 90f));
        lineText.horizontalOverflow = HorizontalWrapMode.Wrap;
        if (arabic) lineText.gameObject.AddComponent<RtlWrap>();

        // no control hints on screen; the ring only fills while Esc / Options is held to skip
        var ringBack = Fill(root, "SkipRingBack", new Color(1f, 1f, 1f, 0f));
        Place(ringBack.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -26f), new Vector2(30f, 30f));
        ringBack.sprite = Circle();
        skipRing = Fill(root, "SkipRing", UITheme.Amber);
        Place(skipRing.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -26f), new Vector2(30f, 30f));
        skipRing.sprite = Circle(); skipRing.type = Image.Type.Filled; skipRing.fillMethod = Image.FillMethod.Radial360; skipRing.fillAmount = 0f;
        Place(ringBack.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -28f), new Vector2(26f, 26f));
        Place(skipRing.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -28f), new Vector2(26f, 26f));
        Rtl.Mirror(ringBack.rectTransform); Rtl.Mirror(skipRing.rectTransform);

        black = Fill(root, "Black", Color.black); Stretch(black.rectTransform, 0, 0, 0, 0);
    }

    IEnumerator Load()
    {
        // captions, in shot order
        var caps = Captions();
        var shots = MiniJson.Arr(data, "shots") ?? new List<object>();
        var byId = new Dictionary<string, Beat>();
        int capIndex = 0;
        for (int i = 0; i < shots.Count; i++)
        {
            int lines = Mathf.Max(1, (int)MiniJson.Num(shots[i], "lines", 1));
            Beat head = null;
            for (int l = 0; l < lines; l++)
            {
                var b = new Beat { shot = shots[i], id = MiniJson.Str(shots[i], "id", "S" + i), hold = MiniJson.Num(shots[i], "hold", 4.5f), line = l };
                if (l < lines - 1) b.hold = MiniJson.Num(shots[i], "lineHold", 2.2f);   // lines inside one panel follow each other quicker
                string c = capIndex < caps.Count ? caps[capIndex] : ""; capIndex++;
                if (c.StartsWith("@")) { int nl = c.IndexOf('\n'); b.speaker = nl > 0 ? c.Substring(1, nl - 1).Trim() : c.Substring(1).Trim(); b.text = nl > 0 ? c.Substring(nl + 1).Trim() : ""; }
                else b.text = c.Trim();
                if (head == null) { head = b; byId[b.id] = b; }
                b.head = head;
                beats.Add(b);
            }
        }
        // pages and panels
        var pagesData = MiniJson.Arr(data, "pages") ?? new List<object>();
        for (int p = 0; p < pagesData.Count; p++)
        {
            var page = new GameObject("Page" + (p + 1), typeof(RectTransform)).GetComponent<RectTransform>();
            page.SetParent(pageArea, false); Stretch(page, 0, 0, 0, 0);
            var paper = page.gameObject.AddComponent<Image>(); paper.color = cinema ? Color.black : pageColor;
            page.gameObject.AddComponent<CanvasGroup>();
            pages.Add(page);
            if (!cinema && pageNumbers)
            {
                // the page number, magazine style
                var num = Txt(page, (p + 1).ToString(), 18, new Color(0f, 0f, 0f, 0.45f), p % 2 == 0 ? TextAnchor.LowerRight : TextAnchor.LowerLeft, UITheme.Body(UiFont()));
                Place(num.rectTransform, p % 2 == 0 ? new Vector2(1f, 0f) : new Vector2(0f, 0f), new Vector2(p % 2 == 0 ? -14f : 14f, 6f), new Vector2(60f, 24f));
            }
            foreach (var pd in MiniJson.Arr(pagesData[p], "panels") ?? new List<object>())
            {
                Beat b; if (!byId.TryGetValue(MiniJson.Str(pd, "shot", ""), out b)) continue;
                b.page = p;
                // a panel is either a rectangle ("rect": x0, y0, x1, y1) or any four-cornered shape
                // ("quad": bottom-left, top-left, top-right, bottom-right), all in 0..1 of the page
                Rect area; Vector2[] corners = null;
                var quad = MiniJson.Arr(pd, "quad");
                if (quad != null && quad.Count == 4)
                {
                    var q = new Vector2[4];
                    for (int k = 0; k < 4; k++) { var v = (List<object>)quad[k]; q[k] = new Vector2((float)(double)v[0], (float)(double)v[1]); }
                    if (arabic)
                    {
                        // Arabic pages read right-to-left: mirror the grid (corners keep their bottom-left, top-left, top-right, bottom-right order)
                        q = new[] { new Vector2(1f - q[3].x, q[3].y), new Vector2(1f - q[2].x, q[2].y), new Vector2(1f - q[1].x, q[1].y), new Vector2(1f - q[0].x, q[0].y) };
                    }
                    float x0 = Mathf.Min(q[0].x, q[1].x, q[2].x, q[3].x), x1 = Mathf.Max(q[0].x, q[1].x, q[2].x, q[3].x);
                    float y0 = Mathf.Min(q[0].y, q[1].y, q[2].y, q[3].y), y1 = Mathf.Max(q[0].y, q[1].y, q[2].y, q[3].y);
                    area = new Rect(x0, y0, x1 - x0, y1 - y0);
                    corners = new Vector2[4];
                    for (int k = 0; k < 4; k++) corners[k] = new Vector2((q[k].x - x0) / Mathf.Max(0.0001f, area.width), (q[k].y - y0) / Mathf.Max(0.0001f, area.height));
                }
                else
                {
                    var r = MiniJson.Arr(pd, "rect");
                    area = new Rect((float)(double)r[0], (float)(double)r[1], (float)(double)r[2] - (float)(double)r[0], (float)(double)r[3] - (float)(double)r[1]);
                }
                var pv = MakePanel(page, area, MiniJson.Num(pd, "gutter", cinema || corners != null ? 0f : 9f), MiniJson.Bool(pd, "inset", false), corners);
                pv.cutAt = MiniJson.Num(pd, "cutAt", 0f);
                pv.tex = LoadTex(MiniJson.Str(pd, "img", ""));
                if (MiniJson.Has(pd, "alt")) pv.alt = LoadTex(MiniJson.Str(pd, "alt", ""));
                pv.pushFrom = MiniJson.Num(pd, "pushFrom", 1.0f); pv.pushTo = MiniJson.Num(pd, "pushTo", 1.07f);
                pv.img.texture = pv.tex;
                string tag = arabic ? MiniJson.Str(pd, "caption_ar") : MiniJson.Str(pd, "caption_en");
                if (!string.IsNullOrEmpty(tag)) CaptionBox(pv.rt, arabic ? ArabicText.Shape(tag) : tag);
                b.panels.Add(pv);
                yield return null;
            }
            page.gameObject.SetActive(false);
        }
        foreach (var b in beats) if (b.head != b) { b.panels = b.head.panels; b.page = b.head.page; }
        // sound
        var mus = MiniJson.Obj(data, "music");
        musicVol = MiniJson.Num(mus, "volume", 0.7f);
        MuteGameAudio(true);
        music = Source(MiniJson.Str(mus, "clip"), true);
        if (music != null) { music.volume = 0f; music.Play(); }
        ready = true;
        Next();
    }

    PanelView MakePanel(RectTransform page, Rect area, float gutter, bool inset, Vector2[] corners = null)
    {
        if (corners != null && !cinema) return MakeShapedPanel(page, area, inset, corners);
        var pv = new PanelView { area = area };
        var go = new GameObject("Panel", typeof(RectTransform)); go.transform.SetParent(page, false);
        pv.rt = (RectTransform)go.transform;
        pv.rt.anchorMin = new Vector2(area.xMin, area.yMin); pv.rt.anchorMax = new Vector2(area.xMax, area.yMax);
        pv.rt.offsetMin = new Vector2(gutter, gutter); pv.rt.offsetMax = new Vector2(-gutter, -gutter);
        pv.group = go.AddComponent<CanvasGroup>(); pv.group.alpha = 0f;
        // an inset panel gets a paper margin around its ink border, so it reads as laid on top
        float frame = cinema ? 0f : 4f;
        if (!cinema)
        {
            var border = Fill(pv.rt, "Border", inset ? pageColor : frameColor); Stretch(border.rectTransform, inset ? -8f : 0f, inset ? -8f : 0f, inset ? -8f : 0f, inset ? -8f : 0f);
            if (inset) { var ib = Fill(pv.rt, "InkBorder", frameColor); Stretch(ib.rectTransform, 0f, 0f, 0f, 0f); }
        }
        var holder = new GameObject("Mask", typeof(RectTransform)); holder.transform.SetParent(pv.rt, false);
        var hr = (RectTransform)holder.transform; Stretch(hr, frame, frame, frame, frame);
        holder.AddComponent<RectMask2D>();
        var ig = new GameObject("Image", typeof(RectTransform)); ig.transform.SetParent(hr, false);
        pv.img = ig.AddComponent<RawImage>(); Stretch(pv.img.rectTransform, 0, 0, 0, 0);
        return pv;
    }

    // A slanted manga-grid panel: the picture is cut to the shape, with a frame stroke along each edge.
    PanelView MakeShapedPanel(RectTransform page, Rect area, bool inset, Vector2[] corners)
    {
        var pv = new PanelView { area = area };
        var go = new GameObject("Panel", typeof(RectTransform)); go.transform.SetParent(page, false);
        pv.rt = (RectTransform)go.transform;
        pv.rt.anchorMin = new Vector2(area.xMin, area.yMin); pv.rt.anchorMax = new Vector2(area.xMax, area.yMax);
        pv.rt.offsetMin = pv.rt.offsetMax = Vector2.zero;
        pv.group = go.AddComponent<CanvasGroup>(); pv.group.alpha = 0f;
        if (inset)
        {
            // laid on top of the panel under it: a wide margin in the page colour first
            var margin = new GameObject("Margin", typeof(RectTransform)).AddComponent<PanelFrame>();
            margin.transform.SetParent(pv.rt, false); Stretch(margin.rectTransform, 0, 0, 0, 0);
            margin.corners = corners; margin.thickness = 26f; margin.color = pageColor; margin.raycastTarget = false;
        }
        var shape = new GameObject("Image", typeof(RectTransform)).AddComponent<PanelShape>();
        shape.transform.SetParent(pv.rt, false); Stretch(shape.rectTransform, 0, 0, 0, 0);
        shape.corners = corners; shape.raycastTarget = false;
        pv.img = shape;
        var frame = new GameObject("Frame", typeof(RectTransform)).AddComponent<PanelFrame>();
        frame.transform.SetParent(pv.rt, false); Stretch(frame.rectTransform, 0, 0, 0, 0);
        frame.corners = corners; frame.thickness = 5f; frame.color = frameColor; frame.raycastTarget = false;
        return pv;
    }

    void CaptionBox(RectTransform panel, string s)
    {
        var box = Fill(panel, "Caption", Ink);
        var r = box.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(18f, -18f); r.sizeDelta = new Vector2(330f, 52f);
        var line = Fill(box.transform, "Accent", UITheme.Amber); var lr = line.rectTransform;
        lr.anchorMin = new Vector2(0f, 0f); lr.anchorMax = new Vector2(0f, 1f); lr.pivot = new Vector2(0f, 0.5f); lr.sizeDelta = new Vector2(5f, 0f);
        var t = Txt(box.transform, s, 22, Paper, TextAnchor.MiddleCenter, arabic ? UiFont() : UITheme.Display(UiFont()));
        Stretch(t.rectTransform, 14f, 8f, 4f, 4f);
        Rtl.Mirror(box.rectTransform);
    }

    // ---------------- beats ----------------

    void Next()
    {
        if (beat >= 0 && beat < beats.Count) foreach (var p in beats[beat].panels) Settle(p);
        beat++;
        if (beat >= beats.Count) { StartCoroutine(Finish()); return; }
        ShowBeat(false);
    }

    void Back()
    {
        if (beat <= 0) return;
        foreach (var p in beats[beat].panels) { p.shown = false; p.group.alpha = 0f; p.bornAt = -1f; }
        beat--;
        ShowBeat(true);
        Sfx("UI_CUTSCENE_BACK", 0.5f);
    }

    void ShowBeat(bool goingBack)
    {
        var b = beats[beat];
        if (b.page != shownPage) StartCoroutine(TurnTo(b.page, goingBack));
        beatStart = Time.unscaledTime; typed = 0f; lineDoneAt = -1f; holdElapsed = 0f;
        bool continuing = !goingBack && beat > 0 && beats[beat - 1].head == b.head;
        if (!continuing) foreach (var p in b.panels)
        {
            p.shown = true; p.img.texture = p.tex;
            p.bornAt = Time.unscaledTime + (cinema ? p.cutAt : (p == b.panels[0] ? 0.05f : 0.45f));
            if (cinema && p != b.panels[0]) p.group.alpha = 0f;
        }
        bool hasName = !string.IsNullOrEmpty(b.speaker);
        nameText.text = hasName ? (arabic ? ArabicText.Shape(b.speaker) : b.speaker.ToUpperInvariant()) : "";
        nameRule.gameObject.SetActive(hasName);
        lineText.fontStyle = hasName ? FontStyle.Normal : FontStyle.Italic;
        lineText.color = hasName ? UITheme.Text : new Color(UITheme.Text.r, UITheme.Text.g, UITheme.Text.b, 0.82f);
        full = b.text ?? "";
        lineText.text = "";
        firedSfx.Clear();
        var md = MiniJson.Obj(b.shot, "musicDuck");
        duck = md != null ? MiniJson.Num(md, "to", 0.45f) / Mathf.Max(0.01f, musicVol) : 1f;
        UpdateBeds();
    }

    // panels of earlier beats stay on the page, a touch quieter
    void Settle(PanelView p) { p.bornAt = Mathf.Min(p.bornAt, Time.unscaledTime - 5f); }

    IEnumerator TurnTo(int page, bool back)
    {
        var from = shownPage >= 0 ? pages[shownPage] : null;
        var to = pages[page];
        shownPage = page;
        to.gameObject.SetActive(true); to.SetAsLastSibling();
        var cg = to.GetComponent<CanvasGroup>();
        if (from == null)
        {
            // first page: fade up from black
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 1.1f) { black.color = new Color(0f, 0f, 0f, 1f - Ease(t)); cg.alpha = 1f; yield return null; }
            black.color = Color.clear; yield break;
        }
        if (cinema)
        {
            // shots crossfade
            cg.alpha = 0f;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.6f) { cg.alpha = Ease(t); yield return null; }
            cg.alpha = 1f; from.gameObject.SetActive(false); yield break;
        }
        Sfx("UI_CUTSCENE_NEXT", 0.45f);
        float dir = back ? -1f : 1f;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.55f)
        {
            float k = Ease(t);
            from.anchoredPosition = new Vector2(-dir * k * 1900f, 0f); from.localRotation = Quaternion.Euler(0f, 0f, dir * k * 4f);
            to.anchoredPosition = new Vector2(dir * (1f - k) * 1900f, 0f); to.localRotation = Quaternion.Euler(0f, 0f, -dir * (1f - k) * 3f);
            cg.alpha = 1f;
            yield return null;
        }
        from.gameObject.SetActive(false); from.anchoredPosition = Vector2.zero; from.localRotation = Quaternion.identity;
        to.anchoredPosition = Vector2.zero; to.localRotation = Quaternion.identity;
    }

    IEnumerator Finish()
    {
        if (finished) yield break;
        finished = true;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.8f)
        {
            all.alpha = 1f - Ease(t);
            if (music != null) music.volume = musicVol * Controls.MusicVolume * (1f - t);
            yield return null;
        }
        Close();
    }

    void Close()
    {
        finished = true;
        MuteGameAudio(false);
        foreach (var t in textures) if (t != null) Destroy(t);
        var cb = done; done = null;
        Destroy(gameObject);
        if (cb != null) cb();
    }

    void Skip()
    {
        Sfx("UI_CUTSCENE_SKIP", 0.6f);
        StartCoroutine(Finish());
    }

    // ---------------- every frame ----------------

    void Update()
    {
        if (!ready || finished || beat < 0 || beat >= beats.Count) return;
        float now = Time.unscaledTime;
        var b = beats[beat];

        // holding Enter / Space / Cross fast-forwards: quicker typing and shorter waits
        bool fast = !IgnoreInput && (Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter) || Input.GetKey(KeyCode.Space) || Controls.Held(Act.Jump));
        if (lineDoneAt >= 0f) holdElapsed += Time.unscaledDeltaTime * (fast ? 5f : 1f);

        // typing: Arabic reveals whole words so the joined letters stay joined
        if (lineDoneAt < 0f)
        {
            typed += Time.unscaledDeltaTime * typeCps * (fast ? 6f : 1f);
            if (typed >= full.Length) { lineText.text = Shown(full); lineDoneAt = now; }
            else lineText.text = Shown(Partial(full, (int)typed));
        }

        // panels: pop in, then a slow push for the rest of the beat; the lights-on swap in P04
        foreach (var p in b.panels) Animate(p, now, b);
        if (beat > 0) foreach (var p in beats[beat - 1].panels) Animate(p, now, null);

        // sounds
        if (b.line == 0) foreach (var s in MiniJson.Arr(b.shot, "sfx") ?? new List<object>())
        {
            string clip = MiniJson.Str(s, "clip", "");
            if (firedSfx.Contains(clip)) continue;
            bool atEnd = MiniJson.Bool(s, "atLineEnd", false);
            if ((atEnd && lineDoneAt >= 0f) || (!atEnd && now - beatStart >= MiniJson.Num(s, "at", 0f)))
            {
                firedSfx.Add(clip);
                var src = Sfx(Path.GetFileName(clip), MiniJson.Num(s, "volume", 0.8f));
                float fo = MiniJson.Num(s, "fadeOutAfter", 0f);
                if (src != null && fo > 0f) StartCoroutine(FadeOut(src, fo, 1.5f));
            }
        }
        var lo = MiniJson.Obj(b.shot, "lightsOn");
        if (lo != null && b.line == 0 && lineDoneAt >= 0f && !firedSfx.Contains("lights"))
            if (now - lineDoneAt >= MiniJson.Num(lo, "after", 0.6f)) { firedSfx.Add("lights"); StartCoroutine(LightsOn(b, lo)); }

        // music fades in and follows the duck of each beat
        if (music != null)
        {
            var mus = MiniJson.Obj(data, "music");
            float fadeIn = Mathf.Clamp01((now - beatStartFirst) / Mathf.Max(0.1f, MiniJson.Num(mus, "fadeIn", 3f)));
            float want = musicVol * Controls.MusicVolume * fadeIn * duck;
            music.volume = Mathf.MoveTowards(music.volume, want, Time.unscaledDeltaTime * 0.6f);
        }

        // input
        bool next = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)
                    || Input.GetKeyDown(KeyCode.RightArrow) || Input.GetMouseButtonDown(0) || Controls.PadPressed(Act.Jump);
        bool back = Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.LeftArrow);
        bool skipHeld = !IgnoreInput && (Input.GetKey(KeyCode.Escape) || Pad.Held(Pad.Current.combo) || Controls.Held(Act.Pause));
        if (now - beatStartFirst < 0.25f || IgnoreInput) { next = back = false; skipHeld = false; }
        holdSkip = skipHeld ? holdSkip + Time.unscaledDeltaTime : Mathf.Max(0f, holdSkip - Time.unscaledDeltaTime * 3f);
        float need = MiniJson.Num(MiniJson.Obj(data, "player"), "holdToSkipSeconds", 0.8f);
        skipRing.fillAmount = Mathf.Clamp01(holdSkip / need);
        if (holdSkip >= need) { Skip(); return; }
        if (next)
        {
            if (lineDoneAt < 0f) { typed = full.Length; }
            else
            {
                Sfx("UI_CUTSCENE_NEXT", 0.4f);
                Next();
            }
            return;
        }
        if (back) { Back(); return; }
        // auto-advance
        if (lineDoneAt >= 0f && holdElapsed >= b.hold) Next();
    }

    float beatStartFirst = -1f;
    void LateUpdate() { if (ready && beatStartFirst < 0f) beatStartFirst = Time.unscaledTime; }

    void Animate(PanelView p, float now, Beat current)
    {
        if (!p.shown || p.bornAt < 0f) return;
        float age = now - p.bornAt;
        if (age < 0f) { p.group.alpha = 0f; return; }
        float pop = Ease(Mathf.Clamp01(age / (cinema ? 0.25f : 0.35f)));
        p.group.alpha = pop;
        if (!cinema) p.rt.localScale = Vector3.one * Mathf.Lerp(0.965f, 1f, pop);
        // push-in inside the frame (cover-fit crop, zooming slowly)
        if (p.img.texture == null) return;
        var r = p.rt.rect; float panelAspect = Mathf.Max(0.01f, r.width) / Mathf.Max(0.01f, r.height);
        float texAspect = (float)p.img.texture.width / Mathf.Max(1, p.img.texture.height);
        float zoom = Mathf.Lerp(p.pushFrom, p.pushTo, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 9f)));
        float w = 1f, h = 1f;
        if (texAspect > panelAspect) w = panelAspect / texAspect; else h = texAspect / panelAspect;
        w /= zoom; h /= zoom;
        p.img.uvRect = new Rect(0.5f - w * 0.5f, 0.5f - h * 0.5f, w, h);
        p.img.color = current == null && !cinema ? new Color(0.93f, 0.93f, 0.93f) : Color.white;
    }

    IEnumerator LightsOn(Beat b, object lo)
    {
        var p = b.panels.Find(x => x.alt != null);
        if (p == null) yield break;
        int flickers = (int)MiniJson.Num(lo, "flickers", 2);
        for (int i = 0; i < flickers; i++)
        {
            p.img.texture = p.alt; yield return new WaitForSecondsRealtime(0.06f);
            p.img.texture = p.tex; yield return new WaitForSecondsRealtime(0.08f);
        }
        p.img.texture = p.alt;
        var s = MiniJson.Obj(lo, "sfx");
        if (s != null) Sfx(Path.GetFileName(MiniJson.Str(s, "clip", "")), MiniJson.Num(s, "volume", 0.35f));
    }

    // ---------------- text ----------------

    string Shown(string s) { return arabic ? ArabicText.Shape(s) : s; }

    string Partial(string s, int chars)
    {
        if (!arabic) return s.Substring(0, Mathf.Clamp(chars, 0, s.Length));
        int cut = s.LastIndexOf(' ', Mathf.Clamp(chars, 0, s.Length - 1));
        return cut > 0 ? s.Substring(0, cut) : "";
    }

    List<string> Captions()
    {
        var list = new List<string>();
        string file = Path.Combine(dir, arabic ? "text_ar.txt" : "text_en.txt");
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

    // ---------------- audio ----------------

    AudioSource Source(string resPath, bool loop)
    {
        if (string.IsNullOrEmpty(resPath)) return null;
        var clip = Resources.Load<AudioClip>(resPath);
        if (clip == null) { Debug.LogWarning("[LastStop] Cutscene sound missing: " + resPath); return null; }
        var s = gameObject.AddComponent<AudioSource>();
        s.clip = clip; s.loop = loop; s.playOnAwake = false; s.spatialBlend = 0f; s.ignoreListenerPause = true;
        return s;
    }

    AudioSource Sfx(string name, float volume)
    {
        string clip = Path.GetFileNameWithoutExtension(name);
        string folder = MiniJson.Str(data, "audioFolder", "CutsceneAudio/CS1");
        var s = Resources.Load<AudioClip>(folder + "/" + clip) != null ? Source(folder + "/" + clip, false) : Source("CutsceneAudio/CS1/" + clip, false);
        if (s == null) return null;
        s.volume = volume * Controls.SfxVolume; s.Play();
        sfx.Add(s);
        Destroy(s, s.clip.length + 0.2f);
        return s;
    }

    IEnumerator FadeOut(AudioSource s, float after, float over)
    {
        yield return new WaitForSecondsRealtime(after);
        float v = s != null ? s.volume : 0f;
        for (float t = 0f; t < 1f && s != null; t += Time.unscaledDeltaTime / over) { s.volume = v * (1f - t); yield return null; }
    }

    void UpdateBeds()
    {
        foreach (var bd in MiniJson.Arr(data, "beds") ?? new List<object>())
        {
            int from = beats.FindIndex(x => x.id == MiniJson.Str(bd, "fromShot")), to = beats.FindIndex(x => x.id == MiniJson.Str(bd, "toShot"));
            bool on = beat >= from && beat <= to;
            string clip = MiniJson.Str(bd, "clip", "");
            var src = beds.Find(x => x != null && x.clip != null && clip.EndsWith(x.clip.name));
            if (on && src == null) { src = Source(clip, true); if (src != null) { src.volume = MiniJson.Num(bd, "volume", 0.12f) * Controls.SfxVolume; src.Play(); beds.Add(src); } }
            if (!on && src != null) { StartCoroutine(FadeOut(src, 0f, MiniJson.Num(bd, "fade", 1f))); beds.Remove(src); }
        }
    }

    // the game's own music and ambience go quiet while the story plays
    void MuteGameAudio(bool mute)
    {
        if (Ambience.I == null) return;
        if (mute)
        {
            foreach (var s in Ambience.I.GetComponents<AudioSource>()) { muted[s] = s.volume; s.volume = 0f; }
            Ambience.I.enabled = false;
        }
        else
        {
            Ambience.I.enabled = true;
            foreach (var kv in muted) if (kv.Key != null) kv.Key.volume = kv.Value;
            muted.Clear();
        }
    }

    // ---------------- helpers ----------------

    Texture2D LoadTex(string file)
    {
        if (string.IsNullOrEmpty(file)) return null;
        string path = Path.Combine(dir, file);
        if (!File.Exists(path)) { Debug.LogWarning("[LastStop] Manga panel missing: " + path); return null; }
        var t = new Texture2D(2, 2, TextureFormat.RGB24, false);
        t.LoadImage(File.ReadAllBytes(path)); t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear;
        textures.Add(t);
        return t;
    }

    static float Ease(float t) { t = Mathf.Clamp01(t); return 1f - Mathf.Pow(1f - t, 3f); }

    static Font UiFont() { var ga = GameAssets.I; return ga != null && ga.uiFont != null ? ga.uiFont : UnityEngine.Font.CreateDynamicFontFromOSFont("Arial", 32); }

    static Image Fill(Transform parent, string name, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
        var i = go.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
    }

    static Text Txt(Transform parent, string s, int size, Color c, TextAnchor a, Font f)
    {
        var go = new GameObject("Text", typeof(RectTransform)); go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>(); t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.font = f; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    static void Stretch(RectTransform r, float left, float right, float bottom, float top)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(left, bottom); r.offsetMax = new Vector2(-right, -top);
    }

    static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(anchor.x, anchor.y == 1f ? 0.5f : anchor.y);
        r.anchoredPosition = pos; r.sizeDelta = size;
    }

    static Sprite circle;
    static Sprite Circle()
    {
        if (circle != null) return circle;
        int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude;
            float a = Mathf.Clamp01(n / 2f - d) * Mathf.Clamp01(d - (n / 2f - 7f));
            t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        t.Apply();
        circle = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        return circle;
    }
}
