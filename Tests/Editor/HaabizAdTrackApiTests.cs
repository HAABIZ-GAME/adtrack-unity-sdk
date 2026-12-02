using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace HaabizGames.AdTrack.Tests
{
    public sealed class HaabizAdTrackApiTests
    {
        [Test]
        public void PublicApiUsesHaabizNames()
        {
            Type t = typeof(HaabizAdTrack);
            Assert.AreEqual("HaabizGames.AdTrack", t.Namespace);
            Assert.AreEqual("HaabizGames.AdTrack", t.Assembly.GetName().Name);
            Assert.IsNotNull(t.GetMethod("InitSdk", new[] { typeof(AdTrackConfig) }));
            Assert.IsNotNull(t.GetMethod("Start", Type.EmptyTypes));
            Assert.IsNotNull(t.GetMethod("SetCustomerUserId", new[] { typeof(string) }));
            Assert.IsNotNull(t.GetMethod("LogEvent", new[] { typeof(string), typeof(Dictionary<string, string>) }));
            Assert.IsNotNull(t.GetMethod("SetSteamId", new[] { typeof(string) }));
            Assert.IsNotNull(t.GetEvent("ConversionDataReceived"));
            Assert.IsNotNull(t.GetEvent("DeepLinkReceived"));
            Assert.AreEqual("0.0.1", HaabizAdTrack.Version);
        }

        [Test]
        public void CoreHasNoAppsFlyerTypes()
        {
            foreach (Type type in typeof(HaabizAdTrack).Assembly.GetTypes())
                Assert.AreNotEqual("AppsFlyerSDK", type.Namespace, type.FullName);
        }
    }
}
