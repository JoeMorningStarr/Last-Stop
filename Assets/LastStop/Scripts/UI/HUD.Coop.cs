using UnityEngine;
using UnityEngine.UI;

// Player 2's card (under Karim's) and the PLAYERS 1 / 2 choice in the main menu.
public partial class HUD
{
    Fighter p2; RectTransform p2Fill; Text p2Hp;

    public void SetPlayer2(Fighter f, string p1Input, string p2Input)
    {
        p2 = f;
        if (gameplayRoot == null || f == null) return;
        var ga = GameAssets.I;
        // top right, under the score: Karim keeps his corner, player 2 has the other one
        var card = Panel("Player2Card", gameplayRoot.transform, TR, new Vector2(-22f, -112f), new Vector2(470f, 84f), Dark, ga != null ? ga.spPanel : null);
        Label(Loc.T("PLAYER 2"), card, TL, new Vector2(16f, -6f), new Vector2(220f, 32f), 26, TextAnchor.MiddleLeft, new Color(0.55f, 0.8f, 1f));
        Label(p2Input, card, TL, new Vector2(236f, -8f), new Vector2(220f, 28f), 16, TextAnchor.MiddleRight, Muted, false);
        var back = Panel("P2HealthBack", card, TL, new Vector2(16f, -44f), new Vector2(438f, 26f), new Color(0f, 0f, 0f, 0.75f), ga != null ? ga.spBarBg : null);
        p2Fill = Panel("P2HealthFill", back, new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(430f, 18f), HpGreen, ga != null ? ga.spBarFill : null);
        p2Fill.pivot = new Vector2(0f, 0.5f);
        p2Hp = Label("", back, CC, Vector2.zero, new Vector2(430f, 26f), 16, TextAnchor.MiddleCenter, Color.white);
        Label("P1: " + p1Input, gameplayRoot.transform, TL, new Vector2(30f, -200f), new Vector2(420f, 24f), 16, TextAnchor.MiddleLeft, Muted, false);
    }

    void UpdatePlayer2()
    {
        UpdateJoinPrompt();
        if (p2 == null || p2Fill == null) return;
        float k = p2.maxHealth > 0f ? Mathf.Clamp01(p2.health / p2.maxHealth) : 0f;
        p2Fill.sizeDelta = new Vector2(430f * k, 18f);
        p2Fill.GetComponent<Image>().color = !p2.Alive ? new Color(0.4f, 0.4f, 0.4f) : k < 0.3f ? new Color(0.9f, 0.25f, 0.2f) : HpGreen;
        p2Hp.text = p2.Alive ? Mathf.CeilToInt(p2.health) + " / " + Mathf.CeilToInt(p2.maxHealth) : Loc.T("DOWN");
    }

    // "PLAYER 2 - PRESS START TO JOIN", top right, pulsing, while joining is still possible
    Text joinText;
    public void ShowJoinPrompt(bool on)
    {
        if (joinText == null && on && gameplayRoot != null)
        {
            var back = Panel("JoinPrompt", gameplayRoot.transform, TR, new Vector2(-22f, -112f), new Vector2(470f, 70f), Dark, GameAssets.I != null ? GameAssets.I.spPanel : null);
            joinText = Label(Loc.T("PLAYER 2:  PRESS START TO JOIN"), back, CC, Vector2.zero, new Vector2(450f, 60f), 24, TextAnchor.MiddleCenter, new Color(0.55f, 0.8f, 1f));
        }
        if (joinText != null) joinText.transform.parent.gameObject.SetActive(on);
    }

    void UpdateJoinPrompt()
    {
        if (joinText == null || !joinText.gameObject.activeInHierarchy) return;
        var c = joinText.color; c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)); joinText.color = c;
    }
}
