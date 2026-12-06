using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.SchemaDefinitions;

namespace LPLK_Weapons;

public sealed partial class Plugin
{
    private bool PistolWeaponBlocked(CBasePlayerWeapon weapon)
    {
        string definition = WeaponName(weapon);
        return PistolModeBlocks(definition == "weapon_unknown" ? weapon.DesignerName : definition);
    }

    private void StripPistolInventories()
    {
        foreach (var player in Core.PlayerManager.GetAllValidPlayers()) StripPistolInventory(player);
    }

    private void StripPistolInventory(IPlayer player)
    {
        if (!PistolModeActive || player is not { IsValid: true, IsAlive: true } ||
            player.Controller is not { IsValid: true, TeamNum: 2 or 3 } ||
            player.PlayerPawn is not { IsValid: true, WeaponServices: {} weapons })
            return;

        try
        {
            foreach (var handle in weapons.MyWeapons.ToArray())
            {
                if (handle.Value is not { IsValid: true } weapon || !PistolWeaponBlocked(weapon) ||
                    !weapons.MyWeapons.Any(owned => owned.Raw == handle.Raw))
                    continue;

                weapons.RemoveWeapon(weapon);
                if (!weapons.MyWeapons.Any(owned => owned.Raw == handle.Raw)) pistolWeaponsRemoved++;
            }
        }
        catch (Exception error) { Error(error); }
    }

    private void QueuePistolInventory(IPlayer? player)
    {
        if (!PistolModeActive || player is not { IsValid: true }) return;
        var map = pistolVoteMap;
        var session = player.SessionId;
        int slot = player.PlayerID;
        long life = lives.GetValueOrDefault(slot);
        Core.Scheduler.NextWorldUpdate(() =>
        {
            if (!module.Active || !PistolModeActive || pistolVoteMap != map || lives.GetValueOrDefault(slot) != life) return;
            if (Core.PlayerManager.GetPlayer(slot) is { IsValid: true } current && current.SessionId == session)
                StripPistolInventory(current);
        });
    }
}
