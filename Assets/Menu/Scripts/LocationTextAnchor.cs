using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Places the GPS location text at the top of the screen, inside the safe area,
/// to the right of the Back button, so the two never overlap on any phone.
/// Added at runtime by BackToMenuInjector.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class LocationTextAnchor : MonoBehaviour
{
    [Header("Must match the Back button in BackToMenuInjector")]
    public float buttonSize = 120f;
    public float margin = 40f;
    public float gap = 24f;
    public float textHeight = 180f;

    RectTransform rt;
    Canvas rootCanvas;
    Rect lastSafe;
    Vector2Int lastScreen;

    void Awake()
    {
        rt = GetComponent<RectTransform>();
        var c = GetComponentInParent<Canvas>();
        rootCanvas = c != null ? c.rootCanvas : null;

        var legacyText = GetComponent<Text>();
        if (legacyText != null) legacyText.alignment = TextAnchor.UpperLeft;
    }

    void LateUpdate()
    {
        if (rootCanvas == null) return;

        var screen = new Vector2Int(Screen.width, Screen.height);
        if (screen == lastScreen && Screen.safeArea == lastSafe) return;

        lastScreen = screen;
        lastSafe = Screen.safeArea;
        Apply();
    }

    void Apply()
    {
        float s = Mathf.Max(0.01f, rootCanvas.scaleFactor); // screen pixels per canvas unit
        Rect safe = Screen.safeArea;

        float leftInset   = safe.x / s;
        float rightInset  = (Screen.width - safe.xMax) / s;
        float topInset    = (Screen.height - safe.yMax) / s;
        float canvasWidth = Screen.width / s;

        float x = leftInset + margin + buttonSize + gap;
        float y = -(topInset + margin);
        float width = Mathf.Max(200f, canvasWidth - x - rightInset - margin);

        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot     = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(width, textHeight);
    }
}
