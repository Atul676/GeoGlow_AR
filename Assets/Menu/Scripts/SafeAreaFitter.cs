using UnityEngine;

/// <summary>Keeps menu content clear of phone cutouts and gesture bars.</summary>
[ExecuteAlways]
public sealed class SafeAreaFitter : MonoBehaviour
{
    private RectTransform rectTransform;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;

    private void OnEnable() => Apply();

    private void Update()
    {
        if (lastSafeArea != Screen.safeArea || lastScreenSize.x != Screen.width || lastScreenSize.y != Screen.height)
            Apply();
    }

    private void Apply()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (rectTransform == null || Screen.width == 0 || Screen.height == 0) return;

        Rect area = Screen.safeArea;
        rectTransform.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
        rectTransform.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        rectTransform.offsetMin = rectTransform.offsetMax = Vector2.zero;
        lastSafeArea = area;
        lastScreenSize = new Vector2Int(Screen.width, Screen.height);
    }
}
