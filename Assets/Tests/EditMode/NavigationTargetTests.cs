using GeoGlow.Navigation;
using NUnit.Framework;

namespace GeoGlow.Tests
{
    /// <summary>
    /// The menu hands the chosen destination to the AR scene as one encoded record. That record is the only
    /// thing standing between "user picked the canteen" and "arrow points at the library".
    /// </summary>
    public sealed class NavigationTargetTests
    {
        [Test]
        public void EncodeThenParse_RoundTrips()
        {
            var target = new NavigationTarget("Main Canteen", 12.753226440409756d, 80.19469470731379d);
            string encoded = NavigationSession.EncodeTarget(target);

            Assert.IsTrue(NavigationSession.TryParseTarget(encoded, out NavigationTarget parsed));
            Assert.AreEqual(target.Name, parsed.Name);
            Assert.AreEqual(target.Latitude, parsed.Latitude, 1e-12);
            Assert.AreEqual(target.Longitude, parsed.Longitude, 1e-12);
        }

        [Test]
        public void Encode_UsesInvariantCulture()
        {
            var target = new NavigationTarget("Library", 12.5d, 80.25d);
            string encoded = NavigationSession.EncodeTarget(target);

            // A comma decimal separator would break the record on European devices.
            StringAssert.DoesNotContain(",", encoded);
            StringAssert.Contains("12.5", encoded);
        }

        [Test]
        public void Encode_StripsTheFieldSeparatorFromNames()
        {
            var target = new NavigationTarget("Canteen|North", 12.5d, 80.25d);
            string encoded = NavigationSession.EncodeTarget(target);

            Assert.IsTrue(NavigationSession.TryParseTarget(encoded, out NavigationTarget parsed));
            Assert.AreEqual("CanteenNorth", parsed.Name);
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("Main Canteen")]
        [TestCase("Main Canteen|12.5")]
        [TestCase("Main Canteen|abc|80.2")]
        [TestCase("Main Canteen|12.5|abc")]
        [TestCase("Main Canteen|120.5|80.2")]
        [TestCase("Main Canteen|12.5|200.2")]
        [TestCase("Main Canteen|NaN|80.2")]
        public void TryParse_RejectsMalformedOrOutOfRangeRecords(string raw)
        {
            Assert.IsFalse(NavigationSession.TryParseTarget(raw, out NavigationTarget parsed), raw);
            Assert.IsNull(parsed);
        }

        [Test]
        public void TryParse_AcceptsBoundaryCoordinates()
        {
            Assert.IsTrue(NavigationSession.TryParseTarget("Pole|90|180", out _));
            Assert.IsTrue(NavigationSession.TryParseTarget("Pole|-90|-180", out _));
        }

        [Test]
        public void Target_WithBlankName_GetsFallbackName()
        {
            var target = new NavigationTarget("   ", 1d, 2d);
            Assert.AreEqual("Destination", target.Name);
        }
    }
}
