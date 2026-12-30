using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Diagramma.Tests.AspNetCore;

/// <summary>An app in this process, asked over HTTP without a port.</summary>
internal static class Server {
    internal static async Task Ask(Action<WebApplication> map, Func<HttpClient, Task> ask, Action<IServiceCollection>? add = null) {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        add?.Invoke(builder.Services);
        await using WebApplication app = builder.Build();
        map(app);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await app.StartAsync(stop.Token);
        using HttpClient client = app.GetTestClient();
        client.Timeout = TimeSpan.FromSeconds(30);
        await ask(client);
        await app.StopAsync(stop.Token);
    }
}
