using System;

namespace GeoGlow.Navigation
{
    /// <summary>
    /// What the navigator knows about the device's current position, independent of any Unity or
    /// platform API. The AR presenter, the HUD and the tests all read this struct.
    /// </summary>
    public struct NavigationFix
    {
        public double Latitude;
        public double Longitude;

        /// <summary>Reported horizontal accuracy in metres. Positive infinity when unknown.</summary>
        public float AccuracyMeters;

        /// <summary>Compass yaw of the device in Unity degrees (0 = north).</summary>
        public float CompassYaw;

        /// <summary>False when the compass sample was unusable.</summary>
        public bool HasCompass;

        public static NavigationFix Invalid => new NavigationFix
        {
            Latitude = double.NaN,
            Longitude = double.NaN,
            AccuracyMeters = float.PositiveInfinity,
            CompassYaw = 0f,
            HasCompass = false
        };

        public bool HasPosition => !double.IsNaN(Latitude) && !double.IsNaN(Longitude);

        public bool IsAccurate(float maximumAccuracyMeters)
        {
            return AccuracyMeters <= maximumAccuracyMeters;
        }
    }

    /// <summary>
    /// Pure navigation state machine: arrival detection with hysteresis, an accuracy gate and heading
    /// quality handling. No Unity calls, no time source, no rendering, therefore directly unit testable.
    /// </summary>
    public sealed class NavigationEvaluator
    {
        private readonly float arrivalRadiusMeters;
        private readonly float hysteresisMultiplier;
        private readonly float maximumAccuracyMeters;

        public NavigationEvaluator(float arrivalRadiusMeters = 15f, float hysteresisMultiplier = 1.3f, float maximumAccuracyMeters = 50f)
        {
            this.arrivalRadiusMeters = arrivalRadiusMeters < 1f ? 1f : arrivalRadiusMeters;
            this.hysteresisMultiplier = hysteresisMultiplier < 1f ? 1f : hysteresisMultiplier;
            this.maximumAccuracyMeters = maximumAccuracyMeters < 1f ? 1f : maximumAccuracyMeters;
        }

        /// <summary>True once the destination has been reached (latched), cleared only after walking away.</summary>
        public bool HasArrived { get; private set; }

        /// <summary>True when the most recent fix was too inaccurate to trust for guidance or arrival.</summary>
        public bool IsSignalUsable { get; private set; }

        /// <summary>Bearing from the device to the destination, degrees clockwise from north.</summary>
        public float BearingDegrees { get; private set; }

        /// <summary>Distance to the destination in metres.</summary>
        public float DistanceMeters { get; private set; }

        /// <summary>
        /// Direction the arrow should point, in degrees clockwise from north, already reconciled with the
        /// compass when one is available. Equals <see cref="BearingDegrees"/> when the compass is unusable.
        /// </summary>
        public float HeadingDegrees { get; private set; }

        public void Reset()
        {
            HasArrived = false;
            IsSignalUsable = false;
            BearingDegrees = 0f;
            DistanceMeters = 0f;
            HeadingDegrees = 0f;
        }

        /// <summary>
        /// Evaluates a new fix against a target. Arrival is only latched while the fix is accurate enough,
        /// which stops a 40 m GPS error from firing the "destination reached" celebration.
        /// </summary>
        public void Evaluate(in NavigationFix fix, double targetLatitude, double targetLongitude)
        {
            if (!fix.HasPosition)
            {
                Reset();
                return;
            }

            DistanceMeters = (float)NavigationMath.DistanceMeters(fix.Latitude, fix.Longitude, targetLatitude, targetLongitude);
            BearingDegrees = NavigationMath.BearingToYaw(fix.Latitude, fix.Longitude, targetLatitude, targetLongitude);
            HeadingDegrees = fix.HasCompass ? fix.CompassYaw : BearingDegrees;

            IsSignalUsable = fix.IsAccurate(maximumAccuracyMeters);
            if (!IsSignalUsable)
                return;

            if (HasArrived)
            {
                if (DistanceMeters > arrivalRadiusMeters * hysteresisMultiplier)
                    HasArrived = false;
            }
            else if (DistanceMeters <= arrivalRadiusMeters)
            {
                HasArrived = true;
            }
        }

        /// <summary>
        /// Deadband so the arrow does not twitch while standing still. The band widens as the user gets
        /// closer because GPS jitter dominates the bearing at short range.
        /// </summary>
        public bool ShouldUpdateTargetRotation(float currentYawDegrees, float nextYawDegrees, float minimumDeadbandDegrees)
        {
            float deadband;
            if (DistanceMeters > 200f)
                deadband = 1.5f;
            else if (DistanceMeters > 50f)
                deadband = 3f;
            else
                deadband = 8f;

            if (deadband < minimumDeadbandDegrees)
                deadband = minimumDeadbandDegrees;

            return Math.Abs(NavigationMath.DeltaAngle(currentYawDegrees, nextYawDegrees)) > deadband;
        }
    }
}
