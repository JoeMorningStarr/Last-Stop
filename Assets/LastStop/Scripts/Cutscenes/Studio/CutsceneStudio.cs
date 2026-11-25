using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// CUTSCENE PANEL STUDIO (dev tool). Does nothing unless the game is started with:
//   -cutsceneStudio cast       -studioOut <folder>   a labelled line-up of every character model (casting)
//   -cutsceneStudio ch0_start  -studioOut <folder>   stages and renders the story panels of that cutscene
// It reads StreamingAssets/Cutscenes/<name>/shots.json (cameras, actors, poses, props, lights) and writes, per shot,
// NN_bg.png (the set; foreground actors only cast shadows) and NN_fg.png (the foreground actors on transparency).
// The cinematic player (CinematicSlides) shows the two layers with drift and parallax.
public class CutsceneStudio : MonoBehaviour
{
    public static bool Active { get; private set; }
    static string mode, outDir;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-cutsceneStudio");
        if (i < 0 || i + 1 >= args.Length || Active) return;
        mode = args[i + 1];
        int o = Array.IndexOf(args, "-studioOut");
        outDir = o >= 0 && o + 1 < args.Length ? args[o + 1] : Path.Combine(Application.persistentDataPath, "CutsceneStudio");
        Directory.CreateDirectory(outDir);
        Active = true;
        var go = new GameObject("CutsceneStudio"); DontDestroyOnLoad(go); go.AddComponent<CutsceneStudio>();
    }

    readonly List<string> log = new List<string>();
    void Log(string s) { log.Add(s); Debug.Log("[Studio] " + s); File.WriteAllLines(Path.Combine(outDir, "render_log.txt"), log); }

    IEnumerator Start()
    {
        Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception) log.Add("ERROR: " + m.Split('\n')[0]); };
        float t0 = 0f;
        while (GameManager.I == null && t0 < 30f) { t0 += Time.unscaledDeltaTime; yield return null; }
        yield return new WaitForSecondsRealtime(1f);
        if (mode == "cast") yield return CastSheet();
        else if (mode == "survey") yield return Survey();
        else yield return RenderCutscene(mode);
        Log("DONE");
        yield return new WaitForSecondsRealtime(0.3f);
        Application.Quit();
    }

    // ============================================================ models

    struct Candidate { public string id; public GameObject model; public Material skin; }

    static List<Candidate> Candidates()
    {
        var ga = GameAssets.I; var l = new List<Candidate>();
        if (ga == null) return l;
        void Add(string id, GameObject m, Material s) { if (m != null) l.Add(new Candidate { id = id, model = m, skin = s }); }
        Add("Player", ga.playerModel, ga.playerMat);
        Add("Player2", ga.player2Model, ga.player2Mat);
        Add("EnemyBasic", ga.basicModel, ga.basicMat);
        Add("EnemyFast", ga.fastModel, ga.fastMat);
        Add("EnemyHeavy", ga.heavyModel, ga.heavyMat);
        Add("MarketBoss", ga.bossModel, ga.bossMat);
        Add("WorkshopBoss", ga.workshopBossModel, ga.workshopBossMat);
        Add("FinalBoss", ga.finalBossModel, ga.finalBossMat);
        if (ga.npcModels != null)
            foreach (var m in ga.npcModels)
                if (m != null) Add("NPC:" + m.name.Replace("NPC_", "").Split('@')[0], m, null);
        return l;
    }

    static Candidate Find(string id)
    {
        foreach (var c in Candidates()) if (c.id == id) return c;
        return default(Candidate);
    }

    // A posed, frozen character (no gameplay components). Bones are read before the animator is switched off.
    class Actor
    {
        public string name; public GameObject root; public Animator anim; public Renderer[] renderers;
        public Transform Bone(HumanBodyBones b) { return anim != null && anim.isHuman ? anim.GetBoneTransform(b) : null; }
    }

    Actor MakeActor(string name, Candidate c, Vector3 pos, float yaw, float height, string state, float freezeAt, Transform parent)
    {
        var a = new Actor { name = name };
        a.root = new GameObject("Actor_" + name);
        a.root.transform.SetParent(parent, false);
        a.root.transform.position = pos; a.root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (c.model == null) { Log("missing model for " + name); return a; }
        var m = Instantiate(c.model, a.root.transform);
        m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.identity;
        a.renderers = m.GetComponentsInChildren<Renderer>();
        foreach (var r in a.renderers)
        {
            if (c.skin != null) { var mats = new Material[r.sharedMaterials.Length]; for (int i = 0; i < mats.Length; i++) mats[i] = c.skin; r.sharedMaterials = mats; }
            var smr = r as SkinnedMeshRenderer; if (smr != null) smr.updateWhenOffscreen = true;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.gameObject.layer = ActorLayer;
        }
        // scale like Fighter.Spawn: from the model's bounds as imported, before any pose
        Bounds b0 = Bounds(a.renderers);
        if (b0.size.y > 0.01f) m.transform.localScale *= height / b0.size.y;
        a.anim = m.GetComponent<Animator>(); if (a.anim == null) a.anim = m.AddComponent<Animator>();
        a.anim.runtimeAnimatorController = GameAssets.I.fighterController;
        a.anim.applyRootMotion = false; a.anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        Pose(a, state, freezeAt);
        // feet on the ground: lowest foot bone, else the posed bounds
        var lf = a.Bone(HumanBodyBones.LeftToes) ?? a.Bone(HumanBodyBones.LeftFoot);
        var rf = a.Bone(HumanBodyBones.RightToes) ?? a.Bone(HumanBodyBones.RightFoot);
        float feet = lf != null && rf != null ? Mathf.Min(lf.position.y, rf.position.y) - 0.03f : Bounds(a.renderers).min.y;
        m.transform.position += Vector3.up * (pos.y - feet);
        return a;
    }

    float RestHeight(Actor a, string state, float freezeAt)
    {
        Pose(a, "Idle", 0f);
        float h = Bounds(a.renderers).size.y;
        Pose(a, state, freezeAt);
        return Mathf.Max(0.1f, h);
    }

    // Feet on the ground for standing poses; seated poses (SitTalk) rest their hips at chair height instead.
    static float FeetY(Actor a, Bounds b) { return b.min.y; }

    static void Pose(Actor a, string state, float t)
    {
        if (a.anim == null) return;
        a.anim.enabled = true;
        int h = Animator.StringToHash(state);
        if (!a.anim.HasState(0, h)) h = Animator.StringToHash("Idle");
        a.anim.Play(h, 0, t);
        a.anim.speed = 1f;
        a.anim.Update(0f);
        a.anim.speed = 0f;
    }

    static void Freeze(Actor a) { if (a.anim != null) a.anim.enabled = false; }

    static Bounds Bounds(Renderer[] rs)
    {
        if (rs == null || rs.Length == 0) return new Bounds();
        Bounds b = rs[0].bounds; for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    // Analytic two-bone IK in world space: bend the middle joint to the right distance, then aim the chain.
    static void TwoBoneIK(Transform a, Transform b, Transform c, Vector3 target)
    {
        if (a == null || b == null || c == null) return;
        float lab = (b.position - a.position).magnitude, lbc = (c.position - b.position).magnitude;
        float lat = Mathf.Clamp((target - a.position).magnitude, 0.02f, lab + lbc - 0.002f);
        float want = Mathf.Acos(Mathf.Clamp((lab * lab + lbc * lbc - lat * lat) / (2f * lab * lbc), -1f, 1f)) * Mathf.Rad2Deg;
        float now = Vector3.Angle(a.position - b.position, c.position - b.position);
        Vector3 axis = Vector3.Cross(c.position - a.position, b.position - a.position);
        if (axis.sqrMagnitude < 1e-6f) axis = a.right;
        axis.Normalize();
        Quaternion before = b.rotation;
        b.rotation = Quaternion.AngleAxis(want - now, axis) * before;
        if (Mathf.Abs((c.position - a.position).magnitude - lat) > 0.01f)
            b.rotation = Quaternion.AngleAxis(now - want, axis) * before;
        a.rotation = Quaternion.FromToRotation(c.position - a.position, target - a.position) * a.rotation;
    }

    static void HandIK(Actor a, bool left, Vector3 target)
    {
        if (left) TwoBoneIK(a.Bone(HumanBodyBones.LeftUpperArm), a.Bone(HumanBodyBones.LeftLowerArm), a.Bone(HumanBodyBones.LeftHand), target);
        else TwoBoneIK(a.Bone(HumanBodyBones.RightUpperArm), a.Bone(HumanBodyBones.RightLowerArm), a.Bone(HumanBodyBones.RightHand), target);
    }

    // ============================================================ rendering

    Camera cam; Light studioSun;
    const int ActorLayer = 31;   // unused by the game; lets a fill light reach only the characters

    Camera StudioCamera()
    {
        if (cam != null) return cam;
        var go = new GameObject("StudioCamera");
        DontDestroyOnLoad(go);
        cam = go.AddComponent<Camera>();
        cam.enabled = false;
        cam.nearClipPlane = 0.05f; cam.farClipPlane = 400f;
        cam.allowHDR = false; cam.allowMSAA = true;
        return cam;
    }

    Texture2D Render(int w, int h, Color clear, bool keepAlpha)
    {
        var c = StudioCamera();
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        c.targetTexture = rt; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = clear;
        c.Render();
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = prev; c.targetTexture = null; rt.Release(); Destroy(rt);
        if (!keepAlpha)
        {
            var px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i++) px[i].a = 255;
            tex.SetPixels32(px); tex.Apply();
        }
        return tex;
    }

    void Save(Texture2D tex, string file)
    {
        File.WriteAllBytes(Path.Combine(outDir, file), tex.EncodeToPNG());
        Log("saved " + file + "  " + tex.width + "x" + tex.height);
        Destroy(tex);
    }

    // Soft focus without post-processing: shrink to a quarter and blow it back up, twice.
    static Texture2D Blur(Texture2D src)
    {
        int w = src.width, h = src.height;
        RenderTexture a = RenderTexture.GetTemporary(w / 4, h / 4, 0), b = RenderTexture.GetTemporary(w / 8, h / 8, 0), full = RenderTexture.GetTemporary(w, h, 0);
        a.filterMode = b.filterMode = FilterMode.Bilinear;
        Graphics.Blit(src, a); Graphics.Blit(a, b); Graphics.Blit(b, a); Graphics.Blit(a, full);
        var prev = RenderTexture.active; RenderTexture.active = full;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(a); RenderTexture.ReleaseTemporary(b); RenderTexture.ReleaseTemporary(full);
        Destroy(src);
        return tex;
    }

    // ============================================================ world-space text and pictures

    static Font ArFont() { var ga = GameAssets.I; return ga != null && ga.uiFont != null ? ga.uiFont : Font.CreateDynamicFontFromOSFont("Arial", 32); }

    static Canvas Board(string name, Transform parent, Vector3 pos, Vector2 size, Quaternion rot, int px = 200)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = size * px; rt.localScale = Vector3.one / px;
        rt.position = pos; rt.rotation = rot;
        return cv;
    }

    static Image Fill(Transform parent, Color c, Vector2 aMin, Vector2 aMax)
    {
        var go = new GameObject("Fill", typeof(RectTransform)); go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>(); img.color = c;
        var r = img.rectTransform; r.anchorMin = aMin; r.anchorMax = aMax; r.offsetMin = r.offsetMax = Vector2.zero;
        return img;
    }

    static Text Words(Transform parent, string s, Color c, Vector2 aMin, Vector2 aMax, Font f, FontStyle style = FontStyle.Bold)
    {
        var go = new GameObject("Text", typeof(RectTransform)); go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>(); t.font = f; t.color = c; t.alignment = TextAnchor.MiddleCenter; t.fontStyle = style;
        t.resizeTextForBestFit = true; t.resizeTextMinSize = 4; t.resizeTextMaxSize = 400; t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.text = s;
        var r = t.rectTransform; r.anchorMin = aMin; r.anchorMax = aMax; r.offsetMin = r.offsetMax = Vector2.zero;
        return t;
    }

    static Texture2D Gradient(Color bottom, Color top)
    {
        var t = new Texture2D(2, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 256; y++) { var c = Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, y / 255f)); t.SetPixel(0, y, c); t.SetPixel(1, y, c); }
        t.Apply(); return t;
    }

    static Texture2D Disc(Color c)
    {
        int n = 128; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float d = new Vector2(x - n / 2f, y - n / 2f).magnitude / (n / 2f);
            float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.25f, 1f, d)) + (d < 0.25f ? 1f : 0f);
            t.SetPixel(x, y, new Color(c.r, c.g, c.b, Mathf.Clamp01(a)));
        }
        t.Apply(); return t;
    }

    static void Picture(Transform parent, Texture2D tex, Vector3 pos, Vector2 size, Color tint)
    {
        var cv = Board("Picture", parent, pos, size, Quaternion.identity, 20);
        var go = new GameObject("Raw", typeof(RectTransform)); go.transform.SetParent(cv.transform, false);
        var raw = go.AddComponent<RawImage>(); raw.texture = tex; raw.color = tint;
        var r = raw.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
    }

    // ============================================================ casting sheet

    IEnumerator CastSheet()
    {
        var root = new GameObject("CastRoom").transform;
        Vector3 O = new Vector3(2000f, 0f, 0f);
        var cands = Candidates();
        Kit.Begin(root, 3);
        Kit.Box(O + new Vector3(cands.Count * 0.9f, -0.05f, 2f), new Vector3(cands.Count * 2f + 6f, 0.1f, 10f), "concrete", 4f);
        Kit.Box(O + new Vector3(cands.Count * 0.9f, 3f, 3f), new Vector3(cands.Count * 2f + 6f, 6f, 0.2f), "concrete", 4f);
        var key = new GameObject("Key").AddComponent<Light>(); key.type = LightType.Directional; key.intensity = 1.1f; key.color = Color.white;
        key.transform.SetParent(root, false); key.transform.rotation = Quaternion.Euler(30f, 20f, 0f);
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f); RenderSettings.fog = false;
        foreach (var l in FindObjectsOfType<Light>()) if (l != key) l.enabled = false;

        // groups of 7, front and three-quarter, so faces can be judged
        for (int g = 0; g * 7 < cands.Count; g++)
            for (int row = 0; row < 2; row++)
            {
                float x = 0f;
                var made = new List<Actor>(); var labels = new List<GameObject>();
                for (int i = g * 7; i < Mathf.Min(cands.Count, g * 7 + 7); i++)
                {
                    var a = MakeActor(cands[i].id, cands[i], O + new Vector3(x, 0f, 0f), row == 0 ? 180f : 215f, 1.8f, "IdleRelaxed", 0.1f, root);
                    Freeze(a); made.Add(a);
                    var bb = Bounds(a.renderers);
                    if (row == 0) Log(cands[i].id + ": renderers " + (a.renderers == null ? 0 : a.renderers.Length) + ", bounds " + bb.size.ToString("F2") + " at " + bb.center.ToString("F1"));
                    var cv = Board("Label", root, O + new Vector3(x, 0.12f, -0.6f), new Vector2(1.3f, 0.22f), Quaternion.identity);
                    Fill(cv.transform, new Color(0.1f, 0.1f, 0.12f), Vector2.zero, Vector2.one);
                    Words(cv.transform, cands[i].id, Color.white, Vector2.zero, Vector2.one, ArFont(), FontStyle.Normal);
                    labels.Add(cv.gameObject);
                    x += 1.5f;
                }
                yield return null;
                var c = StudioCamera();
                c.fieldOfView = 24f;
                c.transform.position = O + new Vector3((x - 1.5f) * 0.5f, 1.05f, -13f);
                c.transform.rotation = Quaternion.LookRotation(Vector3.forward);
                Save(Render(2400, 1000, new Color(0.3f, 0.3f, 0.32f), false), "cast_" + (g + 1) + (row == 0 ? "_front.png" : "_three_quarter.png"));
                foreach (var a in made) Destroy(a.root);
                foreach (var l in labels) Destroy(l);
                yield return null;
            }
        Log("candidates: " + string.Join(", ", cands.Select(c => c.id)));
    }

    // ============================================================ cutscene panels

    object data;
    Transform shotRoot, vistaRoot;
    Light sun; Color sunColor0; float sunI0; Quaternion sunRot0;
    AmbientMode amb0; Color ambLight0; Color fog0; bool fogOn0;
    readonly List<Light> practicalLights = new List<Light>();
    readonly List<Renderer> bulbs = new List<Renderer>();
    Material bulbOn, bulbOff;
    readonly Dictionary<string, Actor> actors = new Dictionary<string, Actor>();
    readonly List<GameObject> fgProps = new List<GameObject>();
    static readonly Vector3 VistaO = new Vector3(500f, 0f, 0f);

    // Sets: which level a shot is staged in. The vista (P01) is built far away inside whichever level is loaded.
    static int ChapterOf(string set)
    {
        switch (set) { case "MARKET": return 1; case "WORKSHOP": return 2; case "STATION": return 3; default: return 0; }
    }

    int loadedChapter = -1;

    // Load a level (0 training gym, 1 market, 2 workshop, 3 station) and take it over for staging.
    IEnumerator LoadSet(int chapter)
    {
        if (chapter == loadedChapter) yield break;
        var oldGm = GameManager.I;
        if (chapter == 0) GameManager.I.StartTraining(); else GameManager.I.StartChapter(chapter);
        float t = 0f;
        yield return new WaitForSecondsRealtime(1f);
        while ((GameManager.I == null || GameManager.I == oldGm || GameManager.I.Player == null) && t < 60f) { t += Time.unscaledDeltaTime; yield return null; }
        yield return new WaitForSecondsRealtime(2.5f);
        sun = null; practicalLights.Clear(); bulbs.Clear(); fgPropsVista.Clear(); skyRoot = null;
        TakeOver();
        loadedChapter = chapter;
        Log("loaded chapter " + chapter);
        yield return null;
    }

    // Top views and a few angles of every level, with a 5 m grid, for staging new shots.
    IEnumerator Survey()
    {
        data = MiniJson.Parse("{\"lightingPresets\":{}}");
        Controls.Language = 0;
        foreach (int ch in new[] { 1, 2, 3 })
        {
            yield return LoadSet(ch);
            var grid = new GameObject("SurveyGrid").transform;
            for (int x = -10; x <= 100; x += 5)
            {
                var cv = Board("gx", grid, new Vector3(x, 0.08f, 12f), new Vector2(0.08f, 60f), Quaternion.Euler(90f, 0f, 0f), 50);
                Fill(cv.transform, x % 10 == 0 ? new Color(1f, 0.2f, 0.2f, 0.8f) : new Color(1f, 1f, 1f, 0.5f), Vector2.zero, Vector2.one);
                if (x % 10 == 0) { var lb = Board("lx", grid, new Vector3(x + 0.8f, 0.1f, -13f), new Vector2(3f, 1.4f), Quaternion.Euler(90f, 0f, 0f), 60); Words(lb.transform, x.ToString(), Color.yellow, Vector2.zero, Vector2.one, ArFont()); }
            }
            for (int z = -15; z <= 40; z += 5)
            {
                var cv = Board("gz", grid, new Vector3(45f, 0.08f, z), new Vector2(110f, 0.08f), Quaternion.Euler(90f, 0f, 0f), 50);
                Fill(cv.transform, z % 10 == 0 ? new Color(1f, 0.2f, 0.2f, 0.8f) : new Color(1f, 1f, 1f, 0.5f), Vector2.zero, Vector2.one);
                if (z % 10 == 0) { var lb = Board("lz", grid, new Vector3(-8f, 0.1f, z + 0.7f), new Vector2(3f, 1.4f), Quaternion.Euler(90f, 0f, 0f), 60); Words(lb.transform, z.ToString(), Color.cyan, Vector2.zero, Vector2.one, ArFont()); }
            }
            var c = StudioCamera();
            c.orthographic = true; c.orthographicSize = 30f;
            c.transform.position = new Vector3(45f, 80f, 12f); c.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            c.farClipPlane = 200f;
            sun.enabled = true; sun.intensity = 1.1f; sun.transform.rotation = Quaternion.Euler(60f, 30f, 0f);
            RenderSettings.fog = false;
            Save(Render(3200, 1750, Color.black, false), "survey_ch" + ch + "_top.png");
            c.orthographic = false; c.farClipPlane = 400f;
            Destroy(grid.gameObject);
            Lighting("level");
            Vector3[,] views = { { new Vector3(81f, 6f, 8f), new Vector3(81f, 1.5f, 28f) }, { new Vector3(44f, 5f, -12f), new Vector3(44f, 1.5f, 5f) },
                                 { new Vector3(9f, 5f, -10f), new Vector3(9f, 1.5f, 6f) }, { new Vector3(35f, 4f, 2f), new Vector3(35f, 2f, 16f) } };
            for (int v = 0; v < views.GetLength(0); v++)
            {
                c.fieldOfView = 55f; c.transform.position = views[v, 0]; c.transform.rotation = Quaternion.LookRotation(views[v, 1] - views[v, 0]);
                Save(Render(1600, 900, RenderSettings.fogColor, false), "survey_ch" + ch + "_view" + (v + 1) + ".png");
            }
        }
    }

    IEnumerator RenderCutscene(string name)
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Cutscenes", name, "shots.json");
        if (!File.Exists(path)) { Log("no shots.json at " + path); yield break; }
        data = MiniJson.Parse(File.ReadAllText(path));
        if (data == null) { Log("shots.json did not parse"); yield break; }

        Controls.Language = 0;

        var render = MiniJson.Obj(data, "render");
        int W = (int)MiniJson.Num(render, "width", 2560), H = (int)MiniJson.Num(render, "height", 1072);
        float over = MiniJson.Num(render, "overscan", 1.12f);
        int RW = Mathf.RoundToInt(W * over), RH = Mathf.RoundToInt(H * over);

        panels = MiniJson.Str(MiniJson.Obj(data, "player"), "style") == "panels";
        var shots = MiniJson.Arr(data, "shots");
        string only = Environment.GetCommandLineArgs().SkipWhile(a => a != "-studioShot").Skip(1).FirstOrDefault();
        // visit the levels in order, staging every shot set in each one
        var order = Enumerable.Range(0, shots.Count).OrderBy(i => ChapterOf(MiniJson.Str(shots[i], "set", "GYM"))).ThenBy(i => i).ToList();
        foreach (int i in order)
        {
            var s = shots[i];
            string id = MiniJson.Str(s, "id", "shot" + i);
            if (only != null && !id.EndsWith(only)) continue;
            yield return LoadSet(ChapterOf(MiniJson.Str(s, "set", "GYM")));
            string nn = MiniJson.Str(s, "file", (i + 1).ToString("00"));
            Log("---- " + id);
            Stage(s);
            yield return null; yield return null;
            Aim(s, over);
            var dof = MiniJson.Obj(MiniJson.Obj(s, "camera"), "depthOfField");
            bool blurFg = dof != null && id.EndsWith("P03");
            if (panels) RenderPanel(nn, RW, RH); else RenderPair(s, nn, RW, RH, blurFg);
            foreach (var kv in actors) if (!kv.Key.StartsWith("extra") && kv.Value.renderers != null) { var bb = Bounds(kv.Value.renderers); Log("  " + kv.Key + " at " + kv.Value.root.transform.position.ToString("F1") + " bounds " + bb.center.ToString("F1") + " size " + bb.size.ToString("F2")); }
            var cu = MiniJson.Obj(s, "closeup");
            if (panels && cu != null) { CloseUp(s, cu); RenderPanel(nn + "_cu", RW, RH); Aim(s, over); }
            // P04: the same frame with every light on
            var lightsOn = MiniJson.Obj(s, "lightsOn");
            if (lightsOn != null)
            {
                SetBulbs(true, 1f); SetPracticals(true);
                foreach (var b in shotBulbs) b.sharedMaterial = bulbOn;
                if (panels) RenderPanel(nn + "b", RW, RH); else RenderPair(s, nn + "b", RW, RH, blurFg);
            }
            Clear();
            yield return null;
        }
    }

    bool panels;

    // Story-panel style: the whole frame in the game's own look, one image per shot.
    void RenderPanel(string nn, int RW, int RH)
    {
        Color clear = RenderSettings.fog ? new Color(RenderSettings.fogColor.r, RenderSettings.fogColor.g, RenderSettings.fogColor.b, 1f) : Color.black;
        Save(Render(RW, RH, clear, false), nn + ".png");
    }

    // A face close-up of one actor: camera in front of the head, slightly off-axis.
    void CloseUp(object s, object cu)
    {
        Actor a; if (!actors.TryGetValue(MiniJson.Str(cu, "actor", ""), out a)) { Log("close-up actor missing"); return; }
        var head = a.Bone(HumanBodyBones.Head) ?? a.root.transform;
        Vector3 face = head.position + Vector3.up * MiniJson.Num(cu, "up", 0.05f);
        Vector3 fwd = Quaternion.Euler(0f, MiniJson.Num(cu, "yawOffset", 15f), 0f) * a.root.transform.forward;
        var c = StudioCamera();
        c.transform.position = face + fwd * MiniJson.Num(cu, "dist", 0.9f) + Vector3.up * MiniJson.Num(cu, "camUp", 0.04f);
        c.transform.rotation = Quaternion.LookRotation(face + Vector3.down * 0.02f - c.transform.position);
        c.fieldOfView = MiniJson.Num(cu, "fov", 26f) * 0.78f;   // the close-up fills the same wide frame as the shots
    }
    void RenderPair(object s, string nn, int RW, int RH, bool blurFg)
    {
        var fgNames = new HashSet<string>((MiniJson.Arr(s, "fgActors") ?? new List<object>()).Select(o => (string)o));
        var fgRenderers = new List<Renderer>();
        foreach (var kv in actors) if (fgNames.Contains(kv.Key) && kv.Value.renderers != null) fgRenderers.AddRange(kv.Value.renderers);
        foreach (var p in fgProps) if (p != null && fgNames.Contains(p.name)) fgRenderers.AddRange(p.GetComponentsInChildren<Renderer>());

        // background: the foreground only casts its shadows
        foreach (var r in fgRenderers) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        Color sky = RenderSettings.fog ? RenderSettings.fogColor : Color.black; sky.a = 1f;
        Save(Render(RW, RH, sky, false), nn + "_bg.png");
        foreach (var r in fgRenderers) r.shadowCastingMode = ShadowCastingMode.On;

        // foreground: only those renderers, on transparency
        var off = new List<Renderer>(); var offCanvas = new List<Canvas>();
        var set = new HashSet<Renderer>(fgRenderers);
        foreach (var r in FindObjectsOfType<Renderer>()) if (r.enabled && !set.Contains(r)) { r.enabled = false; off.Add(r); }
        foreach (var c in FindObjectsOfType<Canvas>()) if (c.enabled && c.renderMode == RenderMode.WorldSpace) { c.enabled = false; offCanvas.Add(c); }
        var fg = Render(RW, RH, new Color(0f, 0f, 0f, 0f), true);
        if (blurFg) fg = Blur(fg);
        Save(fg, nn + "_fg.png");
        foreach (var r in off) r.enabled = true;
        foreach (var c in offCanvas) c.enabled = true;
    }

    void Aim(object s, float over)
    {
        var c = StudioCamera();
        AimFill(s);
        var camData = MiniJson.Obj(s, "camera");
        Vector3 o = MiniJson.Str(s, "set") == "P01_VISTA" ? VistaO : Vector3.zero;
        Vector3 pos = o + MiniJson.Vec3(camData, "pos"), look = o + MiniJson.Vec3(camData, "lookAt", pos + Vector3.forward);
        float fov = MiniJson.Num(camData, "fov", 40f);
        c.transform.position = pos; c.transform.rotation = Quaternion.LookRotation(look - pos);
        c.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * over) * Mathf.Rad2Deg;
    }

    // A soft key on the characters only, from just above and beside the camera, so faces read in ink.
    void AimFill(object s)
    {
        var camData = MiniJson.Obj(s, "camera");
        Vector3 o = MiniJson.Str(s, "set") == "P01_VISTA" ? VistaO : Vector3.zero;
        Vector3 pos = o + MiniJson.Vec3(camData, "pos"), look = o + MiniJson.Vec3(camData, "lookAt", pos + Vector3.forward);
        Vector3 fwd = (look - pos).normalized, right = Vector3.Cross(Vector3.up, fwd).normalized;
        var l = new GameObject("CharacterFill").AddComponent<Light>(); l.transform.SetParent(shotRoot, false);
        l.type = LightType.Point; l.cullingMask = 1 << ActorLayer; l.shadows = LightShadows.None;
        l.color = MiniJson.Col("#FFE9D0", Color.white);
        l.range = 25f; l.intensity = MiniJson.Num(MiniJson.Obj(s, "look"), "fill", 1.6f);
        l.transform.position = pos + Vector3.up * 1.2f - right * 1.5f;
    }

    void TakeOver()
    {
        var gm = GameManager.I;
        if (gm.Player != null) gm.Player.gameObject.SetActive(false);
        var hud = FindObjectOfType<HUD>(); if (hud != null) hud.gameObject.SetActive(false);
        var tr = gm.GetComponent<Training>(); if (tr != null) tr.enabled = false;
        gm.enabled = false;
        if (TrainingLevel.Gates != null) foreach (var g in TrainingLevel.Gates) if (g != null) g.SetActive(false);
        if (TrainingLevel.Post != null) TrainingLevel.Post.gameObject.SetActive(false);
        foreach (var f in FindObjectsOfType<Fighter>()) f.gameObject.SetActive(false);
        if (Camera.main != null) Camera.main.enabled = false;
        foreach (var l in FindObjectsOfType<Light>())
        {
            if (l.type == LightType.Directional) sun = l;
            else practicalLights.Add(l);
        }
        if (sun == null) { sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; }
        sunColor0 = sun.color; sunI0 = sun.intensity; sunRot0 = sun.transform.rotation;
        amb0 = RenderSettings.ambientMode; ambLight0 = RenderSettings.ambientLight; fog0 = RenderSettings.fogColor; fogOn0 = RenderSettings.fog;
        bulbOn = Kit.M("bulb_y"); bulbOff = Kit.M("dark");
        foreach (var r in FindObjectsOfType<Renderer>())
            if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("bulb_")) bulbs.Add(r);
        QualitySettings.shadowDistance = 70f;
        QualitySettings.pixelLightCount = 8;
        Log("take-over: practical lights " + practicalLights.Count + ", bulbs " + bulbs.Count);
        BuildVista();
    }

    void SetPracticals(bool on) { foreach (var l in practicalLights) if (l != null) l.enabled = on; }
    void SetBulbs(bool on, float fraction) { int i = 0; foreach (var b in bulbs) if (b != null) b.sharedMaterial = on && (i++ % 100) < fraction * 100 ? bulbOn : bulbOff; }

    void Lighting(string preset)
    {
        var p = MiniJson.Obj(MiniJson.Obj(data, "lightingPresets"), preset);
        if (skyRoot == null) skyRoot = new GameObject("GymSky").transform;
        foreach (Transform t in skyRoot) Destroy(t.gameObject);
        if (preset == "fight_night" || p == null)
        {
            sun.color = sunColor0; sun.intensity = sunI0; sun.transform.rotation = sunRot0;
            RenderSettings.ambientMode = amb0; RenderSettings.ambientLight = ambLight0; RenderSettings.fogColor = fog0; RenderSettings.fog = fogOn0;
            SetPracticals(true); SetBulbs(true, 1f);
            var spot = MiniJson.Obj(p, "ringSpot");
            if (spot != null)
            {
                var l = new GameObject("RingSpot").AddComponent<Light>(); l.transform.SetParent(shotRoot, false);
                l.type = LightType.Spot; l.spotAngle = MiniJson.Num(spot, "angle", 70f); l.intensity = MiniJson.Num(spot, "intensity", 3f);
                l.color = MiniJson.Col(MiniJson.Str(spot, "color"), Color.white); l.range = 14f; l.shadows = LightShadows.Soft;
                l.transform.position = MiniJson.Vec3(spot, "pos", new Vector3(65f, 6.5f, 0f)); l.transform.rotation = Quaternion.LookRotation(Vector3.down + Vector3.forward * 0.05f);
            }
            return;
        }
        sun.color = MiniJson.Col(MiniJson.Str(p, "sunColor"), Color.white);
        sun.intensity = MiniJson.Num(p, "sunIntensity", 1f);
        sun.enabled = sun.intensity > 0.01f;
        sun.transform.rotation = Quaternion.Euler(Mathf.Max(MiniJson.Num(p, "sunPitch", 10f), 2f), SunYaw(preset, MiniJson.Num(p, "sunYaw", 0f)), 0f);
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.8f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = MiniJson.Col(MiniJson.Str(p, "ambientSky"), Color.grey);
        RenderSettings.ambientEquatorColor = MiniJson.Col(MiniJson.Str(p, "ambientEquator"), Color.grey);
        RenderSettings.ambientGroundColor = MiniJson.Col(MiniJson.Str(p, "ambientGround"), Color.black);
        Color horizon, top;
        switch (preset)
        {
            case "dusk": horizon = MiniJson.Col("#E88A4A", Color.white); top = MiniJson.Col("#3A4A6B", Color.blue); break;
            case "blue_hour": horizon = MiniJson.Col("#3A4A6B", Color.white); top = MiniJson.Col("#14171F", Color.black); break;
            default: horizon = MiniJson.Col("#F5B65E", Color.white); top = MiniJson.Col("#5B4A6B", Color.blue); break;
        }
        RenderSettings.fog = true;
        RenderSettings.fogColor = MiniJson.Col(MiniJson.Str(p, "fog"), Color.Lerp(horizon, top, 0.35f));
        bool practicals = MiniJson.Bool(p, "practicalsOn", false);
        SetPracticals(practicals); SetBulbs(practicals, 1f);
        // a sky behind the rooftops of the gym (the vista has its own)
        Picture(skyRoot, Gradient(horizon, top), new Vector3(37f, 50f, 70f), new Vector2(260f, 120f), Color.white);
        Picture(skyRoot, Gradient(top, top), new Vector3(37f, 160f, 70f), new Vector2(260f, 100f), Color.white);
        var lamp = MiniJson.Obj(p, "extraLamp");
        if (lamp != null) Lamp(shotRoot, lamp);
    }

    Transform skyRoot;

    // Sun directions are chosen so the light rakes across the faces turned to the camera.
    static float SunYaw(string preset, float yaw)
    {
        switch (preset)
        {
            case "sunset_golden": return 180f;   // behind the minaret, towards the camera
            case "late_golden": return 55f;
            case "golden_indoor": return 70f;
            case "dusk": return 45f;
            default: return yaw;
        }
    }

    void Lamp(Transform parent, object lamp)
    {
        var l = new GameObject("ShotLamp").AddComponent<Light>(); l.transform.SetParent(parent, false);
        l.type = LightType.Point; l.color = MiniJson.Col(MiniJson.Str(lamp, "color"), Color.white);
        l.range = MiniJson.Num(lamp, "range", 5f); l.intensity = MiniJson.Num(lamp, "intensity", 1.5f);
        l.transform.position = MiniJson.Vec3(lamp, "pos"); l.shadows = LightShadows.Soft;
    }

    readonly List<Renderer> shotBulbs = new List<Renderer>();
    readonly List<GameObject> hidden = new List<GameObject>();

    void Hide(GameObject g) { if (g != null && g.activeSelf) { g.SetActive(false); hidden.Add(g); } }

    void Clear()
    {
        foreach (var a in actors.Values) if (a.root != null) Destroy(a.root);
        actors.Clear(); fgProps.Clear(); shotBulbs.Clear();
        if (shotRoot != null) Destroy(shotRoot.gameObject);
        foreach (var g in hidden) if (g != null) g.SetActive(true);
        hidden.Clear();
    }

    // ---------------- staging one shot ----------------

    void Stage(object s)
    {
        shotRoot = new GameObject("Shot").transform;
        string id = MiniJson.Str(s, "id", "");
        bool vista = MiniJson.Str(s, "set") == "P01_VISTA";
        Lighting(MiniJson.Str(s, "lighting", "fight_night"));
        if (vista && skyRoot != null) foreach (Transform t in skyRoot) t.gameObject.SetActive(false);
        if (vista) fgProps.AddRange(fgPropsVista);
        Kit.Begin(shotRoot, 11);

        var cast = MiniJson.Obj(data, "cast");
        var rnd = new System.Random(id.GetHashCode());
        var acts = MiniJson.Obj(s, "actors");
        // the gym's own things that get in the way of a shot
        if (id == "CS1_P05") foreach (var b in TrainingLevel.Bags) if (b != null) Hide(b.gameObject);
        if (id == "CS1_P06") foreach (var r in FindObjectsOfType<Renderer>()) if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("banner") && r.transform.position.x > 60f) Hide(r.gameObject);

        if (MiniJson.Str(s, "set", "GYM") != "GYM")
        {
            foreach (var sp in FindObjectsOfType<Spectator>()) Hide(sp.gameObject);
            foreach (var r in FindObjectsOfType<Renderer>())
                if (r.enabled && r.sharedMaterial != null && (r.sharedMaterial.name.StartsWith("ring") || r.sharedMaterial.name.StartsWith("pickup"))) Hide(r.gameObject);
        }
        foreach (var hn in MiniJson.Arr(s, "hideNear") ?? new List<object>())
        {
            // hide level pieces around a point: [x, y, z, radius]
            var v = (List<object>)hn; var c = new Vector3((float)(double)v[0], (float)(double)v[1], (float)(double)v[2]); float rad = (float)(double)v[3];
            foreach (var r in FindObjectsOfType<Renderer>()) if (r.enabled && !r.transform.IsChildOf(shotRoot) && (r.bounds.center - c).sqrMagnitude < rad * rad) Hide(r.gameObject);
        }
        // props first, so actors can be parented and hands can reach them
        foreach (var p in MiniJson.Arr(s, "props") ?? new List<object>()) Prop(p, s);

        if (acts != null)
        {
            // stand everyone up, then apply parenting and IK
            foreach (var kv in acts)
            {
                var a = kv.Value;
                var role = MiniJson.Obj(cast, kv.Key);
                var cand = Find(MiniJson.Str(role, "model", "Player"));
                float h = MiniJson.Num(a, "scale", 1f) * MiniJson.Num(role, "height", 1.75f);
                Vector3 pos = MiniJson.Vec3(a, "pos");
                var actor = MakeActor(kv.Key, cand, pos, MiniJson.Num(a, "yaw", 180f), h, MiniJson.Str(a, "anim", "Idle"), MiniJson.Num(a, "freezeAt", 0.3f), shotRoot);
                Tint(actor, role);
                actors[kv.Key] = actor;
            }
            foreach (var kv in acts)
            {
                var a = kv.Value; var actor = actors[kv.Key];
                string parentTo = MiniJson.Str(a, "parentTo");
                if (parentTo != null)
                {
                    var bits = parentTo.Split('.');
                    Actor carrier; if (actors.TryGetValue(bits[0], out carrier))
                    {
                        var neck = carrier.Bone(HumanBodyBones.Neck) ?? carrier.root.transform;
                        var hips = actor.Bone(HumanBodyBones.Hips);
                        Vector3 seat = neck.position + MiniJson.Vec3(a, "offset");
                        Vector3 delta = hips != null ? seat - hips.position : seat - actor.root.transform.position;
                        actor.root.transform.position += delta;
                        actor.root.transform.rotation = carrier.root.transform.rotation * Quaternion.Euler(0f, 0f, MiniJson.Num(a, "rollDeg", 0f));
                        var hips2 = actor.Bone(HumanBodyBones.Hips);
                        if (hips2 != null) actor.root.transform.position += seat - hips2.position;
                    }
                }
            }
            foreach (var kv in acts)
            {
                var a = kv.Value; var actor = actors[kv.Key];
                Freeze(actor);
                if (MiniJson.Has(a, "ikLeftHand")) HandIK(actor, true, MiniJson.Vec3(a, "ikLeftHand"));
                if (MiniJson.Has(a, "ikRightHand")) HandIK(actor, false, MiniJson.Vec3(a, "ikRightHand"));
            }
            foreach (var kv in acts) if (MiniJson.Bool(kv.Value, "headband", false)) Headband(actors[kv.Key]);
            // P04: Hamid's hands come up to Shady's ankles
            Actor hamid, shady;
            if (id.EndsWith("P04") && actors.TryGetValue("Hamid", out hamid) && actors.TryGetValue("Shady", out shady))
            {
                var la = shady.Bone(HumanBodyBones.LeftLowerLeg); var ra = shady.Bone(HumanBodyBones.RightLowerLeg);
                if (la != null) HandIK(hamid, true, la.position);
                if (ra != null) HandIK(hamid, false, ra.position);
            }
        }

        // background people
        int extraIndex = 0;
        var used = new HashSet<string>();
        if (cast != null) foreach (var kv in cast) used.Add(MiniJson.Str(kv.Value, "model", ""));
        var pool = Candidates().Where(c => c.id.StartsWith("NPC:") && !used.Contains(c.id)).ToList();
        if (pool.Count == 0) pool = Candidates().Where(c => c.id.StartsWith("NPC:")).ToList();
        foreach (var e in MiniJson.Arr(s, "extras") ?? new List<object>())
        {
            var area = MiniJson.Arr(e, "area");
            int count = (int)MiniJson.Num(e, "count", 1);
            string anim = MiniJson.Str(e, "anim", "IdleRelaxed");
            string chair = MiniJson.Str(e, "chairs");
            for (int k = 0; k < count; k++)
            {
                float x = Mathf.Lerp((float)(double)area[0], (float)(double)area[2], (float)rnd.NextDouble());
                float z = Mathf.Lerp((float)(double)area[1], (float)(double)area[3], (float)rnd.NextDouble());
                var cand = pool[(extraIndex++ * 3 + rnd.Next(pool.Count)) % pool.Count];
                float h = MiniJson.Num(e, "scale", 1f) * (1.62f + (float)rnd.NextDouble() * 0.2f);
                float yaw = 180f + (float)(rnd.NextDouble() * 60 - 30);
                var actor = MakeActor("extra" + extraIndex, cand, new Vector3(x, 0f, z), yaw, h, anim, (float)rnd.NextDouble(), shotRoot);
                if (anim == "SitTalk") Seat(actor, chair != null ? Dressing.Real(chair.Replace("ph__", ""), new Vector3(x, 0f, z), yaw + 180f, 0.82f) : Dressing.Real("wooden_stool_01", new Vector3(x, 0f, z), yaw, 0.55f));
                Freeze(actor);
                actors["extra" + extraIndex] = actor;
            }
        }
        // seated cast members (on a stool or the table end)
        if (acts != null)
            foreach (var kv in acts)
                if (MiniJson.Str(kv.Value, "anim") == "SitTalk" && MiniJson.Str(kv.Value, "parentTo") == null)
                {
                    var actor = actors[kv.Key]; var p = MiniJson.Vec3(kv.Value, "pos");
                    actor.anim.enabled = true; Pose(actor, "SitTalk", MiniJson.Num(kv.Value, "freezeAt", 0.5f));
                    string seat = MiniJson.Str(kv.Value, "seat", "stool");
                    if (seat == "ground") Seat(actor, null, MiniJson.Num(kv.Value, "seatHeight", 0.02f));
                    else if (seat == "edge") Seat(actor, null, MiniJson.Num(kv.Value, "seatHeight", 0.5f));
                    else Seat(actor, Dressing.Real("wooden_stool_01", p, MiniJson.Num(kv.Value, "yaw", 0f), MiniJson.Num(kv.Value, "seatHeight", 0.62f)));
                    Freeze(actor);
                    if (MiniJson.Has(kv.Value, "ikLeftHand")) HandIK(actor, true, MiniJson.Vec3(kv.Value, "ikLeftHand"));
                    if (MiniJson.Has(kv.Value, "ikRightHand")) HandIK(actor, false, MiniJson.Vec3(kv.Value, "ikRightHand"));
                }
    }

    // Adham's red headband (from CS2 on): a thin red band around the head bone, just above the brow.
    void Headband(Actor a)
    {
        var head = a.Bone(HumanBodyBones.Head);
        if (head == null || a.renderers == null) return;
        float k = Mathf.Clamp(Bounds(a.renderers).size.y / 1.8f, 0.6f, 1.25f);
        var band = Kit.Prim(PrimitiveType.Cylinder, Vector3.zero, Vector3.one, "c_red", default(Vector3), shotRoot);
        band.name = "Headband";
        // world space (bone axes differ per rig): the brow sits a fixed distance below the top of the hair
        Vector3 fwd = a.root.transform.forward;
        float top = Bounds(a.renderers).max.y;
        Vector3 hp = head.position;
        band.transform.position = new Vector3(hp.x, top - 0.125f * k, hp.z) + fwd * 0.075f * k;
        Log("  headband " + a.name + ": head " + hp.ToString("F2") + ", top " + top.ToString("F2"));
        band.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(8f, 0f, 0f);
        band.transform.localScale = new Vector3(0.2f * k, 0.016f * k, 0.235f * k);
        band.transform.SetParent(head, true);
        band.layer = ActorLayer;
    }

    // Put a seated pose's hips on top of a chair or stool.
    static void Seat(Actor a, Transform chair, float seatOverride = -1f)
    {
        var hips = a.Bone(HumanBodyBones.Hips);
        if (hips == null) return;
        float seatY = seatOverride >= 0f ? seatOverride : chair != null ? Bounds(chair.GetComponentsInChildren<Renderer>()).max.y : 0.5f;
        a.root.transform.position += Vector3.up * (seatY + 0.1f - hips.position.y);
        if (chair != null) { var cp = chair.position; var hp = hips.position; a.root.transform.position += new Vector3(cp.x - hp.x, 0f, cp.z - hp.z); }
    }

    static void Tint(Actor a, object role)
    {
        string tint = MiniJson.Str(role, "tint");
        if (tint == null || a.renderers == null) return;
        var c = MiniJson.Col(tint, Color.white);
        var mpb = new MaterialPropertyBlock();
        foreach (var r in a.renderers) { r.GetPropertyBlock(mpb); mpb.SetColor("_Color", c); r.SetPropertyBlock(mpb); }
    }

    // ---------------- props ----------------

    void Prop(object p, object shot)
    {
        string type = MiniJson.Str(p, "type", "");
        Vector3 pos = MiniJson.Vec3(p, "pos");
        Vector2 size = MiniJson.Vec2(p, "size", Vector2.one);
        Font ar = ArFont();
        switch (type)
        {
            case "sign":
            {
                var cv = Board("Sign", shotRoot, pos, size, Quaternion.identity);
                Fill(cv.transform, new Color(0.97f, 0.93f, 0.84f), Vector2.zero, Vector2.one);
                Fill(cv.transform, new Color(0.30f, 0.19f, 0.11f), new Vector2(0f, 0f), new Vector2(1f, 0.06f));
                Fill(cv.transform, new Color(0.30f, 0.19f, 0.11f), new Vector2(0f, 0.94f), new Vector2(1f, 1f));
                Words(cv.transform, ArabicText.Shape(MiniJson.Str(p, "text_ar", "")), new Color(0.10f, 0.09f, 0.10f), new Vector2(0.04f, 0.1f), new Vector2(0.96f, 0.9f), ar);
                Kit.Box(pos + new Vector3(0f, 0f, 0.03f), new Vector3(size.x + 0.12f, size.y + 0.12f, 0.05f), "wood", 1f);
                break;
            }
            case "banner":
            {
                var cv = Board("Banner", shotRoot, pos + Vector3.back * 0.02f, size, Quaternion.identity);
                Fill(cv.transform, new Color(0.96f, 0.71f, 0.37f), Vector2.zero, Vector2.one);
                Fill(cv.transform, new Color(0.08f, 0.09f, 0.12f), new Vector2(0.02f, 0.08f), new Vector2(0.98f, 0.1f));
                Words(cv.transform, ArabicText.Shape(MiniJson.Str(p, "text_ar", "")), new Color(0.08f, 0.09f, 0.12f), new Vector2(0.04f, 0.14f), new Vector2(0.96f, 0.92f), ar);
                break;
            }
            case "noticeboard":
            {
                Kit.Box(pos + new Vector3(0f, 0f, 0.03f), new Vector3(size.x, size.y, 0.05f), "wood", 1f);
                var cv = Board("Cork", shotRoot, pos, size - new Vector2(0.08f, 0.08f), Quaternion.identity);
                Fill(cv.transform, new Color(0.62f, 0.45f, 0.29f), Vector2.zero, Vector2.one);
                Color[] flyer = { new Color(0.98f, 0.85f, 0.55f), new Color(0.65f, 0.85f, 0.8f), new Color(0.95f, 0.93f, 0.88f), new Color(0.75f, 0.8f, 0.95f) };
                Vector2[] at = { new Vector2(0.06f, 0.55f), new Vector2(0.62f, 0.6f), new Vector2(0.08f, 0.08f), new Vector2(0.66f, 0.1f) };
                for (int i = 0; i < 4; i++)
                {
                    var f = Fill(cv.transform, flyer[i], at[i], at[i] + new Vector2(0.26f, 0.32f));
                    f.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 4f : -5f));
                    for (int ln = 0; ln < 4; ln++) Fill(f.transform, new Color(0f, 0f, 0f, 0.35f), new Vector2(0.12f, 0.7f - ln * 0.15f), new Vector2(0.88f - (ln % 2) * 0.2f, 0.74f - ln * 0.15f));
                }
                break;
            }
            case "letter":
            {
                var cv = Board("Letter", shotRoot, pos, size, Quaternion.Euler(0f, 0f, -2f), 1000);
                Fill(cv.transform, new Color(0.98f, 0.98f, 0.97f), Vector2.zero, Vector2.one);
                // Shaker logo: a stepped steel tower
                var steel = new Color(0.42f, 0.47f, 0.53f);
                Fill(cv.transform, steel, new Vector2(0.42f, 0.80f), new Vector2(0.48f, 0.93f));
                Fill(cv.transform, steel, new Vector2(0.49f, 0.80f), new Vector2(0.55f, 0.96f));
                Fill(cv.transform, steel, new Vector2(0.56f, 0.80f), new Vector2(0.62f, 0.89f));
                Words(cv.transform, ArabicText.Shape(MiniJson.Str(p, "letterhead_ar", "")), steel, new Vector2(0.1f, 0.72f), new Vector2(0.9f, 0.79f), ar);
                Fill(cv.transform, steel, new Vector2(0.1f, 0.705f), new Vector2(0.9f, 0.71f));
                // the headline is split at the colon into two lines, each shaped on its own (wrapping would swap Arabic lines)
                string head = MiniJson.Str(p, "headline_ar", "");
                int colon = head.IndexOf(':');
                string l1 = colon >= 0 ? head.Substring(0, colon + 1) : head, l2 = colon >= 0 ? head.Substring(colon + 1).Trim() : "";
                Words(cv.transform, ArabicText.Shape(l1), new Color(0.1f, 0.1f, 0.12f), new Vector2(0.07f, 0.56f), new Vector2(0.93f, 0.67f), ar);
                Words(cv.transform, ArabicText.Shape(l2), new Color(0.1f, 0.1f, 0.12f), new Vector2(0.07f, 0.44f), new Vector2(0.93f, 0.555f), ar);
                for (int ln = 0; ln < 5; ln++) Fill(cv.transform, new Color(0f, 0f, 0f, 0.28f), new Vector2(0.12f + (ln % 2) * 0.08f, 0.36f - ln * 0.055f), new Vector2(0.88f, 0.375f - ln * 0.055f));
                Fill(cv.transform, new Color(0.85f, 0.2f, 0.2f), new Vector2(0.47f, 0.955f), new Vector2(0.53f, 0.995f)); // the pin
                break;
            }
            case "table":
            {
                var d = MiniJson.Vec3(p, "size", new Vector3(1.4f, 0.76f, 0.8f));
                Kit.Box(pos + Vector3.up * (d.y - 0.03f), new Vector3(d.x, 0.06f, d.z), "wood", 1f, false, default(Vector3), shotRoot);
                foreach (var c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                    Kit.Box(pos + new Vector3(c.x * (d.x * 0.5f - 0.06f), (d.y - 0.06f) * 0.5f, c.y * (d.z * 0.5f - 0.06f)), new Vector3(0.06f, d.y - 0.06f, 0.06f), "wood", 0f, false, default(Vector3), shotRoot);
                break;
            }
            case "model":
            {
                string mname = MiniJson.Str(p, "name", "");
                Transform t = mname.StartsWith("ph__") ? Dressing.Real(mname.Replace("ph__", ""), pos, MiniJson.Num(p, "yaw", 0f), MiniJson.Num(p, "height", 1f))
                                                     : Props.PlaceH(mname, pos, MiniJson.Num(p, "yaw", 0f), MiniJson.Num(p, "height", 1f));
                if (t == null) Log("missing prop model " + mname);
                else
                {
                    t.SetParent(shotRoot, true);
                    var e = MiniJson.Vec3(p, "euler"); if (e != Vector3.zero) t.rotation = Quaternion.Euler(e.x, MiniJson.Num(p, "yaw", 0f), e.z);
                }
                break;
            }
            case "poles":
            {
                foreach (var v in MiniJson.Arr(p, "pos")) Kit.Cyl(MiniJson.Vec3(v), 0.05f, MiniJson.Num(p, "height", 4f), "dark", shotRoot);
                break;
            }
            case "stringLights":
            {
                Vector3 a = MiniJson.Vec3(p, "from"), b = MiniJson.Vec3(p, "to");
                int n = (int)MiniJson.Num(p, "bulbs", 12); float sag = MiniJson.Num(p, "sag", 0.3f);
                bool partOff = MiniJson.Bool(p, "partOff", false);
                Vector3 prev = a;
                for (int i = 0; i <= n; i++)
                {
                    float k = i / (float)n;
                    Vector3 q = Vector3.Lerp(a, b, k) + Vector3.down * sag * 4f * k * (1f - k);
                    if (i > 0)
                    {
                        var wire = Kit.Box((prev + q) * 0.5f, new Vector3(0.015f, 0.015f, (q - prev).magnitude), "dark", 0f, false, default(Vector3), shotRoot);
                        wire.transform.rotation = Quaternion.LookRotation(q - prev);
                    }
                    var bulb = Kit.Prim(PrimitiveType.Sphere, q + Vector3.down * 0.06f, Vector3.one * 0.09f, partOff ? "dark" : "bulb_y", default(Vector3), shotRoot);
                    shotBulbs.Add(bulb.GetComponent<Renderer>());
                    prev = q;
                }
                break;
            }
            case "cashbox":
            {
                var d = MiniJson.Vec3(p, "size", new Vector3(0.5f, 0.28f, 0.34f));
                var box = new GameObject("CashBox").transform; box.SetParent(shotRoot, false);   // stays at the origin: Kit helpers place children by local position
                Kit.Box(pos + Vector3.up * 0.02f, new Vector3(d.x, 0.04f, d.z), "metal", 0f, false, default(Vector3), box);
                Kit.Box(pos + new Vector3(0f, d.y * 0.5f, -d.z * 0.5f), new Vector3(d.x, d.y, 0.03f), "metal", 0f, false, default(Vector3), box);
                Kit.Box(pos + new Vector3(0f, d.y * 0.5f, d.z * 0.5f), new Vector3(d.x, d.y, 0.03f), "metal", 0f, false, default(Vector3), box);
                Kit.Box(pos + new Vector3(-d.x * 0.5f, d.y * 0.5f, 0f), new Vector3(0.03f, d.y, d.z), "metal", 0f, false, default(Vector3), box);
                Kit.Box(pos + new Vector3(d.x * 0.5f, d.y * 0.5f, 0f), new Vector3(0.03f, d.y, d.z), "metal", 0f, false, default(Vector3), box);
                Kit.Box(pos + new Vector3(0f, d.y * 0.5f, -d.z * 0.5f - 0.02f), new Vector3(0.08f, 0.06f, 0.02f), "dark", 0f, false, default(Vector3), box); // latch
                // the lid, hinged at the back edge
                var hinge = new GameObject("Hinge").transform; hinge.SetParent(box, false); hinge.position = pos + new Vector3(0f, d.y, d.z * 0.5f);
                Kit.Box(new Vector3(0f, 0.015f, -d.z * 0.5f), new Vector3(d.x + 0.02f, 0.03f, d.z + 0.02f), "metal", 0f, false, default(Vector3), hinge);
                hinge.rotation = Quaternion.Euler(-MiniJson.Num(p, "lidDeg", 70f), 0f, 0f);
                var rnd = new System.Random(42);
                int coins = (int)MiniJson.Num(p, "coins", 30), notes = (int)MiniJson.Num(p, "notes", 6);
                for (int i = 0; i < coins; i++)
                {
                    bool inside = i < coins * 0.75f;
                    Vector3 c = inside ? pos + new Vector3(((float)rnd.NextDouble() - 0.5f) * d.x * 0.8f, d.y * 0.55f + (float)rnd.NextDouble() * 0.06f, ((float)rnd.NextDouble() - 0.5f) * d.z * 0.8f)
                                       : pos + new Vector3(((float)rnd.NextDouble() - 0.5f) * 0.6f, 0.005f, -d.z * 0.5f - 0.05f - (float)rnd.NextDouble() * 0.15f);
                    var coin = Kit.Prim(PrimitiveType.Cylinder, c, new Vector3(0.025f, 0.002f, 0.025f), "dome_gold", new Vector3(((float)rnd.NextDouble() - 0.5f) * 40f, 0f, ((float)rnd.NextDouble() - 0.5f) * 40f), box);
                }
                string[] noteMat = { "c_green", "canopy_blue", "c_saffron" };
                for (int i = 0; i < notes; i++)
                {
                    Vector3 c = pos + new Vector3(((float)rnd.NextDouble() - 0.5f) * d.x * 0.7f, d.y * 0.62f + i * 0.008f, ((float)rnd.NextDouble() - 0.5f) * d.z * 0.6f);
                    Kit.Box(c, new Vector3(0.15f, 0.004f, 0.07f), noteMat[i % noteMat.Length], 0f, false, new Vector3(0f, (float)rnd.NextDouble() * 60f - 30f, 0f), box);
                }
                break;
            }
            case "notebook":
            {
                var d = MiniJson.Vec3(p, "size", new Vector3(0.22f, 0.02f, 0.3f));
                Kit.Box(pos, d, "c_saffron", 0f, false, new Vector3(0f, -15f, 0f), shotRoot);
                Kit.Box(pos + Vector3.up * 0.011f, new Vector3(d.x * 0.92f, 0.002f, d.z * 0.94f), "tiles_white", 0f, false, new Vector3(0f, -15f, 0f), shotRoot);
                break;
            }
            case "box":
            {
                Kit.Box(pos, MiniJson.Vec3(p, "size", Vector3.one), MiniJson.Str(p, "mat", "wood"), MiniJson.Num(p, "tile", 1f), false, MiniJson.Vec3(p, "euler"), shotRoot);
                break;
            }
            case "room":
            {
                // a small room open towards the camera (-z): floor, back and side walls, ceiling, optional door and window
                var d = MiniJson.Vec3(p, "size", new Vector3(6f, 5f, 3f));
                string wm = MiniJson.Str(p, "wall", "wall"), fm = MiniJson.Str(p, "floor", "floor");
                Kit.Box(pos + new Vector3(0f, -0.05f, 0f), new Vector3(d.x, 0.1f, d.z), fm, 2f, false, default(Vector3), shotRoot);
                Kit.Box(pos + new Vector3(0f, d.y * 0.5f, d.z * 0.5f), new Vector3(d.x, d.y, 0.2f), wm, 2f, false, default(Vector3), shotRoot);
                Kit.Box(pos + new Vector3(-d.x * 0.5f, d.y * 0.5f, 0f), new Vector3(0.2f, d.y, d.z), wm, 2f, false, default(Vector3), shotRoot);
                Kit.Box(pos + new Vector3(d.x * 0.5f, d.y * 0.5f, 0f), new Vector3(0.2f, d.y, d.z), wm, 2f, false, default(Vector3), shotRoot);
                Kit.Box(pos + new Vector3(0f, d.y + 0.1f, 0f), new Vector3(d.x + 0.4f, 0.2f, d.z + 0.4f), "dark", 1f, false, default(Vector3), shotRoot);
                Kit.Box(pos + new Vector3(0f, 0.45f, d.z * 0.5f - 0.12f), new Vector3(d.x, 0.9f, 0.04f), MiniJson.Str(p, "dado", "zellige_blue"), 1f, false, default(Vector3), shotRoot);
                var door = MiniJson.Obj(p, "door");
                if (door != null)
                {
                    float dx = MiniJson.Num(door, "x", 0f), dw = MiniJson.Num(door, "w", 1.1f), dh = MiniJson.Num(door, "h", 2.2f);
                    Vector3 dc = pos + new Vector3(dx, dh * 0.5f, d.z * 0.5f - 0.11f);
                    Kit.Box(dc, new Vector3(dw, dh, 0.03f), MiniJson.Str(door, "inside", "dark"), 1f, false, default(Vector3), shotRoot);
                    Kit.Box(dc + new Vector3(-dw * 0.5f - 0.05f, 0f, -0.02f), new Vector3(0.1f, dh + 0.1f, 0.06f), "wood", 1f, false, default(Vector3), shotRoot);
                    Kit.Box(dc + new Vector3(dw * 0.5f + 0.05f, 0f, -0.02f), new Vector3(0.1f, dh + 0.1f, 0.06f), "wood", 1f, false, default(Vector3), shotRoot);
                    Kit.Box(dc + new Vector3(0f, dh * 0.5f + 0.05f, -0.02f), new Vector3(dw + 0.2f, 0.1f, 0.06f), "wood", 1f, false, default(Vector3), shotRoot);
                    if (MiniJson.Bool(door, "broken", false))   // the leaf hangs from one hinge, splintered
                        Kit.Box(dc + new Vector3(dw * 0.5f + 0.05f, -0.15f, -0.45f), new Vector3(0.05f, dh * 0.9f, dw * 0.95f), "wood", 1f, false, new Vector3(-8f, 14f, -6f), shotRoot);
                }
                var win = MiniJson.Obj(p, "window");
                if (win != null)
                {
                    Vector3 wc = pos + new Vector3(MiniJson.Num(win, "x", 1.5f), MiniJson.Num(win, "y", 1.7f), d.z * 0.5f - 0.11f);
                    Kit.Box(wc, new Vector3(MiniJson.Num(win, "w", 1.2f), MiniJson.Num(win, "h", 1.0f), 0.03f), MiniJson.Str(win, "mat", "window"), 1f, false, default(Vector3), shotRoot);
                }
                break;
            }
            case "photo":
            {
                // an old framed photograph (the coach as a young champion): sepia picture in a wooden frame
                var cv = Board("Photo", shotRoot, pos, size, Quaternion.Euler(MiniJson.Vec3(p, "euler")));
                Fill(cv.transform, new Color(0.30f, 0.20f, 0.12f), Vector2.zero, Vector2.one);
                Fill(cv.transform, new Color(0.93f, 0.88f, 0.76f), new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f));
                var ga = GameAssets.I;
                Texture2D tex = MiniJson.Str(p, "tex", "coach") == "hero" ? (ga != null ? ga.portrait : null) : (ga != null ? ga.portraitCoach : null);
                if (tex != null)
                {
                    var go = new GameObject("Raw", typeof(RectTransform)); go.transform.SetParent(cv.transform, false);
                    var raw = go.AddComponent<RawImage>(); raw.texture = tex; raw.color = new Color(0.95f, 0.78f, 0.55f);
                    var r = raw.rectTransform; r.anchorMin = new Vector2(0.14f, 0.14f); r.anchorMax = new Vector2(0.86f, 0.86f); r.offsetMin = r.offsetMax = Vector2.zero;
                }
                break;
            }
            case "gloves":
            {
                // a pair of old boxing gloves hanging from a nail
                foreach (var v in MiniJson.Arr(p, "at") ?? new List<object>())
                {
                    Vector3 g = MiniJson.Vec3(v);
                    Kit.Box(g + Vector3.up * 0.12f, new Vector3(0.03f, 0.03f, 0.05f), "dark", 0f, false, default(Vector3), shotRoot);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Kit.Prim(PrimitiveType.Sphere, g + new Vector3(k * 0.1f, -0.16f, -0.08f), new Vector3(0.15f, 0.19f, 0.13f), MiniJson.Str(p, "mat", "c_red"), new Vector3(0f, 0f, k * 10f), shotRoot);
                        Kit.Prim(PrimitiveType.Cylinder, g + new Vector3(k * 0.1f, -0.03f, -0.08f), new Vector3(0.1f, 0.05f, 0.09f), "tiles_white", default(Vector3), shotRoot);
                        Kit.Box(g + new Vector3(k * 0.05f, 0.05f, -0.06f), new Vector3(0.01f, 0.16f, 0.01f), "dark", 0f, false, new Vector3(0f, 0f, -k * 25f), shotRoot);
                    }
                }
                break;
            }
            case "symbol":
            {
                // the Octopus: a crude spray-painted symbol on a shutter
                var cv = Board("Octopus", shotRoot, pos, size, Quaternion.Euler(MiniJson.Vec3(p, "euler")));
                var paint = MiniJson.Col(MiniJson.Str(p, "color", "#1A1416"), Color.black);
                // the head: a big solid dot, painted over the top of the arms
                var headGlyph = Words(cv.transform, "\u25CF", paint, new Vector2(0.18f, 0.40f), new Vector2(0.82f, 1.02f), ArFont(), FontStyle.Normal);
                for (int k = 0; k < 8; k++)
                {
                    float ang = -150f + k * (300f / 7f);
                    var arm = Fill(cv.transform, paint, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f));
                    var armRt = arm.rectTransform; armRt.pivot = new Vector2(0.5f, 1f); armRt.sizeDelta = new Vector2(size.x * 200f * 0.05f, size.y * 200f * 0.5f);
                    armRt.localRotation = Quaternion.Euler(0f, 0f, ang * 0.55f);
                }
                headGlyph.transform.SetAsLastSibling();
                foreach (float ex in new[] { 0.43f, 0.57f }) Fill(cv.transform, new Color(0.9f, 0.85f, 0.7f), new Vector2(ex - 0.03f, 0.66f), new Vector2(ex + 0.03f, 0.74f));
                break;
            }
            case "clock":
            {
                // the big station clock, stopped on a quarter to twelve
                var cv = Board("Clock", shotRoot, pos, size, Quaternion.Euler(MiniJson.Vec3(p, "euler")));
                var face = new GameObject("Face", typeof(RectTransform)); face.transform.SetParent(cv.transform, false);
                var fr = face.AddComponent<RawImage>(); fr.texture = Disc(Color.white); fr.color = new Color(0.12f, 0.12f, 0.14f);
                fr.rectTransform.anchorMin = Vector2.zero; fr.rectTransform.anchorMax = Vector2.one; fr.rectTransform.offsetMin = fr.rectTransform.offsetMax = Vector2.zero;
                var inner = new GameObject("Inner", typeof(RectTransform)); inner.transform.SetParent(cv.transform, false);
                var ir = inner.AddComponent<RawImage>(); ir.texture = Disc(Color.white); ir.color = new Color(0.97f, 0.95f, 0.88f);
                ir.rectTransform.anchorMin = new Vector2(0.04f, 0.04f); ir.rectTransform.anchorMax = new Vector2(0.96f, 0.96f); ir.rectTransform.offsetMin = ir.rectTransform.offsetMax = Vector2.zero;
                float px = size.x * 200f;
                for (int k = 0; k < 12; k++)
                {
                    var tick = Fill(cv.transform, new Color(0.1f, 0.1f, 0.12f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                    var tr = tick.rectTransform; tr.pivot = new Vector2(0.5f, 0f); tr.sizeDelta = new Vector2(px * 0.025f, px * 0.07f);
                    tr.localRotation = Quaternion.Euler(0f, 0f, -k * 30f); tr.anchoredPosition = (Vector2)(Quaternion.Euler(0f, 0f, -k * 30f) * Vector3.up) * px * 0.36f;
                }
                float hh = MiniJson.Num(p, "hour", 11.75f), mm = MiniJson.Num(p, "minute", 45f);
                foreach (var hand in new[] { new Vector3(hh * 30f, 0.24f, 0.035f), new Vector3(mm * 6f, 0.36f, 0.022f) })
                {
                    var h = Fill(cv.transform, new Color(0.08f, 0.08f, 0.1f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                    var hr2 = h.rectTransform; hr2.pivot = new Vector2(0.5f, 0.08f); hr2.sizeDelta = new Vector2(px * hand.z, px * hand.y);
                    hr2.localRotation = Quaternion.Euler(0f, 0f, -hand.x);
                }
                Kit.Box(pos + new Vector3(0f, size.y * 0.5f + 0.4f, 0.05f), new Vector3(0.06f, 0.8f, 0.06f), "dark", 0f, false, default(Vector3), shotRoot);
                break;
            }
            case "ticketwindow":
            {
                // a lit ticket window in a dark wall
                Kit.Box(pos + new Vector3(0f, 0f, 0.06f), new Vector3(size.x + 0.4f, size.y + 0.4f, 0.1f), "wood", 1f, false, default(Vector3), shotRoot);
                var cv = Board("TicketWindow", shotRoot, pos, size, Quaternion.identity);
                Fill(cv.transform, new Color(1f, 0.82f, 0.5f), Vector2.zero, Vector2.one);
                for (int k = 1; k < 6; k++) Fill(cv.transform, new Color(0.15f, 0.13f, 0.12f), new Vector2(k / 6f - 0.006f, 0.25f), new Vector2(k / 6f + 0.006f, 1f));
                Kit.Box(pos + new Vector3(0f, -size.y * 0.5f - 0.05f, -0.2f), new Vector3(size.x + 0.4f, 0.08f, 0.45f), "wood", 1f, false, default(Vector3), shotRoot);
                var l = new GameObject("WindowLight").AddComponent<Light>(); l.transform.SetParent(shotRoot, false);
                l.type = LightType.Point; l.color = new Color(1f, 0.8f, 0.5f); l.range = 5f; l.intensity = 2.2f; l.transform.position = pos + new Vector3(0f, 0f, -0.8f);
                break;
            }
            case "paper":
            {
                // a sheet lying on a desk or held up: background colour, an optional logo, and up to three lines of text
                var cv = Board("Paper", shotRoot, pos, size, Quaternion.Euler(MiniJson.Vec3(p, "euler")), 1000);
                Fill(cv.transform, MiniJson.Col(MiniJson.Str(p, "color", "#F7F5F0"), Color.white), Vector2.zero, Vector2.one);
                var ink = MiniJson.Col(MiniJson.Str(p, "ink", "#1A1A1F"), Color.black);
                if (MiniJson.Bool(p, "logo", false))
                {
                    var steel = new Color(0.42f, 0.47f, 0.53f);
                    Fill(cv.transform, steel, new Vector2(0.42f, 0.80f), new Vector2(0.48f, 0.92f));
                    Fill(cv.transform, steel, new Vector2(0.49f, 0.80f), new Vector2(0.55f, 0.95f));
                    Fill(cv.transform, steel, new Vector2(0.56f, 0.80f), new Vector2(0.62f, 0.88f));
                }
                if (MiniJson.Bool(p, "masthead", false)) Fill(cv.transform, new Color(0.08f, 0.08f, 0.1f), new Vector2(0f, 0.86f), new Vector2(1f, 1f));
                var lines = MiniJson.Arr(p, "lines") ?? new List<object>();
                float top = MiniJson.Num(p, "textTop", 0.75f), lh = MiniJson.Num(p, "lineHeight", 0.12f);
                for (int k = 0; k < lines.Count; k++)
                    Words(cv.transform, ArabicText.Shape((string)lines[k]), ink, new Vector2(0.06f, top - (k + 1) * lh), new Vector2(0.94f, top - k * lh), ArFont());
                int body = (int)MiniJson.Num(p, "bodyLines", 4);
                for (int k = 0; k < body; k++) Fill(cv.transform, new Color(ink.r, ink.g, ink.b, 0.25f), new Vector2(0.1f + (k % 2) * 0.06f, 0.30f - k * 0.06f), new Vector2(0.9f, 0.315f - k * 0.06f));
                if (MiniJson.Bool(p, "photoBlock", false)) Fill(cv.transform, new Color(0.55f, 0.55f, 0.58f), new Vector2(0.08f, 0.06f), new Vector2(0.45f, 0.34f));
                if (MiniJson.Bool(p, "stampMark", false))
                {
                    var st = Fill(cv.transform, new Color(0.78f, 0.12f, 0.14f, 0.85f), new Vector2(0.58f, 0.08f), new Vector2(0.9f, 0.3f));
                    st.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 12f);
                }
                break;
            }
            case "stamp":
            {
                Kit.Prim(PrimitiveType.Cylinder, pos + Vector3.up * 0.1f, new Vector3(0.05f, 0.06f, 0.05f), "wood", default(Vector3), shotRoot);
                Kit.Box(pos + Vector3.up * 0.025f, new Vector3(0.09f, 0.05f, 0.06f), "dark", 0f, false, default(Vector3), shotRoot);
                break;
            }
            case "lamp":
            {
                Lamp(shotRoot, p);
                Kit.Box(pos + Vector3.up * 0.6f, new Vector3(0.02f, 1.2f, 0.02f), "dark", 0f, false, default(Vector3), shotRoot);
                Kit.Prim(PrimitiveType.Cylinder, pos + Vector3.up * 0.05f, new Vector3(0.35f, 0.06f, 0.35f), "metal", default(Vector3), shotRoot);
                Kit.Prim(PrimitiveType.Sphere, pos - Vector3.up * 0.04f, Vector3.one * 0.12f, "bulb_y", default(Vector3), shotRoot);
                break;
            }
        }
    }

    // ---------------- P01: the end of the line (built once, far from the gym) ----------------

    void BuildVista()
    {
        vistaRoot = new GameObject("Vista").transform;
        Kit.Begin(vistaRoot, 21);
        var O = VistaO;
        var rnd = new System.Random(21);
        float R(float a, float b) { return a + (float)rnd.NextDouble() * (b - a); }
        // ground, railbed, rails and sleepers running away from the camera
        Kit.Box(O + new Vector3(0f, -0.1f, 80f), new Vector3(240f, 0.2f, 240f), "concrete", 6f);
        Kit.Box(O + new Vector3(0f, 0.02f, 40f), new Vector3(3.2f, 0.08f, 90f), "railbed", 3f);
        var nearRails = new GameObject("rails_near"); nearRails.transform.SetParent(vistaRoot, false);
        for (float z = -3.4f; z < 85f; z += 0.7f)
            Kit.Box(O + new Vector3(0f, 0.08f, z), new Vector3(2.4f, 0.1f, 0.22f), "wood", 1f, false, default(Vector3), z < 4f ? nearRails.transform : null);
        foreach (float x in new[] { -0.75f, 0.75f })
        {
            Kit.Box(O + new Vector3(x, 0.2f, 0.2f), new Vector3(0.08f, 0.14f, 7.2f), "metal", 0f, false, default(Vector3), nearRails.transform);
            Kit.Box(O + new Vector3(x, 0.2f, 44f), new Vector3(0.08f, 0.14f, 81f), "metal", 0f);
        }
        fgPropsVista.Add(nearRails);
        // buffer stop: the line ends here
        var buffer = new GameObject("buffer_stop"); buffer.transform.SetParent(vistaRoot, false);
        Kit.Box(O + new Vector3(0f, 0.85f, -3.1f), new Vector3(2.3f, 0.55f, 0.35f), "hazard", 1f, false, default(Vector3), buffer.transform);
        foreach (float x in new[] { -0.9f, 0.9f })
        {
            Kit.Box(O + new Vector3(x, 0.45f, -3.1f), new Vector3(0.22f, 0.9f, 0.3f), "dark", 0f, false, default(Vector3), buffer.transform);
            Kit.Box(O + new Vector3(x, 0.45f, -3.7f), new Vector3(0.18f, 0.12f, 1.2f), "dark", 0f, false, new Vector3(-35f, 0f, 0f), buffer.transform);
            Kit.Prim(PrimitiveType.Cylinder, O + new Vector3(x * 0.8f, 0.85f, -2.85f), new Vector3(0.28f, 0.08f, 0.28f), "metal", new Vector3(90f, 0f, 0f), buffer.transform);
        }
        fgPropsVista.Add(buffer);
        // the platform and the little old station on the left
        Kit.Box(O + new Vector3(-3.6f, 0.45f, 18f), new Vector3(3.6f, 0.9f, 44f), "platform", 3f);
        Kit.Box(O + new Vector3(-1.85f, 0.88f, 18f), new Vector3(0.12f, 0.06f, 44f), "hazard", 1f);
        Kit.Box(O + new Vector3(-9.5f, 3.2f, 12f), new Vector3(7f, 6.4f, 14f), "wall", 2f);
        Kit.Box(O + new Vector3(-9.5f, 6.55f, 12f), new Vector3(7.6f, 0.3f, 14.6f), "dark", 1f);
        Kit.Box(O + new Vector3(-5.95f, 5.2f, 12f), new Vector3(0.1f, 1.0f, 6.5f), "glow_sign_station", 0f, false, new Vector3(0f, 0f, 0f));
        for (int i = 0; i < 4; i++) Kit.Box(O + new Vector3(-5.97f, 2.6f, 7f + i * 3.4f), new Vector3(0.06f, 1.6f, 1.1f), "window", 1f);
        Kit.Box(O + new Vector3(-3.6f, 3.6f, 18f), new Vector3(3.2f, 0.12f, 30f), "corrugated", 2f);
        for (float z = 5f; z <= 31f; z += 6.5f) Kit.Cyl(O + new Vector3(-2.3f, 0.9f, z), 0.08f, 2.7f, "metal");
        // a commuter train resting at the platform, nose to the buffers
        var train = Props.PlaceFit("train__train-electric-city-a", O + new Vector3(0f, 0.2f, 30f), 90f, new Vector3(17f, 3.7f, 3f), vistaRoot);
        if (train == null) Log("missing train model");
        // rooftops of Hay Al-Sikka on both sides, with water tanks, dishes and laundry lines
        string[] wallMats = { "wall", "wall_far", "stone", "wall" };
        Color[] cloth = { MiniJson.Col("#F5B65E", Color.white), MiniJson.Col("#4FC3B0", Color.white), MiniJson.Col("#F2EFE8", Color.white), MiniJson.Col("#FFD18C", Color.white), MiniJson.Col("#E86A5C", Color.white) };
        for (int side = -1; side <= 1; side += 2)
            for (float z = 36f; z < 130f; z += R(7f, 10f))
                for (float x = 8f + R(0f, 2f); x < 70f; x += R(7f, 10f))
                {
                    float h = R(5f, 10f) + z * 0.02f, w = R(6f, 8.5f), dpt = R(6f, 8.5f);
                    Vector3 c = O + new Vector3(side * x, h * 0.5f, z);
                    Kit.Box(c, new Vector3(w, h, dpt), wallMats[rnd.Next(wallMats.Length)], 2.5f);
                    Kit.Box(c + Vector3.up * (h * 0.5f + 0.25f), new Vector3(w, 0.5f, dpt), "stone", 2f);
                    for (int k = 0; k < 3; k++) Kit.Box(c + new Vector3(R(-w * 0.35f, w * 0.35f), R(-h * 0.3f, h * 0.3f), -dpt * 0.5f - 0.02f), new Vector3(1f, 1.3f, 0.05f), "window", 1f);
                    if (rnd.NextDouble() < 0.55) Kit.Cyl(c + new Vector3(R(-2f, 2f), h * 0.5f + 0.5f, R(-2f, 2f)), 0.6f, 1.2f, "metal");
                    if (rnd.NextDouble() < 0.4) Kit.Prim(PrimitiveType.Sphere, c + new Vector3(R(-2f, 2f), h * 0.5f + 1.1f, -dpt * 0.3f), new Vector3(0.9f, 0.9f, 0.25f), "tiles_white", new Vector3(-20f, side * 30f, 0f));
                    if (rnd.NextDouble() < 0.45)
                    {
                        // a laundry line across the front of the house
                        float ly = R(-h * 0.2f, h * 0.3f);
                        Vector3 a = c + new Vector3(-w * 0.45f, ly, -dpt * 0.5f - 0.6f), b = c + new Vector3(w * 0.45f, ly, -dpt * 0.5f - 0.6f);
                        Kit.Box((a + b) * 0.5f, new Vector3(w * 0.9f, 0.02f, 0.02f), "dark", 0f);
                        for (int k = 0; k < 5; k++)
                        {
                            var q = Kit.Prim(PrimitiveType.Cube, Vector3.Lerp(a, b, 0.1f + k * 0.2f) + Vector3.down * 0.35f, new Vector3(0.55f, 0.65f, 0.02f), "tiles_white");
                            var r = q.GetComponent<Renderer>(); var mpb = new MaterialPropertyBlock(); mpb.SetColor("_Color", cloth[rnd.Next(cloth.Length)]); r.SetPropertyBlock(mpb);
                        }
                    }
                }
        // the minaret, right third, with the sun just behind it
        Vector3 m = O + new Vector3(15f, 0f, 78f);
        Kit.Cyl(m, 1.7f, 27f, "stone");
        Kit.Cyl(m + Vector3.up * 21f, 2.5f, 0.6f, "stone");
        Kit.Cyl(m + Vector3.up * 27f, 1.25f, 4.5f, "wall");
        Kit.Cyl(m + Vector3.up * 31.5f, 1.6f, 0.4f, "stone");
        Kit.Prim(PrimitiveType.Sphere, m + Vector3.up * 33f, new Vector3(2.2f, 3.2f, 2.2f), "dome_gold");
        Kit.Cyl(m + Vector3.up * 34.4f, 0.07f, 1.6f, "dome_gold");
        // the city beyond
        for (int i = 0; i < 10; i++)
            Props.PlaceH("city-industrial__building-" + "abcdefghij"[i], O + new Vector3(-70f + i * 15f + R(-3f, 3f), 0f, 125f + R(0f, 15f)), R(0f, 360f), R(18f, 30f), vistaRoot);
        // sky and sun
        Picture(vistaRoot, Gradient(MiniJson.Col("#FFB066", Color.white), MiniJson.Col("#5B4A6B", Color.blue)), O + new Vector3(0f, 40f, 158f), new Vector2(420f, 120f), Color.white);
        Picture(vistaRoot, Disc(MiniJson.Col("#FFE3B0", Color.white)), O + new Vector3(36f, 26f, 152f), new Vector2(30f, 30f), Color.white);
        Picture(vistaRoot, Disc(MiniJson.Col("#FFB066", Color.white)), O + new Vector3(36f, 26f, 153f), new Vector2(90f, 90f), new Color(1f, 1f, 1f, 0.45f));
        // people walking home along the tracks
        var npcs = Candidates().Where(c => c.id.StartsWith("NPC:")).ToList();
        for (int i = 0; i < 4 && npcs.Count > 0; i++)
        {
            var a = MakeActor("walker" + i, npcs[(i * 2 + 1) % npcs.Count], O + new Vector3(i % 2 == 0 ? -2.6f : 2.2f, i % 2 == 0 ? 0.9f : 0f, 26f + i * 5f), 180f + R(-15f, 15f), R(1.6f, 1.8f), "NpcWalk", R(0f, 1f), vistaRoot);
            Freeze(a);
        }
        vistaRoot.gameObject.SetActive(true);
    }

    readonly List<GameObject> fgPropsVista = new List<GameObject>();

}
