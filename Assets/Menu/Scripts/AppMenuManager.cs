using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GeoGlow.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>Connects the home screen, catalog-driven destination list, and navigation scenes.</summary>
public sealed class AppMenuManager : MonoBehaviour
{
    [Header("Main panels")]
    public GameObject homePanel;
    public RectTransform destinationsSheet;
    public Image backgroundImage;
    public CanvasGroup gradientFade;
    public GameObject destinationDimOverlay;

    [Header("Home content")]
    public TMP_Text greetingText;
    public Button chooseButton;
    public CanvasGroup[] homeEntrance;
    public RectTransform[] homeEntranceRects;

    [Header("Destination controls")]
    public Button backButton;
    public TMP_Text destinationCountText;
    public TMP_InputField searchInput;
    public RectTransform categoryContent;
    public ScrollRect listScroll;
    public RectTransform listContent;
    public RectTransform scrollViewport;
    public TMP_Text noResultsText;
    public RectTransform startBar;
    public TMP_Text selectedNameText;
    public Button startButton;
    public DestinationCard cardPrefab;
    public Sprite cardSprite;
    public TMP_FontAsset menuFont;

    [Header("Sheet visual references")]
    public Sprite chipFilledSprite;
    public Sprite chipOutlineSprite;
    public Button searchClearButton;
    public TMP_Text selectedCaptionText;

    private readonly List<DestinationCard> visibleCards = new List<DestinationCard>();
    private readonly List<CategoryChip> chips = new List<CategoryChip>();
    private readonly List<CampusDestination> matchingCache = new List<CampusDestination>(16);
    private CampusDestination selectedDestination;
    private string selectedCategory = "All";
    private float hiddenSheetY;
    private bool sheetOpen;
    private bool startVisible;
    private bool hasLoggedInitialCardCount;
    private ScrollRect chipsScroll;
    private CanvasGroup listCanvasGroup;
    private CanvasGroup startButtonCanvasGroup;
    private Coroutine sheetSlideRoutine;
    private Coroutine cardEntranceRoutine;
    private Coroutine listFadeRoutine;
    private Coroutine startBarRoutine;
    private Coroutine searchDebounceRoutine;
    private string pendingFavoriteBounceName;
    private const string FavoritesKey = "GeoGlow.Menu.Favorites";
    private const string RecentKey = "GeoGlow.Menu.Recent";
    private const string NavigationTargetKey = "GeoGlow.Navigation.Target";
    private static readonly string ArSceneName = "GeoGlowAR";
    private const string ReopenDestinationsKey = "GeoGlow.Menu.OpenDestinationsOnLoad";

    /// <summary>Set by the AR scene's back button, which cannot reference this assembly directly.</summary>
    public static bool OpenDestinationsOnLoad;

    private void Awake()
    {
        // Establish the fully visible layout before any optional animation runs.
        if (homePanel != null) homePanel.SetActive(true);
        if (destinationsSheet != null)
        {
            destinationsSheet.gameObject.SetActive(false);
            destinationsSheet.anchoredPosition = Vector2.zero;
            destinationsSheet.localScale = Vector3.one;
        }
        SetFinalHomeState();
        ResolveOptionalSheetReferences();
        SetFinalStartBarState(true);
        UpdateFooterState(false);
    }

