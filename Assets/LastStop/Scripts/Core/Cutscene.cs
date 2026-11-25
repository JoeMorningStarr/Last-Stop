using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// Plays a story cutscene, then calls back: a video (<name>.mp4) if there is one, otherwise the pictures and
// text in the folder <name>/ (see StorySlides.cs).
// Names: ch0_start, ch0_end, chN_start, chN_boss, chN_win (boss beaten), chN_end (the story goes on),
//        lose_boss1..3 (killed by that chapter's boss), lose_enemy (killed by his men).
// Old note: Plays a cutscene video full screen if the file exists, then calls back. Missing videos are skipped silently,
// so the game works before all the videos are made.
// Put the videos in  Assets/StreamingAssets/Cutscenes/  as .mp4, named:
//   ch0_start, ch0_end, ch1_start, ch1_boss, ch1_end, ch2_start, ch2_boss, ch2_end, ch3_start, ch3_boss, ch3_end,
//   lose_1, lose_2, lose_3   (one of the lose videos is picked at random)
// The game is frozen while a video plays. Space, Enter, Esc, Cross or Options skips it.
public class Cutscene : MonoBehaviour
{
    // switched off for now: every cutscene is skipped (set to true to bring them back)
    public static bool Enabled = false;
    // cutscenes already rebuilt to the approved story play even while the rest stay off
    static readonly System.Collections.Generic.HashSet<string> Ready = new System.Collections.Generic.HashSet<string> { "ch0_start", "ch1_start", "ch2_start", "ch3_start", "ch3_end" };   // each chapter opens with its story scene
    public static bool Playing { get; private set; }
    public static void ResetState() { Playing = false; }
    void OnDestroy() { if (!finished) { Playing = false; if (rt != null) rt.Release(); } }
    static Cutscene inst;

    VideoPlayer vp; RawImage screen; GameObject canvasGo; Text skipText; RenderTexture rt;
    System.Action done; float startedAt; bool finished;

    public static string PathFor(string name)
    {
        return Path.Combine(Application.streamingAssetsPath, "Cutscenes", name + ".mp4");
    }

    public static bool Exists(string name) { return File.Exists(PathFor(name)) || StorySlides.Exists(name); }

    // Picks one of several numbered variants that exist (lose_1, lose_2, ...); null when none exist.
    public static string PickVariant(string prefix, int max)
    {
        var found = new System.Collections.Generic.List<string>();
        for (int i = 1; i <= max; i++) if (Exists(prefix + i)) found.Add(prefix + i);
        return found.Count > 0 ? found[Random.Range(0, found.Count)] : null;
    }

    public static void Play(string name, System.Action onDone)
    {
        if (CutsceneStudio.Active) { if (onDone != null) onDone(); return; }   // the panel studio is rendering
        if ((!Enabled && !Ready.Contains(name ?? "")) || string.IsNullOrEmpty(name) || !Exists(name) || Playing) { if (onDone != null) onDone(); return; }
        if (StoryPages.Has(StorySlides.FolderFor(name)))
        {
            // the colour-manga story pages (CS1 intro)
            Playing = true;
            StoryPages.Play(StorySlides.FolderFor(name), () => { Playing = false; if (onDone != null) onDone(); });
            return;
        }
        if (!File.Exists(PathFor(name)))
        {
            // no video: the picture-and-text version (StorySlides)
            Playing = true;
            StorySlides.Play(name, () => { Playing = false; if (onDone != null) onDone(); });
            return;
        }
        var go = new GameObject("Cutscene");
        inst = go.AddComponent<Cutscene>();
        inst.Begin(PathFor(name), onDone);
    }

    void Begin(string path, System.Action onDone)
    {
        done = onDone; Playing = true; startedAt = Time.unscaledTime;
        canvasGo = new GameObject("CutsceneCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1000;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f);
        var bg = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
        bg.transform.SetParent(canvasGo.transform, false); bg.color = Color.black;
        Stretch(bg.rectTransform);
        screen = new GameObject("Video", typeof(RectTransform)).AddComponent<RawImage>();
        screen.transform.SetParent(canvasGo.transform, false);
        Stretch(screen.rectTransform);
        screen.color = new Color(1f, 1f, 1f, 0f);
        var fit = screen.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = 16f / 9f;

        skipText = new GameObject("Skip", typeof(RectTransform)).AddComponent<Text>();
        skipText.transform.SetParent(canvasGo.transform, false);
        var srt = skipText.rectTransform; srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(1f, 0f);
        srt.anchoredPosition = new Vector2(-30f, 24f); srt.sizeDelta = new Vector2(700f, 40f);
        var ga = GameAssets.I;
        skipText.font = ga != null && ga.uiFont != null ? ga.uiFont : Font.CreateDynamicFontFromOSFont("Arial", 24);
        skipText.fontSize = 22; skipText.alignment = TextAnchor.MiddleRight; skipText.color = new Color(1f, 1f, 1f, 0.6f);
        skipText.text = Loc.T("SPACE / Cross to skip");

        vp = gameObject.AddComponent<VideoPlayer>();
        vp.playOnAwake = false; vp.source = VideoSource.Url; vp.url = path;
        vp.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.audioOutputMode = VideoAudioOutputMode.Direct;
        vp.isLooping = false;
        vp.prepareCompleted += OnPrepared;
        vp.loopPointReached += p => Finish();
        vp.errorReceived += (p, msg) => { Debug.LogWarning("[LastStop] Cutscene error: " + msg); Finish(); };
        vp.Prepare();
    }

    static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

    void OnPrepared(VideoPlayer p)
    {
        int w = (int)Mathf.Max(16, p.width), h = (int)Mathf.Max(16, p.height);
        rt = new RenderTexture(w, h, 0);
        p.targetTexture = rt;
        screen.texture = rt; screen.color = Color.white;
        var fit = screen.GetComponent<AspectRatioFitter>(); if (fit != null) fit.aspectRatio = (float)w / h;
        for (ushort i = 0; i < p.audioTrackCount; i++) p.SetDirectAudioVolume(i, Mathf.Clamp01(Controls.MusicVolume * 0.4f + Controls.SfxVolume * 0.6f));
        p.Play();
    }

    void Update()
    {
        if (finished) return;
        if (Time.unscaledTime - startedAt < 0.4f) return; // don't skip with the same press that started it
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape)
            || Controls.PadPressed(Act.Jump) || Controls.PadPressed(Act.Pause))
            Finish();
        // a video that never manages to start (codec problem) does not block the game
        if (vp != null && !vp.isPrepared && Time.unscaledTime - startedAt > 8f) Finish();
    }

    void Finish()
    {
        if (finished) return;
        finished = true; Playing = false;
        if (vp != null) vp.Stop();
        if (rt != null) rt.Release();
        var cb = done; done = null;
        Destroy(gameObject);
        if (cb != null) cb();
    }
}
