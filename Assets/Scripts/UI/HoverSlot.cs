using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class HoverSlot: MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private Image img;
    private Color originalColor;

    void Awake()
    {
        img = GetComponent<Image>();
        originalColor = img.color;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        img.color = Color.yellow;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        img.color = originalColor;
    }
}
