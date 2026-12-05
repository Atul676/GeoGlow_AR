using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GeoGlow.AR;
using GeoGlow.Navigation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if AR_AVAILABLE
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;
#endif

namespace GeoGlow.EditorTools
{
    /// <summary>
    /// Generates the single AR navigation scene from code, so the AR scene is reviewable in git instead of
    /// being 11 hand-edited copies. Run "GeoGlow/Build AR Scene" after the AR packages finish resolving.
    ///
    /// The generated scene contains an XR Origin with AR session/plane/anchor managers, a screen-space HUD
    /// canvas, the arrow, the waypoint presenter and the fallback camera feed.
    /// </summary>
    public static class GeoGlowArSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/GeoGlowAR.unity";

        // Script GUID of Tracked Pose Driver (Input System). The scene YAML references it as m_Script, so its
        // presence is how we tell a tracked AR camera from one that will sit frozen at the origin.
        private const string TrackedPoseDriverGuid = "c2fadf230d1919748a9aa21d40f74619";
        private const string ArrowPrefabPath = "Assets/Prefabs/GPS_Arrow_ProBuilder.prefab";
        private const string WaypointPrefabPath = "Assets/Prefabs/Destination_WayPoint.prefab";
        private const string HomeSceneName = "GeoGlowHome";

