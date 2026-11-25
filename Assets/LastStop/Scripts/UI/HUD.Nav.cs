using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Menu navigation with the controller and keyboard (the mouse still works as normal).
// Unity's own navigation is switched off because it reads the default stick axes, which do not work on every pad;
// this uses the same stick axes, d-pad and buttons as the game, so whatever moves the boxer also moves the cursor.
public partial class HUD
{
    RectTransform navFrame;
    GameObject lastScreen;
    float navRepeat; Vector2 navPrevDir;

    void BuildNav()
    {
        var es = EventSystem.current != null ? EventSystem.current : FindObjectOfType<EventSystem>();
        if (es != null) es.sendNavigationEvents = false;
        navFrame = Panel("SelectionFrame", transform, CC, Vector2.zero, new Vector2(100f, 50f), Orange, ga != null ? ga.spSlot : null);
        navFrame.gameObject.SetActive(false);
    }

    // The menu screen currently on top, or null during play.
    GameObject ActiveScreen()
    {
        if (cheatsPanel != null && cheatsPanel.activeSelf) return cheatsPanel;
        if (settingsPanel != null && settingsPanel.activeSelf) return capturing ? null : settingsPanel;
        if (chaptersPanel != null && chaptersPanel.activeSelf) return chaptersPanel;
        if (pausePanel != null && pausePanel.activeSelf) return pausePanel;
        if (endPanel != null && endPanel.activeSelf) return endPanel;
        if (menuPanel != null && menuPanel.activeSelf) return menuPanel;
        return null;
    }

    static Selectable FirstSelectable(GameObject root)
    {
        foreach (var s in root.GetComponentsInChildren<Selectable>())
            if (s.IsInteractable() && s.isActiveAndEnabled && s.GetComponentInParent<Scrollbar>() == null && !(s is Scrollbar))
                return s;
        return null;
    }

    bool PadConfirm() { return Pad.Down(Pad.Current.jump); }
    bool PadCancel() { return Pad.Down(Pad.Current.combo); }

