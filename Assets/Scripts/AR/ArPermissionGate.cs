using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace GeoGlow.AR
{
    /// <summary>
    /// The single owner of runtime permissions. AR navigation needs the camera plus location; requesting
    /// them from one place stops the double-dialog and "silent black camera" problems that happen when two
    /// scripts race each other.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArPermissionGate : MonoBehaviour
    {
        public enum GateState
        {
            Unknown,
            Requesting,
            Granted,
            Denied
        }

        [Tooltip("Panel shown when camera or location access is refused, so the AR view never goes black silently.")]
        [SerializeField] private GameObject deniedPanel;

        private GateState state = GateState.Unknown;
        private bool requestInFlight;

        public event Action<GateState> StateChanged;

        public GateState State => state;
        public bool IsGranted => state == GateState.Granted;

        private void Start()
        {
            Evaluate();
#if UNITY_ANDROID && !UNITY_EDITOR
            if (state == GateState.Unknown)
                Request();
#endif
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
                Evaluate();
        }

        /// <summary>Re-checks permissions, requesting again if the user has not answered yet.</summary>
        public void Retry()
        {
            Evaluate();
#if UNITY_ANDROID && !UNITY_EDITOR
            if (state != GateState.Granted)
                Request();
#endif
        }

        private void Evaluate()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            bool camera = Permission.HasUserAuthorizedPermission(Permission.Camera);
            bool location = Permission.HasUserAuthorizedPermission(Permission.FineLocation)
                            || Permission.HasUserAuthorizedPermission(Permission.CoarseLocation);

            if (camera && location)
                SetState(GateState.Granted);
            else if (!requestInFlight && (IsPermanentlyDenied(Permission.Camera) || IsPermanentlyDenied(Permission.FineLocation)))
                SetState(GateState.Denied);
#else
            SetState(GateState.Granted);
#endif
        }

        private void Request()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var missing = new List<string>(3);
            if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
                missing.Add(Permission.Camera);
            if (!Permission.HasUserAuthorizedPermission(Permission.FineLocation))
                missing.Add(Permission.FineLocation);
            if (!Permission.HasUserAuthorizedPermission(Permission.CoarseLocation))
                missing.Add(Permission.CoarseLocation);

            if (missing.Count == 0)
            {
                SetState(GateState.Granted);
                return;
            }

            requestInFlight = true;
            SetState(GateState.Requesting);

            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => FinishRequest();
            callbacks.PermissionDenied += _ => FinishRequest();
            callbacks.PermissionDeniedAndDontAskAgain += _ => FinishRequest();
            Permission.RequestUserPermissions(missing.ToArray(), callbacks);
#endif
        }

        private void FinishRequest()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            requestInFlight = false;
            Evaluate();
            if (state != GateState.Granted)
                SetState(GateState.Denied);
#endif
        }

        private static bool IsPermanentlyDenied(string permission)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            // Android 11+ exposes this through the "should show request permission rationale" flag: when it
            // returns false after a denial, only a settings change will help.
            return !Permission.HasUserAuthorizedPermission(permission)
                   && !Permission.ShouldShowRequestPermissionRationale(permission);
#else
            return false;
#endif
        }

        private void SetState(GateState next)
        {
            if (state == next)
                return;

            state = next;
            if (deniedPanel != null)
                deniedPanel.SetActive(next == GateState.Denied);
            StateChanged?.Invoke(next);
        }
    }
}
