using CryptoSignals.Core.Ranking;
using CryptoSignals.Core.Regime;
using CryptoSignals.Mcp;
using CryptoSignals.Mcp.MarketData;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

// MCP hosts launch the server from their own working directory, so load appsettings.json from next to the binary.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

// stdout carries the MCP protocol; every log line must go to stderr or it corrupts the stream.
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddValidatedOptions<ServerOptions>(ServerOptions.SectionName);
builder.Services.AddValidatedOptions<CoinbaseOptions>(CoinbaseOptions.SectionName);
builder.Services.AddValidatedOptions<FearGreedOptions>(FearGreedOptions.SectionName);
builder.Services.AddValidatedOptions<MarketDataOptions>(MarketDataOptions.SectionName);
builder.Services.AddValidatedOptions<ToolOptions>(ToolOptions.SectionName);
builder.Services.AddValidatedOptions<RankingWeights>($"{ServerOptions.SectionName}:Ranking");
builder.Services.AddValidatedOptions<RegimeSettings>($"{ServerOptions.SectionName}:Regime");

builder.Services.AddMemoryCache();
builder.Services.AddSourceClient<CoinbaseClient, CoinbaseOptions>();
builder.Services.AddSourceClient<FearGreedClient, FearGreedOptions>();
builder.Services.AddSingleton<MarketDataService>();

builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

await builder.Build().RunAsync();

internal static class ServiceCollectionExtensions
{
    /// <summary>Bind a config section and validate it at startup, so a bad value stops the server with a clear message.</summary>
    public static IServiceCollection AddValidatedOptions<T>(this IServiceCollection services, string section) where T : class
    {
        services.AddOptions<T>().BindConfiguration(section).ValidateDataAnnotations().ValidateOnStart();
        return services;
    }

    /// <summary>
    /// A typed HttpClient for one data source. The clients live inside a singleton for the life of the process, so
    /// instead of the factory's handler rotation, pooled connections are recycled to keep DNS changes visible.
    /// </summary>
    public static IServiceCollection AddSourceClient<TClient, TOptions>(this IServiceCollection services)
        where TClient : class where TOptions : HttpSourceOptions
    {
        services.AddHttpClient<TClient>((sp, client) =>
            {
                var http = sp.GetRequiredService<IOptions<TOptions>>().Value;
                client.BaseAddress = new Uri(http.BaseUrl);
                client.Timeout = TimeSpan.FromSeconds(http.TimeoutSeconds);
                client.DefaultRequestHeaders.UserAgent.ParseAdd(sp.GetRequiredService<IOptions<ServerOptions>>().Value.UserAgent);
            })
            .ConfigurePrimaryHttpMessageHandler(sp => new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(sp.GetRequiredService<IOptions<TOptions>>().Value.ConnectionLifetimeMinutes),
            })
            .SetHandlerLifetime(Timeout.InfiniteTimeSpan);
        return services;
    }
}
