using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Jellyfin.Plugin.PrivatePlayback.Services;

internal sealed class WebControlsStartupFilter : IStartupFilter
{
    internal const string Extension = """<script defer src="ConfigurationPage?name=PrivatePlayback.controls.js"></script>""";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        => app =>
        {
            app.Use(ServeIndexAsync);
            next(app);
        };

    internal static async Task ServeIndexAsync(HttpContext context, RequestDelegate next)
    {
        var request = context.Request;
        var path = request.Path.Value;
        if (!HttpMethods.IsGet(request.Method)
            || path is null
            || !(path.EndsWith("/web/index.html", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith("/web/", StringComparison.OrdinalIgnoreCase))
            || request.Headers.ContainsKey("Range"))
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        // Capture the standard static-file response, including Jellyfin's base URL handling.
        request.Headers.Remove("Accept-Encoding");
        request.Headers.Remove("If-None-Match");
        request.Headers.Remove("If-Modified-Since");
        var response = context.Response;
        var destination = response.Body;
        using var buffer = new MemoryStream();
        response.Body = buffer;
        try
        {
            await next(context).ConfigureAwait(false);
        }
        finally
        {
            response.Body = destination;
        }

        if (response.StatusCode == StatusCodes.Status200OK
            && response.ContentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true
            && !response.HasStarted
            && !response.Headers.ContainsKey("Content-Encoding"))
        {
            var html = Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            var position = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
            if (position >= 0 && !html.Contains(Extension, StringComparison.Ordinal))
            {
                response.Headers.Remove("ETag");
                response.Headers.Remove("Last-Modified");
                response.Headers.Remove("Accept-Ranges");
                response.Headers.CacheControl = "no-store";
                var content = Encoding.UTF8.GetBytes(html.Insert(position, Extension));
                response.ContentLength = content.Length;
                await destination.WriteAsync(content, context.RequestAborted).ConfigureAwait(false);
                return;
            }
        }

        buffer.Position = 0;
        await buffer.CopyToAsync(destination, context.RequestAborted).ConfigureAwait(false);
    }
}
