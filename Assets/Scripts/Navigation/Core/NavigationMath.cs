using System;

namespace GeoGlow.Navigation
{
    /// <summary>
    /// Pure, engine-free geodesy helpers. Every method is deterministic and allocation free so it can be
    /// unit tested in EditMode and reused by both the AR presenter and the HUD.
    /// </summary>
    public static class NavigationMath
    {
        /// <summary>Mean Earth radius in metres (WGS84 authalic radius).</summary>
        public const double EarthRadiusMeters = 6371008.8d;

        /// <summary>
        /// Initial great-circle bearing from point 1 to point 2, in degrees clockwise from true north,
        /// normalised to the range [0, 360).
        /// </summary>
        public static double BearingDegrees(double fromLatitude, double fromLongitude, double toLatitude, double toLongitude)
        {
            double lat1 = fromLatitude * Math.PI / 180d;
            double lat2 = toLatitude * Math.PI / 180d;
            double deltaLongitude = (toLongitude - fromLongitude) * Math.PI / 180d;

            double y = Math.Sin(deltaLongitude) * Math.Cos(lat2);
            double x = Math.Cos(lat1) * Math.Sin(lat2) - Math.Sin(lat1) * Math.Cos(lat2) * Math.Cos(deltaLongitude);

            if (Math.Abs(x) < double.Epsilon && Math.Abs(y) < double.Epsilon)
                return 0d;

            double degrees = Math.Atan2(y, x) * 180d / Math.PI;
            return NormalizeDegrees(degrees);
        }

        /// <summary>Great-circle (haversine) distance in metres between two WGS84 points.</summary>
        public static double DistanceMeters(double fromLatitude, double fromLongitude, double toLatitude, double toLongitude)
        {
            double lat1 = fromLatitude * Math.PI / 180d;
            double lat2 = toLatitude * Math.PI / 180d;
            double deltaLatitude = lat2 - lat1;
            double deltaLongitude = (toLongitude - fromLongitude) * Math.PI / 180d;

            double sinLat = Math.Sin(deltaLatitude / 2d);
            double sinLon = Math.Sin(deltaLongitude / 2d);

            double a = sinLat * sinLat + Math.Cos(lat1) * Math.Cos(lat2) * sinLon * sinLon;
            a = Clamp01(a);

            return EarthRadiusMeters * 2d * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1d - a));
        }

        /// <summary>
        /// Yaw, in Unity degrees (0 = north, +90 = east), of the direction from <paramref name="from"/>
        /// to <paramref name="to"/> in a flat XZ plane. X is east and Z is north, matching Unity's
        /// left-handed Y-up convention.
        /// </summary>
        public static float BearingToYaw(double fromLatitude, double fromLongitude, double toLatitude, double toLongitude)
        {
            double bearing = BearingDegrees(fromLatitude, fromLongitude, toLatitude, toLongitude);
            return NormalizeDegrees((float)bearing);
        }

        /// <summary>
        /// Converts a latitude/longitude delta into a local metric offset relative to an origin, using an
        /// equirectangular approximation. Accurate to well under a metre over the few hundred metres the
        /// navigator actually uses it for, and far cheaper than repeated haversine calls.
        /// </summary>
        public static void LatLonToLocalMeters(
            double originLatitude,
            double originLongitude,
            double targetLatitude,
            double targetLongitude,
            out float eastMeters,
            out float northMeters)
        {
            double metresPerDegreeLatitude = Math.PI * EarthRadiusMeters / 180d;
            double metresPerDegreeLongitude = metresPerDegreeLatitude * Math.Cos(originLatitude * Math.PI / 180d);

            northMeters = (float)((targetLatitude - originLatitude) * metresPerDegreeLatitude);
            eastMeters = (float)((targetLongitude - originLongitude) * metresPerDegreeLongitude);
        }

        /// <summary>
        /// Compass yaw of the device in Unity degrees: 0 when facing north, +90 when facing east.
        /// Returns false when the sensor value is unusable so callers can show an honest
        /// "compass unavailable" state instead of pointing somewhere wrong.
        /// </summary>
        public static bool TryDeviceYaw(float trueHeading, float magneticHeading, out float yaw)
        {
            float heading = IsUsableHeading(trueHeading) ? trueHeading
                : IsUsableHeading(magneticHeading) ? magneticHeading
                : float.NaN;

            if (float.IsNaN(heading))
            {
                yaw = 0f;
                return false;
            }

            yaw = NormalizeDegrees(heading);
            return true;
        }

        /// <summary>True when a heading sample is real rather than the "unknown" sentinels Unity reports.</summary>
        public static bool IsUsableHeading(float heading)
        {
            return !float.IsNaN(heading)
                && !float.IsInfinity(heading)
                && heading > 0f
                && heading < 360f;
        }

        /// <summary>Shortest signed rotation from <paramref name="from"/> to <paramref name="to"/>, in (-180, 180].</summary>
        public static float DeltaAngle(float from, float to)
        {
            if (float.IsNaN(from) || float.IsNaN(to))
                return 0f;

            float delta = (to - from) % 360f;
            if (delta > 180f) delta -= 360f;
            if (delta < -180f) delta += 360f;
            return delta;
        }

        /// <summary>
        /// Session yaw of geographic north, from the camera's current session yaw and compass yaw.
        ///
        /// ARCore and ARKit pick an arbitrary session frame at launch, so a compass bearing cannot be used as
        /// a session direction directly. At the sampling instant the camera faces compass yaw C and session
        /// yaw S, so bearing b maps to session yaw (b + S - C); north is b = 0, giving S - C.
        ///
        /// Getting this sign backwards rotates every placement by the launch facing, which is invisible if the
        /// user happens to open the app facing north - so it is pinned by tests.
        /// </summary>
        public static float WorldNorthToSessionYaw(float cameraSessionYaw, float compassYaw)
        {
            return NormalizeDegrees(cameraSessionYaw - compassYaw);
        }

        /// <summary>
        /// Rotates a compass-frame offset (X east, Z north) into AR session space by
        /// <paramref name="worldNorthYaw"/>. A bearing b maps to session yaw (b + worldNorthYaw), so the
        /// offset becomes (east*cos + north*sin, north*cos - east*sin). Magnitude is preserved.
        /// </summary>
        public static void CompassOffsetToSession(float east, float north, float worldNorthYaw,
            out float sessionX, out float sessionZ)
        {
            float radians = worldNorthYaw * (float)(Math.PI / 180d);
            float sin = (float)Math.Sin(radians);
            float cos = (float)Math.Cos(radians);

            sessionX = east * cos + north * sin;
            sessionZ = north * cos - east * sin;
        }

        /// <summary>Rewraps an angle into [0, 360).</summary>
        public static float NormalizeDegrees(float degrees)
        {
            if (float.IsNaN(degrees) || float.IsInfinity(degrees))
                return 0f;

            float wrapped = degrees % 360f;
            if (wrapped < 0f)
                wrapped += 360f;
            return wrapped;
        }

        public static double NormalizeDegrees(double degrees)
        {
            if (double.IsNaN(degrees) || double.IsInfinity(degrees))
                return 0d;

            double wrapped = degrees % 360d;
            if (wrapped < 0d)
                wrapped += 360d;
            return wrapped;
        }

        private static double Clamp01(double value)
        {
            if (value < 0d) return 0d;
            if (value > 1d) return 1d;
            return value;
        }
    }
}
