using GeoGlow.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Legacy compass and GPS readout from the pre-AR scenes. It no longer owns the sensors: it reads them from
/// <see cref="NavigationSession"/> so the compass and location service are started once, configured once and
/// stopped once.
///
/// Assign <see cref="gpsText"/> for the legacy <see cref="Text"/> field, or drop a TMP component in
/// <see cref="tmpText"/>; TMP wins when both are set.
///
/// When a legacy <see cref="GpsDestinationArrow"/> in the same scene already drives the same text
/// component this script stays quiet, so the two never overwrite each other every frame.
/// </summary>
public sealed class GPSLocationDisplay : MonoBehaviour
{
    [Tooltip("Legacy uGUI text field used by the older scenes.")]
    public Text gpsText;

    [Tooltip("Preferred text component for new scenes.")]
    public TMP_Text tmpText;

    [Tooltip("Optional dial that turns with the compass.")]
    public Transform compassDial;

    [Range(1f, 25f)] public float smoothingSpeed = 10f;

    private float smoothHeading;
    private bool ownsText = true;

    private void Start()
    {
        if (tmpText == null)
            tmpText = GetComponent<TMP_Text>();

        // Legacy scenes pair this readout with GpsDestinationArrow writing to the same Text.
        var legacyArrow = FindFirstObjectByType<GpsDestinationArrow>();
        if (legacyArrow != null && legacyArrow.destinationUiText != null &&
            (legacyArrow.destinationUiText == gpsText || legacyArrow.destinationUiText == tmpText))
        {
            ownsText = false;
        }
    }

    private void Update()
    {
        NavigationSession session = NavigationSession.Instance;
        if (session == null)
            return;

        float heading = session.HasCompass ? session.CompassYaw : smoothHeading;
        smoothHeading = Mathf.LerpAngle(smoothHeading, heading, Mathf.Clamp01(smoothingSpeed * Time.deltaTime));

        if (compassDial != null)
            compassDial.localRotation = Quaternion.Euler(0f, 0f, smoothHeading);

        if (!ownsText)
            return;

        string text = BuildText(session);
        if (tmpText != null) tmpText.text = text;
        if (gpsText != null) gpsText.text = text;
    }

    private static string BuildText(NavigationSession session)
    {
        string heading = session.HasCompass
            ? Mathf.RoundToInt(session.CompassYaw) + "\u00b0"
            : "unavailable";

        if (!session.HasLocationFix)
            return "Location: waiting for GPS\nHeading: " + heading;

        return "Location: " + session.Fix.Latitude.ToString("F6") + ", " +
               session.Fix.Longitude.ToString("F6") + " (\u00b1" +
               Mathf.RoundToInt(session.AccuracyMeters) + "m)\nHeading: " + heading;
    }
}
