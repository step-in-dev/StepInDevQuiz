using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StepInDev.Quiz.Desktop.Hosting;

namespace StepInDev.Quiz.Desktop.Tests.Hosting;

[TestFixture]
public sealed class DesktopReviewServerTests
{
    [Test]
    public async Task EnsureStartedAsync_RetriesAfterFailedStart()
    {
        var attempts = 0;
        await using var server = new DesktopReviewServer(
            [],
            () =>
            {
                attempts++;
                if (attempts == 1)
                {
                    return Task.FromException(new InvalidOperationException("bind failed"));
                }

                return Task.CompletedTask;
            });

        var first = Assert.ThrowsAsync<InvalidOperationException>(() => server.EnsureStartedAsync());
        Assert.That(first!.Message, Is.EqualTo("bind failed"));

        Assert.DoesNotThrowAsync(() => server.EnsureStartedAsync());
        Assert.That(attempts, Is.EqualTo(2));
    }

    [Test]
    public async Task EnsureStartedAsync_DisposesHostWhenStartAsyncThrows()
    {
        var occupied = new TcpListener(IPAddress.Loopback, 0);
        occupied.Start();
        WebApplication? firstHost = null;
        var attempts = 0;
        try
        {
            var occupiedPort = ((IPEndPoint)occupied.LocalEndpoint).Port;
            await using var server = new DesktopReviewServer(
                [],
                startCoreOverride: null,
                createHost: _ =>
                {
                    attempts++;
                    var builder = WebApplication.CreateBuilder();
                    builder.Logging.SetMinimumLevel(LogLevel.Warning);
                    builder.WebHost.ConfigureKestrel(options =>
                        options.Listen(IPAddress.Loopback, attempts == 1 ? occupiedPort : 0));
                    var host = builder.Build();
                    if (attempts == 1)
                    {
                        firstHost = host;
                    }

                    return host;
                });

            Assert.CatchAsync(() => server.EnsureStartedAsync());
            Assert.DoesNotThrowAsync(() => server.EnsureStartedAsync());
            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(server.IsRunning, Is.True);
            Assert.Throws<ObjectDisposedException>(
                () => firstHost!.Services.GetRequiredService<IHostApplicationLifetime>());
        }
        finally
        {
            occupied.Stop();
        }
    }
}
