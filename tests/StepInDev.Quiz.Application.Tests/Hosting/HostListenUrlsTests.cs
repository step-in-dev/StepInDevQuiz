using System.Net;
using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Application.Tests.Hosting;

[TestFixture]
public sealed class HostListenUrlsTests
{
    private static readonly string[] Ipv4Expected =
    [
        "http://192.168.1.10:38471/",
        "http://10.0.0.2:38471/"
    ];

    private static readonly string[] Ipv6Expected =
    [
        "http://[2001:db8::1]:8080/"
    ];

    private static readonly string[] MdnsExpected =
    [
        "http://teacher.local:38471/",
        "http://10.0.0.5:38471/"
    ];

    private static readonly string[] LoopbackExpected =
    [
        "http://127.0.0.1:38471/"
    ];

    private static readonly string[] MdnsOnlyExpected =
    [
        "http://box.local:9/"
    ];

    [Test]
    public void Build_FormatsIpv4AndReversesOrder()
    {
        var urls = HostListenUrls.Build(
            [IPAddress.Parse("10.0.0.2"), IPAddress.Parse("192.168.1.10")],
            mdnsHost: null,
            port: 38471);

        Assert.That(urls, Is.EqualTo(Ipv4Expected));
    }

    [Test]
    public void Build_BracketsIpv6()
    {
        var urls = HostListenUrls.Build(
            [IPAddress.Parse("2001:db8::1")],
            mdnsHost: null,
            port: 8080);

        Assert.That(urls, Is.EqualTo(Ipv6Expected));
    }

    [Test]
    public void Build_AppendsMdnsHostBeforeReverse()
    {
        var urls = HostListenUrls.Build(
            [IPAddress.Parse("10.0.0.5")],
            mdnsHost: "teacher.local",
            port: 38471);

        Assert.That(urls, Is.EqualTo(MdnsExpected));
    }

    [Test]
    public void Build_EmptyAddressesWithoutMdns_UsesLoopback()
    {
        var urls = HostListenUrls.Build([], mdnsHost: null, port: 38471);

        Assert.That(urls, Is.EqualTo(LoopbackExpected));
    }

    [Test]
    public void Build_EmptyAddressesWithMdns_UsesMdnsOnly()
    {
        var urls = HostListenUrls.Build([], mdnsHost: "box.local", port: 9);

        Assert.That(urls, Is.EqualTo(MdnsOnlyExpected));
    }
}
