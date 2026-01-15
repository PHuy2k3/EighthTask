using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.AllowAnyHeader()
     .AllowAnyMethod()
     .AllowAnyOrigin()
));
builder.Services.AddSignalR();

var app = builder.Build();
app.UseCors();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/", () => "API OK ✅");
app.MapHub<IotHub>("/hub/iot");

// ===== PC -> Phone: Light commands =====
app.MapPost("/api/command/light/on", async (CommandDto cmd, IHubContext<IotHub> hub) =>
{
    if (string.IsNullOrWhiteSpace(cmd.DeviceId))
        return Results.BadRequest(new { ok = false, error = "deviceId required" });

    await hub.Clients.Group(cmd.DeviceId).SendAsync("light_on");
    return Results.Ok(new { ok = true });
});

app.MapPost("/api/command/light/off", async (CommandDto cmd, IHubContext<IotHub> hub) =>
{
    if (string.IsNullOrWhiteSpace(cmd.DeviceId))
        return Results.BadRequest(new { ok = false, error = "deviceId required" });

    await hub.Clients.Group(cmd.DeviceId).SendAsync("light_off");
    return Results.Ok(new { ok = true });
});

// ===== Phone -> Server: GPS store =====
var latestGps = new ConcurrentDictionary<string, GpsDto>();

app.MapPost("/api/gps", (GpsDto dto) =>
{
    if (string.IsNullOrWhiteSpace(dto.DeviceId))
        return Results.BadRequest(new { ok = false, error = "deviceId required" });

    latestGps[dto.DeviceId] = dto with { Ts = DateTimeOffset.Now };
    return Results.Ok(new { ok = true });
});

app.MapGet("/api/gps/latest", (string deviceId) =>
{
    if (string.IsNullOrWhiteSpace(deviceId))
        return Results.BadRequest("deviceId required");

    if (latestGps.TryGetValue(deviceId, out var dto))
        return Results.Ok(dto);

    return Results.NotFound();
});

app.Run("https://0.0.0.0:5001");

// ===== Types =====
public record CommandDto(string DeviceId);

public record GpsDto(
    string DeviceId,
    double Latitude,
    double Longitude,
    double? AccuracyMeters,
    double? SpeedMps,
    double? HeadingDeg,
    double? AltitudeMeters,
    DateTimeOffset? Ts
);

public class IotHub : Hub
{
    public Task Register(string deviceId)
        => Groups.AddToGroupAsync(Context.ConnectionId, deviceId);
}
