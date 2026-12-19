using System.Security.Claims;
using System.Text;
using Jellyfin.Plugin.PrivatePlayback.Api;
using Jellyfin.Plugin.PrivatePlayback.Policies;
using Jellyfin.Plugin.PrivatePlayback.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.PrivatePlayback.Tests;

public sealed class WebControlsTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void VisibilityFollowsAuthenticatedAccountAndEffectiveService(bool active, bool isPrivate, bool expected)
    {
        var user = Guid.NewGuid();
        var registry = new PolicyRegistry();
        registry.Publish(new Dictionary<Guid, PlaybackPolicy> { [user] = PlaybackPolicy.FullPrivate });
        var context = new DefaultHttpContext();
        var controller = new WebControlsController(registry, new EnforcementStatus(active, string.Empty, "12.4.0.0"))
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
        Assert.Equal(new PlaybackVisibility(false, false, false), controller.GetControls());
        var id = isPrivate ? user : Guid.NewGuid();
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("Jellyfin-UserId", id.ToString())]));
        Assert.Equal(new PlaybackVisibility(expected, expected, expected), controller.GetControls());
        registry.Publish(new Dictionary<Guid, PlaybackPolicy> { [id] = new PlaybackPolicy(false, true, true) });
        Assert.Equal(new PlaybackVisibility(false, active, false), controller.GetControls());
        registry.Publish(new Dictionary<Guid, PlaybackPolicy> { [id] = new PlaybackPolicy(true, false, true) });
        Assert.Equal(new PlaybackVisibility(active, false, false), controller.GetControls());
        registry.PublishSafeDefault();
        Assert.Equal(new PlaybackVisibility(false, false, false), controller.GetControls());
    }

    [Theory]
    [InlineData("/web/index.html", "GET", "text/html", 200, true)]
    [InlineData("/base/web/", "GET", "text/html", 200, true)]
    [InlineData("/web/index.html", "HEAD", "text/html", 200, false)]
    [InlineData("/web/index.html", "GET", "text/html", 404, false)]
    [InlineData("/web/index.html", "GET", "text/html", 206, false)]
    [InlineData("/web/index.html", "GET", "application/json", 200, false)]
    [InlineData("/Videos/movie/stream", "GET", "text/html", 200, false)]
    public async Task OnlySuccessfulWebIndexesReceiveTheExtension(string path, string method, string mime, int status, bool add)
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        using var output = new MemoryStream();
        var app = new ApplicationBuilder(provider);
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Request.Method = method;
        context.Response.Body = output;
        if (status == 206)
        {
            context.Request.Headers.Range = "bytes=0-64";
        }

        const string page = "<head><title>Película</title></head>";
        new WebControlsStartupFilter().Configure(builder => builder.Run(async ctx =>
        {
            ctx.Response.ContentType = mime;
            ctx.Response.StatusCode = status;
            ctx.Response.Headers.ETag = "old";
            await ctx.Response.Body.WriteAsync(Encoding.UTF8.GetBytes(page)).ConfigureAwait(true);
        }))(app);
        await app.Build()(context);
        var expected = add ? page.Replace("</head>", WebControlsStartupFilter.Extension + "</head>", StringComparison.Ordinal) : page;
        Assert.Equal(expected, Encoding.UTF8.GetString(output.ToArray()));
        Assert.Equal(!add, context.Response.Headers.ContainsKey("ETag"));
        Assert.Same(output, context.Response.Body);
        if (add)
        {
            Assert.Equal(output.Length, context.Response.ContentLength);
            Assert.Equal("no-store", context.Response.Headers.CacheControl.ToString());
        }
    }

    [Fact]
    public async Task RestoresTheResponseStreamWhenTheServerThrows()
    {
        using var output = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Request.Path = "/web/index.html";
        context.Request.Method = "GET";
        context.Response.Body = output;
        await Assert.ThrowsAsync<IOException>(() => WebControlsStartupFilter.ServeIndexAsync(context, _ => throw new IOException()));
        Assert.Same(output, context.Response.Body);
    }
}
