using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace StepInDev.Quiz.Hosting.Tests;

internal sealed class AssignRemoteIpStartupFilter : IStartupFilter
{
    private readonly IPAddress _address;

    public AssignRemoteIpStartupFilter(IPAddress address)
    {
        _address = address;
    }

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.Use(async (context, continuation) =>
            {
                context.Connection.RemoteIpAddress ??= _address;
                await continuation();
            });
            next(app);
        };
    }
}
