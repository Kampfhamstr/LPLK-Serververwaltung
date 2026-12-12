using LPLK.Common;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Players;
using System.Text.Json;

namespace LPLK_Maps;

public sealed partial class Plugin
{
    private readonly MapChangeCountdown rtvCountdown = new();
    private string? rtvSelectedMapId;
    private long rtvAlertAt;
    private int rtvAlertCount;

    private void ResetRtvCountdown()
    {
        if (rtvCountdown.MapId is not null && pending?.Id == rtvCountdown.MapId && !transitionIssued)
        { pending = null; nextMap = null; changeAtRoundEnd = false; }
        rtvCountdown.Reset(); rtvSelectedMapId = null;
    }
    private void PauseRtvCountdown()
    {
        if (!rtvCountdown.Running) return;
        rtvCountdown.Pause();
        Core.PlayerManager.SendLplkMessage(MessageType.Center, "Mapwechsel wartet auf die Bereitschaft der Karte.");
    }
    private void TickRtvCountdown(long now)
    {
        if (rtvCountdown.MapId is null) return;
        if (pending?.Id != rtvCountdown.MapId || transitionIssued)
        { rtvCountdown.Reset(); return; }
        var update = rtvCountdown.Tick(now);
        if (rtvCountdown.Running) transitionDue = rtvCountdown.Deadline;
        if (update.Seconds is {} seconds)
        {
            Core.PlayerManager.SendLplkMessage(MessageType.Center, $"Mapwechsel: {pending.Name} in {seconds} Sekunden");
            Core.Logger.LogInformation("LPLK_RTV_COUNTDOWN map={Map} remaining={Seconds} at={At}",pending.Id,seconds,now);
        }
        if (update.Alert)
        {
            rtvAlertAt = now; rtvAlertCount++;
            string text = $"Mapwechsel in 3 Sekunden: {pending.Name}";
            Core.PlayerManager.SendLplkMessage(MessageType.Alert, text);
            Core.PlayerManager.SendLplkChat("[LPLK] " + text);
            Core.Logger.LogInformation("LPLK_RTV_ALERT map={Map} at={At}",pending.Id,now);
        }
    }
    private object RtvCountdownStatus() => new
    {
        mapId = rtvCountdown.MapId, active = rtvCountdown.Running,
        waitingForMap = rtvCountdown.MapId is not null && !rtvCountdown.Running,
        remainingSeconds = rtvCountdown.Running ? Math.Max(0,(rtvCountdown.Deadline-Environment.TickCount64+999)/1000) : 0,
        alertSent = rtvCountdown.AlertSent, alertCount = rtvAlertCount
    };
    private void RtvCountdownProbe(ICommandContext ctx)
    {
        // The probe is reachable only from the isolated, empty test server's console.
        if (ctx.IsSentByPlayer || ctx.Sender is not null ||
            Core.ConVar.Find<int>("hostport")?.Value != 27020 ||
            AnyHuman() || voteEnds > 0 || pending is not null || nextMap is not null || lunacyVote.Active ||
            CurrentMap != "de_dust2")
        { ctx.ReplyLplk("[LPLK] Leerer Testserver auf Dust II ohne laufende Auswahl erforderlich."); return; }
        string path = Path.Combine(RoundFileStore.DataPath(Core), "rtv-countdown-test.json");
        if (!RamFile.Exists(path) || new RamFileInfo(path).Length > 2048)
        { ctx.ReplyLplk("[LPLK] Testfreigabe fehlt."); return; }
        using var auth = JsonDocument.Parse(RamFile.ReadAllText(path));
        var expires = auth.RootElement.GetProperty("expires").GetDateTimeOffset();
        if (auth.RootElement.GetProperty("server").GetString() != "89450e53-b4c5-4511-a4f6-82696809154b" ||
            expires < DateTimeOffset.UtcNow || expires > DateTimeOffset.UtcNow.AddMinutes(15))
        { ctx.ReplyLplk("[LPLK] Testfreigabe ungültig."); return; }
        var map = maps.FirstOrDefault(m => m.Id == "de_dust2" && Available(m));
        if (map is null) { ctx.ReplyLplk("[LPLK] Dust II nicht bereit."); return; }
        rtvSelectedMapId = map.Id; nextMap = map;
        Schedule(map, 5);
        ctx.ReplyLplk("LPLK_RTV_PROBE scheduled=" + (pending?.Id == map.Id));
    }
}
