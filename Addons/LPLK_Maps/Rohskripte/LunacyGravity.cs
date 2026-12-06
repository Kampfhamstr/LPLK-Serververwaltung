using System.Text.Json;
using LPLK.Common;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Core.Menus.OptionsBase;
using SwiftlyS2.Shared.Menus;
using SwiftlyS2.Shared.Players;

namespace LPLK_Maps;

public sealed partial record MapSettings
{
    public bool LunacyLowGravityVote { get; init; } = true;
}

public sealed record LunacyGravitySaved(int Schema, NominationSession Session, float Original, Dictionary<string,float>? Movement = null);

public sealed partial class Plugin
{
    private const string LunacyRestartDelayConVar = "mp_match_restart_delay";
    private const int LunacyRestartDelayHold = LunacyVote.Seconds + 10;
    private readonly LunacyVote lunacyVote = new();
    private readonly Dictionary<int, (IPlayer Player, IMenuAPI Menu, ulong Session)> lunacyMenus = [];
    private bool lunacyRoundEnded, lunacyDirectVote, lunacyApplyOnLoad, lunacyRuntimeReady;
    private float? lunacyOriginalGravity;
    private int? lunacyOriginalRestartDelay;
    private Dictionary<string,float>? lunacyOriginalMovement;
    private NominationSession? lunacySession;
    private string? lunacyError;
    private string LunacyGravityPath => Path.Combine(RoundFileStore.DataPath(Core), "lunacy-gravity.json");

