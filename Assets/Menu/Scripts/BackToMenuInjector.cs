using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Injects a SafeArea-aware "Back to menu" button overlay into every GeoGlowMain* AR scene at runtime
/// without modifying any protected AR scene files. Also lays out the GPS location text so it
/// never overlaps the button.
/// </summary>
public static class BackToMenuInjector
{
    private const string TargetScenePrefix = "GeoGlowMain";
    private const string HomeSceneName = "GeoGlowHome";
    private const string GeneratedArSceneName = "GeoGlowAR";
    private const string CanvasName = "BackToMenuCanvas";
    private const string LocationTextName = "Text (GPSLocationText)";
    private const string BackSpritePath = "Assets/Menu/Sprites/icon_back.png";
    private const string RoundedSpritePath = "Assets/Menu/Sprites/rounded_32.png";

    // Keep these in sync with LocationTextAnchor (buttonSize / margin).
    private const float ButtonSize = 120f;
    private const float ButtonMargin = 40f;

    private static bool initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        if (initialized)
            return;

        initialized = true;
        SceneManager.sceneLoaded += OnSceneLoaded;

        // Handle the initial scene if Play Mode started directly in an AR scene.
        TryInjectForScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryInjectForScene(scene);
    }

    private static void TryInjectForScene(Scene scene)
    {
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.name))
            return;

        // The generated AR scene carries its own HUD, safe area and menu button; injecting a second overlay
        // there would stack two buttons and two EventSystems.
        if (scene.name == GeneratedArSceneName)
            return;

        if (!scene.name.StartsWith(TargetScenePrefix))
            return;

        if (GameObject.Find(CanvasName) != null)
            return;

        EnsureEventSystem();
        CreateBackToMenuCanvas();
        AttachLocationLayout();
    }

    private static void AttachLocationLayout()
    {
        var textObj = GameObject.Find(LocationTextName);
        if (textObj == null || textObj.GetComponent<LocationTextAnchor>() != null)
            return;

        var anchor = textObj.AddComponent<LocationTextAnchor>();
        anchor.buttonSize = ButtonSize;
        anchor.margin = ButtonMargin;
    }

    private static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() != null)
            return;

        var eventSystemObj = new GameObject("EventSystem");
        eventSystemObj.AddComponent<EventSystem>();

#if ENABLE_INPUT_SYSTEM
        eventSystemObj.AddComponent<InputSystemUIInputModule>();
#else
        eventSystemObj.AddComponent<StandaloneInputModule>();
