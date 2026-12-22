using System.Text.Json;
using LPLK.Common;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Events;
using SwiftlyS2.Shared.GameEventDefinitions;
using SwiftlyS2.Shared.GameHooks;
using SwiftlyS2.Shared.Misc;
using SwiftlyS2.Shared.Natives;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Plugins;
using SwiftlyS2.Shared.SchemaDefinitions;
using SwiftlyS2.Shared.Trace;

namespace LPLK_SnowballWarmup;
[PluginMetadata(Id="LPLK_SnowballWarmup",Name="LPLK_SnowballWarmup",Version="0.1.1",Author="LPLK",Description="Schneebälle während der normalen Aufwärmphase",MinimumAPIVersion="1.4.14")]
public sealed class Plugin(ISwiftlyCore core):BasePlugin(core)
{
 const string Model="models/props/cs_office/snowman_head.vmdl";
 const string Grenade="weapon_decoy";
 ModuleSupport module=null!;
 WatchedSettings<SnowballSettings> config=null!;
 SnowballSettings Settings=>config.Current;
 bool loaded,prepared,running,unloading,applyingDamage;
 int epoch,throws,hits,headHits,starts,stops;
 long nextInventory,nextBot,nextSettings;
 string? error;
 object? probe,lastHit;
 readonly Dictionary<string,Action> convars=[];
 sealed record Ball(uint Raw,uint Owner,Vector Previous,long Born);
 sealed class Life(uint pawn,string[] weapons){public uint Pawn=pawn;public string[] Weapons=weapons;public long Refill;public HashSet<uint> Decoys=[];}
 readonly Dictionary<uint,Ball> balls=[];
 readonly Dictionary<int,Life> lives=[];
 public override void Load(bool hotReload)
 {
  RoundFileStore.BeginLoad(Core,this);
  try
  {
   ChatTheme.Initialize("LPLK_SnowballWarmup",()=>Core.PlayerManager.GetAllPlayers().Where(p=>p.IsValid&&!p.IsFakeClient).Select(p=>p.Name));
   module=new(Core,"LPLK_SnowballWarmup","Schneeball-Aufwärmen","lplk.snowball.admin",OpenAdmin);
   config=new(module.SettingsPath,SnowballSettings.Validate);module.Active=loaded=true;
   Core.Event.OnPrecacheResource+=Precache;Core.Event.OnMapLoad+=MapLoad;Core.Event.OnMapUnload+=MapUnload;
   Core.Event.OnTick+=Tick;Core.Event.OnEntitySpawned+=Spawned;Core.GameHooks.Entities.TakeDamage.Pre+=Damage;
   Core.GameEvent.HookPost<EventRoundPrestart>(_=>{if(!Warmup())Stop(true);return HookResult.Continue;});
   Core.GameEvent.HookPost<EventPlayerSpawn>(e=>{if(e.UserIdPlayer is {} p)lives.Remove(p.PlayerID);return HookResult.Continue;});
   RoundFileStore.EndLoad();
  }
  catch{RoundFileStore.AbortLoad();throw;}
 }
 public override void ConfigureSharedInterface(IInterfaceManager manager)=>module.ConfigureSharedInterface(manager);
 void Precache(IOnPrecacheResourceEvent e)
 {
  prepared=false;
  if(!loaded)return;
  if(!Core.GameFileSystem.FileExists(Model+"_c","GAME")){error="Schneeball-Modell fehlt";return;}
  e.AddItem(Model);prepared=true;
 }
 void MapLoad(IOnMapLoadEvent e){unloading=false;epoch++;error=null;nextInventory=nextBot=nextSettings=0;}
 void MapUnload(IOnMapUnloadEvent e){unloading=true;epoch++;Stop(false);prepared=false;lives.Clear();balls.Clear();}
 bool Warmup()
 {
  if(unloading)return false;
  var rules=Core.EntitySystem.GetAllEntitiesByDesignerName<CCSGameRulesProxy>("cs_gamerules").FirstOrDefault(p=>p.IsValid)?.GameRules;
  return rules is not null&&rules.Address!=nint.Zero&&rules.WarmupPeriod;
 }
 uint Raw(CEntityInstance entity)=>Core.EntitySystem.GetRefEHandle(entity).Raw;
 static T? Entity<T>(uint raw) where T:class,CEntityInstance,SwiftlyS2.Shared.Schemas.ISchemaClass<T> =>new CHandle<T>{Raw=raw}.Value;
 void Set<T>(string name,T value) where T:notnull
 {
  // Use the native type. SetInternalAsString caused a native SIGSEGV on the
  // production framework when called for numeric warmup variables.
  var cv=Core.ConVar.Find<T>(name)??throw new InvalidOperationException("ConVar fehlt oder Typ unpassend: "+name);
  T original=cv.Value;cv.SetInternal(value);T applied=cv.Value;
  convars[name]=()=>{
   var current=Core.ConVar.Find<T>(name);
   if(current is not null&&EqualityComparer<T>.Default.Equals(current.Value,applied))current.SetInternal(original);
  };
 }
 void Start()
 {
  try
  {
   Set("ammo_grenade_limit_default",Settings.Capacity);Set("ammo_grenade_limit_total",Settings.Capacity);
   foreach(string side in new[]{"t","ct"})
   {
    foreach(string slot in new[]{"primary","secondary","melee"})Set("mp_"+side+"_default_"+slot,"");
    Set("mp_"+side+"_default_grenades",Grenade);Set("mp_respawn_on_death_"+side,true);
   }
   Set("mp_give_player_c4",false);Set("mp_free_armor",0);Set("mp_death_drop_gun",0);Set("mp_death_drop_grenade",0);
   running=true;starts++;nextInventory=0;
   foreach(var p in Core.PlayerManager.GetAllValidPlayers().Where(p=>!p.IsFakeClient))p.SendLplkChat("[LPLK] Schneeball-Aufwärmen: werfen wie eine Granate. Automatischer Nachschub; danach normale Runde.");
  }
  catch{Stop(false);throw;}
 }
 void Stop(bool restoreWeapons)
 {
  bool wasRunning=running;running=false;
  foreach(var ball in balls.Values.ToArray())if(Entity<CDecoyProjectile>(ball.Raw) is {IsValid:true} grenade)grenade.Despawn();
  balls.Clear();
  foreach(var restore in convars.Values)restore();
  convars.Clear();
  if(restoreWeapons&&!unloading)foreach(var p in Core.PlayerManager.GetAllValidPlayers())
  {
   if(!lives.TryGetValue(p.PlayerID,out var life)||p.PlayerPawn is not {IsValid:true,WeaponServices:{} weapons,ItemServices:{} items} pawn||Raw(pawn)!=life.Pawn)continue;
   foreach(var h in weapons.MyWeapons.ToArray())if(life.Decoys.Contains(h.Raw)&&h.Value is {IsValid:true} w)weapons.RemoveWeapon(w);
   // A live-round respawn has a different pawn and is never modified here.
   if(!weapons.MyWeapons.Any(h=>h.Value is {IsValid:true} w&&w.DesignerName!=Grenade))
   {
    var originals=life.Weapons.Where(n=>n!=Grenade&&n!="weapon_c4").Distinct().ToArray();
    if(originals.Length==0)originals=["weapon_knife",p.Controller.TeamNum==2?"weapon_glock":"weapon_hkp2000"];
    foreach(var name in originals)items.GiveItem(name);
   }
  }
  lives.Clear();if(wasRunning)stops++;
 }
 void Tick()
 {
  if(!loaded||unloading)return;
  try
  {
   long now=Environment.TickCount64;
   if(now>=nextSettings){nextSettings=now+1000;config.Reload();}
   bool target=error is null&&SnowballPolicy.Active(Settings.Enabled,prepared,Warmup(),Core.Engine.WorkshopId??"");
   if(!target){if(running)Stop(true);return;}
   if(!running)Start();
   Flight(now);
   if(now>=nextInventory){nextInventory=now+100;Inventories(now);}
   if(Settings.BotsThrow&&now>=nextBot){nextBot=now+1400;BotThrows();}
  }
  catch(Exception e){error=e.GetType().Name+": "+e.Message;Core.Logger.LogError(e,"Schneeball-Aufwärmen ausgesetzt");Stop(true);}
 }
 void Inventories(long now)
 {
  foreach(var p in Core.PlayerManager.GetAllValidPlayers())
  {
   if(!p.IsAlive||p.Controller.TeamNum is not (2 or 3)||p.PlayerPawn is not {IsValid:true,WeaponServices:{} weapons,ItemServices:{} items} pawn)continue;
   uint raw=Raw(pawn);
   if(!lives.TryGetValue(p.PlayerID,out var life)||life.Pawn!=raw)
   {
    life=new(raw,weapons.MyWeapons.Where(h=>h.Value is {IsValid:true}).Select(h=>h.Value!.DesignerName).ToArray());lives[p.PlayerID]=life;
    pawn.ArmorValue=0;pawn.ArmorValueUpdated();
   }
   foreach(var h in weapons.MyWeapons.ToArray())if(h.Value is {IsValid:true} w&&w.DesignerName!=Grenade)weapons.RemoveWeapon(w);
   var decoy=weapons.MyWeapons.Select(h=>h.Value).FirstOrDefault(w=>w is {IsValid:true,DesignerName:Grenade});
   if(now>=life.Refill)
   {
    life.Refill=now+(long)(Settings.RefillSeconds*1000);
    if(decoy is null){decoy=items.GiveItem<CBasePlayerWeapon>(Grenade);if(decoy is {IsValid:true})weapons.SelectWeapon(decoy);}
    else {int slot=decoy.PlayerWeaponVData.PrimaryAmmoType.Value;if(slot!=17)throw new InvalidOperationException("Unerwarteter Ködergranaten-Munitionsplatz");weapons.Ammo[slot]=(ushort)SnowballPolicy.Refill(weapons.Ammo[slot],Settings.Capacity);weapons.AmmoUpdated();}
   }
   if(decoy is {IsValid:true})life.Decoys.Add(Raw(decoy));
  }
 }
 void Spawned(IOnEntitySpawnedEvent e)
 {
  if(!running||!e.Entity.IsValid||e.Entity.DesignerName!="decoy_projectile")return;
  uint raw=Raw(e.Entity);int generation=epoch;
  Core.Scheduler.NextWorldUpdate(()=>
  {
   if(!loaded||!running||generation!=epoch||Entity<CDecoyProjectile>(raw) is not {IsValid:true,AbsOrigin:{} pos} ball||ball.Thrower.Value is not {IsValid:true} owner)return;
   try{ball.SetModel(Model);ball.SetScale(.16f);ball.Damage=0;ball.DmgRadius=0;ball.DetonateTime.Value=float.MaxValue/4;ball.ShotsRemaining=0;balls[raw]=new(raw,Raw(owner),pos,Environment.TickCount64);throws++;}
   catch(Exception ex){error=ex.GetType().Name;ball.Despawn();}
  });
 }
 void Flight(long now)
 {
  foreach(var record in balls.Values.ToArray())
  {
   if(Entity<CDecoyProjectile>(record.Raw) is not {IsValid:true,AbsOrigin:{} position} ball){balls.Remove(record.Raw);continue;}
   if(Entity<CCSPlayerPawn>(record.Owner) is not {IsValid:true} owner||now-record.Born>6000){Remove(record);continue;}
   var step=position-record.Previous;float length=MathF.Sqrt(step.X*step.X+step.Y*step.Y+step.Z*step.Z);
   var end=length>.01f?position+step*(8f/length):position;
   var trace=Core.Trace.TraceShapeLine(record.Previous,end,new TraceParams{EntitiesToIgnore=[ball,owner],HitSolid=true,HitTrigger=false});
   if(trace.DidHit)
   {
    if(trace.HitPlayer(out var victim)&&victim is {IsValid:true,IsAlive:true,PlayerPawn:{IsValid:true} target})
    {
     bool ffa=Core.ConVar.Find<bool>("mp_teammates_are_enemies")?.Value??false;
     if(SnowballPolicy.CanHit((int)owner.Index,(int)target.Index,owner.TeamNum,target.TeamNum,ffa))
     {
      bool head=trace.HitBox?.GroupId==HitGroup_t.HITGROUP_HEAD || target.EyePosition is {} eye && SnowballPolicy.HeadRegion(trace.HitPoint.Z,eye.Z);
      applyingDamage=true;int before=target.Health;
      try{target.TakeDamage(head?Settings.HeadDamage:Settings.BodyDamage,DamageTypes_t.DMG_CLUB,ball,owner,null);hits++;if(head)headHits++;lastHit=new{head,before,after=target.Health,armor=target.ArmorValue,victim=Raw(target),projectile=record.Raw,hitZ=trace.HitPoint.Z,eyeZ=target.EyePosition?.Z};}
      finally{applyingDamage=false;}
     }
    }
    Remove(record);continue;
   }
   if(ball.Bounces>0||ball.TicksAtZeroVelocity>2){Remove(record);continue;}
   balls[record.Raw]=record with{Previous=position};
  }
 }
 void Remove(Ball record){balls.Remove(record.Raw);if(Entity<CDecoyProjectile>(record.Raw) is {IsValid:true} ball)ball.Despawn();}
 void Damage(ref TakeDamageEntityPreContext ctx)
 {
  if(!running||ctx.Params.Info.Inflictor.Value is not {IsValid:true,DesignerName:"decoy_projectile"} grenade||!balls.ContainsKey(Raw(grenade)))return;
  if(applyingDamage){ctx.Params.Info.DamageFlags|=TakeDamageFlags_t.DFLAG_IGNORE_ARMOR;return;}
  ctx.Params.Info.Damage=0;ctx.SetHookResult(HookResult.Stop);
 }
 void BotThrows()
 {
  var players=Core.PlayerManager.GetAllValidPlayers().Where(p=>p.IsAlive&&p.Controller.TeamNum is 2 or 3&&p.PlayerPawn is {IsValid:true,AbsOrigin:not null}).ToArray();
  foreach(var p in players.Where(p=>p.IsFakeClient))
  {
   var pawn=p.PlayerPawn!;var pos=pawn.AbsOrigin!.Value;var target=players.FirstOrDefault(q=>q.Controller.TeamNum!=p.Controller.TeamNum);if(target is null)continue;
   var end=target.PlayerPawn!.AbsOrigin!.Value+new Vector(0,0,45);var origin=pos+new Vector(0,0,60);var delta=end-origin;
   float length=MathF.Sqrt(delta.X*delta.X+delta.Y*delta.Y+delta.Z*delta.Z);if(length<70||length>900)continue;
   var trace=Core.Trace.TraceShapeLine(origin,end,new TraceParams{EntitiesToIgnore=[pawn],HitSolid=true});if(!trace.HitPlayer(out var seen)||seen is null||seen.PlayerID!=target.PlayerID)continue;
   if(pawn.WeaponServices is not {} weapons||weapons.Ammo[17]==0)continue;
   weapons.Ammo[17]--;weapons.AmmoUpdated();var direction=delta*(1f/length);
   CDecoyProjectile.EmitGrenade(origin+direction*22,new QAngle(0,0,0),direction*750+new Vector(0,0,90),pawn);
  }
 }
 void OpenAdmin(IPlayer p)=>module.Menu(p,"LPLK · Schneeball-Aufwärmen",($"Aktiv: {(Settings.Enabled?"AN":"AUS")}",a=>SetEnabled(!Settings.Enabled,a)),("Status",a=>a.SendLplkChat($"[LPLK] Schneebälle: {(running?"Aufwärmen aktiv":prepared?"wartet auf Aufwärmphase":"bereit ab nächstem Mapstart")}; Treffer {hits}; Fehler {error??"keine"}.")));
 void SetEnabled(bool value,IPlayer? actor)
 {
  if(actor is not null&&!module.CanAdmin(actor))return;
  config.Change(s=>s with{Enabled=value});if(!value)Stop(true);
  foreach(var p in Core.PlayerManager.GetAllValidPlayers().Where(module.CanAdmin))p.SendLplkChat("[red][LPLK Admin] [white]Schneeball-Aufwärmen: "+(value?"AN":"AUS")+" ("+(actor?.Name??"Konsole")+")[default]");
  if(actor is not null)OpenAdmin(actor);
 }
 [Command("lplk_snowball",permission:"lplk.snowball.admin")]
 public void Status(ICommandContext ctx)
 {
  if(ctx.Sender is {} p){OpenAdmin(p);return;}
  if(ctx.Args is ["on"])SetEnabled(true,null);else if(ctx.Args is ["off"])SetEnabled(false,null);
  if(ctx.Args is ["bots",var state]&&state is "on" or "off")config.Change(s=>s with{BotsThrow=state=="on"});
  if(ctx.Args is ["probe",var part])Probe(part);
  ctx.Reply("LPLK_SNOWBALL "+JsonSerializer.Serialize(new{version="0.1.1",enabled=Settings.Enabled,prepared,running,warmup=!unloading&&Warmup(),workshop=Core.Engine.WorkshopId,throws,hits,headHits,starts,stops,projectiles=balls.Count,lives=lives.Count,ownedConvars=convars.Keys,error,configError=config.Error,existingSnowballMap=Core.Engine.WorkshopId==SnowballPolicy.NativeSnowballMap,probe,lastHit,players=Core.PlayerManager.GetAllValidPlayers().Where(p=>p.IsAlive&&p.PlayerPawn is {IsValid:true}).Select(p=>new{slot=p.PlayerID,bot=p.IsFakeClient,health=p.PlayerPawn!.Health,weapons=p.PlayerPawn.WeaponServices?.MyWeapons.Select(h=>h.Value?.DesignerName).ToArray(),decoys=p.PlayerPawn.WeaponServices?.Ammo[17]})}));
 }
 void Probe(string part)
 {
  if(Core.ConVar.Find<int>("hostport")?.Value!=27020||Core.Engine.GlobalVars.MapName!="de_dust2"||Core.PlayerManager.GetAllValidPlayers().Any(p=>!p.IsFakeClient)||!running||!Warmup()||part is not ("body" or "body-next" or "head"))throw new InvalidOperationException("Probe nur auf leerem Dust-II-Testserver im Aufwärmen");
  var bots=Core.PlayerManager.GetAllValidPlayers().Where(p=>p.IsFakeClient&&p.IsAlive&&p.PlayerPawn is {IsValid:true,AbsOrigin:not null}).ToArray();
  var owner=bots.First(p=>p.Controller.TeamNum==2).PlayerPawn!;var victim=bots.First(p=>p.Controller.TeamNum==3).PlayerPawn!;
  if(part!="body-next"){victim.Health=100;victim.HealthUpdated();}int before=victim.Health;
  var pos=victim.AbsOrigin!.Value+new Vector(0,0,part=="head"?64:40);
  Vector? direction=null;
  foreach(var candidate in new[]{new Vector(1,0,0),new Vector(-1,0,0),new Vector(0,1,0),new Vector(0,-1,0)})
  {
   var trace=Core.Trace.TraceShapeLine(pos,pos+candidate*60,new TraceParams{EntitiesToIgnore=[victim,owner],HitSolid=true});
   if(!trace.DidHit){direction=candidate;break;}
  }
  if(direction is null)throw new InvalidOperationException("Kein freier Testwurfweg");
  var ball=CDecoyProjectile.EmitGrenade(pos+direction.Value*60,new QAngle(0,0,0),direction.Value*-600,owner);
  probe=new{part,victim=Raw(victim),before,projectile=ball is {IsValid:true}?Raw(ball):0,hitsBefore=hits};
 }
 public override void Unload()
 {
  loaded=false;epoch++;module.Active=false;
  try{Stop(true);Core.Event.OnPrecacheResource-=Precache;Core.Event.OnMapLoad-=MapLoad;Core.Event.OnMapUnload-=MapUnload;Core.Event.OnTick-=Tick;Core.Event.OnEntitySpawned-=Spawned;Core.GameHooks.Entities.TakeDamage.Pre-=Damage;}
  finally{RoundData.Drain();DeferredJson.Drain();RoundFileStore.Drain();RoundFileStore.EndUnload();}
 }
}
