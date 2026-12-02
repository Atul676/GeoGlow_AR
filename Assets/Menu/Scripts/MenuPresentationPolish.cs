using UnityEngine;

/// <summary>Legacy polish hook; chip and card styling now live directly in CategoryChip and DestinationCard.</summary>
public sealed class MenuPresentationPolish : MonoBehaviour
{
    [SerializeField] private RectTransform categoryContent;
    [SerializeField] private RectTransform listContent;
    [SerializeField] private Sprite pillFilledSprite;
    [SerializeField] private Sprite pillOutlineSprite;
    [SerializeField] private Sprite starOutlineSprite;
    [SerializeField] private Sprite starFilledSprite;
}
