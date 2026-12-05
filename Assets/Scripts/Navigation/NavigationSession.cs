using System;
using System.Globalization;
using UnityEngine;

namespace GeoGlow.Navigation
{
    /// <summary>A destination the navigator can guide to, resolved from the catalogue at runtime.</summary>
    public sealed class NavigationTarget
    {
        public NavigationTarget(string name, double latitude, double longitude)
        {
            Name = string.IsNullOrWhiteSpace(name) ? "Destination" : name;
            Latitude = latitude;
            Longitude = longitude;
        }

        public string Name { get; }
        public double Latitude { get; }
        public double Longitude { get; }

        public override string ToString()
        {
            return Name + " (" + Latitude.ToString("F6", CultureInfo.InvariantCulture) + ", " +
                   Longitude.ToString("F6", CultureInfo.InvariantCulture) + ")";
        }
    }

    /// <summary>
    /// Scene-level singleton that owns everything the AR navigation scenes need: the selected destination
    /// (handed over by the menu in a single atomic record), the GPS/compass state machine, and the pure
    /// <see cref="NavigationEvaluator"/>. It is created automatically before the first scene loads, so no
    /// scene has to host it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NavigationSession : MonoBehaviour
    {
        private const string TargetKey = "GeoGlow.Navigation.Target";
        private const char Separator = '|';

        [Header("Sampling")]
        [Tooltip("Seconds between GPS and compass samples. Sensors do not need per-frame polling.")]
        [SerializeField] private float sampleIntervalSeconds = 0.25f;

        [Header("Location")]
        [SerializeField] private float desiredAccuracyMeters = 5f;
        [SerializeField] private float desiredUpdateDistanceMeters = 1f;
        [Tooltip("Seconds to wait for the first GPS fix before reporting a startup timeout.")]
        [SerializeField] private float startupTimeoutSeconds = 20f;
        [Tooltip("Seconds between GPS restart attempts while the service is stopped or failed.")]
        [SerializeField] private float retryIntervalSeconds = 5f;

        [Header("Arrival")]
        [SerializeField] private float arrivalRadiusMeters = 15f;
        [Range(1.1f, 2f)]
        [SerializeField] private float arrivalHysteresisMultiplier = 1.3f;
        [Tooltip("Fixes worse than this are shown but never used for guidance or arrival.")]
        [SerializeField] private float maximumUsableAccuracyMeters = 50f;

        [Header("Debug")]
        [SerializeField] private bool logDiagnostics;

        private NavigationEvaluator evaluator;
        private NavigationFix fix = NavigationFix.Invalid;

        private float nextSampleTime;
        private float nextRetryTime;
        private float locationStartTime;
        private float nextLogTime;
        private bool warnedPoorAccuracy;
        private string sensorState = "Starting";

        /// <summary>Raised whenever the evaluated navigation state changes.</summary>
        public event Action<NavigationSession> StateChanged;

        public static NavigationSession Instance { get; private set; }

        /// <summary>Destination currently being navigated to, or null when none has been chosen.</summary>
        public NavigationTarget Target { get; private set; }

        public NavigationEvaluator Evaluator => evaluator;
        public NavigationFix Fix => fix;
        public bool HasLocationFix { get; private set; }
        public bool HasArrived => evaluator != null && evaluator.HasArrived;
        public float DistanceMeters => evaluator != null ? evaluator.DistanceMeters : 0f;
        public float BearingDegrees => evaluator != null ? evaluator.BearingDegrees : 0f;
        public float CompassYaw => fix.CompassYaw;
        public bool HasCompass => fix.HasCompass;
        public float AccuracyMeters => fix.AccuracyMeters;
        public string SensorState => sensorState;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null)
                return;

