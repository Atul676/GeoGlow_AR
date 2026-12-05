using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace GeoGlow.Tests
{
    /// <summary>
    /// Guards the data the whole app depends on: the destination catalogue and the scene list. These are the
    /// failures that used to only show up as a black screen on a device.
    /// </summary>
    public sealed class CatalogSceneTests
    {
        private const string ArScenePath = "Assets/Scenes/GeoGlowAR.unity";

        [Test]
        public void Catalog_IsNotEmpty()
        {
            Assert.Greater(CampusDestinationCatalog.All.Length, 0);
        }

        [Test]
        public void Catalog_NamesAreUnique()
        {
            var duplicates = CampusDestinationCatalog.All
                .GroupBy(d => d.name)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToArray();

            CollectionAssert.IsEmpty(duplicates, "Duplicate destination names break favourites, recents and selection.");
        }

        [Test]
        public void Catalog_CoordinatesAreInsideAChennaiEnvelope()
        {
            foreach (CampusDestination destination in CampusDestinationCatalog.All)
            {
                Assert.That(destination.latitude, Is.InRange(12.6d, 13.3d), destination.name + " latitude");
                Assert.That(destination.longitude, Is.InRange(79.9d, 80.5d), destination.name + " longitude");
            }
        }

        [Test]
        public void Catalog_HasUsableMetadata()
        {
            foreach (CampusDestination destination in CampusDestinationCatalog.All)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(destination.name), "name");
                Assert.IsFalse(string.IsNullOrWhiteSpace(destination.category), destination.name + " category");
                Assert.IsFalse(string.IsNullOrWhiteSpace(destination.areaLabel), destination.name + " area label");
            }
        }

        [Test]
        public void BuildSettings_StartsWithHomeScene()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            Assert.Greater(scenes.Length, 0, "Build settings has no scenes at all.");
            Assert.IsTrue(scenes[0].enabled, "The first scene must be enabled or the app boots to a black screen.");
            StringAssert.EndsWith("GeoGlowHome.unity", scenes[0].path);
        }

        [Test]
        public void ARScene_IsRegisteredInBuildSettings()
        {
            // Only meaningful once the scene has been generated; asserting on a registration without an
            // asset is exactly how the placeholder entry slipped through before.
            if (!File.Exists(ArScenePath))
                Assert.Ignore("GeoGlowAR.unity has not been generated yet. Run GeoGlow/Build AR Scene to create it.");

            bool present = EditorBuildSettings.scenes.Any(scene => scene.path == ArScenePath && scene.enabled);
            Assert.IsTrue(present,
                "GeoGlowAR.unity exists but is missing from Build Settings. Run GeoGlow/Build AR Scene, " +
                "which registers it automatically, or GeoGlow/Build Scene List.");
        }

        [Test]
        public void EveryBuildScene_ExistsOnDisk()
        {
            var missing = EditorBuildSettings.scenes
                .Where(scene => !File.Exists(scene.path))
                .Select(scene => scene.path)
                .ToArray();

            CollectionAssert.IsEmpty(missing,
                "Build settings reference scenes that do not exist. A player built from this configuration " +
                "would fail to start. Run GeoGlow/Build AR Scene to generate missing scenes.");
        }

        [Test]
        public void EveryBuildScene_HasAResolvableGuid()
        {
            // A scene entry written by hand can carry an all-zero placeholder GUID. The build silently keeps
            // the stale entry, so fail loudly here instead.
            var unresolvable = EditorBuildSettings.scenes
                .Where(scene => string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(scene.path)))
                .Select(scene => scene.path)
                .ToArray();

            CollectionAssert.IsEmpty(unresolvable,
                "These build scenes have no importable asset GUID, so they are not really registered " +
                "(likely hand-edited or not yet generated).");
        }

        [Test]
        public void NoDuplicateScenesInBuildSettings()
        {
            var duplicates = EditorBuildSettings.scenes
                .GroupBy(scene => scene.path)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToArray();

            CollectionAssert.IsEmpty(duplicates);
        }
    }
}
