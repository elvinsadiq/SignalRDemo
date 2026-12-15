using BlazorServer.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace SignalRApp.IntegrationTests.Infrastructure;

public sealed class RealtimeWebAppFactory : WebApplicationFactory<BlazorServer.Program>
{
    private readonly RealtimeOptions? _realtimeOptions;

    public RealtimeWebAppFactory(RealtimeOptions? realtimeOptions = null)
    {
        _realtimeOptions = realtimeOptions;
    }

    public HubConnection CreateHubConnection(string hubRoute)
    {
        TestServer server = Server;
        var hubUri = new Uri(server.BaseAddress, hubRoute);

        return new HubConnectionBuilder()
            .WithUrl(hubUri, options =>
            {
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
                options.WebSocketFactory = async (context, cancellationToken) =>
                {
                    WebSocketClient socketClient = server.CreateWebSocketClient();
                    return await socketClient.ConnectAsync(context.Uri, cancellationToken);
                };
            })
            .Build();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        if (_realtimeOptions is not null)
        {
            builder.ConfigureServices(services =>
                services.AddSingleton<IOptions<RealtimeOptions>>(Options.Create(_realtimeOptions)));
        }
    }
}
