using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace HaabizGames.AdTrack.Tests
{
    public sealed class ProtocolTests
    {
        [Test]
        public void WritesInstallRecordFields()
        {
            string json = ArpcClient.WriteRecord(new InstallRecordRequest
            {
                PlayerId = "0123456789abcdef",
                Platform = "android",
                EventType = "install",
                DeviceId = "dev",
                AppVersion = "1.2.3",
                UserAgent = "AdTrack/0.1.0",
                AcceptLanguage = "th",
                Timezone = "Asia/Bangkok",
                Screen = "1080x2400",
                Referrer = "adtrack_click=abc"
            });

            Assert.AreEqual(
                "{\"playerId\":\"0123456789abcdef\",\"platform\":\"android\",\"eventType\":\"install\",\"deviceId\":\"dev\",\"appVersion\":\"1.2.3\",\"userAgent\":\"AdTrack/0.1.0\",\"acceptLanguage\":\"th\",\"timezone\":\"Asia/Bangkok\",\"screen\":\"1080x2400\",\"referrer\":\"adtrack_click=abc\",\"fbclid\":\"\",\"gclid\":\"\",\"ttclid\":\"\",\"metaInstallReferrers\":[]}",
                json);
            Assert.That(json, Does.Not.Contain("idfa"));
            Assert.That(json, Does.Not.Contain("apiKey"));
        }

        [Test]
        public void WritesIosIdfvAndAdServicesToken()
        {
            string json = ArpcClient.WriteRecord(new InstallRecordRequest
            {
                Platform = "ios",
                Idfv = "ABCDEF01-2345-6789-ABCD-EF0123456789",
                AdServicesToken = "tok+/="
            });
            Assert.That(json, Does.Contain(",\"idfv\":\"ABCDEF01-2345-6789-ABCD-EF0123456789\",\"adServicesToken\":\"tok+/=\","));
            Assert.That(json, Does.Not.Contain("idfa"));
        }

        [Test]
        public void EscapesReferrerQuotes()
        {
            string json = ArpcClient.WriteRecord(new InstallRecordRequest { Referrer = "a\"b\\c" });
            Assert.That(json, Does.Contain("\"referrer\":\"a\\\"b\\\\c\""));
        }

        [Test]
        public void AuthorizationUsesBearerPrefix()
        {
            Assert.AreEqual("Bearer secret", ArpcClient.AuthorizationValue("secret"));
            Assert.AreEqual("Bearer secret", ArpcClient.AuthorizationValue("Bearer secret"));
            Assert.AreEqual("Bearer secret", ArpcClient.AuthorizationValue("  bearer secret  "));
            Assert.AreEqual("", ArpcClient.AuthorizationValue(null));
            Assert.AreEqual("", ArpcClient.AuthorizationValue("  "));
            Assert.AreEqual("", ArpcClient.AuthorizationValue("secret\nmore"));

            var headers = new Dictionary<string, string>();
            ArpcClient.WriteHeaders(
                delegate (string name, string value) { headers[name] = value; },
                "AdTrack/0.1.0",
                "1.2.3",
                "android",
                "public-key",
                delegate (Action<string, string> set) { set(ArpcClient.AuthorizationHeader, "bearer session"); });
            Assert.AreEqual("bearer session", headers[ArpcClient.AuthorizationHeader]);
            Assert.AreEqual("public-key", headers[ArpcClient.DevKeyHeader]);
            Assert.AreEqual("1.2.3", headers["x-game-version"]);
            Assert.AreEqual("android", headers["x-game-platform"]);

            headers.Clear();
            ArpcClient.WriteHeaders(
                delegate (string name, string value) { headers[name] = value; },
                "ua",
                "",
                "",
                "public-key",
                delegate (Action<string, string> set) { set(ArpcClient.DevKeyHeader, "other"); });
            Assert.AreEqual("public-key", headers[ArpcClient.DevKeyHeader]);
            Assert.IsFalse(headers.ContainsKey(ArpcClient.AuthorizationHeader));

            headers.Clear();
            ArpcClient.WriteHeaders(delegate (string name, string value) { headers[name] = value; }, "ua", "", "", "bad\nkey", null);
            Assert.IsFalse(headers.ContainsKey(ArpcClient.DevKeyHeader));
        }

        [Test]
        public void ReadsSuccessAndValidationAndUnknown()
        {
            ParsedRecord ok = ArpcClient.Read(Json(200, "{\"ok\":true,\"result\":{\"id\":\"ins1\",\"clickId\":\"clk1\",\"matchType\":\"click\",\"isOrganic\":false,\"mediaSource\":\"facebook\",\"campaign\":\"summer\"}}"));
            Assert.IsTrue(ok.Ok);
            Assert.AreEqual("ins1", ok.Result.InstallId);
            Assert.AreEqual("clk1", ok.Result.ClickId);
            Assert.AreEqual("click", ok.Result.MatchType);
            Assert.IsFalse(ok.Result.IsOrganic);
            Assert.AreEqual("facebook", ok.Result.MediaSource);
            Assert.AreEqual("summer", ok.Result.Campaign);

            ParsedRecord organic = ArpcClient.Read(Json(200, "{\"ok\":true,\"result\":{\"id\":\"ins2\",\"clickId\":\"\",\"matchType\":\"none\",\"isOrganic\":true}}"));
            Assert.IsTrue(organic.Result.IsOrganic);

            ParsedRecord invalid = ArpcClient.Read(Json(200, "{\"ok\":false,\"error\":{\"code\":\"validation\",\"message\":\"playerId invalid\"}}"));
            Assert.IsFalse(invalid.Ok);
            Assert.IsFalse(invalid.Retry);
            Assert.AreEqual("playerId invalid", invalid.ErrorMessage);

            ParsedRecord unknown = ArpcClient.Read(Json(200, "{\"ok\":false,\"error\":{\"code\":\"unknown\",\"message\":\"unknown error\"}}"));
            Assert.IsTrue(unknown.Retry);

            ParsedRecord denied = ArpcClient.Read(new TransportResponse { StatusCode = 401, Body = "unauthorized\n" });
            Assert.IsTrue(denied.Unauthorized);
            Assert.IsFalse(denied.Retry);

            ParsedRecord down = ArpcClient.Read(new TransportResponse { StatusCode = 500, Body = "{\"ok\":false,\"error\":{}}" });
            Assert.IsTrue(down.Retry);

            ParsedRecord limited = ArpcClient.Read(new TransportResponse { StatusCode = 429, Body = "too many requests" });
            Assert.IsTrue(limited.Retry);

            ParsedRecord huge = ArpcClient.Read(new TransportResponse { StatusCode = 413, Body = "payload too large" });
            Assert.IsFalse(huge.Retry);
            Assert.IsFalse(huge.Unauthorized);

            ParsedRecord offline = ArpcClient.Read(new TransportResponse { NetworkError = true });
            Assert.IsTrue(offline.Retry);
        }

        [Test]
        public void RetryDoublesUntilCap()
        {
            Assert.AreEqual(1000, RetrySchedule.DelayMs(1));
            Assert.AreEqual(2000, RetrySchedule.DelayMs(2));
            Assert.AreEqual(256000, RetrySchedule.DelayMs(9));
            Assert.AreEqual(RetrySchedule.CapMs, RetrySchedule.DelayMs(10));
            Assert.AreEqual(RetrySchedule.CapMs, RetrySchedule.DelayMs(40));
        }

        static TransportResponse Json(int status, string body)
        {
            return new TransportResponse { StatusCode = status, Body = body };
        }
    }

    public sealed class SignalTests
    {
        [Test]
        public void ClickIdMatchesServerExamples()
        {
            Assert.AreEqual("abc", QueryString.ClickId("adtrack_click=abc"));
            Assert.AreEqual("abc", QueryString.ClickId("utm_source=x&adtrack_click=abc"));
            Assert.AreEqual("abc", QueryString.ClickId("https://play.google.com/store/apps/details?id=com.example&referrer=adtrack_click%3Dabc"));
            Assert.AreEqual("", QueryString.ClickId(""));
            Assert.AreEqual("", QueryString.ClickId(null));
        }

        [Test]
        public void LaunchArgsKeepTrackedKeys()
        {
            string query = LaunchArguments.FromArguments(new[]
            {
                "game.exe",
                "--projectPath",
                "C:\\proj",
                "--adtrack_click=abc",
                "utm_source=meta"
            });
            Assert.That(query, Does.Contain("adtrack_click=abc"));
            Assert.That(query, Does.Contain("utm_source=meta"));
            Assert.That(query, Does.Not.Contain("projectPath"));

            string url = LaunchArguments.FromArguments(new[]
            {
                "mygame://play?adtrack_click=from-url&utm_source=steam"
            });
            Assert.AreEqual("adtrack_click=from-url&utm_source=steam", url);
        }

        [Test]
        public void PaidIdsComeFromTheReferrer()
        {
            string fbclid;
            string gclid;
            string ttclid;
            QueryString.PaidIds("utm_source=meta&fbclid=fb&gclid=gc&ttclid=tt", out fbclid, out gclid, out ttclid);
            Assert.AreEqual("fb", fbclid);
            Assert.AreEqual("gc", gclid);
            Assert.AreEqual("tt", ttclid);

            QueryString.PaidIds("https://play.google.com/store/apps/details?id=com.example&referrer=gclid%3Dnested", out fbclid, out gclid, out ttclid);
            Assert.AreEqual("", fbclid);
            Assert.AreEqual("nested", gclid);
            Assert.AreEqual("", ttclid);
        }

        [Test]
        public void PlayReferrerWinsOverLaunchQuery()
        {
            Assert.AreEqual("play", SignalText.ChooseReferrer("play", "launch"));
            Assert.AreEqual("launch", SignalText.ChooseReferrer("", "launch"));
        }

        [Test]
        public void LanguageAndScreen()
        {
            Assert.AreEqual("th", LanguageTag.FromUnityName("Thai"));
            Assert.AreEqual("", LanguageTag.FromUnityName("Unknown"));
            Assert.AreEqual("1080x2400", SignalText.Screen(1080, 2400));
            Assert.AreEqual("", SignalText.Screen(0, 100));
            Assert.AreEqual("android", Platforms.Normalize("Android"));
            Assert.AreEqual("pc", Platforms.Normalize("standalone"));
        }
    }

    public sealed class InstallFlowTests
    {
        [Test]
        public void SendsOnceAfterStartPlayerAndFacts()
        {
            var transport = new FakeTransport();
            transport.Enqueue(Ok("ins1", "clk1", "referrer"));
            var clock = new ManualClock();
            clock.UnixMs = 1000;
            var flow = NewFlow(transport, clock);
            DeepLinkData link = null;
            flow.DeepLinkReceived += delegate (DeepLinkData data) { link = data; };

            flow.SetCustomerUserId("0123456789abcdef");
            flow.Start();
            Assert.AreEqual(0, transport.Calls);

            flow.Capture(Facts());
            Assert.AreEqual(1, transport.Calls);
            Assert.AreEqual(ArpcClient.InstallRoute, transport.Routes[0]);
            Assert.That(transport.Bodies[0], Does.Contain("\"playerId\":\"0123456789abcdef\""));
            Assert.That(transport.Bodies[0], Does.Contain("\"eventType\":\"install\""));
            Assert.That(transport.Bodies[0], Does.Contain("\"referrer\":\"utm_source=meta&adtrack_click=abc\""));
            Assert.That(transport.Bodies[0], Does.Contain("\"fbclid\":\"\""));
            Assert.That(transport.Bodies[0], Does.Contain("\"gclid\":\"\""));
            Assert.That(transport.Bodies[0], Does.Contain("\"ttclid\":\"\""));
            Assert.IsTrue(link.IsDeferred);
            Assert.AreEqual("abc", link.ClickId);
            Assert.AreEqual("clk1", flow.LatestConversion.ClickId);

            flow.Tick();
            Assert.AreEqual(1, transport.Calls);
        }

        [Test]
        public void RetriesOfflineThenDoesNotSendAgain()
        {
            var transport = new FakeTransport();
            transport.Enqueue(new TransportResponse { NetworkError = true });
            transport.Enqueue(Ok("ins1", "", "none"));
            var clock = new ManualClock { UnixMs = 5000 };
            var store = new MemoryInstallStateStore();
            var flow = NewFlow(transport, clock, store);

            flow.Capture(Facts());
            flow.Start();
            flow.SetCustomerUserId("0123456789abcdef");
            Assert.AreEqual(1, transport.Calls);

            flow.Tick();
            Assert.AreEqual(1, transport.Calls);

            clock.UnixMs += 1000;
            flow.Tick();
            Assert.AreEqual(2, transport.Calls);
            Assert.IsTrue(flow.State.InstallSent);

            var again = NewFlow(transport, clock, store);
            again.Tick();
            Assert.AreEqual(2, transport.Calls);
            Assert.AreEqual("ins1", again.LatestConversion.InstallId);
        }

        [Test]
        public void ValidationDoesNotRetryUntilThePlayerIdChanges()
        {
            var transport = new FakeTransport();
            transport.Enqueue(Json(200, "{\"ok\":false,\"error\":{\"code\":\"validation\",\"message\":\"playerId invalid\"}}"));
            transport.Enqueue(Ok("ins2", "", "none"));
            var clock = new ManualClock();
            clock.UnixMs = 1000;
            var flow = NewFlow(transport, clock);
            string error = null;
            flow.ConversionFailed += delegate (string message) { error = message; };

            flow.Capture(Facts());
            flow.Start();
            flow.SetCustomerUserId("short");
            Assert.AreEqual("playerId invalid", error);
            Assert.AreEqual(1, transport.Calls);

            clock.UnixMs += 999999;
            flow.Tick();
            Assert.AreEqual(1, transport.Calls);

            flow.SetCustomerUserId("0123456789abcdef");
            Assert.AreEqual(2, transport.Calls);
            Assert.IsTrue(flow.State.InstallSent);
        }

        [Test]
        public void UnauthorizedDoesNotStickOnTheNextLaunch()
        {
            var transport = new FakeTransport();
            transport.Enqueue(new TransportResponse { StatusCode = 401, Body = "unauthorized\n" });
            transport.Enqueue(Ok("ins3", "clk", "fingerprint"));
            var clock = new ManualClock();
            clock.UnixMs = 1000;
            var store = new MemoryInstallStateStore();
            var flow = NewFlow(transport, clock, store);
            string error = null;
            flow.ConversionFailed += delegate (string message) { error = message; };

            flow.Capture(Facts());
            flow.Start();
            flow.SetCustomerUserId("0123456789abcdef");
            Assert.AreEqual("unauthorized", error);
            Assert.IsFalse(flow.State.InstallSent);
            Assert.IsFalse(flow.State.PermanentlyFailed);

            clock.UnixMs += 999999;
            flow.Tick();
            Assert.AreEqual(1, transport.Calls);

            var next = NewFlow(transport, clock, store);
            next.Tick();
            Assert.AreEqual(2, transport.Calls);
            Assert.IsTrue(next.State.InstallSent);
        }

        [Test]
        public void UnknownServerErrorRetries()
        {
            var transport = new FakeTransport();
            transport.Enqueue(Json(200, "{\"ok\":false,\"error\":{\"code\":\"unknown\",\"message\":\"unknown error\"}}"));
            transport.Enqueue(Ok("ins4", "", "none"));
            var clock = new ManualClock();
            clock.UnixMs = 1000;
            var flow = NewFlow(transport, clock);
            flow.Capture(Facts());
            flow.Start();
            flow.SetCustomerUserId("0123456789abcdef");
            Assert.AreEqual(1, transport.Calls);
            clock.UnixMs += RetrySchedule.DelayMs(1);
            flow.Tick();
            Assert.AreEqual(2, transport.Calls);
            Assert.IsTrue(flow.State.InstallSent);
        }

        [Test]
        public void LateReferrerIsSentWhenItArrivesBeforeUpload()
        {
            var transport = new FakeTransport();
            transport.Enqueue(Ok("ins", "clk", "referrer"));
            var flow = NewFlow(transport, new ManualClock());
            DeviceFacts facts = Facts();
            facts.Referrer = "";
            facts.ReferrerIsDeferred = false;
            flow.Capture(facts);
            flow.UpdateReferrer("adtrack_click=late", true);
            flow.Start();
            flow.SetCustomerUserId("0123456789abcdef");

            Assert.That(transport.Bodies[0], Does.Contain("\"referrer\":\"adtrack_click=late\""));
            Assert.IsTrue(flow.LatestDeepLink.IsDeferred);
            Assert.AreEqual("late", flow.LatestDeepLink.ClickId);
        }

        [Test]
        public void LateMetaReferrersAreSentAndPlayGclidIsNotADeeplinkGclid()
        {
            var transport = new FakeTransport();
            transport.Enqueue(Ok("ins", "", "meta_referrer"));
            var flow = NewFlow(transport, new ManualClock());
            DeviceFacts facts = Facts();
            facts.Referrer = "gclid=play-1&utm_campaign=c";
            flow.Capture(facts);
            flow.UpdateMetaReferrers(new List<MetaReferrerRow>
            {
                new MetaReferrerRow { Source = "instagram", InstallReferrer = "{\"a\":1}", IsClickThrough = true, ActualTimestamp = 1700000000 }
            });
            flow.Start();
            flow.SetCustomerUserId("0123456789abcdef");

            string body = transport.Bodies[0];
            Assert.That(body, Does.Contain("\"gclid\":\"\""));
            Assert.That(body, Does.Contain("\"metaInstallReferrers\":[{\"source\":\"instagram\",\"installReferrer\":\"{\\\"a\\\":1}\",\"isClickThrough\":true,\"actualTimestamp\":1700000000}]"));
        }

        [Test]
        public void SteamIdSetsPlatformAndDevice()
        {
            var transport = new FakeTransport();
            transport.Enqueue(Ok("ins5", "", "none"));
            var flow = NewFlow(transport, new ManualClock { UnixMs = 10 });
            flow.SetSteamId("steam-99");
            flow.Start();
            flow.SetCustomerUserId("0123456789abcdef");
            flow.Capture(Facts());
            Assert.That(transport.Bodies[0], Does.Contain("\"platform\":\"steam\""));
            Assert.That(transport.Bodies[0], Does.Contain("\"deviceId\":\"steam-99\""));
        }

        [Test]
        public void SendEventWaitsForThePlayerThenSendsOnce()
        {
            var transport = new FakeTransport();
            transport.Enqueue(Ok("ins", "", "none"));
            transport.Enqueue(Json(500, "{}"));
            transport.Enqueue(Json(200, "{\"ok\":true,\"result\":{\"id\":\"evt1\",\"inserted\":true}}"));
            var clock = new ManualClock();
            var flow = NewFlow(transport, clock);
            flow.LogEvent("af_purchase", new Dictionary<string, string> { { "af_revenue", "4.99" }, { "af_currency", "THB" } });
            Assert.AreEqual(0, transport.Calls);

            flow.Capture(Facts());
            flow.Start();
            flow.SetCustomerUserId("0123456789abcdef");
            Assert.AreEqual(2, transport.Calls);
            Assert.AreEqual(ArpcClient.InstallRoute, transport.Routes[0]);
            Assert.AreEqual(ArpcClient.EventRoute, transport.Routes[1]);
            Assert.That(transport.Bodies[1], Does.Contain("\"name\":\"af_purchase\""));
            Assert.That(transport.Bodies[1], Does.Contain("\"af_revenue\":\"4.99\""));
            Assert.That(transport.Bodies[1], Does.Not.Contain("revenue.ingest"));

            string eventId = EventId(transport.Bodies[1]);
            clock.UnixMs += 1000;
            flow.Tick();
            Assert.AreEqual(3, transport.Calls);
            Assert.That(transport.Bodies[2], Does.Contain(eventId));
            flow.Tick();
            Assert.AreEqual(3, transport.Calls);
        }

        static string EventId(string json)
        {
            int marker = json.IndexOf("\"clientEventId\":\"", StringComparison.Ordinal);
            Assert.Greater(marker, 0);
            int start = marker + "\"clientEventId\":\"".Length;
            int end = json.IndexOf('"', start);
            return json.Substring(start, end - start);
        }

        [Test]
        public void StopBlocksUntilResume()
        {
            var transport = new FakeTransport();
            transport.Enqueue(Ok("ins6", "", "none"));
            var flow = NewFlow(transport, new ManualClock { UnixMs = 10 });
            flow.Stop(true);
            flow.Capture(Facts());
            flow.SetCustomerUserId("0123456789abcdef");
            flow.Tick();
            Assert.AreEqual(0, transport.Calls);

            flow.Stop(false);
            Assert.AreEqual(1, transport.Calls);
            Assert.IsTrue(flow.State.InstallSent);
        }

        [Test]
        public void IosSendsIdfvAndTokenOtherPlatformsDoNot()
        {
            var transport = new FakeTransport();
            transport.Enqueue(Ok("ins", "", "none"));
            var flow = NewFlow(transport, new ManualClock());
            DeviceFacts facts = Facts();
            facts.Platform = "ios";
            facts.Referrer = "";
            facts.ReferrerIsDeferred = false;
            facts.Idfv = "ABCDEF01-2345-6789-ABCD-EF0123456789";
            facts.AdServicesToken = "tok";
            flow.Capture(facts);
            flow.Start();
            flow.SetCustomerUserId("0123456789abcdef");
            Assert.That(transport.Bodies[0], Does.Contain("\"idfv\":\"ABCDEF01-2345-6789-ABCD-EF0123456789\""));
            Assert.That(transport.Bodies[0], Does.Contain("\"adServicesToken\":\"tok\""));

            var android = new FakeTransport();
            android.Enqueue(Ok("ins2", "", "none"));
            var other = NewFlow(android, new ManualClock());
            DeviceFacts a = Facts();
            a.Idfv = "ABCDEF01-2345-6789-ABCD-EF0123456789";
            a.AdServicesToken = "tok";
            other.Capture(a);
            other.Start();
            other.SetCustomerUserId("0123456789abcdef");
            Assert.That(android.Bodies[0], Does.Not.Contain("idfv"));
            Assert.That(android.Bodies[0], Does.Not.Contain("adServicesToken"));
        }

        [Test]
        public void SkanPlanPicksMappedHigherValues()
        {
            var map = new Dictionary<string, SkanValue>
            {
                { SkanPlan.FirstLaunch, new SkanValue { Fine = 1, Coarse = "LOW" } },
                { "tutorial_done", new SkanValue { Fine = 5, Coarse = "medium" } },
                { "purchase", new SkanValue { Fine = 20, Coarse = "high", LockWindow = true } },
                { "bad", new SkanValue { Fine = 64 } }
            };

            SkanValue first = SkanPlan.Pick(map, SkanPlan.FirstLaunch, 30);
            Assert.AreEqual(1, first.Fine);
            Assert.AreEqual("low", first.Coarse);
            Assert.AreEqual(5, SkanPlan.Pick(map, "tutorial_done", 1).Fine);
            Assert.IsNull(SkanPlan.Pick(map, "tutorial_done", 5));
            SkanValue buy = SkanPlan.Pick(map, "purchase", 5);
            Assert.AreEqual("high", buy.Coarse);
            Assert.IsTrue(buy.LockWindow);
            Assert.IsNull(SkanPlan.Pick(map, "bad", -1));
            Assert.IsNull(SkanPlan.Pick(map, "unknown", -1));
            Assert.IsNull(SkanPlan.Pick(null, "purchase", -1));
        }

        [Test]
        public void StateRoundTripKeepsReferrer()
        {
            var state = new InstallState();
            state.PlayerId = "0123456789abcdef";
            state.Referrer = "quote\"here";
            state.InstallSent = true;
            state.MatchType = "fingerprint";
            state.NextAttemptUnixMs = 42;
            state.AdsetId = "set-1";
            state.ViewThrough = true;
            state.MetaReferrers.Add(new MetaReferrerRow { Source = "facebook", InstallReferrer = "enc", ActualTimestamp = 7 });
            state.Idfv = "IDFV-1";
            state.AdServicesToken = "tok";
            InstallState copy = InstallState.Deserialize(state.Serialize());
            Assert.AreEqual("quote\"here", copy.Referrer);
            Assert.IsTrue(copy.InstallSent);
            Assert.AreEqual("fingerprint", copy.MatchType);
            Assert.AreEqual(42, copy.NextAttemptUnixMs);
            Assert.AreEqual("set-1", copy.AdsetId);
            Assert.IsTrue(copy.ViewThrough);
            Assert.AreEqual(1, copy.MetaReferrers.Count);
            Assert.AreEqual("enc", copy.MetaReferrers[0].InstallReferrer);
            Assert.AreEqual(7, copy.MetaReferrers[0].ActualTimestamp);
            Assert.AreEqual("IDFV-1", copy.Idfv);
            Assert.AreEqual("tok", copy.AdServicesToken);
        }

        static InstallCoordinator NewFlow(FakeTransport transport, ManualClock clock, MemoryInstallStateStore store)
        {
            return new InstallCoordinator(store, transport, clock, null);
        }

        static InstallCoordinator NewFlow(FakeTransport transport, ManualClock clock)
        {
            return NewFlow(transport, clock, new MemoryInstallStateStore());
        }

        static DeviceFacts Facts()
        {
            return new DeviceFacts
            {
                Platform = "android",
                DeviceId = "device-1",
                AppVersion = "1.2.3",
                UserAgent = "AdTrack/0.1.0",
                AcceptLanguage = "th",
                Timezone = "Asia/Bangkok",
                Screen = "1080x2400",
                Referrer = "utm_source=meta&adtrack_click=abc",
                ReferrerIsDeferred = true
            };
        }

        static TransportResponse Ok(string id, string clickId, string matchType)
        {
            return Json(200, "{\"ok\":true,\"result\":{\"id\":\"" + id + "\",\"clickId\":\"" + clickId + "\",\"matchType\":\"" + matchType + "\"}}");
        }

        static TransportResponse Json(int status, string body)
        {
            return new TransportResponse { StatusCode = status, Body = body };
        }
    }

    sealed class ManualClock : IClock
    {
        public long UnixMs { get; set; }
    }

    sealed class FakeTransport : ITransport
    {
        readonly Queue<TransportResponse> _responses = new Queue<TransportResponse>();
        public readonly List<string> Bodies = new List<string>();
        public readonly List<string> Routes = new List<string>();
        public int Calls;

        public void Enqueue(TransportResponse response)
        {
            _responses.Enqueue(response);
        }

        public bool TryPost(string route, string json, System.Action<TransportResponse> onDone)
        {
            Calls++;
            Routes.Add(route);
            Bodies.Add(json);
            TransportResponse response = _responses.Count > 0
                ? _responses.Dequeue()
                : new TransportResponse { NetworkError = true };
            onDone(response);
            return true;
        }
    }
}
