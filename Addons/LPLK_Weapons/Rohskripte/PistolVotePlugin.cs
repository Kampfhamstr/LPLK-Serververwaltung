using System.Text.Json;
using LPLK.Common;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Core.Menus.OptionsBase;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Menus;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Plugins;
using SwiftlyS2.Shared.SchemaDefinitions;

namespace LPLK_Weapons;

internal sealed record PistolVoteMap(string Process, string Name, string Workshop, int ServerCount);
internal enum PistolNoticeKind { Warmup, FirstRound, Accepted }
internal sealed record PistolNotice(int Slot, ulong Session, PistolNoticeKind Kind);
internal sealed record PistolVoteSnapshot(int Schema, PistolVoteMap Map, bool WarmupOffered, bool FirstRoundOffered, bool Accepted,
    PistolNotice[]? Notices = null);

public sealed partial class Plugin
{
    private static readonly string pistolVoteProcess =
        Environment.ProcessId + ":" + System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime().Ticks;
    private readonly PistolVote pistolVote = new();
    private readonly Dictionary<int, (IPlayer Player, IMenuAPI Menu, ulong Session)> pistolMenus = [];
    private readonly HashSet<PistolNotice> pistolNotified = [];
    private PistolVoteMap? pistolVoteMap;
    private IInterfaceManager? pistolVoteInterfaces;
    private bool pistolMapUnloading, pistolRoundOneEnded;
    private string? pistolVoteError;
    private int pistolWeaponsRemoved;
    private string PistolVotePath => Path.Combine(RoundFileStore.DataPath(Core), "pistol-vote.json");
    private bool PistolModeActive => settings.Enabled && pistolVote.Accepted && !pistolMapUnloading;
    private bool PistolModeBlocks(string weapon) => PistolModeActive && WeaponPolicy.BlockedInPistolMode(weapon);

    private (PistolVoteMap Map, bool Warmup, int CompletedRounds)? PistolVotePhase()
    {
        if (!nativeReady || pistolMapUnloading) return null;
        try
        {
            var vars = Core.Engine.GlobalVars;
            string name = vars.MapName;
            if (string.IsNullOrWhiteSpace(name)) return null;
            // Look up the current proxy instead of retaining the framework's cached proxy across maps.
            var rules = Core.EntitySystem.GetAllEntitiesByDesignerName<CCSGameRulesProxy>("cs_gamerules")
                .FirstOrDefault(proxy => proxy is { IsValid: true, DesignerName: "cs_gamerules" })?.GameRules;
            if (rules is null || rules.Address == nint.Zero) return null;
            return (new(pistolVoteProcess, name, Core.Engine.WorkshopId ?? "", vars.ServerCount),
                rules.WarmupPeriod, rules.TotalRoundsPlayed);
        }
        catch (InvalidOperationException) { return null; }
    }

    private void ReadPistolVote(PistolVoteMap map)
    {
        if (pistolVoteMap == map) return;
        ResetPistolVote();
        pistolVoteMap = map;
        try
        {
            if (!RamFile.Exists(PistolVotePath)) return;
            var saved = JsonSerializer.Deserialize<PistolVoteSnapshot>(RamFile.ReadAllText(PistolVotePath));
            if (saved is not { Schema: 1, Map: not null } || saved.Notices is { Length: > 4096 } ||
                saved.Accepted && !saved.WarmupOffered && !saved.FirstRoundOffered)
                throw new InvalidDataException("Ungültiger Pistolenabstimmungsstatus.");
            if (saved.Map != map) return;
            pistolVote.Restore(saved.WarmupOffered, saved.FirstRoundOffered, saved.Accepted);
            if (saved.Notices is not null) pistolNotified.UnionWith(saved.Notices);
            if (PistolModeActive) StripPistolInventories();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            pistolVoteError = error.GetType().Name;
            Core.Logger.LogWarning(error, "LPLK_Weapons: Pistolenabstimmungsstatus nicht lesbar.");
        }
    }

