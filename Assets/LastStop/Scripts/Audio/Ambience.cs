using UnityEngine;

// Background music and ambience from the files in Assets/LastStop/Audio/Music.
// menu*  -> main menu, fight* -> during fights, anything else -> exploring, ambience* -> looping street sound.
// If only one track exists it is used everywhere. Two sources cross-fade so changes are smooth.
public class Ambience : MonoBehaviour
{
    public static Ambience I;
    AudioSource a, b, amb, crowd, cheer;
    float nextCheer;
    AudioSource current;
    AudioClip menu, calm, fight;
    enum Mode { Menu, Calm, Fight }
    Mode mode = Mode.Menu;
    float fade = 1f;

    public static Ambience Create()
    {
        var go = new GameObject("Ambience");
        return go.AddComponent<Ambience>();
    }

    void Awake()
    {
        I = this;
        var ga = GameAssets.I;
        if (ga != null)
        {
            calm = ga.musicCalm != null ? ga.musicCalm : (ga.musicFight != null ? ga.musicFight : ga.musicMenu);
            menu = ga.musicMenu != null ? ga.musicMenu : calm;
            fight = ga.musicFight != null ? ga.musicFight : calm;
        }
        a = NewSource(); b = NewSource();
        amb = NewSource();
        if (ga != null && ga.musicAmbience != null) { amb.clip = ga.musicAmbience; amb.Play(); }
        // a crowd watching the fight from the sides: quiet chatter that swells while you fight
        crowd = NewSource(); cheer = NewSource(); cheer.loop = false;
        if (ga != null && ga.crowdLoops != null && ga.crowdLoops.Length > 0)
        {
            crowd.clip = ga.crowdLoops[GameManager.Chapter % ga.crowdLoops.Length];
            crowd.time = Random.Range(0f, crowd.clip.length * 0.8f);
            crowd.Play();
        }
        current = a;
        Switch(menu);
    }

    void OnDestroy() { if (I == this) I = null; }

    AudioSource NewSource()
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.loop = true; s.spatialBlend = 0f; s.playOnAwake = false; s.volume = 0f; s.ignoreListenerPause = true;
        return s;
    }

    void Switch(AudioClip clip)
    {
        if (clip == null) return;
        if (current.clip == clip && current.isPlaying) return;
        var other = current == a ? b : a;
        other.clip = clip;
        other.volume = 0f;
        other.Play();
        current = other;
        fade = 0f;
    }

    // a short cheer from the onlookers (after a knockout), never more than one every few seconds
    public void Cheer(float strength = 1f)
    {
        var ga = GameAssets.I;
        if (ga == null || ga.crowdCheers == null || ga.crowdCheers.Length == 0 || Time.unscaledTime < nextCheer || cheer.isPlaying) return;
        nextCheer = Time.unscaledTime + 5f;
        cheer.clip = ga.crowdCheers[Random.Range(0, ga.crowdCheers.Length)];
        cheer.time = Random.Range(0f, Mathf.Max(0f, cheer.clip.length - 5f));
        cheer.volume = Controls.SfxVolume * 0.22f * strength;
        cheer.Play();
        cheerStop = Time.unscaledTime + Random.Range(3.5f, 5f);
    }
    float cheerStop;

    public void SetMenu() { mode = Mode.Menu; Switch(menu); }
    public void SetFight(bool on) { mode = on ? Mode.Fight : Mode.Calm; Switch(on ? fight : calm); }

    void Update()
    {
        float target = Controls.MusicVolume * (Time.timeScale == 0f ? 0.4f : 1f) * 0.7f;
        fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime * 0.8f);
        var other = current == a ? b : a;
        current.volume = target * fade;
        other.volume = target * (1f - fade);
        if (fade >= 1f && other.isPlaying) other.Stop();
        if (amb.clip != null) amb.volume = Controls.MusicVolume * (mode == Mode.Fight ? 0.25f : 0.45f);
        if (crowd.clip != null)
        {
            float want = Controls.SfxVolume * (mode == Mode.Fight ? 0.16f : mode == Mode.Calm ? 0.05f : 0f) * (Time.timeScale == 0f ? 0.3f : 1f);
            crowd.volume = Mathf.MoveTowards(crowd.volume, want, Time.unscaledDeltaTime * 0.12f);
        }
        if (cheer.isPlaying && Time.unscaledTime > cheerStop)
        {
            cheer.volume = Mathf.MoveTowards(cheer.volume, 0f, Time.unscaledDeltaTime * 0.3f);
            if (cheer.volume <= 0.001f) cheer.Stop();
        }
    }
}
