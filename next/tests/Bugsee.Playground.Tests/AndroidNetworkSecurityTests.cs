using System.Xml.Linq;
using Xunit;

namespace Bugsee.Playground.Tests;

/// <summary>
/// Android cleartext is scoped like the iOS side (NSAllowsLocalNetworking): plain http only for the development-machine
/// hosts EndpointValidator lets through, never app-wide. A blanket usesCleartextTraffic would let a non-loopback http
/// endpoint (for example a raw advanced option) upload reports in clear text where iOS blocks it.
/// </summary>
public class AndroidNetworkSecurityTests
{
    private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

    private static string AndroidDir()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "Bugsee.Next.sln"))) d = d.Parent;
        var root = d?.FullName ?? throw new InvalidOperationException("next/ not found above " + AppContext.BaseDirectory);
        return Path.Combine(root, "samples", "Bugsee.Playground.Maui", "Platforms", "Android");
    }

    [Fact]
    public void The_manifest_does_not_allow_cleartext_for_every_host_and_points_at_the_network_security_config()
    {
        var application = XDocument.Load(Path.Combine(AndroidDir(), "AndroidManifest.xml")).Root!.Element("application")!;

        Assert.Null(application.Attribute(Android + "usesCleartextTraffic"));
        Assert.Equal("@xml/network_security_config", (string?)application.Attribute(Android + "networkSecurityConfig"));
    }

    [Fact]
    public void Cleartext_is_permitted_only_for_the_development_machine_hosts()
    {
        var path = Path.Combine(AndroidDir(), "Resources", "xml", "network_security_config.xml");
        Assert.True(File.Exists(path), path + " is missing");
        var config = XDocument.Load(path).Root!;

        Assert.Equal("false", (string?)config.Element("base-config")?.Attribute("cleartextTrafficPermitted"));
        var domainConfig = Assert.Single(config.Elements("domain-config"));
        Assert.Equal("true", (string?)domainConfig.Attribute("cleartextTrafficPermitted"));
        var domains = domainConfig.Elements("domain").ToList();
        Assert.All(domains, e => Assert.NotEqual("true", (string?)e.Attribute("includeSubdomains")));
        Assert.Equal(new[] { "10.0.2.2", "127.0.0.1", "localhost" }, domains.Select(e => e.Value.Trim()).OrderBy(v => v, StringComparer.Ordinal));
    }

    [Fact]
    public void The_cleartext_domains_equal_the_hosts_EndpointValidator_accepts_over_http()
    {
        // A host in only one of the two lists means Setup accepts an endpoint Android then blocks, or the reverse.
        var config = XDocument.Load(Path.Combine(AndroidDir(), "Resources", "xml", "network_security_config.xml")).Root!;
        var domains = config.Descendants("domain").Select(e => e.Value.Trim()).OrderBy(v => v, StringComparer.Ordinal).ToList();
        var allowed = Bugsee.Playground.Core.EndpointValidator.CleartextHosts.OrderBy(v => v, StringComparer.Ordinal).ToList();

        Assert.Equal(domains, allowed);
        foreach (var host in domains)
        {
            Assert.True(Bugsee.Playground.Core.EndpointValidator.Validate("http://" + host + ":8196").Ok, host);
        }
    }
}
