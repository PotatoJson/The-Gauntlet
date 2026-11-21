using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// A clicked button stays "selected", which shows as its hover look after the pointer has gone. Mouse users don't
/// need that (a pad's highlight does): drop the selection as the pointer leaves, unless a pad was used last.
/// </summary>
public class DeselectOnExit : MonoBehaviour, IPointerExitHandler
{
    public void OnPointerExit(PointerEventData eventData)
    {
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject && !InputHelper.IsGamepadLastUsed())
            EventSystem.current.SetSelectedGameObject(null);
    }
}
