using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A destination row populated directly from CampusDestinationCatalog.</summary>
public sealed class DestinationCard : MonoBehaviour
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

    private void Awake() => ResolveReferences();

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
        if (favoriteIcon == null && favoriteButton != null) favoriteIcon = favoriteButton.GetComponent<Image>();
    }

    private T FindChild<T>(string childName) where T : Component
    {
        Transform child = transform.Find(childName);
        return child != null ? child.GetComponent<T>() : null;
    }

    public CampusDestination Destination => destination;

    public bool Setup(CampusDestination value, bool favoriteState, Action<DestinationCard> onSelect, Action<DestinationCard> onFavorite)
    {
        ResolveReferences();
        destination = value;
        select = onSelect;
        favorite = onFavorite;
        isFavorite = favoriteState;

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

        if (nameText != null) nameText.text = value.name ?? "Unnamed destination";
        if (detailText != null) detailText.text = (value.category ?? "Other") + "  •  " + (value.areaLabel ?? string.Empty);
        if (badgeLetter != null)
            badgeLetter.text = string.IsNullOrWhiteSpace(value.category) ? "•" : value.category.Substring(0, 1).ToUpperInvariant();
        if (badge != null) badge.color = MenuPalette.Category(value.category);
        if (badgeLetter != null)
        {
            badgeLetter.outlineColor = MenuPalette.Brown;
            badgeLetter.outlineWidth = 0.18f;
        }

        if (cardButton != null)
        {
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
        if (cardBackground == null) ReportMissing(nameof(cardBackground));
        else cardBackground.color = selected ? MenuPalette.SelectedCard : Color.white;

        if (leftEdge == null) ReportMissing(nameof(leftEdge));
        else leftEdge.enabled = selected;

        if (checkMark == null) ReportMissing(nameof(checkMark));
        else checkMark.enabled = selected;
    }

    public void SetFavorite(bool value)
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
        favoriteIcon.color = Color.white;
    }

    public void SetEntrance(float alpha)
    {
        CanvasGroup group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = Mathf.Clamp01(alpha);
    }
}

public static class MenuPalette
{
    public static readonly Color Terracotta = Hex("B4532F");
    public static readonly Color Teal = Hex("1E4B63");
    public static readonly Color Amber = Hex("F2A65A");
    public static readonly Color SelectedCard = Hex("F6D9BE");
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
