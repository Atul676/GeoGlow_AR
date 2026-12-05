using GeoGlow.AR;
using GeoGlow.Navigation;
using UnityEngine;

/// <summary>
/// Legacy "destination reached" reveal from the pre-AR scenes. In the AR scene the waypoint is a real
/// world-space object placed by <see cref="ArDestinationPresenter"/>, so this component now only raises the
/// arrival state; it no longer parks a prefab in front of a screen-space canvas.
///
/// It stays available for the old GeoGlowMain* scenes: when <see cref="worldSpaceWaypoint"/> is false it keeps
/// the previous in-front-of-camera behaviour, but reads arrival from the shared navigation session.
/// </summary>
public sealed class ArrivalReveal : MonoBehaviour
{
    [Header("Legacy behaviour")]
    [Tooltip("Keep the old screen-space prefab reveal. Leave off in AR scenes.")]
    public bool worldSpaceWaypoint;

    public GameObject prefab;
    public Camera viewCamera;
    public Canvas canvas;
    public float targetScale = 1f;
    public Vector2 screenPosition = new Vector2(0.5f, 0.55f);
    public float spinSpeed = 45f;
    public float popInSpeed = 4f;
    public bool showOnlyOnce;

    private GameObject instance;
    private float scaleT;
    private bool shownBefore;

    private void Start()
    {
        if (!worldSpaceWaypoint)
            return;

        if (viewCamera == null) viewCamera = Camera.main;
        if (canvas == null) canvas = FindFirstObjectByType<Canvas>();

        if (prefab != null)
        {
            instance = Instantiate(prefab);
            instance.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (instance != null)
            Destroy(instance);
    }

    private void Update()
    {
        if (!worldSpaceWaypoint || instance == null)
            return;

        NavigationSession session = NavigationSession.Instance;
        bool arrived = session != null && session.HasArrived;

        bool wantShown = arrived && !(showOnlyOnce && shownBefore && scaleT <= 0f);
        scaleT = Mathf.MoveTowards(scaleT, wantShown ? 1f : 0f, popInSpeed * Time.deltaTime);

        if (scaleT <= 0f)
        {
            if (instance.activeSelf) instance.SetActive(false);
            return;
        }

        if (!instance.activeSelf) instance.SetActive(true);
        shownBefore = true;

        // Compass-aware fallback placement: enough for a non-AR device, no canvas probing.
        Transform cameraTransform = viewCamera != null ? viewCamera.transform : null;
        if (cameraTransform == null)
            return;

        float distance = 2.5f;
        instance.transform.position = cameraTransform.position + cameraTransform.forward * distance;
        instance.transform.rotation = Quaternion.Euler(0f, cameraTransform.eulerAngles.y, 0f);
        instance.transform.localScale = Vector3.one * targetScale * Mathf.SmoothStep(0f, 1f, scaleT);

        if (spinSpeed != 0f)
            instance.transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
    }
}