    private void SavePistolVote()
    {
        if (pistolVoteMap is null) return;
        try
        {
            DeferredJson.Queue(PistolVotePath, new PistolVoteSnapshot(1, pistolVoteMap,
                pistolVote.WarmupOffered, pistolVote.FirstRoundOffered, pistolVote.Accepted, pistolNotified.ToArray()));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            pistolVoteError = error.GetType().Name;
            Core.Logger.LogWarning(error, "LPLK_Weapons: Pistolenabstimmung konnte nicht gespeichert werden.");
        }
    }

    private void ResetPistolVote()
    {
        ClosePistolVoteMenus();
        pistolVote.Restore(false, false, false);
        pistolVoteMap = null;
        pistolNotified.Clear();
        pistolRoundOneEnded = false;
        pistolWeaponsRemoved = 0;
        pistolVoteError = null;
    }

    private static bool PistolVoter(IPlayer player) =>
        player is { IsValid: true, IsAuthorized: true, IsFakeClient: false, SteamID: > 0 } &&
        player.Controller is { IsValid: true } controller && PistolVote.EligibleTeam(controller.TeamNum);

    private IPlayer[] PistolVoters() => Core.PlayerManager.GetAllValidPlayers().Where(PistolVoter).ToArray();

    private bool MapVoteBusy() => pistolVoteInterfaces?.TryGetSharedInterface<IReadOnlyDictionary<string, Delegate>>
        ("LPLK.Player.Maps.v1", out var api) == true && api.TryGetValue("selectionActive", out var value) &&
        value is Func<bool> busy && busy();

    private void TickPistolVote()
    {
        if (!settings.PistolVoteEnabled && pistolVoteMap is null && !RamFile.Exists(PistolVotePath)) return;
        if (PistolModeActive)
        {
            if (SendPistolNotices(PistolNoticeKind.Accepted)) SavePistolVote();
            return;
        }
        if (pistolRoundOneEnded || PistolVotePhase() is not {} phase) return;
        ReadPistolVote(phase.Map);
        if (PistolModeActive)
        {
            if (SendPistolNotices(PistolNoticeKind.Accepted)) SavePistolVote();
            return;
        }
        if (phase.Warmup) { CancelPistolVote(); return; }
        if (!settings.Enabled || !settings.PistolVoteEnabled || pistolVoteError is not null)
        {
            CancelPistolVote();
            return;
        }
        if (MapVoteBusy())
        {
            CancelPistolVote();
            return;
        }
        if (pistolVote.Active)
        {
            bool phaseEnded = pistolVote.Warmup != phase.Warmup || (!phase.Warmup && phase.CompletedRounds != 0);
            FinishPistolVote(force: phaseEnded);
            if (pistolVote.Accepted) return;
            if (pistolVote.Active)
            {
                if (SendPistolNotices(CurrentPistolNotice)) SavePistolVote();
                return;
            }
        }
        if (!PistolVote.MayOffer(phase.Warmup,phase.CompletedRounds))
        {
            pistolRoundOneEnded = true;
            return;
        }

        if (phase.Warmup ? pistolVote.WarmupOffered || pistolVote.FirstRoundOffered : pistolVote.FirstRoundOffered)
            return;

        var voters = PistolVoters();
        if (!pistolVote.Start(phase.Warmup, voters.Select(p => p.SteamID), Environment.TickCount64)) return;
        SendPistolNotices(CurrentPistolNotice);
        SavePistolVote();
        foreach (var voter in voters)
            if (Core.MenusAPI.GetCurrentMenu(voter) is null) OpenPistolVote(voter);
    }

    private PistolNoticeKind CurrentPistolNotice => pistolVote.Warmup ? PistolNoticeKind.Warmup : PistolNoticeKind.FirstRound;

