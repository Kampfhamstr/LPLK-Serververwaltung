namespace LPLK_SnowballWarmup;
public sealed record SnowballSettings
{
 public bool Enabled {get;init;}=true;
 public bool BotsThrow {get;init;}=true;
 public int Capacity {get;init;}=5;
 public float RefillSeconds {get;init;}=.8f;
 public int BodyDamage {get;init;}=34;
 public int HeadDamage {get;init;}=100;
 public static void Validate(SnowballSettings s)
 {
  if(s.Capacity is <1 or >10||!float.IsFinite(s.RefillSeconds)||s.RefillSeconds is <.2f or >10||s.BodyDamage is <1 or >100||s.HeadDamage is <1 or >200)throw new InvalidDataException("Ungültige Schneeball-Einstellungen");
 }
}
public static class SnowballPolicy
{
 public const string NativeSnowballMap="3858220404";
 public static bool Active(bool enabled,bool prepared,bool warmup,string workshop)=>enabled&&prepared&&warmup&&workshop!=NativeSnowballMap;
 public static bool CanHit(int attacker,int victim,int attackerTeam,int victimTeam,bool friendlyFire)=>attacker!=victim&&attackerTeam is 2 or 3&&victimTeam is 2 or 3&&(friendlyFire||attackerTeam!=victimTeam);
 // Grenade traces use the player collision hull. Eye height follows crouching.
 public static bool HeadRegion(float hitZ,float eyeZ)=>float.IsFinite(hitZ)&&float.IsFinite(eyeZ)&&hitZ>=eyeZ-12&&hitZ<=eyeZ+12;
 public static int Refill(int current,int maximum)=>Math.Clamp(current+1,0,maximum);
}