    private bool BeginLunacyVote(MapEntry winner, bool direct = false)
    {
        if (!settings.LunacyLowGravityVote || winner.Id != LunacyVote.MapId) return false;
        var players = Voters();
        if (!lunacyVote.Start(winner.Id, players.Select(p => p.SteamID), Environment.TickCount64)) return false;
        lunacyDirectVote = direct; lunacyRoundEnded = false; lunacyApplyOnLoad = false;
        HoldLunacyRestartDelay();
        Core.PlayerManager.SendLplkChat("[LPLK] Lunacy hat gewonnen! Mit Low Gravity spielen? 30 Sekunden für Ja/Nein; Mehrheit der Stimmen entscheidet. Bei Gleichstand bleibt normale Schwerkraft. Menü: !mapchooser");
        foreach (var player in players) OpenLunacyVote(player);
        Audit("lunacy_vote_started", new { mapId = winner.Id, seconds = LunacyVote.Seconds });
        return true;
    }
    private void OpenLunacyVote(IPlayer player)
    {
        if (!CanVote(player) || !lunacyVote.MayVote(player.SteamID)) return;
        CloseLunacyMenu(player.PlayerID);
        var serial = lunacyVote.Serial; var session = player.SessionId;
        var builder = Core.MenusAPI.CreateBuilder().SetPlayerFrozen(false).Design
            .SetMenuTitle(MenuColors.Heading("Lunacy: Low Gravity wie Flying Scoutsman?"))
            .Design.SetMaxVisibleItems(5);
        var numbers = new MenuNumbers();
        foreach (bool yes in new[] { true, false })
        {
            var option = new ButtonMenuOption(numbers.Next(yes ? "Ja" : "Nein")) { CloseAfterClick = false };
            GameThreadMenu.Bind(Core, option, player, () => module.Active, actor =>
            {
                if (actor.SessionId != session || !CanVote(actor) || nextMap?.Id != LunacyVote.MapId ||
                    !lunacyVote.Cast(actor.SteamID, yes, Environment.TickCount64, serial)) return;
                CloseLunacyMenu(actor.PlayerID);
                actor.SendLplkChat(yes ? "[LPLK] Ja-Stimme gespeichert." : "[LPLK] Nein-Stimme gespeichert.");
            });
            builder.AddOption(option);
        }
        var menu = builder.Build(); MenuPresentation.Apply(menu);
        lunacyMenus[player.PlayerID] = (player, menu, session);
        Core.MenusAPI.OpenMenuForPlayer(player, menu);
    }
    private void CloseLunacyMenu(int id)
    {
        if (lunacyMenus.Remove(id, out var shown) && shown.Player.IsValid && shown.Player.SessionId == shown.Session)
            Core.MenusAPI.CloseMenuForPlayer(shown.Player, shown.Menu);
    }
    private void CloseLunacyMenus() { foreach (var id in lunacyMenus.Keys.ToArray()) CloseLunacyMenu(id); }
    private void HoldLunacyRestartDelay()
    {
        // Keep CS2's match-end timer from overtaking the follow-up vote.
        try
        {
            if (Core.ConVar.Find<int>(LunacyRestartDelayConVar) is not {} delay)
            {
                Core.Logger.LogWarning("Lunacy-Abstimmung läuft ohne verlängerte Matchende-Wartezeit, da {ConVar} nicht verfügbar ist.", LunacyRestartDelayConVar);
                return;
            }
            int original = delay.Value;
            if (original >= LunacyRestartDelayHold) return;
            delay.Value = LunacyRestartDelayHold;
            lunacyOriginalRestartDelay = original;
            if (delay.Value == LunacyRestartDelayHold) return;
            lunacyOriginalRestartDelay = null;
            Core.Logger.LogWarning("Lunacy-Abstimmung läuft weiter, obwohl {ConVar} den Wartewert nicht übernommen hat.", LunacyRestartDelayConVar);
        }
        catch (Exception e)
        {
            Core.Logger.LogWarning(e, "Die Matchende-Wartezeit für die Lunacy-Abstimmung konnte nicht verlängert werden.");
        }
    }
    private void RestoreLunacyRestartDelay()
    {
        if (lunacyOriginalRestartDelay is not {} original) return;
        lunacyOriginalRestartDelay = null;
        try
        {
            if (Core.ConVar.Find<int>(LunacyRestartDelayConVar) is not {} delay)
            {
                Core.Logger.LogWarning("Die ursprüngliche Matchende-Wartezeit für die Lunacy-Abstimmung konnte nicht wiederhergestellt werden.");
                return;
            }
            // An intervening admin or map setting supersedes our temporary value.
            if (delay.Value != LunacyRestartDelayHold) return;
            delay.Value = original;
            if (delay.Value != original)
                Core.Logger.LogWarning("Die ursprüngliche Matchende-Wartezeit für die Lunacy-Abstimmung konnte nicht wiederhergestellt werden.");
        }
        catch (Exception e)
        {
            Core.Logger.LogWarning(e, "Die ursprüngliche Matchende-Wartezeit für die Lunacy-Abstimmung konnte nicht wiederhergestellt werden.");
        }
    }
    private void CancelLunacyVote()
    {
        CloseLunacyMenus(); RestoreLunacyRestartDelay(); lunacyVote.Reset();
        lunacyApplyOnLoad = false; lunacyRoundEnded = false;
    }
    private void TickLunacy(long now)
    {
        InitializeLunacyGravity();
        if (!lunacyVote.Active) return;
        if (nextMap?.Id != LunacyVote.MapId) { CancelLunacyVote(); return; }
        if (!lunacyVote.Finish(now, Voters().Select(p => p.SteamID))) return;
        CloseLunacyMenus(); RestoreLunacyRestartDelay();
        lunacyApplyOnLoad = lunacyVote.Accepted;
        Core.PlayerManager.SendLplkChat($"[LPLK] Lunacy: {lunacyVote.Yes} Ja / {lunacyVote.No} Nein. " +
            (lunacyApplyOnLoad ? "Low Gravity wird beim Mapstart aktiviert." : "Die Map startet mit normaler Schwerkraft."));
        Audit("lunacy_vote_result", new { yes = lunacyVote.Yes, no = lunacyVote.No, lowGravity = lunacyApplyOnLoad });
        CompleteSelectedVote();
    }
    private void CompleteSelectedVote()
    {
        if (nextMap is not {} selected || lunacyVote.Active) return;
        bool roundEnd = lunacyDirectVote ? settings.DirectVotemapAtRoundEnd : reason == Reason.Rtv ? settings.RtvAtRoundEnd : reason == Reason.Admin;
        bool immediate = lunacyDirectVote || reason is Reason.Rtv or Reason.Admin;
        if (matchEnded) Schedule(selected, settings.MatchEndDelaySeconds, adminSource: selected.Id == adminNextMapId ? "admin_vote_result" : null);
        else if (immediate && roundEnd && !lunacyRoundEnded)
        { changeAtRoundEnd = true; Core.PlayerManager.SendLplkChat("[LPLK] Die gewählte Map startet am Rundenende."); }
        else if (immediate) Schedule(selected, settings.ChangeDelaySeconds, adminSource: selected.Id == adminNextMapId ? "admin_vote_result" : null);
        else Core.PlayerManager.SendLplkChat("[LPLK] Die gewählte Map startet nach dem Match.");
        lunacyDirectVote = lunacyRoundEnded = false;
    }
    private void InitializeLunacyGravity()
    {
        if (lunacyRuntimeReady || nominationMapUnloading) return;
        var session = CurrentNominationSession(); if (session is null) return;
        lunacySession = session; lunacyRuntimeReady = true;
        try
        {
            if (!RamFile.Exists(LunacyGravityPath)) return;
            var saved = JsonSerializer.Deserialize<LunacyGravitySaved>(RamFile.ReadAllText(LunacyGravityPath));
            if (saved is { Schema: 1 or 2 } && saved.Session == session && session.Workshop == LunacyVote.MapId &&
                float.IsFinite(saved.Original) && saved.Original > 0 && Core.ConVar.Find<float>("sv_gravity") is {} gravity &&
                (gravity.Value == saved.Original || gravity.Value == LunacyVote.Gravity || saved.Schema==1 && gravity.Value==400))
            {
                if(saved.Schema==2 && (saved.Movement is null || !LunacyMovement.Valid(saved.Movement) || saved.Movement["sv_gravity"]!=saved.Original))
                    throw new InvalidDataException("Ungültiger Lunacy-Bewegungsstatus.");
                if(saved.Movement is not null && saved.Movement.Any(pair=>ReadLunacyValue(pair.Key) is not {} current || current!=pair.Value && current!=LunacyMovement.Values[pair.Key]))return;
                ApplyLunacyMovement(saved.Original,saved.Movement);
            }
        }
        catch (Exception e) { lunacyError = e.GetType().Name; Core.Logger.LogWarning(e, "Lunacy-Schwerkraft konnte nicht wiederhergestellt werden."); }
    }
    private float? ReadLunacyValue(string name)=>LunacyMovement.Boolean(name)
        ? Core.ConVar.Find<bool>(name) is {} flag ? flag.Value?1f:0f : null
        : Core.ConVar.Find<float>(name)?.Value;
    private void SetLunacyValue(string name,float value)
    {
        if(LunacyMovement.Boolean(name)){if(Core.ConVar.Find<bool>(name) is {} flag)flag.Value=value!=0;}
        else if(Core.ConVar.Find<float>(name) is {} number)number.Value=value;
    }
    private void ApplyLunacyGravity(float? restoredOriginal = null)=>ApplyLunacyMovement(restoredOriginal,null);
    private void ApplyLunacyMovement(float? restoredOriginal,Dictionary<string,float>? restoredMovement)
    {
        if(Workshop!=LunacyVote.MapId || lunacyOriginalMovement is not null)return;
        var before=new Dictionary<string,float>();
        try
        {
            foreach(var name in LunacyMovement.Values.Keys)
                before[name]=ReadLunacyValue(name)??throw new InvalidOperationException(name+" fehlt");
            if(!LunacyMovement.Valid(before))throw new InvalidDataException("Ungültige Bewegungswerte.");
            var original=restoredMovement is null?new Dictionary<string,float>(before):new(restoredMovement);
            if(restoredOriginal is {} originalGravity)original["sv_gravity"]=originalGravity;
            if(!LunacyMovement.Valid(original))throw new InvalidDataException("Ungültige ursprüngliche Bewegungswerte.");
            foreach(var pair in LunacyMovement.Values)SetLunacyValue(pair.Key,pair.Value);
            if(LunacyMovement.Values.Any(pair=>ReadLunacyValue(pair.Key)!=pair.Value))throw new InvalidOperationException("Flying-Scoutsman-Bewegung nicht bestätigt");
            lunacyOriginalMovement=original;lunacyOriginalGravity=original["sv_gravity"];lunacyError=null;SaveLunacyGravity();
        }
        catch(Exception e)
        {
            lunacyOriginalMovement=null;lunacyOriginalGravity=null;
            foreach(var pair in before)
                if(ReadLunacyValue(pair.Key)==LunacyMovement.Values[pair.Key])SetLunacyValue(pair.Key,pair.Value);
            lunacyError=e.GetType().Name;Core.Logger.LogWarning(e,"Lunacy-Bewegungsprofil konnte nicht übernommen werden.");
        }
    }
    private void SaveLunacyGravity()
    {
        if (lunacyOriginalGravity is {} original && lunacySession is {} session)
            DeferredJson.Queue(LunacyGravityPath, new LunacyGravitySaved(2, session, original, lunacyOriginalMovement));
    }
    private void RestoreLunacyGravity()
    {
        if(lunacyOriginalMovement is {} original)
            foreach(var pair in original)
                if(ReadLunacyValue(pair.Key)==LunacyMovement.Values[pair.Key])SetLunacyValue(pair.Key,pair.Value);
        lunacyOriginalGravity = null;lunacyOriginalMovement=null;
    }
    private void LunacyMapLoaded()
    {
        bool apply = lunacyApplyOnLoad; CancelLunacyVote();
        lunacyRuntimeReady = false;
        if (apply)
        {
            int serial = generation;
            Core.Scheduler.DelayBySeconds(1, () =>
            {
                if (!module.Active || serial != generation || Workshop != LunacyVote.MapId) return;
                lunacySession = CurrentNominationSession();
                ApplyLunacyGravity();
                if (lunacyOriginalGravity is not null) Core.PlayerManager.SendLplkChat("[LPLK] Abstimmung angenommen: Lunacy läuft mit Low Gravity wie Flying Scoutsman.");
            });
        }
    }
    private object LunacyStatus() => new { active = lunacyVote.Active, accepted = lunacyApplyOnLoad, yes = lunacyVote.Yes, no = lunacyVote.No,
        gravity = Core.ConVar.Find<float>("sv_gravity")?.Value, applied = lunacyOriginalGravity is not null,
        profile="Flying Scoutsman",movement=LunacyMovement.Values.Keys.ToDictionary(name=>name,ReadLunacyValue),error = lunacyError };

