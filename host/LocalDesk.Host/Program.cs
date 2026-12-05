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
        // Capture and injected touch must use physical pixels on mixed-DPI desktops.
        if (!System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2))
            Console.WriteLine("  [Display] DPI awareness was already configured by the process host.");
        var version = typeof(Program).Assembly.GetName().Version!.ToString(3);
        Console.WriteLine("╔══════════════════════════════════════╗");
        Console.WriteLine($"║         LocalDesk Host {version,-13}║");
        Console.WriteLine("║     LAN Remote Desktop for iPad      ║");
        Console.WriteLine("╚══════════════════════════════════════╝");
        Console.WriteLine();

        var pairingService = new PairingService();
        var sessionManager = new SessionManager(pairingService);

        var builder = WebApplication.CreateBuilder(args);

        // Discover LAN IP
        var lanIp = NetworkHelper.GetLanIPAddress();
        var port = builder.Configuration.GetValue("LocalDesk:Port", 5443);
        if (port is < 1024 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        var bindAddress = IPAddress.Any; // Bind to all interfaces for now

        Console.WriteLine($"  LAN IP:        {lanIp}");
        Console.WriteLine($"  Port:          {port}");
        Console.WriteLine($"  URL:           https://{lanIp}:{port}");
        Console.WriteLine($"  Pairing Code:  {pairingService.CurrentCode} (valid for 5 mins)");
        Console.WriteLine();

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
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api/settings"))
            {
                var auth = context.Request.Headers.Authorization.ToString();
                if (!auth.StartsWith("Bearer ", StringComparison.Ordinal) || !pairingService.IsTokenValid(auth[7..]))
                {
                    context.Response.StatusCode = 401;
                    return;
                }
            }
            await next();
        });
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
        var distPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "web/dist"));
        if (!Directory.Exists(distPath))
        {
            distPath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "../../web/dist"));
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
        app.MapGet("/api/pairing/code", (HttpContext context, PairingService pService) =>
        {
            if (context.Connection.RemoteIpAddress is not { } remote || !IPAddress.IsLoopback(remote) ||
                context.Request.Headers.ContainsKey("Origin"))
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            return Results.Json(new { code = pService.CurrentCode, devices = pService.ApprovedDeviceCount });
        });

        app.MapGet("/api/display-mode", (WebRtcManager rtc) => Results.Json(new {
            mode = rtc.DisplayMode,
            driverInstalled = LocalDesk.Host.Capture.DisplayManager.HasVirtualDriver()
        }));

        app.MapPost("/api/settings/display-mode", async (HttpContext context, WebRtcManager rtc, SessionManager sessions, DisplayModeRequest req) =>
        {
            var auth = context.Request.Headers.Authorization.ToString();
            var clientId = sessions.GetAuthorizedClientId(auth.StartsWith("Bearer ", StringComparison.Ordinal) ? auth[7..] : null);
            if (clientId == null) return Results.Unauthorized();
            try
            {
                var display = await rtc.SetDisplayModeAsync(clientId, req.Mode, context.RequestAborted);
                return Results.Ok(new { mode = rtc.DisplayMode, display, displays = LocalDesk.Host.Capture.DisplayManager.GetDisplays() });
            }
            catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            { return Results.Conflict(new { error = ex.Message }); }
        });

        // Dynamic performance and display controls
        app.MapPost("/api/settings/profile", (WebRtcManager rtc, ProfileRequest req) =>
        {
            rtc.SetProfile(req.Profile);
            return Results.Ok(new { status = "ok", profile = req.Profile });
        });

        app.MapPost("/api/settings/display", (WebRtcManager rtc, DisplayRequest req) =>
        {
            try
            {
                rtc.SwitchDisplay(req.DisplayIndex);
                return Results.Ok(new { status = "ok", displayIndex = req.DisplayIndex });
            }
            catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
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
            version,
            milestone = "M7",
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
        Console.WriteLine($"  [Server] Use an HTTPS certificate trusted by the iPad");
        Console.WriteLine();
        Console.WriteLine("  Press Ctrl+C to stop.");
        Console.WriteLine();

        await app.RunAsync();
    }
}

public record ProfileRequest(string Profile);
public record DisplayModeRequest(string Mode);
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
