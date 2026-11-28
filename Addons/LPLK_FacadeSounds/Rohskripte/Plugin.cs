using System.Text.Json;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Events;
using SwiftlyS2.Shared.GameEventDefinitions;
using SwiftlyS2.Shared.Misc;
using SwiftlyS2.Shared.Plugins;
using SwiftlyS2.Shared.SchemaDefinitions;

namespace LPLK_FacadeSounds;
[PluginMetadata(Id="LPLK_FacadeSounds",Name="LPLK_FacadeSounds",Version="0.1.1",Author="LPLK",Description="Disables Facade background soundscapes and their proxies",MinimumAPIVersion="1.4.14")]
public sealed class Plugin(ISwiftlyCore core):BasePlugin(core)
{
    private const string Workshop="3444502246";
    private static readonly HashSet<string> Names=new(StringComparer.Ordinal)
    {
        "facade.asite","facade.backalley","facade.ashipping","facade.trampa","facade.tspawn",
        "facade.trampb","facade.mid","facade.bsite","facade.connector","facade.ctspawn",
        "facade.ctahall","facade.office","facade.reception"
    };
    private readonly HashSet<int> owned=[];
    private bool active;
    private int generation;
    private string? error;
    private bool Target()=>Core.Engine.WorkshopId==Workshop;

    public override void Load(bool hotReload)
    {
        active=true;
        Core.Event.OnMapLoad+=MapLoad;
        Core.Event.OnMapUnload+=MapUnload;
        Core.GameEvent.HookPost<EventRoundStart>(_=>{Apply();return HookResult.Continue;});
        Schedule();
    }
    private void Schedule()
    {
        int serial=generation;
        Core.Scheduler.NextWorldUpdate(()=>{if(active&&serial==generation)Apply();});
        Core.Scheduler.DelayBySeconds(1,()=>{if(active&&serial==generation)Apply();});
    }
    private void MapLoad(IOnMapLoadEvent _){generation++;owned.Clear();error=null;Schedule();}
    private void MapUnload(IOnMapUnloadEvent _){generation++;owned.Clear();error=null;}
    private CEnvSoundscape[] Sources()=>Core.EntitySystem.GetAllEntitiesByDesignerName<CEnvSoundscape>("env_soundscape")
        .Where(e=>e.IsValid&&Names.Contains(e.SoundscapeName))
        .Concat(Core.EntitySystem.GetAllEntitiesByDesignerName<CEnvSoundscapeProxy>("env_soundscape_proxy")
            .Where(e=>e.IsValid&&e.ProxySoundscape.Value is {IsValid:true} parent&&Names.Contains(parent.SoundscapeName))
            .Select(e=>e.As<CEnvSoundscape>())).ToArray();
    private void Apply()
    {
        if(!active||!Target())return;
        try
        {
            foreach(var source in Sources())
                if(!source.Disabled){owned.Add(source.SoundscapeEntityListId);source.Disabled=true;}
            error=null;
        }
        catch(Exception exception){error=exception.GetType().Name;Core.Logger.LogError(exception,"Facade background soundscape change failed");}
    }
    public override void Unload()
    {
        active=false;generation++;
        Core.Event.OnMapLoad-=MapLoad;
        Core.Event.OnMapUnload-=MapUnload;
        if(Target())foreach(var source in Sources())if(owned.Contains(source.SoundscapeEntityListId)&&source.Disabled)source.Disabled=false;
        owned.Clear();
    }
    [Command("lplk_facade_sounds")]
    public void Status(ICommandContext context)
    {
        if(context.IsSentByPlayer||context.Sender is not null||context.Args.Length!=0)return;
        var sources=Target()?Sources():[];
        context.Reply("LPLK_FACADE_SOUNDS "+JsonSerializer.Serialize(new{version="0.1.1",workshopId=Core.Engine.WorkshopId,target=Target(),matched=sources.Length,primary=sources.Count(e=>e.DesignerName=="env_soundscape"),proxies=sources.Count(e=>e.DesignerName=="env_soundscape_proxy"),disabled=sources.Count(e=>e.Disabled),changed=owned.Count,error}));
    }
}
