using System.Collections.Generic;
using UnityEngine;

// Sound effects. Uses the Kenney CC0 sounds in Audio/SFX (grouped by file name, e.g. hit_0..hit_4)
// and falls back to small generated sounds when a group is missing.
public class Sfx : MonoBehaviour
{
    public enum Kind { Swing, Hit, HeavyHit, Block, Dodge, KO, Warning, Clear, Win, Lose, Click, Break, Pickup, Parry, Medkit, Power, Special, Flap, Meow, Step, Crate, Coins, Back, Hover, RunLoop, AmbMetal, AmbHammer, AmbGrind, AmbSaw, TrainPass, TrainHorn, AmbHum, AmbCoins, AmbPot, AmbCreak }

    static Sfx inst;
    readonly Dictionary<Kind, AudioClip> clips = new Dictionary<Kind, AudioClip>();
    readonly Dictionary<Kind, List<AudioClip>> files = new Dictionary<Kind, List<AudioClip>>();
    readonly Dictionary<Kind, int> lastIndex = new Dictionary<Kind, int>();

    static readonly Dictionary<string, Kind> Prefix = new Dictionary<string, Kind>
    {
        { "swing", Kind.Swing }, { "hit", Kind.Hit }, { "heavy", Kind.HeavyHit }, { "block", Kind.Block }, { "dodge", Kind.Dodge },
        { "ko", Kind.KO }, { "warn", Kind.Warning }, { "clear", Kind.Clear }, { "win", Kind.Win }, { "lose", Kind.Lose },
        { "click", Kind.Click }, { "break", Kind.Break }, { "pickup", Kind.Pickup }, { "parry", Kind.Parry }, { "medkit", Kind.Medkit },
        { "power", Kind.Power }, { "special", Kind.Special }, { "flap", Kind.Flap }, { "step", Kind.Step }, { "crate", Kind.Crate },
        { "coins", Kind.Coins }, { "back", Kind.Back }, { "hover", Kind.Hover }, { "runloop", Kind.RunLoop },
        { "ambmetal", Kind.AmbMetal }, { "ambhammer", Kind.AmbHammer }, { "ambgrind", Kind.AmbGrind }, { "ambsaw", Kind.AmbSaw },
        { "trainpass", Kind.TrainPass }, { "trainhorn", Kind.TrainHorn }, { "ambhum", Kind.AmbHum },
        { "ambcoins", Kind.AmbCoins }, { "ambpot", Kind.AmbPot }, { "ambcreak", Kind.AmbCreak },
    };
    readonly Dictionary<Kind, float> lastPlayed = new Dictionary<Kind, float>();
    AudioSource[] sources;
    int next;
    const int Rate = 22050;

    public static void Create()
    {
        if (inst != null) return;
        var go = new GameObject("Sfx");
        inst = go.AddComponent<Sfx>();
    }

    void Awake()
    {
        inst = this;
        sources = new AudioSource[10];
        for (int i = 0; i < sources.Length; i++)
        {
            sources[i] = gameObject.AddComponent<AudioSource>();
            sources[i].playOnAwake = false;
            sources[i].spatialBlend = 0f;
        }
        clips[Kind.Swing] = Noise("swing", 0.14f, 0.10f, 0.35f, 0.25f, true);
        clips[Kind.Hit] = Noise("hit", 0.12f, 0.45f, 0.05f, 0.8f, false);
        clips[Kind.HeavyHit] = Noise("heavyhit", 0.22f, 0.30f, 0.02f, 1.0f, false);
        clips[Kind.Block] = Noise("block", 0.07f, 0.9f, 0.3f, 0.5f, false);
        clips[Kind.Dodge] = Noise("dodge", 0.2f, 0.05f, 0.5f, 0.2f, true);
        clips[Kind.KO] = Noise("ko", 0.4f, 0.2f, 0.01f, 0.9f, false);
        clips[Kind.Warning] = Tone("warning", new[] { 440f, 0f, 440f, 0f, 440f }, 0.11f, 0.35f);
        clips[Kind.Clear] = Tone("clear", new[] { 523f, 659f, 784f }, 0.11f, 0.3f);
        clips[Kind.Win] = Tone("win", new[] { 523f, 659f, 784f, 1047f, 784f, 1047f }, 0.16f, 0.3f);
        clips[Kind.Lose] = Tone("lose", new[] { 392f, 330f, 262f, 196f }, 0.24f, 0.3f);
        clips[Kind.Break] = Noise("break", 0.3f, 0.6f, 0.08f, 0.9f, false);
        clips[Kind.Pickup] = Tone("pickup", new[] { 784f, 1175f }, 0.08f, 0.3f);
        clips[Kind.Parry] = Tone("parry", new[] { 1568f, 2093f }, 0.06f, 0.35f);
        clips[Kind.Medkit] = Tone("medkit", new[] { 523f, 784f, 1047f }, 0.07f, 0.3f);
        clips[Kind.Power] = Tone("power", new[] { 392f, 523f, 659f, 784f, 1047f }, 0.06f, 0.32f);
        clips[Kind.Special] = Noise("special", 0.5f, 0.5f, 0.02f, 1.0f, false);
        clips[Kind.Flap] = Noise("flap", 0.35f, 0.35f, 0.25f, 0.35f, true);
        clips[Kind.Meow] = Tone("meow", new[] { 700f, 900f, 650f }, 0.09f, 0.18f);
        clips[Kind.Click] = Tone("click", new[] { 880f }, 0.05f, 0.25f);

        var ga = GameAssets.I;
        if (ga != null && ga.sfx != null)
        {
            foreach (var c in ga.sfx)
            {
                if (c == null) continue;
                int us = c.name.LastIndexOf('_');
                string pre = us > 0 ? c.name.Substring(0, us) : c.name;
                Kind k;
                if (!Prefix.TryGetValue(pre, out k)) continue;
                List<AudioClip> list;
                if (!files.TryGetValue(k, out list)) { list = new List<AudioClip>(); files[k] = list; }
                list.Add(c);
            }
        }
    }

