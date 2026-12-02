using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Visual and click behavior for one catalog category filter.</summary>
public sealed class CategoryChip : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image background;
    [SerializeField] private TMP_Text label;
    [SerializeField] private Sprite filledSprite;
    [SerializeField] private Sprite outlineSprite;
    private Color categoryColor;
    private System.Action clicked;

    private static readonly Color PrimaryNavy = new Color32(30, 75, 99, 255);        // #1E4B63
    private static readonly Color UnselectedBorder = new Color32(30, 75, 99, 102);   // 40% navy

    public void Bind(Button sourceButton, Image sourceBackground, TMP_Text sourceLabel)
    {
        button = sourceButton;
        background = sourceBackground;
        label = sourceLabel;
    }

    public void SetSprites(Sprite filled, Sprite outline)
    {
        filledSprite = filled;
        outlineSprite = outline;
    }

    public void Setup(string text, Color color, System.Action onClick)
    {
        categoryColor = color;
        clicked = onClick;
        label.text = text;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => clicked?.Invoke());
    }

    public void SetActive(bool active)
    {
        if (background != null)
        {
            if (active && filledSprite != null) background.sprite = filledSprite;
            else if (!active && outlineSprite != null) background.sprite = outlineSprite;
            background.type = UnityEngine.UI.Image.Type.Sliced;
            background.color = active ? PrimaryNavy : UnselectedBorder;
        }

        if (label != null)
            label.color = active ? Color.white : PrimaryNavy;
    }
}
