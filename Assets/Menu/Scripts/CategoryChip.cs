using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Visual and click behavior for one catalog category filter.</summary>
public sealed class CategoryChip : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image background;
    [SerializeField] private TMP_Text label;
    private Color categoryColor;
    private System.Action clicked;

    public void Bind(Button sourceButton, Image sourceBackground, TMP_Text sourceLabel)
    {
        button = sourceButton;
        background = sourceBackground;
        label = sourceLabel;
        var outline = background.GetComponent<Outline>();
        if (outline == null) outline = background.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(30, 75, 99, 120);
        outline.effectDistance = new Vector2(2, 2);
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
        background.color = active ? categoryColor : new Color32(251, 244, 234, 255);
        label.color = active ? (Contrast(categoryColor, new Color32(42, 31, 26, 255)) >= Contrast(categoryColor, Color.white)
            ? new Color32(42, 31, 26, 255) : Color.white) : new Color32(42, 31, 26, 255);
        var outline = GetComponent<Outline>();
        if (outline != null) outline.enabled = !active;
    }

    private static float Contrast(Color a, Color b)
    {
        float first = Luminance(a) + 0.05f;
        float second = Luminance(b) + 0.05f;
        return Mathf.Max(first, second) / Mathf.Min(first, second);
    }

    private static float Luminance(Color c)
    {
        float r = c.r <= 0.04045f ? c.r / 12.92f : Mathf.Pow((c.r + 0.055f) / 1.055f, 2.4f);
        float g = c.g <= 0.04045f ? c.g / 12.92f : Mathf.Pow((c.g + 0.055f) / 1.055f, 2.4f);
        float b = c.b <= 0.04045f ? c.b / 12.92f : Mathf.Pow((c.b + 0.055f) / 1.055f, 2.4f);
        return 0.2126f * r + 0.7152f * g + 0.0722f * b;
    }
}
