using System.Text.Json;
using LPLK.Common;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.SchemaDefinitions;

namespace LPLK_Statistics;
public sealed partial class Plugin
{
 private OriginalStatTrakData originals=new();
 private string originalPath="";
 private bool originalsDirty,originalAccessBlocked;
 private Task? originalWrite;
 private long nextOriginalRead,nextOriginalSave;
 private int originalCursor,originalReadErrors;
 private double originalReadMs;
 private string? originalSaveError;
 private sealed record OriginalReading(string Weapon,ulong ItemId,uint AccountId,uint? Count,bool Own);

 private OriginalReading? ReadOriginal(IPlayer p,CBasePlayerWeapon weapon)
 {
  if(originalAccessBlocked||!Human(p)||!weapon.IsValid)return null;
  var watch=System.Diagnostics.Stopwatch.StartNew();
  try
  {
   var item=weapon.AttributeManager.Item;
   string? w=StatPolicy.Weapon(Core.Helpers.GetClassnameByDefinitionIndex(item.ItemDefinitionIndex));
   if(w is null||!item.Initialized||item.ItemID is 0 or ulong.MaxValue)return null;
   var attributes=item.NetworkedDynamicAttributes.Attributes;
   if(attributes.Count is <0 or >128)return null;
   // Read only generated schema accessors on the game thread. No pointers,
   // inventory scans, fallback counters, item modifications or quality filter.
   var values=new List<(ushort,float)>(attributes.Count);
   foreach(var a in attributes)values.Add((a.AttributeDefinitionIndex,a.Value));
   uint? count=OriginalStatTrakPolicy.Counter(values);
   uint owner=item.AccountID;ulong itemId=item.ItemID;
   if(count.HasValue&&originals.Observe(p.SteamID,owner,p.Controller.PlayerName,w,itemId,item.ItemDefinitionIndex,count.Value,DateTimeOffset.UtcNow))originalsDirty=true;
   return new(w,itemId,owner,count,OriginalStatTrakPolicy.IsOwner(p.SteamID,owner));
  }
  catch(Exception e)
  {
   if(e.Message.Contains("FollowCS2ServerGuidelines",StringComparison.Ordinal)){originalAccessBlocked=true;Core.Logger.LogWarning("Original-StatTrak: Lesezugriff durch Framework-Konfiguration gesperrt.");}
   else if(++originalReadErrors==1)Core.Logger.LogWarning(e,"Original-StatTrak konnte nicht gelesen werden; LPLK-Zählung läuft weiter.");
   return null;
  }
  finally{originalReadMs=watch.Elapsed.TotalMilliseconds;}
 }
 private void OriginalTick(long now)
 {
  if(!mapReady||!Live||!settings.WeaponTracking)return;
  // Spread reads across ticks: at most one player's active weapon per 250 ms.
  if(!originalAccessBlocked&&now>=nextOriginalRead)
  {
   nextOriginalRead=now+250;var players=Core.PlayerManager.GetAllValidPlayers().Where(p=>Human(p)&&p.IsAlive).ToArray();
   if(players.Length>0){var p=players[(int)((uint)originalCursor++%(uint)players.Length)];if(p.PlayerPawn?.WeaponServices?.ActiveWeapon.Value is {IsValid:true} weapon)ReadOriginal(p,weapon);}
  }
  CompleteOriginalWrite();
  if(now>=nextOriginalSave){nextOriginalSave=now+10000;SaveOriginals();}
 }
 private void CompleteOriginalWrite(bool wait=false)
 {
  if(originalWrite is null||!wait&&!originalWrite.IsCompleted)return;
  try{originalWrite.GetAwaiter().GetResult();originalSaveError=null;}
  catch(Exception e){originalsDirty=true;originalSaveError="Original-StatTrak konnte nicht gespeichert werden";Core.Logger.LogError(e,"{Error}",originalSaveError);}
  originalWrite=null;
 }
 private void SaveOriginals(bool flush=false)
 {
  CompleteOriginalWrite(flush);
  if(!originalsDirty||originalWrite is not null)return;
  var snapshot=originals.Copy();string path=originalPath;originalsDirty=false;
  originalWrite=Task.Run(()=>RoundFileStore.Physical(()=>{snapshot.Validate();WriteRoundSnapshot(path,snapshot);return true;}));
  if(flush)CompleteOriginalWrite(true);
 }
 private void OriginalRecords(IPlayer p)=>Page(p,"Original-StatTrak",_=>
 {
  var rows=originals.Leaders().Select(r=>($"{StatPolicy.Html(r.Weapon)} · {OriginalStatTrakPolicy.Number(r.Count)} · {StatPolicy.Html(r.Name)}",(Action<IPlayer>)(a=>OriginalWeapon(a,r.Weapon)))).ToArray();
  return rows.Length>0?rows:[("Noch keine Originalwerte gesehen",a=>a.SendLplkChat("[LPLK] Original-StatTrak wird beim Ausrüsten einer eigenen StatTrak-Waffe erfasst."))];
 },Weapons,a=>Allowed(a)&&settings.WeaponTracking);
 private void OriginalWeapon(IPlayer p,string weapon)=>Page(p,"Original · "+weapon,_=>originals.Ranking(weapon,settings.TopCount).Select((r,i)=>($"#{i+1} {StatPolicy.Html(r.Name)} · {OriginalStatTrakPolicy.Number(r.Count)}",(Action<IPlayer>)(a=>a.SendLplkChat($"[LPLK] {r.Weapon} · {r.Name}: höchster gesehener Original-StatTrak {OriginalStatTrakPolicy.Number(r.Count)} · gesehen {r.SeenAt.UtcDateTime:dd.MM.yyyy HH:mm} UTC.")))).ToArray(),OriginalRecords,a=>Allowed(a)&&settings.WeaponTracking);

 [Command("lplk_original_stattrak")]
 public void OriginalStatus(ICommandContext c)
 {
  if(c.Sender is {} caller){if(Allowed(caller)&&settings.WeaponTracking)OriginalRecords(caller);return;}
  ulong.TryParse(c.Args.ElementAtOrDefault(0),out ulong target);
  var p=Core.PlayerManager.GetAllValidPlayers().FirstOrDefault(p=>Human(p)&&p.SteamID==target);
  OriginalReading? reading=null;
  if(mapReady&&AllowedTarget(p)&&p!.PlayerPawn?.WeaponServices?.ActiveWeapon.Value is {IsValid:true} weapon)reading=ReadOriginal(p,weapon);
  var report=new{version=PluginVersion,at=DateTimeOffset.UtcNow,target=target.ToString(),connected=p is not null,reading,
   records=originals.Players.GetValueOrDefault(target)?.Values.ToArray(),originalAccessBlocked,originalReadErrors,originalReadMs,originalSaveError,
   hud=reading is null?null:StatPolicy.WeaponInspectHtml(data,target,reading.Weapon,reading.Count),recordCount=originals.Players.Values.Sum(x=>x.Count)};
  string token=Guid.NewGuid().ToString("N"),encoded=Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(report));int chunks=(encoded.Length+159)/160;
  for(int i=0;i<chunks;i++)Core.Logger.LogInformation("LPLK_ORIGINAL_CHUNK {Token} {Index} {Data}",token,i,encoded.Substring(i*160,Math.Min(160,encoded.Length-i*160)));
  Core.Logger.LogInformation("LPLK_ORIGINAL_END {Token} {Count} {Length} {Hash}",token,chunks,encoded.Length,Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(encoded))));
 }
 private bool AllowedTarget(IPlayer? p)=>p is not null&&Allowed(p);
}
