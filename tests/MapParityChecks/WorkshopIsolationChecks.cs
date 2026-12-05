using System.Text.Json;
using LPLK_Maps;

static class WorkshopIsolationChecks
{
    public static void Run(Action<bool,string> check)
    {
        string Reply(params object[] rows)=>JsonSerializer.Serialize(new{response=new{publishedfiledetails=rows}});
        object Ok(string id,string name="Working",long revision=10)=>new{publishedfileid=id,result=1,title=name,consumer_app_id=730,tags=new[]{new{tag="Map"}},file_size=100,time_updated=revision};
        object Bad(string id,int result=9)=>new{publishedfileid=id,result};
        void Reject(string json,HashSet<string> expected,bool partial,string label)
        {bool rejected=false;try{WorkshopDetails.Parse(json,expected,partial);}catch(Exception e)when(e is InvalidDataException or JsonException or KeyNotFoundException){rejected=true;}check(rejected,label);}
        HashSet<string> ids=["100","200"];
        var partial=WorkshopDetails.Parse(Reply(Ok("100"),Bad("200")),ids,true);
        check(partial.Count==2&&partial[0].IsMap&&partial[1].Result==9,"Missing item does not discard working sibling");
        Reject(Reply(Ok("100"),Bad("200")),ids,false,"Single-download metadata remains strict");
        Reject(Reply(Ok("100")),ids,true,"Truncated response keeps previous pool by rejecting entire response");
        Reject(Reply(Ok("100"),Bad("300")),ids,true,"Unexpected failed item rejected");
        Reject(Reply(Bad("100"),Bad("100")),ids,true,"Duplicate failed rows rejected");
        Reject(Reply(Ok("100"),Bad("100")),ids,true,"Duplicate mixed rows rejected");
        Reject("{",ids,true,"Malformed JSON rejected");
        var denied=WorkshopDetails.Parse(Reply(Bad("100",15),Bad("200",2)),ids,true);
        check(denied.Select(i=>i.Result).SequenceEqual(new[]{15,2}),"Per-item transient and denied responses isolated without inventing map metadata");
        var known=new MapEntry{Id="200",Name="Factory",WorkshopUpdated=10,DownloadBytes=200,RemoteMapVerified=true,SourceFolder="factory",MinPlayers=1,MaxPlayers=20,ConfiguredMaxPlayers=20,MeasuredAt=DateTimeOffset.UtcNow,TSpawns=10,CtSpawns=10,BombSites=0,Hostages=0,MeasurementVersion=2,ApprovedLimitSignature="keep"};
        var stock=new MapEntry{Id="de_dust2",Name="Dust II",Enabled=false};
        var merged=WorkshopDetails.Merge([new(){Id="100",Name="Old",Enabled=false,Removed=true},known,stock],partial);
        var failed=merged.Single(m=>m.Id=="200");
        check(failed==known with{WorkshopResult=9,RemoteMapVerified=false},"Failure preserves membership, name, limits, measurements and source folder");
        check(merged.Single(m=>m.Id=="100") is {Enabled:false,Removed:true,Name:"Working"},"Successful sibling keeps manual disable and tombstone");
        check(merged.Single(m=>m.Id==stock.Id)==stock,"Built-in map untouched");
        check(!MapPolicy.AdminSelectable(failed,true,true),"Installed failed map excluded from admin selection");
        check(MapPolicy.Eligible([failed],"de_other","",1,[],0).Count==0,"Failed map excluded from votes and nomination candidates");
        check(!MapPolicy.EmptyMapEligible(failed,new(){MeasurementOnly=false,UseConfiguredMapLimits=true},new HashSet<string>{"200"}),"Failed cached map excluded from automatic empty rotation");
        using(var world=new World(new(){MeasurementOnly=false,UseConfiguredMapLimits=true}))
        {
            world.Set("maps",new List<MapEntry>{failed});world.Set("installed",new HashSet<string>{"200"});
            check(!(bool)world.Call("Available",failed)!,"Actual plugin availability rejects failed installed map");
            check(!(bool)world.Call("AdminAvailable",failed)!,"Actual admin availability rejects failed installed map");
            world.Set("pending",known);world.Set("nextMap",known);world.Call("IssuePending");
            check(world.Get<MapEntry?>("pending") is null&&world.Get<MapEntry?>("nextMap") is null,"Previously queued map cancelled when fresh catalogue marks it unavailable");
        }
        var recovered=WorkshopDetails.Merge([failed with{Enabled=false,Removed=true}],WorkshopDetails.Parse(Reply(Ok("200","Restored")),new HashSet<string>{"200"},true)).Single();
        check(recovered.WorkshopResult==1&&recovered.RemoteMapVerified,"Successful retry clears technical failure");
        check(!recovered.Enabled&&recovered.Removed&&recovered.ApprovedLimitSignature==known.ApprovedLimitSignature&&recovered.MeasuredAt==known.MeasuredAt,"Recovery never clears manual restrictions or unchanged measurements");
        check(WorkshopDetails.Merge([],partial).Count==1,"Unknown unavailable item does not create fake map or NEW activation");
        check(!WorkshopDetails.Merge([failed],[]).Single().InPool,"Actual collection removal still removes membership");
        check(JsonSerializer.Deserialize<MapEntry>("{\"Id\":\"200\",\"Name\":\"Legacy\"}")!.WorkshopResult==1,"Old catalogues retain previous availability");
        var changed=WorkshopDetails.Merge([failed],WorkshopDetails.Parse(Reply(Ok("200","New revision",11)),new HashSet<string>{"200"},true)).Single();
        check(changed.WorkshopResult==1&&changed.MeasuredAt is null,"Recovered changed revision still needs renewed measurements");
    }
}
