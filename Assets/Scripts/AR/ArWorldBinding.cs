using GeoGlow.Navigation;
using UnityEngine;

namespace GeoGlow.AR
{
    /// <summary>
    /// Anchors latitude/longitude navigation content into the AR world.
    ///
    /// The content is placed <b>once</b>, in AR session space, and then left alone: the AR camera moves through
    /// the scene as the user walks, so the waypoint stays on the same real-world spot. GPS supplies the initial
    /// offset and the distance readout, and the compass supplies the true-north rotation.
    ///
    /// Two things this deliberately does not do, because both were visible bugs on device:
    ///
    /// 1. It never treats compass-frame east/north as session x/z. ARCore and ARKit choose an arbitrary
    ///    session frame at launch, so a raw bearing has to be rotated by the launch facing. See
    ///    <see cref="worldNorthYaw"/>.
    /// 2. It never nudges content to satisfy the camera near plane. Moving the anchor to make it visible would
    ///    break the only promise AR makes - that the object is where it is. The arrow (camera-parented) handles
    ///    near-field legibility instead.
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

        [Header("Tuning")]
        [Tooltip("Distance in metres at which a real-world GPS offset stops being applied. Beyond this only the bearing is used.")]
        [SerializeField] private float maxGeoOffsetMeters = 250f;

        [Tooltip("Re-anchor once the GPS-implied position disagrees with the current anchor by this many metres, which absorbs AR drift.")]
        [SerializeField] private float reanchorDistanceMeters = 30f;

        [Tooltip("Distance in front of the user for the compass fallback when no GPS fix exists.")]
        [SerializeField] private float fallbackForwardDistance = 2.5f;

        [Tooltip("Placement height above the AR origin floor, in metres.")]
        [SerializeField] private float contentHeightMeters = 1.4f;

        [Header("Smoothing")]
        [Tooltip("Seconds of smoothing applied while the anchor settles. Zero snaps immediately.")]
        [SerializeField] private float anchorSmoothingSeconds = 0.25f;

        private bool anchored;
        private bool worldNorthKnown;
        private bool hasPlacement;
        private float worldNorthYaw;
        private Vector3 anchorSessionPosition;
        private Vector3 smoothSessionPosition;
        private float snapBlend;

        /// <summary>Distance from the AR camera to the anchored content, in metres.</summary>
        public float DistanceMeters { get; private set; }

        /// <summary>True when the anchor came from a real GPS fix rather than the compass fallback.</summary>
        public bool HasGeoAnchor => anchored;

        /// <summary>True when the compass supplied the world's north.</summary>
        public bool HasCompassOrigin => worldNorthKnown;

        /// <summary>True when the destination has a usable place in the AR world this frame.</summary>
        public bool HasPlacement => hasPlacement;

        public Transform ContentRoot => contentRoot;
        public Transform ArCamera => arCamera;

        /// <summary>World-space position the destination content occupies.</summary>
        public Vector3 ContentWorldPosition =>
            contentRoot != null ? contentRoot.TransformPoint(smoothSessionPosition) : smoothSessionPosition;

        /// <summary>Yaw, in Unity degrees, that the destination content should face.</summary>
        public float ContentYaw { get; private set; }

        /// <summary>
        /// Yaw the arrow needs, relative to the camera. Because the arrow is parented to the camera this is a
        /// plain difference between the direction to the content and the camera's own facing.
        /// </summary>
        public float ArrowYawRelativeToCamera
        {
            get
            {
                if (!hasPlacement || arCamera == null)
                    return 0f;

                Vector3 toContent = ContentWorldPosition - arCamera.position;
                toContent.y = 0f;
                if (toContent.sqrMagnitude < 0.0001f)
                    return 0f;

                float worldYaw = Mathf.Atan2(toContent.x, toContent.z) * Mathf.Rad2Deg;
                return Mathf.DeltaAngle(arCamera.eulerAngles.y, worldYaw);
            }
        }

        private void Awake()
        {
            if (contentRoot == null)
                contentRoot = transform;

            if (arCamera == null && Camera.main != null)
                arCamera = Camera.main.transform;

            contentRoot.localPosition = Vector3.zero;
            contentRoot.localRotation = Quaternion.identity;
            snapBlend = 1f;
        }

        private void LateUpdate()
        {
            NavigationSession session = NavigationSession.Instance;
            if (session == null || arCamera == null)
                return;

            if (!worldNorthKnown && session.HasCompass)
            {
                // Session yaw of geographic north.
                //
                // At this instant the camera faces compass yaw C and session yaw S, so any compass bearing b
                // maps to session yaw (b + S - C). North is b = 0, therefore the session yaw of north is
                // S - C. Getting this sign backwards rotates every placement by the launch facing, which is
                // invisible if the user happened to open the app facing north.
                worldNorthYaw = NavigationMath.WorldNorthToSessionYaw(
                    arCamera.eulerAngles.y, session.CompassYaw);
                worldNorthKnown = true;
                anchored = false;
            }

            if (session.Target == null)
            {
                hasPlacement = false;
                return;
            }

            UpdateAnchor(session);
            ApplyAnchor(session);
        }

