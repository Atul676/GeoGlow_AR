using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Gentle fade-and-rise entrance for HomeContent without touching child layout positions.</summary>
[RequireComponent(typeof(CanvasGroup))]
public sealed class HomeTextEntrance : MonoBehaviour
{
    [SerializeField] private float duration = 0.45f;
    [SerializeField] private float risePixels = 24f;

    private CanvasGroup canvasGroup;
    private RectTransform rectTransform;
    private readonly Vector2 restPosition = Vector2.zero;
    private Coroutine activeRoutine;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        rectTransform = GetComponent<RectTransform>();
        ForceFinalState();
    }

    private void OnEnable()
    {
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();

        ForceFinalState();
        if (activeRoutine != null) StopCoroutine(activeRoutine);
        activeRoutine = StartCoroutine(PlayEntrance());
    }

    private void OnDisable()
    {
        if (activeRoutine != null)
        {
            StopCoroutine(activeRoutine);
            activeRoutine = null;
        }
        ForceFinalState();
    }

    private void ForceFinalState()
    {
        if (canvasGroup != null) canvasGroup.alpha = 1f;
        if (rectTransform != null)
        {
            rectTransform.anchoredPosition = restPosition;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
        }
    }

    private IEnumerator PlayEntrance()
    {
        if (canvasGroup == null || rectTransform == null) yield break;

        Vector2 startPos = restPosition + Vector2.down * risePixels;
        try
        {
            canvasGroup.alpha = 0f;
            rectTransform.anchoredPosition = startPos;

            float elapsed = 0f;
            float safeDuration = Mathf.Max(0.05f, duration);
            while (elapsed < safeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / safeDuration));
                canvasGroup.alpha = t;
                rectTransform.anchoredPosition = Vector2.LerpUnclamped(startPos, restPosition, t);
                yield return null;
            }
        }
        finally
        {
            ForceFinalState();
            activeRoutine = null;
        }
    }
}
