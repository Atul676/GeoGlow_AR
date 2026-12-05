using System.Collections.Generic;
using GeoGlow.Navigation;
using UnityEngine;

namespace GeoGlow.AR
{
    /// <summary>
    /// Presents navigation guidance in the AR world: the arrow that points at the destination and the
    /// waypoint that marks it.
    ///
    /// The arrow yaw is expressed relative to the camera but derived from <see cref="ArWorldBinding"/>, so it
    /// corrects for compass drift and keeps pointing at the real building as the user turns.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    public sealed class ArDestinationPresenter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ArWorldBinding worldBinding;

        [Tooltip("Camera the arrow is parented to. Defaults to the binding's AR camera.")]
        [SerializeField] private Transform arrowAnchor;

        [Tooltip("The GPS arrow visual (GPS_Arrow_ProBuilder prefab).")]
        [SerializeField] private Transform arrowVisual;

        [Tooltip("Instantiated at the destination position (Destination_WayPoint prefab).")]
        [SerializeField] private GameObject waypointPrefab;

        [Header("Arrow")]
        [Tooltip("Distance in front of the camera the arrow floats, in metres.")]
        [SerializeField] private float arrowDistanceMeters = 0.75f;

        [Tooltip("Vertical offset of the arrow below the camera's eye line, in metres.")]
        [SerializeField] private float arrowDropMeters = -0.22f;

        [Tooltip("Arrow scale relative to the default prefab scale.")]
        [SerializeField] private float arrowScale = 0.55f;

        [Tooltip("Degrees per second the arrow turns toward its target.")]
        [SerializeField] private float arrowTurnSpeed = 360f;

        [Tooltip("Hide the arrow once the destination has been reached.")]
        [SerializeField] private bool hideArrowWhenArrived = true;

        [Header("Waypoint")]
        [Tooltip("Only show the waypoint within this distance, so distant content does not clutter the view.")]
        [SerializeField] private float waypointNearDistanceMeters = 120f;

        [SerializeField] private float waypointMinScale = 0.35f;
        [SerializeField] private float waypointMaxScale = 1.6f;

        [Tooltip("Lift the waypoint off the floor, in metres.")]
        [SerializeField] private float waypointHeightMeters = 0.05f;

        private readonly List<Renderer> arrowRenderers = new List<Renderer>();
        private GameObject waypointInstance;
        private Transform waypointTransform;
        private float currentArrowYaw;

        private void Awake()
        {
            if (worldBinding == null)
                worldBinding = FindFirstObjectByType<ArWorldBinding>();

            ConfigureArrow();
        }

        private void Start()
        {
            ConfigureWaypoint();
        }

        private void OnDestroy()
        {
            if (waypointInstance != null)
                Destroy(waypointInstance);
        }

        private void ConfigureArrow()
        {
            if (arrowVisual == null)
                return;

            if (arrowAnchor != null)
                arrowVisual.SetParent(arrowAnchor, false);

            // +Z is forward in Unity, so the arrow must keep its default orientation and only rotate in yaw.
            arrowVisual.localPosition = new Vector3(0f, arrowDropMeters, arrowDistanceMeters);
            arrowVisual.localRotation = Quaternion.identity;
            arrowVisual.localScale = Vector3.one * arrowScale;
            currentArrowYaw = 0f;

            arrowRenderers.Clear();
            arrowVisual.GetComponentsInChildren(true, arrowRenderers);
        }

        private void ConfigureWaypoint()
        {
            if (waypointPrefab == null)
                return;

            Transform parent = worldBinding != null && worldBinding.ContentRoot != null
                ? worldBinding.ContentRoot
                : transform;

            waypointInstance = Instantiate(waypointPrefab, parent, false);
            waypointInstance.name = "AR Waypoint";
            waypointTransform = waypointInstance.transform;
            waypointTransform.localPosition = new Vector3(0f, waypointHeightMeters, 0f);
            waypointTransform.localRotation = Quaternion.identity;

            if (waypointInstance.GetComponent<WaypointPulse>() == null)
                waypointInstance.AddComponent<WaypointPulse>();
        }

        private void LateUpdate()
        {
            NavigationSession session = NavigationSession.Instance;
            if (session == null)
                return;

            UpdateArrow(session);
            UpdateWaypoint(session);
        }

        private void UpdateArrow(NavigationSession session)
        {
            if (arrowVisual == null)
                return;

            bool show = session.Target != null && !(hideArrowWhenArrived && session.HasArrived);
            SetArrowVisible(show);
            if (!show)
                return;

            // The arrow is a child of the camera, so it needs a camera-relative yaw. The binding derives that
            // from the content's actual world position, which keeps the arrow and the waypoint consistent and
            // needs no compass value here.
            float desiredYaw;
            if (worldBinding != null && worldBinding.HasPlacement)
                desiredYaw = worldBinding.ArrowYawRelativeToCamera;
            else if (session.HasCompass)
                desiredYaw = 0f; // No anchor yet: straight ahead beats confidently pointing the wrong way.
            else
                desiredYaw = 0f;

            currentArrowYaw = Mathf.MoveTowardsAngle(currentArrowYaw, desiredYaw, arrowTurnSpeed * Time.deltaTime);
            arrowVisual.localRotation = Quaternion.Euler(0f, currentArrowYaw, 0f);
        }

        private void UpdateWaypoint(NavigationSession session)
        {
            if (waypointTransform == null)
                return;

            bool show = session.Target != null && (session.HasLocationFix || session.HasCompass);
            if (show && !session.HasArrived && session.DistanceMeters > waypointNearDistanceMeters)
                show = false;

            if (waypointTransform.gameObject.activeSelf != show)
                waypointTransform.gameObject.SetActive(show);

            if (!show)
                return;

            float t = Mathf.InverseLerp(waypointNearDistanceMeters, 10f, session.DistanceMeters);
            float scale = session.HasArrived
                ? waypointMaxScale
                : Mathf.Lerp(waypointMinScale, waypointMaxScale, Mathf.Clamp01(t));

            waypointTransform.localScale = Vector3.one * scale;
        }

        private void SetArrowVisible(bool visible)
        {
            for (int i = 0; i < arrowRenderers.Count; i++)
            {
                Renderer renderer = arrowRenderers[i];
                if (renderer != null)
                    renderer.enabled = visible;
            }
        }
    }
}
