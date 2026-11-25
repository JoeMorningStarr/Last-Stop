using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Motion and feedback (feature/pro-ui): smooth screen transitions, staggered main-menu entrance,
// selection glide, hit and parry flashes, counting score, boss damage trail, fade-in at scene start.
// Everything runs on unscaled time so it stays smooth during hit-stop and pause.
public partial class HUD
{
    // ---------------- easing ----------------
    static float EaseOut(float k) { k = Mathf.Clamp01(k); return 1f - Mathf.Pow(1f - k, 3f); }

    // ---------------- screen transitions ----------------
    GameObject fxLastScreen; float fxScreenTime = 99f; CanvasGroup fxScreenGroup; RectTransform fxScreenRect;

    void UpdateScreenTransition()
    {
        GameObject screen = ActiveScreen();
        if (screen != fxLastScreen)
        {
            fxLastScreen = screen;
            fxScreenTime = 0f;
            fxScreenGroup = null; fxScreenRect = null;
            if (screen != null)
            {
                fxScreenGroup = screen.GetComponent<CanvasGroup>();
                if (fxScreenGroup == null) fxScreenGroup = screen.AddComponent<CanvasGroup>();
                // animate the first child (the card or composition), so the full-screen shade only fades
                fxScreenRect = screen.transform.childCount > 0 ? screen.transform.GetChild(screen.transform.childCount > 1 ? 1 : 0) as RectTransform : null;
                if (screen == menuPanel) menuEnterTime = 0f;
            }
        }
        if (fxScreenGroup == null) return;
        fxScreenTime += Time.unscaledDeltaTime;
        float k = EaseOut(fxScreenTime / 0.28f);
        fxScreenGroup.alpha = Mathf.Lerp(0f, 1f, k);
        if (fxScreenRect != null && fxLastScreen != endPanel) fxScreenRect.localScale = Vector3.one * Mathf.Lerp(0.975f, 1f, k);
    }

    // ---------------- main menu: staggered entrance + selection glide ----------------
    readonly List<RectTransform> menuItems = new List<RectTransform>();
    float menuEnterTime = 99f;

    void CollectMenuItems()
    {
        if (menuItems.Count > 0 || menuPanel == null) return;
        foreach (var b in menuPanel.GetComponentsInChildren<Button>(true))
            if (b.name == "MenuChoice") menuItems.Add(b.transform as RectTransform);
    }

