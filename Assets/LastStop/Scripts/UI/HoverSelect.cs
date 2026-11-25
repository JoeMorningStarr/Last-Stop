using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Mouse hover selects the button, so the mouse, keyboard and controller share one highlight and one border
// (otherwise the hovered button and the selected button both light up).
public class HoverSelect : MonoBehaviour, IPointerEnterHandler
{
    public void OnPointerEnter(PointerEventData e)
    {
        var s = GetComponent<Selectable>();
        var es = EventSystem.current;
        if (s == null || es == null || !s.IsInteractable() || es.currentSelectedGameObject == gameObject) return;
        es.SetSelectedGameObject(gameObject);
        Sfx.Play(Sfx.Kind.Hover, 0.6f);
    }
}