    private bool SendPistolNotices(PistolNoticeKind kind)
    {
        bool sent = false;
        foreach (var player in PistolVoters())
        {
            var notice = new PistolNotice(player.PlayerID, player.SessionId, kind);
            if (kind != PistolNoticeKind.Accepted)
            {
                pistolVote.Admit(player.SteamID);
                if (!pistolVote.MayVote(player.SteamID)) continue;
            }
            if (pistolNotified.Contains(notice)) continue;
            player.SendLplkChat(kind == PistolNoticeKind.Accepted
                ? "[LPLK] Only Pistols ist aktiv. Pistolen, Granaten, Messer und Taser sind bis zum Mapende erlaubt."
                : "[LPLK] Only Pistols bis Mapende? !pistole, !pistol oder !pistols öffnet die Abstimmung. Schließen zählt als Nein.");
            pistolNotified.Add(notice);
            sent = true;
        }
        return sent;
    }

    private void FinishPistolVote(bool force)
    {
        if (!force && Environment.TickCount64 < pistolVote.Deadline) return;
        if (!pistolVote.Finish(PistolVoters().Select(p => p.SteamID), Environment.TickCount64, force)) return;
        ClosePistolVoteMenus();
        if (pistolVote.Accepted)
        {
            StripPistolInventories();
            foreach (var player in PistolVoters())
                pistolNotified.Add(new(player.PlayerID, player.SessionId, PistolNoticeKind.Accepted));
        }
        SavePistolVote();
        Core.PlayerManager.SendLplkChat($"[LPLK] Only Pistols: {pistolVote.Yes} Ja / {pistolVote.No} Nein. " +
            (pistolVote.Accepted ? "Pistolen, Granaten, Messer und Taser bis zum Mapende." : "Die bisherigen Waffenregeln gelten weiter."));
    }

    private void PistolVoteRoundEnd()
    {
        if (pistolVoteMap is null || pistolRoundOneEnded || pistolVote.Accepted ||
            PistolVotePhase() is not { Warmup: false } phase || pistolVoteMap != phase.Map) return;
        pistolRoundOneEnded = true;
        if (!pistolVote.Active) return;
        if (!settings.Enabled || !settings.PistolVoteEnabled || MapVoteBusy()) CancelPistolVote();
        else FinishPistolVote(force: true);
    }

    private void CancelPistolVote()
    {
        if (!pistolVote.Active) return;
        pistolVote.Cancel();
        ClosePistolVoteMenus();
    }

    private void OpenPistolVote(IPlayer player)
    {
        if (!PistolVoter(player) || !pistolVote.MayVote(player.SteamID) ||
            Environment.TickCount64 >= pistolVote.Deadline || MapVoteBusy())
            return;

        ClosePistolVoteMenu(player.PlayerID);
        int serial = pistolVote.Serial;
        var numbers = new MenuNumbers();
        var builder = Core.MenusAPI.CreateBuilder().SetPlayerFrozen(false).DisableSound().Design
            .SetMenuTitle(MenuColors.Heading("Only Pistols bis Mapende?")).Design.SetMaxVisibleItems(5);
        var config = Core.MenusAPI.Configuration;
        if (PistolDismissKey(config) is {} dismiss)
        {
            // The common close callback also fires for replacement menus, timeouts and unload.
            builder.DisableExit().AddExtraButton(dismiss, "Schließen = Nein", (actor, menu) =>
                DismissPistolVote(actor.PlayerID, actor.SessionId, menu, serial));
        }
        foreach (bool yes in new[] { false, true })
        {
            var option = new ButtonMenuOption(numbers.Next(yes ? "Ja · Only Pistols" : "Nein · Bisherige Waffenregeln"))
                { CloseAfterClick = false };
            GameThreadMenu.Bind(Core, option, player, () => module.Active, actor => CastPistolVote(actor, yes, serial));
            builder.AddOption(option);
        }
        var menu = builder.Build();
        MenuPresentation.Apply(menu);
        pistolMenus[player.PlayerID] = (player, menu, player.SessionId);
        Core.MenusAPI.OpenMenuForPlayer(player, menu);
    }

    private static KeyBind? PistolDismissKey(MenuManagerConfiguration config)
    {
        if (string.Equals(config.InputMode?.Trim(), "wasd", StringComparison.OrdinalIgnoreCase)) return KeyBind.A;
        if (!string.Equals(config.InputMode?.Trim(), "button", StringComparison.OrdinalIgnoreCase) ||
            !Enum.TryParse<KeyBind>(config.ButtonsExit, true, out var key) || key == default ||
            key == ButtonKey(config.ButtonsScroll) || key == ButtonKey(config.ButtonsScrollBack))
            return null;
        return key;
    }

