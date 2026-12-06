using System.Reflection;
using System.Text.Json;
using LPLK.Common;
using LPLK_Statistics;
using LPLK_Demos;
using SwiftlyS2.Shared;
using SwiftlyS2.Core.Menus.OptionsBase;
if(args is ["--archive-write-window"]){await ArchiveWriteWindowChecks.RunAsync();return;}
int checks=0;void Check(bool ok,string label){checks++;if(!ok)throw new Exception(label);}
T Field<T>(object p,string n)=>(T)p.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(p)!;
void Set(object p,string n,object? v)=>p.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(p,v);
void Refresh(object p){RoundFileStore.RefreshForChecks().GetAwaiter().GetResult();Set(p,p is LPLK_Statistics.Plugin?"nextStatus":"nextTick",0L);p.GetType().GetMethod("Tick")!.Invoke(p,null);DisplayChecks.Settle(p);}
object? Invoke(object p,string n,params object?[] a)=>p.GetType().GetMethod(n,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(p,a);
string root=Path.Combine(Environment.GetEnvironmentVariable("LPLK_BUILD_ROOT")!,"RecordingMaintenanceChecks","test-data");
MenuWorld World<T>(string name,T settings){var w=new MenuWorld{DataDirectory=Path.Combine(root,name),RejectEntityAccess=true};Directory.CreateDirectory(w.DataDirectory);AtomicJson.Write(Path.Combine(w.DataDirectory,"settings.json"),settings);w.Permissions.Add("lplk.admin");return w;}
ISwiftlyCore Core(MenuWorld w)
{
 object? Hooks(MethodInfo m,object?[]? a)=>m.ReturnType.IsInterface?Proxy.Make(m.ReturnType,Hooks):Proxy.Empty(m.ReturnType);
 return Proxy.Make<ISwiftlyCore>((m,a)=>m.Name=="get_GameHooks"?Proxy.Make(m.ReturnType,Hooks):m.Invoke(w.Core,a));
}
async Task Click(MenuWorld w,string text){RoundFileStore.RefreshForChecks().GetAwaiter().GetResult();for(int page=0;page<5;page++){try{await w.Click(w.FindExact(text));return;}catch(InvalidOperationException)when(w.Labels.Any(l=>l.Contains("Nächste Seite"))){await w.Click(w.FindExact("Nächste Seite"));}}throw new Exception("Missing menu: "+text);}
void Input(MenuWorld w,string text,bool accepted=true)=>Check(((InputMenuOption)w.Current!.Options[0]).SetValue(w.Player,text)==accepted,"Input validation "+text);
string PathFor(MenuWorld w)=>Path.Combine(w.DataDirectory,"settings.json");
void CheckFiles(object plugin,MenuWorld world)
{
 RoundFileStore.FlushForChecks().GetAwaiter().GetResult();
 var pair=(Plugin:plugin,World:world);
 string path=PathFor(pair.World),good=File.ReadAllText(path);
 foreach(string bad in new[]{"null","[]","{\"Unknown\":true}",new string(' ',65537)}){File.WriteAllText(path,bad);Refresh(pair.Plugin);Check(Field<string?>(pair.Plugin,"reloadError") is not null&&File.ReadAllText(path)==bad,"Invalid content rejected without overwrite");}
 File.WriteAllText(path,good);Refresh(pair.Plugin);Check(Field<string?>(pair.Plugin,"reloadError") is null,"Corrected file recovers");
 string status=Path.Combine(pair.World.DataDirectory,"status.json");File.Delete(status);Directory.CreateDirectory(status);Refresh(pair.Plugin);Check(Field<bool>(pair.Plugin,"statusWriteFailed"),"Status failure handled without aborting tick");Directory.Delete(status);Refresh(pair.Plugin);Check(!Field<bool>(pair.Plugin,"statusWriteFailed"),"Status recovery");
 foreach(var menu in pair.World.AllMenus){Check(menu.Configuration.MaxVisibleItems==5,"Compact menu");foreach(var back in menu.Options.Where(o=>o.Text.EndsWith("Zurück</font>")))Check(!System.Text.RegularExpressions.Regex.IsMatch(back.Text,@"\d+[.)]"),"Unnumbered back");}
}
var sw=World("statistics",new StatisticsSettings());var data=new StatsData();data.Players[12]=new(){Name="fixture",LastSeen=DateTimeOffset.Parse("2026-10-01T00:00:00Z"),Pvp=new(){Shots=500,Kills=50,Headshots=20},Bots=new(){Shots=200,Hits=100,Kills=20},Weapons=new(){["ak47"]=13},Hud=false,Extra=new(){BombsPlanted=3,BombsDefused=2}};
string statsPath=Path.Combine(sw.DataDirectory,"statistics.json");AtomicJson.Write(statsPath,data);string originalData=File.ReadAllText(statsPath);
var stats=new LPLK_Statistics.Plugin(Core(sw));stats.Load(false);Refresh(stats);Check(sw.EntityAccesses==0,"Cold tick avoids native rules");stats.MapLoad(null!);stats.MapUnload(null!);Refresh(stats);Check(sw.EntityAccesses==0,"Map-unload tick avoids native rules");
StatisticsSettings S()=>Field<StatisticsSettings>(stats,"settings");var shots=Field<ShotLedger>(stats,"shots");shots.Fire("session","ak47",100,true);
File.WriteAllText(PathFor(sw),JsonSerializer.Serialize(S()));Refresh(stats);Check(shots.Hurt("session","ak47",101,false,true).Hit,"Formatting-only edit preserves pending shot");
stats.Status(sw.Context);await Click(sw,"Topplätze: 10");Input(sw,"101",false);Input(sw,"100");Check(S().TopCount==100,"Full ranking range");
await Click(sw,"PvP-Schüsse: 250");Input(sw,"2147483647");Check(S().MinShots==int.MaxValue,"Original positive integer range preserved");
stats.Status(sw.Context);await Click(sw,"Kopfquote: 0.35");Input(sw,"0,45");Check(S().HeadshotWeight==.45,"Comma decimal for ranking weight");
stats.Status(sw.Context);await Click(sw,"Punktegrenze · Kill-Effizienz: 0.2");Input(sw,"0",false);Input(sw,"0.3");Check(S().FullKillEfficiency==.3,"Positive score denominator");
stats.Status(sw.Context);await Click(sw,"Anzeigezeit (ms): 2500");Input(sw,"10000");await Click(sw,"Unbekanntes Feuer: molotov");Check(S().UnknownInferno=="incgrenade","Original fallback choices accessible");
stats.Status(sw.Context);await Click(sw,"Teamschaden: False");Check(S().ShowFriendlyDamage,"Previously config-only damage choice");
stats.Status(sw.Context);AtomicJson.Write(PathFor(sw),S() with{PvpEnabled=false,MinBotKills=333});await Click(sw,"PvP: True");Check(S() is {PvpEnabled:true,MinBotKills:333},"Stale toggle preserves newer independent value");
shots.Fire("another","ak47",100,true);DateTime stamp=File.GetLastWriteTimeUtc(PathFor(sw));AtomicJson.Write(PathFor(sw),S() with{TopCount=87});File.SetLastWriteTimeUtc(PathFor(sw),stamp);Refresh(stats);Check(S().TopCount==87&&!shots.Hurt("another","ak47",101,false,true).Hit,"Same timestamp rule change clears only transient attribution");
Check(File.ReadAllText(statsPath)==originalData,"Durable player counters/preferences remain byte-identical");
Set(stats,"weaponExportTask",Task.FromResult(1L));Set(stats,"weaponCapture",new WeaponRankingCapture(data,S()));stats.Status(sw.Context);await Click(sw,"PvP: True");Check(Field<WeaponRankingCapture?>(stats,"weaponCapture") is null&&Field<bool>(stats,"killSavePending"),"Configuration change discards pending old capture and schedules fresh export at round end");
CheckFiles(stats,sw);stats.Unload();var dw=World("demos",new DemoSettings());AtomicJson.Write(Path.Combine(dw.DataDirectory,"index.json"),new List<DemoRecord>());var demos=new LPLK_Demos.Plugin(dw.Core);demos.Load(false);Check(dw.EntityAccesses==0,"Demo cold load avoids native world");Set(demos,"mapReady",false);
var archive=Field<DemoArchive>(demos,"archive");var rec=new DemoRecord{File="lplk_20261019_100000_0123456789abcdef0123456789abcdef.dem",State="recording",MinimumSeconds=5,DeleteUnrequested=true,Requested=true,Requests=1};archive.Records.Add(rec);archive.Save();Directory.CreateDirectory(Path.GetDirectoryName(archive.PathFor(rec.File))!);File.WriteAllBytes(archive.PathFor(rec.File),"PBDEMS2\0fixture-data-demo"u8.ToArray());Set(demos,"recording",rec);Set(demos,"startAt",Environment.TickCount64-12000);Field<HashSet<ulong>>(demos,"requesters").Add(12);
DemoSettings D()=>Field<DemoSettings>(demos,"settings");
File.WriteAllText(PathFor(dw),JsonSerializer.Serialize(D()));Refresh(demos);Check(Field<DemoRecord?>(demos,"recording")==rec&&dw.Commands.Count==0,"Formatting-only edit does not stop active recording");
demos.Status(dw.Context);File.WriteAllText(PathFor(dw),"{\"RetentionHours\":0}");await Click(dw,"Bereinigung: True");Check(Field<DemoRecord?>(demos,"recording")==rec&&rec.Requested&&dw.Commands.Count==0&&File.ReadAllText(PathFor(dw)).Contains(":0"),"Invalid admin edit preserves active/requested recording and invalid file");
Set(demos,"mapReady",true);AtomicJson.Write(PathFor(dw),D() with{PrintRequests=false});await Click(dw,"Mindestlänge (s): 5");Input(dw,"3600");Check(D() is {MinimumSeconds:3600,PrintRequests:false}&&rec.MinimumSeconds==5&&rec.Requested,"Current recording retains start rules; input preserves external flag");
Check(Field<DemoRecord?>(demos,"recording") is null&&dw.Commands.SequenceEqual(new[]{"tv_stoprecord"})&&rec.State=="finalizing","Valid rule change ends recording once through existing engine command");
long now=Environment.TickCount64;Field<Dictionary<string,(long Size,long Stable,long Deadline)>>(demos,"finalizing")[rec.File]=(new FileInfo(archive.PathFor(rec.File)).Length,now-4000,now+30000);Refresh(demos);Thread.Sleep(50);Refresh(demos);Check(rec.State=="complete"&&File.Exists(archive.PathFor(rec.File))&&rec.Requests==1,"Requested recording finalizes using original minimum and request data");
await Click(dw,"Aufbewahrung (h): 72");Input(dw,"8760");demos.Status(dw.Context);await Click(dw,"Spielerschwelle: 1");Input(dw,"65",false);Input(dw,"64");await Click(dw,"Wartezeit (s): 300");Input(dw,"86400");Check(D() is {IdleSeconds:86400,IdlePlayerThreshold:64,RetentionHours:8760},"Full existing recorder ranges exposed");
demos.Status(dw.Context);await Click(dw,"Anfragehinweis: False");Check(D().PrintRequests,"Request announcement switch exposed");
CheckFiles(demos,dw);

demos.Status(dw.Context);await Click(dw,"Mindestlänge (s): 3600");var stale=(InputMenuOption)dw.Current!.Options[0];string configBytes=File.ReadAllText(PathFor(dw));dw.Permissions.Clear();stale.SetValue(dw.Player,"8");Check(File.ReadAllText(PathFor(dw))==configBytes,"Revoked permission blocks input");dw.Permissions.Add("lplk.admin");dw.Session++;stale.SetValue(dw.Player,"9");Check(File.ReadAllText(PathFor(dw))==configBytes,"Changed session blocks stale input");
bool badWeight=false;try{StatisticsSettings.Validate(S() with{HeadshotWeight=double.MaxValue,VolumeWeight=double.MaxValue});}catch(InvalidDataException){badWeight=true;}Check(badWeight,"Overflowing weight sum cannot produce invalid rank");
Check(double.IsFinite(StatPolicy.Rating(new(){Shots=5000,Kills=1000,Headshots=1000},new StatisticsSettings{HeadshotWeight=1e308,KillEfficiencyWeight=0,HeadshotEfficiencyWeight=0,VolumeWeight=0})),"Finite large weights avoid intermediate multiplication overflow");
demos.Unload();Check(File.ReadAllText(statsPath)==originalData&&archive.Records.Single().Requested&&sw.EntityAccesses==0&&dw.EntityAccesses==0,"Counters and demo request survive unload with no native probes");
// The real asynchronous exporter must not touch durable storage before the due time,
// must preserve sources on failure, and must never overwrite a conflicting archive.
string ramTest=Path.Combine(root,"ram-export");Directory.CreateDirectory(ramTest);
string ramInput=Path.Combine(ramTest,"ram"),ramOutput=Path.Combine(ramTest,"archive");Directory.CreateDirectory(ramInput);Directory.CreateDirectory(ramOutput);
string owned="lplk_20261025_203000_"+Guid.NewGuid().ToString("N")+".dem";
byte[] demoBytes=[.."PBDEMS2\0"u8.ToArray(),0,0,0,0,0,0,0,0,7,0,1,0,7,64,1,0,0,64,0];File.WriteAllBytes(Path.Combine(ramInput,owned),demoBytes);
var exporter=new RamExporter(ramInput,ramOutput);long due=Environment.TickCount64+1100;exporter.Enqueue(owned,due);exporter.Enqueue(owned,due);
await Task.Delay(100);Check(!File.Exists(Path.Combine(ramOutput,owned))&&File.Exists(Path.Combine(ramInput,owned)),"Durable demo transfer waits for the round-end delay");
exporter.Drain();Check(Environment.TickCount64>=due&&exporter.TryResult(out var complete)&&complete!.Error is null&&complete.Bytes==demoBytes.Length,"Delayed transfer confirms exact bytes");
Check(File.ReadAllBytes(Path.Combine(ramOutput,owned)).SequenceEqual(demoBytes)&&!File.Exists(Path.Combine(ramInput,owned))&&!exporter.TryResult(out _),"Duplicate enqueue publishes only once and then releases RAM");
string failing="lplk_20261025_203001_"+Guid.NewGuid().ToString("N")+".dem";File.WriteAllBytes(Path.Combine(ramInput,failing),demoBytes);
var blocked=new RamExporter(ramInput,ramOutput,()=>false);blocked.Enqueue(failing,Environment.TickCount64);blocked.Drain();Check(blocked.TryResult(out var failed)&&failed!.Error is not null&&File.Exists(Path.Combine(ramInput,failing))&&!File.Exists(Path.Combine(ramOutput,failing)),"Disk reserve prevents writes and retains the RAM original");
File.WriteAllBytes(Path.Combine(ramOutput,failing),"unrelated existing archive"u8.ToArray());exporter.Enqueue(failing,Environment.TickCount64);exporter.Drain();Check(exporter.TryResult(out var conflict)&&conflict!.Error is not null&&File.Exists(Path.Combine(ramInput,failing))&&File.ReadAllText(Path.Combine(ramOutput,failing))=="unrelated existing archive","Conflicting archives are never overwritten");
Check(!RamMount.Inspect(ramInput).Ready,"Ordinary directory cannot silently become a recording fallback");
var tvValues=new Dictionary<string,object>{{"tv_enable",false},{"tv_autorecord",true},{"tv_record_immediate",0}};
object? TvService(MethodInfo method,object?[]? args){
 if(method.Name!="Find"||args?[0] is not string name||!tvValues.ContainsKey(name))return Proxy.Empty(method.ReturnType);
 Check(method.GetGenericArguments().Single()==tvValues[name].GetType(),"Native SourceTV convars require their actual declared type");
 return Proxy.Make(method.ReturnType,(op,values)=>{if(op.Name=="get_Value")return tvValues[name];if(op.Name=="set_Value"){tvValues[name]=values![0]!;return null;}return Proxy.Empty(op.ReturnType);});
}
var tvCore=Proxy.Make<ISwiftlyCore>((m,a)=>m.Name=="get_ConVar"?Proxy.Make(m.ReturnType,TvService):Proxy.Empty(m.ReturnType));
var tvPlugin=new LPLK_Demos.Plugin(tvCore);Set(tvPlugin,"settings",new DemoSettings{RamRecording=true});Invoke(tvPlugin,"ConfigureTv");
Check((bool)tvValues["tv_enable"]&&!(bool)tvValues["tv_autorecord"]&&(int)tvValues["tv_record_immediate"]==1,"RAM recorder enables immediate SourceTV and disables duplicate automatic disk recordings");
Invoke(tvPlugin,"RestoreTv");Check(!(bool)tvValues["tv_enable"]&&(bool)tvValues["tv_autorecord"]&&(int)tvValues["tv_record_immediate"]==0,"Rollback restores the exact previous SourceTV values");
string missingFile="lplk_20261025_120000_"+Guid.NewGuid().ToString("N")+".dem";
Check(LPLK_Demos.Plugin.RamRecordCommand(ramInput,missingFile)=="tv_record \""+Path.Combine(ramInput,Path.GetFileNameWithoutExtension(missingFile))+"\"","RAM command uses the absolute bounded mount path");
var bufferedWorld=World("buffered-demo",new DemoSettings{RamRecording=true});var bufferedPlugin=new LPLK_Demos.Plugin(bufferedWorld.Core);bufferedPlugin.Load(false);
Set(bufferedPlugin,"mapReady",true);Set(bufferedPlugin,"ramDirectory",ramInput);Set(bufferedPlugin,"ramExporter",new RamExporter(ramInput,ramOutput));
Set(bufferedPlugin,"recording",new DemoRecord{File=missingFile,InRam=true});Invoke(bufferedPlugin,"Stop",false);
Check(bufferedWorld.Commands.Last()=="tv_stoprecord","An owned RAM recording is stopped even before its file is visible");
bufferedPlugin.Unload();

var kick=SwiftlyS2.Shared.ProtobufDefinitions.ENetworkDisconnectionReason.NETWORK_DISCONNECT_KICKED;
Check(LPLK_Demos.Plugin.ProtectTv(true,true,true,true,kick),"Unwanted active TV console kick is blocked");
Check(!LPLK_Demos.Plugin.ProtectTv(true,true,true,false,kick),"Real player kick remains functional");
Check(!LPLK_Demos.Plugin.ProtectTv(false,true,true,true,kick),"Unload permits TV disconnect");
foreach(var reason in Enum.GetValues<SwiftlyS2.Shared.ProtobufDefinitions.ENetworkDisconnectionReason>().Where(x=>x!=kick))Check(!LPLK_Demos.Plugin.ProtectTv(true,true,true,true,reason),"Other disconnect reason passes through");
using(var valid=new MemoryStream(demoBytes)){var content=DemoContents.Read(valid);content.Verify(1);Check(content.Packets==2&&content.Stopped&&content.Seconds==1,"Demo packet time span and final stop parsed");bool rejected=false;try{content.Verify(30);}catch(InvalidDataException){rejected=true;}Check(rejected,"Short header-like capture cannot masquerade as full round");}
using(var truncated=new MemoryStream(demoBytes[..^2])){bool rejected=false;try{DemoContents.Read(truncated).Verify(0);}catch(IOException){rejected=true;}Check(rejected,"Truncated demo is never published");}
var cleanupName="lplk_20261020_203000_"+Guid.NewGuid().ToString("N")+".dem";
File.WriteAllBytes(Path.Combine(ramOutput,cleanupName),demoBytes);File.WriteAllText(Path.Combine(ramOutput,"foreign.dem"),"retain");
var cleanup=DemoMaintenance.Run(ramOutput,[new(){File=cleanupName,State="complete",Stopped=DateTimeOffset.UtcNow.AddHours(-73)},new(){File=owned,State="recording",Stopped=DateTimeOffset.UtcNow.AddDays(-5)}],DateTimeOffset.UtcNow,new DemoSettings());
Check(cleanup.Expired.SequenceEqual(new[]{cleanupName})&&!File.Exists(Path.Combine(ramOutput,cleanupName))&&File.Exists(Path.Combine(ramOutput,owned))&&File.Exists(Path.Combine(ramOutput,"foreign.dem")),"72h cleanup deletes only expired owned finalized recordings");
Check(cleanup.FreeBytes>0&&cleanup.Bytes>0,"Worker reports real archive usage and available storage");
Console.WriteLine($"RecordingMaintenanceChecks: {checks} passed; real menu/reload/file paths, preserved counters and requested recording; native engine commands captured only.");
