using File = LPLK.Common.RamFile;
using Directory = LPLK.Common.RamDirectory;
using FileInfo = LPLK.Common.RamFileInfo;
using DirectoryInfo = LPLK.Common.RamDirectoryInfo;
using System.Text.Json;
using LPLK.Common;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.SchemaDefinitions;

namespace LPLK_Maps;

public sealed partial class Plugin
{
    private HashSet<string> installed=[];
    private CancellationTokenSource? collectionCancellation;
    private bool collectionLoading;
    private long nextPoolRefresh,emptySince;
    private string? probeId,probeOrigin;
    private string poolMessage="Workshop-Abgleich ausstehend";
    private MapSettingsFile? configuration;
    private string? reloadError;
    private bool statusWriteFailed;
    private long nextConfigCheck;
    private string ConfigPath=>Path.Combine(LPLK.Common.RoundFileStore.GamePath(Core),"addons","swiftlys2","configs","plugins","LPLK_Maps","config.jsonc");
    private string CollectionPath=>Path.Combine(LPLK.Common.RoundFileStore.DataPath(Core),"workshop-cache.json");
    private string WorkshopRoot=>settings.WorkshopPath.Length>0?settings.WorkshopPath:Path.GetFullPath(Path.Combine(LPLK.Common.RoundFileStore.GamePath(Core),"..","bin","linuxsteamrt64","steamapps","workshop","content","730"));
    private bool Available(MapEntry m)=>m.WorkshopResult==1&&CameraMapReady(m)&&m.IsMap&&!m.Removed&&(!settings.BuiltinMapsOnly||!m.Workshop)&&!settings.ExcludedWorkshopIds.Contains(m.Id)&&
        (installed.Contains(m.Id)||(!settings.RequireVpkFile&&m.RemoteMapVerified));
    private bool Votable(MapEntry m)=>Available(m)&&MapPolicy.LimitsUsable(m,settings);
    private bool AdminAvailable(MapEntry m)=>MapPolicy.AdminSelectable(m,installed.Contains(m.Id),CameraMapReady(m));
    private bool AnyHuman()=>Core.PlayerManager.GetAllPlayers().Any(p=>p.IsValid&&!p.IsFakeClient);
    private MapSettings ReadConfiguration()
    {
        configuration=new(ConfigPath,()=>
        {
            string seed=Path.Combine(LPLK.Common.RoundFileStore.PluginPath(Core),"resources","settings.seed.json");
            return File.Exists(seed)?JsonSerializer.Deserialize<MapSettings>(File.ReadAllText(seed))??new():new MapSettings();
        });
        return configuration.Current;
    }
    private void ActivateConfiguration(MapSettings next,bool resetVotes)
    {
        if(MapSettingsFile.Equivalent(settings,next)){settings=next;return;}
        settings=next;TrackNewMapActivations();
        if(resetVotes){CancelVote();rtv.Clear();extendVotes.Clear();directVotes.Clear();endVoteStarted=nextMap is not null;nextPoolRefresh=0;Scan();}
    }
    private void RefreshSettings()
    {
        if(module?.Active!=true||configuration is null)return;
        string? previous=reloadError;
        if(configuration.Reload())ActivateConfiguration(configuration.Current,true);
        reloadError=configuration.Error;
        if(reloadError is not null&&reloadError!=previous)Core.Logger.LogWarning("LPLK_Maps: ungültige Konfiguration; bisherige Regeln bleiben aktiv: {Error}",reloadError);
    }
    private void ChangeConfiguration(Func<MapSettings,MapSettings> edit,bool resetVotes,Func<MapSettings,bool>? allowed=null)
    {
        if(module?.Active!=true||configuration is null)throw new InvalidOperationException("Mapmodul nicht aktiv.");
        RefreshSettings();
        if(allowed is not null&&!allowed(settings))throw new InvalidDataException("Keine aktuelle Berechtigung.");
        var next=configuration.Change(edit);ActivateConfiguration(next,resetVotes);reloadError=null;WriteStatus();
    }
    private void CheckConfiguration(long now)
    {
        if(now<nextConfigCheck)return;nextConfigCheck=now+5000;
        RefreshSettings();PollExtraWorkshopMaps(now);TrackNewMapActivations();
        if(now>=nextPoolRefresh&&!collectionLoading&&!AnyHuman())RefreshCollection();
    }
    private void LoadCollectionCache()
    {
        if(!File.Exists(CollectionPath))return;
        try{var cached=JsonSerializer.Deserialize<List<WorkshopItem>>(File.ReadAllText(CollectionPath));if(cached is not null)poolMessage=$"Letzter erfolgreicher Abgleich: {cached.Count} Einträge";}
        catch(Exception e){Core.Logger.LogWarning(e,"LPLK_Maps: Kollektionscache nicht lesbar; bestehender Mapkatalog bleibt erhalten.");}
    }
    private void RefreshCollection()
    {
        if(settings.BuiltinMapsOnly){nextPoolRefresh=Environment.TickCount64+settings.PoolRefreshMinutes*60000L;poolMessage="Nur Standardmaps; Workshop-Sammlung abgeschaltet";return;}
        if(collectionLoading)return;
        if(extraMapFile?.Error is {} extraError){poolMessage=extraError+" Letzter gültiger Pool bleibt erhalten.";return;}
        nextPoolRefresh=Environment.TickCount64+settings.PoolRefreshMinutes*60000L;
        string collection=settings.CollectionId;
        if(collection.Length==0)collection=startupCollection;
        var configuredIds=settings.WorkshopIds.ToArray();
        var extraIds=extraMapFile?.Ids.ToArray()??[];long extraRevision=extraMapFile?.Revision??0;
        var previousFileOnly=fileOnlyMapIds.ToArray();
        bool keepBuiltin=collection.Length==0&&configuredIds.Length==0;
        var seedIds=keepBuiltin?maps.Where(m=>m.Workshop&&m.InPool).Select(m=>m.Id).ToArray():[];
        var explicitIds=configuredIds.Union(extraIds).ToArray();
        // The migrated seed is also resolved once: it supplies authoritative titles and map/asset type.
        if(collection.Length==0&&explicitIds.Length==0)explicitIds=seedIds.Except(previousFileOnly).ToArray();
        if(collection.Length==0&&explicitIds.Length==0&&previousFileOnly.Length==0){poolMessage="Keine Workshop-ID eingetragen";return;}
        collectionLoading=true;collectionCancellation?.Dispose();collectionCancellation=new(TimeSpan.FromSeconds(90));var token=collectionCancellation.Token;
        string expectedConfig=JsonSerializer.Serialize(settings);
        _=Task.Run(async()=>
        {
            List<WorkshopItem>? items=null;string? error=null;string[] nextFileOnly=[];
            try
            {
                HashSet<string> collectionIds=[];
                if(collection.Length>0){var result=await WorkshopCollections.TryFetchAsync(collection,token);if(result.Snapshot is null)throw new InvalidDataException(result.Error);collectionIds.UnionWith(result.Snapshot.MemberIds);}
                var resolved=ExtraWorkshopMapList.Merge(collectionIds,configuredIds,seedIds,extraIds,previousFileOnly,keepBuiltin);nextFileOnly=resolved.FileOnly;
                items=await WorkshopDetails.Fetch(resolved.Ids,token,allowUnavailable:true);
            }
            catch(Exception e){error=e is InvalidDataException?e.Message:e.GetType().Name;}
            if(!module.Active)return;
            Core.Scheduler.NextWorldUpdate(()=>
            {
                if(!module.Active)return;collectionLoading=false;
                if(JsonSerializer.Serialize(settings)!=expectedConfig||(extraMapFile?.Revision??0)!=extraRevision||extraMapFile?.Error is not null){nextPoolRefresh=0;return;}
                if(error is not null||items is null){poolMessage="Steam-Abgleich fehlgeschlagen; letzter Pool bleibt erhalten: "+error;Core.Logger.LogWarning("LPLK_Maps: {Message}",poolMessage);return;}
                try
                {
                    var next=WorkshopDetails.Merge(maps,items);
                    SaveCatalog(next);fileOnlyMapIds=nextFileOnly;LPLK.Common.DeferredJson.Queue(ExtraSourcePath,fileOnlyMapIds);LPLK.Common.DeferredJson.Queue(CollectionPath,items);
                    var unavailable=items.Where(i=>i.Result!=1).ToArray();
                    poolMessage=$"Workshop-Abgleich erfolgreich: {items.Count-unavailable.Length} Einträge";
                    if(unavailable.Length>0)poolMessage+=$"; {unavailable.Length} nicht erreichbar (aus Auswahl ausgeschlossen): "+string.Join(", ",unavailable.Take(20).Select(i=>$"{i.Id} [Steam {i.Result}]"));
                    Core.Logger.LogInformation("LPLK_Maps: {Message}",poolMessage);Scan();WriteStatus();
                }
                catch(Exception e){poolMessage="Workshop-Abgleich konnte nicht vollständig gespeichert werden";Core.Logger.LogWarning(e,"LPLK_Maps: {Message}",poolMessage);}
            });
        });
    }
    private void MeasureCurrent(IPlayer? admin,int attempt=0,bool force=false)
    {
        var map=maps.FirstOrDefault(m=>MapPolicy.Confirmed(m,CurrentMap,Workshop));if(map is null)return;
        // Successful measurements persist across map loads and plugin reloads.
        // Workshop revisions and explicit rechecks already invalidate their cache.
        if(admin is null&&!force&&MapPolicy.Measured(map)){WriteStatus();return;}
        try
        {
            int t=Core.EntitySystem.GetAllEntitiesByDesignerName<SpawnPoint>("info_player_terrorist").Count(x=>x.IsValid&&x.Enabled);
            int ct=Core.EntitySystem.GetAllEntitiesByDesignerName<SpawnPoint>("info_player_counterterrorist").Count(x=>x.IsValid&&x.Enabled);
            var targets=Core.EntitySystem.GetAllEntitiesByDesignerName<CBombTarget>("func_bomb_target").Where(x=>x.IsValid).ToList();
            int designations=targets.Select(x=>(x.IsBombSiteB,x.BombSiteDesignation)).Distinct().Count();
            var goals=Core.EntitySystem.GetAllEntitiesByClass<CCSPlayerResource>().FirstOrDefault(x=>x.IsValid&&x.FoundGoalPositions);
            int? goalSites=null;
            if(goals is not null)
            {
                var a=goals.BombsiteCenterA;var b=goals.BombsiteCenterB;
                bool finite=float.IsFinite(a.X)&&float.IsFinite(a.Y)&&float.IsFinite(a.Z)&&float.IsFinite(b.X)&&float.IsFinite(b.Y)&&float.IsFinite(b.Z);
                if(finite)goalSites=(a.X!=0||a.Y!=0||a.Z!=0?1:0)+(b.X!=0||b.Y!=0||b.Z!=0?1:0);
            }
            int bomb=MapPolicy.BombSiteCount(targets.Count,designations,goalSites);
            int hostages=Core.EntitySystem.GetAllEntitiesByDesignerName<CHostage>("hostage_entity").Count(x=>x.IsValid);
            var measured=MapPolicy.CaptureMeasurement(map,t,ct,bomb,hostages) with{BombVolumes=targets.Count,ObjectiveEvidence=$"Volumes={targets.Count}; Designations={designations}; EngineGoals={goalSites?.ToString()??"unbekannt"}"};var limits=measured.LimitProposal!;
            ReplaceMap(measured);
            Core.Logger.LogInformation("LPLK_Maps: {Id} gemessen: T={T}, CT={CT}, Bomb={Bomb}, Geiseln={Hostages}; Vorschlag {Min}–{Max} Spieler, Freigabe={Approved}",map.Id,t,ct,bomb,hostages,limits.MinPlayers,limits.MaxPlayers,MapPolicy.LimitsApproved(measured));
            admin?.SendLplkChat($"[LPLK] {map.Name}: Vorschlag {limits.MinPlayers}–{limits.MaxPlayers} Spieler; {limits.Reserve} Plätze Reserve. Bisherige Grenzen bleiben bis zur Freigabe erhalten.");
        }
        catch(Exception e)
        {
            if(attempt<3)
            {
                int serial=generation;bool requested=force||admin is not null;Core.Scheduler.DelayBySeconds(3,()=>{if(module.Active&&serial==generation&&MapPolicy.Confirmed(map,CurrentMap,Workshop))MeasureCurrent(null,attempt+1,requested);});
                return;
            }
            ReplaceMap(map with{MeasuredAt=null,TSpawns=null,CtSpawns=null,BombSites=null,Hostages=null,ProbeError=e is InvalidDataException?e.Message:"Messung fehlgeschlagen",LastProbeAt=DateTimeOffset.UtcNow});
            Core.Logger.LogWarning(e,"LPLK_Maps: Messung nicht bestätigt: {Id}; aus normalen Votes ausgeschlossen.",map.Id);admin?.SendLplkChat("[LPLK] Messung fehlgeschlagen; keine Freigabe für Votes.");
        }
        WriteStatus();
    }
    private void ReplaceMap(MapEntry value){var next=maps.Select(m=>m.Id==value.Id?value:m).ToList();SaveCatalog(next);}
    private void AutoProbe(long now)
    {
        if(AnyHuman()){emptySince=0;return;}
        if(emptySince==0){emptySince=now;return;}
        if(!settings.AutoMeasureEmptyServer||!settings.Enabled||pending is not null||nextMap is not null||startupMapGate.Pending||testDownload is {Ready:false,Failed:false}||voteEnds>0||now-emptySince<settings.EmptySecondsBeforeProbe*1000L)return;
        if(probeId is not null)
        {
            var measured=maps.FirstOrDefault(m=>m.Id==probeId);
            if(measured is not null&&MapPolicy.Confirmed(measured,CurrentMap,Workshop)&&!MapPolicy.Measured(measured)&&measured.ProbeError is null)
            {
                // OnMapLoad owns the bounded measurement retries; do not switch away while they are pending.
                if(now-mapStarted<30000)return;
                ReplaceMap(measured with{ProbeError="Messung nicht rechtzeitig bestätigt",LastProbeAt=DateTimeOffset.UtcNow});
            }
            probeId=null;
        }
        var candidate=maps.FirstOrDefault(m=>!automaticBlocked.Contains(m.Id)&&PreparedMapReady(m)&&m.InPool&&m.Enabled&&!m.Removed&&m.IsMap&&!MapPolicy.Measured(m)&&
            m.WorkshopResult==1&&(m.LastProbeAt is null||DateTimeOffset.UtcNow-m.LastProbeAt>TimeSpan.FromHours(6))&&!settings.ExcludedWorkshopIds.Contains(m.Id)&&(installed.Contains(m.Id)||m.RemoteMapVerified));
        if(candidate is null)
        {
            if(probeOrigin is {} origin){probeOrigin=null;var original=maps.FirstOrDefault(m=>m.Id==origin&&Available(m));if(original is not null&&!MapPolicy.Confirmed(original,CurrentMap,Workshop))Schedule(original,3);}
            return;
        }
        if(!EnoughDisk(candidate))return;
        probeOrigin??=maps.FirstOrDefault(m=>MapPolicy.Confirmed(m,CurrentMap,Workshop))?.Id;
        probeId=candidate.Id;ReplaceMap(candidate with{LastProbeAt=DateTimeOffset.UtcNow,ProbeError=null});
        Schedule(candidate,3,true);
    }
    private Task<(long Used,long Free)>? diskReserve;private long diskReserveAt;
    private static (long Used,long Free) ReadWorkshopSpace(string root,string drive,bool bounded){long used=bounded&&System.IO.Directory.Exists(root)?new System.IO.DirectoryInfo(root).EnumerateFiles("*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false}).Sum(f=>f.Length):0;return(used,new DriveInfo(drive).AvailableFreeSpace);}
    private bool EnoughDisk(MapEntry candidate)
    {
        if(installed.Contains(candidate.Id))return true;
        try
        {
            if(diskReserve is null||Environment.TickCount64-diskReserveAt>5000){bool bounded=settings.MaxWorkshopGiB>0;string root=WorkshopRoot,drive=Path.GetPathRoot(LPLK.Common.RoundFileStore.GamePath(Core))!;diskReserveAt=Environment.TickCount64;diskReserve=LPLK.Common.RoundFileStore.RunAfterRound(()=>ReadWorkshopSpace(root,drive,bounded));}
            if(!diskReserve.IsCompleted)return false;
            var space=diskReserve.GetAwaiter().GetResult();long bytes=Math.Max(candidate.DownloadBytes,512L*1024*1024);
            if(settings.MaxWorkshopGiB>0&&space.Used+bytes>settings.MaxWorkshopGiB*1024L*1024*1024||space.Free-bytes<settings.MinimumFreeDiskGiB*1024L*1024*1024)
            {poolMessage=$"Download pausiert: Workshop-Limit {(settings.MaxWorkshopGiB==0?"unbegrenzt":settings.MaxWorkshopGiB+" GiB")}, freie Festplattenreserve {settings.MinimumFreeDiskGiB} GiB.";emptySince=Environment.TickCount64;return false;}
            return true;
        }
        catch(Exception e){Core.Logger.LogWarning(e,"LPLK_Maps: Speicherreserve nicht prüfbar; automatische Downloads pausieren.");emptySince=Environment.TickCount64;return false;}
    }
}