    // One-shot native lifecycle test, using the same gate pattern as the existing
    // nomination/bot reload checks. No client or production command can seed it.
    private void LunacyProbe(SwiftlyS2.Shared.Commands.ICommandContext ctx, string step)
    {
        if (ctx.IsSentByPlayer || ctx.Sender is not null || AnyHuman() || voteEnds>0 || pending is not null || nextMap is not null)
            throw new InvalidOperationException("Leerer Testserver erforderlich.");
        string path = Path.Combine(RoundFileStore.DataPath(Core), "lunacy-test.json");
        if (!RamFile.Exists(path) || new RamFileInfo(path).Length>2048) throw new InvalidOperationException("Testfreigabe fehlt.");
        using var auth=JsonDocument.Parse(RamFile.ReadAllText(path));
        var expires=auth.RootElement.GetProperty("expires").GetDateTimeOffset();
        if(auth.RootElement.GetProperty("server").GetString()!="89450e53-b4c5-4511-a4f6-82696809154b" ||
            expires<DateTimeOffset.UtcNow || expires>DateTimeOffset.UtcNow.AddMinutes(15)) throw new InvalidOperationException("Testfreigabe ungültig.");
        if (step == "delay")
        {
            if (Core.ConVar.Find<int>("hostport")?.Value != 27020 || lunacyVote.Active || lunacyApplyOnLoad ||
                lunacyOriginalGravity is not null || lunacyOriginalRestartDelay is not null)
                throw new InvalidOperationException("Testbasis ungültig.");
            var delay = Core.ConVar.Find<int>(LunacyRestartDelayConVar) ?? throw new InvalidOperationException("Matchende-Wartezeit für den Test nicht verfügbar.");
            int before = delay.Value;
            int held;
            try { HoldLunacyRestartDelay(); held = delay.Value; }
            finally { RestoreLunacyRestartDelay(); }
            int restored = delay.Value;
            ctx.Reply("LPLK_LUNACY_DELAY " + JsonSerializer.Serialize(new
            {
                before, held, restored, verified = held == Math.Max(before, LunacyRestartDelayHold) && restored == before
            }));
            return;
        }
        if(step=="seed")
        {
            if(Workshop==LunacyVote.MapId || lunacyApplyOnLoad || lunacyOriginalGravity is not null) throw new InvalidOperationException("Testbasis ungültig.");
            if(!lunacyVote.Start(LunacyVote.MapId,[1,2],Environment.TickCount64)) throw new InvalidOperationException("Testabstimmung läuft bereits.");
            lunacyVote.Cast(1,true,Environment.TickCount64,lunacyVote.Serial);lunacyVote.Cast(2,true,Environment.TickCount64,lunacyVote.Serial);
            lunacyVote.Finish(Environment.TickCount64,[1,2],true);lunacyApplyOnLoad=lunacyVote.Accepted;
        }
        else if(step=="clear")
        {
            if(Workshop==LunacyVote.MapId || lunacyOriginalGravity is not null)throw new InvalidOperationException("Testmap noch aktiv.");
            CancelLunacyVote();RamFile.Delete(path);
        }
        else throw new InvalidOperationException("Unbekannter Testschritt.");
        ctx.ReplyLplk("LPLK_LUNACY "+JsonSerializer.Serialize(LunacyStatus()));
    }
}
