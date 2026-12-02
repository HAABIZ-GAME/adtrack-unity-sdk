using AppsFlyerSDK;
using NUnit.Framework;

public sealed class AppsFlyerSignatureTests
{
    [Test]
    public void UsedConstantsMatchTheGame()
    {
        Assert.AreEqual("af_complete_registration", AFInAppEvents.COMPLETE_REGISTRATION);
        Assert.AreEqual("af_login", AFInAppEvents.LOGIN);
        Assert.AreEqual("af_tutorial_completion", AFInAppEvents.TUTORIAL_COMPLETION);
        Assert.AreEqual("af_purchase", AFInAppEvents.PURCHASE);
        Assert.AreEqual("af_success", AFInAppEvents.SUCCESS);
        Assert.AreEqual("af_revenue", AFInAppEvents.REVENUE);
        Assert.AreEqual("af_currency", AFInAppEvents.CURRENCY);
        Assert.AreEqual("af_content_id", AFInAppEvents.CONTENT_ID);
        Assert.AreEqual("af_quantity", AFInAppEvents.QUANTITY);
        Assert.AreEqual("af_order_id", AFInAppEvents.ORDER_ID);
        Assert.AreEqual("af_registration_method", AFInAppEvents.REGISTRATION_METHOD);
        Assert.AreEqual(AFInAppEvents.REGISTRATION_METHOD, AFInAppEvents.REGSITRATION_METHOD);
    }

    [Test]
    public void AppsFlyerKeepsTheGameFacingSignatures()
    {
        var t = typeof(AppsFlyer);
        Assert.AreEqual("AppsFlyerSDK", t.Namespace);
        Assert.IsTrue(typeof(UnityEngine.MonoBehaviour).IsAssignableFrom(t));
        Assert.IsNotNull(t.GetMethod("setIsDebug", new[] { typeof(bool) }));
        Assert.IsNotNull(t.GetMethod("initSDK", new[] { typeof(string), typeof(string) }));
        Assert.IsNotNull(t.GetMethod("initSDK", new[] { typeof(string), typeof(string), typeof(UnityEngine.MonoBehaviour) }));
        Assert.IsNotNull(t.GetMethod("startSDK", System.Type.EmptyTypes));
        Assert.IsNotNull(t.GetMethod("setCustomerUserId", new[] { typeof(string) }));
        Assert.IsNotNull(t.GetMethod("sendEvent", new[] { typeof(string), typeof(System.Collections.Generic.Dictionary<string, string>) }));
        Assert.IsNotNull(t.GetMethod("AFLog", new[] { typeof(string), typeof(string) }));
        Assert.IsNotNull(t.GetMethod("SetHost", new[] { typeof(string) }));
        Assert.IsTrue(typeof(IAppsFlyerConversionData).IsInterface);
    }

    [Test]
    public void UnusedMethodsAreSafe()
    {
        AppsFlyer.waitForATTUserAuthorizationWithTimeoutInterval(60);
        AppsFlyer.stopSDK(true);
        AppsFlyer.setConsentData(null);
        Assert.AreEqual("", AppsFlyer.getAppsFlyerId());
    }
}
