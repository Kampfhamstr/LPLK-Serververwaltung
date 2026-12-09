using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using LPLK.Common;

namespace LPLK_Statistics;

// Item counters are observations, never a sum with our own kill history.
public sealed record OriginalStatTrakRecord(ulong SteamId, string Name, string Weapon,
 ulong ItemId, ushort Definition, uint Count, DateTimeOffset SeenAt);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class OriginalStatTrakData
{
 public int Schema {get;set;}=1;
 public Dictionary<ulong,Dictionary<string,OriginalStatTrakRecord>> Players {get;set;}=[];
 public OriginalStatTrakData Copy()=>new(){Schema=Schema,Players=Players.ToDictionary(p=>p.Key,p=>new Dictionary<string,OriginalStatTrakRecord>(p.Value))};
 public static OriginalStatTrakData Read(string path)
 {
  if(!RamFile.Exists(path))return new();
  string raw=RamFile.ReadAllText(path);using var json=JsonDocument.Parse(raw);
  if(!json.RootElement.TryGetProperty("Schema",out _)||!json.RootElement.TryGetProperty("Players",out _))throw new InvalidDataException("Unvollständige Original-StatTrak-Datei");
  var result=JsonSerializer.Deserialize<OriginalStatTrakData>(raw)??throw new InvalidDataException("Leere Original-StatTrak-Datei");result.Validate();return result;
 }
 public void Validate()
 {
  if(Schema!=1||Players is null||Players.Count>100000)throw new InvalidDataException("Ungültige Original-StatTrak-Version");
  foreach(var (id,rows) in Players)
  {
   if(id<=OriginalStatTrakPolicy.SteamBase||id-OriginalStatTrakPolicy.SteamBase>uint.MaxValue||rows is null||rows.Count>300)throw new InvalidDataException("Ungültiger Original-StatTrak-Spieler");
   foreach(var (weapon,row) in rows)
    if(row is null||row.SteamId!=id||row.Weapon!=weapon||StatPolicy.Weapon(weapon)!=weapon||row.Name is null||row.Name!=StatPolicy.Clean(row.Name)||row.ItemId is 0 or ulong.MaxValue||row.Definition==0||row.Count>int.MaxValue||row.SeenAt==default)throw new InvalidDataException("Ungültiger Original-StatTrak-Rekord");
  }
 }
 public bool Observe(ulong holder, uint owner, string name, string weapon, ulong item, ushort definition, uint count, DateTimeOffset at)
 {
  // AccountID is the actual item's account, not the last holder of the entity.
  if(!OriginalStatTrakPolicy.IsOwner(holder,owner)||StatPolicy.Weapon(weapon)!=weapon||item is 0 or ulong.MaxValue||definition==0||count>int.MaxValue||at==default)return false;
  if(!Players.TryGetValue(holder,out var rows))Players[holder]=rows=[];
  if(rows.TryGetValue(weapon,out var old)&&old.Count>=count)return false;
  rows[weapon]=new(holder,StatPolicy.Clean(name),weapon,item,definition,count,at);return true;
 }
 public OriginalStatTrakRecord[] Ranking(string weapon,int take)=>Players.Values.Where(p=>p.ContainsKey(weapon)).Select(p=>p[weapon]).OrderByDescending(p=>p.Count).ThenBy(p=>p.SteamId).Take(take).ToArray();
 public OriginalStatTrakRecord[] Leaders()=>Players.Values.SelectMany(p=>p.Values).GroupBy(p=>p.Weapon).Select(g=>g.OrderByDescending(p=>p.Count).ThenBy(p=>p.SteamId).First()).OrderByDescending(p=>p.Count).ThenBy(p=>p.Weapon,StringComparer.Ordinal).ToArray();
}

public static class OriginalStatTrakPolicy
{
 public const ulong SteamBase=76561197960265728;
 public static bool IsOwner(ulong steamId,uint accountId)=>accountId>0&&steamId>SteamBase&&steamId-SteamBase==accountId;
 public static uint? Counter(IEnumerable<(ushort Id,float Value)> attributes)
 {
  uint? counter=null,type=null;int seen=0;
  foreach(var (id,value) in attributes)
  {
   if(++seen>128)return null;
   if(id==80){if(counter.HasValue)return null;counter=BitConverter.SingleToUInt32Bits(value);}
   if(id==81){if(type.HasValue)return null;type=BitConverter.SingleToUInt32Bits(value);}
  }
  return type==0&&counter is <=int.MaxValue?counter:null;
 }
 public static string Number(uint value)=>value.ToString("N0",CultureInfo.GetCultureInfo("de-DE"));
 public static string Hud(uint? count)=>count.HasValue?Number(count.Value):"nicht verfügbar";
}
