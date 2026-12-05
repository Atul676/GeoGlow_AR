using GeoGlow.Navigation;
using TMPro;
using UnityEngine;

namespace GeoGlow.AR
{
    /// <summary>
    /// Renders the navigation HUD from <see cref="NavigationSession"/> and the active AR session state.
    /// Text is rebuilt only when the rendered values change, so nothing allocates per frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArNavigationHud : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TMP_Text statusText;

        [Tooltip("Optional second line used for the sensor and AR state.")]
        [SerializeField] private TMP_Text detailText;

        [SerializeField] private ArSessionController sessionController;

        [Tooltip("Show the raw latitude/longitude line. Useful for QA, noise for users.")]
        [SerializeField] private bool showCoordinates;

        private readonly System.Text.StringBuilder builder = new System.Text.StringBuilder(256);
        private string lastStatus;
        private string lastDetail;

        private void Awake()
        {
            if (sessionController == null)
                sessionController = FindFirstObjectByType<ArSessionController>();
        }

        private void OnEnable()
        {
            lastStatus = null;
            lastDetail = null;
        }

        private void Update()
        {
            NavigationSession session = NavigationSession.Instance;
            if (session == null)
            {
                SetStatus("<color=#FF6B6B>Navigation session not available</color>");
                return;
            }

            SetStatus(BuildStatus(session));

            if (detailText != null)
                SetDetail(BuildDetail(session, sessionController));
        }

        private string BuildStatus(NavigationSession session)
        {
            builder.Clear();

            if (session.Target == null)
                return builder.Append("<color=#FF6B6B>No destination selected</color>").ToString();

            builder.Append("<color=#74C0FC>Navigating to: ")
                .Append(Escape(session.Target.Name))
                .Append("</color>\n");

            if (session.HasArrived)
            {
                builder.Append("<color=#69DB7C>Destination reached!</color>");
            }
            else if (!session.HasLocationFix)
            {
                builder.Append("<color=#FF6B6B>").Append(Escape(session.SensorState)).Append("</color>");
            }
            else if (!session.HasCompass)
            {
                builder.Append("<color=#FFD43B>Compass unavailable \u2014 move in a figure 8</color>");
            }
            else
            {
                builder.Append("<color=#FFD43B>")
                    .Append(Mathf.RoundToInt(session.DistanceMeters))
                    .Append(" m \u2022 ")
                    .Append(DescribeBearing(session.BearingDegrees))
                    .Append("</color>");
            }

            if (showCoordinates && session.HasLocationFix)
            {
                builder.Append("\n<color=#AAAAAA>")
                    .Append(session.Fix.Latitude.ToString("F5")).Append(", ")
                    .Append(session.Fix.Longitude.ToString("F5")).Append(" \u00b1")
                    .Append(Mathf.RoundToInt(session.AccuracyMeters)).Append(" m</color>");
            }

            return builder.ToString();
        }

        private string BuildDetail(NavigationSession session, ArSessionController controller)
        {
            builder.Clear();

            if (controller != null)
            {
                switch (controller.Status)
                {
                    case ArSessionController.SessionStatus.Ready:
                        builder.Append("AR tracking");
                        break;
                    case ArSessionController.SessionStatus.Checking:
                        builder.Append("Starting AR\u2026");
                        break;
                    default:
                        builder.Append("AR unavailable \u2014 camera only");
                        break;
                }

                builder.Append(" \u2022 ");
            }

            builder.Append(session.HasCompass
                ? "Compass " + Mathf.RoundToInt(session.CompassYaw) + "\u00b0"
                : "No compass");

            builder.Append(" \u2022 GPS ").Append(Escape(session.SensorState));

            return builder.ToString();
        }

        private void SetStatus(string value)
        {
            if (value == lastStatus || statusText == null)
                return;

            lastStatus = value;
            statusText.text = value;
        }

        private void SetDetail(string value)
        {
            if (value == lastDetail || detailText == null)
                return;

            lastDetail = value;
            detailText.text = value;
        }

        private static string DescribeBearing(float bearing)
        {
            string[] points = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            int index = Mathf.RoundToInt(NavigationMath.NormalizeDegrees(bearing) / 45f) % points.Length;
            return points[index];
        }

        private static string Escape(string value)
        {
            return string.IsNullOrEmpty(value) ? string.Empty : value.Replace("<", "\u2039").Replace(">", "\u203a");
        }
    }
}