#endif
    }

    private static void CreateBackToMenuCanvas()
    {
        var canvasObj = new GameObject(CanvasName);
        var canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        var scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        // SafeArea container so the button never hides behind a notch or gesture bar.
        var safeAreaObj = new GameObject("SafeArea", typeof(RectTransform));
        safeAreaObj.transform.SetParent(canvasObj.transform, false);
        var safeRect = safeAreaObj.GetComponent<RectTransform>();
        ApplySafeArea(safeRect);

        // Top-left back button (120x120 px, 40 px margins).
        var buttonObj = new GameObject("BackToMenuButton", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObj.transform.SetParent(safeAreaObj.transform, false);

        var buttonRect = buttonObj.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0f, 1f);
        buttonRect.anchorMax = new Vector2(0f, 1f);
        buttonRect.pivot = new Vector2(0f, 1f);
        buttonRect.anchoredPosition = new Vector2(ButtonMargin, -ButtonMargin);
        buttonRect.sizeDelta = new Vector2(ButtonSize, ButtonSize);

        Color tealBg = new Color(0.118f, 0.294f, 0.388f, 0.90f); // #1E4B63 @ 90%
        Color creamFg = new Color(0.984f, 0.957f, 0.918f, 1f);   // #FBF4EA

        var bgImage = buttonObj.GetComponent<Image>();
        bgImage.color = tealBg;
        bgImage.raycastTarget = true;

        Sprite roundedSprite = LoadSprite(RoundedSpritePath);
        if (roundedSprite != null)
        {
            bgImage.sprite = roundedSprite;
            bgImage.type = Image.Type.Sliced;
        }

        var button = buttonObj.GetComponent<Button>();
        button.targetGraphic = bgImage;
        button.transition = Selectable.Transition.None; // Handled by BackToMenuButtonBehavior
        button.onClick.AddListener(ReturnToMenu);

        // Arrow icon
        var iconObj = new GameObject("ArrowIcon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(buttonObj.transform, false);
        var iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0.5f, 0.5f);
        iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.anchoredPosition = new Vector2(0f, 14f);
        iconRect.sizeDelta = new Vector2(48f, 48f);

        var iconImage = iconObj.GetComponent<Image>();
        iconImage.color = creamFg;
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        iconImage.sprite = LoadSprite(BackSpritePath) ?? CreateFallbackArrowSprite();

        // "Menu" label below the icon
        var labelObj = new GameObject("MenuLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObj.transform.SetParent(buttonObj.transform, false);
        var labelRect = labelObj.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0f, 0f);
        labelRect.anchorMax = new Vector2(1f, 0f);
        labelRect.pivot = new Vector2(0.5f, 0f);
        labelRect.anchoredPosition = new Vector2(0f, 10f);
        labelRect.sizeDelta = new Vector2(0f, 36f);

        var label = labelObj.GetComponent<TextMeshProUGUI>();
        label.text = "Menu";
        label.fontSize = 28f;
        label.color = creamFg;
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.raycastTarget = false;

        var shadow = labelObj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);

        var behavior = buttonObj.AddComponent<BackToMenuButtonBehavior>();
        behavior.Initialize(buttonRect, bgImage, tealBg);
    }

    private static void ApplySafeArea(RectTransform rect)
    {
        Rect safe = Screen.safeArea;
        float w = Mathf.Max(1f, Screen.width);
        float h = Mathf.Max(1f, Screen.height);

        rect.anchorMin = new Vector2(safe.x / w, safe.y / h);
        rect.anchorMax = new Vector2(safe.xMax / w, safe.yMax / h);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Sprite LoadSprite(string assetPath)
    {
#if UNITY_EDITOR
        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
#else
        return null;
#endif
    }

    private static Sprite CreateFallbackArrowSprite()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var clear = new Color(0f, 0f, 0f, 0f);
        var pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = clear;

        // Draw a simple left-pointing arrow for player builds when AssetDatabase is unavailable.
        for (int y = 29; y <= 35; y++)
            for (int x = 16; x <= 50; x++)
                pixels[y * size + x] = Color.white;

        for (int i = 0; i <= 16; i++)
        {
            int x = 16 + i;
            for (int t = -3; t <= 3; t++)
            {
                int y1 = Mathf.Clamp(32 + i + t, 0, size - 1);
                int y2 = Mathf.Clamp(32 - i + t, 0, size - 1);
                pixels[y1 * size + x] = Color.white;
                pixels[y2 * size + x] = Color.white;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    public static void ReturnToMenu()
    {
        if (!Application.CanStreamedLevelBeLoaded(HomeSceneName))
        {
            Debug.LogError($"[BackToMenuInjector] Cannot load scene '{HomeSceneName}'. Check Build Settings.");
            return;
        }

        AppMenuManager.OpenDestinationsOnLoad = true;
        SceneManager.LoadScene(HomeSceneName);
    }

    /// <summary>
    /// Handles press scale/tint feedback (unscaled time) and Android Back / Escape key navigation.
    /// </summary>
    private sealed class BackToMenuButtonBehavior : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private RectTransform targetRect;
        private Image targetImage;
        private Color normalColor;
        private Color pressedColor;
        private Coroutine animRoutine;

        public void Initialize(RectTransform rect, Image image, Color baseColor)
        {
            targetRect = rect;
            targetImage = image;
            normalColor = baseColor;
            pressedColor = new Color(baseColor.r * 0.78f, baseColor.g * 0.78f, baseColor.b * 0.78f, baseColor.a);
        }

        private void Update()
        {
            bool backPressed = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                backPressed = true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape))
                backPressed = true;
#endif
            if (backPressed)
                ReturnToMenu();
        }

        public void OnPointerDown(PointerEventData eventData) => AnimateTo(0.95f, pressedColor);
        public void OnPointerUp(PointerEventData eventData) => AnimateTo(1f, normalColor);
        public void OnPointerExit(PointerEventData eventData) => AnimateTo(1f, normalColor);

        private void AnimateTo(float targetScale, Color targetColor)
        {
            if (animRoutine != null)
                StopCoroutine(animRoutine);
            animRoutine = StartCoroutine(AnimateRoutine(targetScale, targetColor));
        }

        private IEnumerator AnimateRoutine(float targetScale, Color targetColor)
        {
            Vector3 startScale = targetRect.localScale;
            Vector3 endScale = new Vector3(targetScale, targetScale, 1f);
            Color startColor = targetImage.color;
            const float duration = 0.08f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                targetRect.localScale = Vector3.Lerp(startScale, endScale, t);
                targetImage.color = Color.Lerp(startColor, targetColor, t);
                yield return null;
            }

            targetRect.localScale = endScale;
            targetImage.color = targetColor;
            animRoutine = null;
        }
    }
}
