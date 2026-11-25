using System.Collections.Generic;
using UnityEngine;

// Filled in by the editor menu "Last Stop > Build Scene" and loaded at runtime from Resources.
public class GameAssets : ScriptableObject
{
    // Raise together with the editor setup whenever the setup must run again.
    public const int RequiredVersion = 24;

    [Header("Characters")]
    public GameObject playerModel;
    public GameObject player2Model;   // the second boxer (co-op): Art/Characters/Player2@Idle.fbx
    public Material player2Mat;
    public GameObject basicModel;
    public GameObject fastModel;
    public GameObject heavyModel;
    public GameObject bossModel, workshopBossModel, finalBossModel;
    public GameObject npcModel;
    public GameObject[] npcModels;   // Mixamo townspeople (Art/Characters/NPC), each with its own materials
    public GameObject[] props;   // Kenney models in Art/Props, named <kit>__<model>
    public RuntimeAnimatorController fighterController;
    public int setupVersion;
    public Material playerMat, basicMat, fastMat, heavyMat, bossMat, workshopBossMat, finalBossMat;
    public Material[] npcMats;

    [Header("Market")]
    public Material[] mats;          // looked up by name with M("floor") etc.
    public Texture2D titleArabic;

    [Header("Audio")]
    public AudioClip[] sfx;
    public AudioClip musicMenu, musicCalm, musicFight, musicAmbience;
    public AudioClip[] crowdLoops, crowdCheers;   // Audio/Crowd: loop_* under the fights, cheer_* after a knockout

    [Header("UI")]
    public Font uiFont;
    public Sprite spPanel, spBarBg, spBarFill, spButton, spSlot, spBadge, spVignette;
    public Texture2D ringTex;
    public Texture2D menuHero, menuBoss;
    public Texture2D portraitDirgham, portraitNader;
    public Texture2D portrait, portraitCoach, portraitBoss, iconMedkit, iconBolt, iconPause;

    Dictionary<string, Material> lookup;
    static Material fallback;

    public Material M(string name)
    {
        if (lookup == null)
        {
            lookup = new Dictionary<string, Material>();
            if (mats != null) foreach (var m in mats) if (m != null) lookup[m.name] = m;
        }
        Material r;
        if (name != null && lookup.TryGetValue(name, out r)) return r;
        if (fallback == null)
        {
            var sh = Shader.Find("Standard");
            if (sh != null) fallback = new Material(sh);
        }
        return fallback;
    }

    static GameAssets _instance;
    public static GameAssets I
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<GameAssets>("GameAssets");
            return _instance;
        }
    }
}
