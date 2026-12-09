using LPLK.Common;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Players;
namespace LPLK_Statistics;
public sealed partial class Plugin
{
 [Command("lplk_restart_notice")]
 public void RestartNotice(ICommandContext c)
 {
  if(c.Sender is not null)return;
  if(c.Args.Length<1||!int.TryParse(c.Args[0],out int seconds)||seconds is <0 or >3600)
  {c.Reply("Usage: sw_lplk_restart_notice <0..3600> [reason]; 0 = display test only");return;}
  string reason=StatPolicy.Clean(string.Join(' ',c.Args.Skip(1)));
  string text=seconds==0?"Anzeigetest: Chat, Alert und Bildschirmmitte. Kein Neustart geplant.":
   $"{(reason.Length>0?reason+": ":"")}Serverneustart in {seconds} Sekunden. Bitte danach neu verbinden.";
  Core.PlayerManager.SendLplkChat("[LPLK] "+text);
  Core.PlayerManager.SendLplkMessage(MessageType.Alert,text);
  Core.PlayerManager.SendLplkMessage(MessageType.Center,text);
  Core.Logger.LogInformation("LPLK_RESTART_NOTICE seconds={Seconds} channels=chat,alert,center",seconds);
 }
}
