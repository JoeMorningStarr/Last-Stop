using UnityEngine;
using UnityEngine.UI;

// The boss introduction overlay: cinematic black bars and a name card that slides in from the right.
public partial class HUD
{
    RectTransform barTop, barBottom, introCard; Text introName, introTitle, introCrimes, introTerritory; RawImage introFace;
    float introTime = -1f; bool introOn;

    void BuildBossIntro()
    {
        if (introCard != null) return;
        var ga = GameAssets.I;
        barTop = Panel("BarTop", transform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(4000f, 0f), Color.black);
        barBottom = Panel("BarBottom", transform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000f, 0f), Color.black);
        introCard = Panel("BossCardIntro", transform, new Vector2(1f, 0.5f), new Vector2(900f, -40f), new Vector2(860f, 330f), new Color(0.06f, 0.04f, 0.05f, 0.94f), ga != null ? ga.spPanel : null);
        var stripe = Panel("Stripe", introCard, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(10f, 330f), new Color(0.9f, 0.22f, 0.16f), ga != null ? ga.spBarFill : null);
        introFace = Picture(null, introCard, new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(250f, 250f));
        bool ar = false;   // built left-to-right; the Arabic layout mirrors it (Rtl.cs)
        var align = ar ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        introTitle = Label("", introCard, new Vector2(0f, 1f), new Vector2(300f, -26f), new Vector2(530f, 34f), 24, align, new Color(0.95f, 0.35f, 0.25f), false);
        introName = Label("", introCard, new Vector2(0f, 1f), new Vector2(300f, -58f), new Vector2(530f, 100f), 84, align, Cream);
        introCrimes = Label("", introCard, new Vector2(0f, 1f), new Vector2(300f, -178f), new Vector2(530f, 60f), 21, align, Cream, false);
        introTerritory = Label("", introCard, new Vector2(0f, 1f), new Vector2(300f, -246f), new Vector2(530f, 60f), 21, align, Cream, false);
        introCard.gameObject.SetActive(false);
        Rtl.Mirror(introCard);   // Arabic: right-to-left
    }

    public void ShowBossIntro(BossIntro.Info info)
    {
        BuildBossIntro();
        introFace.texture = info.portrait; introFace.color = info.portrait != null ? Color.white : new Color(1f, 1f, 1f, 0f);
        introName.text = Loc.T(info.name);
        introTitle.text = Loc.T(info.title);
        introCrimes.text = Loc.F("CRIMES:  {0}", info.crimes);
        introTerritory.text = Loc.F("TERRITORY:  {0}", info.territory);
        introCard.gameObject.SetActive(true);
        introTime = 0f; introOn = true;
        if (gameplayRoot != null) gameplayRoot.SetActive(false);
    }

    public void HideBossIntro()
    {
        introOn = false;
        if (gameplayRoot != null) gameplayRoot.SetActive(true);
    }

    void UpdateBossIntro()
    {
        if (introCard == null || introTime < 0f) return;
        introTime += Time.unscaledDeltaTime * (introOn ? 1f : -2.5f);
        if (!introOn && introTime <= 0f) { introTime = -1f; introCard.gameObject.SetActive(false); barTop.sizeDelta = barBottom.sizeDelta = new Vector2(4000f, 0f); return; }
        float bars = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(introTime / 0.4f));
        barTop.sizeDelta = barBottom.sizeDelta = new Vector2(4000f, 120f * bars);
        // the card arrives after the camera has swooped in
        float k = Mathf.Clamp01((introTime - 0.8f) / 0.35f);
        float e = 1f - Mathf.Pow(1f - k, 3f);
        introCard.anchoredPosition = new Vector2(Rtl.Dir * Mathf.Lerp(900f, -60f, introOn ? e : Mathf.Clamp01(introTime / 0.3f)), -40f);
        if (k > 0f && k < 0.08f) Sfx.Play(Sfx.Kind.HeavyHit, 0.6f);
    }
}
