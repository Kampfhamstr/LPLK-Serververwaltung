using LPLK_SnowballWarmup;
int count=0;void Check(bool ok,string why){count++;if(!ok)throw new Exception(why);}
foreach(bool enabled in new[]{false,true})foreach(bool ready in new[]{false,true})foreach(bool warmup in new[]{false,true})
{
 Check(!SnowballPolicy.Active(enabled,ready,warmup,SnowballPolicy.NativeSnowballMap),"Native snowball map keeps its own rules");
 Check(SnowballPolicy.Active(enabled,ready,warmup,"123")== (enabled&&ready&&warmup),"Only prepared warmup may change weapons");
}
Check(!SnowballPolicy.CanHit(1,1,2,2,true),"No self damage");
Check(!SnowballPolicy.CanHit(1,2,2,2,false),"No team damage");
Check(SnowballPolicy.CanHit(1,2,2,2,true),"FFA follows game rule");
Check(SnowballPolicy.CanHit(1,2,2,3,false),"Enemy hit");
Check(!SnowballPolicy.CanHit(1,2,1,3,true),"Spectators cannot throw");
Check(!SnowballPolicy.CanHit(1,2,2,1,true),"Spectators cannot be targets");
for(int i=0;i<5;i++)Check(SnowballPolicy.Refill(i,5)==i+1,"One ball per refill");
Check(SnowballPolicy.Refill(5,5)==5,"Inventory cap");
SnowballSettings.Validate(new());
foreach(var bad in new[]{new SnowballSettings{Capacity=0},new(){Capacity=11},new(){RefillSeconds=float.NaN},new(){RefillSeconds=float.PositiveInfinity},new(){RefillSeconds=.1f},new(){BodyDamage=0},new(){HeadDamage=201}})
{
 bool rejected=false;try{SnowballSettings.Validate(bad);}catch(InvalidDataException){rejected=true;}Check(rejected,"Invalid settings rejected");
}
Check(SnowballPolicy.HeadRegion(64,64),"Standing head");Check(SnowballPolicy.HeadRegion(46,46),"Crouched head");Check(!SnowballPolicy.HeadRegion(40,64),"Body stays body");Check(!SnowballPolicy.HeadRegion(80,64),"Above head");Check(!SnowballPolicy.HeadRegion(float.NaN,64),"Invalid position");
Console.WriteLine($"{count} SnowballChecks passed; native flight, damage and restoration require server test.");
