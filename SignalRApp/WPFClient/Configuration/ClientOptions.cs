namespace WPFClient.Configuration;

public sealed record ClientOptions(Uri ServerBaseUri, string ClientName)
{
    private const string DefaultServerUrl = "https://localhost:7239";
    private const string DefaultClientName = "WPF Client";

    public static ClientOptions FromEnvironment()
    {
        string? rawUrl = Environment.GetEnvironmentVariable("SIGNALR_SERVER_URL")?.Trim();
        Uri baseUri = Uri.TryCreate(rawUrl, UriKind.Absolute, out Uri? parsed) &&
                      (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps)
            ? parsed
            : new Uri(DefaultServerUrl, UriKind.Absolute);

        string? rawName = Environment.GetEnvironmentVariable("SIGNALR_CLIENT_NAME")?.Trim();
        string clientName = string.IsNullOrWhiteSpace(rawName) ? DefaultClientName : rawName;

        return new ClientOptions(baseUri, clientName);
    }

    public Uri BuildHubUri(string hubRoute) => new(ServerBaseUri, hubRoute);
}
