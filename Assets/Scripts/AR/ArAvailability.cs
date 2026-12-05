using UnityEngine;

#if AR_AVAILABLE
using UnityEngine.XR.ARFoundation;
#endif

namespace GeoGlow.AR
{
    /// <summary>
    /// The only file in the project that talks to AR Foundation directly. Everything else depends on this
    /// tiny facade, so the project still compiles and the menu still runs when the AR packages are missing
    /// (for example on a fresh clone before packages finish resolving).
    /// </summary>
    public static class ArAvailability
    {
        /// <summary>True when a provider plug-in and loader produced a session state machine.</summary>
        public static bool HasActiveSession()
        {
#if !AR_AVAILABLE
            return false;
#else
            if (ARSession.state != ARSessionState.None)
                return true;

            return Object.FindFirstObjectByType<ARSession>() != null;
#endif
        }

        /// <summary>True when the session is actively tracking.</summary>
        public static bool IsRunning()
        {
#if !AR_AVAILABLE
            return false;
#else
            return ARSession.state == ARSessionState.SessionTracking
                   || ARSession.state == ARSessionState.SessionInitializing;
#endif
        }

        /// <summary>True when AR services exist on this device but need installing or enabling.</summary>
        public static bool NeedsInstall()
        {
#if !AR_AVAILABLE
            return false;
#else
            return ARSession.state == ARSessionState.NeedsInstall;
#endif
        }

        /// <summary>Requests the AR services install flow on devices that support it.</summary>
        public static void RequestInstall()
        {
#if AR_AVAILABLE
            if (ARSession.state == ARSessionState.NeedsInstall)
                ARSession.Install();
#endif
        }

        /// <summary>Human readable state for the diagnostics panel.</summary>
        public static string Describe()
        {
#if !AR_AVAILABLE
            return "AR Foundation is not installed in this project.";
#else
            return "AR session state: " + ARSession.state;
#endif
        }
    }
}
