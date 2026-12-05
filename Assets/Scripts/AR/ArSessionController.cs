using System;
using UnityEngine;

namespace GeoGlow.AR
{
    /// <summary>
    /// Turns the AR Foundation session into a simple three-state contract (unsupported / checking /
    /// ready) and drives the on-screen guidance panel. Keeping this in one place means the scenes only
    /// need to react to a state change instead of polling AR subsystems.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArSessionController : MonoBehaviour
    {
        public enum SessionStatus
        {
            Checking,
            Ready,
            Unsupported
        }

        [Tooltip("Optional panel shown while AR is unavailable, with a plain-language explanation.")]
        [SerializeField] private GameObject unsupportedPanel;

        [Tooltip("How long to wait for AR services to start before declaring the session unsupported.")]
        [SerializeField] private float timeoutSeconds = 8f;

        [Tooltip("Automatically restart the session when the app returns to the foreground.")]
        [SerializeField] private bool restartOnResume = true;

        [Tooltip("Camera-preview fallback, enabled only while AR is unavailable so nothing competes for the camera.")]
        [SerializeField] private GameObject fallbackFeedRoot;

        private float startTime;

        /// <summary>Raised once whenever the status transitions.</summary>
        public event Action<SessionStatus> StatusChanged;

        public SessionStatus Status { get; private set; } = SessionStatus.Checking;

        public bool IsReady => Status == SessionStatus.Ready;

        private void Awake()
        {
            startTime = Time.realtimeSinceStartup;
        }

        private void OnEnable()
        {
            ApplyStatus(SessionStatus.Checking);
        }

        private void Update()
        {
            switch (Status)
            {
                case SessionStatus.Checking:
                {
                    SessionStatus next = Probe();
                    if (next != SessionStatus.Checking)
                        ApplyStatus(next);
                    else if (Time.realtimeSinceStartup - startTime > timeoutSeconds)
                        ApplyStatus(SessionStatus.Unsupported);
                    break;
                }

                case SessionStatus.Ready:
                {
                    if (!HasArSession())
                        ApplyStatus(SessionStatus.Unsupported);
                    break;
                }

                case SessionStatus.Unsupported:
                {
#if !UNITY_EDITOR
                    // On device, AR normally cannot be installed or start later, so poll cheaply and stop.
                    if (Time.frameCount % 60 == 0 && Probe() == SessionStatus.Ready)
                        ApplyStatus(SessionStatus.Ready);
#endif
                    break;
                }
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused && restartOnResume && HasArSession())
            {
                startTime = Time.realtimeSinceStartup;
                ApplyStatus(SessionStatus.Checking);
            }
        }

        private SessionStatus Probe()
        {
#if !AR_AVAILABLE
            return SessionStatus.Unsupported;
#else
            if (!ArAvailability.HasActiveSession())
                return SessionStatus.Checking;

            return ArAvailability.IsRunning() ? SessionStatus.Ready : SessionStatus.Checking;
#endif
        }

        private bool HasArSession()
        {
#if !AR_AVAILABLE
            return false;
#else
            return ArAvailability.HasActiveSession();
#endif
        }

        private void ApplyStatus(SessionStatus status)
        {
            if (Status == status && status != SessionStatus.Checking)
                return;

            Status = status;

            if (unsupportedPanel != null)
                unsupportedPanel.SetActive(status == SessionStatus.Unsupported);

            // Exactly one component owns the device camera at a time.
            if (fallbackFeedRoot != null)
                fallbackFeedRoot.SetActive(status == SessionStatus.Unsupported);

            StatusChanged?.Invoke(status);
        }
    }
}
