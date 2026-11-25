using UnityEngine;

// All gameplay numbers live here so they are easy to tune in one place.
// Contact times are fractions of the clip (0..1). They are first estimates and need a visual check.

public class AttackDef
{
    public string state;          // animator state / clip name
    public float speed = 1f;      // playback rate
    public float[] contacts;      // normalized contact moments
    public float[] damage;        // damage per contact
    public float end = 0.85f;     // normalized time when the attack is over
    public float reach = 1.7f;    // metres from attacker centre to target surface
    public float knockback = 2.5f;
    public bool heavy;
    public bool wide;             // hits all around, not just in front
    public float skip;            // start this far into the clip (cuts slow wind-up so the punch comes out faster)

    public AttackDef(string state, float speed, float[] contacts, float[] damage, float end, float reach, float knockback, bool heavy)
    {
        this.state = state; this.speed = speed; this.contacts = contacts; this.damage = damage;
        this.end = end; this.reach = reach; this.knockback = knockback; this.heavy = heavy;
    }
}

public enum EType { Basic, Fast, Heavy, Boss, WorkshopBoss, FinalBoss, Thrower }

public static class Tuning
{
    // ---------- Player attacks ----------
    public static readonly AttackDef P_Jab = new AttackDef("Jab", 2.2f, new[] { 0.30f }, new[] { 8f }, 0.62f, 1.05f, 2.0f, false) { skip = 0.18f };
    public static readonly AttackDef P_JabCross = new AttackDef("JabCross", 2.0f, new[] { 0.22f, 0.50f }, new[] { 6f, 9f }, 0.70f, 1.05f, 2.5f, false) { skip = 0.13f };
    public static readonly AttackDef P_Hook = new AttackDef("Hook", 1.8f, new[] { 0.40f }, new[] { 16f }, 0.74f, 1.10f, 5.0f, true) { skip = 0.22f };
    public static readonly AttackDef P_Uppercut = new AttackDef("Uppercut", 1.8f, new[] { 0.42f }, new[] { 20f }, 0.76f, 1.10f, 6.0f, true) { skip = 0.22f };

    // Special: a wide uppercut that hits everyone close by. Needs a full energy bar.
    public static readonly AttackDef P_Special = new AttackDef("Uppercut", 1.1f, new[] { 0.42f }, new[] { 32f }, 0.85f, 2.3f, 9.0f, true) { wide = true };

    // ---------- Inventory ----------
    public const int MaxMedkits = 3;
    public const int MaxPowerUps = 1;
    public const float MedkitHeal = 45f;
    public const float PowerDuration = 8f;
    public const float PowerDamage = 1.6f;
    public const float PowerSpeed = 1.2f;
    public const float EnergyPerHit = 7f;
    public const float EnergyPerHitTaken = 4f;
    public const float EnergyPerParry = 20f;

    // ---------- Feel ----------
    public const float HitStopLight = 0.02f;   // tiny freeze when a punch lands (seconds of real time)
    public const float HitStopHeavy = 0.045f;
    public const float HitStopTaken = 0.0f;
    public const float PlayerStunScale = 0.65f; // the player recovers from hits faster than enemies
    public const float BurstAfter = 0.12f;      // dodge can cut a hit reaction short after this long

    // ---------- Weapons ----------
    public const int PipeHits = 8;
    public const float PipeReach = 0.55f;
    public const float PipeDamage = 1.5f;

    // ---------- Difficulty: Easy, Normal, Hard ----------
    public static readonly float[] EnemyDamageMult = { 0.6f, 1f, 1.35f };
    public static readonly float[] EnemyHealthMult = { 0.8f, 1f, 1.2f };
    public static readonly string[] DifficultyNames = { "Easy", "Normal", "Hard" };

    public static readonly AttackDef[] LightChain = { P_Jab, P_JabCross, P_Uppercut };   // left mouse, pressed repeatedly
    public static readonly AttackDef[] ComboString = { P_JabCross, P_Hook, P_Uppercut }; // F key

