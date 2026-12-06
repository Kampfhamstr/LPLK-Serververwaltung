using LPLK.Common;
using LPLK_Weapons;
var vote = new PistolVote();
int n = 0;
void Check(bool expected, string message)
{
    if (!expected) throw new Exception(message);
    n++;
}
Check(!new WeaponSettings().PistolVoteEnabled, "opt-in defaults off");
Check(WeaponCatalog.Preset("PistolsOnly").All(w => !WeaponPolicy.BlockedInPistolMode(w)), "all ten native pistols allowed");
Check(WeaponCatalog.All.Where(w => !w.Secondary).All(w => WeaponPolicy.BlockedInPistolMode(w.Id)), "stock nonpistols blocked");
foreach (var id in new[]{"weapon_taser","weapon_hegrenade","weapon_flashbang","weapon_railgun","weapon_unknown"})
    Check(WeaponPolicy.BlockedInPistolMode(id), $"block {id}");
foreach (var id in new[]{"weapon_c4","weapon_knife","weapon_knife_t","weapon_knife_karambit","weapon_bayonet","weapon_healthshot","item_kevlar","item_defuser"})
    Check(!WeaponPolicy.BlockedInPistolMode(id), $"preserve {id}");
Check(!vote.Start(true, [], 0), "empty warmup cannot start");
Check(vote.Start(true, [1, 1, 2, 0], 10), "authorized warmup electorate starts");
int serial = vote.Serial;
Check(!vote.Cast(3,true,20,serial), "outside electorate rejected");
vote.Admit(3);
Check(vote.Cast(3,true,20,serial), "late player can participate");
Check(!vote.Cast(3,false,21,serial), "one ballot per identity");
Check(vote.Cast(2,false,31,serial), "no valid");
Check(!vote.Finish([1,2,3], 500,false), "timer not reached");
Check(vote.Finish([1,2,3], 500,true), "warmup boundary finalizes");
Check(!vote.Accepted && vote.Yes == 1 && vote.No == 1, "tie retains baseline");
Check(!vote.Start(true,[1],600), "no repeated warmup vote");
Check(vote.Start(false,[1,2,3],600), "first round allowed after warmup tie");
Check(!vote.Cast(1,true,700,serial), "stale warmup menu rejected");
Check(!vote.Cast(1,true,30600,vote.Serial), "strict vote deadline");
Check(vote.Cast(1,true,701,vote.Serial), "first-round yes");
Check(vote.Cast(2,false,702,vote.Serial), "first-round no");
Check(vote.Finish([1,3],750,true) && vote.Accepted, "disconnected no excluded and abstention not yes");
Check(vote.Yes == 1 && vote.No == 0, "eligible tally");
Check(!vote.Start(false,[1],999), "accepted vote locked");
vote.Restore(true,true,true);
Check(vote.Accepted && !vote.Active, "same-map reload restores mode");
vote.Restore(false,false,false);
Check(!vote.Accepted && !vote.WarmupOffered && !vote.FirstRoundOffered, "next map clears mode");
Check(vote.Start(false,[1],1000), "first round fallback without warmup");
Check(vote.Finish([1],31000,false) && !vote.Accepted, "no votes never activate");
vote.Restore(false,false,false);
Check(vote.Start(true,[1,2],32000), "fresh warmup for cancellation test");
int cancelledSerial=vote.Serial;
Check(vote.Cast(1,true,32001,cancelledSerial), "vote before conflict");
vote.Cancel();
Check(!vote.Active && !vote.Accepted && vote.WarmupOffered, "map vote conflict cancels without using partial votes");
Check(!vote.Cast(2,true,32002,cancelledSerial), "cancelled menu cannot vote");
Check(vote.Start(false,[1,2],32003), "cancelled warmup leaves first round opportunity");
Check(PistolVote.EligibleTeam(1), "spectators can vote");
Check(PistolVote.EligibleTeam(2) && PistolVote.EligibleTeam(3), "T and CT can vote");
Check(!PistolVote.EligibleTeam(0), "unassigned clients do not vote before joining");
Check(!PistolVote.EligibleTeam(4), "invalid team cannot vote");
vote.Restore(false, false, false);
(ulong Steam, int Team)[] people = [(10, 1), (20, 2), (30, 3), (10, 2), (40, 0)];
var eligible = people.Where(player => PistolVote.EligibleTeam(player.Team)).Select(player => player.Steam).ToArray();
Check(vote.Start(true, eligible, 33000), "mixed electorate starts with spectators and both playing teams");
Check(vote.Cast(10, true, 33001, vote.Serial), "spectator yes is accepted");
Check(!vote.Cast(10, false, 33002, vote.Serial), "switching from spectator to T cannot double-vote");
Check(!vote.Cast(40, true, 33003, vote.Serial), "unassigned client excluded");
Check(vote.Cast(20, false, 33004, vote.Serial) && vote.Cast(30, true, 33005, vote.Serial), "both playing votes count");
Check(vote.Finish(eligible, 33006, true) && vote.Yes == 2 && vote.No == 1 && vote.Accepted,
    "spectator has equal voice and breaks a one-to-one tie");
Console.WriteLine($"{n} Pistolenabstimmungs- und Waffenregelprüfungen erfolgreich");
