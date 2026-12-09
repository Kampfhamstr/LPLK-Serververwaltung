using LPLK.Common;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared.Players;

namespace LPLK_Weapons;
public sealed partial class Plugin
{
 private (string,Action<IPlayer>) PistolAdminRow()
 {
  var map=PistolVotePhase()?.Map;
  if(map is not null)ReadPistolVote(map);
  bool start=!PistolModeActive;
  return(start?"Pistolenrunde starten":"Pistolenrunde beenden",actor=>SetPistolMode(actor,start,map));
 }
 private void SetPistolMode(IPlayer actor,bool enabled,PistolVoteMap? expectedMap)
 {
  RefreshSettings();
  if(!module.Active||!module.CanAdmin(actor))return;
  if(!settings.Enabled){actor.SendLplkChat("[LPLK] Bitte zuerst das Waffenmodul aktivieren.");return;}
  if(expectedMap is null||PistolVotePhase() is not {} phase||phase.Map!=expectedMap)
  {actor.SendLplkChat("[LPLK] Die Karte hat gewechselt oder ist noch nicht bereit. Bitte das Menü erneut öffnen.");return;}
  ReadPistolVote(phase.Map);
  if(pistolVoteError is not null){actor.SendLplkChat("[LPLK] Pistolenstatus fehlerhaft; Änderung nicht übernommen.");return;}
  if(enabled&&MapVoteBusy()){actor.SendLplkChat("[LPLK] Bitte die laufende Kartenwahl abwarten.");return;}
  if(PistolModeActive==enabled){OpenAdmin(actor);return;}
  ClosePistolVoteMenus();pistolVote.SetByAdmin(enabled);
  pistolNotified.RemoveWhere(n=>n.Kind==PistolNoticeKind.Accepted);
  if(enabled)
  {
   StripPistolInventories();
   foreach(var player in PistolVoters())pistolNotified.Add(new(player.PlayerID,player.SessionId,PistolNoticeKind.Accepted));
  }
  SavePistolVote();WriteStatus();
  Core.Logger.LogInformation("LPLK_Weapons: Admin {Actor} hat Pistolenrunde auf Karte {Map} {Action}.",actor.SteamID,phase.Map.Name,enabled?"gestartet":"beendet");
  Core.PlayerManager.SendLplkChat(enabled
   ?"[LPLK] Ein Admin hat die Pistolenrunde gestartet. Pistolen, Granaten, Messer und Taser bis zum Mapende oder bis ein Admin sie beendet."
   :"[LPLK] Ein Admin hat die Pistolenrunde beendet. Die bisherigen Waffenregeln gelten wieder; Waffen können wieder gekauft oder ausgewählt werden.");
  OpenAdmin(actor);
 }
}
