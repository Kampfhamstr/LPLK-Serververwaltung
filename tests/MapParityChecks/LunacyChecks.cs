using LPLK_Maps;
using SwiftlyS2.Shared.Commands;
using System.Text.Json;

static class LunacyChecks
{
    public static void Run(Action<bool,string> check, MapSettings settings)
    {
        var choices=Enumerable.Range(1,6).Select(i=>new MapEntry{Id="de_map"+i,Name="Map "+i}).ToArray();
        foreach(bool balanced in new[]{false,true})
        {
            var selected=MapPolicy.CandidateSelection(choices,new HashSet<string>{"de_map1"},3,balanced,new HashSet<string>{"de_map5","de_map6"});
            check(selected.Select(m=>m.Id).SequenceEqual(new[]{"de_map1","de_map5","de_map6"}),"NEW maps fill ballot before ordinary candidates while retaining nominations");
            var markers=new NewMapMarkers(new(){["de_map5"]=DateTimeOffset.UtcNow,["de_map6"]=DateTimeOffset.UtcNow});
            check(markers.OrderNominations(selected,DateTimeOffset.UtcNow).Select(m=>m.Id).SequenceEqual(new[]{"de_map5","de_map6","de_map1"}),"NEW ballot rows appear at the top");
        }
        var vote = new LunacyVote();
        check(!vote.Start("de_dust2", [1,2], 100), "No gravity question for other winners");
        check(!vote.Start(LunacyVote.MapId, [], 100), "Empty server cannot approve low gravity");
        foreach (var pair in new[] { (true,true), (true,false), (false,false) })
        {
            check(vote.Start(LunacyVote.MapId, [1,2], 100), "Lunacy winner starts follow-up");
            int serial = vote.Serial;
            check(!vote.Start(LunacyVote.MapId, [1,2], 200), "Active vote cannot be replaced");
            check(!vote.Cast(3,true,200,serial), "Late join cannot enter original electorate");
            check(vote.Cast(1,pair.Item1,200,serial) && !vote.Cast(1,!pair.Item1,201,serial), "One ballot per voter");
            check(vote.Cast(2,pair.Item2,200,serial), "Second ballot accepted");
            check(!vote.Finish(30099,[1,2]) && vote.Finish(30100,[1,2]), "Thirty-second boundary");
            check(vote.Accepted == (pair.Item1 && pair.Item2), "Strict majority; tie and no rejected");
            check(!vote.Cast(1,true,30100,serial), "Closed ballot rejects stale click");
            vote.Reset();
        }
        vote.Start(LunacyVote.MapId,[1,2,3],0);vote.Cast(1,true,1,vote.Serial);vote.Cast(2,true,1,vote.Serial);vote.Cast(3,false,1,vote.Serial);
        vote.Finish(30000,[2,3]);check(!vote.Accepted && vote.Yes==1 && vote.No==1,"Disconnected voter is excluded");
        vote.Reset();vote.Start(LunacyVote.MapId,[1,2],0);vote.Finish(30000,[1,2]);check(!vote.Accepted,"No ballots means normal gravity");
        vote.Reset();vote.Start(LunacyVote.MapId,[1,2],0);vote.Cast(1,true,1,vote.Serial);vote.Finish(30000,[1,2]);check(vote.Accepted,"Missing answer is abstention");
        int old = vote.Serial;vote.Reset();vote.Start(LunacyVote.MapId,[1],0);check(!vote.Cast(1,true,1,old)&&!vote.Cast(1,true,30000,vote.Serial),"Old and deadline clicks cannot count");

        foreach (var (yes, failDelayLookup) in new[] {(true,false),(false,false),(true,true)})
        using (var world = new World(settings with {RtvAtRoundEnd=false}))
        {
            var map = MapPolicy.CaptureMeasurement(new MapEntry{Id=LunacyVote.MapId,Name="Lunacy"},16,16,0,0);
            map=MapPolicy.ApproveLimits(map,map.LimitProposal!.Signature);
            world.Set("maps",new List<MapEntry>{map});world.Set("installed",new HashSet<string>{map.Id});
            world.Limits["sv_gravity"]=800f;world.Limits["mp_match_restart_delay"]=10;
            if (failDelayLookup)
            {
                var existing = world.Menu.ServiceOverride!;
                world.Menu.ServiceOverride=(m,a) => m.Name=="Find" && a?[0] is "mp_match_restart_delay"
                    ? throw new InvalidOperationException("Injected native ConVar type error") : existing(m,a);
            }
            world.Set("lunacyRuntimeReady",true);
            var reason=Enum.Parse(typeof(Plugin).GetNestedType("Reason",System.Reflection.BindingFlags.NonPublic)!,"Rtv");
            check((bool)world.Call("BeginVote",reason,null,null)!,"Actual mapvote starts");
            world.Call("CastBallot",world.Menu.Player,map);world.Call("FinishVote");
            var followup=world.Get<LunacyVote>("lunacyVote");
            check(followup.Active&&world.Get<MapEntry?>("pending") is null,"Lunacy result postpones immediate RTV transition");
            check(world.Menu.Labels.Count==2&&world.Menu.Labels.Any(x=>x.Contains("Ja"))&&world.Menu.Labels.Any(x=>x.Contains("Nein")),"Actual menu offers numbered Ja/Nein");
            check(world.Limits["mp_match_restart_delay"].Equals(failDelayLookup ? 10 : 40), "Integer delay extends to 40 when available without blocking the menu on lookup failure");
            var button=world.Menu.FindExact(yes?"Ja":"Nein");world.Menu.Click(button).GetAwaiter().GetResult();
            check(world.Limits["sv_gravity"].Equals(800f),"Voting never changes current map gravity");
            world.Call("MatchEnded");check(world.Get<MapEntry?>("pending") is null,"Match end waits for follow-up");
            world.Call("TickLunacy",followup.Deadline);
            check(world.Get<bool>("lunacyApplyOnLoad")==yes&&world.Get<MapEntry>("pending").Id==map.Id,"Decision carries to selected transition");
            check(world.Limits["mp_match_restart_delay"].Equals(10),"Temporary integer match delay restored");
            world.Menu.Click(button).GetAwaiter().GetResult();check(followup.Accepted==yes,"Old menu cannot alter completed result");
        }
        using (var world = new World(settings))
        {
            const string delay = "mp_match_restart_delay";
            world.Limits[delay]=10;
            world.Call("HoldLunacyRestartDelay");
            world.Limits[delay]=22;
            world.Call("RestoreLunacyRestartDelay");
            check(world.Limits[delay].Equals(22),"Restoration preserves an intervening administrative change");
            world.Limits[delay]=45;
            world.Call("HoldLunacyRestartDelay");world.Call("RestoreLunacyRestartDelay");
            check(world.Limits[delay].Equals(45),"A longer existing delay remains untouched");

            world.Menu.OnlinePlayers=[];
            world.Limits["hostport"]=27020;world.Limits[delay]=10;
            File.WriteAllText(Path.Combine(world.Menu.DataDirectory,"lunacy-test.json"),JsonSerializer.Serialize(new
            {
                server="89450e53-b4c5-4511-a4f6-82696809154b",expires=DateTimeOffset.UtcNow.AddMinutes(2)
            }));
            string? reply=null;
            var context=Proxy.Make<ICommandContext>((m,a) => {if(m.Name=="Reply")reply=(string)a![0]!;return Proxy.Empty(m.ReturnType);});
            world.Call("LunacyProbe",context,"delay");
            const string marker="LPLK_LUNACY_DELAY ";
            check(reply?.StartsWith(marker)==true,"Test-only delay step emits dedicated native receipt");
            using var receipt=JsonDocument.Parse(reply![marker.Length..]);
            check(receipt.RootElement.GetProperty("verified").GetBoolean()&&receipt.RootElement.GetProperty("held").GetInt32()==40&&
                world.Limits[delay].Equals(10),"Authorized empty test probe exercises the real hold and restores the baseline");
        }
        using (var world = new World(settings))
        {
            world.Limits["sv_gravity"]=800f;
            world.Limits["sv_airaccelerate"]=12f;world.Limits["sv_maxspeed"]=320f;world.Limits["sv_friction"]=5.2f;
            world.Limits["sv_enablebunnyhopping"]=false;world.Limits["sv_autobunnyhopping"]=false;
            var original=new Dictionary<string,object>(world.Limits);
            world.Call("ApplyLunacyGravity",new object?[]{null});check(world.Limits["sv_gravity"].Equals(800f),"Other map cannot acquire low gravity");
            world.Workshop=LunacyVote.MapId;world.Call("ApplyLunacyGravity",new object?[]{null});
            check(world.Limits["sv_gravity"].Equals(230f),"Lunacy applies Flying Scoutsman gravity 230");
            check(world.Limits["sv_airaccelerate"].Equals(20000f)&&world.Limits["sv_maxspeed"].Equals(420f)&&world.Limits["sv_friction"].Equals(4f)&&world.Limits["sv_enablebunnyhopping"].Equals(true)&&world.Limits["sv_autobunnyhopping"].Equals(false),"Flying Scoutsman air control and movement applied");
            world.Call("RestoreLunacyGravity");check(original.All(pair=>world.Limits[pair.Key].Equals(pair.Value)),"Map exit restores every original movement value");
            world.Call("ApplyLunacyGravity",new object?[]{null});world.Limits["sv_gravity"]=600f;
            world.Limits["sv_airaccelerate"]=100f;
            world.Call("RestoreLunacyGravity");check(world.Limits["sv_gravity"].Equals(600f)&&world.Limits["sv_airaccelerate"].Equals(100f)&&world.Limits["sv_friction"].Equals(5.2f),"Later admin movement preserved while owned values restored");
            world.Limits["sv_airaccelerate"]=12f;
            world.Limits["sv_gravity"]=800f;world.IgnoreSet="sv_gravity";world.Call("ApplyLunacyGravity",new object?[]{null});
            check(world.Get<float?>("lunacyOriginalGravity") is null&&world.Get<string?>("lunacyError") is not null,"Rejected native setter is not reported as success");
            check(original.All(pair=>world.Limits[pair.Key].Equals(pair.Value)),"Partial native write rolls every changed movement value back");
            world.IgnoreSet="sv_airaccelerate";world.Call("ApplyLunacyGravity",new object?[]{null});
            check(original.All(pair=>world.Limits[pair.Key].Equals(pair.Value))&&world.Get<float?>("lunacyOriginalGravity") is null,"Air control setter rejection rolls gravity back too");
            world.IgnoreSet=null;world.Limits.Remove("sv_friction");world.Call("ApplyLunacyGravity",new object?[]{null});
            check(world.Limits["sv_gravity"].Equals(800f)&&world.Get<float?>("lunacyOriginalGravity") is null,"Missing cvar prevents partial movement activation");
        }
    }
}
