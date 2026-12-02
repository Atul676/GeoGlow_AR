using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Applies subtle press-down scale feedback without blocking parent ScrollRect drags.</summary>
public sealed class PointerScaleHelper : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [SerializeField] private Button targetButton;
    [SerializeField] private float scaleFactor = 0.97f;

    public void Configure(Button button, float pressedScale)
    {
        targetButton = button;
        scaleFactor = pressedScale;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (targetButton != null && !targetButton.interactable) return;
        transform.localScale = new Vector3(scaleFactor, scaleFactor, 1f);
    }

    public void OnPointerUp(PointerEventData eventData) => transform.localScale = Vector3.one;
    public void OnPointerExit(PointerEventData eventData) => transform.localScale = Vector3.one;
    private void OnDisable() => transform.localScale = Vector3.one;
}
