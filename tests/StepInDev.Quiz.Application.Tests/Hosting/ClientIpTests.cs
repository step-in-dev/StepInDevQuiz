using System.Net;
using Microsoft.AspNetCore.Http;
using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Application.Tests.Hosting;

public sealed class ClientIpTests
{
    [Test]
    public void From_NullContext_ReturnsNull()
    {
        Assert.That(ClientIp.From(null), Is.Null);
    }

    [Test]
    public void From_MissingRemoteAddress_ReturnsNull()
    {
        var context = new DefaultHttpContext();

        Assert.That(ClientIp.From(context), Is.Null);
    }

    [Test]
    public void From_IPv4_ReturnsAddressString()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("192.168.1.42");

        Assert.That(ClientIp.From(context), Is.EqualTo("192.168.1.42"));
    }

    [Test]
    public void From_IPv4MappedToIPv6_ReturnsIPv4String()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("::ffff:10.0.0.7");

        Assert.That(ClientIp.From(context), Is.EqualTo("10.0.0.7"));
    }

    [Test]
    public void From_ScopedIPv6_DropsScopeId()
    {
        var context = new DefaultHttpContext();
        var scoped = IPAddress.Parse("fe80::1");
        scoped.ScopeId = 12;
        context.Connection.RemoteIpAddress = scoped;

        var text = ClientIp.From(context);
        Assert.That(text, Is.EqualTo("fe80::1"));
        Assert.That(text, Does.Not.Contain('%'));
        Assert.That(text!.Length, Is.LessThanOrEqualTo(45));
    }

    [Test]
    public void From_GlobalIPv6_ReturnsAddressString()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("2001:db8::1");

        Assert.That(ClientIp.From(context), Is.EqualTo("2001:db8::1"));
    }
}
