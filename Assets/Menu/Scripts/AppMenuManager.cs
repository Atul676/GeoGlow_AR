using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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

    private readonly List<DestinationCard> visibleCards = new List<DestinationCard>();
    private readonly List<CategoryChip> chips = new List<CategoryChip>();
    private CampusDestination selectedDestination;
    private string selectedCategory = "All";
    private float hiddenSheetY;
    private bool sheetOpen;
    private bool startVisible;
    private bool hasLoggedInitialCardCount;
    private Vector2[] homeFinalPositions;
    private const string FavoritesKey = "GeoGlow.Menu.Favorites";
    private const string RecentKey = "GeoGlow.Menu.Recent";

    private void Awake()
    {
        CaptureHomePositions();
        // Establish the fully visible layout before any optional animation runs.
        if (homePanel != null) homePanel.SetActive(true);
        if (destinationsSheet != null)
        {
            destinationsSheet.gameObject.SetActive(false);
            destinationsSheet.anchoredPosition = Vector2.zero;
            destinationsSheet.localScale = Vector3.one;
        }
        SetFinalHomeState();
        SetFinalStartBarState(false);
    }

    private void Start()
    {
        ValidateRequiredReferences();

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
        SetFinalStartBarState(false);

        AddButtonListener(chooseButton, OpenDestinations, "Choose destination button");
        AddButtonListener(backButton, CloseDestinations, "Back button");
        AddButtonListener(startButton, StartNavigation, "Start navigation button");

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
        AddPressFeedback(backButton);
        AddPressFeedback(startButton);
        StartCoroutine(AnimateHomeInSafely());
        RefreshList(true);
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
            {
                homeEntranceRects[i].localScale = Vector3.one;
                if (homeFinalPositions != null && i < homeFinalPositions.Length)
                    homeEntranceRects[i].anchoredPosition = homeFinalPositions[i];
            }
        }
    }

    private void CaptureHomePositions()
    {
        if (homeEntranceRects == null) return;
        homeFinalPositions = new Vector2[homeEntranceRects.Length];
        for (int i = 0; i < homeEntranceRects.Length; i++)
            if (homeEntranceRects[i] != null) homeFinalPositions[i] = homeEntranceRects[i].anchoredPosition;
    }

    private void SetFinalStartBarState(bool visible)
    {
        if (startBar == null) return;
        startBar.localScale = Vector3.one;
        startBar.gameObject.SetActive(visible);
    }

    private IEnumerator AnimateHomeInSafely()
    {
        if (homeEntrance == null || homeEntranceRects == null) yield break;
        try
        {
            for (int i = 0; i < homeEntrance.Length && i < homeEntranceRects.Length; i++)
            {
                CanvasGroup group = homeEntrance[i];
                RectTransform rect = homeEntranceRects[i];
                if (group == null || rect == null) continue;

                Vector2 finalPosition = rect.anchoredPosition;
                group.alpha = 0f;
                rect.anchoredPosition = finalPosition + Vector2.down * 30f;
                float elapsed = 0f;
                while (elapsed < 0.5f)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / 0.5f);
                    group.alpha = t;
                    rect.anchoredPosition = Vector2.Lerp(finalPosition + Vector2.down * 30f, finalPosition, t);
                    yield return null;
                }
                group.alpha = 1f;
                rect.anchoredPosition = finalPosition;
                yield return new WaitForSecondsRealtime(0.08f);
            }
        }
        finally
        {
            SetFinalHomeState();
        }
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
        rect.sizeDelta = new Vector2(0, 76);
        LayoutElement layout = chipObject.AddComponent<LayoutElement>();
        layout.minWidth = 110;
        layout.preferredWidth = Mathf.Max(150, category.Length * 18 + (count.ToString().Length + 4) * 13 + 40);

        Image image = chipObject.GetComponent<Image>();
        image.sprite = cardSprite;
        image.type = Image.Type.Sliced;
        Button button = chipObject.GetComponent<Button>();
        button.targetGraphic = image;

        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.SetParent(rect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(20, 0);
        labelRect.offsetMax = new Vector2(-20, 0);
        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.font = menuFont;
        label.fontSize = 34;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;

        CategoryChip chip = chipObject.GetComponent<CategoryChip>();
        chip.Bind(button, image, label);
        chip.Setup(category + "  (" + count + ")", color, () => SelectCategory(category));
        chip.SetActive(category == selectedCategory);
        AddPressFeedback(button);
        chips.Add(chip);
    }

    private void SelectCategory(string category)
    {
        selectedCategory = category;
        foreach (CategoryChip chip in chips)
            if (chip != null) chip.SetActive(chip.name == "Category - " + category);
        RefreshList(false);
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
        homePanel.SetActive(false);
        if (destinationDimOverlay != null) destinationDimOverlay.SetActive(true);
        destinationsSheet.anchoredPosition = Vector2.zero;
        destinationsSheet.localScale = Vector3.one;
        destinationsSheet.gameObject.SetActive(true);
        RefreshList(false);
        StartCoroutine(SlideSheetSafely(0f, 0.35f));
    }

    private void CloseDestinations()
    {
        if (!sheetOpen) return;
        sheetOpen = false;
        if (destinationsSheet == null)
        {
            Debug.LogError("GeoGlow menu: cannot close destinations because the sheet reference is missing.", this);
            if (homePanel != null) homePanel.SetActive(true);
            if (destinationDimOverlay != null) destinationDimOverlay.SetActive(false);
            return;
        }
        StartCoroutine(SlideSheetSafely(hiddenSheetY, 0.35f, () =>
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
        try
        {
            Vector2 startPosition = new Vector2(0, targetY == 0f ? hiddenSheetY : 0f);
            rect.anchoredPosition = finalPosition;
            rect.gameObject.SetActive(true);
            rect.anchoredPosition = startPosition;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                rect.anchoredPosition = Vector2.Lerp(startPosition, finalPosition, 1f - Mathf.Pow(1f - t, 3f));
                yield return null;
            }
        }
        finally
        {
            rect.anchoredPosition = finalPosition;
            if (targetY == 0f) rect.gameObject.SetActive(true);
            else done?.Invoke();
        }
    }

    private void OnSearchChanged(string _) => RefreshList(false);
    private void OnSearchSelected(string _) => SetSearchFocus(true);
    private void OnSearchDeselected(string _) => SetSearchFocus(false);

    private void RefreshList(bool logInitialCount)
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

        foreach (Transform child in listContent) Destroy(child.gameObject);
        visibleCards.Clear();

        CampusDestination[] catalog = CampusDestinationCatalog.All ?? Array.Empty<CampusDestination>();
        if (catalog.Length == 0)
            Debug.LogError("GeoGlow menu: CampusDestinationCatalog.All contains no destinations.", this);

        string query = searchInput == null ? string.Empty : searchInput.text.Trim();
        List<CampusDestination> matching = catalog.Where(d => d != null &&
                (selectedCategory == "All" || d.category == selectedCategory) &&
                (string.IsNullOrEmpty(query) || (!string.IsNullOrEmpty(d.name) && d.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)))
            .OrderByDescending(d => IsFavorite(d.name))
            .ThenBy(d => RecentIndex(d.name))
            .ToList();

        if (destinationCountText != null)
            destinationCountText.text = matching.Count + (matching.Count == 1 ? " place" : " places");

        int created = 0;
        foreach (CampusDestination destination in matching)
            if (AddCard(destination)) created++;

        if (noResultsText != null) noResultsText.gameObject.SetActive(matching.Count == 0);
        if (listScroll != null) listScroll.verticalNormalizedPosition = 1f;
        StartCoroutine(FadeCardsSafely());

        if (logInitialCount || !hasLoggedInitialCardCount)
        {
            Debug.Log("Created " + created + " destination cards", this);
            hasLoggedInitialCardCount = true;
        }
    }

    private int RecentIndex(string name)
    {
        int index = GetRecent().IndexOf(name);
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
        foreach (Button button in card.GetComponentsInChildren<Button>(true)) AddPressFeedback(button);
        if (selectedDestination != null && destination.name == selectedDestination.name) card.SetSelected(true);
        visibleCards.Add(card);
        return true;
    }

    private IEnumerator FadeCardsSafely()
    {
        try
        {
            for (int i = 0; i < visibleCards.Count; i++)
            {
                DestinationCard card = visibleCards[i];
                if (card == null) continue;
                CanvasGroup group = card.GetComponent<CanvasGroup>();
                if (group == null) group = card.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 1f;
                float elapsed = 0f;
                while (elapsed < 0.16f)
                {
                    elapsed += Time.unscaledDeltaTime;
                    group.alpha = Mathf.Clamp01(elapsed / 0.16f);
                    yield return null;
                }
                group.alpha = 1f;
                yield return new WaitForSecondsRealtime(0.04f);
            }
        }
        finally
        {
            foreach (DestinationCard card in visibleCards)
                if (card != null) card.SetEntrance(1f);
        }
    }

    private void SelectCard(DestinationCard card)
    {
        if (card == null || card.Destination == null)
        {
            Debug.LogError("GeoGlow menu: cannot select a card without a destination.", this);
            return;
        }
        selectedDestination = card.Destination;
        foreach (DestinationCard item in visibleCards)
            if (item != null) item.SetSelected(item.Destination != null && item.Destination.name == selectedDestination.name);

        if (selectedNameText != null) selectedNameText.text = "Selected: " + selectedDestination.name;
        if (!startVisible)
        {
            startVisible = true;
            if (scrollViewport != null)
            {
                Vector2 min = scrollViewport.anchorMin;
                min.y = 0.17f;
                scrollViewport.anchorMin = min;
                LayoutRebuilder.MarkLayoutForRebuild(scrollViewport);
            }
            SetFinalStartBarState(true);
            StartCoroutine(SlideStartBarSafely());
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        Handheld.Vibrate();
#endif
    }

    private IEnumerator SlideStartBarSafely()
    {
        RectTransform rect = startBar;
        if (rect == null) yield break;
        Vector2 finalPosition = rect.anchoredPosition;
        try
        {
            rect.localScale = Vector3.one;
            rect.anchoredPosition = finalPosition;
            rect.gameObject.SetActive(true);
            Vector2 startPosition = finalPosition + Vector2.down * Mathf.Max(rect.rect.height, 1f);
            rect.anchoredPosition = startPosition;
            float elapsed = 0f;
            while (elapsed < 0.25f)
            {
                elapsed += Time.unscaledDeltaTime;
                rect.anchoredPosition = Vector2.Lerp(startPosition, finalPosition, Mathf.SmoothStep(0f, 1f, elapsed / 0.25f));
                yield return null;
            }
        }
        finally
        {
            rect.anchoredPosition = finalPosition;
            rect.localScale = Vector3.one;
            rect.gameObject.SetActive(true);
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
        if (!favorites.Add(card.Destination.name)) favorites.Remove(card.Destination.name);
        PlayerPrefs.SetString(FavoritesKey, string.Join("|", favorites));
        RefreshList(false);
    }

    private void StartNavigation()
    {
        if (selectedDestination == null)
        {
            SetMessage("Choose a destination first.");
            return;
        }
        if (string.IsNullOrWhiteSpace(selectedDestination.sceneName) || !Application.CanStreamedLevelBeLoaded(selectedDestination.sceneName))
        {
            SetMessage("Sorry, " + selectedDestination.name + " is not available in this build.");
            return;
        }

        AddRecent(selectedDestination.name);
        SceneManager.LoadScene(selectedDestination.sceneName);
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
