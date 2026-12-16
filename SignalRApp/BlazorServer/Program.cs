using System.Text.Json;
using BlazorServer.Hubs;
using BlazorServer.Options;
using BlazorServer.Services;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.SignalR;
using SignalRApp.Contracts;

namespace BlazorServer
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddRazorPages();
            builder.Services.AddServerSideBlazor();
            builder.Services.AddHealthChecks();

            builder.Services.Configure<RealtimeOptions>(
                builder.Configuration.GetSection(RealtimeOptions.SectionName));
            builder.Services.AddSingleton(TimeProvider.System);
            builder.Services.AddSingleton<ICounterStateStore, InMemoryCounterStateStore>();
            builder.Services.AddSingleton<IMessageHistoryStore, BoundedMessageHistoryStore>();
            builder.Services.AddSingleton<IPresenceTracker, InMemoryPresenceTracker>();
            builder.Services.AddSingleton<IHubRateLimiter, SlidingWindowHubRateLimiter>();
            builder.Services.AddSingleton<SlidingWindowRateLimitFilter>();

            int shutdownTimeoutSeconds = builder.Configuration.GetValue<int?>(
                $"{RealtimeOptions.SectionName}:ShutdownTimeoutSeconds") ?? 15;
            if (shutdownTimeoutSeconds > 0)
            {
                builder.Services.Configure<HostOptions>(opts =>
                    opts.ShutdownTimeout = TimeSpan.FromSeconds(shutdownTimeoutSeconds));
            }

            // Scope rate limiting to public hubs so internal Blazor Server circuits are never throttled.
            builder.Services.AddSignalR()
                .AddHubOptions<ChatHub>(options => options.AddFilter<SlidingWindowRateLimitFilter>())
                .AddHubOptions<CounterHub>(options => options.AddFilter<SlidingWindowRateLimitFilter>());

            builder.Services.AddResponseCompression(opts =>
            {
                opts.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(
                    new[] { "application/octet-stream" });
            });

            var app = builder.Build();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();

            app.UseStaticFiles();

            app.UseRouting();

            app.MapHealthChecks("/healthz", new HealthCheckOptions
            {
                ResponseWriter = (context, report) =>
                {
                    context.Response.ContentType = "application/json; charset=utf-8";
                    return JsonSerializer.SerializeAsync(
                        context.Response.Body,
                        new { status = report.Status.ToString() },
                        cancellationToken: context.RequestAborted);
                }
            });

            app.MapBlazorHub();
            app.MapHub<ChatHub>(HubRoutes.Chat);
            app.MapHub<CounterHub>(HubRoutes.Counter);
            app.MapFallbackToPage("/_Host");

            app.Run();
        }
    }
}