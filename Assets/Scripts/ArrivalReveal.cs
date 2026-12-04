using UnityEngine;

/// <summary>
/// Shows a 3D prefab on screen when GpsDestinationArrow reports the destination as reached,
/// and hides it again if the user walks away (uses the arrow's own arrival hysteresis).
/// Attach to any GameObject in the GeoGlowMain scenes.
/// </summary>
public class ArrivalReveal : MonoBehaviour
{
    [Header("References")]
    public GpsDestinationArrow gpsArrow;      // drag the GPS_Arrow object here (auto-found if empty)
    public Camera viewCamera;                 // the camera that renders the Canvas (Main Camera)
    public Canvas canvas;                     // your Screen Space - Camera canvas (auto-found if empty)

    [Header("Prefab")]
    public GameObject prefab;
    [Tooltip("Scale of the prefab when fully shown")]
    public float targetScale = 1f;
    [Tooltip("Position on screen: 0,0 = bottom-left, 1,1 = top-right")]
    public Vector2 screenPosition = new Vector2(0.5f, 0.55f);
    [Tooltip("Spin speed in degrees per second (0 = no spin)")]
    public float spinSpeed = 45f;
    public float popInSpeed = 4f;
    [Tooltip("Only show once per visit instead of every time you re-enter the radius")]
    public bool showOnlyOnce = false;

    GameObject instance;
    float scaleT;            // 0..1
    bool shownBefore;

    void Start()
    {
        if (gpsArrow == null) gpsArrow = FindFirstObjectByType<GpsDestinationArrow>();
        if (viewCamera == null) viewCamera = Camera.main;
        if (canvas == null) canvas = FindFirstObjectByType<Canvas>();

        if (prefab != null)
        {
            instance = Instantiate(prefab);
            instance.SetActive(false);
        }
    }

    void Update()
    {
        if (instance == null || gpsArrow == null || viewCamera == null) return;

        bool wantShown = gpsArrow.HasArrived && !(showOnlyOnce && shownBefore && scaleT <= 0f);
        scaleT = Mathf.MoveTowards(scaleT, wantShown ? 1f : 0f, popInSpeed * Time.deltaTime);

        if (scaleT <= 0f) { instance.SetActive(false); return; }
        if (!instance.activeSelf) instance.SetActive(true);
        shownBefore = true;

        // Keep it in front of the camera and IN FRONT of the canvas plane
        float dist = 5f;
        if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceCamera)
            dist = Mathf.Max(0.5f, canvas.planeDistance * 0.8f);

        Vector3 p = viewCamera.ViewportToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, dist));
        instance.transform.position = p;
        instance.transform.localScale = Vector3.one * targetScale * Mathf.SmoothStep(0f, 1f, scaleT);
        if (spinSpeed != 0f) instance.transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
    }
}