    void NavUpdate()
    {
        var es = EventSystem.current;
        GameObject screen = ActiveScreen();
        if (es == null || screen == null)
        {
            if (navFrame != null) navFrame.gameObject.SetActive(false);
            lastScreen = screen;
            return;
        }

        // pick a starting button when a screen opens or the selection got lost
        GameObject sel = es.currentSelectedGameObject;
        bool selValid = sel != null && sel.activeInHierarchy && sel.transform.IsChildOf(screen.transform);
        if (screen != lastScreen || !selValid)
        {
            var first = FirstSelectable(screen);
            if (first != null && (screen != lastScreen || UsingNavInput())) { es.SetSelectedGameObject(first.gameObject); sel = first.gameObject; selValid = true; }
            lastScreen = screen;
        }

        // direction from arrows / WASD / d-pad / stick, with key repeat
        Vector2 dir = Vector2.zero;
        if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(Controls.Key(Act.Up))) dir.y += 1f;
        if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(Controls.Key(Act.Down))) dir.y -= 1f;
        if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(Controls.Key(Act.Left))) dir.x -= 1f;
        if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(Controls.Key(Act.Right))) dir.x += 1f;
        Vector2 dp = new Vector2(Pad.Axis(Pad.Current.dpadX), Pad.Axis(Pad.Current.dpadY));
        if (dp.magnitude > 0.5f) dir += dp;
        Vector2 st = Controls.Stick();
        if (st.magnitude > 0.6f) dir += st;

        MoveDirection md = MoveDirection.None;
        if (dir.magnitude > 0.5f)
            md = Mathf.Abs(dir.x) > Mathf.Abs(dir.y) ? (dir.x > 0f ? MoveDirection.Right : MoveDirection.Left) : (dir.y > 0f ? MoveDirection.Up : MoveDirection.Down);
        bool fresh = navPrevDir.magnitude <= 0.5f && dir.magnitude > 0.5f;
        navPrevDir = dir;
        if (md != MoveDirection.None && selValid)
        {
            navRepeat -= Time.unscaledDeltaTime;
            if (fresh || navRepeat <= 0f)
            {
                navRepeat = fresh ? 0.4f : 0.12f;
                var ev = new AxisEventData(es) { moveDir = md, moveVector = dir };
                ExecuteEvents.Execute(sel, ev, ExecuteEvents.moveHandler);
                if (es.currentSelectedGameObject != sel) Sfx.Play(Sfx.Kind.Hover, 0.6f);
                sel = es.currentSelectedGameObject;
                KeepVisible(sel);
            }
        }
        else navRepeat = 0f;

        // confirm / back
        bool confirm = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || PadConfirm();
        if (confirm && sel != null && selValid)
            ExecuteEvents.Execute(sel, new BaseEventData(es), ExecuteEvents.submitHandler);
        bool subMenu = screen == cheatsPanel || screen == chaptersPanel;
        if (PadCancel() || (subMenu && Input.GetKeyDown(KeyCode.Escape)))
        {
            if (screen == settingsPanel) { Sfx.Play(Sfx.Kind.Back); CloseSettings(); }
            else if (screen == cheatsPanel) { Sfx.Play(Sfx.Kind.Back); GameManager.I.CloseDeveloperPanel(); }
            else if (screen == chaptersPanel) { Sfx.Play(Sfx.Kind.Back); ShowChapters(false); }
            else if (screen == pausePanel && onPauseCb != null) { Sfx.Play(Sfx.Kind.Back); onPauseCb(); }
        }
        // shoulder buttons switch settings tabs
        if (screen == settingsPanel)
        {
            if (Pad.Down(4)) { ShowTab((tab + pages.Length - 1) % pages.Length); Sfx.Play(Sfx.Kind.Click); es.SetSelectedGameObject(null); }
            if (Pad.Down(5)) { ShowTab((tab + 1) % pages.Length); Sfx.Play(Sfx.Kind.Click); es.SetSelectedGameObject(null); }
        }

        // highlight frame around the selected item
        sel = es.currentSelectedGameObject;
        if (navFrame != null)
        {
            bool show = sel != null && sel.activeInHierarchy && sel.transform.IsChildOf(screen.transform);
            navFrame.gameObject.SetActive(show);
            if (show)
            {
                var rt = sel.GetComponent<RectTransform>();
                var corners = new Vector3[4];
                rt.GetWorldCorners(corners);
                Vector2 a, b;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, corners[0], null, out a);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, corners[2], null, out b);
                float pulse = 6f + 2f * Mathf.Sin(Time.unscaledTime * 6f);
                navFrame.anchoredPosition = (a + b) * 0.5f;
                navFrame.sizeDelta = new Vector2(Mathf.Abs(b.x - a.x) + pulse * 2f, Mathf.Abs(b.y - a.y) + pulse * 2f);
                if (sel.name == "MenuChoice")
                {
                    navFrame.anchoredPosition = new Vector2(a.x + 10f, (a.y + b.y) * 0.5f);
                    navFrame.sizeDelta = new Vector2(5f, Mathf.Abs(b.y - a.y) * 0.64f);
                }
                navFrame.SetAsLastSibling();
            }
        }
    }

    bool UsingNavInput()
    {
        return Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.Return)
            || Mathf.Abs(Pad.Axis(Pad.Current.dpadY)) > 0.5f || Controls.Stick().magnitude > 0.6f || PadConfirm();
    }

    // Scroll a list so the selected row stays in view.
    void KeepVisible(GameObject sel)
    {
        if (sel == null) return;
        var sr = sel.GetComponentInParent<ScrollRect>();
        if (sr == null || sr.content == null || sr.viewport == null) return;
        Canvas.ForceUpdateCanvases();
        var item = sel.GetComponent<RectTransform>();
        Vector3[] ic = new Vector3[4], vc = new Vector3[4];
        item.GetWorldCorners(ic); sr.viewport.GetWorldCorners(vc);
        float overflowTop = ic[1].y - vc[1].y, overflowBottom = vc[0].y - ic[0].y;
        float scale = canvasRect.lossyScale.y;
        float contentH = sr.content.rect.height - sr.viewport.rect.height;
        if (contentH <= 0f) return;
        if (overflowTop > 0f) sr.verticalNormalizedPosition = Mathf.Clamp01(sr.verticalNormalizedPosition + (overflowTop / scale + 20f) / contentH);
        else if (overflowBottom > 0f) sr.verticalNormalizedPosition = Mathf.Clamp01(sr.verticalNormalizedPosition - (overflowBottom / scale + 20f) / contentH);
    }
}
