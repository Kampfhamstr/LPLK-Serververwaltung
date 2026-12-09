using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Players;
static class RestartNoticeChecks
{
 public static void Run(Action<bool,string> check)
 {
  var world=new MenuWorld();var sent=new List<(string Method,object?[] Args)>();
  var core=Proxy.Make<ISwiftlyCore>((m,a)=>m.Name=="get_PlayerManager"?Proxy.Make(m.ReturnType,(method,args)=>{sent.Add((method.Name,args??[]));return Proxy.Empty(method.ReturnType);}):m.Invoke(world.Core,a));
  var plugin=new LPLK_Statistics.Plugin(core);
  ICommandContext Context(string[] args,bool player=false)=>Proxy.Make<ICommandContext>((m,a)=>m.Name switch{"get_Sender"=>player?world.Player:null,"get_Args"=>args,_=>Proxy.Empty(m.ReturnType)});
  plugin.RestartNotice(Context(["30","Wartung"]));
  check(sent.Count==3&&sent[0].Method=="SendChat"&&sent.Skip(1).Select(x=>x.Args[0]).SequenceEqual(new object[]{MessageType.Alert,MessageType.Center}),"Restart notice uses chat, real Alert and native Center channels");
  check(sent.All(x=>x.Args.OfType<string>().Any(t=>t.Contains("30 Sekunden"))),"Every restart channel has the same countdown");
  sent.Clear();plugin.RestartNotice(Context(["0"]));check(sent.Count==3&&sent.All(x=>x.Args.OfType<string>().Any(t=>t.Contains("Kein Neustart geplant"))),"Display test cannot be mistaken for a restart");
  sent.Clear();plugin.RestartNotice(Context(["30"],true));check(sent.Count==0,"Player cannot trigger console-only restart broadcasts");
  foreach(var args in new[]{Array.Empty<string>(),new[]{"-1"},new[]{"3601"},new[]{"invalid"}})plugin.RestartNotice(Context(args));check(sent.Count==0,"Invalid countdown is rejected without broadcasting");
 }
}
