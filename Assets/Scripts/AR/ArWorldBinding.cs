using GeoGlow.Navigation;
using UnityEngine;

namespace GeoGlow.AR
{
    /// <summary>
    /// Anchors latitude/longitude navigation content into the AR world.
    ///
    /// Horizon-based georeferencing: the device's GPS position at the moment the first fix arrives becomes the
    /// origin of the AR session, and the compass decides which way the world's north is. AR tracking supplies
    /// the metric motion, so content stays on the same real-world spot while the user walks and turns instead
    /// of sliding along with the camera.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class ArWorldBinding : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The scene camera, normally the AR camera under Camera Offset.")]
        [SerializeField] private Transform arCamera;

        [Tooltip("Optional parent that holds every geo-anchored object. Defaults to this transform.")]
        [SerializeField] private Transform contentRoot;

        [Tooltip("Used when the compass is unusable, so people outside a building still see a sane direction.")]
        [SerializeField] private bool fallBackToCameraForward = true;

        [Header("Tuning")]
        [Tooltip("Distance in metres at which a real-world GPS offset stops being applied. Beyond this only the bearing is used.")]
        [SerializeField] private float maxGeoOffsetMeters = 250f;

        [Tooltip("Keep content at least this far away so it never clips the AR camera's near plane.")]
        [SerializeField] private float nearPlanePadding = 0.75f;

        [Tooltip("Distance in front of the user for the compass fallback when no GPS fix exists.")]
        [SerializeField] private float fallbackForwardDistance = 2.5f;

        [Tooltip("Placement height above the AR origin floor, in metres.")]
        [SerializeField] private float contentHeightMeters = 1.4f;

        [Header("Smoothing")]
        [Tooltip("Seconds of smoothing applied to the bearing.")]
        [SerializeField] private float bearingSmoothingSeconds = 0.35f;

        [Tooltip("Seconds of smoothing applied to the geo offset.")]
        [SerializeField] private float positionSmoothingSeconds = 0.6f;

        private bool originSet;
        private bool compassOriginSet;
        private bool hasPlacement;
        private bool snapNextFrame;
        private float compassOriginYaw;
        private double originLatitude;
        private double originLongitude;

        private Vector3 targetLocalPosition;
        private float targetLocalYaw;
        private Vector3 smoothLocalPosition;
        private float smoothLocalYaw;

        /// <summary>Distance from the user to the destination, in metres.</summary>
        public float DistanceMeters { get; private set; }

        /// <summary>True when the placement came from a real GPS fix rather than the compass fallback.</summary>
        public bool HasGeoOrigin => originSet;

        /// <summary>True when the compass supplied the world's north.</summary>
        public bool HasCompassOrigin => compassOriginSet;

        /// <summary>True when the destination has a usable place in the AR world this frame.</summary>
        public bool HasPlacement => hasPlacement;

        public Transform ContentRoot => contentRoot;
        public Transform ArCamera => arCamera;

        /// <summary>World-space position the destination content should occupy right now.</summary>
        public Vector3 ContentWorldPosition =>
            contentRoot != null ? contentRoot.TransformPoint(smoothLocalPosition) : smoothLocalPosition;

        /// <summary>Yaw, in Unity degrees, the destination content should face.</summary>
        public float ContentYaw => smoothLocalYaw;

        private void Awake()
        {
            if (contentRoot == null)
                contentRoot = transform;

            if (arCamera == null && Camera.main != null)
                arCamera = Camera.main.transform;

            contentRoot.localPosition = new Vector3(0f, contentHeightMeters, 0f);
            smoothLocalPosition = contentRoot.localPosition;
            snapNextFrame = true;
        }

        private void LateUpdate()
        {
            NavigationSession session = NavigationSession.Instance;
            if (session == null || arCamera == null)
                return;

            UpdateOrigin(session);
            UpdatePlacement(session);

            if (!hasPlacement)
                return;

            float deltaTime = Time.deltaTime < 0f ? 0f : Time.deltaTime;
            if (snapNextFrame || deltaTime <= 0f)
            {
                smoothLocalPosition = targetLocalPosition;
                smoothLocalYaw = targetLocalYaw;
                snapNextFrame = false;
            }
            else
            {
                smoothLocalPosition = Vector3.Lerp(
                    smoothLocalPosition, targetLocalPosition, Smoothing(positionSmoothingSeconds, deltaTime));
                smoothLocalYaw = Mathf.LerpAngle(
                    smoothLocalYaw, targetLocalYaw, Smoothing(bearingSmoothingSeconds, deltaTime));
            }

            contentRoot.localPosition = smoothLocalPosition;
            contentRoot.localRotation = Quaternion.Euler(0f, smoothLocalYaw, 0f);
        }

