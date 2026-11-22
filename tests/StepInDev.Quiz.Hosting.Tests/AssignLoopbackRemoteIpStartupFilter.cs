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
                context.Connection.RemoteIpAddress ??= IPAddress.Loopback;
                await continuation();
            });
            next(app);
        };
    }
}
