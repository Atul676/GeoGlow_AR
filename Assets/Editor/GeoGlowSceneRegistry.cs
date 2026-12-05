using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GeoGlow.EditorTools
{
    /// <summary>
    /// Build-settings housekeeping for the AR migration.
    ///
    /// The eleven per-destination scenes (GeoGlowMain, GeoGlowMain 1..10) are now redundant: one GeoGlowAR
    /// scene serves every destination from CampusDestinationCatalog. This menu item keeps the legacy scenes
    /// available as a fallback by default, and can drop them from the build once the AR scene is verified on a
    /// device.
    /// </summary>
    public static class GeoGlowSceneRegistry
    {
        private const string ArScenePath = "Assets/Scenes/GeoGlowAR.unity";
        private const string HomeScenePath = "Assets/Scenes/GeoGlowHome.unity";
        private const string LegacyPrefix = "GeoGlowMain";

        [MenuItem("GeoGlow/Build Scene List/Primary Only (Home + AR)", priority = 40)]
        public static void UsePrimaryScenesOnly()
        {
            ApplyBuildScenes(includeLegacy: false);
        }

        [MenuItem("GeoGlow/Build Scene List/Keep Legacy per-destination scenes", priority = 41)]
        public static void UsePrimaryScenesWithLegacyFallback()
        {
            ApplyBuildScenes(includeLegacy: true);
        }

        private static void ApplyBuildScenes(bool includeLegacy)
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ArScenePath))
            {
                EditorUtility.DisplayDialog(
                    "AR scene missing",
                    "Build " + ArScenePath + " first with GeoGlow/Build AR Scene.",
                    "OK");
                return;
            }

            var paths = AssetDatabase.FindAssets("t:SceneAsset")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => path.StartsWith("Assets/Scenes/", StringComparison.Ordinal))
                .Where(path => !path.EndsWith("SampleScene.unity", StringComparison.Ordinal))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToList();

            var ordered = paths
                .Where(path => path == HomeScenePath || path == ArScenePath)
                .Concat(includeLegacy
                    ? paths.Where(path => path.EndsWith(".unity") && path.Contains(LegacyPrefix) && path != ArScenePath)
                    : Enumerable.Empty<string>())
                .Distinct()
                .ToList();

            EditorBuildSettings.scenes = ordered
                .Select(path => new EditorBuildSettingsScene(path, true))
                .ToArray();

            Debug.Log("GeoGlow build scenes set to:\n  " + string.Join("\n  ", ordered));
        }
    }
}
