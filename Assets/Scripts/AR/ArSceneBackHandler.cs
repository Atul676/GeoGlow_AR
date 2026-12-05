using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GeoGlow.AR
{
    /// <summary>
    /// Handles the Android back / Escape key inside the AR scene. Previously this lived in the menu's runtime
    /// injector, which also meant two scripts could compete for the same key.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArSceneBackHandler : MonoBehaviour
    {
        [SerializeField] private ArMenuButton menuButton;

        [Tooltip("When off, back is ignored (useful while a permission or install prompt is up).")]
        [SerializeField] private bool enabledBackNavigation = true;

        private void Awake()
        {
            if (menuButton == null)
                menuButton = GetComponent<ArMenuButton>();

            if (menuButton == null)
                menuButton = FindFirstObjectByType<ArMenuButton>();
        }

        private void Update()
        {
            if (!enabledBackNavigation || menuButton == null)
                return;

            if (!BackPressedThisFrame())
                return;

            menuButton.ReturnToMenu();
        }

        private static bool BackPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape))
                return true;
#endif
            return false;
        }
    }
}