    public const float PlayerHealth = 120f;
    public const float PlayerWalk = 2.6f;
    public const float PlayerRun = 4.6f;
    public const float PlayerHeight = 1.8f;

    // ---------- Enemy attacks ----------
    static readonly AttackDef E_Jab = new AttackDef("Jab", 1.0f, new[] { 0.32f }, new[] { 7f }, 0.95f, 1.0f, 2.0f, false);
    static readonly AttackDef E_JabCross = new AttackDef("JabCross", 1.0f, new[] { 0.22f, 0.50f }, new[] { 5f, 7f }, 0.95f, 1.0f, 2.5f, false);

    static readonly AttackDef F_Jab = new AttackDef("Jab", 1.5f, new[] { 0.32f }, new[] { 5f }, 0.80f, 0.95f, 1.5f, false);
    static readonly AttackDef F_JabCross = new AttackDef("JabCross", 1.5f, new[] { 0.22f, 0.50f }, new[] { 4f, 5f }, 0.80f, 0.95f, 2.0f, false);

    static readonly AttackDef H_Hook = new AttackDef("Hook", 0.70f, new[] { 0.42f }, new[] { 15f }, 1.0f, 1.2f, 6.0f, true);
    static readonly AttackDef H_Uppercut = new AttackDef("Uppercut", 0.65f, new[] { 0.44f }, new[] { 19f }, 1.0f, 1.2f, 7.0f, true);

    public static readonly AttackDef B_Hook = new AttackDef("Hook", 0.85f, new[] { 0.42f }, new[] { 13f }, 0.75f, 1.35f, 5.0f, true);
    public static readonly AttackDef B_Uppercut = new AttackDef("Uppercut", 0.85f, new[] { 0.44f }, new[] { 17f }, 1.0f, 1.35f, 8.0f, true);
    public static readonly AttackDef B_Charge = new AttackDef("Run", 1f, new[] { 0f }, new[] { 22f }, 1f, 1.5f, 11f, true);

    public class Archetype
    {
        public string name; public float health, walk, run, height;
        public bool runsToTarget; public float stunScale; public bool lightArmorInAttack;
        public AttackDef[] moves; public float cdMin, cdMax; public float attackRange, holdDist;
        public float recoverPause; public float retreatTime; public float dodgeChance;
        public Color tint; public int score;
    }

    // ---------- Chapter difficulty and player count ----------
    // Enemies get tougher, hit harder and attack more often in each chapter.
    public static readonly float[] ChapterHealth = { 0.8f, 1.0f, 1.42f, 1.72f };   // chapter 0 (training) .. 3 (station)
    public static readonly float[] ChapterDamage = { 0.6f, 1.0f, 1.28f, 1.48f };
    public static readonly float[] ChapterTempo = { 1.0f, 1.0f, 1.28f, 1.43f };   // attack frequency
    // Co-op ready: set Players to 2 when the second boxer joins. Waves get extra enemies and enemies more health;
    // bosses scale more, and the final boss most of all.
    public static int Players = 1;
    public static float PlayerHealthScale(EType t)
    {
        int extra = Mathf.Max(0, Players - 1);
        if (t == EType.FinalBoss) return 1f + 1.0f * extra;
        if (IsBoss(t)) return 1f + 0.75f * extra;
        return 1f + 0.35f * extra;
    }
    public static int ExtraEnemies(int waveSize) { return Mathf.RoundToInt(Mathf.Max(0, Players - 1) * waveSize * 0.5f); }
    public static int Ch(int chapter) { return Mathf.Clamp(chapter, 0, 3); }

    public static bool IsBoss(EType t) { return t == EType.Boss || t == EType.WorkshopBoss || t == EType.FinalBoss; }

