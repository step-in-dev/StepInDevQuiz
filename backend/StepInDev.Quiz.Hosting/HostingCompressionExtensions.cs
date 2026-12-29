using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Net.Http.Headers;

namespace StepInDev.Quiz.Hosting;

internal static class HostingCompressionExtensions
{
    private const string GzipExtension = ".gz";
    private const string GzipEncoding = "gzip";
    private const string HasPrecompressedKey = "StepInDev.Quiz.HasPrecompressed";
    private const string ServedGzipKey = "StepInDev.Quiz.ServedGzip";
    private const string ImmutableCacheControl = "public, max-age=31536000, immutable";
    private const string RevalidateCacheControl = "no-cache";

    public static IServiceCollection AddHostedResponseCompression(this IServiceCollection services)
    {
        services.AddResponseCompression(static options =>
        {
            options.Providers.Add<GzipCompressionProvider>();
        });
        services.Configure<GzipCompressionProviderOptions>(static options =>
        {
            options.Level = CompressionLevel.Fastest;
        });
        return services;
    }

    public static WebApplication UseHostedStaticAssets(this WebApplication app, bool useDefaultFiles)
    {
        var wwwroot = Path.Combine(app.Environment.ContentRootPath, "wwwroot");
        if (!Directory.Exists(wwwroot))
        {
            return app;
        }

        if (useDefaultFiles)
        {
            app.UseDefaultFiles();
        }

        var fileProvider = app.Environment.WebRootFileProvider;
        var baseContentTypes = new FileExtensionContentTypeProvider();

        app.Use(async (context, next) =>
        {
            if (!IsGetOrHead(context.Request))
            {
                await next(context).ConfigureAwait(false);
                return;
            }

            var path = context.Request.Path.Value;
            if (string.IsNullOrEmpty(path))
            {
                await next(context).ConfigureAwait(false);
                return;
            }

            if (path.EndsWith(GzipExtension, StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            TrySelectPrecompressed(context, fileProvider, baseContentTypes, path);
            await next(context).ConfigureAwait(false);
        });

        var staticFileOptions = new StaticFileOptions
        {
            ContentTypeProvider = new PrecompressedContentTypeProvider(baseContentTypes),
            OnPrepareResponse = PrepareStaticFileResponse
        };
        app.UseStaticFiles(staticFileOptions);
        return app;
    }

    private static bool IsGetOrHead(HttpRequest request) =>
        HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method);

    private static void TrySelectPrecompressed(
        HttpContext context,
        IFileProvider fileProvider,
        FileExtensionContentTypeProvider baseContentTypes,
        string path)
    {
        var gzPath = path + GzipExtension;
        var gzInfo = fileProvider.GetFileInfo(gzPath);
        if (!gzInfo.Exists || gzInfo.IsDirectory)
        {
            return;
        }

        context.Items[HasPrecompressedKey] = true;
        if (AcceptsGzip(context.Request) && baseContentTypes.TryGetContentType(path, out _))
        {
            context.Items[ServedGzipKey] = true;
            context.Request.Path = gzPath;
        }
    }

    private static void PrepareStaticFileResponse(StaticFileResponseContext context)
    {
        var headers = context.Context.Response.Headers;
        headers.CacheControl = HasPositiveVersion(context.Context.Request.Query)
            ? ImmutableCacheControl
            : RevalidateCacheControl;

        if (context.Context.Items.ContainsKey(HasPrecompressedKey))
        {
            AppendVaryAcceptEncoding(headers);
        }

        if (context.Context.Items.ContainsKey(ServedGzipKey))
        {
            headers.ContentEncoding = GzipEncoding;
        }
    }

    private static bool HasPositiveVersion(IQueryCollection query)
    {
        if (!query.TryGetValue("v", out var version))
        {
            return false;
        }

        var text = version.ToString();
        return !string.IsNullOrWhiteSpace(text)
            && !string.Equals(text, "0", StringComparison.Ordinal);
    }

    private static void AppendVaryAcceptEncoding(IHeaderDictionary headers)
    {
        var existing = headers.GetCommaSeparatedValues(HeaderNames.Vary);
        if (existing.Any(static item => string.Equals(item, HeaderNames.AcceptEncoding, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        headers.AppendCommaSeparatedValues(HeaderNames.Vary, HeaderNames.AcceptEncoding);
    }

    private static bool AcceptsGzip(HttpRequest request)
    {
        var acceptEncoding = request.GetTypedHeaders().AcceptEncoding;
        if (acceptEncoding.Count == 0)
        {
            return false;
        }

        var wildcardAccepted = false;
        foreach (var encoding in acceptEncoding)
        {
            if (encoding.Value.Equals(GzipEncoding, StringComparison.OrdinalIgnoreCase))
            {
                return IsPositiveQuality(encoding.Quality);
            }

            if (encoding.Value.Equals("*", StringComparison.Ordinal))
            {
                wildcardAccepted = IsPositiveQuality(encoding.Quality);
            }
        }

        return wildcardAccepted;
    }

    private static bool IsPositiveQuality(double? quality) => quality is null or > 0;

    private sealed class PrecompressedContentTypeProvider(IContentTypeProvider inner) : IContentTypeProvider
    {
        public bool TryGetContentType(string subpath, [MaybeNullWhen(false)] out string contentType)
        {
            var lookupPath = subpath.EndsWith(GzipExtension, StringComparison.OrdinalIgnoreCase)
                ? subpath[..^GzipExtension.Length]
                : subpath;
            return inner.TryGetContentType(lookupPath, out contentType);
        }
    }
}