    void UpdateMenuMotion()
    {
        CollectMenuItems();
        if (menuPanel == null || !menuPanel.activeInHierarchy) return;
        menuEnterTime += Time.unscaledDeltaTime;
        var es = UnityEngine.EventSystems.EventSystem.current;
        GameObject sel = es != null ? es.currentSelectedGameObject : null;
        for (int i = 0; i < menuItems.Count; i++)
        {
            var item = menuItems[i];
            if (item == null) continue;
            var label = item.GetComponentInChildren<Text>();
            if (label == null) continue;
            // entrance: each row slides in 60 ms after the one above
            float k = EaseOut((menuEnterTime - 0.15f - i * 0.06f) / 0.35f);
            // selection: the chosen row glides right and turns amber
            bool on = sel == item.gameObject;
            var rt = label.rectTransform;
            float targetX = Rtl.Dir * (30f + (on ? 14f : 0f));
            float x = Mathf.Lerp(rt.anchoredPosition.x, targetX, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f));
            rt.anchoredPosition = new Vector2(x - Rtl.Dir * (1f - k) * 40f, rt.anchoredPosition.y);
            var c = Color.Lerp(label.color, on ? UITheme.Amber : UITheme.Text, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 12f));
            c.a = k;
            label.color = c;
        }
    }

    // ---------------- hit and parry flashes ----------------
    Image flashImage; Color flashColor; float flashUntil, flashLength = 0.2f;
    Fighter fxHooked;

    void HookPlayerFx()
    {
        if (player == fxHooked) return;
        if (fxHooked != null) { fxHooked.Damaged -= OnPlayerDamaged; fxHooked.Parried -= OnPlayerParried; }
        fxHooked = player;
        if (player != null) { player.Damaged += OnPlayerDamaged; player.Parried += OnPlayerParried; }
    }

    void OnPlayerDamaged(Fighter victim, float dmg, Fighter from) { if (dmg >= 1f) Flash(new Color(UITheme.Coral.r, UITheme.Coral.g, UITheme.Coral.b, Mathf.Clamp(dmg / 40f, 0.18f, 0.45f)), 0.25f); }
    void OnPlayerParried(Fighter parrier, Fighter attacker) { Flash(new Color(1f, 1f, 1f, 0.35f), 0.15f); }

    void Flash(Color c, float seconds)
    {
        if (flashImage == null)
        {
            var rt = Stretch("Flash", transform, new Color(0f, 0f, 0f, 0f), ga != null ? ga.spVignette : null);
            flashImage = rt.GetComponent<Image>();
        }
        flashColor = c; flashLength = seconds; flashUntil = Time.unscaledTime + seconds;
    }

    void UpdateFlash()
    {
        if (flashImage == null) return;
        float left = flashUntil - Time.unscaledTime;
        var c = flashColor; c.a *= Mathf.Clamp01(left / Mathf.Max(0.01f, flashLength));
        flashImage.color = c;
    }

    // ---------------- counting score ----------------
    int scoreTarget; float scoreShown;
    public void SetScoreSmooth(int s) { scoreTarget = s; }

    void UpdateScoreCount()
    {
        if (scoreText == null) return;
        if (Mathf.Abs(scoreShown - scoreTarget) < 0.5f) { scoreShown = scoreTarget; return; }
        scoreShown = Mathf.Lerp(scoreShown, scoreTarget, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 8f));
        if (Mathf.Abs(scoreShown - scoreTarget) < 1f) scoreShown = scoreTarget;
        scoreText.text = Mathf.RoundToInt(scoreShown).ToString("N0");
    }

    // ---------------- boss damage trail ----------------
    RectTransform bossTrail;

    void UpdateBossTrail()
    {
        if (bossFill == null || boss == null) return;
        if (bossTrail == null)
        {
            var back = bossFill.parent as RectTransform;
            bossTrail = Panel("Trail", back, CC, Vector2.zero, Vector2.zero, new Color(1f, 0.92f, 0.85f, 0.85f), ga != null ? ga.spBarFill : null);
            bossTrail.anchorMin = bossFill.anchorMin; bossTrail.anchorMax = bossFill.anchorMax; bossTrail.pivot = bossFill.pivot;
            bossTrail.offsetMin = bossFill.offsetMin; bossTrail.offsetMax = bossFill.offsetMax;
            bossTrail.SetSiblingIndex(bossFill.GetSiblingIndex());   // behind the red fill
        }
        float target = bossFill.anchorMax.x;
        float cur = bossTrail.anchorMax.x;
        // the trail waits a moment, then slides down to the real health
        cur = cur < target ? target : Mathf.MoveTowards(cur, target, Time.unscaledDeltaTime * 0.35f);
        bossTrail.anchorMax = new Vector2(cur, 1f);
    }

    // ---------------- fade in when the scene starts ----------------
    Image fadeIn; float fadeStart = -1f;

    void UpdateFadeIn()
    {
        if (fadeStart < 0f)
        {
            fadeStart = Time.unscaledTime;
            fadeIn = Stretch("FadeIn", transform, Color.black).GetComponent<Image>();
            fadeIn.transform.SetAsLastSibling();
        }
        if (fadeIn == null) return;
        float a = 1f - EaseOut((Time.unscaledTime - fadeStart) / 0.7f);
        fadeIn.color = new Color(0f, 0f, 0f, a);
        if (a <= 0f) { Destroy(fadeIn.gameObject); fadeIn = null; }
    }

    // called from LateUpdate
    void UpdateFx()
    {
        HookPlayerFx();
        UpdateFadeIn();
        UpdateScreenTransition();
        UpdateMenuMotion();
        UpdateFlash();
        UpdateScoreCount();
        UpdateBossTrail();
    }
}