    private static KeyBind ButtonKey(string button) => Enum.TryParse<KeyBind>(button, true, out var key) ? key : default;

    private void DismissPistolVote(int slot, ulong session, IMenuAPI menu, int serial)
    {
        Core.Scheduler.NextWorldUpdate(() =>
        {
            var actor = Core.PlayerManager.GetPlayer(slot);
            if (actor is null || actor.SessionId != session ||
                !pistolMenus.TryGetValue(slot, out var shown) || !ReferenceEquals(shown.Menu, menu) ||
                !ReferenceEquals(Core.MenusAPI.GetCurrentMenu(actor), menu)) return;
            CastPistolVote(actor, false, serial);
        });
    }

    private void CastPistolVote(IPlayer actor, bool yes, int serial)
    {
        if (!module.Active || !settings.Enabled || !settings.PistolVoteEnabled || !PistolVoter(actor) || MapVoteBusy() ||
            PistolVotePhase() is not {} phase || phase.Map != pistolVoteMap ||
            phase.Warmup != pistolVote.Warmup ||
            (!phase.Warmup && (phase.CompletedRounds != 0 || pistolRoundOneEnded)) ||
            !pistolVote.Cast(actor.SteamID, yes, Environment.TickCount64, serial))
            return;

        ClosePistolVoteMenu(actor.PlayerID);
        actor.SendLplkChat(yes ? "[LPLK] Ja-Stimme gespeichert." : "[LPLK] Nein-Stimme gespeichert.");
    }

    private void ClosePistolVoteMenu(int slot)
    {
        if (pistolMenus.Remove(slot, out var shown) && shown.Player.IsValid && shown.Player.SessionId == shown.Session &&
            ReferenceEquals(Core.MenusAPI.GetCurrentMenu(shown.Player), shown.Menu))
            Core.MenusAPI.CloseMenuForPlayer(shown.Player, shown.Menu);
    }

    private void ClosePistolVoteMenus()
    {
        foreach (int slot in pistolMenus.Keys.ToArray()) ClosePistolVoteMenu(slot);
    }

    private object PistolVoteStatus() => new
    {
        enabled = settings.PistolVoteEnabled, ready = pistolVoteMap is not null && !pistolMapUnloading && pistolVoteError is null,
        map = pistolVoteMap?.Name, workshopId = pistolVoteMap?.Workshop, serverCount = pistolVoteMap?.ServerCount,
        active = pistolVote.Active, accepted = pistolVote.Accepted,
        enforced = PistolModeActive, warmupOffered = pistolVote.WarmupOffered, firstRoundOffered = pistolVote.FirstRoundOffered,
        yes = pistolVote.Yes, no = pistolVote.No, removed = pistolWeaponsRemoved, error = pistolVoteError
    };

    [Command("pistole"), CommandAlias("pistol"), CommandAlias("pistols")]
    public void PistolVoteCommand(ICommandContext context)
    {
        if (context.Sender is not {} player || context.Args.Length != 0)
        {
            context.ReplyLplk("[LPLK] Verwendung im Spiel: !pistole, !pistol oder !pistols.");
            return;
        }
        if (!PistolVoter(player))
        {
            context.ReplyLplk("[LPLK] Abstimmen können verbundene und per Steam bestätigte Spieler und Zuschauer.");
            return;
        }
        var current = Core.MenusAPI.GetCurrentMenu(player);
        TickPistolVote();
        if (pistolVote.MayVote(player.SteamID) && !MapVoteBusy())
        {
            if (ReferenceEquals(current, Core.MenusAPI.GetCurrentMenu(player))) OpenPistolVote(player);
            return;
        }
        context.ReplyLplk(PistolModeActive ? "[LPLK] Only Pistols gilt bis zum Mapende." :
            "[LPLK] Für dich ist gerade keine Pistolenabstimmung offen. Die Abfrage erscheint nur in Runde 1.");
    }
}
