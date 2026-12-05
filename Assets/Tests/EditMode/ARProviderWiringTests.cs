using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Management;

namespace GeoGlow.Tests
{
    /// <summary>
    /// Guards the XR provider wiring. A build with no loader assigned starts no AR session, so the app
    /// silently degrades to the fallback camera feed and reports "AR doesn't work on this device". The
    /// text assertions here read the committed YAML, so they fail on a clean checkout too.
    /// </summary>
    public sealed class ARProviderWiringTests
    {
        private const string SettingsPath = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
        private const string ARCoreLoaderPath = "Assets/XR/Loaders/ARCoreLoader.asset";

        [Test]
        public void ARCoreLoaderAsset_ExistsOnDisk()
        {
            Assert.IsTrue(File.Exists(ARCoreLoaderPath),
                "ARCoreLoader.asset is missing. XR Plug-in Management must point the Android provider at a real " +
                "loader asset, otherwise ARCore never loads at runtime.");

            Assert.IsTrue(File.Exists(ARCoreLoaderPath + ".meta"),
                "ARCoreLoader.asset.meta is missing, so the loader has no stable GUID to reference.");
        }

        [Test]
        public void ARCoreLoaderAsset_IsTrackedByVersionControl()
        {
            // The defect that shipped: the asset was covered by .gitignore, so the Editor that created it
            // worked and every clean checkout produced a build with no AR provider.
            string ignore = Path.Combine(Directory.GetCurrentDirectory(), ".gitignore");
            if (!File.Exists(ignore))
                Assert.Ignore(".gitignore not found; run this test from the project root.");

            string[] lines = File.ReadAllLines(ignore);
            bool ignored = lines.Any(line =>
            {
                string trimmed = line.Trim();
                return trimmed.Length > 0
                       && !trimmed.StartsWith("#")
                       && trimmed.IndexOf("XR", System.StringComparison.OrdinalIgnoreCase) >= 0
                       && trimmed.IndexOf("Loader", System.StringComparison.OrdinalIgnoreCase) >= 0
                       && (trimmed.EndsWith("*.asset") || trimmed.EndsWith("Loaders/") || trimmed.EndsWith("Loaders"));
            });

            Assert.IsFalse(ignored,
                ".gitignore must not ignore XR loader assets: the ARCore loader is build configuration, " +
                "not a machine-local cache.");
        }

        [Test]
        public void AndroidProviders_IncludeARCoreLoader()
        {
            XRGeneralSettings android = UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget
                .XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);

            Assert.IsNotNull(android, "No XR settings exist for Android, so no provider can ever load.");
            Assert.IsNotNull(android.Manager, "The Android XR settings have no loader manager assigned.");

            string[] names = android.Manager.activeLoaders
                .Where(loader => loader != null)
                .Select(loader => loader.GetType().Name)
                .ToArray();

            CollectionAssert.IsNotEmpty(names,
                "The Android provider list is empty. Enable ARCore under Project Settings > " +
                "XR Plug-in Management > Android; without it ARSession.state stays Unsupported.");

            Assert.IsTrue(names.Any(name => name.IndexOf("ARCore", System.StringComparison.Ordinal) >= 0),
                "ARCore is not in the Android provider list (found: " + string.Join(", ", names) + "). " +
                "The build will start no AR session and fall back to the webcam preview.");
        }

        [Test]
        public void SettingsAsset_ReferencesTheARCoreLoaderGUID()
        {
            string meta = File.ReadAllText(ARCoreLoaderPath + ".meta");
            string guidLine = meta.Split('\n')
                .Select(line => line.Trim())
                .FirstOrDefault(line => line.StartsWith("guid:"));

            Assert.IsNotNull(guidLine, "ARCoreLoader.asset.meta has no guid line.");
            string guid = guidLine.Substring("guid:".Length).Trim();
            Assert.IsNotEmpty(guid);

            string settings = File.ReadAllText(SettingsPath);
            StringAssert.Contains(guid, settings,
                "XRGeneralSettingsPerBuildTarget.asset does not reference the ARCore loader (" + guid + "). " +
                "The loader asset can exist and still be unassigned, which produces the same dead build.");
        }

        [Test]
        public void ARCamera_IsDrivenByATrackedPoseDriver()
        {
            // Without a Tracked Pose Driver the AR session starts but nothing writes the device pose into
            // the camera transform, so the view stays frozen at the origin. XROrigin only warns.
            const string scenePath = "Assets/Scenes/GeoGlowAR.unity";
            if (!File.Exists(scenePath))
                Assert.Ignore("AR scene not generated yet - run GeoGlow > Build AR Scene.");

            // Script GUID of Tracked Pose Driver (Input System).
            const string trackedPoseDriverGuid = "c2fadf230d1919748a9aa21d40f74619";
            string scene = File.ReadAllText(scenePath);

            StringAssert.Contains(trackedPoseDriverGuid, scene,
                "The AR scene has no Tracked Pose Driver. The camera will never move with the device: " +
                "rebuild the scene with GeoGlow > Build AR Scene.");
        }

        [Test]
        public void ARCoreRequirement_DoesNotExcludeDevices()
        {
            // Requirement.Required adds uses-feature required=true, which hides the app from the Play Store
            // on any phone without ARCore. Optional still advertises ARCore to the device and only warns.
            var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/XR/Settings/ARCoreSettings.asset");
            Assert.IsNotNull(settings, "ARCoreSettings.asset is missing.");

            var serialized = new SerializedObject(settings);
            SerializedProperty requirement = serialized.FindProperty("m_Requirement");
            Assert.IsNotNull(requirement, "ARCoreSettings.asset has no m_Requirement field.");

            Assert.AreNotEqual(0, requirement.intValue,
                "ARCore is set to Required, which makes the app undownloadable on devices without ARCore. " +
                "Use Optional so the fallback path can still help those users.");
        }
    }
}
