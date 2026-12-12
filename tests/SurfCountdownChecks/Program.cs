using System.Reflection;
using LPLK_Surf;
using SwiftlyS2.Shared.Players;

int checks=0;
void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;}
var world=new MenuWorld();var messages=new List<(MessageType Type,string Text)>();var timers=new List<CancellationTokenSource>();
world.ServiceOverride=(m,a)=>
{
    if(m.Name=="SendMessage"){messages.Add(((MessageType)a![0]!,(string)a[1]!));return(true,null);}
    if(m.Name=="DelayBySeconds"){var t=new CancellationTokenSource();timers.Add(t);return(true,t);}
    if(m.Name=="get_GlobalVars")throw new InvalidOperationException("No native world in this fixture");
    return(false,null);
};
var plugin=new Plugin(world.Core);
var flags=BindingFlags.NonPublic|BindingFlags.Instance;
void Set(string name,object? value)=>typeof(Plugin).GetField(name,flags)!.SetValue(plugin,value);
T Get<T>(string name)=>(T)typeof(Plugin).GetField(name,flags)!.GetValue(plugin)!;
object? Call(string name,params object?[] values)=>typeof(Plugin).GetMethod(name,flags)!.Invoke(plugin,values);
var map=new WorkshopMap("123456","Surf Test",MapCategory.Surf,"surf_test");
var timer=Get<LPLK_Maps.MapChangeCountdown>("rtvCountdown");
foreach(int delay in new[]{0,3,5,60})
{
    messages.Clear();timer.Prepare(map.Id,delay);
    Check((bool)Call("AwaitRtvCountdown",map,10000L)!,"Ready map starts countdown and waits");
    Check(messages.Count(m=>m.Type==MessageType.Center)==1&&messages[0].Text.Contains("Surf Test"),"Center carries selected map");
    Check((bool)Call("AwaitRtvCountdown",map,10001L)!&&messages.Count(m=>m.Type==MessageType.Center)==1,"No duplicate center message");
    long end=10000+Math.Max(3,delay)*1000;
    Call("AwaitRtvCountdown",map,end-3000);
    Check(messages.Count(m=>m.Type==MessageType.Alert)==1&&messages.Single(m=>m.Type==MessageType.Alert).Text.Contains("3 Sekunden"),"One three-second alert");
    Check((bool)Call("AwaitRtvCountdown",map,end-1)!,"Does not release map before deadline");
    Check(!(bool)Call("AwaitRtvCountdown",map,end)!&&timer.MapId is null,"Releases one transition at deadline");
}
messages.Clear();timer.Prepare(map.Id,5);timer.Start(1000);
Check((bool)Call("AwaitRtvCountdown",map,10000L)!&&timer.Deadline==13000,"Late timer gives full warning interval");
timer.Pause();Call("AwaitRtvCountdown",map,20000L);
Check(timer.Deadline==25000&&!timer.AlertSent,"Readiness failure restarts full countdown");
Set("_mapChangeScheduled",true);Set("_mapChangeAttempt",0);Set("_nextMap",map);
Call("CancelDelayed");Check(timer.MapId is null&&!Get<bool>("_mapChangeScheduled")&&Get<WorkshopMap?>("_nextMap") is null,"Foreign map/config/unload cancels pending RTV");
timer.Prepare(map.Id,3);Set("_mapChangeScheduled",true);plugin.RtvMapUnload(null!);
Check(timer.MapId is null&&!Get<bool>("_mapChangeScheduled"),"Map unload cancels before the next map finishes loading");
Check(!(bool)Call("AwaitRtvCountdown",map,30000L)!,"Non-RTV transition keeps original timing");
foreach(bool rtv in new[]{false,true})
{
    Call("CancelDelayed");Set("_mapChangeScheduled",false);Set("voteFromRtv",rtv);
    Set("_voteCandidates",new List<WorkshopMap>{map});Set("_voteChangesAtMapEnd",false);
    Call("FinishVote");
    Check(Get<bool>("_mapChangeScheduled")&&(timer.MapId==map.Id)==rtv,"Actual vote result only arms countdown for RTV");
}
Call("CancelDelayed");Check(timers.All(t=>t.IsCancellationRequested),"Scheduled work cancelled with lifetime");
Check(world.Commands.Count==0,"Countdown does not issue early engine commands");
Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new{checks,result="passed",nativeEngineMocked=true,clientAcceptancePending=true}));
