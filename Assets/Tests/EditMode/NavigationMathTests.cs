using GeoGlow.Navigation;
using NUnit.Framework;

namespace GeoGlow.Tests
{
    /// <summary>
    /// The geodesy is the one part of the navigator that must be provably right, so it is tested without a
    /// scene, a device or the Unity player loop.
    /// </summary>
    public sealed class NavigationMathTests
    {
        private const double Tolerance = 1e-6;

        // Two campus landmarks used throughout the app.
        private const double LibraryLat = 12.751270369862866d;
        private const double LibraryLon = 80.19652878148224d;
        private const double CanteenLat = 12.753226440409756d;
        private const double CanteenLon = 80.19469470731379d;

        [Test]
        public void Bearing_CardinalDirections_AreExact()
        {
            Assert.AreEqual(0d, NavigationMath.BearingDegrees(0d, 0d, 10d, 0d), Tolerance, "due north");
            Assert.AreEqual(90d, NavigationMath.BearingDegrees(0d, 0d, 0d, 10d), Tolerance, "due east");
            Assert.AreEqual(180d, NavigationMath.BearingDegrees(0d, 0d, -10d, 0d), Tolerance, "due south");
            Assert.AreEqual(270d, NavigationMath.BearingDegrees(0d, 0d, 0d, -10d), Tolerance, "due west");
        }

        [Test]
        public void Bearing_IsNormalisedToZeroTo360()
        {
            double bearing = NavigationMath.BearingDegrees(LibraryLat, LibraryLon, CanteenLat, CanteenLon);
            Assert.GreaterOrEqual(bearing, 0d);
            Assert.Less(bearing, 360d);
        }

        [Test]
        public void Bearing_IsReversibleWithinOneDegree()
        {
            double forward = NavigationMath.BearingDegrees(LibraryLat, LibraryLon, CanteenLat, CanteenLon);
            double backward = NavigationMath.BearingDegrees(CanteenLat, CanteenLon, LibraryLat, LibraryLon);
            double difference = System.Math.Abs(NavigationMath.DeltaAngle((float)forward, (float)backward));
            Assert.AreEqual(180d, difference, 1d);
        }

        [Test]
        public void Bearing_IdenticalPoints_DoesNotReturnNaN()
        {
            double bearing = NavigationMath.BearingDegrees(LibraryLat, LibraryLon, LibraryLat, LibraryLon);
            Assert.IsFalse(double.IsNaN(bearing));
            Assert.AreEqual(0d, bearing, Tolerance);
        }

        [Test]
        public void Distance_IsSymmetric()
        {
            double forward = NavigationMath.DistanceMeters(LibraryLat, LibraryLon, CanteenLat, CanteenLon);
            double backward = NavigationMath.DistanceMeters(CanteenLat, CanteenLon, LibraryLat, LibraryLon);
            Assert.AreEqual(forward, backward, 0.001d);
        }

        [Test]
        public void Distance_IdenticalPoints_IsZero()
        {
            Assert.AreEqual(0d, NavigationMath.DistanceMeters(LibraryLat, LibraryLon, LibraryLat, LibraryLon), 0.0001d);
        }

        [Test]
        public void Distance_OneDegreeOfLatitude_IsAbout111Kilometres()
        {
            double metres = NavigationMath.DistanceMeters(0d, 0d, 1d, 0d);
            Assert.AreEqual(111195d, metres, 500d);
        }

        [Test]
        public void Distance_CampusPair_MatchesKnownValue()
        {
            // Roughly 320 m apart on the SNU campus; assert a sane band rather than a brittle exact value.
            double metres = NavigationMath.DistanceMeters(LibraryLat, LibraryLon, CanteenLat, CanteenLon);
            Assert.That(metres, Is.InRange(250d, 400d));
        }

        [Test]
        public void Distance_NeverReturnsNaN_ForPolarAndAntipodalInputs()
        {
            Assert.IsFalse(double.IsNaN(NavigationMath.DistanceMeters(90d, 0d, -90d, 0d)));
            Assert.IsFalse(double.IsNaN(NavigationMath.DistanceMeters(0d, 0d, 0d, 180d)));
            Assert.IsFalse(double.IsNaN(NavigationMath.DistanceMeters(-90d, -180d, 90d, 180d)));
        }

        [Test]
        public void LatLonToLocalMeters_UsesEastAndNorthAxes()
        {
            NavigationMath.LatLonToLocalMeters(12d, 80d, 12d, 80.001d, out float east, out float north);
            Assert.Greater(east, 0f, "moving east increases X");
            Assert.AreEqual(0f, north, 1f);

            NavigationMath.LatLonToLocalMeters(12d, 80d, 12.001d, 80d, out east, out north);
            Assert.Greater(north, 0f, "moving north increases Z");
            Assert.AreEqual(0f, east, 1f);
        }

        [Test]
        public void LatLonToLocalMeters_AgreesWithHaversine()
        {
            NavigationMath.LatLonToLocalMeters(LibraryLat, LibraryLon, CanteenLat, CanteenLon, out float east, out float north);
            float planar = (float)System.Math.Sqrt(east * east + north * north);
            double greatCircle = NavigationMath.DistanceMeters(LibraryLat, LibraryLon, CanteenLat, CanteenLon);
            Assert.AreEqual(greatCircle, planar, greatCircle * 0.01d, "equirectangular must stay within 1% over campus distances");
        }

        [Test]
        public void TryDeviceYaw_RejectsUnknownSentinels()
        {
            Assert.IsFalse(NavigationMath.TryDeviceYaw(-1f, -1f, out _), "Unity reports -1 when unknown");
            Assert.IsFalse(NavigationMath.TryDeviceYaw(float.NaN, float.NaN, out _));
            Assert.IsFalse(NavigationMath.TryDeviceYaw(360f, 360f, out _));
            Assert.IsTrue(NavigationMath.TryDeviceYaw(45f, 45f, out float yaw));
            Assert.AreEqual(45f, yaw, Tolerance);
        }

