using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>A destination row populated directly from CampusDestinationCatalog.</summary>
public sealed class DestinationCard : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [SerializeField] private Button cardButton;
    [SerializeField] private Image cardBackground;
    [SerializeField] private Image badge;
    [SerializeField] private TMP_Text badgeLetter;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text detailText;
    [SerializeField] private Image leftEdge;
    [SerializeField] private Image checkMark;
    [SerializeField] private Button favoriteButton;
    [SerializeField] private Image favoriteIcon;
    [SerializeField] private Sprite favoriteOutline;
    [SerializeField] private Sprite favoriteFilled;

    private readonly HashSet<string> reportedMissing = new HashSet<string>();
    private CampusDestination destination;
    private Action<DestinationCard> select;
    private Action<DestinationCard> favorite;
    private bool isFavorite;
    private bool isSelected;
    private bool isPressed;
    private Coroutine bounceRoutine;

    private static readonly Color SelectedTint = new Color32(253, 240, 233, 255);    // light rust tint
    private static readonly Color PressedTint = new Color32(240, 233, 224, 255);     // cream-gray press
    private static readonly Color SubtitleBase = new Color32(30, 75, 99, 190);       // >=4.5:1 contrast
    private static readonly Color StarOutlineTint = new Color32(30, 75, 99, 165);

    private void Awake() => ResolveReferences();

    private void OnDisable()
    {
        if (bounceRoutine != null)
        {
            StopCoroutine(bounceRoutine);
            bounceRoutine = null;
        }
        if (favoriteIcon != null) favoriteIcon.rectTransform.localScale = Vector3.one;
        transform.localScale = Vector3.one;
        isPressed = false;
    }

    public void Bind(Button sourceButton, Image sourceBackground, Image sourceBadge, TMP_Text sourceBadgeLetter,
        TMP_Text sourceName, TMP_Text sourceDetail, Image sourceLeftEdge, Image sourceCheck,
        Button sourceFavoriteButton, Image sourceFavoriteIcon, Sprite sourceFavoriteOutline, Sprite sourceFavoriteFilled)
    {
        cardButton = sourceButton;
        cardBackground = sourceBackground;
        badge = sourceBadge;
        badgeLetter = sourceBadgeLetter;
        nameText = sourceName;
        detailText = sourceDetail;
        leftEdge = sourceLeftEdge;
        checkMark = sourceCheck;
        favoriteButton = sourceFavoriteButton;
        favoriteIcon = sourceFavoriteIcon;
        favoriteOutline = sourceFavoriteOutline;
        favoriteFilled = sourceFavoriteFilled;
    }

    private void ResolveReferences()
    {
        if (cardButton == null) cardButton = GetComponent<Button>();
        if (cardBackground == null) cardBackground = GetComponent<Image>();
        if (badge == null) badge = FindChild<Image>("Category badge");
        if (badgeLetter == null) badgeLetter = FindChild<TMP_Text>("Category initial");
        if (nameText == null) nameText = FindChild<TMP_Text>("Name");
        if (detailText == null) detailText = FindChild<TMP_Text>("Category and area");
        if (leftEdge == null) leftEdge = FindChild<Image>("Selected edge");
        if (checkMark == null) checkMark = FindChild<Image>("Selected check");
        if (favoriteButton == null)
        {
            Transform favoriteTransform = transform.Find("Favorite");
            if (favoriteTransform != null) favoriteButton = favoriteTransform.GetComponent<Button>();
        }
        if (favoriteIcon == null && favoriteButton != null)
        {
            Transform iconChild = favoriteButton.transform.Find("Icon");
            favoriteIcon = iconChild != null ? iconChild.GetComponent<Image>() : favoriteButton.GetComponent<Image>();
        }
    }

    private T FindChild<T>(string childName) where T : Component
    {
        Transform child = transform.Find(childName);
        if (child != null) return child.GetComponent<T>();
        foreach (T item in GetComponentsInChildren<T>(true))
            if (item.name == childName) return item;
        return null;
    }

    public CampusDestination Destination => destination;

    public bool Setup(CampusDestination value, bool favoriteState, Action<DestinationCard> onSelect, Action<DestinationCard> onFavorite)
    {
        ResolveReferences();
        destination = value;
        select = onSelect;
        favorite = onFavorite;
        isFavorite = favoriteState;
        isPressed = false;
        transform.localScale = Vector3.one;

        bool complete = true;
        complete &= Require(cardButton, nameof(cardButton));
        complete &= Require(cardBackground, nameof(cardBackground));
        complete &= Require(badge, nameof(badge));
        complete &= Require(badgeLetter, nameof(badgeLetter));
        complete &= Require(nameText, nameof(nameText));
        complete &= Require(detailText, nameof(detailText));
        complete &= Require(leftEdge, nameof(leftEdge));
        complete &= Require(checkMark, nameof(checkMark));
        complete &= Require(favoriteButton, nameof(favoriteButton));
        complete &= Require(favoriteIcon, nameof(favoriteIcon));
        complete &= Require(favoriteOutline, nameof(favoriteOutline));
        complete &= Require(favoriteFilled, nameof(favoriteFilled));
        if (value == null)
        {
            ReportMissing("destination");
            return false;
        }

        Color catColor = MenuPalette.Category(value.category);
        if (nameText != null)
        {
            nameText.text = value.name ?? "Unnamed destination";
            nameText.textWrappingMode = TextWrappingModes.NoWrap;
            nameText.overflowMode = TextOverflowModes.Ellipsis;
        }
        if (detailText != null)
        {
            string cat = value.category ?? "Other";
            string area = value.areaLabel ?? string.Empty;
            string hex = ColorUtility.ToHtmlStringRGB(AccessibleCategoryText(catColor));
            detailText.richText = true;
            detailText.color = SubtitleBase;
            detailText.text = "<color=#" + hex + "><b>" + cat + "</b></color>  •  " + area;
            detailText.textWrappingMode = TextWrappingModes.NoWrap;
            detailText.overflowMode = TextOverflowModes.Ellipsis;
        }
        if (badgeLetter != null)
        {
            badgeLetter.text = string.IsNullOrWhiteSpace(value.category) ? "•" : value.category.Substring(0, 1).ToUpperInvariant();
            badgeLetter.outlineWidth = 0f;
            badgeLetter.color = Color.white;
        }
        if (badge != null) badge.color = catColor;

        if (cardButton != null)
        {
            cardButton.transition = Selectable.Transition.None;
            cardButton.onClick.RemoveAllListeners();
            cardButton.onClick.AddListener(() => select?.Invoke(this));
        }
        if (favoriteButton != null)
        {
            favoriteButton.onClick.RemoveAllListeners();
            favoriteButton.onClick.AddListener(() => favorite?.Invoke(this));
        }

        SetFavorite(favoriteState);
        SetSelected(false);
        return complete;
    }

    private static Color AccessibleCategoryText(Color source)
    {
        // Darken lighter category hues slightly so subtitle text keeps strong contrast on white cards.
        Color.RGBToHSV(source, out float h, out float s, out float v);
        return Color.HSVToRGB(h, Mathf.Clamp01(s * 1.08f), Mathf.Min(v, 0.56f));
    }

    private bool Require(UnityEngine.Object value, string fieldName)
    {
        if (value != null) return true;
        ReportMissing(fieldName);
        return false;
    }

    private void ReportMissing(string fieldName)
    {
        if (reportedMissing.Add(fieldName))
            Debug.LogError("DestinationCard on '" + name + "' is missing required reference '" + fieldName + "'.", this);
    }

    public void SetSelected(bool selected)
    {
        isSelected = selected;
        UpdateCardBackgroundVisual();

        if (leftEdge == null) ReportMissing(nameof(leftEdge));
        else leftEdge.enabled = selected;

        if (checkMark == null) ReportMissing(nameof(checkMark));
        else
        {
            checkMark.enabled = selected;
            checkMark.gameObject.SetActive(selected);
        }
    }

    public void SetFavorite(bool value)
    {
        SetFavorite(value, false);
    }

    public void SetFavorite(bool value, bool animate)
    {
        isFavorite = value;
        if (favoriteIcon == null)
        {
            ReportMissing(nameof(favoriteIcon));
            return;
        }

        Sprite icon = value ? favoriteFilled : favoriteOutline;
        if (icon == null)
        {
            ReportMissing(value ? nameof(favoriteFilled) : nameof(favoriteOutline));
            return;
        }
        favoriteIcon.sprite = icon;
        favoriteIcon.color = value ? MenuPalette.Terracotta : StarOutlineTint;

        if (animate && value && gameObject.activeInHierarchy)
        {
            if (bounceRoutine != null) StopCoroutine(bounceRoutine);
            bounceRoutine = StartCoroutine(BounceStar());
        }
        else
        {
            favoriteIcon.rectTransform.localScale = Vector3.one;
        }
    }

    public void SetEntrance(float alpha)
    {
        CanvasGroup group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = Mathf.Clamp01(alpha);
        group.blocksRaycasts = true;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        isPressed = true;
        transform.localScale = new Vector3(0.98f, 0.98f, 1f);
        UpdateCardBackgroundVisual();
    }

    public void OnPointerUp(PointerEventData eventData) => ClearPress();
    public void OnPointerExit(PointerEventData eventData) => ClearPress();

    private void ClearPress()
    {
        if (!isPressed) return;
        isPressed = false;
        transform.localScale = Vector3.one;
        UpdateCardBackgroundVisual();
    }

    private void UpdateCardBackgroundVisual()
    {
        if (cardBackground == null) return;
        if (isPressed) cardBackground.color = PressedTint;
        else cardBackground.color = isSelected ? SelectedTint : Color.white;
    }

    private IEnumerator BounceStar()
    {
        if (favoriteIcon == null) yield break;
        RectTransform rt = favoriteIcon.rectTransform;
        float half = 0.09f;
        float elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / half));
            float s = Mathf.Lerp(1f, 1.25f, t);
            rt.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / half));
            float s = Mathf.Lerp(1.25f, 1f, t);
            rt.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        rt.localScale = Vector3.one;
        bounceRoutine = null;
    }
}

public static class MenuPalette
{
    public static readonly Color Terracotta = Hex("B4532F");
    public static readonly Color Teal = Hex("1E4B63");
    public static readonly Color Amber = Hex("F2A65A");
    public static readonly Color SelectedCard = Hex("FDF0E9");
    public static readonly Color Cream = Hex("FBF4EA");
    public static readonly Color Brown = Hex("2A1F1A");
    public static readonly Color Muted = Hex("7A6A60");

    public static Color Category(string category)
    {
        switch ((category ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "academic": return Hex("1E4B63");
            case "library": return Hex("8A5A3C");
            case "canteen": return Hex("D98A3D");
            case "outdoor": return Hex("5E8C61");
            case "sports": return Hex("C4553D");
            case "hostel": return Hex("6B7F99");
            case "admin": return Hex("7B5E7B");
            case "services": return Hex("3E8E8A");
            default: return Hex("6B7684");
        }
    }

    private static Color Hex(string html)
    {
        ColorUtility.TryParseHtmlString("#" + html, out Color color);
        return color;
    }
}
