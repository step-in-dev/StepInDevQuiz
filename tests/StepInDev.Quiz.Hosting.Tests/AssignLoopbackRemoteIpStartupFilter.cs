using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace StepInDev.Quiz.Hosting.Tests;

/// <summary>
/// TestServer leaves <see cref="ConnectionInfo.RemoteIpAddress"/> null; assign loopback
/// so classroom IP capture can be exercised end to end.
/// </summary>
internal sealed class AssignLoopbackRemoteIpStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.Use(async (context, continuation) =>
            {
                if (context.Request.Headers.TryGetValue("X-StepInDev-Test-Client-Ip", out var header)
                    && IPAddress.TryParse(header.ToString(), out var parsed))
                {
                    context.Connection.RemoteIpAddress = parsed;
                }
                else
                {
                    context.Connection.RemoteIpAddress ??= IPAddress.Loopback;
                }

                await continuation();
            });
            next(app);
        };
    }
}
