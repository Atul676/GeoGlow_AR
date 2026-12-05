using GeoGlow.Navigation;
using NUnit.Framework;

namespace GeoGlow.Tests
{
    /// <summary>
    /// Arrival, the accuracy gate and the deadband were the three behaviours most likely to regress, and all
    /// three used to be tangled into a MonoBehaviour. They are pure now.
    /// </summary>
    public sealed class NavigationEvaluatorTests
    {
        private const double TargetLat = 12.751270369862866d;
        private const double TargetLon = 80.19652878148224d;

        private static NavigationFix FixAt(double latitude, double longitude, float accuracy = 5f, bool compass = true, float yaw = 0f)
        {
            return new NavigationFix
            {
                Latitude = latitude,
                Longitude = longitude,
                AccuracyMeters = accuracy,
                CompassYaw = yaw,
                HasCompass = compass
            };
        }

        /// <summary>Offsets a fix north by a number of metres.</summary>
        private static NavigationFix FixNorthOfTarget(double metres, float accuracy = 5f)
        {
            const double metresPerDegree = 111195d;
            return FixAt(TargetLat + metres / metresPerDegree, TargetLon, accuracy);
        }

        [Test]
        public void Evaluate_WithoutPosition_ResetsState()
        {
            var evaluator = new NavigationEvaluator();
            evaluator.Evaluate(FixNorthOfTarget(2d), TargetLat, TargetLon);
            Assert.IsTrue(evaluator.HasArrived);

            evaluator.Evaluate(NavigationFix.Invalid, TargetLat, TargetLon);
            Assert.IsFalse(evaluator.HasArrived);
            Assert.AreEqual(0f, evaluator.DistanceMeters, 0.001f);
        }

        [Test]
        public void Evaluate_InsideRadius_SetsArrived()
        {
            var evaluator = new NavigationEvaluator(arrivalRadiusMeters: 15f);
            evaluator.Evaluate(FixNorthOfTarget(5d), TargetLat, TargetLon);
            Assert.IsTrue(evaluator.HasArrived);
        }

        [Test]
        public void Evaluate_OutsideRadius_DoesNotArrive()
        {
            var evaluator = new NavigationEvaluator(arrivalRadiusMeters: 15f);
            evaluator.Evaluate(FixNorthOfTarget(40d), TargetLat, TargetLon);
            Assert.IsFalse(evaluator.HasArrived);
        }

        [Test]
        public void Evaluate_InaccurateFix_NeverArrives()
        {
            // A 60 m accuracy reading 5 m from the target used to fire the arrival celebration.
            var evaluator = new NavigationEvaluator(arrivalRadiusMeters: 15f, maximumAccuracyMeters: 50f);
            evaluator.Evaluate(FixNorthOfTarget(2d, accuracy: 60f), TargetLat, TargetLon);

            Assert.IsFalse(evaluator.HasArrived, "arrival must be gated on accuracy");
            Assert.IsFalse(evaluator.IsSignalUsable);
        }

        [Test]
        public void Evaluate_ArrivalUsesHysteresis()
        {
            var evaluator = new NavigationEvaluator(arrivalRadiusMeters: 15f, hysteresisMultiplier: 1.3f, maximumAccuracyMeters: 50f);

            evaluator.Evaluate(FixNorthOfTarget(10d), TargetLat, TargetLon);
            Assert.IsTrue(evaluator.HasArrived);

            // 18 m is outside the radius but inside radius * multiplier: stay arrived to avoid flicker.
            evaluator.Evaluate(FixNorthOfTarget(18d), TargetLat, TargetLon);
            Assert.IsTrue(evaluator.HasArrived, "hysteresis should hold the arrived state");

            evaluator.Evaluate(FixNorthOfTarget(25d), TargetLat, TargetLon);
            Assert.IsFalse(evaluator.HasArrived, "walking well past the radius clears it");
        }

        [Test]
        public void Evaluate_BearingPointsTowardTarget()
        {
            var evaluator = new NavigationEvaluator();
            evaluator.Evaluate(FixNorthOfTarget(50d), TargetLat, TargetLon);
            // Standing north of the target means the destination is due south.
            Assert.AreEqual(180f, evaluator.BearingDegrees, 0.5f);
        }

        [Test]
        public void Evaluate_WithoutCompass_HeadingFallsBackToBearing()
        {
            var evaluator = new NavigationEvaluator();
            evaluator.Evaluate(FixNorthOfTarget(50d, accuracy: 5f), TargetLat, TargetLon);

            var fix = FixAt(TargetLat, TargetLon, 5f, compass: false);
            evaluator.Evaluate(fix, TargetLat, TargetLon);
            Assert.AreEqual(evaluator.BearingDegrees, evaluator.HeadingDegrees, 0.001f);
        }

        [Test]
        public void ShouldUpdateTargetRotation_RespectsDeadband()
        {
            var evaluator = new NavigationEvaluator();
            evaluator.Evaluate(FixNorthOfTarget(10d), TargetLat, TargetLon);

            // Close range uses an 8 degree deadband.
            Assert.IsFalse(evaluator.ShouldUpdateTargetRotation(100f, 104f, 0f));
            Assert.IsTrue(evaluator.ShouldUpdateTargetRotation(100f, 120f, 0f));
        }

        [Test]
        public void ShouldUpdateTargetRotation_HonoursMinimumDeadband()
        {
            var evaluator = new NavigationEvaluator();
            evaluator.Evaluate(FixNorthOfTarget(500d), TargetLat, TargetLon);

            // Far range defaults to 1.5 degrees, but a caller-supplied minimum of 10 must win.
            Assert.IsFalse(evaluator.ShouldUpdateTargetRotation(0f, 5f, 10f));
            Assert.IsTrue(evaluator.ShouldUpdateTargetRotation(0f, 25f, 10f));
        }
    }
}
