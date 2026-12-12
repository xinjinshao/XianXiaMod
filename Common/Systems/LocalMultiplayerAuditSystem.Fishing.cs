using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Content.Tiles.Construction;
using XianXia.Content.Items.Fishing;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool fishingCrateSeeded, fishingCrateReady, fishingCrateOpened;
    private bool fishingCrateLockChecked, fishingCrateLockReported, fishingCrateUnlocked;
    private int fishingRewardStableTicks, fishingCrateProgressStep;
    private int fishingDustAwarded;
    private bool fishedMoonboneCrafted, fishedMoonboneReported;
    private bool moonboneBenchSitePrepared, moonboneBenchPlaced;
    private bool fishingPondPrepared, fishingPondReported, fishingRodUsed;
    private bool fishingBobberReported, fishingReelStarted, fishedCrateReported;
    private long fishingNaturalLandedAt;
    private bool fishingNaturalBiteReported;
    private bool fishingOrdinaryReelPending;
    private Dictionary<int, int> fishingInventoryBefore;
    private bool fishingSaleCompleted;
    private int fishingCastTicks, fishingUpdateFrames, fishingReelTicks;
    private int fishingWetTicks, fishingBobberIdentity = -1;
    private int fishingBites;
    private bool fishingBiting;
    private readonly Terraria.Utilities.UnifiedRandom fishingAuditRandom = new(464);
    private bool fishingTalismanCrafted, fishingTalismanReported, fishingTalismanUsed, fishingAwakeningCompleted;
    private bool fishingWorldSaved;
    private int fishingStonesAwarded, fishingGelAwarded;
    private int fishingReloadStableTicks;
    private bool fishingDisconnectReported;

    private void WatchFishingDisconnect()
    {
        if (fishingDisconnectReported || Main.player[0].active
            || !File.Exists(Path.Combine(Main.SavePath, "watch-fished-disconnect.enabled"))) return;
        fishingDisconnectReported = true;
        Report("Loopback fishing angler disconnected server");
    }

    private static (CultivationFishingCrate Crate, int Tile) FishingCastSite(string root)
    {
        if (File.Exists(Path.Combine(root, "fishing-moonbone.enabled")))
            return (ModContent.GetInstance<MoonboneFishingCrate>(), ModContent.TileType<MoonboneConstructedTile>());
        if (File.Exists(Path.Combine(root, "fishing-heaven.enabled")))
            return (ModContent.GetInstance<HeavenFishingCrate>(), ModContent.TileType<FallenHeavenConstructedTile>());
        if (File.Exists(Path.Combine(root, "fishing-sect.enabled")))
            return (ModContent.GetInstance<SectFishingCrate>(), ModContent.TileType<SectRuinConstructedTile>());
        if (File.Exists(Path.Combine(root, "fishing-star-abyss.enabled")))
            return (ModContent.GetInstance<StarAbyssFishingCrate>(), ModContent.TileType<StarAbyssConstructedTile>());
        if (File.Exists(Path.Combine(root, "fishing-thunder.enabled")))
            return (ModContent.GetInstance<ThunderFishingCrate>(), ModContent.TileType<ThunderConstructedTile>());
        if (File.Exists(Path.Combine(root, "fishing-furnace.enabled")))
            return (ModContent.GetInstance<FurnaceFishingCrate>(), ModContent.TileType<FurnaceConstructedTile>());
        if (File.Exists(Path.Combine(root, "fishing-greenwood.enabled")))
            return (ModContent.GetInstance<GreenwoodFishingCrate>(), ModContent.TileType<GreenwoodConstructedTile>());
        return (ModContent.GetInstance<SpiritVeinFishingCrate>(), ModContent.TileType<SpiritVeinConstructedTile>());
    }

    private void CheckFishingCast(bool server)
    {
        int x = Main.spawnTileX, y = Main.spawnTileY;
        const int width = 48, depth = 15, rodSlot = 8, baitSlot = 9;
        const int bankWidth = 10, aimOffset = 14;
        Player angler = Main.player[0];
        bool localAngler = !server && role == "Reader0";
        string root = Main.SavePath;
        if (File.Exists(Path.Combine(root, "return-fished-rewards.enabled")))
        {
            CheckReloadedFishingRewards(angler, x, y);
            return;
        }
        bool landCrate = File.Exists(Path.Combine(root, "fishing-land.enabled"));
        bool naturalBite = File.Exists(Path.Combine(root, "fishing-natural-bite.enabled"));
        bool naturalCrate = File.Exists(Path.Combine(root, "fishing-natural-crate.enabled"));
        bool reelEveryBite = File.Exists(Path.Combine(root, "fishing-natural-reel.enabled"));
        bool awaken = File.Exists(Path.Combine(root, "fishing-awaken.enabled"));
        var (fishingCrate, biomeTile) = FishingCastSite(root);
        int tier = fishingCrate.ProgressionTier;
        bool needsHardmode = tier >= 1, needsPlantera = tier >= 2, needsGolem = tier >= 3, needsMoonLord = tier >= 4;
        if (fishingCrate is StarAbyssFishingCrate)
            x += 200; // The fixture's spawn is already within a generated Thunder Marsh.
        ModBiome biome = fishingCrate.CatchBiome();
        int rodType = landCrate ? ItemID.GoldenFishingRod : ItemID.WoodFishingPole;
        int baitType = landCrate ? ItemID.MasterBait : ItemID.Worm;
        Vector2 stand = new((x - 4) * 16 + 8, y * 16 - 22);
        if (!server && role == "Reader1")
        {
            Main.LocalPlayer.Center = stand - new Vector2(48, 0);
            Main.LocalPlayer.velocity = Vector2.Zero;
        }
        if (server && !fishingPondPrepared)
        {
            int bankDepth = fishingCrate is SpiritVeinFishingCrate ? 4 : depth + 2;
            if (needsHardmode)
            {
                Main.hardMode = true;
                NPC.downedPlantBoss = needsPlantera;
                NPC.downedGolemBoss = needsGolem;
                NPC.downedMoonlord = needsMoonLord;
                NetMessage.SendData(MessageID.WorldData);
            }
            for (int dx = -bankWidth; dx <= width; dx++)
            for (int dy = -12; dy <= depth + 1; dy++)
            {
                Tile tile = Main.tile[x + dx, y + dy];
                tile.ClearEverything();
                if (dy == depth + 1 || (dx == width && dy >= 0) || (dx < 0 && dy >= 0))
                    tile.ResetToType(dx < 0 && dy < bankDepth || needsPlantera && dy == depth + 1 ? (ushort)biomeTile : TileID.Stone);
                else if (dy >= 1 && dx >= 0)
                {
                    tile.LiquidType = LiquidID.Water;
                    tile.LiquidAmount = byte.MaxValue;
                }
            }
            NetMessage.SendTileSquare(-1, x - bankWidth, y - 12, bankWidth + width + 1, depth + 14);
            if (awaken)
            {
                WorldGen.PlaceObject(x - 7, y - 1, TileID.WorkBenches);
                NetMessage.SendTileSquare(-1, x - 8, y - 2, 4, 3);
            }
            fishingPondPrepared = true;
        }
        if (localAngler)
        {
            angler.Center = stand;
            angler.velocity = Vector2.Zero;
            if (!fishingTalismanUsed) angler.selectedItem = rodSlot;
            if (!fishingPondPrepared)
            {
                if (!angler.inventory[rodSlot].IsAir || !angler.inventory[baitSlot].IsAir)
                {
                    FailWipe("fishing cast fixture slots are occupied");
                    return;
                }
                angler.inventory[rodSlot] = new Item(rodType);
                angler.inventory[baitSlot] = new Item(baitType, landCrate ? 99 : 5);
                if (naturalCrate)
                    angler.AddBuff(BuffID.Crate, 60 * 60 * 15);
                if (reelEveryBite)
                    fishingInventoryBefore = angler.inventory.Take(58).Where(item => !item.IsAir)
                        .GroupBy(item => item.type).ToDictionary(group => group.Key, group => group.Sum(item => item.stack));
                fishingPondPrepared = true;
            }
        }
        if (!fishingPondReported && angler.InModBiome(biome)
            && (!needsHardmode || Main.hardMode && NPC.downedPlantBoss == needsPlantera
                && NPC.downedGolemBoss == needsGolem && NPC.downedMoonlord == needsMoonLord
                && angler.GetModPlayer<CultivationFishingPlayer>().CurrentCrateSite().Crate == fishingCrate)
            && angler.inventory[rodSlot].type == rodType
            && angler.inventory[baitSlot].type == baitType
            && Main.tile[x + width / 2, y + 4].LiquidAmount > 0)
        {
            fishingPondReported = true;
            Report($"Loopback fishing pond ready {role}");
        }
        if (!File.Exists(Path.Combine(root, "cast-fishing-rod.enabled"))) return;
        int bobberType = angler.inventory[rodSlot].shoot;
        if (localAngler && (!fishingRodUsed || (!fishingBobberReported && fishingCastTicks % 120 == 0
            && !Main.projectile.Any(p => p.active && p.bobber && p.owner == angler.whoAmI))))
        {
            UseAuditItemOnTile(angler, rodSlot, x + aimOffset, y + 4, stand);
            fishingRodUsed = true;
        }
        if (fishingBobberReported)
        {
            if (naturalBite && localAngler && !fishingNaturalBiteReported)
            {
                var naturalBobber = Main.projectile.FirstOrDefault(projectile => projectile.active && projectile.bobber
                    && projectile.owner == angler.whoAmI && projectile.identity == fishingBobberIdentity);
                if (naturalBobber is { wet: true } && naturalBobber.ai[1] < 0)
                {
                    long milliseconds = (long)System.Diagnostics.Stopwatch.GetElapsedTime(fishingNaturalLandedAt).TotalMilliseconds;
                    Report($"Loopback natural fishing bite {role} identity={fishingBobberIdentity} milliseconds={milliseconds}");
                    fishingNaturalBiteReported = true;
                }
            }
            else if (!naturalBite && File.Exists(Path.Combine(root, "fish-for-crate.enabled")))
                CheckFishingCatch(angler, localAngler, rodSlot, bobberType, x + aimOffset, y + 4, stand, fishingCrate, naturalCrate, reelEveryBite);
            return;
        }
        if (++fishingCastTicks > 480)
        {
            string bobbers = string.Join(";", Main.projectile
                .Where(p => p.active && p.bobber && p.owner == angler.whoAmI)
                .Select(p => $"{p.type}/{p.identity}/{p.Center}/{p.velocity}/wet={p.wet}"));
            FailWipe($"fishing bobber failed to reach pond: aim={x + aimOffset},{y + 4} {bobbers}");
            return;
        }
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (!projectile.bobber || projectile.owner != angler.whoAmI || projectile.type != bobberType) continue;
            Point landing = projectile.Center.ToTileCoordinates();
            if (landing.X < x || landing.X >= x + width || landing.Y < y || landing.Y > y + depth
                || Main.tile[landing.X, y + 4].LiquidType != LiquidID.Water) continue;
            if (fishingBobberIdentity != projectile.identity)
            {
                fishingBobberIdentity = projectile.identity;
                fishingWetTicks = 0;
            }
            // A bobber can bob across the surface. Require one wet frame and a stable identity near it.
            if (fishingWetTicks == 0 && !projectile.wet) continue;
            if (++fishingWetTicks < 15) return;
            Report($"Loopback fishing bobber landed {role} identity={projectile.identity}");
            fishingBobberReported = true;
            if (naturalBite || naturalCrate)
                fishingNaturalLandedAt = System.Diagnostics.Stopwatch.GetTimestamp();
            else if (!landCrate)
                role = null;
            return;
        }
        fishingWetTicks = 0;
    }

    private void CheckFishingCatch(Player angler, bool localAngler, int rodSlot, int bobberType, int aimX, int aimY, Vector2 stand,
        CultivationFishingCrate fishingCrate, bool naturalCrate, bool reelEveryBite)
    {
        bool moonbone = fishingCrate is MoonboneFishingCrate;
        int crate = fishingCrate.Type;
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        int material = fishingCrate.BiomeMaterialType;
        bool openFishedCrate = File.Exists(Path.Combine(Main.SavePath, "fishing-open.enabled"));
        Player observer = Main.player[1];
        if (fishedCrateReported)
        {
            if (fishingRewardStableTicks >= 30 && File.Exists(Path.Combine(Main.SavePath, "sell-fished-rewards.enabled")))
            {
                if (localAngler && !fishingSaleCompleted && !SellFishedRewards(angler, stone, material)) return;
                if (FishingInventoryCount(angler, stone) == 0 && FishingInventoryCount(angler, material) == 0
                    && !observer.HasItem(stone) && !observer.HasItem(material))
                {
                    Report($"Loopback fishing sale inventory cleared {role}");
                    role = null;
                }
                return;
            }
            bool awaken = File.Exists(Path.Combine(Main.SavePath, "fishing-awaken.enabled"));
            if (awaken && fishingStonesAwarded > 0)
            {
                CheckFishedAwakening(angler, observer, localAngler, stone, material);
                return;
            }
            if (!File.Exists(Path.Combine(Main.SavePath, "open-fishing-crate.enabled"))) return;
            if (localAngler && !fishingCrateOpened)
            {
                int slot = System.Array.FindIndex(angler.inventory, 0, 58, item => item.type == crate && item.stack == 1);
                if (slot < 0 || !Main.mouseItem.IsAir)
                {
                    FailWipe("the fished crate or empty cursor was lost before opening");
                    return;
                }
                RightClickAuditInventorySlot(angler.inventory, slot);
                if (FishingInventoryCount(angler, crate) != 0)
                {
                    FailWipe("opening did not consume the fished crate");
                    return;
                }
                fishingCrateOpened = true;
            }
            if (moonbone && fishingRewardStableTicks >= 30)
                CheckFishedMoonboneCraft(Main.netMode == NetmodeID.Server, localAngler, angler, observer, material);
            else
                CheckFishingRewards(angler, observer, crate, 0, stone, material, awaken, craftMoonbone: moonbone);
            return;
        }
        var bobber = Main.projectile.FirstOrDefault(p => p.active && p.bobber && p.owner == angler.whoAmI && p.type == bobberType);
        if (localAngler && !fishingReelStarted)
        {
            angler.accFishingLine = true;
            if (!naturalCrate) angler.cratePotion = true;
            if (bobber == null)
            {
                fishingOrdinaryReelPending = fishingBiting = false;
                UseAuditItemOnTile(angler, rodSlot, aimX, aimY, stand);
                if (++fishingReelTicks > 240) FailWipe("fishing rod could not recast");
                return;
            }
            if (fishingOrdinaryReelPending)
            {
                if (++fishingReelTicks > 240) FailWipe("ordinary fishing retraction did not finish");
                return;
            }
            fishingReelTicks = 0;
            // The timed sample observes ordinary game ticks. Other scenarios advance bounded batches.
            for (int i = 0; i < (naturalCrate ? 1 : 40) && bobber.active && bobber.wet; i++)
            {
                bool biting = bobber.ai[1] < 0;
                if (biting && !fishingBiting) fishingBites++;
                fishingBiting = biting;
                if (biting && (bobber.ai.Contains((float)crate) || bobber.localAI.Contains((float)crate)))
                {
                    if (naturalCrate)
                    {
                        long milliseconds = (long)System.Diagnostics.Stopwatch.GetElapsedTime(fishingNaturalLandedAt).TotalMilliseconds;
                        Report($"Loopback natural fishing crate bite {role} milliseconds={milliseconds} bites={fishingBites}");
                    }
                    Report($"Loopback fishing crate bite {role} frames={fishingUpdateFrames}");
                    UseAuditItemOnTile(angler, rodSlot, aimX, aimY, stand);
                    fishingReelStarted = true;
                    break;
                }
                if (naturalCrate)
                {
                    if (reelEveryBite && biting)
                    {
                        UseAuditItemOnTile(angler, rodSlot, aimX, aimY, stand);
                        fishingOrdinaryReelPending = true;
                    }
                    break;
                }
                var previousRandom = Main.rand;
                try
                {
                    Main.rand = fishingAuditRandom;
                    bobber.Update(bobber.whoAmI);
                }
                finally { Main.rand = previousRandom; }
                if (++fishingUpdateFrames > 120_000)
                {
                    var (eligibleCrate, _) = angler.GetModPlayer<CultivationFishingPlayer>().CurrentCrateSite();
                    FailWipe($"native {fishingCrate.Name} bite timed out after {fishingBites} bites; eligible={eligibleCrate?.Name}, hardmode={Main.hardMode}, ai={string.Join(",", bobber.ai)}, local={string.Join(",", bobber.localAI)}");
                    return;
                }
            }
            if (bobber.active && !bobber.wet && ++fishingCastTicks > 240)
            {
                UseAuditItemOnTile(angler, rodSlot, aimX, aimY, stand);
                fishingCastTicks = 0;
            }
        }
        if (localAngler && fishingReelStarted && ++fishingReelTicks > 240)
        {
            FailWipe("native fishing retraction did not deliver a crate");
            return;
        }
        if (bobber is { active: true } || FishingInventoryCount(angler, crate) != 1 || observer.HasItem(crate))
            return;
        if (openFishedCrate && (angler.HasItem(stone) || angler.HasItem(material) || observer.HasItem(stone) || observer.HasItem(material)))
        {
            FailWipe("fished crate fixture already contains rewards");
            return;
        }
        Report($"Loopback fishing crate landed {role} inventory=1 observer=0");
        if (localAngler && reelEveryBite)
        {
            int otherItems = angler.inventory.Take(58).Where(item => !item.IsAir && item.type != crate)
                .GroupBy(item => item.type).Sum(group => System.Math.Max(0,
                    group.Sum(item => item.stack) - fishingInventoryBefore.GetValueOrDefault(group.Key)));
            int baitSpent = fishingInventoryBefore.GetValueOrDefault(ItemID.MasterBait) - FishingInventoryCount(angler, ItemID.MasterBait);
            Report($"Loopback natural fishing inventory {role} otherItems={otherItems} baitSpent={baitSpent}");
        }
        fishedCrateReported = true;
        if (!openFishedCrate) role = null;
    }

    private static int FishingInventoryCount(Player player, int type) => player.inventory.Take(58)
        .Where(item => item.type == type).Sum(item => item.stack);

    private void CheckFishingCrateOpening(bool server)
    {
        const int crateSlot = 8;
        Player angler = Main.player[0], observer = Main.player[1];
        string root = Main.SavePath;
        bool gated = File.Exists(Path.Combine(root, "fishing-crate-gate.enabled"));
        bool moonbone = File.Exists(Path.Combine(root, "fishing-crate-moonbone.enabled"));
        int crate = moonbone ? ModContent.ItemType<MoonboneFishingCrate>()
            : gated ? ModContent.ItemType<StarAbyssFishingCrate>() : ModContent.ItemType<SpiritVeinFishingCrate>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        int material = moonbone ? ModContent.ItemType<ColdMoonDust>()
            : gated ? ModContent.ItemType<StarAbyssMembrane>() : ModContent.ItemType<SpiritGel>();
        bool localAngler = !server && role == "Reader0";
        bool opening = File.Exists(Path.Combine(root, "open-fishing-crate.enabled"));

        if (!opening)
        {
            if (localAngler && !fishingCrateSeeded)
            {
                if (!angler.inventory[crateSlot].IsAir)
                {
                    FailWipe("fishing crate fixture slot is occupied");
                    return;
                }
                angler.inventory[crateSlot] = new Item(crate, 2);
                fishingCrateSeeded = true;
            }
            if (!fishingCrateReady && FishingInventoryCount(angler, crate) == 2 && !angler.HasItem(stone)
                && !angler.HasItem(material) && !observer.HasItem(crate)
                && !observer.HasItem(stone) && !observer.HasItem(material))
            {
                if (gated && Main.hardMode)
                {
                    FailWipe("gated fishing crate fixture must start before Hardmode");
                    return;
                }
                fishingCrateReady = true;
                Report($"Loopback fishing crate ready {role}");
            }
            if (gated && fishingCrateReady)
                CheckFishingCrateGate(server, localAngler, angler, observer, crateSlot, crate, stone, material, root, moonbone);
            return;
        }
        if (localAngler && !fishingCrateOpened)
        {
            if (!Main.mouseItem.IsAir || angler.inventory[crateSlot].type != crate || angler.inventory[crateSlot].stack != 2)
            {
                FailWipe("invalid fishing crate stack or cursor");
                return;
            }
            RightClickAuditInventorySlot(angler.inventory, crateSlot);
            if (angler.inventory[crateSlot].type != crate || angler.inventory[crateSlot].stack != 1)
            {
                FailWipe("native fishing crate right-click did not consume exactly one");
                return;
            }
            fishingCrateOpened = true;
        }

        if (moonbone && fishingRewardStableTicks >= 30)
        {
            CheckFishedMoonboneCraft(server, localAngler, angler, observer, material);
            return;
        }
        CheckFishingRewards(angler, observer, crate, 1, stone, material, craftMoonbone: moonbone);
    }

    private void CheckFishingRewards(Player angler, Player observer, int crate, int cratesLeft, int stone, int material,
        bool awaken = false, bool craftMoonbone = false)
    {
        int stones = FishingInventoryCount(angler, stone), materials = FishingInventoryCount(angler, material);
        if (FishingInventoryCount(angler, crate) != cratesLeft || stones is < CultivationFishingCrate.StoneMin or > CultivationFishingCrate.StoneMax
            || materials is < CultivationFishingCrate.MaterialMin or > CultivationFishingCrate.MaterialMax
            || observer.HasItem(crate) || observer.HasItem(stone) || observer.HasItem(material))
        {
            fishingRewardStableTicks = 0;
            return;
        }
        if (++fishingRewardStableTicks != 30) return;
        bool reload = File.Exists(Path.Combine(Main.SavePath, "fishing-reload.enabled"));
        if (reload && !awaken && !craftMoonbone && role == "Reader0" && !SaveFishingCharacter(angler)) return;
        Report($"Loopback fishing crate opened {role} stones={stones} material={materials}");
        if (awaken)
        {
            fishingStonesAwarded = stones;
            fishingGelAwarded = materials;
        }
        else if (craftMoonbone) fishingDustAwarded = materials;
        else if (!reload && !File.Exists(Path.Combine(Main.SavePath, "fishing-sale.enabled"))) role = null;
    }

    private bool SellFishedRewards(Player angler, int stone, int material)
    {
        int npcSlot = System.Array.FindIndex(Main.npc, 0, Main.maxNPCs, npc => !npc.active);
        if (npcSlot < 0 || !Main.mouseItem.IsAir)
        {
            FailWipe("fishing sale requires an unused local NPC slot and an empty cursor");
            return false;
        }

        NPC previousNpc = Main.npc[npcSlot];
        var previous = (angler.talkNPC, Main.npcShop, Main.oldNPCShop, Main.instance.shop[1],
            Main.shopSellbackHelper, angler.currentShoppingSettings);
        long Balance() => Utils.CoinsCount(out _, angler.inventory) + Utils.CoinsCount(out _, angler.bank.item)
            + Utils.CoinsCount(out _, angler.bank2.item) + Utils.CoinsCount(out _, angler.bank3.item)
            + Utils.CoinsCount(out _, angler.bank4.item);
        try
        {
            var merchant = new NPC { whoAmI = npcSlot };
            merchant.SetDefaults(NPCID.Merchant);
            merchant.Center = angler.Center;
            merchant.active = true;
            Main.npc[npcSlot] = merchant;
            angler.SetTalkNPC(npcSlot, false);
            Main.SetNPCShopIndex(1);
            Main.instance.shop[1] = new Chest();
            Main.shopSellbackHelper = new ItemShopSellbackHelper();
            angler.currentShoppingSettings = new ShoppingSettings { PriceAdjustment = 1.0 };

            long initialBalance = Balance(), quoted = 0;
            for (int slot = 0; slot < 58; slot++)
            {
                Item item = angler.inventory[slot];
                if (item.type != stone && item.type != material) continue;
                angler.GetItemExpectedPrice(item, out long adjusted, out _);
                long expected = System.Math.Max(1, adjusted / 5) * item.stack;
                long before = Balance();
                ItemSlot.SellOrTrash(angler.inventory, ItemSlot.Context.InventoryItem, slot);
                if (!angler.inventory[slot].IsAir || Balance() - before != expected)
                {
                    FailWipe($"native fishing sale failed to pay quote {expected} for inventory slot {slot}");
                    return false;
                }
                ItemSlot.SellOrTrash(angler.inventory, ItemSlot.Context.InventoryItem, slot);
                if (Balance() - before != expected)
                {
                    FailWipe("repeat sale of an empty fishing reward slot changed the balance");
                    return false;
                }
                quoted += expected;
            }
            long paid = Balance() - initialBalance;
            if (quoted <= 0 || paid != quoted)
            {
                FailWipe("native fishing sale proceeds did not match the total quote");
                return false;
            }
            fishingSaleCompleted = true;
            Report($"Loopback fishing sale {role} paid={paid} quote={quoted}");
            return true;
        }
        finally
        {
            angler.SetTalkNPC(previous.talkNPC, false);
            Main.SetNPCShopIndex(previous.npcShop);
            (Main.oldNPCShop, Main.instance.shop[1], Main.shopSellbackHelper, angler.currentShoppingSettings) =
                (previous.oldNPCShop, previous.Item4, previous.shopSellbackHelper, previous.currentShoppingSettings);
            Main.npc[npcSlot] = previousNpc;
        }
    }

    private void CheckFishedMoonboneCraft(bool server, bool localAngler, Player angler, Player observer, int dust)
    {
        if (fishedMoonboneReported)
        {
            SaveFishedWorldWhenRequested();
            return;
        }
        if (!File.Exists(Path.Combine(Main.SavePath, "craft-fished-moonbone.enabled"))) return;
        int moonbone = ModContent.ItemType<Moonbone>();
        int cost = Moonbone.ColdMoonDustCost;
        int benchX = Main.spawnTileX + 10, benchY = Main.spawnTileY - 2;
        if (server && !moonboneBenchSitePrepared)
        {
            for (int x = benchX; x <= benchX + 1; x++)
            {
                Main.tile[x, benchY].ClearEverything();
                Main.tile[x, benchY + 1].ResetToType(TileID.Stone);
            }
            NetMessage.SendTileSquare(-1, benchX, benchY, 2, 2);
            moonboneBenchSitePrepared = true;
            return;
        }
        Vector2 craftingCenter = new(benchX * 16 + 16, benchY * 16 - 20);
        if (localAngler && !moonboneBenchPlaced)
        {
            Tile support = Main.tile[benchX, benchY + 1];
            if (!support.HasTile || support.TileType != TileID.Stone) return;
            int benchSlot = System.Array.FindIndex(angler.inventory, 0, 10, item => item.IsAir);
            Vector2 previousCenter = angler.Center;
            try
            {
                angler.Center = craftingCenter;
                angler.AdjTiles();
                if (benchSlot < 0 || IsStarterBenchPlaced(benchX, benchY) || AvailableChestRecipe(moonbone) != null)
                { FailWipe("Moonbone recipe must be unavailable at the empty bench site"); return; }
                angler.inventory[benchSlot] = new Item(ItemID.WorkBench);
                UseAuditItemOnTile(angler, benchSlot, benchX, benchY, craftingCenter);
                if (!angler.inventory[benchSlot].IsAir || !IsStarterBenchPlaced(benchX, benchY))
                { FailWipe("native Moonbone workbench placement failed"); return; }
                moonboneBenchPlaced = true;
                Report($"Loopback fishing Moonbone bench placed {role}");
            }
            finally { angler.Center = previousCenter; }
        }
        if (!IsStarterBenchPlaced(benchX, benchY)) return;
        if (localAngler && !fishedMoonboneCrafted)
        {
            int input = System.Array.FindIndex(angler.inventory, item => item.type == dust && item.stack == fishingDustAwarded);
            int output = System.Array.FindIndex(angler.inventory, 0, 50, item => item.IsAir);
            if (input < 0 || output < 0 || !Main.mouseItem.IsAir || angler.HasItem(moonbone))
            { FailWipe("unexpected Moonbone conversion inventory"); return; }
            Vector2 previousCenter = angler.Center;
            var mouse = (Main.mouseLeft, Main.mouseLeftRelease);
            try
            {
                angler.Center = craftingCenter;
                angler.AdjTiles();
                Recipe recipe = AvailableChestRecipe(moonbone);
                if (recipe == null || !angler.adjTile[TileID.WorkBenches])
                { FailWipe("unlocked Moonbone recipe was unavailable beside the placed workbench"); return; }
                Main.CraftItem(recipe);
                if (Main.mouseItem.type != moonbone || Main.mouseItem.stack != 1)
                { FailWipe("native Moonbone recipe did not yield one item"); return; }
                Main.mouseLeft = Main.mouseLeftRelease = true;
                ItemSlot.LeftClick(angler.inventory, ItemSlot.Context.InventoryItem, output);
                if (!Main.mouseItem.IsAir || angler.inventory[output].type != moonbone || angler.inventory[output].stack != 1
                    || FishingInventoryCount(angler, dust) != fishingDustAwarded - cost)
                { FailWipe("native Moonbone conversion did not debit the crate dust or stow the result"); return; }
                NetMessage.SendData(MessageID.SyncEquipment, number: angler.whoAmI, number2: input);
                NetMessage.SendData(MessageID.SyncEquipment, number: angler.whoAmI, number2: output);
                fishedMoonboneCrafted = true;
            }
            finally
            {
                angler.Center = previousCenter;
                angler.AdjTiles();
                (Main.mouseLeft, Main.mouseLeftRelease) = mouse;
            }
        }
        if (!server && role == "Reader0" && !fishedMoonboneCrafted) return;
        if (FishingInventoryCount(angler, moonbone) != 1 || FishingInventoryCount(angler, dust) != fishingDustAwarded - cost
            || observer.HasItem(moonbone) || observer.HasItem(dust)) return;
        bool reload = File.Exists(Path.Combine(Main.SavePath, "fishing-reload.enabled"));
        if (reload && localAngler && !SaveFishingCharacter(angler)) return;
        Report($"Loopback fishing Moonbone crafted {role} dust={fishingDustAwarded - cost} moonbone=1");
        fishedMoonboneReported = true;
        if (!reload) role = null;
    }

    private bool SaveFishingCharacter(Player angler)
    {
        var file = Main.ActivePlayerFileData;
        if (file.IsCloudSave || file.Player != angler || angler != Main.LocalPlayer
            || Path.GetFullPath(file.Path) != Path.GetFullPath(Path.Combine(Main.SavePath, "Players", "Reader0.plr")))
        {
            FailWipe("unexpected fishing reload save path");
            return false;
        }
        Player.SavePlayer(file);
        return true;
    }

    private void CheckReloadedFishingRewards(Player angler, int x, int y)
    {
        bool moonbone = File.Exists(Path.Combine(Main.SavePath, "fishing-moonbone.enabled"));
        int crate = moonbone ? ModContent.ItemType<MoonboneFishingCrate>() : ModContent.ItemType<SpiritVeinFishingCrate>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        int materialType = moonbone ? ModContent.ItemType<ColdMoonDust>() : ModContent.ItemType<SpiritGel>();
        Player observer = Main.player[1];
        bool awakened = File.Exists(Path.Combine(Main.SavePath, "fishing-awaken.enabled"));
        int talisman = ModContent.ItemType<QiDrawingTalisman>();
        var state = angler.GetModPlayer<XianXiaPlayer>();
        var other = observer.GetModPlayer<XianXiaPlayer>();
        int stones = FishingInventoryCount(angler, stone), materials = FishingInventoryCount(angler, materialType);
        int stoneCost = awakened ? QiDrawingTalisman.SpiritStoneCost : 0;
        int materialCost = moonbone ? Moonbone.ColdMoonDustCost : awakened ? QiDrawingTalisman.SpiritGelCost : 0;
        int crafted = ModContent.ItemType<Moonbone>();
        int benchX = moonbone ? x + 10 : x - 7;
        int benchY = moonbone ? y - 2 : y - 1;
        if (File.Exists(Path.Combine(Main.SavePath, "fishing-restart.enabled"))
            && (!IsStarterBenchPlaced(benchX, benchY) || Main.tile[x + 14, y + 4].LiquidAmount == 0
                || Main.tile[x + 14, y + 4].LiquidType != LiquidID.Water)) return;
        if (moonbone && (!Main.hardMode || !NPC.downedPlantBoss || !NPC.downedGolemBoss || !NPC.downedMoonlord
            || !Main.tile[x - 4, y].HasTile || Main.tile[x - 4, y].TileType != ModContent.TileType<MoonboneConstructedTile>()))
            return;
        if (angler.name != "Reader0" || observer.name != "Reader1" || angler.HasItem(crate)
            || observer.HasItem(crate) || observer.HasItem(stone) || observer.HasItem(materialType)
            || stones + stoneCost is < CultivationFishingCrate.StoneMin or > CultivationFishingCrate.StoneMax
            || materials + materialCost is < CultivationFishingCrate.MaterialMin or > CultivationFishingCrate.MaterialMax
            || moonbone && (FishingInventoryCount(angler, crafted) != 1 || observer.HasItem(crafted)
                || !IsStarterBenchPlaced(x + 10, y - 2))
            || state.cultivationStage != (awakened ? CultivationStage.QiAwakening : CultivationStage.None)
            || (awakened && !state.discoveredSpiritualEnergy) || angler.HasItem(talisman) || observer.HasItem(talisman)
            || other.cultivationStage != CultivationStage.None)
        {
            fishingReloadStableTicks = 0;
            return;
        }
        if (++fishingReloadStableTicks < 60) return;
        string craftedSummary = moonbone ? " moonbone=1" : "";
        Report($"Loopback fished rewards reloaded {role} stones={stones} material={materials} stage={(byte)state.cultivationStage}{craftedSummary}");
        role = null;
    }

    private void SaveFishedWorldWhenRequested()
    {
        if (!Main.dedServ || fishingWorldSaved || !File.Exists(Path.Combine(Main.SavePath, "save-fishing-world.enabled"))) return;
        Terraria.IO.WorldFile.SaveWorld(false);
        fishingWorldSaved = true;
        Report("Loopback fished world saved server");
    }

    private void CheckFishedAwakening(Player angler, Player observer, bool localAngler, int stone, int gel)
    {
        const int slot = 7;
        string root = Main.SavePath;
        if (fishingAwakeningCompleted)
        {
            SaveFishedWorldWhenRequested();
            return;
        }
        if (!File.Exists(Path.Combine(root, "craft-fished-talisman.enabled"))) return;
        bool use = File.Exists(Path.Combine(root, "use-fished-talisman.enabled"));
        int talisman = ModContent.ItemType<QiDrawingTalisman>();
        var state = angler.GetModPlayer<XianXiaPlayer>();
        var other = observer.GetModPlayer<XianXiaPlayer>();
        if (localAngler && !fishingTalismanCrafted)
        {
            if (state.cultivationStage != CultivationStage.None)
            {
                FailWipe("fished talisman fixture starts with a progressed angler");
                return;
            }
            if (!CraftStarterItem(angler, talisman, slot)) return;
            fishingTalismanCrafted = true;
        }
        if (localAngler && use && !fishingTalismanUsed)
        {
            if (!UseAuditStarterTalisman(angler, talisman, slot)) return;
            fishingTalismanUsed = true;
        }
        if (FishingInventoryCount(angler, stone) != fishingStonesAwarded - QiDrawingTalisman.SpiritStoneCost
            || FishingInventoryCount(angler, gel) != fishingGelAwarded - QiDrawingTalisman.SpiritGelCost
            || observer.HasItem(stone) || observer.HasItem(gel) || observer.HasItem(talisman)
            || other.cultivationStage != CultivationStage.None || other.discoveredSpiritualEnergy) return;
        if (!use && !fishingTalismanReported && angler.inventory[slot].type == talisman
            && angler.inventory[slot].stack == 1 && state.cultivationStage == CultivationStage.None)
        {
            fishingTalismanReported = true;
            Report($"Loopback fished talisman crafted {role}");
        }
        if (!use || !angler.inventory[slot].IsAir || state.cultivationStage != CultivationStage.QiAwakening
            || !state.discoveredSpiritualEnergy) return;
        bool reload = File.Exists(Path.Combine(root, "fishing-reload.enabled"));
        if (reload && localAngler && !SaveFishingCharacter(angler)) return;
        fishingAwakeningCompleted = true;
        Report($"Loopback fished talisman awakened {role} stage=1 observer=0");
        if (!reload) role = null;
    }

    private void CheckFishingCrateGate(bool server, bool localAngler, Player angler, Player observer,
        int slot, int crateType, int stone, int material, string root, bool moonbone)
    {
        if (!File.Exists(Path.Combine(root, "check-locked-fishing-crate.enabled"))) return;
        Item crate = angler.inventory[slot];
        if (localAngler && !fishingCrateLockChecked)
        {
            if (!Main.mouseItem.IsAir || ItemLoader.CanRightClick(crate))
            {
                FailWipe("unexpected cursor or unlocked crate before Hardmode");
                return;
            }
            RightClickAuditInventorySlot(angler.inventory, slot);
            if (Main.mouseItem.type != crateType || Main.mouseItem.stack != 1
                || angler.inventory[slot].type != crateType || angler.inventory[slot].stack != 1)
            {
                FailWipe("locked crate did not split without consumption");
                return;
            }
            var input = (Main.mouseLeft, Main.mouseLeftRelease);
            try
            {
                Main.mouseLeft = Main.mouseLeftRelease = true;
                ItemSlot.LeftClick(angler.inventory, ItemSlot.Context.InventoryItem, slot);
            }
            finally { (Main.mouseLeft, Main.mouseLeftRelease) = input; }
            if (!Main.mouseItem.IsAir || angler.inventory[slot].stack != 2)
            {
                FailWipe("locked crate was not returned from the cursor");
                return;
            }
            fishingCrateLockChecked = true;
            Report($"Loopback fishing crate split {role}");
        }
        if (!File.Exists(Path.Combine(root, "confirm-locked-fishing-crate.enabled"))) return;
        bool untouched = crate.type == crateType && crate.stack == 2
            && !angler.HasItem(stone) && !angler.HasItem(material) && !observer.HasItem(stone) && !observer.HasItem(material)
            && !Main.item.Any(item => item.active && (item.type == stone || item.type == material));
        if (!fishingCrateLockReported && untouched && !ItemLoader.CanRightClick(crate))
        {
            fishingCrateLockReported = true;
            Report($"Loopback fishing crate locked {role}");
        }
        if (moonbone && fishingCrateLockReported)
        {
            CheckMoonboneFishingGate(server, crate, untouched, root);
            return;
        }
        if (!File.Exists(Path.Combine(root, "unlock-fishing-crate.enabled"))) return;
        if (server && !Main.hardMode)
        {
            Main.hardMode = true;
            NetMessage.SendData(MessageID.WorldData);
        }
        if (fishingCrateUnlocked || crate.type != crateType || !ItemLoader.CanRightClick(crate)) return;
        fishingCrateUnlocked = true;
        Report($"Loopback fishing crate unlocked {role}");
    }

    private void CheckMoonboneFishingGate(bool server, Item crate, bool untouched, string root)
    {
        int step = fishingCrateProgressStep + 1;
        if (step > 4 || !File.Exists(Path.Combine(root, $"fishing-crate-progress-{step}.enabled"))) return;

        var expected = (true, step >= 2, step >= 3, step >= 4);
        var current = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        if (server && current != expected)
        {
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = expected;
            NetMessage.SendData(MessageID.WorldData);
            return;
        }
        if (current != expected || !untouched) return;
        if (ItemLoader.CanRightClick(crate) != (step == 4))
        {
            FailWipe($"incorrect Moonbone crate gate at progress {step}");
            return;
        }
        fishingCrateProgressStep = step;
        Report($"Loopback fishing crate progress {role} step={step}");
    }
}
