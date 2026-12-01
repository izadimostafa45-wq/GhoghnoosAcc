using GhoghnoosAcc.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace GhoghnoosAcc.Tests;

public sealed class PlatformAdminAuthorizationTests
{
    [Fact]
    public void Production_RequiresExplicitlyConfiguredPlatformAdminEmail()
    {
        var configuration = new ConfigurationBuilder().Build();

        Assert.False(PlatformAdminAuthorization.IsConfiguredAdmin(
            PlatformAdminAuthorization.DefaultEmail, true, configuration, Environment("Production")));
    }

    [Fact]
    public void Development_AllowsDefaultEmailOnlyWhenConfirmed()
    {
        var configuration = new ConfigurationBuilder().Build();

        Assert.True(PlatformAdminAuthorization.IsConfiguredAdmin(
            PlatformAdminAuthorization.DefaultEmail, true, configuration, Environment("Development")));
        Assert.False(PlatformAdminAuthorization.IsConfiguredAdmin(
            PlatformAdminAuthorization.DefaultEmail, false, configuration, Environment("Development")));
    }

    [Fact]
    public void Production_AcceptsOnlyTheExplicitlyConfiguredConfirmedEmail()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PlatformAdmin:Email"] = "admin@example.com"
            })
            .Build();
        var environment = Environment("Production");

        Assert.True(PlatformAdminAuthorization.IsConfiguredAdmin(
            "ADMIN@example.com", true, configuration, environment));
        Assert.False(PlatformAdminAuthorization.IsConfiguredAdmin(
            "admin@example.com", false, configuration, environment));
        Assert.False(PlatformAdminAuthorization.IsConfiguredAdmin(
            PlatformAdminAuthorization.DefaultEmail, true, configuration, environment));
    }

    private static IHostEnvironment Environment(string environmentName) => new TestHostEnvironment
    {
        EnvironmentName = environmentName,
        ApplicationName = "GhoghnoosAcc.Tests",
        ContentRootPath = AppContext.BaseDirectory,
        ContentRootFileProvider = new NullFileProvider()
    };

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = string.Empty;
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
