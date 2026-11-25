using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Menu navigation with the controller and keyboard (the mouse still works as normal).
// Unity's own navigation is switched off because it reads the default stick axes, which do not work on every pad;
// this uses the same stick axes, d-pad and buttons as the game, so whatever moves the boxer also moves the cursor.
public partial class HUD
{
    RectTransform navFrame;
    readonly System.Collections.Generic.List<Image> navEdges = new System.Collections.Generic.List<Image>();
    GameObject lastScreen, navFrameTarget;
    Image selRim; Text selLabel;
    float navRepeat; Vector2 navPrevDir;

    // Rounded buttons get a solid amber rim in their own shape, drawn just behind them;
    // menu rows turn their text amber. Mouse, keyboard and controller all share this one look.
    void MarkSelected(GameObject sel)
    {
        Image rim = null; Text label = null;
        if (sel != null && sel.name == "Button")
        {
            var g = sel.GetComponent<Image>();
            var btnRt = sel.transform as RectTransform;
            var t = sel.transform.parent.Find("SelRim:" + sel.GetInstanceID());
            if (t == null && g != null)
            {
                var r = Rect("SelRim:" + sel.GetInstanceID(), sel.transform.parent, btnRt.anchorMin, btnRt.anchoredPosition, btnRt.sizeDelta + new Vector2(7f, 7f));
                r.anchorMax = btnRt.anchorMax; r.pivot = btnRt.pivot;
                r.anchoredPosition = btnRt.anchoredPosition + new Vector2((btnRt.pivot.x - 0.5f) * 7f, (btnRt.pivot.y - 0.5f) * 7f);
                var img = r.gameObject.AddComponent<Image>();
                img.sprite = g.sprite; img.type = g.type; img.raycastTarget = false;
                r.SetSiblingIndex(sel.transform.GetSiblingIndex());   // behind the button
                t = r;
            }
            if (t != null) rim = t.GetComponent<Image>();
        }
        if (sel != null && sel.name == "MenuChoice") label = sel.GetComponentInChildren<Text>();
        if (selRim != null && selRim != rim) selRim.gameObject.SetActive(false);
        bool mainRow = selLabel != null && menuPanel != null && selLabel.transform.IsChildOf(menuPanel.transform);
        if (selLabel != null && selLabel != label && !mainRow) selLabel.color = UITheme.Text;
        selRim = rim; selLabel = label;
        float glow = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 4f);
        if (selRim != null) { selRim.gameObject.SetActive(true); var c = UITheme.Amber; c.a = glow; selRim.color = c; }
        if (selLabel != null && menuPanel != null && !selLabel.transform.IsChildOf(menuPanel.transform)) selLabel.color = UITheme.Amber;
    }

    void BuildNav()
    {
        var es = EventSystem.current != null ? EventSystem.current : FindObjectOfType<EventSystem>();
        if (es != null) es.sendNavigationEvents = false;
        // a thin amber outline that never covers the button it frames (modern, simple)
        navFrame = Rect("SelectionFrame", transform, CC, Vector2.zero, new Vector2(100f, 50f));
        Vector2[] mins = { new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(1f, 0f) };
        Vector2[] maxs = { new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        for (int i = 0; i < 4; i++)
        {
            var edge = Panel("Edge", navFrame, CC, Vector2.zero, Vector2.zero, UITheme.Amber);
            edge.anchorMin = mins[i]; edge.anchorMax = maxs[i]; edge.pivot = new Vector2(0.5f, 0.5f);
            edge.sizeDelta = i < 2 ? new Vector2(0f, 2f) : new Vector2(2f, 0f);
            var img = edge.GetComponent<Image>(); img.raycastTarget = false; navEdges.Add(img);
        }
        navFrame.gameObject.SetActive(false);
    }

    // The menu screen currently on top, or null during play.
    GameObject ActiveScreen()
    {
        if (howToPanel != null && howToPanel.activeSelf) return howToPanel;
        if (creditsPanel != null && creditsPanel.activeSelf) return creditsPanel;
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
            MarkSelected(null);
            lastScreen = screen;
            return;
        }

        // pick a starting button when a screen opens or the selection got lost
        GameObject sel = es.currentSelectedGameObject;
        bool selValid = sel != null && sel.activeInHierarchy && sel.transform.IsChildOf(screen.transform);
        if (screen != lastScreen)
            foreach (var s in screen.GetComponentsInChildren<Selectable>(true))
                if (s.GetComponent<HoverSelect>() == null) s.gameObject.AddComponent<HoverSelect>();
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
        bool subMenu = screen == cheatsPanel || screen == chaptersPanel || screen == howToPanel || screen == creditsPanel;
        if (PadCancel() || (subMenu && Input.GetKeyDown(KeyCode.Escape)))
        {
            if (screen == howToPanel) { Sfx.Play(Sfx.Kind.Back); ShowHowTo(false); }
            else if (screen == creditsPanel) { Sfx.Play(Sfx.Kind.Back); ShowCredits(false); }
            else if (screen == settingsPanel) { Sfx.Play(Sfx.Kind.Back); CloseSettings(); }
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
            MarkSelected(show ? sel : null);
            if (show && sel.name == "Button") show = false;   // its own rounded border replaces the frame
            navFrame.gameObject.SetActive(show);
            if (!show) navFrameTarget = null;
            if (show)
            {
                var rt = sel.GetComponent<RectTransform>();
                var corners = new Vector3[4];
                rt.GetWorldCorners(corners);
                Vector2 a, b;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, corners[0], null, out a);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, corners[2], null, out b);
                // a steady outline 5 px outside the button; menu rows get a slim bar on the left instead
                Vector2 pos = (a + b) * 0.5f;
                Vector2 size = new Vector2(Mathf.Abs(b.x - a.x) + 10f, Mathf.Abs(b.y - a.y) + 10f);
                bool bar = sel.name == "MenuChoice";
                if (bar) { pos = new Vector2(Rtl.On ? b.x - 10f : a.x + 10f, (a.y + b.y) * 0.5f); size = new Vector2(4f, Mathf.Abs(b.y - a.y) * 0.6f); }
                bool jump = navFrameTarget == null || !navFrame.gameObject.activeSelf || (navFrameTarget.name == "MenuChoice") != bar;
                navFrameTarget = sel;
                float k = jump ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime * 18f);
                navFrame.anchoredPosition = Vector2.Lerp(navFrame.anchoredPosition, pos, k);
                navFrame.sizeDelta = Vector2.Lerp(navFrame.sizeDelta, size, k);
                // the border breathes in brightness, not in size, so it never wobbles over the text
                float glow = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 4f);
                foreach (var e in navEdges) { var c = UITheme.Amber; c.a = glow; e.color = c; }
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
