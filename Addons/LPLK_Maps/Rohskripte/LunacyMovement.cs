namespace LPLK_Maps;

// Movement section of Valve's op08_flying_scoutsman.cfg. Weapon and economy
// settings belong to the server's existing game mode and are not changed here.
public static class LunacyMovement
{
    public static IReadOnlyDictionary<string,float> Values { get; } = new Dictionary<string,float>
    {
        ["sv_gravity"]=LunacyVote.Gravity, ["sv_airaccelerate"]=20000,
        ["sv_maxspeed"]=420, ["sv_friction"]=4,
        ["sv_enablebunnyhopping"]=1, ["sv_autobunnyhopping"]=0
    }.AsReadOnly();
    public static bool Boolean(string name)=>name is "sv_enablebunnyhopping" or "sv_autobunnyhopping";
    public static bool Valid(IReadOnlyDictionary<string,float> values)=>values.Count==Values.Count &&
        Values.Keys.All(key=>values.TryGetValue(key,out float value)&&float.IsFinite(value)&&
            (Boolean(key)?value is 0 or 1:key=="sv_gravity"?value>0:value>=0));
}
