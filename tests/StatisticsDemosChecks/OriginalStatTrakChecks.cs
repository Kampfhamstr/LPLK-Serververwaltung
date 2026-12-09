using System.Text.Json;
using LPLK.Common;
using LPLK_Statistics;
static class OriginalStatTrakChecks
{
 public static void Run(Action<bool,string> check,string directory)
 {
  float Bits(uint n)=>BitConverter.UInt32BitsToSingle(n);
  uint? Decode(params (ushort,float)[] values)=>OriginalStatTrakPolicy.Counter(values);
  check(Decode((80,Bits(29686)),(81,0))==29686,"Original integer bits match real Deagle observation, not float cast");
  check(Decode((80,0),(81,0))==0,"Observed zero is a valid original count");
  check(Decode()==null&&Decode((81,0))==null&&Decode((80,Bits(1)))==null,"Missing attributes stay unavailable");
  check(Decode((80,Bits(uint.MaxValue)),(81,0))==null,"Sentinel/negative counter is rejected");
  check(Decode((80,Bits(42)),(81,Bits(1)))==null,"Non-kill score type cannot enter kill ranking");
  check(Decode((80,Bits(42)),(80,Bits(43)),(81,0))==null&&Decode((80,Bits(42)),(81,0),(81,0))==null,"Ambiguous duplicate attributes fail closed");
  check(OriginalStatTrakPolicy.Counter(Enumerable.Repeat(((ushort)1,0f),129))==null,"Attribute work is bounded");
  const ulong id=76561198014937722,other=id+1;const uint account=54671994;
  var at=DateTimeOffset.UtcNow;var data=new OriginalStatTrakData();
  check(data.Observe(id,account,"Kampfhamster","deagle",47844180356,1,29686,at),"Own item becomes a separate observed record");
  check(!data.Observe(other,account,"Pickup player","deagle",47844180356,1,99999,at)&&!data.Players.ContainsKey(other),"Picked-up item is never attributed to its holder");
  check(!data.Observe(id,0,"Kampfhamster","deagle",47844180356,1,99999,at),"Unknown item owner is not guessed");
  check(!data.Observe(id,account,"Kampfhamster","deagle",47844180356,1,29686,at.AddMinutes(1)),"Unchanged counter does not dirty the store");
  check(!data.Observe(id,account,"Kampfhamster","deagle",47844180356,1,2,at.AddMinutes(2))&&data.Players[id]["deagle"].SeenAt==at,"Lower observed values retain the historical record and time");
  check(data.Observe(id,account,"Kampfhamster","knife",48815329648,520,650,at),"StatTrak knife is recorded without requiring quality nine");
  var snapshot=data.Copy();
  check(data.Observe(id,account,"Kampfhamster","deagle",47844180356,1,29687,at.AddMinutes(1)),"A higher observation advances the record");
  check(snapshot.Players[id]["deagle"].Count==29686,"Background snapshot cannot mutate with live updates");
  check(data.Observe(other,account+1,"<Other>","deagle",999,1,29687,at),"Independent owner is recorded");
  check(data.Ranking("deagle",10).Select(r=>r.SteamId).SequenceEqual(new[]{id,other}),"Ties have a deterministic player order");
  check(data.Leaders().Length==2&&data.Leaders()[0].Weapon=="deagle","Weapon overview contains exactly one best observed record per weapon");
  check(data.Observe(id,account,"Kampfhamster","awp",888,9,0,at),"Zero-count StatTrak weapon remains visible");
  check(!data.Observe(id,account,"Kampfhamster","deagle",0,1,99999,at),"Synthetic zero item ID is excluded");
  Directory.CreateDirectory(directory);string path=Path.Combine(directory,"original-stattrak.json");AtomicJson.Write(path,data);
  var restored=OriginalStatTrakData.Read(path);check(JsonSerializer.Serialize(restored)==JsonSerializer.Serialize(data),"All original identities/counts/times survive disk round trip");
  File.WriteAllText(path,"{}");bool rejected=false;try{OriginalStatTrakData.Read(path);}catch(InvalidDataException){rejected=true;}check(rejected&&File.ReadAllText(path)=="{}","Incomplete original store fails closed without resetting data");
  var lplk=new StatsData();lplk.Touch(id,"Owner").Weapons["deagle"]=123;
  string hud=StatPolicy.WeaponInspectHtml(lplk,id,"deagle",29686);
  check(hud.Contains("LPLK-Abschüsse: 123")&&hud.Contains("[Original: 29.686]</font>")&&!hud.Contains("29809"),"HUD shows two separate counters, never a sum");
  check(StatPolicy.WeaponInspectHtml(lplk,id,"deagle").Contains("[Original: nicht verfügbar]</font>"),"Missing original is explicit instead of invented zero");
 }
}
