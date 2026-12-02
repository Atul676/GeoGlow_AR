using UnityEngine;
using UnityEngine.UI;

/// <summary>Top-aligns the cover-cropped hero photo and adds a slow, subtle zoom.</summary>
[RequireComponent(typeof(Image), typeof(AspectRatioFitter))]
public sealed class BackgroundFitter : MonoBehaviour
{
    private RectTransform rectTransform;
    private Vector3 startScale;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        rectTransform.anchorMin = rectTransform.anchorMax = new Vector2(0.5f, 1f);
        rectTransform.pivot = new Vector2(0.5f, 1f);
        rectTransform.anchoredPosition = Vector2.zero;
        GetComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        startScale = Vector3.one;
    }

    private void Update()
    {
        float wave = (1f - Mathf.Cos(Time.unscaledTime * Mathf.PI / 20f)) * 0.5f;
        transform.localScale = startScale * (1f + 0.05f * wave);
    }
}
