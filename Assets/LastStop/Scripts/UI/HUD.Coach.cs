using UnityEngine;
using UnityEngine.UI;

// Coach Salim's speech box for the training chapter, under the player card: who is talking, what he says,
// and the current goal with a counter.
public partial class HUD
{
    RectTransform coachRoot; Text coachName, coachLine, coachGoal; Image coachGoalBar;
    float coachPop;

    void BuildCoach()
    {
        if (coachRoot != null || gameplayRoot == null) return;
        var ga = GameAssets.I;
        coachRoot = Panel("Coach", gameplayRoot.transform, new Vector2(0f, 1f), new Vector2(22f, -206f), new Vector2(780f, 176f), Dark, ga != null ? ga.spPanel : null);
        Picture(ga != null ? ga.portraitCoach : null, coachRoot, new Vector2(0f, 1f), new Vector2(10f, -10f), new Vector2(156f, 156f));
        bool ar = false;   // built left-to-right; the Arabic layout mirrors it (Rtl.cs)
        var nameAlign = ar ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        coachName = Label("COACH SALIM", coachRoot, new Vector2(0f, 1f), new Vector2(180f, -8f), new Vector2(580f, 32f), 24, nameAlign, Orange);
        coachLine = Label("", coachRoot, new Vector2(0f, 1f), new Vector2(180f, -42f), new Vector2(580f, 76f), 22, ar ? TextAnchor.UpperRight : TextAnchor.UpperLeft, Cream, false);
        coachLine.lineSpacing = 1.05f;
        var goalBack = Panel("GoalBack", coachRoot, new Vector2(0f, 0f), new Vector2(176f, 12f), new Vector2(586f, 36f), new Color(0f, 0f, 0f, 0.55f), ga != null ? ga.spBarBg : null);
        coachGoalBar = Panel("GoalFill", goalBack, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(0f, 36f), new Color(0.95f, 0.58f, 0.2f, 0.35f), ga != null ? ga.spBarFill : null).GetComponent<Image>();
        coachGoal = Label("", goalBack, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 34f), 20, ar ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.3f), false);
        coachRoot.gameObject.SetActive(false);
        Rtl.Mirror(coachRoot);   // Arabic: right-to-left
    }

    // line and goal are English keys or already translated text; progress 0..1 fills the goal bar
    public void ShowCoach(string line, string goal, float progress = 0f)
    {
        BuildCoach();
        if (coachRoot == null) return;
        if (line == null) { coachRoot.gameObject.SetActive(false); return; }
        if (!coachRoot.gameObject.activeSelf || coachLine.text != Loc.T(line)) coachPop = 1f;
        coachRoot.gameObject.SetActive(true);
        coachLine.text = Loc.T(line);
        SetGoal(goal, progress);
    }

    public void SetGoal(string goal, float progress)
    {
        if (coachGoal == null) return;
        coachGoal.text = string.IsNullOrEmpty(goal) ? "" : Loc.T(goal);
        coachGoal.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(goal));
        var rt = coachGoalBar.rectTransform;
        rt.sizeDelta = new Vector2(586f * Mathf.Clamp01(progress), 36f);
    }

    void UpdateCoach()
    {
        if (coachRoot == null || coachPop <= 0f) return;
        coachPop = Mathf.Max(0f, coachPop - Time.unscaledDeltaTime * 4f);
        coachRoot.localScale = Vector3.one * (1f + 0.04f * coachPop);
    }
}
