using System.IO;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int summonStep;
    private static readonly string[] SummonItems =
    {
        "SummonGardenBrokenKey", "SummonOldFurnaceEmber", "SummonThunderCallingJade",
        "SummonThunderCallingJadeThunderMarshJiao", "SummonStarAbyssMembrane",
        "SummonSectTrialToken", "SummonSectTrialTokenGreenwoodMedicineKingEcho",
        "SummonHeavenTabletRubbing", "SummonHeavenTabletRubbingBrokenHeavenInspector",
        "SummonMoonboneRitualTalisman", "SummonMoonboneRitualTalismanOldHeavenDaoCore",
        "SpiritVeinIncense"
    };

    private void CheckSummonItems(bool server)
    {
        if (Main.player.Take(2).Any(p => !p.active || p.dead ||
            server && !p.GetModPlayer<XianXiaPlayer>().NetworkInitialized)) return;
        if (++stable <= 30)
        {
            if (stable == 30) Report($"Loopback summons ready {role}");
            return;
        }
        if (!matched && !File.Exists(Path.Combine(Main.SavePath, $"summon-{summonStep}.enabled"))) return;
        bool allowed = summonStep == SummonItems.Length - 1;
        int type = Mod.Find<ModItem>(SummonItems[summonStep]).Type;
        if (!matched && !server)
        {
            var actor = Main.LocalPlayer;
            if (Main.ActivePlayerFileData.IsCloudSave || Main.ActivePlayerFileData.Player != actor ||
                Path.GetFullPath(Main.ActivePlayerFileData.Path) != Path.Combine(Main.SavePath, "Players", role + ".plr"))
            {
                FailWipe("unexpected summon character");
                return;
            }
            actor.selectedItem = 0;
            actor.inventory[0] = new Item(type, 2);
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, actor.whoAmI, 0);
            NetMessage.SendData(MessageID.PlayerControls, -1, -1, null, actor.whoAmI);
            var item = (CultivationBossSummonItem)actor.HeldItem.ModItem;
            if (!allowed && item.CanUseItem(actor))
            {
                FailWipe($"unexpected local summon gate {item.Name}");
                return;
            }
            // Exercise duplicate requests even after the local eligibility check refuses use.
            item.UseItem(actor);
            item.UseItem(actor);
        }
        matched = true;
        int bosses = Main.npc.Count(n => n.active && n.boss);
        if (bosses > (allowed ? 1 : 0))
        {
            FailWipe($"unexpected boss count {bosses} at {summonStep}");
            return;
        }
        for (int i = 0; server && i < 2; i++)
            if (Main.player[i].GetModPlayer<XianXiaPlayer>().BossSummonCooldown > 0)
                cooldownSeen |= 1 << i;
        Item a = Main.player[0].inventory[0], b = Main.player[1].inventory[0];
        bool valid = a.type == type && b.type == type && (!server || cooldownSeen == 3)
            && (allowed ? bosses == 1 && NPC.AnyNPCs(Mod.Find<ModNPC>("SpiritVeinWyrm").Type)
                && (a.stack, b.stack) is (1, 2) or (2, 1) : a.stack == 2 && b.stack == 2);
        matching = valid ? matching + 1 : 0;
        if (matching == 60)
        {
            Report($"Loopback summons {role} step={summonStep} item={SummonItems[summonStep]} stacks={a.stack},{b.stack} bosses={bosses}");
            if (++summonStep == SummonItems.Length) role = null;
            matched = false;
            matching = cooldownSeen = wormTicks = 0;
        }
        else if (++wormTicks > 360)
            FailWipe($"summon {summonStep} cooldown={cooldownSeen} stacks={a.stack},{b.stack} bosses={bosses}");
    }
}
