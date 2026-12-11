using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Items;

namespace XianXia.Common.Systems;

public sealed partial class ClientSaveAuditSystem
{
    private int bagFrame;
    private int killFrame;
    private bool restoredWyrm;

    private bool CheckBossKills(Player player)
    {
        var sources = SummonAuditSystem.BagSources;
        if (killFrame++ == 0)
        {
            if (!Main.expertMode || player.dead || sources.Length != 12)
                return BagFailure("expected a live expert world fixture");
            savedInventory = player.inventory.Take(50).ToArray();
            for (int i = 0; i < 50; i++) player.inventory[i] = new Item();
            foreach (var source in sources)
            {
                int bag = Mod.Find<ModItem>(source.Boss + "Bag").Type;
                int material = Mod.Find<ModItem>(source.Material).Type;
                var existing = Main.item.Where(item => item.active).ToHashSet();
                int slot = NPC.NewNPC(player.GetSource_Misc("ClientBagAudit"), (int)player.Center.X,
                    (int)player.Center.Y, Mod.Find<ModNPC>(source.Boss).Type);
                if (slot >= Main.maxNPCs) return BagFailure(source.Boss + " spawn");
                NPC npc = Main.npc[slot];
                npc.target = player.whoAmI;
                DownedBossSystem.DownedBosses.Remove(source.Progress);
                if (source.Boss == "SpiritVeinWyrm") DownedBossSystem.DownedSpiritVeinWyrm = false;
                int life = npc.life;
                player.ApplyDamageToNPC(npc, 100, 0f, 1, false, DamageClass.Generic);
                if (!npc.active || npc.life >= life || !npc.playerInteraction[player.whoAmI])
                    return BagFailure(source.Boss + " participation");
                npc.StrikeNPC(new NPC.HitInfo { Damage = npc.life + 100, HitDirection = 1 }, noPlayerInteraction: true);
                var drops = Main.item.Where(item => item.active && !existing.Contains(item)).ToArray();
                if (npc.active || !DownedBossSystem.DownedBosses.Contains(source.Progress)
                    || drops.Where(item => item.type == bag).Sum(item => item.stack) != 1
                    || drops.Any(item => item.type == material))
                    return BagFailure($"{source.Boss} death or drops: {string.Join(",", drops.Select(item => item.type))}");
            }
            return false;
        }

        foreach (var source in sources)
        {
            int bag = Mod.Find<ModItem>(source.Boss + "Bag").Type;
            int held = player.inventory.Take(50).Where(item => item.type == bag).Sum(item => item.stack);
            int ground = Main.item.Where(item => item.active && item.type == bag).Sum(item => item.stack);
            if (held + ground != 1 || killFrame > 180)
                return BagFailure($"{source.Boss} bag held={held}, ground={ground}");
            if (held == 0)
            {
                if (killFrame % 20 == 0) player.Center = Main.item.First(item => item.active && item.type == bag).Center;
                return false;
            }
        }
        Mod.Logger.Info("XianXia 12 expert boss kills and bag pickups passed");
        return true;
    }

    private bool CheckBagRewards(Player player)
    {
        var specs = SummonAuditSystem.BagExpectations;
        int Find(string name) => Mod.Find<ModItem>(name).Type;
        if (bagFrame++ == 0)
        {
            if (Mod.GetContent<CultivationBossBag>().Count() != specs.Length || specs.Length != 12)
                return BagFailure("registration count");
            // Retain each earned bag and add one copy to test same-frame repeat clicks.
            var earned = specs.Select(spec => player.inventory.Take(50).Single(item =>
                item.type == Find(spec.Boss + "Bag") && item.stack == 1)).ToArray();
            for (int i = 0; i < 50; i++)
                player.inventory[i] = new Item(ItemID.StoneBlock, Item.CommonMaxStack);
            bool right = Main.mouseRight, release = Main.mouseRightRelease;
            int split = Main.stackSplit;
            Item cursor = Main.mouseItem;
            try
            {
                Main.mouseItem = new Item();
                for (int i = 0; i < specs.Length; i++)
                {
                    var spec = specs[i];
                    int bag = Find(spec.Boss + "Bag");
                    player.inventory[i] = earned[i];
                    player.inventory[i].stack++;
                    var existing = Main.item.Where(item => item.active).ToHashSet();
                    Main.mouseRight = Main.mouseRightRelease = true;
                    Main.stackSplit = 0;
                    ItemSlot.RightClick(player.inventory, ItemSlot.Context.InventoryItem, i);
                    ItemSlot.RightClick(player.inventory, ItemSlot.Context.InventoryItem, i);
                    var drops = Main.item.Where(item => item.active && !existing.Contains(item)).ToArray();
                    int Count(string name) => drops.Where(item => item.type == Find(name)).Sum(item => item.stack);
                    if (player.inventory[i].type != bag || player.inventory[i].stack != 1
                        || Count(spec.Expert) != 1 || Count(spec.Primary) < spec.Min || Count(spec.Primary) > spec.Max
                        || Count(spec.Secondary) < spec.SecondMin || Count(spec.Secondary) > spec.SecondMax
                        || (spec.Boss == "SpiritVeinWyrm" && (Count("LowGradeSpiritCore") != 1 || Count("SpiritVeinScale") is < 12 or > 18))
                        || (spec.Boss == "OldHeavenDaoCore" && (Count("RouteMaterial") != 1 || Count("SilentTabletDecoration") != 1)))
                        return BagFailure(spec.Boss + " consumption or loot");
                }
            }
            finally
            {
                Main.mouseRight = right;
                Main.mouseRightRelease = release;
                Main.stackSplit = split;
                Main.mouseItem = cursor;
            }
            return false;
        }

        int collected = 0;
        foreach (var spec in specs)
        {
            int expert = Find(spec.Expert);
            int held = player.inventory.Take(50).Where(item => item.type == expert).Sum(item => item.stack);
            int ground = Main.item.Where(item => item.active && item.type == expert).Sum(item => item.stack);
            if (held + ground != 1 || (bagFrame <= 6 && held != 0))
                return BagFailure($"{spec.Boss} held={held}, ground={ground}");
            collected += held;
        }
        if (bagFrame == 6)
        {
            // Clear all test slots including unopened bags. Random bonus drops
            // can otherwise consume the last space before all accessories arrive.
            for (int i = 0; i < 50; i++) player.inventory[i] = new Item();
        }
        if (bagFrame >= 30 && bagFrame % 15 == 0 && collected < specs.Length)
        {
            var experts = specs.Select(spec => Find(spec.Expert)).ToHashSet();
            Item pending = Main.item.First(item => item.active && experts.Contains(item.type));
            int free = player.inventory.Take(50).Count(item => item.IsAir);
            Mod.Logger.Info($"Bag pickup pending {pending.type}, distance={player.Distance(pending.Center)}, free={free}");
            if (free == 0)
            {
                for (int i = 0; i < 50; i++)
                    if (!experts.Contains(player.inventory[i].type)) player.inventory[i] = new Item();
            }
            // Follow scattered drops without changing their position or pickup timers.
            player.Center = pending.Center;
        }
        if (bagFrame < 60 || (collected < specs.Length && bagFrame < 240)) return false;
        if (collected != specs.Length) return BagFailure($"collected {collected}");
        savedInventory.CopyTo(player.inventory, 0);
        savedInventory = null;
        Mod.Logger.Info("XianXia 12 bag rewards passed full inventory and pickup");
        return true;
    }

    private bool BagFailure(string detail)
    {
        phase = null;
        Mod.Logger.Error($"Bag probe frame {bagFrame}: {detail}");
        return false;
    }
}
