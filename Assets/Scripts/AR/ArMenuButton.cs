using UnityEngine;
using UnityEngine.SceneManagement;

namespace GeoGlow.AR
{
    /// <summary>
    /// Returns from the AR scene to the home screen and asks the menu to reopen the destination sheet.
    ///
    /// The hand-off travels through a PlayerPrefs flag rather than a direct call, because the menu lives in
    /// the default assembly which this assembly cannot reference.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArMenuButton : MonoBehaviour
    {
        [SerializeField] private string homeSceneName = "GeoGlowHome";

        [Tooltip("Reopen the destination list so the user can immediately pick somewhere else.")]
        [SerializeField] private bool reopenDestinations = true;

        public const string ReopenDestinationsKey = "GeoGlow.Menu.OpenDestinationsOnLoad";

        /// <summary>Also wired to the Android back button by <see cref="ArSceneBackHandler"/>.</summary>
        public void ReturnToMenu()
        {
            if (reopenDestinations)
                PlayerPrefs.SetInt(ReopenDestinationsKey, 1);

            PlayerPrefs.Save();

            if (!Application.CanStreamedLevelBeLoaded(homeSceneName))
            {
                Debug.LogError("[GeoGlow] Cannot load scene '" + homeSceneName + "'. Check Build Settings.");
                return;
            }

            SceneManager.LoadScene(homeSceneName);
        }
    }
}