    private void Start()
    {
        ValidateRequiredReferences();
        ConfigureEventSystem();

        if (backgroundImage != null)
        {
            BackgroundFitter fitter = backgroundImage.GetComponent<BackgroundFitter>();
            if (fitter == null) Debug.LogError("GeoGlow menu: BackgroundImage is missing BackgroundFitter.", this);
            else fitter.enabled = true;
        }

        if (greetingText != null) greetingText.text = TimeGreeting();
        RectTransform sheetParent = destinationsSheet != null ? destinationsSheet.parent as RectTransform : null;
        hiddenSheetY = sheetParent != null ? -sheetParent.rect.height - 80f : -Screen.height - 80f;

        if (destinationDimOverlay != null) destinationDimOverlay.SetActive(false);
        if (destinationsSheet != null) destinationsSheet.gameObject.SetActive(false);
        SetFinalHomeState();
        SetFinalStartBarState(true);
        UpdateFooterState(false);

        AddButtonListener(chooseButton, OpenDestinations, "Choose destination button");
        AddButtonListener(backButton, CloseDestinations, "Back button");
        AddButtonListener(startButton, StartNavigation, "Start navigation button");
        if (searchClearButton != null)
            AddButtonListener(searchClearButton, ClearSearch, "Clear search button");

        if (searchInput != null)
        {
            searchInput.onValueChanged.RemoveListener(OnSearchChanged);
            searchInput.onValueChanged.AddListener(OnSearchChanged);
            searchInput.onSelect.RemoveListener(OnSearchSelected);
            searchInput.onSelect.AddListener(OnSearchSelected);
            searchInput.onDeselect.RemoveListener(OnSearchDeselected);
            searchInput.onDeselect.AddListener(OnSearchDeselected);
        }

        BuildCategoryChips();
        AddPressFeedback(chooseButton);
        AttachScalePress(backButton, 0.95f);
        AttachScalePress(startButton, 0.97f);
        StartCoroutine(AnimateHomeInSafely());
        RefreshList(true);

        bool reopen = OpenDestinationsOnLoad || PlayerPrefs.GetInt(ReopenDestinationsKey, 0) == 1;
        if (PlayerPrefs.GetInt(ReopenDestinationsKey, 0) == 1)
        {
            PlayerPrefs.DeleteKey(ReopenDestinationsKey);
            PlayerPrefs.Save();
        }

        if (reopen)
        {
            OpenDestinationsOnLoad = false;
            OpenDestinations();
        }
    }

    private void ResolveOptionalSheetReferences()
    {
        if (categoryContent != null && chipsScroll == null)
            chipsScroll = categoryContent.GetComponentInParent<ScrollRect>();
        if (listContent != null && listCanvasGroup == null)
        {
            listCanvasGroup = listContent.GetComponent<CanvasGroup>();
            if (listCanvasGroup == null) listCanvasGroup = listContent.gameObject.AddComponent<CanvasGroup>();
            listCanvasGroup.blocksRaycasts = true;
            listCanvasGroup.interactable = true;
        }
        if (searchClearButton == null && searchInput != null && searchInput.transform.parent != null)
        {
            Transform clearTf = searchInput.transform.parent.Find("ClearButton");
            if (clearTf != null) searchClearButton = clearTf.GetComponent<Button>();
        }
        if (selectedCaptionText == null && startBar != null)
        {
            Transform capTf = startBar.Find("SelectedTextGroup/SelectedCaption");
            if (capTf != null) selectedCaptionText = capTf.GetComponent<TMP_Text>();
        }
        if (startButton != null && startButtonCanvasGroup == null)
        {
            startButtonCanvasGroup = startButton.GetComponent<CanvasGroup>();
            if (startButtonCanvasGroup == null) startButtonCanvasGroup = startButton.gameObject.AddComponent<CanvasGroup>();
        }
    }

    private static void ConfigureEventSystem()
    {
        EventSystem es = EventSystem.current;
        if (es == null) return;
        float dpiScale = Screen.dpi > 0f ? Screen.dpi / 160f : 2f;
        es.pixelDragThreshold = Mathf.RoundToInt(Mathf.Clamp(8f * dpiScale, 12f, 22f));
    }

    private void ClearSearch()
    {
        if (searchInput == null) return;
        searchInput.text = string.Empty;
        UpdateSearchClearButton();
    }

    private void UpdateSearchClearButton()
    {
        if (searchClearButton == null || searchInput == null) return;
        searchClearButton.gameObject.SetActive(!string.IsNullOrEmpty(searchInput.text));
    }

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        bool back = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        bool back = Input.GetKeyDown(KeyCode.Escape);
#endif
        if (!back) return;

