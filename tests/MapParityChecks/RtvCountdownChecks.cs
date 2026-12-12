using LPLK_Maps;
using SwiftlyS2.Shared.Players;

static class RtvCountdownChecks
{
    public static void Run(Action<bool,string> check, MapSettings settings)
    {
        foreach (int delay in new[]{0,1,2,3,5,10,60})
        {
            var c=new MapChangeCountdown();c.Prepare("de_test",delay);
            check(!c.Running&&c.Tick(10000)==(null,false),"No countdown before map readiness");
            c.Start(10000);int seconds=Math.Max(3,delay);
            var initial=c.Tick(10000);
            check(initial.Seconds==seconds&&initial.Alert==(seconds==3),"Configured delay with minimum three seconds");
            check(c.Tick(10001).Seconds is null,"No repeated center message within same second");
            long boundary=10000+(seconds-3)*1000;
            var warning=c.Tick(boundary);
            check(c.AlertSent&&c.Deadline==10000+seconds*1000,"Alert window matches deadline");
            check(!c.Tick(boundary+1).Alert,"One alert per countdown");
            check(c.Tick(c.Deadline).Seconds is null,"No misleading zero-second display");
        }
        var timer=new MapChangeCountdown();timer.Prepare("de_test",10);timer.Start(1000);
        var late=timer.Tick(16000);
        check(late==(3,true)&&timer.Deadline==19000,"Late game tick still gives a full three-second warning");
        timer.Pause();check(!timer.Running&&!timer.AlertSent&&timer.MapId=="de_test","Map preparation pauses and invalidates warning");
        timer.Start(20000);check(timer.Tick(20000).Seconds==10,"Readiness restarts a complete countdown");
        check(timer.Tick(27000).Alert,"Restarted countdown emits a new timely alert");
        timer.Reset();check(timer.MapId is null&&timer.Tick(90000)==(null,false),"Reset cancels stale timer");

        foreach(bool roundEnd in new[]{false,true})
        using(var w=new World(settings with{RtvAtRoundEnd=roundEnd,ChangeDelaySeconds=5}))
        {
            var map=MapPolicy.CaptureMeasurement(new MapEntry{Id="de_countdown",Name="Countdown"},16,16,0,0);
            map=MapPolicy.ApproveLimits(map,map.LimitProposal!.Signature);
            w.Set("maps",new List<MapEntry>{map});w.Set("installed",new HashSet<string>{map.Id});
            var reason=Enum.Parse(typeof(Plugin).GetNestedType("Reason",System.Reflection.BindingFlags.NonPublic)!,"Rtv");
            check((bool)w.Call("BeginVote",reason,null,null)!,"Actual RTV vote starts");
            w.Call("CastBallot",w.Menu.Player,map);w.Call("FinishVote");
            var c=w.Get<MapChangeCountdown>("rtvCountdown");
            if(roundEnd)
            {
                check(w.Get<bool>("changeAtRoundEnd")&&w.Get<MapEntry?>("pending") is null&&!c.Running,"RTV waits for round end without early countdown");
                w.Call("Schedule",map,2,false,false,null,null);
            }
            check(c.MapId==map.Id&&!c.Running,"Actual RTV winner marks pending countdown");
            var messages=new List<(MessageType Type,string Text)>();var old=w.Menu.ServiceOverride!;
            w.Menu.ServiceOverride=(m,a)=>m.Name=="SendMessage"?Capture(a!):old(m,a);
            (bool,object?) Capture(object?[] args){messages.Add(((MessageType)args[0]!, (string)args[1]!));return(true,null);}
            w.Call("IssuePending");
            check(c.Running&&c.DelaySeconds==(roundEnd?3:5)&&w.Menu.Commands.Count==0,"Ready target begins timer without issuing changelevel");
            check(messages.Any(m=>m.Type==MessageType.Center&&m.Text.Contains("Countdown")),"Center countdown contains target map");
            w.Call("IssuePending");check(w.Menu.Commands.Count==0,"Early transition attempts cannot skip countdown");
            // Advance the policy clock without sleeping; exercise the actual broadcast and dispatch paths.
            messages.Clear();long now=Environment.TickCount64;c.Start(now-10000);
            long alertAt=c.Deadline-3000;
            w.Call("TickRtvCountdown",alertAt);w.Call("TickRtvCountdown",alertAt+500);
            check(messages.Count(m=>m.Type==MessageType.Alert)==1&&messages.Any(m=>m.Type==MessageType.Alert&&m.Text.Contains("3 Sekunden")),"Actual alert channel receives one three-second warning");
            w.Call("IssuePending");
            check(w.Menu.Commands.Count(x=>x=="changelevel de_countdown")==1&&w.Get<bool>("transitionIssued")&&!c.Running,"Actual map command follows expired warning window once");
            w.Call("TickRtvCountdown",now+30000);
            check(messages.Count(m=>m.Type==MessageType.Alert)==1,"No alert after command handoff");
        }
        using(var w=new World(settings))
        {
            var map=new MapEntry{Id="de_test",Name="Test"};w.Set("maps",new List<MapEntry>{map});w.Set("installed",new HashSet<string>{map.Id});
            w.Call("Schedule",map,0,false,false,null,null);
            check(w.Get<MapChangeCountdown>("rtvCountdown").MapId is null,"Non-RTV transition retains original delay");
            w.Set("pending",null);w.Set("rtvSelectedMapId",map.Id);w.Set("nextMap",map);w.Call("Schedule",map,5,false,false,null,null);w.Call("IssuePending");
            w.Call("PauseRtvCountdown");check(!w.Get<MapChangeCountdown>("rtvCountdown").Running,"Actual readiness failure stops center countdown");
            w.Call("IssuePending");check(w.Get<MapChangeCountdown>("rtvCountdown").Running,"Readiness recovery starts again");
            w.Call("Schedule",map,0,false,false,null,"map_command");
            check(w.Get<MapChangeCountdown>("rtvCountdown").MapId is null&&w.Get<MapEntry>("pending").Id==map.Id,"Admin replacement cancels RTV countdown and keeps new request");
            w.Set("pending",null);w.Set("rtvSelectedMapId",map.Id);w.Call("Schedule",map,5,false,false,null,null);
            w.Plugin.MapUnload(null!);
            check(w.Get<MapEntry?>("pending") is null&&w.Get<MapChangeCountdown>("rtvCountdown").MapId is null,"External map unload cancels old pending RTV request");
            w.Call("RtvCountdownProbe",w.Menu.Context);
            check(w.Menu.Commands.Count==0,"Player cannot trigger isolated native probe");
        }
    }
}