        /// <summary>Forces a fresh anchor from the current GPS fix and camera pose.</summary>
        public void RebaseOrigin()
        {
            anchored = false;
            snapBlend = 1f;
        }

        private void UpdateAnchor(NavigationSession session)
        {
            if (!anchored && session.HasLocationFix && worldNorthKnown)
            {
                anchorSessionPosition = ComputeSessionPosition(session, session.Fix.Latitude, session.Fix.Longitude);
                anchored = true;
                smoothSessionPosition = anchorSessionPosition;
                snapBlend = 0f;
                return;
            }

            if (!anchored)
                return;

            // Absorb AR drift: if the GPS-implied spot has wandered well away from the anchor, re-anchor once.
            if (session.HasLocationFix && reanchorDistanceMeters > 0f)
            {
                Vector3 geo = ComputeSessionPosition(session, session.Fix.Latitude, session.Fix.Longitude);
                if ((geo - anchorSessionPosition).sqrMagnitude >
                    reanchorDistanceMeters * reanchorDistanceMeters)
                {
                    anchorSessionPosition = geo;
                    snapBlend = 0f;
                }
            }
        }

        /// <summary>
        /// Places the content relative to the camera pose captured at anchor time. The camera then moves through
        /// session space by itself, so the content keeps its real-world spot without any per-frame correction.
        /// </summary>
        private Vector3 ComputeSessionPosition(NavigationSession session, double fixLatitude, double fixLongitude)
        {
            NavigationMath.LatLonToLocalMeters(
                fixLatitude, fixLongitude,
                session.Target.Latitude, session.Target.Longitude,
                out float targetEast, out float targetNorth);

            float magnitude = Mathf.Sqrt(targetEast * targetEast + targetNorth * targetNorth);
            if (magnitude > maxGeoOffsetMeters)
            {
                float scale = maxGeoOffsetMeters / magnitude;
                targetEast *= scale;
                targetNorth *= scale;
            }

            // Rotate the compass-frame offset into session space. The math lives in NavigationMath so the
            // sign conventions are covered by tests rather than trusted.
            NavigationMath.CompassOffsetToSession(targetEast, targetNorth, worldNorthYaw,
                out float sessionX, out float sessionZ);

            Vector3 camPosition = arCamera.position;
            return new Vector3(camPosition.x + sessionX, contentHeightMeters, camPosition.z + sessionZ);
        }

        private void ApplyAnchor(NavigationSession session)
        {
            hasPlacement = false;

            if (anchored)
            {
                DistanceMeters = Vector3.Distance(arCamera.position, anchorSessionPosition);

                float deltaTime = Time.deltaTime < 0f ? 0f : Time.deltaTime;
                if (anchorSmoothingSeconds <= 0f || snapBlend >= 1f)
                {
                    smoothSessionPosition = anchorSessionPosition;
                    snapBlend = 1f;
                }
                else
                {
                    smoothSessionPosition = Vector3.Lerp(
                        smoothSessionPosition, anchorSessionPosition, snapBlend);
                    snapBlend = Mathf.Min(1f, snapBlend + deltaTime / anchorSmoothingSeconds);
                }

                contentRoot.position = smoothSessionPosition;
                ContentYaw = Mathf.Atan2(
                    anchorSessionPosition.x - arCamera.position.x,
                    anchorSessionPosition.z - arCamera.position.z) * Mathf.Rad2Deg;
                contentRoot.rotation = Quaternion.Euler(0f, ContentYaw, 0f);
                hasPlacement = true;
                return;
            }

            // No anchor yet: park the content in front of the user along the compass bearing, or dead ahead.
            if (session.Target == null)
                return;

            float yaw;
            if (worldNorthKnown)
                yaw = worldNorthYaw + session.BearingDegrees;
            else
                yaw = arCamera.eulerAngles.y;

            float forwardRadians = yaw * Mathf.Deg2Rad;
            Vector3 nearby = arCamera.position + new Vector3(
                Mathf.Sin(forwardRadians) * fallbackForwardDistance,
                contentHeightMeters - arCamera.position.y,
                Mathf.Cos(forwardRadians) * fallbackForwardDistance);

            smoothSessionPosition = nearby;
            DistanceMeters = fallbackForwardDistance;
            contentRoot.position = nearby;
            ContentYaw = yaw;
            contentRoot.rotation = Quaternion.Euler(0f, yaw, 0f);
            hasPlacement = true;
        }
    }
}
