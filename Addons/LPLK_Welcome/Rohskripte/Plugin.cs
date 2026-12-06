using System.Text.Json;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Events;
using SwiftlyS2.Shared.GameEventDefinitions;
using SwiftlyS2.Shared.Misc;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Plugins;

namespace LPLK_Welcome;

[PluginMetadata(Id = "LPLK_Welcome", Name = "LPLK_Welcome", Version = Plugin.Version, Author = "LPLK",
    Description = "Persönliche Begrüßung und Festtagsgrüße beim Beitritt", MinimumAPIVersion = "1.4.14")]
public sealed class Plugin(ISwiftlyCore core) : BasePlugin(core)
{
    private const string Version = "0.1.0";
    private const float WelcomeDelaySeconds = 2;
    private readonly ConnectionGreetings greetings = new();
    private bool loaded;
    private bool timeZoneReady;

    public override void Load(bool hotReload)
    {
        timeZoneReady = FestivalGreetings.TimeZoneReady;
        ChatTheme.Initialize("LPLK_Welcome", () => []);
        loaded = true;
        Core.GameEvent.HookPost<EventPlayerConnectFull>(OnConnectFull);
        Core.Logger.LogInformation("LPLK_Welcome {Version} geladen.", Version);
    }

    public override void Unload()
    {
        loaded = false;
        greetings.Clear();
    }

    [Command("lplk_welcome_status")]
    public void Status(ICommandContext context)
    {
        if (context.IsSentByPlayer || context.Sender is not null || context.Args.Length != 0) return;

        context.Reply(JsonSerializer.Serialize(new
        {
            version = Version,
            loaded,
            timeZoneReady,
            delivery = "private-chat",
            example = WelcomeMessage.Compose("Testspieler", FestivalGreetings.ForInstant(DateTimeOffset.UtcNow))
        }));
    }

    private HookResult OnConnectFull(EventPlayerConnectFull connection)
    {
        if (loaded && connection.UserIdPlayer is { IsValid: true, IsFakeClient: false } player)
        {
            greetings.Observe(player.PlayerID, player.SessionId);
            Schedule(player);
        }

        return HookResult.Continue;
    }

    [EventListener<EventDelegates.OnClientSteamAuthorize>]
    public void OnSteamAuthorized(IOnClientSteamAuthorizeEvent authorization)
    {
        if (!loaded) return;
        int slot = authorization.PlayerId;
        Core.Scheduler.NextWorldUpdate(() =>
        {
            if (loaded && Core.PlayerManager.GetPlayer(slot) is { IsValid: true, IsFakeClient: false } player)
                Schedule(player);
        });
    }

    [EventListener<EventDelegates.OnClientDisconnected>]
    public void OnDisconnected(IOnClientDisconnectedEvent disconnection) =>
        greetings.CancelPending(disconnection.PlayerId);

    private void Schedule(IPlayer player)
    {
        if (!player.IsAuthorized ||
            !greetings.TrySchedule(player.PlayerID, player.SessionId, player.SteamID, out var ticket))
            return;

        Core.Scheduler.DelayBySeconds(WelcomeDelaySeconds, () => Deliver(ticket));
    }

    private void Deliver(GreetingTicket ticket)
    {
        if (!loaded) return;

        var player = Core.PlayerManager.GetPlayer(ticket.Slot);
        bool ready = player is { IsValid: true, IsFakeClient: false, IsAuthorized: true } &&
            player.SessionId == ticket.Session && player.SteamID == ticket.SteamId;
        if (greetings.Complete(ticket, ready) && player is not null)
        {
            string name = ChatTheme.Plain(player.Name);
            string festival = FestivalGreetings.ForInstant(DateTimeOffset.UtcNow);
            player.SendLplkChat(WelcomeMessage.Compose(name, festival));
        }
    }
}