            var host = new GameObject("[Navigation Session]");
            host.AddComponent<NavigationSession>();
            DontDestroyOnLoad(host);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            evaluator = new NavigationEvaluator(arrivalRadiusMeters, arrivalHysteresisMultiplier, maximumUsableAccuracyMeters);
            Target = ResolveInitialTarget();
            nextSampleTime = 0f;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextSampleTime)
                return;

            nextSampleTime = Time.unscaledTime + Mathf.Max(0.05f, sampleIntervalSeconds);
            SampleSensors();
            Evaluate();
            LogDiagnostics();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused)
                return;

            nextRetryTime = 0f;
        }

        /// <summary>Points the navigator at a new destination and clears arrival state.</summary>
        public void SetTarget(NavigationTarget target)
        {
            Target = target;
            HasLocationFix = false;
            fix = NavigationFix.Invalid;
            evaluator?.Reset();
            nextSampleTime = 0f;
            sensorState = "Starting";
            StateChanged?.Invoke(this);
        }

        public bool HasTarget => Target != null;

        private void SampleSensors()
        {
            SampleCompass();
            SampleLocation();
        }

        private void SampleCompass()
        {
            if (!Input.compass.enabled)
                Input.compass.enabled = true;

            float trueHeading = Input.compass.trueHeading;
            float magneticHeading = Input.compass.magneticHeading;

            if (NavigationMath.TryDeviceYaw(trueHeading, magneticHeading, out float yaw))
            {
                fix.CompassYaw = yaw;
                fix.HasCompass = true;
            }
            else
            {
                fix.HasCompass = false;
            }
        }

        private void SampleLocation()
        {
            if (!Input.location.isEnabledByUser)
            {
                sensorState = "Device location is disabled";
                fix.AccuracyMeters = float.PositiveInfinity;
                return;
            }

            LocationServiceStatus status = Input.location.status;
            switch (status)
            {
                case LocationServiceStatus.Stopped:
                case LocationServiceStatus.Failed:
                {
                    if (Time.realtimeSinceStartup >= nextRetryTime)
                    {
                        // A Stop/Failed status always deserves a start attempt; a plain "never started" case
                        // also retries immediately instead of waiting a full interval after a resume.
                        Input.location.Start(desiredAccuracyMeters, desiredUpdateDistanceMeters);
                        locationStartTime = Time.realtimeSinceStartup;
                        nextRetryTime = locationStartTime + Mathf.Max(1f, retryIntervalSeconds);
                    }

                    sensorState = status == LocationServiceStatus.Failed ? "GPS failed; retrying" : "GPS starting";
                    fix.AccuracyMeters = float.PositiveInfinity;
                    return;
                }

                case LocationServiceStatus.Initializing:
                {
                    sensorState = Time.realtimeSinceStartup - locationStartTime > startupTimeoutSeconds
                        ? "GPS startup timed out"
                        : "GPS initializing";
                    fix.AccuracyMeters = float.PositiveInfinity;
                    return;
                }

                default:
                {
                    LocationInfo info = Input.location.lastData;
                    if (info.timestamp <= 0d || double.IsNaN(info.latitude) || double.IsNaN(info.longitude))
                    {
                        sensorState = "Waiting for GPS fix";
                        fix.AccuracyMeters = float.PositiveInfinity;
                        return;
                    }

                    fix.Latitude = info.latitude;
                    fix.Longitude = info.longitude;
                    fix.AccuracyMeters = info.horizontalAccuracy <= 0f ? float.PositiveInfinity : info.horizontalAccuracy;
                    HasLocationFix = true;
                    return;
                }
            }
        }

        private void Evaluate()
        {
            if (Target == null)
            {
                sensorState = "No destination selected";
                evaluator.Reset();
                StateChanged?.Invoke(this);
                return;
            }

            evaluator.Evaluate(fix, Target.Latitude, Target.Longitude);

            if (!HasLocationFix)
                sensorState = "Waiting for GPS fix";
            else if (!fix.HasCompass)
                sensorState = "Compass unavailable";
            else if (!evaluator.IsSignalUsable)
                sensorState = "Waiting for better GPS signal\u2026";
            else
                sensorState = fix.AccuracyMeters <= 20f ? "GPS Ready" : "GPS Ready (Low Accuracy)";

            StateChanged?.Invoke(this);
        }

        private void LogDiagnostics()
        {
#if !DEVELOPMENT_BUILD && !UNITY_EDITOR
            return;
#else
            if (!logDiagnostics || Time.unscaledTime < nextLogTime)
                return;

            nextLogTime = Time.unscaledTime + 2f;
            Debug.LogFormat(
                "[Navigation] state={0} target={1} arrived={2} dist={3:F0}m bearing={4:F1} compass={5:F1} acc={6:F0}m",
                sensorState,
                Target != null ? Target.Name : "none",
                HasArrived,
                DistanceMeters,
                BearingDegrees,
                CompassYaw,
                AccuracyMeters);

            if (HasLocationFix && AccuracyMeters > maximumUsableAccuracyMeters && !warnedPoorAccuracy)
            {
                warnedPoorAccuracy = true;
                Debug.LogWarning("[Navigation] GPS accuracy is poor; directions may be unreliable.");
            }
#endif
        }

        /// <summary>
        /// Reads the destination chosen on the home screen. The menu writes a single "name|lat|lon" record so
        /// a half-written hand-off can never produce a hybrid coordinate; the record is kept (not deleted) so
        /// recovering from process death restores the same destination.
        /// </summary>
        private static NavigationTarget ResolveInitialTarget()
        {
            if (PlayerPrefs.HasKey(TargetKey))
            {
                string raw = PlayerPrefs.GetString(TargetKey, string.Empty);
                if (TryParseTarget(raw, out NavigationTarget parsed))
                    return parsed;

                Debug.LogWarning("[Navigation] Ignoring malformed saved destination: " + raw);
                PlayerPrefs.DeleteKey(TargetKey);
                PlayerPrefs.Save();
            }

            if (PlayerPrefs.HasKey("GeoGlow.SelectedDestination"))
                return ResolveLegacyTarget();

            return ResolveDefaultTarget();
        }

        private static NavigationTarget ResolveLegacyTarget()
        {
            string name = PlayerPrefs.GetString("GeoGlow.SelectedDestination", string.Empty);
            bool latitudeOk = double.TryParse(PlayerPrefs.GetString("GeoGlow.TargetLatitude"), NumberStyles.Float,
                CultureInfo.InvariantCulture, out double latitude);
            bool longitudeOk = double.TryParse(PlayerPrefs.GetString("GeoGlow.TargetLongitude"), NumberStyles.Float,
                CultureInfo.InvariantCulture, out double longitude);

            PlayerPrefs.DeleteKey("GeoGlow.SelectedDestination");
            PlayerPrefs.DeleteKey("GeoGlow.TargetLatitude");
            PlayerPrefs.DeleteKey("GeoGlow.TargetLongitude");
            PlayerPrefs.Save();

            if (latitudeOk && longitudeOk && !string.IsNullOrWhiteSpace(name))
                return new NavigationTarget(name, latitude, longitude);

            return ResolveDefaultTarget();
        }

        private static NavigationTarget ResolveDefaultTarget()
        {
            CampusDestination[] all = CampusDestinationCatalog.All;
            if (all == null || all.Length == 0)
                return null;

            CampusDestination first = all[0];
            return new NavigationTarget(first.name, first.latitude, first.longitude);
        }

        /// <summary>Serialises a destination as the atomic "name|lat|lon" record stored in PlayerPrefs.</summary>
        public static string EncodeTarget(NavigationTarget target)
        {
            if (target == null)
                return string.Empty;

            return target.Name.Trim().Replace(Separator.ToString(), string.Empty)
                   + Separator
                   + target.Latitude.ToString("R", CultureInfo.InvariantCulture)
                   + Separator
                   + target.Longitude.ToString("R", CultureInfo.InvariantCulture);
        }

        public static bool TryParseTarget(string raw, out NavigationTarget target)
        {
            target = null;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string[] parts = raw.Split(Separator);
            if (parts.Length < 3)
                return false;

            if (!double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double latitude))
                return false;
            if (!double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double longitude))
                return false;

            if (double.IsNaN(latitude) || double.IsNaN(longitude))
                return false;
            if (latitude < -90d || latitude > 90d || longitude < -180d || longitude > 180d)
                return false;

            target = new NavigationTarget(parts[0], latitude, longitude);
            return true;
        }
    }
}