        [MenuItem("GeoGlow/Build AR Scene", priority = 20)]
        public static void BuildArScene()
        {
            if (SceneExists() && !EditorUtility.DisplayDialog(
                    "Rebuild AR scene?",
                    "This regenerates " + ScenePath + " and replaces any manual edits in it.\n\nContinue?",
                    "Rebuild",
                    "Cancel"))
            {
                return;
            }

            GameObject arrowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPrefabPath);
            GameObject waypointPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WaypointPrefabPath);
            if (waypointPrefab == null)
                throw new InvalidOperationException("Missing " + WaypointPrefabPath + ".");

            if (arrowPrefab == null)
                Debug.LogWarning("GeoGlow AR scene: " + ArrowPrefabPath +
                                 " is missing; the HUD will build without a 3D arrow.");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateLighting();
            GameObject xrOrigin = CreateXrOrigin();
            Camera arCamera = xrOrigin.GetComponentInChildren<Camera>();
            CreateSessionSupport(xrOrigin, arCamera);
            CreateHud(xrOrigin, arrowPrefab, waypointPrefab);
            CreateEventSystem();
            ConfigureBuildSettings();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("GeoGlow AR scene built at " + ScenePath + ". Build and Run to a device to test: the Editor has no AR camera without a simulation provider.");
        }

        [MenuItem("GeoGlow/AR Setup Report", priority = 21)]
        public static void ReportSetup()
        {
            var report = new List<string>();

#if AR_AVAILABLE
            report.Add("AR Foundation assembly: FOUND");
#else
            report.Add("AR Foundation assembly: MISSING (enable or install com.unity.xr.arfoundation)");
#endif

            // Two separate questions: does the loader asset exist, and is it actually wired into the
            // Android loader list? A loader asset that exists but is not assigned produces exactly the
            // same dead build as a missing one, so report the assignment, not just the file.
            bool loaderAsset = AssetDatabase.FindAssets("t:XRLoader")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Any(path => path.IndexOf("arcore", StringComparison.OrdinalIgnoreCase) >= 0);

            report.Add(loaderAsset
                ? "ARCore loader asset: FOUND"
                : "ARCore loader asset: MISSING (re-enable ARCore under XR Plug-in Management > Android)");

            report.Add(AndroidLoaderSummary());

            bool rendererFeature = AssetDatabase.FindAssets("t:UniversalRendererData")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Any(path => path.IndexOf("Mobile_Renderer", StringComparison.OrdinalIgnoreCase) >= 0);

            report.Add(rendererFeature
                ? "Mobile URP renderer: FOUND (add ARBackgroundRendererFeature to it)"
                : "Mobile URP renderer: not found");

            // ARCore's build processor removes its native .aar files unless the loader is enabled, so a
            // provider that is merely installed but not enabled still produces a build with no AR.
            report.Add(AndroidARCoreEnabled()
                ? "Android ARCore enabled for build: yes"
                : "Android ARCore enabled for build: NO - AR libraries will be stripped from the APK");

            report.Add("AR scene exists: " + (SceneExists() ? "yes" : "no - run GeoGlow/Build AR Scene"));

            // A scene whose camera has no Tracked Pose Driver starts a session but never moves the camera:
            // the phone pose is never written into the transform.
            if (File.Exists(ScenePath))
            {
                string sceneText = File.ReadAllText(ScenePath);
                bool hasPoseDriver = sceneText.IndexOf(TrackedPoseDriverGuid, StringComparison.Ordinal) >= 0;

                report.Add(hasPoseDriver
                    ? "AR camera tracking: Tracked Pose Driver present"
                    : "AR camera tracking: MISSING Tracked Pose Driver - rebuild the scene, the camera will not move");
            }

            report.Add("Android min SDK: " + PlayerSettings.Android.minSdkVersion);

            Debug.Log("GeoGlow AR setup report:\n  " + string.Join("\n  ", report));
        }

        /// <summary>
        /// The XR settings Unity created for the Android build target, or null when XR Management has never
        /// been configured for Android.
        /// </summary>
        private static UnityEngine.XR.Management.XRGeneralSettings AndroidARSettings()
        {
            return UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget
                .XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
        }

        /// <summary>
        /// True when ARCore is assigned to the Android provider list. This is the same condition ARCore's own
        /// build processor uses before copying its native runtime into the APK, so it decides whether the app
        /// can start an AR session at all.
        /// </summary>
        private static bool AndroidARCoreEnabled()
        {
            UnityEngine.XR.Management.XRGeneralSettings android = AndroidARSettings();
            if (android == null || android.Manager == null)
                return false;

            return android.Manager.activeLoaders.Any(loader =>
                loader != null &&
                loader.GetType().Name.IndexOf("ARCore", StringComparison.Ordinal) >= 0);
        }

        /// <summary>
        /// One-line verdict plus every registered Android loader, so a build with no AR provider is obvious
        /// before it ships instead of showing up as a black screen on a phone.
        /// </summary>
        private static string AndroidLoaderSummary()
        {
            UnityEngine.XR.Management.XRGeneralSettings android = AndroidARSettings();
            if (android == null || android.Manager == null)
                return "Android XR providers: MISSING - enable ARCore under XR Plug-in Management > Android";

            string[] names = android.Manager.activeLoaders
                .Where(loader => loader != null)
                .Select(loader => loader.GetType().Name)
                .ToArray();

            if (AndroidARCoreEnabled())
                return "Android XR providers: " + string.Join(", ", names);

            return "Android XR providers: NONE - AR cannot start on device. Enable ARCore under "
                   + "XR Plug-in Management > Android. (registered: "
                   + (names.Length == 0 ? "nothing" : string.Join(", ", names)) + ")";
        }

        private static bool SceneExists()
        {
            return AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null;
        }

        private static void CreateLighting()
        {
            var lightObject = new GameObject("Directional Light");
            lightObject.transform.SetPositionAndRotation(new Vector3(0f, 3f, 0f), Quaternion.Euler(50f, -30f, 0f));
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.shadows = LightShadows.Soft;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
        }

        private static GameObject CreateXrOrigin()
        {
            var origin = new GameObject("XR Origin");
            origin.transform.position = Vector3.zero;

            var cameraOffset = new GameObject("Camera Offset");
            cameraOffset.transform.SetParent(origin.transform, false);
            cameraOffset.transform.localPosition = Vector3.zero;

            var cameraObject = new GameObject("AR Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(cameraOffset.transform, false);

            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 1000f;
            camera.fieldOfView = 60f;

            cameraObject.AddComponent<AudioListener>();

            // Without a Tracked Pose Driver nothing writes the AR device pose into this transform: the
            // session runs, but the camera stays at the origin and never moves with the phone. XROrigin
            // logs a warning rather than failing, so this is easy to ship broken.
            var poseDriver = cameraObject.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            poseDriver.trackingType = UnityEngine.InputSystem.XR.TrackedPoseDriver.TrackingType.RotationAndPosition;
            poseDriver.updateType =
                UnityEngine.InputSystem.XR.TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            poseDriver.ignoreTrackingState = false;
            poseDriver.positionInput = CreatePoseAction("Center Eye Position", "Vector3", "<XRHMD>/centerEyePosition");
            poseDriver.rotationInput = CreatePoseAction("Center Eye Rotation", "Quaternion", "<XRHMD>/centerEyeRotation");
            poseDriver.trackingStateInput = CreatePoseAction("Center Eye Tracking State", "Integer", "<XRHMD>/trackingState");

#if AR_AVAILABLE
            // AR Foundation 6.x replaced ARSessionOrigin with XROrigin (shipped in Unity.XR.CoreUtils).
#if AR_ORIGIN_AVAILABLE
            var xrOrigin = origin.AddComponent<Unity.XR.CoreUtils.XROrigin>();
            xrOrigin.CameraFloorOffsetObject = cameraOffset;
            xrOrigin.Camera = camera;
#else
            origin.AddComponent<ARSessionOrigin>();
#endif

            var session = origin.AddComponent<ARSession>();
            session.requestedTrackingMode = TrackingMode.PositionAndRotation;

            cameraObject.AddComponent<ARCameraManager>();
            cameraObject.AddComponent<ARCameraBackground>();

            var planeManager = origin.AddComponent<ARPlaneManager>();
            planeManager.enabled = false;
            origin.AddComponent<ARAnchorManager>();
            origin.AddComponent<ARRaycastManager>();
#endif

            return origin;
        }

        /// <summary>
        /// Builds an input action that reads one XR HMD control. Defining the actions here instead of shipping
        /// an actions asset keeps the AR scene self-contained and version-independent.
        /// </summary>
        private static UnityEngine.InputSystem.InputActionProperty CreatePoseAction(
            string name, string controlType, string binding)
        {
            // Every argument is named so the call cannot silently bind to the wrong parameter, and the
            // binding goes in through the constructor: AddBinding is an extension method on
            // InputActionSetupExtensions, which this file does not import.
            var action = new UnityEngine.InputSystem.InputAction(
                name: name,
                type: UnityEngine.InputSystem.InputActionType.Value,
                binding: binding,
                expectedControlType: controlType);

            return new UnityEngine.InputSystem.InputActionProperty(action);
        }

        private static void CreateSessionSupport(GameObject xrOrigin, Camera arCamera)
        {
            var systems = new GameObject("[AR Systems]");

            // Geo content is parented to the XR Origin so it lives in AR session space: the camera then moves
            // through it by AR tracking alone and the waypoint keeps its real-world spot.
            var contentRoot = new GameObject("Geo Content");
            contentRoot.transform.SetParent(xrOrigin != null ? xrOrigin.transform : systems.transform, false);
            contentRoot.transform.localPosition = Vector3.zero;
            contentRoot.transform.localRotation = Quaternion.identity;

            var binding = systems.AddComponent<ArWorldBinding>();
            SetPrivateReference(binding, "arCamera", arCamera != null ? arCamera.transform : null);
            SetPrivateReference(binding, "contentRoot", contentRoot.transform);

            systems.AddComponent<ArSessionController>();
            systems.AddComponent<ArPermissionGate>();

            var presenter = systems.AddComponent<ArDestinationPresenter>();
            SetPrivateReference(presenter, "worldBinding", binding);
        }

        private static void CreateHud(GameObject xrOrigin, GameObject arrowPrefab, GameObject waypointPrefab)
        {
            var canvasObject = new GameObject("AR HUD Canvas", typeof(RectTransform));
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObject.AddComponent<GraphicRaycaster>();
            canvasObject.AddComponent<SafeAreaFitter>();

            Camera arCamera = xrOrigin.GetComponentInChildren<Camera>();

            // Camera fallback preview sits at the very back of the canvas. It starts inactive: the session
            // controller switches it on only when AR is unavailable, so the camera has exactly one owner.
            var feedObject = new GameObject("Camera Feed Fallback", typeof(RectTransform), typeof(RawImage));
            feedObject.transform.SetParent(canvasObject.transform, false);
            feedObject.transform.SetAsFirstSibling();
            var feedRect = feedObject.GetComponent<RectTransform>();
            feedRect.anchorMin = Vector2.zero;
            feedRect.anchorMax = Vector2.one;
            feedRect.offsetMin = Vector2.zero;
            feedRect.offsetMax = Vector2.zero;
            var feed = feedObject.AddComponent<CameraFallbackFeed>();
            SetPrivateReference(feed, "targetImage", feedObject.GetComponent<RawImage>());
            feedObject.SetActive(false);

            // The arrow is a 3D object, so it belongs under the AR camera. Anything parented to a
            // ScreenSpaceOverlay canvas is skipped by the renderer entirely.
            var arrowAnchorObject = new GameObject("Arrow Anchor");
            Transform arrowAnchor = arrowAnchorObject.transform;
            if (arCamera != null)
                arrowAnchor.SetParent(arCamera.transform, false);
            else
                arrowAnchor.SetParent(canvasObject.transform, false);

            if (arrowPrefab != null)
            {
                GameObject arrow = (GameObject)PrefabUtility.InstantiatePrefab(arrowPrefab);
                arrow.name = "GPS Arrow";
                arrow.transform.SetParent(arrowAnchor, false);

                // The prefab still carries the pre-AR arrow driver. In the AR scene the presenter owns the
                // arrow, so two scripts would fight over the same transform. Removed by the parent class that
                // the prefab actually resolves to, because GpsDestinationArrow lives in Assembly-CSharp and
                // an assembly definition cannot reference it.
                MonoBehaviour[] behaviours = arrow.GetComponents<MonoBehaviour>();
                for (int i = behaviours.Length - 1; i >= 0; i--)
                {
                    MonoBehaviour behaviour = behaviours[i];
                    if (behaviour != null && behaviour.GetType().Name == "GpsDestinationArrow")
                        UnityEngine.Object.DestroyImmediate(behaviour, true);
                }
            }

            var hud = canvasObject.AddComponent<ArNavigationHud>();
            TMP_Text status = CreateText(canvasObject.transform, "Status Text", new Vector2(0.06f, 0.78f), new Vector2(0.94f, 0.94f), 44f);
            TMP_Text detail = CreateText(canvasObject.transform, "Detail Text", new Vector2(0.06f, 0.72f), new Vector2(0.94f, 0.78f), 30f);
            SetPrivateReference(hud, "statusText", status);
            SetPrivateReference(hud, "detailText", detail);

            // A session that failed with no provider loader is a build-configuration fault, not a device
            // limitation, so say that instead of blaming the phone.
            string unsupportedMessage;
            if (AndroidARCoreEnabled())
            {
                unsupportedMessage = "This device has no ARCore support.\n"
                                     + "Camera preview and compass navigation stay active.";
            }
            else
            {
                // Do not blame the phone for a build that shipped without an AR provider.
                unsupportedMessage = "No AR provider in this build.\n"
                                     + "Enable ARCore under XR Plug-in Management > Android, then rebuild.";
            }

            var unsupported = CreatePanel(canvasObject.transform, "AR Unsupported Panel", unsupportedMessage);

            var controller = FindInScene<ArSessionController>();
            if (controller != null)
            {
                SetPrivateReference(controller, "unsupportedPanel", unsupported);
                SetPrivateReference(controller, "fallbackFeedRoot", feedObject);
                SetPrivateReference(hud, "sessionController", controller);
            }

            // Hook the presenter up to the arrow and the waypoint prefab.
            var presenter = FindInScene<ArDestinationPresenter>();
            if (presenter == null)
            {
                Debug.LogError("GeoGlow AR scene: ArDestinationPresenter was not created before the HUD.");
            }
            else
            {
                SetPrivateReference(presenter, "arrowAnchor", arrowAnchor);
                SetPrivateReference(presenter, "arrowVisual", arrowAnchor.childCount > 0 ? arrowAnchor.GetChild(0) : null);
                SetPrivateReference(presenter, "waypointPrefab", waypointPrefab);
            }

            // Back to menu. Uses the AR assembly's own button so this scene does not depend on the legacy
            // runtime injector, which lives in the default assembly.
            var backButton = CreateButton(canvasObject.transform, "Back To Menu",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(180f, 120f), "Menu");
            var menuButton = canvasObject.AddComponent<ArMenuButton>();
            canvasObject.AddComponent<ArSceneBackHandler>();
            backButton.onClick.AddListener(menuButton.ReturnToMenu);

            if (arCamera == null)
                Debug.LogWarning("GeoGlow AR scene: no AR camera found while wiring the HUD.");
        }

        private static TMP_Text CreateText(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, float size)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);

            var rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var text = textObject.GetComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.raycastTarget = false;
            text.text = name;
            return text;
        }

        private static GameObject CreatePanel(Transform parent, string name, string message)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);

            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.08f, 0.35f);
            rect.anchorMax = new Vector2(0.92f, 0.65f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var image = panel.GetComponent<Image>();
            image.color = new Color(0.02f, 0.06f, 0.09f, 0.88f);

            TMP_Text text = CreateText(panel.transform, "Message", new Vector2(0.06f, 0.2f), new Vector2(0.94f, 0.8f), 38f);
            text.text = message;
            text.alignment = TextAlignmentOptions.Center;

            panel.SetActive(false);
            return panel;
        }

        private static Button CreateButton(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 position, Vector2 size, string label)
        {
            var buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);

            var rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            var image = buttonObject.GetComponent<Image>();
            image.color = new Color(0.118f, 0.294f, 0.388f, 0.9f);

            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;

            TMP_Text text = CreateText(buttonObject.transform, "Label", Vector2.zero, Vector2.one, 34f);
            text.text = label;
            text.alignment = TextAlignmentOptions.Center;
            return button;
        }

        private static void CreateEventSystem()
        {
            var eventSystemObject = new GameObject("EventSystem", typeof(EventSystem));
            eventSystemObject.AddComponent<InputSystemUIInputModule>();
        }

        private static void ConfigureBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            string guid = AssetDatabase.AssetPathToGUID(ScenePath);

            if (string.IsNullOrEmpty(guid))
                return;

            int existing = scenes.FindIndex(entry => entry.path == ScenePath);
            var entry = new EditorBuildSettingsScene(ScenePath, true);
            if (existing >= 0)
                scenes[existing] = entry;
            else
            {
                int homeIndex = scenes.FindIndex(e => e.path.EndsWith("/" + HomeSceneName + ".unity"));
                scenes.Insert(homeIndex >= 0 ? homeIndex + 1 : 0, entry);
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static T FindInScene<T>() where T : Component
        {
            return UnityEngine.Object.FindFirstObjectByType<T>();
        }

        /// <summary>
        /// Assigns a private serialised field by name. Keeps the builder working against fields that are
        /// deliberately not public, without widening the runtime API for the sake of an editor script.
        /// </summary>
        private static void SetPrivateReference(UnityEngine.Object target, string fieldName, UnityEngine.Object value)
        {
            if (target == null)
                return;

            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(fieldName);
            if (property == null)
            {
                Debug.LogWarning("GeoGlow AR scene builder: no field '" + fieldName + "' on " + target.GetType().Name);
                return;
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