    void OnDestroy() { if (inst == this) inst = null; }

    public static void Play(Kind k, float volume = 1f)
    {
        if (inst == null) return;
        AudioClip c = null;
        List<AudioClip> list;
        if (inst.files.TryGetValue(k, out list) && list.Count > 0)
        {
            // pick a random variation, never the same one twice in a row
            int last; inst.lastIndex.TryGetValue(k, out last);
            int i = Random.Range(0, list.Count);
            if (list.Count > 1 && i == last) i = (i + 1) % list.Count;
            inst.lastIndex[k] = i;
            c = list[i];
        }
        else if (k == Kind.Meow || k == Kind.Step || k == Kind.RunLoop) return; // no generated fallback for these
        else
        {
            if (k == Kind.Crate) k = Kind.Hit;
            else if (k == Kind.Coins) k = Kind.Pickup;
            else if (k == Kind.Back || k == Kind.Hover) k = Kind.Click;
            inst.clips.TryGetValue(k, out c);
        }
        if (c == null) return;
        // Voice limit: the same sound cannot restart within 40 ms.
        float lastT;
        if (inst.lastPlayed.TryGetValue(k, out lastT) && Time.unscaledTime - lastT < 0.04f) return;
        inst.lastPlayed[k] = Time.unscaledTime;
        var s = inst.sources[inst.next];
        inst.next = (inst.next + 1) % inst.sources.Length;
        s.pitch = (k == Kind.Hit || k == Kind.HeavyHit || k == Kind.Swing || k == Kind.Step || k == Kind.Block) ? Random.Range(0.92f, 1.08f) : 1f;
        s.PlayOneShot(c, volume * Controls.SfxVolume);
    }

    // A random file of a group, or null.
    public static AudioClip Pick(Kind k)
    {
        List<AudioClip> list;
        if (inst == null || !inst.files.TryGetValue(k, out list) || list.Count == 0) return null;
        return list[Random.Range(0, list.Count)];
    }

    // A sound placed in the world: loud near it, fading with distance (workshop bangs, trains).
    public static AudioSource PlayAt(Kind k, Vector3 pos, float volume = 1f, float minDist = 4f, float maxDist = 35f, float pitchJitter = 0.06f)
    {
        var c = Pick(k);
        if (c == null) return null;
        var go = new GameObject("Sfx3D_" + k);
        go.transform.position = pos;
        var s = go.AddComponent<AudioSource>();
        s.clip = c; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = minDist; s.maxDistance = maxDist;
        s.dopplerLevel = 0f; s.volume = volume * Controls.SfxVolume; s.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        s.Play();
        Destroy(go, c.length / Mathf.Max(0.1f, s.pitch) + 0.1f);
        return s;
    }

    // First file of a group (used for looping sounds such as the running loop).
    public static AudioClip Clip(Kind k)
    {
        List<AudioClip> list;
        if (inst != null && inst.files.TryGetValue(k, out list) && list.Count > 0) return list[0];
        return null;
    }

    // Filtered noise burst. lpStart/lpEnd are one-pole low-pass coefficients (0..1, higher = brighter).
    static AudioClip Noise(string name, float dur, float lpStart, float lpEnd, float vol, bool swell)
    {
        int n = Mathf.Max(1, (int)(dur * Rate));
        var data = new float[n];
        float y = 0f;
        var rng = new System.Random(name.GetHashCode());
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float a = Mathf.Lerp(lpStart, lpEnd, t);
            float x = (float)(rng.NextDouble() * 2.0 - 1.0);
            y += a * (x - y);
            float env = swell ? Mathf.Sin(t * Mathf.PI) : Mathf.Pow(1f - t, 2.2f);
            data[i] = Mathf.Clamp(y * env * vol * 2.2f, -1f, 1f);
        }
        var clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip Tone(string name, float[] freqs, float each, float vol)
    {
        int per = Mathf.Max(1, (int)(each * Rate));
        var data = new float[per * freqs.Length];
        for (int k = 0; k < freqs.Length; k++)
        {
            for (int i = 0; i < per; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, i / 200f) * Mathf.Pow(1f - i / (float)per, 1.5f);
                float f = freqs[k];
                float s = f <= 0f ? 0f : Mathf.Sin(2f * Mathf.PI * f * t) * 0.7f + Mathf.Sin(4f * Mathf.PI * f * t) * 0.2f;
                data[k * per + i] = s * env * vol;
            }
        }
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
