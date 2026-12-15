using Microsoft.AspNetCore.ResponseCompression;
using BlazorServer.Hubs;
using BlazorServer.Options;
using BlazorServer.Services;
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

            builder.Services.Configure<RealtimeOptions>(
                builder.Configuration.GetSection(RealtimeOptions.SectionName));
            builder.Services.AddSingleton<ICounterStateStore, InMemoryCounterStateStore>();
            builder.Services.AddSingleton<IMessageHistoryStore, BoundedMessageHistoryStore>();
            builder.Services.AddSingleton<IPresenceTracker, InMemoryPresenceTracker>();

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

            app.MapBlazorHub();
            app.MapHub<ChatHub>(HubRoutes.Chat);
            app.MapHub<CounterHub>(HubRoutes.Counter);
            app.MapFallbackToPage("/_Host");

            app.Run();
        }
    }
}