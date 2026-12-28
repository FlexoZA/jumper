using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Lights up a card on the hero screen when the mouse is over it, just like the arrow keys do.</summary>
public class HeroCard : MonoBehaviour, IPointerEnterHandler
{
    public void OnPointerEnter(PointerEventData eventData) => EventSystem.current.SetSelectedGameObject(gameObject);
}
