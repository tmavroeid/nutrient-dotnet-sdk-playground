using NutrientNetSdkPlayground.Sdk;

namespace NutrientNetSdkPlayground.Tests;

public class SettingsTests
{
    [Fact]
    public void Trial_mode_is_default_when_unset()
    {
        Environment.SetEnvironmentVariable("NUTRIENT_LICENSE_KEY", null);
        var settings = Settings.Load();
        Assert.True(settings.TrialMode);
        Assert.Equal(string.Empty, settings.LicenseKey);
    }

    [Fact]
    public void Trial_mode_is_true_when_empty()
    {
        Environment.SetEnvironmentVariable("NUTRIENT_LICENSE_KEY", "");
        var settings = Settings.Load();
        Assert.True(settings.TrialMode);
    }

    [Fact]
    public void Real_key_disables_trial_mode()
    {
        Environment.SetEnvironmentVariable("NUTRIENT_LICENSE_KEY", "live_key_123");
        try
        {
            var settings = Settings.Load();
            Assert.False(settings.TrialMode);
            Assert.Equal("live_key_123", settings.LicenseKey);
        }
        finally
        {
            Environment.SetEnvironmentVariable("NUTRIENT_LICENSE_KEY", "");
        }
    }
}
