using UnityEngine;

namespace GeoGlow.AR
{
    /// <summary>
    /// Adds a gentle vertical bob and ground-ring pulse to the AR waypoint so it reads as a live marker
    /// rather than a static prop. Uses unscaled time so it keeps animating while the game is paused.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WaypointPulse : MonoBehaviour
    {
        [SerializeField] private float bobAmplitude = 0.04f;
        [SerializeField] private float bobSpeed = 1.6f;
        [SerializeField] private float ringPulseAmplitude = 0.06f;
        [SerializeField] private float ringPulseSpeed = 2.2f;

        [Tooltip("Minimum distance the marker keeps from the camera, so it never fills the screen.")]
        [SerializeField] private float minimumCameraDistance = 1.2f;

        private Vector3 baseLocalPosition;
        private Transform ring;
        private Vector3 ringBaseScale;
        private Camera cachedCamera;

        private void Awake()
        {
            baseLocalPosition = transform.localPosition;

            // The generated prefab parents its ground discs to the root, first child is the label panel.
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child.name.StartsWith("Cylinder") || child.name.StartsWith("Ring"))
                {
                    ring = child;
                    ringBaseScale = child.localScale;
                    break;
                }
            }
        }

        private void Update()
        {
            float time = Time.unscaledTime;

            transform.localPosition = baseLocalPosition + Vector3.up * (Mathf.Sin(time * bobSpeed) * bobAmplitude);

            if (ring != null)
            {
                float pulse = 1f + Mathf.Sin(time * ringPulseSpeed) * ringPulseAmplitude;
                ring.localScale = ringBaseScale * pulse;
            }

            if (cachedCamera == null)
                cachedCamera = Camera.main;

            if (cachedCamera == null)
                return;

            // Never let the marker intersect the viewer.
            Vector3 delta = transform.position - cachedCamera.transform.position;
            if (delta.sqrMagnitude < minimumCameraDistance * minimumCameraDistance)
            {
                Vector3 push = delta.sqrMagnitude < 0.0001f
                    ? cachedCamera.transform.forward
                    : delta.normalized;
                transform.position = cachedCamera.transform.position + push * minimumCameraDistance;
            }
        }
    }
}
