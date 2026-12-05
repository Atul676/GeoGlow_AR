using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Builds the editable GeoGlow home scene and its reusable UI assets.</summary>
public static class HomeSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/GeoGlowHome.unity";
    private const string SpriteFolder = "Assets/Menu/Sprites";
    private const string PrefabFolder = "Assets/Menu/Prefabs";
    private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

    [MenuItem("GeoGlow/Build Home Scene", priority = 10)]
    public static void Build()
    {
        // Building replaces Assets/Scenes/GeoGlowHome.unity wholesale, so make that explicit.
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog(
                "Rebuild home scene?",
                "This regenerates " + ScenePath + " and overwrites manual edits to it.\n\nContinue?",
                "Rebuild",
                "Cancel"))
        {
            return;
        }

        EnsureFolders();
        GenerateSprites();
        ConfigurePhoto();
        AssetDatabase.Refresh();

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null) throw new InvalidOperationException("TextMesh Pro Essentials are missing.");
        Sprite rounded40 = LoadSprite("rounded_40.png");
        Sprite rounded24 = LoadSprite("rounded_24.png");
        Sprite rounded20 = LoadSprite("rounded_20.png");
        Sprite circle = LoadSprite("badge_circle.png");
        Sprite fade = LoadSprite("bottom_fade.png");
        Sprite photo = AssetDatabase.LoadAssetAtPath<Sprite>(SpriteFolder + "/campus_bg.png");
        if (photo == null) throw new FileNotFoundException("Add campus_bg.png to Assets/Menu/Sprites.");

        CreateCardPrefab(font, rounded20, circle);
        DestinationCard cardPrefab = LoadCardPrefab();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildCanvas(scene, font, photo, fade, rounded40, rounded24, rounded20, circle, cardPrefab);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("GeoGlow Home Scene built. Review it in the Game view before building to Android.");
    }

    [MenuItem("GeoGlow/Repair Favorite Card")]
    public static void RepairFavoriteCard()
    {
        EnsureFolders();
        GenerateTealStar("favorite_star_outline.png", DrawStar);
        GenerateTealStar("favorite_star_filled.png", DrawFilledStar);
        AssetDatabase.Refresh();

        const string prefabPath = PrefabFolder + "/DestinationCard.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            DestinationCard card = root.GetComponent<DestinationCard>();
            Transform favorite = root.transform.Find("Favorite");
            if (card == null || favorite == null)
                throw new InvalidOperationException("DestinationCard prefab is missing its card script or Favorite button.");

            Transform label = favorite.Find("Label");
            if (label != null) UnityEngine.Object.DestroyImmediate(label.gameObject);

            Image favoriteIcon = favorite.GetComponent<Image>();
            if (favoriteIcon == null) favoriteIcon = favorite.gameObject.AddComponent<Image>();
            Sprite outline = LoadSprite("favorite_star_outline.png");
            Sprite filled = LoadSprite("favorite_star_filled.png");
            favoriteIcon.sprite = outline;
            favoriteIcon.type = Image.Type.Simple;
            favoriteIcon.preserveAspect = true;
            favoriteIcon.color = Color.white;
            var button = favorite.GetComponent<Button>();
            if (button != null) button.targetGraphic = favoriteIcon;

            var serialized = new SerializedObject(card);
            serialized.FindProperty("favoriteIcon").objectReferenceValue = favoriteIcon;
            serialized.FindProperty("favoriteOutline").objectReferenceValue = outline;
            serialized.FindProperty("favoriteFilled").objectReferenceValue = filled;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Favorite icon repaired: teal sprites assigned and missing-glyph label removed.");
    }

    [MenuItem("GeoGlow/Repair Home Menu")]
    public static void RepairHomeMenu()
    {
        EnsureFolders();
        GenerateSprites();
        AssetDatabase.Refresh();

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null) throw new InvalidOperationException("TextMesh Pro Essentials are missing.");
        GameObject prefab = CreateCardPrefab(font, LoadSprite("rounded_20.png"), LoadSprite("badge_circle.png"));
        DestinationCard prefabCard = prefab != null ? prefab.GetComponent<DestinationCard>() : null;
        if (prefabCard == null)
            throw new InvalidOperationException("DestinationCard prefab could not be created or loaded.");

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        AppMenuManager manager = UnityEngine.Object.FindFirstObjectByType<AppMenuManager>();
        if (manager == null) throw new InvalidOperationException("GeoGlowHome is missing AppMenuManager.");

        manager.cardPrefab = prefabCard;
        if (manager.destinationsSheet != null)
        {
            manager.destinationsSheet.gameObject.SetActive(false);
            manager.destinationsSheet.anchoredPosition = Vector2.zero;
        }
        if (manager.homePanel != null) manager.homePanel.SetActive(true);
        if (manager.startBar != null) manager.startBar.gameObject.SetActive(false);
        if (manager.scrollViewport != null)
        {
            Vector2 listMin = manager.scrollViewport.anchorMin;
            listMin.y = 0f;
            manager.scrollViewport.anchorMin = listMin;
        }

        TMP_Text campus = FindText("CampusLabel");
        if (campus != null)
        {
            campus.color = MenuPalette.Cream;
            campus.fontSize = 40;
            Shadow shadow = campus.GetComponent<Shadow>();
            if (shadow == null) shadow = campus.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.42f);
            shadow.effectDistance = new Vector2(1.5f, -2f);
        }

        TMP_Text accessNote = FindText("AccessNote");
        if (accessNote != null)
        {
            accessNote.fontSize = Mathf.Max(36f, accessNote.fontSize);
            accessNote.color = MenuPalette.Cream;
            AndroidMenuPermissions permissions = manager.GetComponent<AndroidMenuPermissions>();
            if (permissions == null) permissions = manager.gameObject.AddComponent<AndroidMenuPermissions>();
            permissions.Bind(accessNote);
        }
        else Debug.LogError("GeoGlow menu repair: AccessNote text could not be found.", manager);

        ValidateNoMissingMenuScripts(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("GeoGlow Home Menu repaired. Runtime card diagnostics and Android permissions are enabled.");
    }

    private static TMP_Text FindText(string objectName)
    {
        GameObject target = GameObject.Find(objectName);
        return target != null ? target.GetComponent<TMP_Text>() : null;
    }

    private static void ValidateNoMissingMenuScripts(Scene scene)
    {
        int missing = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
        foreach (Component component in item.GetComponents<Component>())
        {
            if (component != null) continue;
            missing++;
            Debug.LogError("GeoGlow menu repair: missing script on '" + item.name + "'.", item.gameObject);
        }
        if (missing == 0) Debug.Log("GeoGlowHome menu scene has no missing scripts.");
    }

    private static void EnsureFolders()
    {
        foreach (string path in new[] { "Assets/Menu", "Assets/Menu/Scripts", "Assets/Menu/Editor", PrefabFolder, SpriteFolder })
        {
            if (AssetDatabase.IsValidFolder(path)) continue;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }

    /// <summary>Loads the card prefab with a clear error instead of a NullReferenceException.</summary>
    private static DestinationCard LoadCardPrefab()
    {
        string path = PrefabFolder + "/DestinationCard.prefab";
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null)
            throw new FileNotFoundException("DestinationCard prefab is missing. Run GeoGlow/Repair Home Menu to regenerate it.", path);

        DestinationCard card = asset.GetComponent<DestinationCard>();
        if (card == null)
            throw new InvalidOperationException("DestinationCard prefab has no DestinationCard component.");

        return card;
    }

    private static void ConfigurePhoto()
    {
        string path = SpriteFolder + "/campus_bg.png";
        if (!File.Exists(path)) throw new FileNotFoundException("The attached tower photo must be copied to " + path);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.maxTextureSize = 2048;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
    }

    private static void GenerateSprites()
    {
        GenerateRounded("rounded_40.png", 128, 42, 1f);
        GenerateRounded("rounded_24.png", 128, 28, 1f);
        GenerateRounded("rounded_20.png", 128, 22, 1f);
        GenerateRounded("card_shadow.png", 128, 22, 0.14f);
        GenerateCircle("badge_circle.png", 128);
        GenerateBottomFade("bottom_fade.png", 128, 512);
        GenerateIcon("icon_search.png", 96, DrawSearch);
        GenerateIcon("icon_back.png", 96, DrawBack);
        GenerateIcon("icon_star.png", 96, DrawStar);
        GenerateIcon("icon_star_filled.png", 96, DrawFilledStar);
        GenerateTealStar("favorite_star_outline.png", DrawStar);
        GenerateTealStar("favorite_star_filled.png", DrawFilledStar);
        GenerateIcon("icon_check.png", 96, DrawCheck);
        GenerateIcon("icon_handle.png", 128, DrawHandle);
    }

    private static void GenerateRounded(string file, int size, int radius, float alpha)
    {
        var texture = NewTexture(size, size);
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
        {
            bool inside = InRoundedRect(x, y, size, size, radius);
            texture.SetPixel(x, y, inside ? new Color(1, 1, 1, alpha) : Color.clear);
        }
        SaveSprite(texture, file, new Vector4(radius, radius, radius, radius));
    }

    private static void GenerateCircle(string file, int size)
    {
        var texture = NewTexture(size, size);
        float center = (size - 1) / 2f;
        float radius = size * 0.48f;
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            texture.SetPixel(x, y, Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) <= radius ? Color.white : Color.clear);
        SaveSprite(texture, file, Vector4.zero);
    }

    private static void GenerateBottomFade(string file, int width, int height)
    {
        var texture = NewTexture(width, height);
        Color brown = new Color32(42, 31, 26, 255);
        for (int y = 0; y < height; y++)
        {
            float fromBottom = y / (float)(height - 1);
            float fade = 1f - Mathf.SmoothStep(0, 1, Mathf.Clamp01(fromBottom / 0.74f));
            float alpha = Mathf.Lerp(0.70f, 0f, Mathf.Clamp01(fromBottom / 0.74f));
            if (fromBottom > 0.74f) alpha = 0;
            Color pixel = brown; pixel.a = alpha * fade;
            for (int x = 0; x < width; x++) texture.SetPixel(x, y, pixel);
        }
        SaveSprite(texture, file, Vector4.zero);
    }

    private static void GenerateIcon(string file, int size, Action<Texture2D> draw)
    {
        var texture = NewTexture(size, size);
        draw(texture);
        SaveSprite(texture, file, Vector4.zero);
    }

    private static void GenerateTealStar(string file, Action<Texture2D> draw)
    {
        var texture = NewTexture(96, 96);
        draw(texture);
        Color32 teal = new Color32(30, 75, 99, 255);
        for (int y = 0; y < texture.height; y++) for (int x = 0; x < texture.width; x++)
        {
            byte alpha = (byte)Mathf.RoundToInt(texture.GetPixel(x, y).a * 255f);
            texture.SetPixel(x, y, new Color32(teal.r, teal.g, teal.b, alpha));
        }
        SaveSprite(texture, file, Vector4.zero);
    }

    private static Texture2D NewTexture(int width, int height)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
        tex.SetPixels(Enumerable.Repeat(Color.clear, width * height).ToArray());
        return tex;
    }

    private static bool InRoundedRect(int x, int y, int width, int height, float radius)
    {
        float cx = Mathf.Clamp(x, radius, width - radius - 1);
        float cy = Mathf.Clamp(y, radius, height - radius - 1);
        return (x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius;
    }

    private static void DrawLine(Texture2D tex, Vector2 a, Vector2 b, float thickness)
    {
        int steps = Mathf.CeilToInt(Vector2.Distance(a, b) * 2);
        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(a, b, steps == 0 ? 0 : i / (float)steps);
            int r = Mathf.CeilToInt(thickness / 2);
            for (int y = -r; y <= r; y++) for (int x = -r; x <= r; x++)
                if (p.x + x >= 0 && p.x + x < tex.width && p.y + y >= 0 && p.y + y < tex.height)
                    tex.SetPixel((int)p.x + x, (int)p.y + y, Color.white);
        }
    }

    private static void DrawSearch(Texture2D t)
    {
        Vector2 c = new Vector2(39, 41);
        for (int y = 13; y < 70; y++) for (int x = 13; x < 70; x++)
        {
            float d = Vector2.Distance(new Vector2(x, y), c);
            if (d > 19 && d < 25) t.SetPixel(x, y, Color.white);
        }
        DrawLine(t, new Vector2(56, 23), new Vector2(80, 1), 7);
    }

    private static void DrawBack(Texture2D t)
    {
        DrawLine(t, new Vector2(70, 48), new Vector2(24, 48), 8);
        DrawLine(t, new Vector2(24, 48), new Vector2(47, 72), 8);
        DrawLine(t, new Vector2(24, 48), new Vector2(47, 24), 8);
    }

    private static void DrawCheck(Texture2D t)
    {
        DrawLine(t, new Vector2(16, 49), new Vector2(38, 27), 9);
        DrawLine(t, new Vector2(38, 27), new Vector2(80, 73), 9);
    }

    private static void DrawStar(Texture2D t)
    {
        Vector2 center = new Vector2(48, 48);
        Vector2[] points = new Vector2[10];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = Mathf.PI / 2 + i * Mathf.PI / 5;
            float radius = i % 2 == 0 ? 41 : 18;
            points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
        for (int i = 0; i < points.Length; i++) DrawLine(t, points[i], points[(i + 1) % points.Length], 5);
    }

    private static void DrawFilledStar(Texture2D t)
    {
        Vector2 center = new Vector2(48, 48);
        Vector2[] points = new Vector2[10];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = Mathf.PI / 2 + i * Mathf.PI / 5;
            float radius = i % 2 == 0 ? 42 : 18;
            points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
        for (int y = 5; y < 91; y++) for (int x = 5; x < 91; x++)
            if (InsidePolygon(new Vector2(x + 0.5f, y + 0.5f), points)) t.SetPixel(x, y, Color.white);
    }

    private static bool InsidePolygon(Vector2 point, Vector2[] polygon)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            bool crosses = (polygon[i].y > point.y) != (polygon[j].y > point.y) &&
                point.x < (polygon[j].x - polygon[i].x) * (point.y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x;
            if (crosses) inside = !inside;
        }
        return inside;
    }

    private static void DrawHandle(Texture2D t)
    {
        for (int y = 55; y < 73; y++) for (int x = 14; x < 114; x++) t.SetPixel(x, y, Color.white);
    }

    private static void SaveSprite(Texture2D texture, string file, Vector4 border)
    {
        texture.Apply();
        string path = SpriteFolder + "/" + file;
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.maxTextureSize = 2048;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteBorder = border;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
    }

    private static Sprite LoadSprite(string file) => AssetDatabase.LoadAssetAtPath<Sprite>(SpriteFolder + "/" + file);

    private static GameObject CreateCardPrefab(TMP_FontAsset font, Sprite panelSprite, Sprite circle)
    {
        string path = PrefabFolder + "/DestinationCard.prefab";
        GameObject root = new GameObject("DestinationCard", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(HorizontalLayoutGroup), typeof(DestinationCard));
        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(0, 170);
        var layout = root.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(22, 22, 14, 14);
        layout.spacing = 18;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true; layout.childControlHeight = true;
        layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;
        root.GetComponent<LayoutElement>().preferredHeight = 170;
        var background = root.GetComponent<Image>(); background.sprite = panelSprite; background.type = Image.Type.Sliced; background.color = Color.white;
        var cardButton = root.GetComponent<Button>(); cardButton.targetGraphic = background;

        var shadow = CreateImage(root.transform, "Flat card shadow", LoadSprite("card_shadow.png"), new Color(0.12f, 0.09f, 0.07f, 1), true);
        Stretch(shadow.rectTransform, new Vector2(0, -8), new Vector2(0, -8));
        shadow.transform.SetAsFirstSibling(); shadow.raycastTarget = false;
        shadow.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        var left = CreateImage(root.transform, "Selected edge", panelSprite, new Color32(30, 75, 99, 255), true);
        var leftLayout = left.gameObject.AddComponent<LayoutElement>(); leftLayout.minWidth = leftLayout.preferredWidth = 6;
        var badge = CreateImage(root.transform, "Category badge", circle, Color.white);
        var badgeLayout = badge.gameObject.AddComponent<LayoutElement>(); badgeLayout.minWidth = badgeLayout.preferredWidth = 92; badgeLayout.minHeight = badgeLayout.preferredHeight = 92;
        var letter = CreateText(badge.transform, "Category initial", "A", 42, Color.white, true, TextAlignmentOptions.Center, null);
        Stretch(letter.rectTransform, Vector2.zero, Vector2.zero);
        letter.raycastTarget = false;
        var details = new GameObject("Destination details", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        details.transform.SetParent(root.transform, false);
        var detailsLayout = details.GetComponent<VerticalLayoutGroup>(); detailsLayout.spacing = 4; detailsLayout.childControlWidth = true; detailsLayout.childControlHeight = true; detailsLayout.childForceExpandHeight = false;
        details.GetComponent<LayoutElement>().flexibleWidth = 1;
        var name = CreateText(details.transform, "Name", "Destination", 40, MenuPalette.Brown, true, TextAlignmentOptions.MidlineLeft, 62);
        var detail = CreateText(details.transform, "Category and area", "Category  •  Area", 32, MenuPalette.Muted, false, TextAlignmentOptions.MidlineLeft, 46);
        name.textWrappingMode = TextWrappingModes.Normal; detail.textWrappingMode = TextWrappingModes.Normal;
        var favorite = CreateButton(root.transform, "Favorite", string.Empty, panelSprite, Color.clear, font, 46, 62);
        var favoriteLayout = favorite.GetComponent<LayoutElement>(); favoriteLayout.minWidth = favoriteLayout.preferredWidth = 62;
        UnityEngine.Object.DestroyImmediate(favorite.transform.Find("Label").gameObject);
        Image star = favorite.GetComponent<Image>();
        star.sprite = LoadSprite("favorite_star_outline.png"); star.type = Image.Type.Simple;
        star.color = Color.white; star.preserveAspect = true;
        star.raycastTarget = true;
        Image check = CreateImage(root.transform, "Selected check", LoadSprite("icon_check.png"), MenuPalette.Amber);
        LayoutElement checkLayout = check.gameObject.AddComponent<LayoutElement>(); checkLayout.minWidth = checkLayout.preferredWidth = 62;
        check.preserveAspect = true; check.raycastTarget = false;
        root.GetComponent<DestinationCard>().Bind(cardButton, background, badge, letter, name, detail, left, check, favorite, star,
            LoadSprite("favorite_star_outline.png"), LoadSprite("favorite_star_filled.png"));
        left.enabled = false; check.enabled = false;
        PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        AssetDatabase.Refresh();
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private static void BuildCanvas(Scene scene, TMP_FontAsset font, Sprite photo, Sprite fade, Sprite sheetSprite, Sprite buttonSprite,
        Sprite cardSprite, Sprite circle, DestinationCard cardPrefab)
    {
        var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        Image bg = CreateImage(canvasObject.transform, "BackgroundImage", photo, Color.white);
        Stretch(bg.rectTransform, Vector2.zero, Vector2.zero);
        var fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = photo.rect.width / photo.rect.height;
        bg.gameObject.AddComponent<BackgroundFitter>();

        Image gradient = CreateImage(canvasObject.transform, "LowerTextGradient", fade, Color.white);
        RectTransform gradientRect = gradient.rectTransform;
        gradientRect.anchorMin = Vector2.zero; gradientRect.anchorMax = new Vector2(1, 0.68f);
        gradientRect.offsetMin = gradientRect.offsetMax = Vector2.zero;
        gradient.raycastTarget = false;

        Image dim = CreateImage(canvasObject.transform, "DestinationsPhotoDim", null, new Color32(42, 31, 26, 178));
        Stretch(dim.rectTransform, Vector2.zero, Vector2.zero);
        dim.raycastTarget = false;
        dim.gameObject.SetActive(false);

        GameObject safeRoot = new GameObject("SafeArea", typeof(RectTransform), typeof(SafeAreaFitter));
        safeRoot.transform.SetParent(canvasObject.transform, false); Stretch(safeRoot.GetComponent<RectTransform>(), Vector2.zero, Vector2.zero);
        var eventObject = new GameObject("EventSystem", typeof(EventSystem));
        Type inputModule = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
        if (inputModule != null)
        {
            var module = eventObject.AddComponent(inputModule);
            inputModule.GetMethod("AssignDefaultActions")?.Invoke(module, null);
        }
        else eventObject.AddComponent<StandaloneInputModule>();

        GameObject menuCamera = new GameObject("Menu Camera", typeof(Camera));
        menuCamera.tag = "MainCamera";
        Camera camera = menuCamera.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(42, 31, 26, 255);
        camera.cullingMask = 0;

        GameObject home = new GameObject("HomePanel", typeof(RectTransform));
        home.transform.SetParent(safeRoot.transform, false); Stretch(home.GetComponent<RectTransform>(), Vector2.zero, Vector2.zero);
        RectTransform lower = new GameObject("HomeContent", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
        lower.SetParent(home.transform, false);
        lower.anchorMin = new Vector2(0, 0); lower.anchorMax = new Vector2(1, 0.56f); lower.pivot = new Vector2(0.5f, 0);
        lower.offsetMin = new Vector2(60, 36); lower.offsetMax = new Vector2(-60, 0);
        var homeLayout = lower.GetComponent<VerticalLayoutGroup>();
        homeLayout.padding = new RectOffset(0, 0, 20, 20); homeLayout.spacing = 12;
        homeLayout.childAlignment = TextAnchor.LowerLeft; homeLayout.childControlWidth = true; homeLayout.childControlHeight = true;
        homeLayout.childForceExpandWidth = true; homeLayout.childForceExpandHeight = false;

        TMP_Text campus = CreateText(lower, "CampusLabel", "SNUC CAMPUS", 40, MenuPalette.Cream, true, TextAlignmentOptions.MidlineLeft, 52);
        Shadow campusShadow = campus.gameObject.AddComponent<Shadow>();
        campusShadow.effectColor = new Color(0f, 0f, 0f, 0.42f);
        campusShadow.effectDistance = new Vector2(1.5f, -2f);
        TMP_Text title = CreateText(lower, "AppName", "GeoGlow", 112, Color.white, true, TextAlignmentOptions.MidlineLeft, 132);
        TMP_Text greeting = CreateText(lower, "Greeting", "Good afternoon", 40, Color.white, false, TextAlignmentOptions.MidlineLeft, 52);
        TMP_Text prompt = CreateText(lower, "Question", "Where would you like to go?", 56, Color.white, true, TextAlignmentOptions.MidlineLeft, 72);
        var choose = CreateButton(lower, "ChooseDestinationButton", "Choose a destination", buttonSprite, new Color32(180, 83, 47, 255), font, 42, 148);
        TMP_Text note = CreateText(lower, "AccessNote", "Location and camera access are needed for navigation.", 36, MenuPalette.Cream, false, TextAlignmentOptions.MidlineLeft, 76);
        note.textWrappingMode = TextWrappingModes.Normal;
        CanvasGroup[] entrance = { campus.gameObject.AddComponent<CanvasGroup>(), title.gameObject.AddComponent<CanvasGroup>(), greeting.gameObject.AddComponent<CanvasGroup>(), prompt.gameObject.AddComponent<CanvasGroup>(), choose.gameObject.AddComponent<CanvasGroup>(), note.gameObject.AddComponent<CanvasGroup>() };
        RectTransform[] entranceRects = { campus.rectTransform, title.rectTransform, greeting.rectTransform, prompt.rectTransform, choose.GetComponent<RectTransform>(), note.rectTransform };

        GameObject sheet = new GameObject("DestinationsPanel", typeof(RectTransform), typeof(Image));
        RectTransform sheetRect = sheet.GetComponent<RectTransform>(); sheetRect.SetParent(safeRoot.transform, false);
        sheetRect.anchorMin = new Vector2(0, 0); sheetRect.anchorMax = new Vector2(1, 0.82f); sheetRect.pivot = new Vector2(0.5f, 0);
        sheetRect.offsetMin = Vector2.zero; sheetRect.offsetMax = Vector2.zero;
        sheet.SetActive(false);
        var sheetImage = sheet.GetComponent<Image>(); sheetImage.sprite = sheetSprite; sheetImage.type = Image.Type.Sliced; sheetImage.color = MenuPalette.Cream;
        Image handle = CreateImage(sheet.transform, "GrabHandle", LoadSprite("icon_handle.png"), new Color32(122, 106, 96, 255));
        RectTransform handleRect = handle.rectTransform;
        handleRect.anchorMin = handleRect.anchorMax = new Vector2(0.5f, 1f); handleRect.pivot = new Vector2(0.5f, 1f);
        handleRect.anchoredPosition = new Vector2(0, -16); handleRect.sizeDelta = new Vector2(120, 14);
        handle.raycastTarget = false;

        GameObject controls = new GameObject("TopControls", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        controls.transform.SetParent(sheet.transform, false);
        RectTransform controlsRect = controls.GetComponent<RectTransform>();
        controlsRect.anchorMin = new Vector2(0, 0.78f); controlsRect.anchorMax = Vector2.one;
        controlsRect.offsetMin = new Vector2(32, 0); controlsRect.offsetMax = new Vector2(-32, -48);
        var controlsLayout = controls.GetComponent<VerticalLayoutGroup>(); controlsLayout.spacing = 12;
        controlsLayout.childControlWidth = true; controlsLayout.childControlHeight = true; controlsLayout.childForceExpandWidth = true; controlsLayout.childForceExpandHeight = false;
        controls.GetComponent<LayoutElement>().preferredHeight = 280;

        GameObject header = new GameObject("Header", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        header.transform.SetParent(controls.transform, false); header.GetComponent<LayoutElement>().preferredHeight = 82;
        var headerLayout = header.GetComponent<HorizontalLayoutGroup>(); headerLayout.spacing = 16; headerLayout.childControlWidth = true; headerLayout.childControlHeight = true; headerLayout.childForceExpandWidth = false; headerLayout.childForceExpandHeight = true;
        var back = CreateIconButton(header.transform, "BackButton", LoadSprite("icon_back.png"), buttonSprite, font, 64);
        var heading = CreateText(header.transform, "Heading", "Choose a destination", 60, MenuPalette.Teal, true, TextAlignmentOptions.MidlineLeft, 74);
        heading.GetComponent<LayoutElement>().flexibleWidth = 1;
        TMP_Text count = CreateText(header.transform, "DestinationCount", "11 places", 34, MenuPalette.Muted, false, TextAlignmentOptions.MidlineRight, 60);

        GameObject searchRow = new GameObject("SearchBox", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        searchRow.transform.SetParent(controls.transform, false); searchRow.GetComponent<LayoutElement>().preferredHeight = 82;
        var searchBg = searchRow.GetComponent<Image>(); searchBg.sprite = buttonSprite; searchBg.type = Image.Type.Sliced; searchBg.color = Color.white;
        var searchLayout = searchRow.GetComponent<HorizontalLayoutGroup>(); searchLayout.padding = new RectOffset(18, 18, 8, 8); searchLayout.spacing = 12; searchLayout.childControlWidth = true; searchLayout.childControlHeight = true; searchLayout.childForceExpandWidth = false; searchLayout.childForceExpandHeight = true;
        Image magnifier = CreateImage(searchRow.transform, "SearchIcon", LoadSprite("icon_search.png"), MenuPalette.Muted);
        var magnifierLayout = magnifier.gameObject.AddComponent<LayoutElement>(); magnifierLayout.minWidth = magnifierLayout.preferredWidth = 46;
        TMP_InputField input = CreateSearchInput(searchRow.transform, font);

        ScrollRect categoryScroll = CreateScroll(controls.transform, "CategoryScroll", true, out RectTransform categoryViewport, out RectTransform categoryContent);
        categoryScroll.GetComponent<LayoutElement>().preferredHeight = 78;
        var categoriesLayout = categoryContent.gameObject.AddComponent<HorizontalLayoutGroup>();
        categoriesLayout.spacing = 12; categoriesLayout.childControlWidth = true; categoriesLayout.childControlHeight = true; categoriesLayout.childForceExpandWidth = false; categoriesLayout.childForceExpandHeight = true;
        var categoriesFitter = categoryContent.gameObject.AddComponent<ContentSizeFitter>(); categoriesFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize; categoriesFitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        GameObject listRoot = new GameObject("DestinationList", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D), typeof(LayoutElement));
        RectTransform listRect = listRoot.GetComponent<RectTransform>(); listRect.SetParent(sheet.transform, false);
        listRect.anchorMin = new Vector2(0, 0); listRect.anchorMax = new Vector2(1, 0.78f); listRect.offsetMin = new Vector2(12, 8); listRect.offsetMax = new Vector2(-12, 0);
        listRect.gameObject.AddComponent<Image>().color = new Color32(251, 244, 234, 255);
        var listLayoutElement = listRoot.GetComponent<LayoutElement>(); listLayoutElement.flexibleHeight = 1; listLayoutElement.minHeight = 100;
        var listScroll = listRoot.GetComponent<ScrollRect>(); listScroll.horizontal = false; listScroll.vertical = true; listScroll.movementType = ScrollRect.MovementType.Clamped;
        listScroll.viewport = listRect;
        RectTransform content = new GameObject("CardsContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
        content.SetParent(listRect, false); content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1); content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
        var cardsLayout = content.GetComponent<VerticalLayoutGroup>(); cardsLayout.padding = new RectOffset(8, 8, 10, 14); cardsLayout.spacing = 14;
        cardsLayout.childControlWidth = true; cardsLayout.childControlHeight = true; cardsLayout.childForceExpandWidth = true; cardsLayout.childForceExpandHeight = false;
        var cardsFitter = content.GetComponent<ContentSizeFitter>(); cardsFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        listScroll.content = content;

        TMP_Text empty = CreateText(sheet.transform, "NoResults", "No destinations found", 38, MenuPalette.Muted, false, TextAlignmentOptions.Center, 80);
        empty.gameObject.SetActive(false);
        RectTransform emptyRect = empty.rectTransform; emptyRect.anchorMin = new Vector2(0.1f, 0.33f); emptyRect.anchorMax = new Vector2(0.9f, 0.58f); emptyRect.offsetMin = emptyRect.offsetMax = Vector2.zero;
        empty.raycastTarget = false;

        GameObject start = new GameObject("StartBar", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
        RectTransform startRect = start.GetComponent<RectTransform>(); startRect.SetParent(sheet.transform, false);
        startRect.anchorMin = new Vector2(0, 0); startRect.anchorMax = new Vector2(1, 0.17f); startRect.pivot = new Vector2(0.5f, 0);
        startRect.offsetMin = new Vector2(24, 8); startRect.offsetMax = new Vector2(-24, 0);
        var startImage = start.GetComponent<Image>(); startImage.sprite = buttonSprite; startImage.type = Image.Type.Sliced; startImage.color = Color.white;
        var startLayout = start.GetComponent<HorizontalLayoutGroup>(); startLayout.padding = new RectOffset(22, 22, 14, 14); startLayout.spacing = 18; startLayout.childControlWidth = true; startLayout.childControlHeight = true; startLayout.childForceExpandWidth = false; startLayout.childForceExpandHeight = true;
        TMP_Text selected = CreateText(start.transform, "SelectedName", "Selected: destination", 34, MenuPalette.Brown, false, TextAlignmentOptions.MidlineLeft, 80);
        selected.GetComponent<LayoutElement>().flexibleWidth = 1;
        Button begin = CreateButton(start.transform, "StartNavigationButton", "Start navigation", buttonSprite, new Color32(180, 83, 47, 255), font, 38, 144);
        begin.GetComponent<LayoutElement>().minWidth = 300;
        start.SetActive(false);

        var manager = safeRoot.gameObject.AddComponent<AppMenuManager>();
        manager.homePanel = home; manager.destinationsSheet = sheetRect; manager.backgroundImage = bg; manager.gradientFade = gradient.gameObject.AddComponent<CanvasGroup>(); manager.destinationDimOverlay = dim.gameObject;
        manager.greetingText = greeting; manager.chooseButton = choose; manager.homeEntrance = entrance; manager.homeEntranceRects = entranceRects;
        manager.backButton = back; manager.destinationCountText = count; manager.searchInput = input; manager.categoryContent = categoryContent;
        manager.listScroll = listScroll; manager.listContent = content; manager.scrollViewport = listRect; manager.noResultsText = empty;
        manager.startBar = startRect; manager.selectedNameText = selected; manager.startButton = begin; manager.cardPrefab = cardPrefab; manager.cardSprite = buttonSprite; manager.menuFont = font;

        AndroidMenuPermissions permissions = safeRoot.gameObject.AddComponent<AndroidMenuPermissions>();
        permissions.Bind(note);

        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static TMP_InputField CreateSearchInput(Transform parent, TMP_FontAsset font)
    {
        GameObject field = new GameObject("SearchInput", typeof(RectTransform), typeof(TMP_InputField), typeof(LayoutElement));
        field.transform.SetParent(parent, false); field.GetComponent<LayoutElement>().flexibleWidth = 1;
        TMP_Text text = CreateText(field.transform, "Text", string.Empty, 36, MenuPalette.Brown, false, TextAlignmentOptions.MidlineLeft, null);
        Stretch(text.rectTransform, new Vector2(8, 0), new Vector2(-8, 0));
        TMP_Text placeholder = CreateText(field.transform, "Placeholder", "Search destinations", 36, MenuPalette.Muted, false, TextAlignmentOptions.MidlineLeft, null);
        placeholder.fontStyle = FontStyles.Italic; Stretch(placeholder.rectTransform, new Vector2(8, 0), new Vector2(-8, 0));
        var input = field.GetComponent<TMP_InputField>(); input.textComponent = text; input.placeholder = placeholder;
        input.targetGraphic = parent.GetComponent<Image>(); input.lineType = TMP_InputField.LineType.SingleLine;
        input.selectionColor = new Color32(246, 217, 190, 255); input.caretColor = MenuPalette.Teal;
        return input;
    }

    private static ScrollRect CreateScroll(Transform parent, string name, bool horizontal, out RectTransform viewport, out RectTransform content)
    {
        GameObject root = new GameObject(name, typeof(RectTransform), typeof(ScrollRect), typeof(LayoutElement));
        root.transform.SetParent(parent, false);
        var scroll = root.GetComponent<ScrollRect>(); scroll.horizontal = horizontal; scroll.vertical = !horizontal; scroll.movementType = ScrollRect.MovementType.Clamped;
        GameObject view = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
        viewport = view.GetComponent<RectTransform>(); viewport.SetParent(root.transform, false); Stretch(viewport, Vector2.zero, Vector2.zero);
        view.GetComponent<Image>().color = new Color(1, 1, 1, 0); view.GetComponent<Image>().raycastTarget = true;
        content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>(); content.SetParent(viewport, false);
        content.anchorMin = horizontal ? new Vector2(0, 0) : new Vector2(0, 1); content.anchorMax = horizontal ? new Vector2(0, 1) : new Vector2(1, 1);
        content.pivot = horizontal ? new Vector2(0, 0.5f) : new Vector2(0.5f, 1); content.sizeDelta = Vector2.zero;
        scroll.viewport = viewport; scroll.content = content;
        return scroll;
    }

    private static Button CreateIconButton(Transform parent, string name, Sprite icon, Sprite buttonSprite, TMP_FontAsset font, float size)
    {
        Button button = CreateButton(parent, name, string.Empty, buttonSprite, Color.white, font, 32, size);
        var iconImage = CreateImage(button.transform, "Icon", icon, MenuPalette.Teal);
        RectTransform rect = iconImage.rectTransform; rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f); rect.sizeDelta = new Vector2(40, 40); rect.anchoredPosition = Vector2.zero;
        iconImage.raycastTarget = false;
        button.GetComponent<LayoutElement>().minWidth = button.GetComponent<LayoutElement>().preferredWidth = size;
        return button;
    }

    private static Button CreateButton(Transform parent, string name, string label, Sprite sprite, Color color, TMP_FontAsset font, float fontSize, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement)); go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>(); image.sprite = sprite; image.type = Image.Type.Sliced; image.color = color;
        var button = go.GetComponent<Button>(); button.targetGraphic = image;
        var element = go.GetComponent<LayoutElement>(); element.preferredHeight = height; element.minHeight = height;
        TMP_Text text = CreateText(go.transform, "Label", label, fontSize, Color.white, true, TextAlignmentOptions.Center, null);
        Stretch(text.rectTransform, new Vector2(22, 0), new Vector2(-22, 0));
        return button;
    }

    private static TMP_Text CreateText(Transform parent, string name, string value, float size, Color color, bool bold, TextAlignmentOptions alignment, float? preferredHeight)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        text.text = value; text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath); text.fontSize = size;
        text.color = color; text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        text.alignment = alignment; text.enableAutoSizing = false; text.textWrappingMode = TextWrappingModes.Normal; text.raycastTarget = false;
        if (preferredHeight.HasValue) go.AddComponent<LayoutElement>().preferredHeight = preferredHeight.Value;
        return text;
    }

    private static Image CreateImage(Transform parent, string name, Sprite sprite, Color color, bool first = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>(); image.sprite = sprite; image.color = color;
        if (first) image.type = Image.Type.Sliced;
        return image;
    }

    private static void Stretch(RectTransform rect, Vector2 insetMin, Vector2 insetMax)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = insetMin; rect.offsetMax = insetMax;
    }

}
