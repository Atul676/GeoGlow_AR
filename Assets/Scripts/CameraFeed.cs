using GeoGlow.AR;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Legacy camera preview element from the pre-AR scenes. It now delegates to <see cref="CameraFallbackFeed"/>
/// so there is exactly one camera owner and exactly one place that releases the device camera.
///
/// Kept as a shim so the existing GeoGlowMain* scenes lose their component reference instead of failing to
/// load. New scenes use the AR camera; this only runs when AR is not available.
/// </summary>
[RequireComponent(typeof(RawImage))]
public sealed class CameraFeed : MonoBehaviour
{
    private CameraFallbackFeed feed;

    private void Awake()
    {
        feed = GetComponent<CameraFallbackFeed>();
        if (feed == null)
            feed = gameObject.AddComponent<CameraFallbackFeed>();

        feed.enabled = !ArAvailability.IsRunning();
    }

    private void OnEnable()
    {
        if (feed != null)
            feed.enabled = !ArAvailability.IsRunning();
    }
}
