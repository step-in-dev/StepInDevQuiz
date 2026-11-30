using System.Globalization;
using Microsoft.AspNetCore.Hosting;

namespace StepInDev.Quiz.Hosting.Endpoints;

internal static class PlayerAssetVersion
{
    public static string Read(IWebHostEnvironment environment)
    {
        var path = Path.Combine(environment.ContentRootPath, "wwwroot", "player.iife.js");
        return File.Exists(path)
            ? File.GetLastWriteTimeUtc(path).Ticks.ToString(CultureInfo.InvariantCulture)
            : "0";
    }
}
