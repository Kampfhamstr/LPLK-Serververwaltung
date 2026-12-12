using LPLK.Common;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Events;

namespace LPLK_Surf;

public sealed partial class Plugin
{
    private readonly LPLK_Maps.MapChangeCountdown rtvCountdown = new();
    private bool voteFromRtv;

    [EventListener<EventDelegates.OnMapUnload>]
    public void RtvMapUnload(IOnMapUnloadEvent e)=>ResetRtvCountdown();

    private void ResetRtvCountdown()
    {
        // A foreign map load cancels a not-yet-issued RTV transition as well.
        if(rtvCountdown.MapId is not null && _mapChangeAttempt==0)
        { _mapChangeScheduled=false; _pendingWorkshopId=""; _nextMap=null; }
        rtvCountdown.Reset(); voteFromRtv=false;
    }
    private bool AwaitRtvCountdown(WorkshopMap map,long now)
    {
        if(rtvCountdown.MapId!=map.Id)return false;
        if(!rtvCountdown.Running)rtvCountdown.Start(now);
        var update=rtvCountdown.Tick(now);
        if(update.Seconds is {} seconds)
            Core.PlayerManager.SendLplkMessage(MessageType.Center,$"Mapwechsel: {map.Title} in {seconds} Sekunden");
        if(update.Alert)
        {
            string text=$"Mapwechsel in 3 Sekunden: {map.Title}";
            Core.PlayerManager.SendLplkMessage(MessageType.Alert,text);Broadcast(text);
            Core.Logger.LogInformation("LPLK_SURF_RTV_ALERT map={Map} at={At}",map.Id,now);
        }
        if(now<rtvCountdown.Deadline)return true;
        rtvCountdown.Reset();return false;
    }
    private object RtvState()=>new
    {
        version="0.1.15",voteActive=_voteActive,nextMap=_nextMap?.Id,
        pendingMap=_mapChangeScheduled,activeRuns=_runs.Values.Count(r=>r.Running),
        replays=_replayViewers.Count,storagePending=!storageWork.IsCompleted,
        nominations=_nominations.Values.Order().ToArray(),
        countdown=new { mapId=rtvCountdown.MapId,active=rtvCountdown.Running,alertSent=rtvCountdown.AlertSent },
        error=_configError??storageError
    };
}