        if (sheetOpen) CloseDestinations();
        else Application.Quit();
    }

    private void ValidateRequiredReferences()
    {
        CheckReference(homePanel, nameof(homePanel));
        CheckReference(destinationsSheet, nameof(destinationsSheet));
        CheckReference(backgroundImage, nameof(backgroundImage));
        CheckReference(gradientFade, nameof(gradientFade));
        CheckReference(destinationDimOverlay, nameof(destinationDimOverlay));
        CheckReference(greetingText, nameof(greetingText));
        CheckReference(chooseButton, nameof(chooseButton));
        CheckReference(backButton, nameof(backButton));
        CheckReference(destinationCountText, nameof(destinationCountText));
        CheckReference(searchInput, nameof(searchInput));
        CheckReference(categoryContent, nameof(categoryContent));
        CheckReference(listScroll, nameof(listScroll));
        CheckReference(listContent, nameof(listContent));
        CheckReference(scrollViewport, nameof(scrollViewport));
        CheckReference(noResultsText, nameof(noResultsText));
        CheckReference(startBar, nameof(startBar));
        CheckReference(selectedNameText, nameof(selectedNameText));
        CheckReference(startButton, nameof(startButton));
        CheckReference(cardPrefab, nameof(cardPrefab));
        CheckReference(cardSprite, nameof(cardSprite));
        CheckReference(menuFont, nameof(menuFont));

        if (homeEntrance == null || homeEntranceRects == null || homeEntrance.Length != homeEntranceRects.Length)
            Debug.LogError("GeoGlow menu: Home entrance groups and positions are missing or do not match.", this);
    }

    private void CheckReference(UnityEngine.Object value, string fieldName)
    {
        if (value == null) Debug.LogError("GeoGlow menu: required reference '" + fieldName + "' is missing.", this);
    }

    private void AddButtonListener(Button button, UnityAction action, string label)
    {
        if (button == null) return;
        button.onClick.RemoveListener(action);
        button.onClick.AddListener(action);
    }

    private void SetFinalHomeState()
    {
        if (homeEntrance == null) return;
        for (int i = 0; i < homeEntrance.Length; i++)
        {
            if (homeEntrance[i] != null) homeEntrance[i].alpha = 1f;
            if (homeEntranceRects != null && i < homeEntranceRects.Length && homeEntranceRects[i] != null)
                homeEntranceRects[i].localScale = Vector3.one;
        }
        if (homePanel != null)
        {
            RectTransform hc = homePanel.transform.Find("HomeContent") as RectTransform;
            if (hc != null) LayoutRebuilder.MarkLayoutForRebuild(hc);
        }
    }

    private void SetFinalStartBarState(bool visible)
    {
        if (startBar == null) return;
        startBar.localScale = Vector3.one;
        startBar.gameObject.SetActive(visible);
    }

    private IEnumerator AnimateHomeInSafely()
    {
        if (homeEntrance == null) yield break;
        try
        {
            for (int i = 0; i < homeEntrance.Length; i++)
            {
                CanvasGroup group = homeEntrance[i];
                if (group != null) group.alpha = 1f;
            }
        }
        finally
        {
            SetFinalHomeState();
        }
        yield break;
    }

    private void BuildCategoryChips()
    {
        if (categoryContent == null || menuFont == null || cardSprite == null) return;
        foreach (Transform child in categoryContent) Destroy(child.gameObject);
        chips.Clear();

        CampusDestination[] all = CampusDestinationCatalog.All ?? Array.Empty<CampusDestination>();
        var categories = all.Where(d => d != null && !string.IsNullOrWhiteSpace(d.category))
            .Select(d => d.category).Distinct().OrderBy(c => c).ToList();
        AddChip("All", MenuPalette.Teal, all.Length);
        foreach (string category in categories)
            AddChip(category, MenuPalette.Category(category), all.Count(d => d != null && d.category == category));
    }

    private void AddChip(string category, Color color, int count)
    {
        GameObject chipObject = new GameObject("Category - " + category, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CategoryChip));
        RectTransform rect = chipObject.GetComponent<RectTransform>();
        rect.SetParent(categoryContent, false);
        rect.sizeDelta = new Vector2(0, 84);
        LayoutElement layout = chipObject.AddComponent<LayoutElement>();
        layout.minHeight = 84;
        layout.preferredHeight = 84;

        Image image = chipObject.GetComponent<Image>();
        image.sprite = chipFilledSprite != null ? chipFilledSprite : cardSprite;
        image.type = Image.Type.Sliced;
        image.raycastTarget = true;
        Button button = chipObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;

        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.SetParent(rect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(24, 0);
        labelRect.offsetMax = new Vector2(-24, 0);
        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.font = menuFont;
        label.fontSize = 32;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;

        string chipText = category + "  (" + count + ")";
        Vector2 prefText = label.GetPreferredValues(chipText);
        layout.minWidth = Mathf.Ceil(prefText.x + 48f);
        layout.preferredWidth = layout.minWidth;

        CategoryChip chip = chipObject.GetComponent<CategoryChip>();
        chip.Bind(button, image, label);
        chip.SetSprites(chipFilledSprite != null ? chipFilledSprite : cardSprite, chipOutlineSprite != null ? chipOutlineSprite : cardSprite);
        chip.Setup(chipText, color, () => SelectCategory(category));
        chip.SetActive(category == selectedCategory);
        chips.Add(chip);
    }

    private void SelectCategory(string category)
    {
        selectedCategory = category;
        CategoryChip selectedChip = null;
        for (int i = 0; i < chips.Count; i++)
        {
            CategoryChip chip = chips[i];
            if (chip == null) continue;
            bool match = chip.name == "Category - " + category;
            chip.SetActive(match);
            if (match) selectedChip = chip;
        }
        ScrollChipIntoView(selectedChip);
        RefreshList(false, true);
    }

    private void ScrollChipIntoView(CategoryChip chip)
    {
        if (chip == null || categoryContent == null) return;
        if (chipsScroll == null) chipsScroll = categoryContent.GetComponentInParent<ScrollRect>();
        if (chipsScroll == null) return;

        RectTransform viewport = chipsScroll.viewport != null ? chipsScroll.viewport : chipsScroll.GetComponent<RectTransform>();
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(categoryContent);
        float contentW = categoryContent.rect.width;
        float viewW = viewport.rect.width;
        if (contentW <= viewW + 1f)
        {
            chipsScroll.StopMovement();
            categoryContent.anchoredPosition = new Vector2(0f, categoryContent.anchoredPosition.y);
            return;
        }
        RectTransform chipRt = chip.GetComponent<RectTransform>();
        float chipLeft = chipRt.localPosition.x - chipRt.rect.width * chipRt.pivot.x;
        float chipRight = chipLeft + chipRt.rect.width;
        float maxScroll = contentW - viewW;
        float currentOffset = Mathf.Clamp(-categoryContent.anchoredPosition.x, 0f, maxScroll);
        float targetOffset = currentOffset;
        if (chipLeft < currentOffset + 48f)
            targetOffset = Mathf.Max(0f, chipLeft - 48f);
        else if (chipRight > currentOffset + viewW - 112f)
            targetOffset = Mathf.Min(maxScroll, chipRight - viewW + 112f);
        chipsScroll.StopMovement();
        categoryContent.anchoredPosition = new Vector2(-targetOffset, categoryContent.anchoredPosition.y);
    }

    private void OpenDestinations()
    {
        if (sheetOpen || destinationsSheet == null || homePanel == null)
        {
            if (destinationsSheet == null || homePanel == null)
                Debug.LogError("GeoGlow menu: cannot open destinations because a panel reference is missing.", this);
            return;
        }

        sheetOpen = true;
        // Keep background completely unaltered (no dim overlay behind the sheet).
        if (destinationDimOverlay != null) destinationDimOverlay.SetActive(false);

        selectedCategory = "All";
        if (searchInput != null) searchInput.SetTextWithoutNotify(string.Empty);
        UpdateSearchClearButton();

        for (int i = 0; i < chips.Count; i++)
        {
            CategoryChip chip = chips[i];
            if (chip != null) chip.SetActive(chip.name == "Category - All");
        }
        if (chipsScroll != null) chipsScroll.horizontalNormalizedPosition = 0f;

        destinationsSheet.anchoredPosition = new Vector2(0f, hiddenSheetY);
        destinationsSheet.localScale = Vector3.one;
        destinationsSheet.gameObject.SetActive(true);
        UpdateFooterState(false);
        RefreshList(false, false);

        if (sheetSlideRoutine != null) StopCoroutine(sheetSlideRoutine);
        sheetSlideRoutine = StartCoroutine(SlideSheetSafely(0f, 0.30f));
    }

    private void CloseDestinations()
    {
        if (!sheetOpen) return;
        sheetOpen = false;
        StopListAnimations();
        if (destinationsSheet == null)
        {
            Debug.LogError("GeoGlow menu: cannot close destinations because the sheet reference is missing.", this);
            if (homePanel != null) homePanel.SetActive(true);
            if (destinationDimOverlay != null) destinationDimOverlay.SetActive(false);
            return;
        }
        if (sheetSlideRoutine != null) StopCoroutine(sheetSlideRoutine);
        sheetSlideRoutine = StartCoroutine(SlideSheetSafely(hiddenSheetY, 0.22f, () =>
        {
            destinationsSheet.gameObject.SetActive(false);
            if (destinationDimOverlay != null) destinationDimOverlay.SetActive(false);
            if (homePanel != null) homePanel.SetActive(true);
        }));
    }

    private IEnumerator SlideSheetSafely(float targetY, float duration, Action done = null)
    {
        RectTransform rect = destinationsSheet;
        if (rect == null) yield break;
        Vector2 finalPosition = new Vector2(0, targetY);
        bool isOpening = Mathf.Approximately(targetY, 0f);
        try
        {
            Vector2 startPosition = new Vector2(0, isOpening ? hiddenSheetY : rect.anchoredPosition.y);
            rect.gameObject.SetActive(true);
            rect.anchoredPosition = startPosition;
            float elapsed = 0f;
            float safeDuration = Mathf.Max(0.05f, duration);
            while (elapsed < safeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / safeDuration);
                float eased = isOpening ? 1f - Mathf.Pow(1f - t, 3f) : t * t * t;
                rect.anchoredPosition = Vector2.LerpUnclamped(startPosition, finalPosition, eased);
                yield return null;
            }
        }
        finally
        {
            rect.anchoredPosition = finalPosition;
            sheetSlideRoutine = null;
            if (isOpening) rect.gameObject.SetActive(true);
            else done?.Invoke();
        }
    }

    private void OnSearchChanged(string _)
    {
        UpdateSearchClearButton();
        ScheduleSearchRefresh();
    }

    /// <summary>
    /// Coalesces keystrokes into one list rebuild. Rebuilding on every character destroyed and
    /// re-instantiated the whole card list, which stuttered on mid-range phones.
    /// </summary>
    private void ScheduleSearchRefresh()
    {
        if (searchDebounceRoutine != null)
            StopCoroutine(searchDebounceRoutine);
        searchDebounceRoutine = StartCoroutine(SearchRefreshAfterDelay());
    }

    private IEnumerator SearchRefreshAfterDelay()
    {
        const float delay = 0.15f;
        float elapsed = 0f;
        while (elapsed < delay)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        searchDebounceRoutine = null;
        RefreshList(false, true);
    }
    private void OnSearchSelected(string _) => SetSearchFocus(true);
    private void OnSearchDeselected(string _) => SetSearchFocus(false);

    private void StopListAnimations()
    {
        if (searchDebounceRoutine != null)
        {
            StopCoroutine(searchDebounceRoutine);
            searchDebounceRoutine = null;
        }
        if (cardEntranceRoutine != null)
        {
            StopCoroutine(cardEntranceRoutine);
            cardEntranceRoutine = null;
        }
        if (listFadeRoutine != null)
        {
            StopCoroutine(listFadeRoutine);
            listFadeRoutine = null;
        }
        for (int i = 0; i < visibleCards.Count; i++)
        {
            if (visibleCards[i] != null) visibleCards[i].SetEntrance(1f);
        }
        if (listCanvasGroup != null)
        {
            listCanvasGroup.alpha = 1f;
            listCanvasGroup.blocksRaycasts = true;
        }
        if (listContent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(listContent);
    }

    private void RefreshList(bool logInitialCount, bool crossFade = false)
    {
        if (listContent == null)
        {
            Debug.LogError("GeoGlow menu: CardsContent reference is missing; cannot create destination cards.", this);
            return;
        }
        if (cardPrefab == null)
        {
            Debug.LogError("GeoGlow menu: DestinationCard prefab reference is missing; cannot create destination cards.", this);
            return;
        }

        StopListAnimations();

        for (int i = listContent.childCount - 1; i >= 0; i--)
        {
            GameObject oldChild = listContent.GetChild(i).gameObject;
            oldChild.SetActive(false);
            Destroy(oldChild);
        }
        visibleCards.Clear();

        CampusDestination[] catalog = CampusDestinationCatalog.All ?? Array.Empty<CampusDestination>();
        if (catalog.Length == 0)
            Debug.LogError("GeoGlow menu: CampusDestinationCatalog.All contains no destinations.", this);

        string query = searchInput == null ? string.Empty : searchInput.text.Trim();
        matchingCache.Clear();
        for (int i = 0; i < catalog.Length; i++)
        {
            CampusDestination d = catalog[i];
            if (d == null) continue;
            if (selectedCategory != "All" && d.category != selectedCategory) continue;
            if (!string.IsNullOrEmpty(query) && (string.IsNullOrEmpty(d.name) || d.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)) continue;
            matchingCache.Add(d);
        }
        // Snapshot the stored preference once per rebuild instead of re-reading and re-splitting
        // PlayerPrefs inside the comparison, which used to run O(n log n) times per keystroke.
        var favorites = GetFavorites();
        var recent = GetRecent();
        matchingCache.Sort((a, b) =>
        {
            int favCmp = favorites.Contains(b.name).CompareTo(favorites.Contains(a.name));
            if (favCmp != 0) return favCmp;
            return RecentRank(recent, a.name).CompareTo(RecentRank(recent, b.name));
        });

        if (destinationCountText != null)
            destinationCountText.text = matchingCache.Count + (matchingCache.Count == 1 ? " place" : " places");

        int created = 0;
        for (int i = 0; i < matchingCache.Count; i++)
            if (AddCard(matchingCache[i])) created++;

        if (noResultsText != null)
        {
            noResultsText.text = "No places in this category";
            noResultsText.gameObject.SetActive(matchingCache.Count == 0);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(listContent);
        if (listScroll != null) listScroll.verticalNormalizedPosition = 1f;

        if (!string.IsNullOrEmpty(pendingFavoriteBounceName))
        {
            for (int i = 0; i < visibleCards.Count; i++)
            {
                DestinationCard c = visibleCards[i];
                if (c != null && c.Destination != null && c.Destination.name == pendingFavoriteBounceName)
                {
                    c.SetFavorite(IsFavorite(c.Destination.name), true);
                    break;
                }
            }
            pendingFavoriteBounceName = null;
        }

        if (crossFade)
        {
            if (destinationsSheet != null && destinationsSheet.gameObject.activeInHierarchy)
                listFadeRoutine = StartCoroutine(CrossFadeListSafely());
        }
        else if (destinationsSheet != null && destinationsSheet.gameObject.activeInHierarchy)
        {
            cardEntranceRoutine = StartCoroutine(FadeCardsSafely());
        }

        if (logInitialCount || !hasLoggedInitialCardCount)
        {
            Debug.Log("Created " + created + " destination cards", this);
            hasLoggedInitialCardCount = true;
        }
    }

    private static int RecentRank(List<string> recent, string name)
    {
        int index = recent.IndexOf(name);
        return index < 0 ? int.MaxValue : index;
    }

    private bool AddCard(CampusDestination destination)
    {
        DestinationCard card = Instantiate(cardPrefab, listContent);
        if (card == null)
        {
            Debug.LogError("GeoGlow menu: failed to instantiate card for '" + destination.name + "'.", this);
            return false;
        }
        card.name = "Destination - " + destination.name;
        if (!card.Setup(destination, IsFavorite(destination.name), SelectCard, ToggleFavorite))
        {
            Debug.LogError("GeoGlow menu: DestinationCard prefab has incomplete references for '" + destination.name + "'.", card);
            Destroy(card.gameObject);
            return false;
        }
        card.SetEntrance(1f);
        if (selectedDestination != null && destination.name == selectedDestination.name) card.SetSelected(true);
        visibleCards.Add(card);
        return true;
    }

    private IEnumerator CrossFadeListSafely()
    {
        if (listCanvasGroup == null) yield break;
        try
        {
            listCanvasGroup.alpha = 0f;
            float elapsed = 0f;
            const float duration = 0.15f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                listCanvasGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
        }
        finally
        {
            if (listCanvasGroup != null)
            {
                listCanvasGroup.alpha = 1f;
                listCanvasGroup.blocksRaycasts = true;
            }
            listFadeRoutine = null;
        }
    }

    private IEnumerator FadeCardsSafely()
    {
        int count = Mathf.Min(6, visibleCards.Count);
        if (count == 0) yield break;

        Vector3[] finalPositions = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            DestinationCard card = visibleCards[i];
            if (card == null) continue;
            finalPositions[i] = card.transform.localPosition;
            card.SetEntrance(0f);
            card.transform.localPosition = finalPositions[i] + new Vector3(0f, -24f, 0f);
        }

        try
        {
            float totalDuration = (count - 1) * 0.03f + 0.18f;
            float elapsed = 0f;
            while (elapsed < totalDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                for (int i = 0; i < count; i++)
                {
                    DestinationCard card = visibleCards[i];
                    if (card == null) continue;
                    float localTime = elapsed - i * 0.03f;
                    if (localTime <= 0f) continue;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.18f));
                    card.SetEntrance(t);
                    card.transform.localPosition = Vector3.LerpUnclamped(finalPositions[i] + new Vector3(0f, -24f, 0f), finalPositions[i], t);
                }
                yield return null;
            }
        }
        finally
        {
            for (int i = 0; i < visibleCards.Count; i++)
            {
                DestinationCard card = visibleCards[i];
                if (card == null) continue;
                card.SetEntrance(1f);
                if (i < count) card.transform.localPosition = finalPositions[i];
            }
            if (listContent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(listContent);
            cardEntranceRoutine = null;
        }
    }

    private void SelectCard(DestinationCard card)
    {
        if (card == null || card.Destination == null)
        {
            Debug.LogError("GeoGlow menu: cannot select a card without a destination.", this);
            return;
        }
        bool firstSelection = selectedDestination == null;
        selectedDestination = card.Destination;
        for (int i = 0; i < visibleCards.Count; i++)
        {
            DestinationCard item = visibleCards[i];
            if (item != null) item.SetSelected(item.Destination != null && item.Destination.name == selectedDestination.name);
        }

        UpdateFooterState(firstSelection);
#if UNITY_ANDROID && !UNITY_EDITOR
        Handheld.Vibrate();
#endif
    }

    private void UpdateFooterState(bool animateSlide)
    {
        bool hasSelection = selectedDestination != null;
        if (selectedCaptionText != null)
            selectedCaptionText.text = "Selected";
        if (selectedNameText != null)
            selectedNameText.text = hasSelection ? selectedDestination.name : "No place selected";
        if (startButton != null)
            startButton.interactable = hasSelection;
        if (startButtonCanvasGroup != null)
            startButtonCanvasGroup.alpha = hasSelection ? 1f : 0.40f;

        if (animateSlide && hasSelection && !startVisible)
        {
            startVisible = true;
            if (startBarRoutine != null) StopCoroutine(startBarRoutine);
            startBarRoutine = StartCoroutine(SlideStartBarSafely());
        }
        else if (hasSelection)
        {
            startVisible = true;
        }
    }

    private IEnumerator SlideStartBarSafely()
    {
        RectTransform rect = startBar;
        if (rect == null) yield break;
        Vector2 finalPosition = Vector2.zero;
        try
        {
            rect.localScale = Vector3.one;
            rect.gameObject.SetActive(true);
            Vector2 startPosition = new Vector2(0f, -Mathf.Max(rect.rect.height * 0.25f, 24f));
            rect.anchoredPosition = startPosition;
            float elapsed = 0f;
            while (elapsed < 0.22f)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / 0.22f), 3f);
                rect.anchoredPosition = Vector2.LerpUnclamped(startPosition, finalPosition, t);
                yield return null;
            }
        }
        finally
        {
            rect.anchoredPosition = finalPosition;
            rect.localScale = Vector3.one;
            rect.gameObject.SetActive(true);
            startBarRoutine = null;
        }
    }

    private void ToggleFavorite(DestinationCard card)
    {
        if (card == null || card.Destination == null)
        {
            Debug.LogError("GeoGlow menu: cannot change favorite state for an incomplete card.", this);
            return;
        }
        HashSet<string> favorites = GetFavorites();
        bool added = favorites.Add(card.Destination.name);
        if (!added) favorites.Remove(card.Destination.name);
        PlayerPrefs.SetString(FavoritesKey, string.Join("|", favorites.OrderBy(s => s, StringComparer.Ordinal)));
        PlayerPrefs.Save();
        pendingFavoriteBounceName = added ? card.Destination.name : null;
        RefreshList(false, false);
    }

    private void StartNavigation()
    {
        if (selectedDestination == null)
        {
            SetMessage("Choose a destination first.");
            return;
        }

        // The AR scene resolves its target from this single atomic record, so the destination the user picked
        // here is exactly the one the arrow points at.
        NavigationTarget target = new NavigationTarget(
            selectedDestination.name, selectedDestination.latitude, selectedDestination.longitude);
        PlayerPrefs.SetString(NavigationTargetKey, NavigationSession.EncodeTarget(target));
        PlayerPrefs.Save();

        AddRecent(selectedDestination.name);
        PlayerPrefs.Save();

        // One AR scene serves every destination now. Legacy per-destination scenes are only used as a
        // fallback for builds that still contain them.
        string sceneName = ResolveNavigationScene();

        if (string.IsNullOrWhiteSpace(sceneName))
            sceneName = selectedDestination.sceneName;

        if (string.IsNullOrWhiteSpace(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            SetMessage("Sorry, " + selectedDestination.name + " is not available in this build.");
            return;
        }

        SceneManager.LoadScene(sceneName);
    }

    /// <summary>
    /// Prefers the single AR scene. Builds that predate it still contain the per-destination scenes, so the
    /// catalogue's scene name stays as a fallback instead of dead-ending the user.
    /// </summary>
    private static string ResolveNavigationScene()
    {
        if (Application.CanStreamedLevelBeLoaded(ArSceneName))
            return ArSceneName;

        return null;
    }

    private void SetMessage(string message)
    {
        if (noResultsText == null)
        {
            Debug.LogError("GeoGlow menu: cannot show status message because NoResults text is missing.", this);
            return;
        }
        noResultsText.text = message;
        noResultsText.gameObject.SetActive(true);
        CancelInvoke(nameof(HideMessage));
        Invoke(nameof(HideMessage), 3f);
    }

    private void HideMessage()
    {
        if (noResultsText != null) noResultsText.gameObject.SetActive(false);
    }

    private void SetSearchFocus(bool focused)
    {
        if (searchInput == null || searchInput.transform.parent == null)
        {
            Debug.LogError("GeoGlow menu: search field or its background is missing.", this);
            return;
        }
        Transform parent = searchInput.transform.parent;
        Outline outline = parent.GetComponent<Outline>();
        if (outline == null) outline = parent.gameObject.AddComponent<Outline>();
        outline.effectColor = MenuPalette.Teal;
        outline.effectDistance = new Vector2(2, 2);
        outline.enabled = focused;
    }

    private static string TimeGreeting()
    {
        int hour = DateTime.Now.Hour;
        return hour < 12 ? "Good morning" : hour < 17 ? "Good afternoon" : "Good evening";
    }

    private static HashSet<string> GetFavorites() => new HashSet<string>(PlayerPrefs.GetString(FavoritesKey, string.Empty).Split('|').Where(s => !string.IsNullOrEmpty(s)));
    private static bool IsFavorite(string name) => GetFavorites().Contains(name);
    private static List<string> GetRecent() => PlayerPrefs.GetString(RecentKey, string.Empty).Split('|').Where(s => !string.IsNullOrEmpty(s)).ToList();

    private static void AddRecent(string name)
    {
        List<string> recent = GetRecent();
        recent.Remove(name);
        recent.Insert(0, name);
        if (recent.Count > 4) recent.RemoveAt(recent.Count - 1);
        PlayerPrefs.SetString(RecentKey, string.Join("|", recent));
        PlayerPrefs.Save();
    }

    private static void AttachScalePress(Button button, float pressedScale)
    {
        if (button == null) return;
        PointerScaleHelper helper = button.GetComponent<PointerScaleHelper>();
        if (helper == null) helper = button.gameObject.AddComponent<PointerScaleHelper>();
        helper.Configure(button, pressedScale);
    }

    private static void AddPressFeedback(Button button)
    {
        if (button == null) return;
        EventTrigger trigger = button.GetComponent<EventTrigger>();
        if (trigger == null) trigger = button.gameObject.AddComponent<EventTrigger>();
        Graphic graphic = button.targetGraphic;
        Vector3 scale = button.transform.localScale;
        Color color = graphic == null ? Color.white : graphic.color;
        trigger.triggers = new List<EventTrigger.Entry>();
        AddTrigger(trigger, EventTriggerType.PointerDown, _ =>
        {
            button.transform.localScale = scale * 0.97f;
            if (graphic != null) graphic.color = color * 0.88f;
        });
        Action<BaseEventData> restore = _ =>
        {
            button.transform.localScale = scale;
            if (graphic != null) graphic.color = color;
        };
        AddTrigger(trigger, EventTriggerType.PointerUp, restore);
        AddTrigger(trigger, EventTriggerType.PointerExit, restore);
    }

    private static void AddTrigger(EventTrigger trigger, EventTriggerType type, Action<BaseEventData> action)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(data => action(data));
        trigger.triggers.Add(entry);
    }
}
