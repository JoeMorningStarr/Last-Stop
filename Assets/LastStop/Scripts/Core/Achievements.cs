using UnityEngine;

// Achievements, saved between sessions. A banner shows when one unlocks.
public static class Achievements
{
    public class Entry { public string id, title, desc; }

    public static readonly Entry[] All =
    {
        new Entry { id = "graduate", title = "Graduate", desc = "Finish Coach Salim's training." },
        new Entry { id = "first_ko", title = "First Round", desc = "Knock out your first gang member." },
        new Entry { id = "combo15", title = "Combo Artist", desc = "Land a 15-hit combo." },
        new Entry { id = "parry5", title = "Iron Guard", desc = "Parry 5 attacks in one run." },
        new Entry { id = "untouchable", title = "Untouchable", desc = "Clear a fight without taking damage." },
        new Entry { id = "blast3", title = "Power Punch", desc = "Hit 3 enemies with one Special." },
        new Entry { id = "crates", title = "Crate Smasher", desc = "Break every crate in the market." },
        new Entry { id = "explorer", title = "Explorer", desc = "Find both secret yards in the market." },
        new Entry { id = "champion", title = "Market Champion", desc = "Defeat Shaheen, the market boss." },
        new Entry { id = "dirgham", title = "Grease Monkey", desc = "Defeat Dirgham in his workshop." },
        new Entry { id = "nader", title = "Last Stop", desc = "Defeat Nader at the station." },
        new Entry { id = "rank_s", title = "Legend of the Market", desc = "Finish the market with an S rank." },
    };

    public static bool Has(string id) { return PlayerPrefs.GetInt("ach_" + id, 0) == 1; }

    public static int Count
    {
        get { int n = 0; foreach (var e in All) if (Has(e.id)) n++; return n; }
    }

    public static void Unlock(string id)
    {
        if ((GameManager.I != null && GameManager.I.DeveloperTestRun) || Has(id)) return;
        PlayerPrefs.SetInt("ach_" + id, 1);
        PlayerPrefs.Save();
        foreach (var e in All)
            if (e.id == id && GameManager.I != null) GameManager.I.AchievementUnlocked(e);
    }

    public static void ResetAll()
    {
        foreach (var e in All) PlayerPrefs.DeleteKey("ach_" + e.id);
        PlayerPrefs.Save();
    }
}
