using HaabizGames.AdTrack;
using NUnit.Framework;

namespace AppsFlyerSDK.Tests
{
    public sealed class AppsFlyerMappingTests
    {
        [Test]
        public void HostComesFromOverrideResourceOrDefault()
        {
            EndpointMap.Choice legacy = EndpointMap.Resolve("https://game.example/adtrack/", "", "");
            Assert.AreEqual("https://game.example/adtrack", legacy.Endpoint);
            Assert.AreEqual("", legacy.DevKey);

            EndpointMap.Choice setHost = EndpointMap.Resolve("public-key", "https://adtrack.example/", "https://ignored.example");
            Assert.AreEqual("https://adtrack.example", setHost.Endpoint);
            Assert.AreEqual("public-key", setHost.DevKey);

            EndpointMap.Choice resource = EndpointMap.Resolve("public-key", "  ", "https://from-resource.example/");
            Assert.AreEqual("https://from-resource.example", resource.Endpoint);
            Assert.AreEqual("public-key", resource.DevKey);

            EndpointMap.Choice fallback = EndpointMap.Resolve("public-key", "", "not a url");
            Assert.AreEqual(EndpointMap.DefaultHost, fallback.Endpoint);
            Assert.AreEqual("public-key", fallback.DevKey);

            EndpointMap.Choice badHost = EndpointMap.Resolve("public-key", "not-a-url", "https://from-resource.example");
            Assert.AreEqual("", badHost.Endpoint);

            EndpointMap.Choice dirty = EndpointMap.Resolve("bad\nkey", "", "");
            Assert.AreEqual(EndpointMap.DefaultHost, dirty.Endpoint);
            Assert.AreEqual("", dirty.DevKey);
        }

        [Test]
        public void AttributionJsonUsesOrganicAndCampaign()
        {
            string json = AttributionJson.FromConversion(new ConversionData
            {
                IsOrganic = false,
                MediaSource = "facebook",
                Campaign = "summer",
                ClickId = "clk",
                MatchType = "click"
            });
            Assert.That(json, Does.Contain("\"af_status\":\"Non-organic\""));
            Assert.That(json, Does.Contain("\"media_source\":\"facebook\""));
            Assert.That(json, Does.Contain("\"campaign\":\"summer\""));
            Assert.That(json, Does.Contain("\"is_organic\":false"));
        }

        [Test]
        public void AttributionJsonEscapesAndHandlesNull()
        {
            string json = AttributionJson.FromConversion(new ConversionData
            {
                IsOrganic = false,
                Campaign = "a\"b\\c\n\u0001"
            });
            Assert.That(json, Does.Contain("\"campaign\":\"a\\\"b\\\\c\\n\\u0001\""));

            string empty = AttributionJson.FromConversion(null);
            Assert.That(empty, Does.Contain("\"af_status\":\"Organic\""));
            Assert.That(empty, Does.Contain("\"is_organic\":true"));
        }
    }
}