        /// <summary>Re-anchors the world to the current reading. Call when the user has walked far from the origin.</summary>
        public void RebaseOrigin()
        {
            originSet = false;
            compassOriginSet = false;
            snapNextFrame = true;
        }

        private void UpdateOrigin(NavigationSession session)
        {
            if (!originSet && session.HasLocationFix)
            {
                originLatitude = session.Fix.Latitude;
                originLongitude = session.Fix.Longitude;
                originSet = true;
                snapNextFrame = true;
            }

            if (!compassOriginSet && session.HasCompass)
            {
                // Bias so that the camera faces north when local yaw reads zero.
                compassOriginYaw = session.CompassYaw - arCamera.eulerAngles.y;
                compassOriginSet = true;
                snapNextFrame = true;
            }
        }

        private void UpdatePlacement(NavigationSession session)
        {
            hasPlacement = false;

            if (session.Target == null)
                return;

            DistanceMeters = session.DistanceMeters;

            if (originSet && session.HasLocationFix)
            {
                // Shift the destination by the distance walked since the origin, so content stays on the same
                // spot in the real world instead of orbiting the camera.
                NavigationMath.LatLonToLocalMeters(
                    originLatitude, originLongitude,
                    session.Target.Latitude, session.Target.Longitude,
                    out float targetEast, out float targetNorth);

                NavigationMath.LatLonToLocalMeters(
                    originLatitude, originLongitude,
                    session.Fix.Latitude, session.Fix.Longitude,
                    out float walkerEast, out float walkerNorth);

                float east = targetEast - walkerEast;
                float north = targetNorth - walkerNorth;
                float magnitude = Mathf.Sqrt(east * east + north * north);

                if (magnitude > maxGeoOffsetMeters)
                {
                    // Too far to represent metrically; keep the true compass bearing at a clamped distance.
                    float bearingRadians = (compassOriginSet
                        ? session.CompassYaw - compassOriginYaw
                        : session.BearingDegrees) * Mathf.Deg2Rad;
                    east = Mathf.Sin(bearingRadians) * maxGeoOffsetMeters;
                    north = Mathf.Cos(bearingRadians) * maxGeoOffsetMeters;
                    magnitude = maxGeoOffsetMeters;
                }

                float floor = Mathf.Max(nearPlanePadding, 0.5f);
                if (magnitude < floor)
                {
                    if (magnitude < 0.0001f)
                    {
                        // Standing exactly on the target: put it where the user is looking.
                        float forwardRadians = arCamera.eulerAngles.y * Mathf.Deg2Rad;
                        east = Mathf.Sin(forwardRadians) * floor;
                        north = Mathf.Cos(forwardRadians) * floor;
                    }
                    else
                    {
                        east *= floor / magnitude;
                        north *= floor / magnitude;
                    }
                }

                targetLocalPosition = new Vector3(east, contentHeightMeters, north);
                targetLocalYaw = Mathf.Atan2(east, north) * Mathf.Rad2Deg;
                hasPlacement = true;
                return;
            }

            // No GPS origin yet: still useful. Point the content along the compass bearing relative to the
            // camera, or straight ahead when even the compass is unavailable.
            float yaw;
            if (compassOriginSet && session.HasCompass)
            {
                yaw = session.BearingDegrees - compassOriginYaw;
            }
            else if (fallBackToCameraForward)
            {
                yaw = arCamera.eulerAngles.y;
            }
            else
            {
                return;
            }

            float radians = yaw * Mathf.Deg2Rad;
            targetLocalPosition = new Vector3(
                Mathf.Sin(radians) * fallbackForwardDistance,
                contentHeightMeters,
                Mathf.Cos(radians) * fallbackForwardDistance);
            targetLocalYaw = yaw;
            hasPlacement = true;
        }

        private static float Smoothing(float seconds, float deltaTime)
        {
            if (seconds <= 0f)
                return 1f;

            return 1f - Mathf.Exp(-deltaTime / seconds);
        }
    }
}
