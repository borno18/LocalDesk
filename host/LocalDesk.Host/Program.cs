using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using LocalDesk.Host.Security;
using LocalDesk.Host.Server;
using LocalDesk.Host.Streaming;
using LocalDesk.Host.Tray;

namespace LocalDesk.Host;

public class Program
{
    public static async Task Main(string[] args)
    {
        Console.WriteLine("╔══════════════════════════════════════╗");
        Console.WriteLine("║         LocalDesk Host v0.1          ║");
        Console.WriteLine("║     LAN Remote Desktop for iPad      ║");
        Console.WriteLine("╚══════════════════════════════════════╝");
        Console.WriteLine();

        var pairingService = new PairingService();
        var sessionManager = new SessionManager(pairingService);

        // Discover LAN IP
        var lanIp = NetworkHelper.GetLanIPAddress();
        var port = 5443;
        var bindAddress = IPAddress.Any; // Bind to all interfaces for now

        Console.WriteLine($"  LAN IP:        {lanIp}");
        Console.WriteLine($"  Port:          {port}");
        Console.WriteLine($"  URL:           https://{lanIp}:{port}");
        Console.WriteLine($"  Pairing Code:  {pairingService.CurrentCode} (valid for 5 mins)");
        Console.WriteLine();

        var builder = WebApplication.CreateBuilder(args);

        // Configure Kestrel for HTTPS
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Listen(bindAddress, port, listenOptions =>
            {
                listenOptions.UseHttps();
            });
        });

        // Add services
        builder.Services.AddSingleton(pairingService);
        builder.Services.AddSingleton(sessionManager);
        builder.Services.AddSingleton<WebRtcManager>();

        // Configure CORS for development
        builder.Services.AddCors(options =>
        {
            options.AddDefaultPolicy(policy =>
            {
                policy.AllowAnyOrigin()
                      .AllowAnyMethod()
                      .AllowAnyHeader();
            });
        });

        // Suppress default logging noise
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
        builder.Logging.AddFilter("LocalDesk", LogLevel.Information);

        var app = builder.Build();

        app.UseCors();
        app.UseWebSockets(new WebSocketOptions
        {
            KeepAliveInterval = TimeSpan.FromSeconds(30)
        });

        // Security headers middleware
        app.Use(async (context, next) =>
        {
            context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
            context.Response.Headers.Append("X-Frame-Options", "DENY");
            context.Response.Headers.Append("Referrer-Policy", "no-referrer");
            await next();
        });

        // Determine web app dist path
        var distPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../web/dist"));
        if (!Directory.Exists(distPath))
        {
            distPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "web/dist"));
        }

        if (Directory.Exists(distPath))
        {
            var fileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(distPath);
            app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = fileProvider });
            app.UseStaticFiles(new StaticFileOptions { FileProvider = fileProvider });
            Console.WriteLine($"  [StaticFiles] Serving web UI from {distPath}");
        }

        // Dedicated fallback endpoint for raw M0 test page
        app.MapGet("/m0", () => Results.Content(TestPage.Html, "text/html"));

        // Serve root fallback if dist is missing
        if (!Directory.Exists(distPath) || !File.Exists(Path.Combine(distPath, "index.html")))
        {
            app.MapGet("/", () => Results.Content(TestPage.Html, "text/html"));
        }

        // WebSocket signaling endpoint
        app.Map("/signal", async (
            HttpContext context,
            WebRtcManager rtcManager,
            PairingService pService,
            SessionManager sManager) =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync("WebSocket connection required");
                return;
            }

            var ws = await context.WebSockets.AcceptWebSocketAsync();
            var clientId = Guid.NewGuid().ToString("N")[..8];

            Console.WriteLine($"  [Signal] Client {clientId} connected");

            try
            {
                await SignalingHandler.HandleConnection(ws, clientId, rtcManager, pService, sManager);
            }
            catch (WebSocketException)
            {
                Console.WriteLine($"  [Signal] Client {clientId} disconnected (WebSocket closed)");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  [Signal] Client {clientId} error: {ex.Message}");
            }
            finally
            {
                sManager.EndSession(clientId);
                rtcManager.RemoveSession(clientId);
                Console.WriteLine($"  [Signal] Client {clientId} cleaned up");
            }
        });

        // Displays endpoint
        app.MapGet("/api/displays", () => Results.Json(LocalDesk.Host.Capture.DisplayManager.GetDisplays()));

        // Active pairing code endpoint (for tray UI)
        app.MapGet("/api/pairing/code", (PairingService pService) => Results.Json(new
        {
            code = pService.CurrentCode,
            devices = pService.ApprovedDeviceCount
        }));

        // Dynamic performance and display controls
        app.MapPost("/api/settings/profile", (WebRtcManager rtc, ProfileRequest req) =>
        {
            rtc.SetProfile(req.Profile);
            return Results.Ok(new { status = "ok", profile = req.Profile });
        });

        app.MapPost("/api/settings/display", (WebRtcManager rtc, DisplayRequest req) =>
        {
            rtc.SwitchDisplay(req.DisplayIndex);
            return Results.Ok(new { status = "ok", displayIndex = req.DisplayIndex });
        });

        app.MapPost("/api/settings/audio/mute", (WebRtcManager rtc, AudioMuteRequest req) =>
        {
            rtc.Audio.IsMuted = req.Muted;
            return Results.Ok(new { status = "ok", muted = rtc.Audio.IsMuted });
        });

        // Device session revocation endpoint
        app.MapPost("/api/pairing/revoke", (SessionManager sManager, RevokeRequest req) =>
        {
            sManager.RevokeDevice(req.Token);
            return Results.Ok(new { status = "revoked" });
        });

        // Health check endpoint
        app.MapGet("/health", (PairingService pService, SessionManager sManager) => Results.Json(new
        {
            status = "ok",
            version = "0.1.0",
            milestone = "M6",
            lanIp = lanIp,
            activeSessions = sManager.ActiveSessionCount,
            approvedDevices = pService.ApprovedDeviceCount,
            uptime = Environment.TickCount64 / 1000
        }));

        // Start system tray application
        var rtcService = app.Services.GetRequiredService<WebRtcManager>();
        sessionManager.OnSessionRevoked += (cid) => rtcService.RemoveSession(cid);

        var trayApp = new TrayApplication(pairingService, sessionManager, rtcService, lanIp, port);
        trayApp.Start();

        Console.WriteLine("  [Server] Starting...");
        Console.WriteLine($"  [Server] Open https://{lanIp}:{port} in a browser");
        Console.WriteLine($"  [Server] Accept the certificate warning for initial testing");
        Console.WriteLine();
        Console.WriteLine("  Press Ctrl+C to stop.");
        Console.WriteLine();

        await app.RunAsync();
    }
}

public record ProfileRequest(string Profile);
public record DisplayRequest(int DisplayIndex);
public record AudioMuteRequest(bool Muted);
public record RevokeRequest(string Token);

/// <summary>
/// Utility for finding LAN IP addresses.
/// </summary>
public static class NetworkHelper
{
    public static string GetLanIPAddress()
    {
        try
        {
            // Find the first active non-loopback IPv4 address
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up)
                    continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;

                var props = ni.GetIPProperties();
                foreach (var addr in props.UnicastAddresses)
                {
                    if (addr.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !IPAddress.IsLoopback(addr.Address))
                    {
                        // Prefer 192.168.x.x or 10.x.x.x (typical LAN ranges)
                        var ip = addr.Address.ToString();
                        if (ip.StartsWith("192.168.") || ip.StartsWith("10.") ||
                            ip.StartsWith("172."))
                        {
                            return ip;
                        }
                    }
                }
            }

            // Fallback: connect to a non-routable address and check local endpoint
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0);
            socket.Connect("192.168.1.1", 1);
            if (socket.LocalEndPoint is IPEndPoint endPoint)
                return endPoint.Address.ToString();
        }
        catch
        {
            // Ignore
        }

        return "127.0.0.1";
    }
}
