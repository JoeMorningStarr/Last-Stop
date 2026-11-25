using UnityEngine;

// What the boxer carries: medkits to heal later, a power-up to fire when needed, and an energy bar for the special.
public class Inventory : MonoBehaviour
{
    public int medkits;
    public int powerUps;
    public float energy;       // 0..100
    public float powerLeft;    // seconds of active power-up

    public bool PowerActive { get { return powerLeft > 0f; } }
    public bool SpecialReady { get { return energy >= 100f; } }

    Fighter f; Light glow; bool announcedReady;

    public void Init(Fighter fighter)
    {
        f = fighter;
        var go = new GameObject("PowerGlow");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 1.2f, 0.3f);
        glow = go.AddComponent<Light>();
        glow.type = LightType.Point; glow.color = new Color(1f, 0.85f, 0.25f); glow.range = 4f; glow.intensity = 0f; glow.shadows = LightShadows.None;
    }

    static void Say(string msg) { if (GameManager.I != null) GameManager.I.Notify(msg); }

    public bool AddMedkit()
    {
        if (medkits >= Tuning.MaxMedkits) return false;
        medkits++;
        return true;
    }

    public bool AddPower()
    {
        if (powerUps >= Tuning.MaxPowerUps) return false;
        powerUps++;
        return true;
    }

    public void AddEnergy(float amount)
    {
        if (f == null || !f.Alive) return;
        energy = Mathf.Clamp(energy + amount, 0f, 100f);
        if (SpecialReady && !announcedReady)
        {
            announcedReady = true;
            if (GameManager.I != null)
                GameManager.I.Notify(Loc.F("SPECIAL READY!  Press {0} / {1} for a POWER PUNCH that hits every enemy around you",
                                     Controls.KeyLabel(Controls.Key(Act.Special)), Controls.PadLabel(Controls.PadBinding(Act.Special))), 4f);
            Sfx.Play(Sfx.Kind.Power, 0.6f);
        }
    }

    public void SpendSpecial()
    {
        energy = 0f; announcedReady = false;
        Sfx.Play(Sfx.Kind.Special);
        if (f != null) f.Flash(new Color(0.5f, 0.8f, 1f), 1f);
        if (GameManager.I != null && f != null) GameManager.I.SpecialBlast(f.transform.position);
    }

    public bool UseMedkit()
    {
        if (f == null || !f.Alive) return false;
        if (medkits <= 0) { Say("NO MEDKITS"); return false; }
        if (f.health >= f.maxHealth) { Say("HEALTH IS FULL"); return false; }
        medkits--;
        f.health = Mathf.Min(f.maxHealth, f.health + Tuning.MedkitHeal);
        f.Flash(new Color(0.3f, 1f, 0.45f), 1f);
        Sfx.Play(Sfx.Kind.Medkit);
        return true;
    }

    public bool UsePower()
    {
        if (f == null || !f.Alive) return false;
        if (PowerActive) return false;
        if (powerUps <= 0) { Say("NO POWER-UP"); return false; }
        powerUps--;
        powerLeft = Tuning.PowerDuration;
        f.damageMult = Tuning.PowerDamage;
        f.speedMult = Tuning.PowerSpeed;
        f.tint = new Color(1f, 0.93f, 0.72f);
        Sfx.Play(Sfx.Kind.Power);
        Say("POWER UP!");
        return true;
    }

    void Update()
    {
        if (f == null) return;
        if (powerLeft > 0f)
        {
            powerLeft -= Time.deltaTime;
            if (glow != null) glow.intensity = 2.2f + 0.8f * Mathf.Sin(Time.time * 12f);
            if (powerLeft <= 0f || !f.Alive)
            {
                powerLeft = 0f;
                f.damageMult = 1f; f.speedMult = 1f; f.tint = Color.white;
                if (glow != null) glow.intensity = 0f;
            }
        }
    }
}