        [Test]
        public void TryDeviceYaw_PrefersTrueHeadingFallsBackToMagnetic()
        {
            Assert.IsTrue(NavigationMath.TryDeviceYaw(120f, 100f, out float yaw));
            Assert.AreEqual(120f, yaw, 0.001f);

            Assert.IsTrue(NavigationMath.TryDeviceYaw(-1f, 100f, out yaw));
            Assert.AreEqual(100f, yaw, 0.001f);
        }

        [Test]
        public void DeltaAngle_ReturnsShortestPath()
        {
            Assert.AreEqual(-20f, NavigationMath.DeltaAngle(350f, 330f), 0.001f);
            Assert.AreEqual(20f, NavigationMath.DeltaAngle(350f, 10f), 0.001f);
            Assert.AreEqual(180f, System.Math.Abs(NavigationMath.DeltaAngle(0f, 180f)), 0.001f);
        }

        [Test]
        public void WorldNorthToSessionYaw_LaunchFacingNorth_IsZero()
        {
            // Camera faces north (session yaw 0) and the compass agrees: north is straight ahead.
            Assert.AreEqual(0f, NavigationMath.WorldNorthToSessionYaw(0f, 0f), 0.001f);
        }

        [Test]
        public void WorldNorthToSessionYaw_LaunchFacingWest_PutsNorthOnTheRight()
        {
            // Camera faces west (compass 270) in a session frame it defines as yaw 0. North is then +90,
            // i.e. to the user's right. This is the case the old sign error got backwards.
            float yaw = NavigationMath.WorldNorthToSessionYaw(0f, 270f);
            Assert.AreEqual(90f, yaw, 0.001f);
        }

        [Test]
        public void WorldNorthToSessionYaw_FollowsTheBearingPlusOffsetRule()
        {
            // A bearing b must map to session yaw (b + worldNorthYaw) for any launch facing.
            for (float cameraSessionYaw = 0f; cameraSessionYaw < 360f; cameraSessionYaw += 37f)
            {
                for (float compassYaw = 0f; compassYaw < 360f; compassYaw += 53f)
                {
                    float worldNorth = NavigationMath.WorldNorthToSessionYaw(cameraSessionYaw, compassYaw);
                    // Reconstruct the camera's own session yaw from north plus the compass reading.
                    float reconstructed = NavigationMath.NormalizeDegrees(worldNorth + compassYaw);
                    Assert.AreEqual(NavigationMath.NormalizeDegrees(cameraSessionYaw), reconstructed, 0.01f);
                }
            }
        }

        [Test]
        public void CompassOffsetToSession_ZeroOffset_StaysAtOrigin()
        {
            NavigationMath.CompassOffsetToSession(0f, 0f, 123f, out float x, out float z);
            Assert.AreEqual(0f, x, 0.0001f);
            Assert.AreEqual(0f, z, 0.0001f);
        }

        [Test]
        public void CompassOffsetToSession_NorthWithNorthAtZero_PointsAlongZ()
        {
            NavigationMath.CompassOffsetToSession(0f, 100f, 0f, out float x, out float z);
            Assert.AreEqual(0f, x, 0.01f);
            Assert.AreEqual(100f, z, 0.01f);
        }

        [Test]
        public void CompassOffsetToSession_EastWithNorthAtZero_PointsAlongX()
        {
            NavigationMath.CompassOffsetToSession(100f, 0f, 0f, out float x, out float z);
            Assert.AreEqual(100f, x, 0.01f);
            Assert.AreEqual(0f, z, 0.01f);
        }

        [Test]
        public void CompassOffsetToSession_PreservesDistanceForAnyNorthOffset()
        {
            const float east = 63f;
            const float north = -88f;

            for (float worldNorthYaw = 0f; worldNorthYaw < 360f; worldNorthYaw += 29f)
            {
                NavigationMath.CompassOffsetToSession(east, north, worldNorthYaw, out float x, out float z);
                float magnitude = (float)System.Math.Sqrt(x * x + z * z);
                Assert.AreEqual((float)System.Math.Sqrt(east * east + north * north), magnitude, 0.01f,
                    "rotation must not change how far away the destination is");
            }
        }

        [Test]
        public void CompassOffsetToSession_MatchesTheBearingToYawRule()
        {
            // The rotation is only correct if the resulting yaw equals (bearing + worldNorthYaw).
            const float east = 40f;
            const float north = 90f;
            float bearing = NavigationMath.BearingToYaw(0d, 0d, east / 111195d, north / 111195d);

            for (float worldNorthYaw = 0f; worldNorthYaw < 360f; worldNorthYaw += 41f)
            {
                NavigationMath.CompassOffsetToSession(east, north, worldNorthYaw, out float x, out float z);
                float yaw = NavigationMath.NormalizeDegrees((float)(System.Math.Atan2(x, z) * 180d / System.Math.PI));
                float expected = NavigationMath.NormalizeDegrees(bearing + worldNorthYaw);
                Assert.AreEqual(expected, yaw, 0.05f);
            }
        }

        [Test]
        public void NormalizeDegrees_HandlesNegativesAndOverflow()
        {
            Assert.AreEqual(350f, NavigationMath.NormalizeDegrees(-10f), 0.001f);
            Assert.AreEqual(10f, NavigationMath.NormalizeDegrees(370f), 0.001f);
            Assert.AreEqual(0f, NavigationMath.NormalizeDegrees(float.NaN), 0.001f);
        }
    }
}
