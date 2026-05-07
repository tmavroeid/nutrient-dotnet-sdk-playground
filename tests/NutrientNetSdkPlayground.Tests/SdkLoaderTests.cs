using NutrientNetSdkPlayground.Sdk;

namespace NutrientNetSdkPlayground.Tests;

public class SdkLoaderTests
{
    [Fact]
    public void Status_reports_sdk_missing_without_nutrient_sdk()
    {
        // Without `Nutrient.Sdk` on the test classpath, SdkLoader should
        // gracefully report `sdk_installed: false` instead of throwing.
        var status = SdkLoader.Get().Status();
        Assert.True(status.ContainsKey("sdk_installed"));
        // We can't assert what the value is — depends on whether
        // Nutrient.Sdk is on the developer's machine. Either branch is
        // acceptable; the point is that calling Status() does not throw.
    }

    [Fact]
    public void Status_reports_trial_mode_when_no_license_key()
    {
        Environment.SetEnvironmentVariable("NUTRIENT_LICENSE_KEY", "");
        var status = SdkLoader.Get().Status();
        Assert.True((bool)status["trial_mode"]!);
        Assert.True((bool)status["watermark_on_output"]!);
    }
}