    public static Archetype Get(EType t)
    {
        switch (t)
        {
            case EType.Thrower:
                return new Archetype
                {
                    name = "Thrower", health = 48f, walk = 2.3f, run = 3.4f, height = 1.8f,
                    stunScale = 1f, moves = new[] { E_Jab }, cdMin = 3.5f, cdMax = 5f,
                    tint = new Color(1f, 0.83f, 0.55f), score = 175
                };
            case EType.WorkshopBoss:
                // Dirgham: a slow, very tough mechanic; big hits and long charges
                return new Archetype
                {
                    name = "Dirgham", health = 430f, walk = 2.1f, run = 9.0f, height = 2.3f, runsToTarget = false,
                    stunScale = 0.6f, moves = new[] { H_Hook, B_Uppercut }, cdMin = 1.8f, cdMax = 2.5f,
                    attackRange = 0.7f, holdDist = 2.6f, tint = Color.white, score = 1500
                };
            case EType.FinalBoss:
                // Nader: the gang leader; fast, relentless, the hardest fight in the game
                return new Archetype
                {
                    name = "Nader", health = 520f, walk = 2.9f, run = 10.5f, height = 2.15f, runsToTarget = false,
                    stunScale = 0.65f, moves = new[] { B_Hook, B_Uppercut, F_JabCross }, cdMin = 1.1f, cdMax = 1.7f,
                    attackRange = 0.6f, holdDist = 2.4f, dodgeChance = 0.25f, tint = Color.white, score = 2500
                };
            case EType.Fast:
                return new Archetype
                {
                    name = "Fast", health = 38f, walk = 3.0f, run = 4.2f, height = 1.72f, runsToTarget = true,
                    stunScale = 1.1f, moves = new[] { F_Jab, F_JabCross }, cdMin = 0.9f, cdMax = 1.5f,
                    attackRange = 0.38f, holdDist = 3.4f, recoverPause = 0f, retreatTime = 0.9f, dodgeChance = 0.3f,
                    tint = Color.white, score = 150
                };
            case EType.Heavy:
                return new Archetype
                {
                    name = "Heavy", health = 125f, walk = 1.7f, run = 1.7f, height = 2.05f, runsToTarget = false,
                    stunScale = 0.6f, lightArmorInAttack = true, moves = new[] { H_Hook, H_Uppercut }, cdMin = 2.4f, cdMax = 3.2f,
                    attackRange = 0.55f, holdDist = 3.0f, recoverPause = 0.7f, retreatTime = 0f, dodgeChance = 0f,
                    tint = Color.white, score = 300
                };
            case EType.Boss:
                return new Archetype
                {
                    name = "Market Boss", health = 340f, walk = 2.5f, run = 9.5f, height = 2.25f, runsToTarget = false,
                    stunScale = 0.7f, moves = new[] { B_Hook, B_Uppercut }, cdMin = 1.6f, cdMax = 2.2f,
                    attackRange = 0.65f, holdDist = 2.5f, tint = Color.white, score = 1000
                };
            default:
                return new Archetype
                {
                    name = "Basic", health = 62f, walk = 2.3f, run = 3.4f, height = 1.8f, runsToTarget = false,
                    stunScale = 1f, moves = new[] { E_Jab, E_JabCross }, cdMin = 1.6f, cdMax = 2.4f,
                    attackRange = 0.42f, holdDist = 2.8f, recoverPause = 0.25f, retreatTime = 0f, dodgeChance = 0f,
                    tint = Color.white, score = 100
                };
        }
    }

    // ---------- Boss ----------
    public const float BossChargeCooldown = 5.5f;
    public const float BossChargeCooldownEnraged = 3.2f;
    public const float BossTelegraph = 0.95f;
    public const float BossTelegraphEnraged = 0.75f;
    public const float BossChargeTime = 1.05f;
    public const float BossRecoverAfterCharge = 1.5f;
    public const float BossRecoverAfterCombo = 1.0f;

    // ---------- Level ----------
    public const int MaxAttackers = 2;           // enemies allowed to attack at the same time
}
