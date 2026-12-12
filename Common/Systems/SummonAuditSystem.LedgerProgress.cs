using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader.IO;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Guides;
using XianXia.Content.Items.Fishing;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Construction;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Stations;
using XianXia.Content.Items.TreasureBags;
using XianXia.Content.Items.Weapons;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.NPCs.Town;
using XianXia.Content.Tiles.BossDecorations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditLedgerProgress(Action<bool, string> check)
    {
        bool oldHard = Main.hardMode, oldPlant = NPC.downedPlantBoss, oldGolem = NPC.downedGolemBoss, oldMoon = NPC.downedMoonlord;
        bool oldWyrm = DownedBossSystem.DownedSpiritVeinWyrm;
        var oldCulture = Language.ActiveCulture;
        var oldBosses = DownedBossSystem.DownedBosses.ToArray();
        try {
            int[] items = { ModContent.ItemType<SpiritVeinIncense>(), ModContent.ItemType<SummonGardenBrokenKey>(),
                ModContent.ItemType<SummonOldFurnaceEmber>(), ModContent.ItemType<SummonThunderCallingJade>(),
                ModContent.ItemType<SummonThunderCallingJadeThunderMarshJiao>(), ModContent.ItemType<SummonStarAbyssMembrane>(),
                ModContent.ItemType<SummonSectTrialToken>(), ModContent.ItemType<SummonSectTrialTokenGreenwoodMedicineKingEcho>(),
                ModContent.ItemType<SummonHeavenTabletRubbing>(), ModContent.ItemType<SummonHeavenTabletRubbingBrokenHeavenInspector>(),
                ModContent.ItemType<SummonMoonboneRitualTalisman>(), ModContent.ItemType<SummonMoonboneRitualTalismanOldHeavenDaoCore>(),
                ModContent.ItemType<TribulationTrainingToken>() };
            foreach (int type in items) {
                var recipe = Main.recipe.Take(Recipe.numRecipes).First(r => !r.Disabled && r.createItem.type == type && r.Conditions.Count == 0);
                string text = SectLedger.RecipeGuidance(type);
                check(text.Contains(Lang.GetItemNameValue(type)) && recipe.requiredItem.All(ingredient => text.Contains(Lang.GetItemNameValue(ingredient.type) + " ×" + ingredient.stack))
                    && !text.Contains("{0}") && !text.Contains("Mods.XianXia."),
                    "native ledger formats every actual summon and retry recipe with registered names and quantities");
            }
            string gardenRecipe = SectLedger.RecipeGuidance(ModContent.ItemType<SummonGardenBrokenKey>());
            check(gardenRecipe.Contains(Lang.GetItemNameValue(ModContent.ItemType<Content.Items.Materials.GreenwoodRoot>()) + " ×4"),
                "native ledger also shows the preceding craftable garden key recipe");
            var actor = new Player { active = true };
            int incense = ModContent.ItemType<SpiritVeinIncense>();
            int spiritGel = ModContent.ItemType<Content.Items.Materials.SpiritGel>();
            string slimeName = Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Enemies.WanderingSpiritSlime>());
            actor.inventory[6] = new Item(spiritGel, 5);
            check(SectLedger.RecipeGuidance(incense, actor).Contains(slimeName) && actor.inventory[6].stack == 5,
                "native incense ledger names the gel source when one gel is missing");
            actor.inventory[6].stack = 6;
            check(!SectLedger.RecipeGuidance(incense, actor).Contains(slimeName) && actor.inventory[6].stack == 6,
                "native incense ledger hides the gel source when enough is carried");
            int thunderSummon = ModContent.ItemType<SummonThunderCallingJade>();
            string cloudSource = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.CloudSource", Lang.GetItemNameValue(ItemID.Cloud));
            actor.inventory[6] = new Item(ItemID.Cloud, 7);
            check(SectLedger.RecipeGuidance(thunderSummon, actor).Contains(cloudSource) && actor.inventory[6].stack == 7,
                "native thunder ledger shows where clouds can be gathered");
            actor.inventory[6].stack = 8;
            check(!SectLedger.RecipeGuidance(thunderSummon, actor).Contains(cloudSource) && actor.inventory[6].stack == 8,
                "native thunder ledger hides the cloud source when enough are carried");
            int gardenSummon = ModContent.ItemType<SummonGardenBrokenKey>();
            int gardenKey = ModContent.ItemType<Content.Items.Materials.GardenBrokenKey>();
            int gardenRoot = ModContent.ItemType<Content.Items.Materials.GreenwoodRoot>();
            int gardenStone = ModContent.ItemType<Content.Items.Materials.LowGradeSpiritStone>();
            actor.inventory[0] = new Item(gardenStone, 10);
            actor.inventory[1] = new Item(gardenRoot, 2);
            string withoutKey = SectLedger.RecipeGuidance(gardenSummon, actor);
            string vineName = Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Enemies.HerbGardenVineSpirit>());
            check(withoutKey.Contains(Lang.GetItemNameValue(gardenStone) + " 10/13")
                && withoutKey.Contains(Lang.GetItemNameValue(gardenRoot) + " 2/4") && withoutKey.Contains(vineName),
                "native garden ledger combines both recipes and identifies the enemy that drops missing roots");
            var stoneCatalog = ModContent.GetInstance<MaterialDropSources>();
            var stoneHints = stoneCatalog.SpiritStoneSourceHints().ToArray();
            check(stoneHints.Select(hint => hint.Key).SequenceEqual(new[] { "FishingStoneSource", "UndergroundChestStoneSource", "ShopStoneSource" })
                && stoneHints.All(hint => withoutKey.Split('\n').Count(line => line == hint.Text) == 1),
                "native ledger shows all three registered ways to replenish the combined spirit stone shortage once each");
            actor.inventory[7] = new Item(gardenStone, 3);
            string fullyFunded = SectLedger.RecipeGuidance(gardenSummon, actor);
            check(fullyFunded.Contains(Lang.GetItemNameValue(gardenStone) + " 13/13")
                && stoneHints.All(hint => !fullyFunded.Contains(hint.Text)) && actor.inventory[7].stack == 3,
                "native ledger hides spirit stone sourcing at the exact requirement across stacks without consuming them");
            string workbench = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.WorkBench");
            string needKeyBench = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.SummonMaterialsNeedStation",
                Lang.GetItemNameValue(gardenKey), workbench);
            actor.inventory[1].stack = 4;
            string readyForKey = SectLedger.RecipeGuidance(gardenSummon, actor);
            check(readyForKey.Contains(needKeyBench) && !fullyFunded.Contains(needKeyBench) && actor.inventory[1].stack == 4,
                "native ledger directs the player to craft the missing key when all materials are funded without consuming any");
            int alternateBench = ContentSamples.ItemsByType.Values
                .First(item => item.type > 0 && item.type < ItemID.Count && item.type != ItemID.WorkBench
                    && item.createTile == TileID.WorkBenches).type;
            actor.inventory[8] = new Item(alternateBench);
            string variantKey = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.TalismanPlaceWorkbench",
                actor.inventory[8].Name, Lang.GetItemNameValue(gardenKey));
            check(SectLedger.RecipeGuidance(gardenSummon, actor).Contains(variantKey),
                "native ledger identifies a workbench variant for the intermediate key");
            actor.inventory[8] = new Item(ItemID.WorkBench);
            string benchItem = Lang.GetItemNameValue(ItemID.WorkBench);
            string placeKeyBench = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.TalismanPlaceWorkbench",
                benchItem, Lang.GetItemNameValue(gardenKey));
            check(SectLedger.RecipeGuidance(gardenSummon, actor).Contains(placeKeyBench),
                "native ledger gives workbench placement for the funded intermediate key");
            actor.inventory[8] = new Item();
            actor.inventory[1].stack = 2;
            actor.inventory[7] = new Item();
            actor.inventory[2] = new Item(gardenKey);
            string withKey = SectLedger.RecipeGuidance(gardenSummon, actor);
            string needWorkbench = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.SummonMaterialsNeedStation",
                Lang.GetItemNameValue(gardenSummon), workbench);
            check(withKey.Contains(needWorkbench) && !readyForKey.Contains(needWorkbench) && !withKey.Contains(needKeyBench),
                "native ledger directs the player to a work bench only after the final component is carried");
            var savedBenchContext = (Main.netMode, Main.myPlayer, Main.mouseItem);
            try
            {
                Main.netMode = NetmodeID.MultiplayerClient;
                Main.myPlayer = actor.whoAmI;
                Main.mouseItem = new Item(alternateBench);
                string variantCursor = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.PlaceWorkbenchFromCursor",
                    Main.mouseItem.Name, Lang.GetItemNameValue(gardenSummon));
                check(SectLedger.RecipeGuidance(gardenSummon, actor).Contains(variantCursor),
                    "native ledger names the cursor bench variant for a summon");
                Main.myPlayer = (actor.whoAmI + 1) % Main.maxPlayers;
                check(!SectLedger.RecipeGuidance(gardenSummon, actor).Contains(variantCursor),
                    "native ledger ignores a different player's cursor bench");
                Main.myPlayer = actor.whoAmI;
                Main.mouseItem = new Item(ItemID.WorkBench);
                string transferBench = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.PlaceWorkbenchFromCursor",
                    benchItem, Lang.GetItemNameValue(gardenSummon));
                check(SectLedger.RecipeGuidance(gardenSummon, actor).Contains(transferBench),
                    "native ledger names the final summon when the portable workbench is on the cursor");
                actor.adjTile[TileID.WorkBenches] = true;
                check(!SectLedger.RecipeGuidance(gardenSummon, actor).Contains(transferBench)
                    && Main.mouseItem.stack == 1,
                    "native ledger uses the existing nearby station even when a spare is on the cursor");
            }
            finally
            {
                actor.adjTile[TileID.WorkBenches] = false;
                (Main.netMode, Main.myPlayer, Main.mouseItem) = savedBenchContext;
            }
            string keyRecipe = SectLedger.RecipeGuidance(gardenKey);
            check(keyRecipe.Length > 0 && withoutKey.Contains(keyRecipe)
                && !withKey.Contains(keyRecipe) && SectLedger.RecipeGuidance(gardenSummon).Contains(keyRecipe),
                "native ledger hides the component recipe only when known inventory meets the exact requirement");
            string KeyBatchHint(int carried, int required, int batches) => Language.GetTextValue(
                "Mods.XianXia.Items.SectLedger.Guidance.SummonComponentBatches",
                Lang.GetItemNameValue(gardenKey), carried, required, batches);
            check(withKey.Contains(Lang.GetItemNameValue(gardenStone) + " 10/10")
                && withKey.Contains(Lang.GetItemNameValue(gardenKey) + " 1/1")
                && !withKey.Contains(Lang.GetItemNameValue(gardenRoot) + " 2/4") && !withKey.Contains(vineName)
                && stoneHints.All(hint => !withKey.Contains(hint.Text))
                && actor.inventory[0].stack == 10 && actor.inventory[2].stack == 1,
                "native garden ledger counts only the remaining craft once the key is carried");
            check(withoutKey.Contains(KeyBatchHint(0, 1, 1)) && !withKey.Contains(KeyBatchHint(1, 1, 0)),
                "native garden ledger announces the missing key batch only when needed");
            var savedCursorContext = (Main.netMode, Main.myPlayer, Main.mouseItem);
            Item savedKey = actor.inventory[2];
            try
            {
                Main.netMode = NetmodeID.SinglePlayer;
                Main.myPlayer = actor.whoAmI;
                actor.inventory[2] = new Item();
                Main.mouseItem = savedKey;
                string cursorHint = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.SummonComponentFromCursor",
                    Lang.GetItemNameValue(gardenKey), Lang.GetItemNameValue(gardenSummon));
                string cursorGuide = SectLedger.RecipeGuidance(gardenSummon, actor);
                check(cursorGuide.Contains(cursorHint) && !cursorGuide.Contains(keyRecipe) && !cursorGuide.Contains(needWorkbench)
                    && Main.mouseItem == savedKey && actor.inventory[2].IsAir,
                    "native garden ledger recognizes the crafted key on the cursor without treating it as carried");
                actor.inventory[0].stack--;
                string shortGuide = SectLedger.RecipeGuidance(gardenSummon, actor);
                check(shortGuide.Contains(cursorHint) && !shortGuide.Contains(keyRecipe) && stoneHints.All(hint => shortGuide.Contains(hint.Text)),
                    "native garden ledger preserves direct stone sources while the key waits on the cursor");
            }
            finally
            {
                actor.inventory[0].stack = 10;
                actor.inventory[2] = savedKey;
                (Main.netMode, Main.myPlayer, Main.mouseItem) = savedCursorContext;
            }
            var gardenSummonRecipe = Main.recipe.Take(Recipe.numRecipes).First(r => !r.Disabled && r.createItem.type == gardenSummon);
            var gardenKeyRecipe = Main.recipe.Take(Recipe.numRecipes).First(r => !r.Disabled && r.createItem.type == gardenKey);
            Item requiredKeys = gardenSummonRecipe.requiredItem.Single(item => item.type == gardenKey);
            int originalRequirement = requiredKeys.stack, originalOutput = gardenKeyRecipe.createItem.stack;
            try
            {
                requiredKeys.stack = 4;
                gardenKeyRecipe.createItem.stack = 2;
                string partial = SectLedger.RecipeGuidance(gardenSummon, actor);
                check(partial.Contains(Lang.GetItemNameValue(gardenRoot) + " 2/8")
                    && partial.Contains(KeyBatchHint(1, 4, 2))
                    && partial.Contains(Lang.GetItemNameValue(gardenStone) + " 10/16") && actor.inventory[2].stack == 1,
                    "native ledger rounds three missing keys up to two batches without consuming the carried key");
                actor.inventory[2].stack = 2;
                string exactBatch = SectLedger.RecipeGuidance(gardenSummon, actor);
                check(exactBatch.Contains(Lang.GetItemNameValue(gardenRoot) + " 2/4")
                    && exactBatch.Contains(KeyBatchHint(2, 4, 1))
                    && exactBatch.Contains(Lang.GetItemNameValue(gardenStone) + " 10/13") && actor.inventory[2].stack == 2,
                    "native ledger counts one batch when the missing keys match the recipe output exactly");
            }
            finally
            {
                requiredKeys.stack = originalRequirement;
                gardenKeyRecipe.createItem.stack = originalOutput;
                actor.inventory[2].stack = 1;
            }
            int furnaceSummon = ModContent.ItemType<SummonOldFurnaceEmber>();
            string ashName = Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Enemies.FurnaceAshGolem>());
            check(SectLedger.RecipeGuidance(furnaceSummon, actor).Contains(ashName), "native furnace ledger names a source for missing slag iron");
            actor.inventory[4] = new Item(ModContent.ItemType<Content.Items.Materials.FurnaceSlagIron>(), 4);
            check(!SectLedger.RecipeGuidance(furnaceSummon, actor).Contains(ashName) && actor.inventory[4].stack == 4,
                "native furnace ledger hides the source once enough slag iron is carried without consuming it");
            var remainingSummons = new[]
            {
                (ModContent.ItemType<SummonOldFurnaceEmber>(), 16),
                (ModContent.ItemType<SummonThunderCallingJade>(), 19),
                (ModContent.ItemType<SummonThunderCallingJadeThunderMarshJiao>(), 22),
                (ModContent.ItemType<SummonStarAbyssMembrane>(), 25),
                (ModContent.ItemType<SummonSectTrialToken>(), 25),
                (ModContent.ItemType<SummonSectTrialTokenGreenwoodMedicineKingEcho>(), 28),
                (ModContent.ItemType<SummonHeavenTabletRubbing>(), 34),
                (ModContent.ItemType<SummonHeavenTabletRubbingBrokenHeavenInspector>(), 37),
                (ModContent.ItemType<SummonMoonboneRitualTalisman>(), 40),
                (ModContent.ItemType<SummonMoonboneRitualTalismanOldHeavenDaoCore>(), 43),
            };
            foreach (var (summonType, stoneCost) in remainingSummons)
            {
                string progress = SectLedger.RecipeGuidance(summonType, actor);
                check(progress.Contains(Lang.GetItemNameValue(gardenStone) + $" 10/{stoneCost}"),
                    "native ledger shows the remaining summon material progress through the final boss");
            }
            int starSummon = ModContent.ItemType<SummonStarAbyssMembrane>();
            string ritualFishing = CultivationStatusText.MoonboneFishingHint();
            int moonSummon = ModContent.ItemType<SummonMoonboneRitualTalisman>();
            check(SectLedger.RecipeGuidance(moonSummon, actor).Contains(ritualFishing, StringComparison.Ordinal),
                "native summoning recipe shows the fishing route while Moonbone is missing");
            Item previousMoonSlot = actor.inventory[5];
            actor.inventory[5] = new Item(ModContent.ItemType<Moonbone>(), 4);
            check(!SectLedger.RecipeGuidance(moonSummon, actor).Contains(ritualFishing, StringComparison.Ordinal),
                "native summoning recipe stops showing fishing advice when enough Moonbone is carried");
            actor.inventory[5] = previousMoonSlot;
            int starCrystal = ModContent.ItemType<Content.Items.Materials.StarEclipseCrystal>();
            string starEnemy = Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Enemies.StarEclipsedCultivator>());
            actor.inventory[5] = new Item(starCrystal, 3);
            check(SectLedger.RecipeGuidance(starSummon, actor).Contains(starEnemy) && actor.inventory[5].stack == 3,
                "native star ledger identifies a source when one crystal is missing without changing inventory");
            actor.inventory[5].stack = 4;
            check(!SectLedger.RecipeGuidance(starSummon, actor).Contains(starEnemy) && actor.inventory[5].stack == 4,
                "native star ledger hides the source at the crystal requirement");
            var lateSources = new[]
            {
                (ModContent.ItemType<SummonHeavenTabletRubbing>(), ModContent.ItemType<SummonHeavenTabletRubbingBrokenHeavenInspector>(),
                    ModContent.ItemType<Content.Items.Materials.HeavenDaoFragment>(), ModContent.ItemType<Content.Items.Materials.HeavenTabletRubbing>(),
                    ModContent.NPCType<Content.NPCs.Enemies.CelestialPuppet>()),
                (ModContent.ItemType<SummonMoonboneRitualTalisman>(), ModContent.ItemType<SummonMoonboneRitualTalismanOldHeavenDaoCore>(),
                    ModContent.ItemType<Content.Items.Materials.Moonbone>(), ModContent.ItemType<Content.Items.Materials.MoonboneRitualTalisman>(),
                    ModContent.NPCType<Content.NPCs.Enemies.MoonboneCultivator>()),
            };
            foreach (var (firstSummon, secondSummon, rawMaterial, component, enemy) in lateSources)
            {
                string enemyName = Lang.GetNPCNameValue(enemy);
                actor.inventory[5] = new Item(rawMaterial, 3);
                check(SectLedger.RecipeGuidance(firstSummon, actor).Contains(enemyName)
                    && SectLedger.RecipeGuidance(secondSummon, actor).Contains(enemyName) && actor.inventory[5].stack == 3,
                    "native late summon pair identifies the shared material source when one is missing");
                actor.inventory[5].stack = 4;
                check(!SectLedger.RecipeGuidance(firstSummon, actor).Contains(enemyName) && actor.inventory[5].stack == 4,
                    "native late summon ledger hides the source once the raw requirement is met");
                actor.inventory[5] = new Item(component);
                check(!SectLedger.RecipeGuidance(secondSummon, actor).Contains(enemyName) && actor.inventory[5].stack == 1,
                    "native late summon ledger hides the raw source when the component is carried");
            }
            int trialToken = ModContent.ItemType<Content.Items.Materials.SectTrialToken>();
            int swordSummonType = ModContent.ItemType<SummonSectTrialToken>();
            int archiveSellerType = ModContent.NPCType<Content.NPCs.Town.ArchiveScrollSpirit>();
            string missingToken = SectLedger.RecipeGuidance(swordSummonType, actor);
            check(missingToken.Contains(Lang.GetItemNameValue(trialToken) + " 0/1")
                && missingToken.Contains(Lang.GetNPCNameValue(archiveSellerType))
                && missingToken.Contains(CultivationStatusText.StageName(CultivationStage.GoldenCore))
                && missingToken.Contains(Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Enemies.ScriptureArchiveEcho>())),
                "native ledger names the pre-Plantera trial token seller and the later enemy source");
            actor.inventory[3] = new Item(trialToken);
            string carriedToken = SectLedger.RecipeGuidance(swordSummonType, actor);
            string tokenSource = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.TrialTokenSources",
                Lang.GetItemNameValue(trialToken), Lang.GetNPCNameValue(archiveSellerType),
                CultivationStatusText.StageName(CultivationStage.GoldenCore),
                Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Enemies.ScriptureArchiveEcho>()),
                Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Enemies.ObsessedSwordCultivator>()));
            string stoneShopHint = stoneHints.Single(hint => hint.Key == "ShopStoneSource").Text;
            check(carriedToken.Contains(Lang.GetItemNameValue(trialToken) + " 1/1")
                && missingToken.Contains(tokenSource) && !carriedToken.Contains(tokenSource)
                && carriedToken.Contains(stoneShopHint) && actor.inventory[3].stack == 1,
                "native ledger suppresses the carried token's source independently of the remaining stone shop hint");
            (int Summon, CultivationFishingCrate Crate, int Amount)[] fishingCases =
            {
                (incense, ModContent.GetInstance<SpiritVeinFishingCrate>(), 6),
                (gardenSummon, ModContent.GetInstance<GreenwoodFishingCrate>(), 4),
                (furnaceSummon, ModContent.GetInstance<FurnaceFishingCrate>(), 4),
                (starSummon, ModContent.GetInstance<StarAbyssFishingCrate>(), 1),
                (swordSummonType, ModContent.GetInstance<SectFishingCrate>(), 1),
                (ModContent.ItemType<SummonHeavenTabletRubbing>(), ModContent.GetInstance<HeavenFishingCrate>(), 1)
            };
            foreach (var (summon, crate, amount) in fishingCases)
            {
                Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = false;
                var fisher = new Player { active = true };
                string hint = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.SummonMaterialCrate",
                    Lang.GetItemNameValue(crate.BiomeMaterialType), Lang.GetItemNameValue(crate.Type), crate.CatchBiome().DisplayName.Value);
                string carriedHint = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.SummonMaterialCarriedCrate",
                    Lang.GetItemNameValue(crate.BiomeMaterialType), Lang.GetItemNameValue(crate.Type));
                check(SectLedger.RecipeGuidance(summon, fisher).Contains(hint) == (crate.ProgressionTier == 0),
                    "native ledger gates summon crate hints against the current world's progression");
                fisher.inventory[1] = new Item(crate.Type, 2);
                check(SectLedger.RecipeGuidance(summon, fisher).Contains(carriedHint) == (crate.ProgressionTier == 0),
                    "native ledger only recommends opening a carried crate if the current world allows it");
                fisher.inventory[1] = new Item();
                var cursorContext = (Main.netMode, Main.myPlayer, Main.mouseItem);
                try
                {
                    Main.netMode = NetmodeID.MultiplayerClient;
                    Main.myPlayer = fisher.whoAmI;
                    Main.mouseItem = new Item(crate.Type);
                    string cursorHint = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.SummonMaterialCursorCrate",
                        Lang.GetItemNameValue(crate.BiomeMaterialType), Lang.GetItemNameValue(crate.Type));
                    string lockedHint = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.SummonMaterialLockedCursorCrate",
                        Lang.GetItemNameValue(crate.BiomeMaterialType), Lang.GetItemNameValue(crate.Type), crate.OpeningStatusText());
                    string beforeUnlock = SectLedger.RecipeGuidance(summon, fisher);
                    check(!beforeUnlock.Contains(hint) && !beforeUnlock.Contains(carriedHint)
                        && beforeUnlock.Contains(crate.ProgressionTier == 0 ? cursorHint : lockedHint),
                        "native summon guide distinguishes openable and locked crates on the local cursor");
                    Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = true;
                    check(SectLedger.RecipeGuidance(summon, fisher).Contains(cursorHint) && Main.mouseItem.stack == 1,
                        "native summon guide switches to the cursor transfer instruction after the crate unlocks");
                    Main.netMode = NetmodeID.Server;
                    check(!SectLedger.RecipeGuidance(summon, fisher).Contains(cursorHint),
                        "native summon guide ignores the local cursor on the server");
                }
                finally
                {
                    (Main.netMode, Main.myPlayer, Main.mouseItem) = cursorContext;
                }
                Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = true;
                check(SectLedger.RecipeGuidance(summon, fisher).Contains(hint),
                    "native ledger names the registered fishing alternative and exact catch biome once unlocked");
                fisher.inventory[1] = new Item(crate.Type, 2);
                string withCrate = SectLedger.RecipeGuidance(summon, fisher);
                check(withCrate.Contains(carriedHint) && !withCrate.Contains(hint) && fisher.inventory[1].stack == 2,
                    "native ledger replaces the fishing trip with opening an available carried crate without spending it");
                fisher.inventory[0] = new Item(crate.BiomeMaterialType, amount);
                string funded = SectLedger.RecipeGuidance(summon, fisher);
                check(!funded.Contains(hint) && !funded.Contains(carriedHint) && fisher.inventory[0].stack == amount,
                    "native ledger drops an unneeded crate hint without changing inventory");
            }
            actor.GetModPlayer<XianXiaPlayer>().LoadData(new TagCompound {
                ["cultivationStage"] = (int)CultivationStage.DaoSevering,
                ["clearedTribulationStages"] = new List<int> { 3, 4, 5, 6, 7, 8 }
            });
            DownedBossSystem.DownedBosses.Clear(); DownedBossSystem.DownedSpiritVeinWyrm = true;
            Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = false;
            var arenaLedger = ModContent.GetInstance<SectLedger>();
            int gardenType = ModContent.NPCType<GardenWarden>();
            var activeWardens = Main.npc.Select((npc, slot) => (npc, slot))
                .Where(entry => entry.npc.active && entry.npc.type == gardenType).ToArray();
            try {
                foreach (var (_, slot) in activeWardens) Main.npc[slot] = new NPC { active = false };
                string missingBoss = SectLedger.GetNextGuidance(actor);
                check(missingBoss.Contains("[i:XianXia/SummonGardenBrokenKey]")
                    && !missingBoss.Contains(Language.GetTextValue("Mods.XianXia.Progression.BreakthroughRequiresHardmode")),
                    "native advanced player in a fresh world is guided to available early boss before Hardmode");
                check(missingBoss.Contains(Language.GetTextValue("Mods.XianXia.Progression.BossPrerequisiteRequired",
                    Lang.GetNPCNameValue(ModContent.NPCType<SpiritVeinWyrm>()))),
                    "native ledger shows the current summon prerequisite alongside its recipe: " + missingBoss);
                DownedBossSystem.DownedBosses.Add("spirit_vein_wyrm");
                string missingSite = SectLedger.GetNextGuidance(actor);
                check(missingSite.Contains(Language.GetTextValue("Mods.XianXia.Progression.BossSummonSiteRequired",
                    ModContent.GetInstance<global::XianXia.Content.Biomes.GreenwoodHerbGardenBiome>().DisplayName.Value)),
                    "native ledger advances to the garden location once the required boss is recorded: " + missingSite);
            }
            finally {
                foreach (var (npc, slot) in activeWardens) Main.npc[slot] = npc;
            }
            foreach (string boss in new[] { "garden_warden", "black_furnace_iron_golem", "tribulation_cloud_avatar" }) DownedBossSystem.DownedBosses.Add(boss);
            check(SectLedger.GetNextGuidance(actor).Contains(Language.GetTextValue("Mods.XianXia.Progression.BreakthroughRequiresHardmode")), "native ledger asks for Hardmode at the thunder stage");
            Main.hardMode = true;
            check(SectLedger.GetNextGuidance(actor).Contains("[i:XianXia/SummonThunderCallingJadeThunderMarshJiao]"), "native ledger returns to thunder boss after Hardmode");
            DownedBossSystem.DownedBosses.UnionWith(new[] { "thunder_marsh_jiao", "abyssal_star_womb" });
            check(SectLedger.GetNextGuidance(actor).Contains(Language.GetTextValue("Mods.XianXia.Progression.BreakthroughRequiresPlantera")), "native ledger asks for Plantera only after thunder and star bosses");
            NPC.downedPlantBoss = true;
            check(SectLedger.GetNextGuidance(actor).Contains("[i:XianXia/SummonSectTrialToken]"), "native ledger returns to sword boss after Plantera");
            DownedBossSystem.DownedBosses.UnionWith(new[] { "formless_sword_soul", "greenwood_medicine_king_echo" });
            check(SectLedger.GetNextGuidance(actor).Contains(Language.GetTextValue("Mods.XianXia.Progression.BreakthroughRequiresGolem")), "native ledger asks for Golem after sword and medicine bosses");
            NPC.downedGolemBoss = true;
            check(SectLedger.GetNextGuidance(actor).Contains("[i:XianXia/SummonHeavenTabletRubbing]"), "native ledger returns to guardian after Golem");
            DownedBossSystem.DownedBosses.UnionWith(new[] { "heaven_tablet_guardian", "broken_heaven_inspector" });
            check(SectLedger.GetNextGuidance(actor).Contains(Language.GetTextValue("Mods.XianXia.Progression.BreakthroughRequiresMoonLord")), "native ledger asks for Moon Lord after guardian and inspector");
            NPC.downedMoonlord = true;
            check(SectLedger.GetNextGuidance(actor).Contains("[i:XianXia/SummonMoonboneRitualTalisman]"), "native ledger returns to moonbone boss after Moon Lord");
            Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = false;
            foreach (var (summon, block, threshold) in new[]
            {
                (ModContent.ItemType<SummonStarAbyssMembrane>(), ModContent.ItemType<StarAbyssBiomeBlock>(), StarAbyssRiftBiome.RequiredTiles),
                (ModContent.ItemType<SummonSectTrialToken>(), ModContent.ItemType<SectRuinBiomeBlock>(), TenThousandSectsRuinsBiome.RequiredTiles),
                (ModContent.ItemType<SummonHeavenTabletRubbing>(), ModContent.ItemType<FallenHeavenBiomeBlock>(), FallenHeavenPalaceBiome.RequiredTiles),
                (ModContent.ItemType<SummonMoonboneRitualTalisman>(), ModContent.ItemType<MoonboneBiomeBlock>(), MoonboneAbyssBiome.RequiredTiles)
            })
            {
                Recipe recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => entry.createItem.type == block && !entry.Disabled);
                string name = Lang.GetItemNameValue(block);
                string gate = arenaLedger.GetLocalization("Guidance.ArtificialArenaRecipeLocked").Format(name, recipe.Conditions.Single().Description.Value);
                check(SectLedger.ArenaRecipeGuidance(summon) == "\n" + gate && !gate.Contains("Mods."),
                    "native arena guidance shows the registered world gate without listing an unavailable recipe");
                var builder = new Player { active = true };
                builder.inventory[0] = new Item(block, threshold);
                string carried = arenaLedger.GetLocalization("Guidance.ArtificialArenaCarried").Format(name, threshold);
                check(SectLedger.ArenaRecipeGuidance(summon, builder) == "\n" + carried && builder.inventory[0].stack == threshold,
                    "native arena guidance uses carried blocks even before the world's crafting gate");
            }
            Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
            var targets = new[] {
                ("spirit_vein_wyrm","SpiritVeinWyrm"), ("garden_warden","GardenWarden"),
                ("black_furnace_iron_golem","BlackFurnaceIronGolem"), ("tribulation_cloud_avatar","TribulationCloudAvatar"),
                ("thunder_marsh_jiao","ThunderMarshJiao"), ("abyssal_star_womb","AbyssalStarWomb"),
                ("formless_sword_soul","FormlessSwordSoul"), ("greenwood_medicine_king_echo","GreenwoodMedicineKingEcho"),
                ("heaven_tablet_guardian","HeavenTabletGuardian"), ("broken_heaven_inspector","BrokenHeavenInspector"),
                ("moonbone_immortal","MoonboneImmortal"), ("old_heaven_dao_core","OldHeavenDaoCore")
            };
            var arenas = new[]
            {
                (items[0], ModContent.ItemType<SpiritVeinBiomeBlock>(), 40),
                (items[1], ModContent.ItemType<GreenwoodBiomeBlock>(), 120),
                (items[2], ModContent.ItemType<FurnaceBiomeBlock>(), 120),
                (items[3], ModContent.ItemType<ThunderBiomeBlock>(), 100),
                (items[4], ModContent.ItemType<ThunderBiomeBlock>(), 100),
                (items[5], ModContent.ItemType<StarAbyssBiomeBlock>(), 140),
                (items[6], ModContent.ItemType<SectRuinBiomeBlock>(), 180),
                (items[7], ModContent.ItemType<GreenwoodBiomeBlock>(), 120),
                (items[8], ModContent.ItemType<FallenHeavenBiomeBlock>(), 160),
                (items[9], ModContent.ItemType<FallenHeavenBiomeBlock>(), 160),
                (items[10], ModContent.ItemType<MoonboneBiomeBlock>(), 200),
                (items[11], ModContent.ItemType<MoonboneBiomeBlock>(), 200)
            };
            foreach (var culture in new[] { GameCulture.CultureName.English,GameCulture.CultureName.Chinese }) {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                foreach (var (bossId, npcName) in targets)
                {
                    var boss = ModLoader.GetMod("XianXia").Find<ModNPC>(npcName);
                    string displayKey = CultivationBossNames.DisplayKey(bossId);
                    check(displayKey == boss.DisplayName.Key && Language.GetTextValue(displayKey) == Lang.GetNPCNameValue(boss.Type),
                        $"native summon prerequisite resolves the registered boss name for {bossId} in {culture}");
                }
                check(CultivationBossNames.DisplayKey("unknown_boss").Length == 0,
                    "native unknown summon prerequisite has no unregistered display key");
                check(Language.ActiveCulture == GameCulture.FromCultureName(culture),"native ledger localization audit switches the actual engine culture");
                check(culture != GameCulture.CultureName.Chinese || Lang.GetNPCNameValue(ModLoader.GetMod("XianXia").Find<ModNPC>("SpiritVeinWyrm").Type) == "灵脉蠕虫",
                    "native ledger localization audit loads Chinese NPC text rather than English fallback");
                var ledger = ModContent.GetInstance<SectLedger>();
                var incenseReader = new Player { active = true };
                int veinCrate = ModContent.ItemType<Content.Items.Fishing.SpiritVeinFishingCrate>();
                string fishingGel = ledger.GetLocalization(Main.notTheBeesWorld
                    ? "Guidance.SpiritGelHoneyFishingSource" : "Guidance.SpiritGelFishingSource").Format(
                    Lang.GetItemNameValue(veinCrate), ModContent.GetInstance<Content.Biomes.ShallowSpiritVeinsBiome>().DisplayName.Value);
                string openGel = ledger.GetLocalization("Guidance.SpiritGelOpenCrate").Format(
                    Lang.GetItemNameValue(veinCrate), Lang.GetItemNameValue(spiritGel));
                incenseReader.inventory[0] = new Item(spiritGel, 5);
                string lackingGel = SectLedger.RecipeGuidance(incense, incenseReader);
                check(lackingGel.Contains(fishingGel) && !lackingGel.Contains(openGel) && !fishingGel.Contains("Mods.XianXia."),
                    $"native incense ledger explains vein fishing when one gel is missing in {culture}");
                incenseReader.inventory[1] = new Item(veinCrate);
                string withCrate = SectLedger.RecipeGuidance(incense, incenseReader);
                check(withCrate.Contains(openGel) && !withCrate.Contains(fishingGel) && !openGel.Contains("Mods.XianXia.")
                    && incenseReader.inventory[1].stack == 1,
                    $"native incense ledger directs the reader to open an existing crate without consuming it in {culture}");
                incenseReader.inventory[0].stack = 6;
                string fundedGel = SectLedger.RecipeGuidance(incense, incenseReader);
                check(!fundedGel.Contains(openGel) && !fundedGel.Contains(fishingGel),
                    $"native incense ledger omits gel fishing guidance when funded in {culture}");
                string keyBatchHint = KeyBatchHint(0, 1, 1);
                check(SectLedger.RecipeGuidance(gardenSummon, new Player { active = true }).Contains(keyBatchHint)
                    && keyBatchHint.Contains(culture == GameCulture.CultureName.Chinese ? "还需制作 1 批" : "Crafting batches needed: 1")
                    && !keyBatchHint.Contains("{"),
                    "native summon batch hint resolves the material, inventory ratio and batch count in both cultures");
                foreach (var (stage, crate) in new[] {
                    (CultivationStage.QiAwakening, ModContent.ItemType<SpiritVeinFishingCrate>()),
                    (CultivationStage.QiCondensation, ModContent.ItemType<GreenwoodFishingCrate>()),
                    (CultivationStage.Foundation, ModContent.ItemType<GreenwoodFishingCrate>()),
                    (CultivationStage.Foundation, ModContent.ItemType<FurnaceFishingCrate>())
                }) {
                    string source = CultivationStatusText.BreakthroughSource(stage);
                    check(source.Contains(Lang.GetItemNameValue(crate)) && !source.Contains("{") && !source.Contains("Mods.XianXia."),
                        "native bilingual early breakthrough source shows the registered fishing crate name");
                }
                int gardenBlock = ModContent.ItemType<GreenwoodBiomeBlock>();
                int vineSpirit = ModContent.NPCType<Content.NPCs.Enemies.HerbGardenVineSpirit>();
                string condensationSource = CultivationStatusText.BreakthroughSource(CultivationStage.QiCondensation);
                check(condensationSource.Contains(Lang.GetItemNameValue(gardenBlock))
                    && condensationSource.Contains(Lang.GetNPCNameValue(vineSpirit))
                    && condensationSource.Contains(Content.Biomes.GreenwoodHerbGardenBiome.RequiredTiles.ToString()),
                    "native bilingual condensation guide names the constructed garden block, threshold and root-dropping enemy");
                var apprentice = ModContent.GetInstance<HerbSectApprentice>();
                var (arrivalStage, arrivalItem, _) = apprentice.MoveInRequirements;
                string arrival = culture == GameCulture.CultureName.Chinese
                    ? $"达到{CultivationStatusText.StageName(arrivalStage.Value)}或携带{Lang.GetItemNameValue(arrivalItem)}"
                    : $"reaches {CultivationStatusText.StageName(arrivalStage.Value)} or carries a {Lang.GetItemNameValue(arrivalItem)}";
                string vendorSource = CultivationStatusText.QiCondensationSources()[1];
                var condensationTooltips = new List<TooltipLine>();
                new Item(ModContent.ItemType<QiCondensingPill>()).ModItem.ModifyTooltips(condensationTooltips);
                check(vendorSource.Contains(Lang.GetNPCNameValue(apprentice.Type))
                    && vendorSource.Contains(arrival, StringComparison.Ordinal)
                    && !vendorSource.Contains("{") && !vendorSource.Contains("Mods.XianXia.")
                    && condensationSource.Contains(vendorSource, StringComparison.Ordinal)
                    && condensationTooltips.Any(line => line.Text == vendorSource),
                    "native pill and ledger both describe either of the actual apprentice move-in requirements");
                check(Main.recipe.Take(Recipe.numRecipes).Any(recipe => !recipe.Disabled && recipe.createItem.type == gardenBlock
                    && recipe.requiredTile.Contains(TileID.WorkBenches) && recipe.Conditions.Count == 0
                    && recipe.requiredItem.Select(ingredient => ingredient.type)
                        .ToHashSet().SetEquals(new[] { ItemID.DirtBlock, ModContent.ItemType<LowGradeSpiritStone>() })),
                    "native constructed garden can be crafted at a work bench before obtaining a Greenwood Root");
                string scrollSource = CultivationStatusText.BreakthroughSource(CultivationStage.NascentSoul);
                var archivist = ModContent.GetInstance<ArchiveScrollSpirit>();
                var (archiveStage, archiveItem, _) = archivist.MoveInRequirements;
                string realm = CultivationStatusText.StageName(archiveStage.Value);
                string token = Lang.GetItemNameValue(archiveItem);
                bool chineseArchiveHint = culture == GameCulture.CultureName.Chinese;
                string moveIn = chineseArchiveHint ? $"达到{realm}或携带{token}" : $"reaches {realm} or carries a {token}";
                string archiveShopSource = CultivationStatusText.OldHeavenDaoScrollSources()[1];
                check(scrollSource.Contains(archiveShopSource, StringComparison.Ordinal)
                    && archiveShopSource.Contains(moveIn, StringComparison.Ordinal)
                    && archiveShopSource.Contains(chineseArchiveHint ? "合适的房屋" : "suitable housing", StringComparison.Ordinal)
                    && archiveShopSource.Contains(Lang.GetNPCNameValue(archivist.Type), StringComparison.Ordinal)
                    && !archiveShopSource.Contains("{") && !archiveShopSource.Contains("Mods.XianXia."),
                    "native bilingual scroll source shows suitable housing and either of the registered move-in requirements");
                int ruinsBlock = ModContent.ItemType<SectRuinBiomeBlock>();
                check(new[] { ruinsBlock, ModContent.ItemType<SectFishingCrate>(), ModContent.ItemType<SummonSectTrialToken>() }
                    .All(type => scrollSource.Contains(Lang.GetItemNameValue(type)))
                    && scrollSource.Contains(Lang.GetNPCNameValue(ModContent.NPCType<ThunderMarshJiao>()))
                    && scrollSource.Contains(Content.Biomes.TenThousandSectsRuinsBiome.RequiredTiles.ToString()),
                    "native bilingual Nascent Soul guide identifies the ruins block, threshold, crate and summon prerequisite");
                check(Main.recipe.Take(Recipe.numRecipes).Any(recipe => !recipe.Disabled && recipe.createItem.type == ruinsBlock
                    && recipe.requiredTile.Contains(TileID.WorkBenches) && recipe.Conditions.SequenceEqual(new[] { Condition.DownedPlantera })
                    && recipe.requiredItem.Select(ingredient => ingredient.type)
                        .ToHashSet().SetEquals(new[] { ItemID.StoneBlock, ModContent.ItemType<LowGradeSpiritStone>() })),
                    "native constructed ruins use only stone and spirit stones after Plantera");
                string foundationSource = CultivationStatusText.BreakthroughSource(CultivationStage.Foundation);
                check(foundationSource.Contains(Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritCore>()))
                    && foundationSource.Contains(Lang.GetNPCNameValue(ModContent.NPCType<SpiritVeinWyrm>()))
                    && foundationSource.Contains("10") && foundationSource.Contains("6") && !foundationSource.Contains("{"),
                    "native bilingual foundation source identifies both recipe costs and the boss supplying the core");
                check(foundationSource.Contains(Lang.GetNPCNameValue(ModContent.NPCType<TribulationCloudAvatar>()))
                    && foundationSource.Contains(Lang.GetNPCNameValue(ModContent.NPCType<GardenWarden>()))
                    && foundationSource.Contains(Lang.GetItemNameValue(ModContent.ItemType<SummonThunderCallingJade>()))
                    && foundationSource.Contains(Lang.GetItemNameValue(ModContent.ItemType<ThunderBiomeBlock>()))
                    && foundationSource.Contains(Content.Biomes.ThunderMarshCloudsBiome.RequiredTiles.ToString()),
                    "native foundation source names both bosses, the summon and the artificial marsh");
                int furnaceBlock = ModContent.ItemType<FurnaceBiomeBlock>();
                check(foundationSource.Contains(Lang.GetItemNameValue(furnaceBlock))
                    && foundationSource.Contains(Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Enemies.FurnaceAshGolem>()))
                    && foundationSource.Contains(Content.Biomes.SunkenFurnaceVeinBiome.RequiredTiles.ToString()),
                    "native bilingual foundation guide names the constructed vein block, threshold and slag-dropping enemy");
                check(Main.recipe.Take(Recipe.numRecipes).Any(recipe => !recipe.Disabled && recipe.createItem.type == furnaceBlock
                    && recipe.requiredTile.Contains(TileID.WorkBenches) && recipe.Conditions.Count == 0
                    && recipe.requiredItem.Select(ingredient => ingredient.type)
                        .ToHashSet().SetEquals(new[] { ItemID.AshBlock, ModContent.ItemType<LowGradeSpiritStone>() })),
                    "native constructed furnace can be crafted before obtaining Furnace Slag Iron");
                int riftBlock = ModContent.ItemType<StarAbyssBiomeBlock>();
                string goldenCoreSource = CultivationStatusText.BreakthroughSource(CultivationStage.GoldenCore);
                var crystalTooltips = new List<TooltipLine>();
                new Item(ModContent.ItemType<StarEclipseCrystal>()).ModItem.ModifyTooltips(crystalTooltips);
                string[] crystalSources = crystalTooltips.Where(line => line.Name.StartsWith("GoldenCoreCrystalSource", StringComparison.Ordinal))
                    .Select(line => line.Text).ToArray();
                check(crystalSources.Length == 3 && goldenCoreSource.StartsWith(string.Join(" ", crystalSources), StringComparison.Ordinal)
                    && crystalSources[0].Contains(Lang.GetNPCNameValue(ModContent.NPCType<AbyssalStarWomb>()))
                    && crystalSources[2].Contains(Lang.GetItemNameValue(ModContent.ItemType<AbyssalStarWombBag>()))
                    && crystalSources.All(line => !line.Contains("{") && !line.Contains("Mods.XianXia.")),
                    "native Star Eclipse Crystal and ledger agree on the localized breakthrough gate and loot sources");
                string foundationRealm = CultivationStatusText.StageName(CultivationStage.Foundation);
                string requiredTrial = culture == GameCulture.CultureName.Chinese
                    ? $"完成{foundationRealm}天劫" : $"clear your {foundationRealm} tribulation";
                check(crystalSources[0].Contains(requiredTrial, StringComparison.Ordinal)
                    && crystalSources[0].Contains(culture == GameCulture.CultureName.Chinese ? "困难模式" : "Hardmode",
                        StringComparison.Ordinal),
                    "native Star Eclipse Crystal lists both the personal Foundation tribulation and the Hardmode gate");
                check(goldenCoreSource.Contains(Lang.GetNPCNameValue(ModContent.NPCType<BlackFurnaceIronGolem>()))
                    && goldenCoreSource.Contains(culture == GameCulture.CultureName.Chinese ? "夜晚" : "at night"),
                    "native Golden Core source identifies the prior boss and nighttime requirement");
                check(new[] { riftBlock, ModContent.ItemType<StarAbyssFishingCrate>(), ModContent.ItemType<StarAbyssMembrane>(),
                        ModContent.ItemType<SummonStarAbyssMembrane>() }
                    .All(type => goldenCoreSource.Contains(Lang.GetItemNameValue(type)))
                    && goldenCoreSource.Contains(Content.Biomes.StarAbyssRiftBiome.RequiredTiles.ToString()),
                    "native bilingual Golden Core guide identifies the rift block, threshold, crate and summon materials");
                check(Main.recipe.Take(Recipe.numRecipes).Any(recipe => !recipe.Disabled && recipe.createItem.type == riftBlock
                    && recipe.requiredTile.Contains(TileID.WorkBenches) && recipe.Conditions.SequenceEqual(new[] { Condition.Hardmode })
                    && recipe.requiredItem.Select(ingredient => ingredient.type)
                        .ToHashSet().SetEquals(new[] { ItemID.StoneBlock, ModContent.ItemType<LowGradeSpiritStone>() })),
                    "native constructed rift uses only stone and spirit stones after Hardmode");
                int palaceBlock = ModContent.ItemType<FallenHeavenBiomeBlock>();
                string severingSource = CultivationStatusText.BreakthroughSource(CultivationStage.SpiritSevering);
                var fragmentTooltips = new List<TooltipLine>();
                new Item(ModContent.ItemType<HeavenDaoFragment>()).ModItem.ModifyTooltips(fragmentTooltips);
                string[] fragmentSources = CultivationStatusText.HeavenDaoFragmentSources();
                check(fragmentSources.Length == 4 && fragmentTooltips.Select(line => line.Text).SequenceEqual(fragmentSources)
                    && fragmentSources.All(source => !source.Contains("Mods.") && severingSource.Contains(source))
                    && fragmentSources[0].Contains(Lang.GetNPCNameValue(ModContent.NPCType<HeavenTabletGuardian>()))
                    && fragmentSources[1].Contains(Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Enemies.CelestialPuppet>()))
                    && fragmentSources[2].Contains(Lang.GetNPCNameValue(ModContent.NPCType<BrokenHeavenInspector>()))
                    && fragmentSources[3].Contains(Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Town.FallenHeavenMessenger>())),
                    "native fragment tooltip and guide share bilingual gate, palace, boss and commission hints");
                foreach (var (tile, material, enemy, source, hintKey) in new[]
                {
                    ((ModTile)ModContent.GetInstance<Content.Tiles.StarAbyssCrystalTile>(), ModContent.ItemType<StarEclipseCrystal>(),
                        ModContent.NPCType<Content.NPCs.Enemies.StarEclipsedCultivator>(), crystalSources[1], "StarCrystalSource"),
                    ((ModTile)ModContent.GetInstance<Content.Tiles.FallenHeavenJadeTile>(), ModContent.ItemType<HeavenDaoFragment>(),
                        ModContent.NPCType<Content.NPCs.Enemies.CelestialPuppet>(), fragmentSources[1], "HeavenFragmentSource")
                })
                {
                    string mapName = tile.GetLocalization("MapEntry").Value;
                    string missing = ledger.GetLocalization("Guidance." + hintKey)
                        .Format(Lang.GetItemNameValue(material), Lang.GetNPCNameValue(enemy), mapName);
                    string natural = (culture == GameCulture.CultureName.Chinese ? "天然" : "natural ") + mapName;
                    check(source.Contains(natural, StringComparison.Ordinal) && missing.Contains(natural, StringComparison.Ordinal)
                        && !missing.Contains("Mods.XianXia.") && !missing.Contains("{"),
                        "native breakthrough and missing-material hints use the natural terrain's registered map label");
                }
                var messenger = ModContent.GetInstance<FallenHeavenMessenger>();
                var (messengerStage, _, messengerBoss) = messenger.MoveInRequirements;
                string messengerRealm = CultivationStatusText.StageName(messengerStage.Value);
                string guardian = Language.GetTextValue(CultivationBossNames.DisplayKey(messengerBoss));
                string messengerHousing = culture == GameCulture.CultureName.Chinese
                    ? $"达到{messengerRealm}或本世界击败{guardian}"
                    : $"reaches {messengerRealm} or your world defeats {guardian}";
                check(fragmentSources[3].Contains(messengerHousing, StringComparison.Ordinal)
                    && fragmentSources[3].Contains(culture == GameCulture.CultureName.Chinese ? "合适的房屋" : "suitable housing",
                        StringComparison.Ordinal),
                    "native fragment tooltip lists housing and either registered messenger move-in requirement");
                check(new[] { palaceBlock, ModContent.ItemType<HeavenFishingCrate>(), ModContent.ItemType<HeavenTabletRubbing>(),
                        ModContent.ItemType<SummonHeavenTabletRubbing>() }
                    .All(type => severingSource.Contains(Lang.GetItemNameValue(type)))
                    && severingSource.Contains(Lang.GetNPCNameValue(ModContent.NPCType<FormlessSwordSoul>()))
                    && severingSource.Contains(Content.Biomes.FallenHeavenPalaceBiome.RequiredTiles.ToString()),
                    "native bilingual Spirit Severing guide identifies the palace block, threshold, crate and summon prerequisite");
                check(Main.recipe.Take(Recipe.numRecipes).Any(recipe => !recipe.Disabled && recipe.createItem.type == palaceBlock
                    && recipe.requiredTile.Contains(TileID.WorkBenches) && recipe.Conditions.SequenceEqual(new[] { Condition.DownedGolem })
                    && recipe.requiredItem.Select(ingredient => ingredient.type)
                        .ToHashSet().SetEquals(new[] { ItemID.StoneBlock, ModContent.ItemType<LowGradeSpiritStone>() })),
                    "native constructed palace uses only stone and spirit stones after Golem");
                int abyssBlock = ModContent.ItemType<MoonboneBiomeBlock>();
                string tribulationSource = CultivationStatusText.BreakthroughSource(CultivationStage.Tribulation);
                var moonboneTooltips = new List<TooltipLine>();
                new Item(ModContent.ItemType<Moonbone>()).ModItem.ModifyTooltips(moonboneTooltips);
                string[] moonboneSources = CultivationStatusText.MoonboneSources();
                check(moonboneSources.Length == 3 && moonboneTooltips.Select(line => line.Text).SequenceEqual(moonboneSources)
                    && moonboneSources.All(source => !source.Contains("Mods.") && tribulationSource.Contains(source))
                    && moonboneSources[0].Contains(Lang.GetNPCNameValue(ModContent.NPCType<BrokenHeavenInspector>()))
                    && moonboneSources[1].Contains(Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Enemies.MoonboneCultivator>()))
                    && moonboneSources.All(source => !source.Contains(Lang.GetNPCNameValue(ModContent.NPCType<MoonboneImmortal>()))),
                    "native Moonbone tooltip shares the bilingual Tribulation gate and pre-breakthrough abyss source");
                var moonCrate = ModContent.GetInstance<Content.Items.Fishing.MoonboneFishingCrate>();
                var moonRecipe = Main.recipe.Take(Recipe.numRecipes)
                    .Single(recipe => !recipe.Disabled && recipe.createItem.type == ModContent.ItemType<Moonbone>());
                var dust = moonRecipe.requiredItem.Single();
                var coldMoonTooltips = new List<TooltipLine>();
                new Item(dust.type).ModItem.ModifyTooltips(coldMoonTooltips);
                string conversion = coldMoonTooltips.Single(line => line.Name == "MoonboneConversion").Text;
                check(moonboneSources[2].EndsWith(conversion, StringComparison.Ordinal)
                    && conversion.Contains(Lang.GetItemNameValue(ItemID.WorkBench), StringComparison.Ordinal)
                    && conversion.Contains(moonRecipe.createItem.Name, StringComparison.Ordinal)
                    && !conversion.Contains("Mods.XianXia.") && !conversion.Contains("{"),
                    "native Cold Moon Dust tooltip shares the registered conversion hint with Moonbone and the ledger");
                check(dust.type == moonCrate.BiomeMaterialType && dust.stack == 2 && moonRecipe.createItem.stack == 1
                    && moonRecipe.HasTile(TileID.WorkBenches) && moonRecipe.Conditions.SequenceEqual(new[] { Condition.DownedMoonLord })
                    && dust.value * dust.stack > moonRecipe.createItem.value
                    && moonboneSources[2].Contains(dust.Name, StringComparison.Ordinal)
                    && moonboneSources[2].Contains(Lang.GetItemNameValue(moonCrate.Type), StringComparison.Ordinal),
                    "native Moonbone recipe converts crate dust after Moon Lord without raising resale value and is listed in both guides");
                check(tribulationSource.Contains(Lang.GetItemNameValue(abyssBlock))
                    && tribulationSource.Contains(Lang.GetItemNameValue(ModContent.ItemType<SummonHeavenTabletRubbingBrokenHeavenInspector>()))
                    && tribulationSource.Contains(Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Enemies.MoonboneCultivator>()))
                    && tribulationSource.Contains(Content.Biomes.MoonboneAbyssBiome.RequiredTiles.ToString())
                    && !tribulationSource.Contains(Lang.GetNPCNameValue(ModContent.NPCType<MoonboneImmortal>())),
                    "native bilingual Tribulation guide identifies the artificial abyss and its pre-breakthrough Moonbone source");
                string cultivator = Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Enemies.MoonboneCultivator>());
                string moonboneName = Lang.GetItemNameValue(ModContent.ItemType<Moonbone>());
                var rock = ModContent.GetInstance<Content.Tiles.MoonboneTile>();
                string rockName = rock.GetLocalization("MapEntry").Value;
                string artificialSource = culture == GameCulture.CultureName.Chinese
                    ? $"进入人工深渊后，击败{cultivator}获取{moonboneName}" : $"In the artificial abyss, hunt {cultivator} for {moonboneName}";
                string materialSource = ledger.GetLocalization("Guidance.MoonboneSource")
                    .Format(moonboneName, cultivator, rockName);
                string naturalMining = culture == GameCulture.CultureName.Chinese ? $"天然{rockName}" : $"natural {rockName}";
                check(tribulationSource.Contains(artificialSource, StringComparison.Ordinal)
                    && moonboneSources[0].Contains(moonboneName, StringComparison.Ordinal)
                    && moonboneSources[0].Contains(CultivationStatusText.StageName(CultivationStage.Tribulation), StringComparison.Ordinal)
                    && moonboneSources[1].Contains(naturalMining, StringComparison.Ordinal)
                    && materialSource.Contains(naturalMining, StringComparison.Ordinal) && !naturalMining.Contains("Mods.XianXia."),
                    "native Moonbone guidance distinguishes natural mining from hunting in a constructed abyss");
                check(Main.recipe.Take(Recipe.numRecipes).Any(recipe => !recipe.Disabled && recipe.createItem.type == abyssBlock
                    && recipe.requiredTile.Contains(TileID.WorkBenches) && recipe.Conditions.SequenceEqual(new[] { Condition.DownedMoonLord })
                    && recipe.requiredItem.Select(ingredient => ingredient.type)
                        .ToHashSet().SetEquals(new[] { ItemID.StoneBlock, ModContent.ItemType<LowGradeSpiritStone>() })),
                    "native constructed Moonbone Abyss uses only stone and spirit stones after Moon Lord");
                string daoSource = CultivationStatusText.BreakthroughSource(CultivationStage.DaoSevering);
                string immortalName = Lang.GetNPCNameValue(ModContent.NPCType<MoonboneImmortal>());
                string daoBossName = Lang.GetNPCNameValue(ModContent.NPCType<OldHeavenDaoCore>());
                int immortalIndex = daoSource.IndexOf(immortalName, StringComparison.Ordinal);
                var dustTooltips = new List<TooltipLine>();
                new Item(ModContent.ItemType<DaoSeveringDust>()).ModItem.ModifyTooltips(dustTooltips);
                string[] dustSources = CultivationStatusText.DaoSeveringDustSources();
                string tribulationRealm = CultivationStatusText.StageName(CultivationStage.Tribulation);
                string requiredDaoTrial = culture == GameCulture.CultureName.Chinese
                    ? $"完成自身的{tribulationRealm}天劫" : $"Clear your {tribulationRealm} trial";
                check(dustSources.Length == 3 && dustTooltips.Select(line => line.Text).SequenceEqual(dustSources)
                    && dustSources.All(source => !source.Contains("Mods.") && daoSource.Contains(source))
                    && dustSources[0].IndexOf(immortalName, StringComparison.Ordinal) >= 0
                    && dustSources[0].IndexOf(daoBossName, StringComparison.Ordinal) > dustSources[0].IndexOf(immortalName, StringComparison.Ordinal)
                    && dustSources[0].Contains(requiredDaoTrial, StringComparison.Ordinal)
                    && dustSources[1].Contains(Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Enemies.ArchivedImmortalSoul>()))
                    && dustSources[2].Contains(immortalName) && dustSources[2].Contains(daoBossName),
                    "native Dao Severing Dust tooltip and guide share localized boss order, abyss source and boss loot");
                check(immortalIndex >= 0 && daoSource.IndexOf(daoBossName, StringComparison.Ordinal) > immortalIndex
                    && new[] { abyssBlock, ModContent.ItemType<MoonboneRitualTalisman>(), ModContent.ItemType<SummonMoonboneRitualTalisman>(),
                        ModContent.ItemType<SummonMoonboneRitualTalismanOldHeavenDaoCore>() }
                    .All(type => daoSource.Contains(Lang.GetItemNameValue(type))),
                    "native bilingual Dao source lists both bosses in order and identifies their distinct summons and shared material");
                int ritualType = ModContent.ItemType<MoonboneRitualTalisman>();
                var ritual = Main.recipe.Take(Recipe.numRecipes).Single(recipe => !recipe.Disabled && recipe.createItem.type == ritualType);
                string ritualAltarName = ledger.GetLocalization("Guidance.DemonAltar").Value;
                check(ritual.requiredItem.All(ingredient => daoSource.Contains(ingredient.Name, StringComparison.Ordinal))
                    && ritual.HasTile(TileID.WorkBenches) && daoSource.Contains(Lang.GetItemNameValue(ItemID.WorkBench), StringComparison.Ordinal)
                    && new[] { ModContent.ItemType<SummonMoonboneRitualTalisman>(), ModContent.ItemType<SummonMoonboneRitualTalismanOldHeavenDaoCore>() }
                        .All(type => Main.recipe.Take(Recipe.numRecipes).Any(recipe => !recipe.Disabled && recipe.createItem.type == type
                            && recipe.HasTile(TileID.DemonAltar) && recipe.HasIngredient(ritualType)))
                    && daoSource.Contains(ritualAltarName, StringComparison.Ordinal) && !daoSource.Contains("Mods.XianXia.") && !daoSource.Contains("{"),
                    "native bilingual Dao guidance names the registered ritual ingredients and their two crafting stations");
                var beginner = new Player();
                var beginnerState = beginner.GetModPlayer<XianXiaPlayer>();
                foreach (var (stage, station) in new[] {
                    (CultivationStage.None, 0),
                    (CultivationStage.QiAwakening, ModContent.ItemType<EarthClayFurnace>()),
                    (CultivationStage.QiCondensation, ModContent.ItemType<AlchemyCauldron>()),
                    (CultivationStage.Foundation, 0)
                }) {
                    beginnerState.cultivationStage = stage;
                    var before = beginnerState.CaptureSnapshot();
                    string[] lines = SectLedger.GetPreparation(beginner).Split('\n');
                    if (station == 0) {
                        bool expected = stage == CultivationStage.None
                            ? string.Join("\n", lines).EndsWith(SectLedger.ArenaRecipeGuidance(items[0], beginner), StringComparison.Ordinal)
                            : lines.Skip(3).SequenceEqual(SectLedger.RetryTokenGuidance(beginner, includeRecipe: true).Split('\n'));
                        check(expected && beginnerState.CaptureSnapshot() == before,
                            "native preparation includes starter materials and their fishing and construction routes without unrelated station recipes");
                        continue;
                    }
                    var recipe = Main.recipe.Take(Recipe.numRecipes).First(entry => entry.createItem.type == station
                        && !entry.Disabled && entry.HasTile(TileID.WorkBenches));
                    check(lines.Length > 3 && lines[3].Contains(Lang.GetItemNameValue(station))
                        && lines[3].Contains(ledger.GetLocalization("Guidance.WorkBench").Value)
                        && recipe.requiredItem.All(ingredient => {
                            string name = recipe.ProcessGroupsForText(ingredient.type, out string group)
                                ? group : Lang.GetItemNameValue(ingredient.type);
                            return lines[3].Contains($"{name} ×{ingredient.stack}");
                        }) && beginnerState.CaptureSnapshot() == before,
                        "native preparation shows the upstream station recipe with actual ingredients and group names");
                }
                foreach (var (summon, block, tiles) in arenas)
                {
                    var recipe = Main.recipe.Take(Recipe.numRecipes).First(entry => entry.createItem.type == block && !entry.Disabled);
                    int amount = recipe.createItem.stack;
                    string hint = ledger.GetLocalization("Guidance.ArtificialArena").Format(Lang.GetItemNameValue(block), tiles,
                        (tiles + amount - 1) / amount, amount);
                    string guidanceWithArena = SectLedger.RecipeGuidance(summon);
                    check(guidanceWithArena.Contains(hint) && recipe.requiredItem.All(ingredient =>
                        guidanceWithArena.Contains(Lang.GetItemNameValue(ingredient.type) + " ×" + ingredient.stack)),
                        "native bilingual ledger gives the artificial arena threshold, batch count and actual materials");
                    string TotalMaterials(int batchCount) => ledger.GetLocalization("Guidance.ArtificialArenaMaterials")
                        .Format(string.Join(", ", recipe.requiredItem.Select(ingredient =>
                            Lang.GetItemNameValue(ingredient.type) + " ×" + ingredient.stack * batchCount)));
                    int fullBatches = (tiles + amount - 1) / amount;
                    check(guidanceWithArena.Split('\n').Count(line => line == TotalMaterials(fullBatches)) == (fullBatches > 1 ? 1 : 0),
                        "native bilingual ledger reports the full batch material totals only for multiple batches");
                    var builder = new Player { active = true };
                    int missing = Math.Min(tiles - 1, amount + 1);
                    int carriedBlocks = tiles - missing;
                    builder.inventory[0] = new Item(block, carriedBlocks);
                    builder.inventory[58] = new Item(block, tiles);
                    string partial = ledger.GetLocalization("Guidance.ArtificialArenaPartial").Format(
                        Lang.GetItemNameValue(block), tiles, carriedBlocks, missing > amount ? 2 : 1, amount);
                    string partialGuidance = SectLedger.ArenaRecipeGuidance(summon, builder);
                    check(partialGuidance.Contains(partial) && partialGuidance.Contains('\n' + ledger.GetLocalization("Guidance.Recipe")
                        .Format(Lang.GetItemNameValue(block), string.Join(", ", recipe.requiredItem.Select(ingredient =>
                            Lang.GetItemNameValue(ingredient.type) + " ×" + ingredient.stack)), ledger.GetLocalization("Guidance.WorkBench").Value)),
                        "native arena crafting rounds up the shortfall and ignores the mouse slot");
                    check(partialGuidance.Split('\n').Count(line => line == TotalMaterials(2)) == (missing > amount ? 1 : 0),
                        "native bilingual ledger bases material totals on remaining batches after subtracting carried blocks");
                    int remainingBatches = (missing + amount - 1) / amount;
                    for (int i = 0; i < recipe.requiredItem.Count; i++)
                    {
                        Item ingredient = recipe.requiredItem[i];
                        builder.inventory[10 + i] = new Item(ingredient.type, ingredient.stack * remainingBatches);
                    }
                    Item lastIngredient = builder.inventory[9 + recipe.requiredItem.Count];
                    int needed = lastIngredient.stack;
                    lastIngredient.stack--;
                    builder.inventory[58] = new Item(lastIngredient.type, 1);
                    string shortage = ledger.GetLocalization("Guidance.ArtificialArenaInventory")
                        .Format($"{Lang.GetItemNameValue(lastIngredient.type)} {needed - 1}/{needed}");
                    check(SectLedger.ArenaRecipeGuidance(summon, builder).Contains(shortage),
                        "native artificial arena shows only the missing ingredient and ignores the mouse slot");
                    var originalIngredientContext = (Main.netMode, Main.myPlayer, Main.mouseItem);
                    try
                    {
                        Main.netMode = NetmodeID.MultiplayerClient;
                        Main.myPlayer = builder.whoAmI;
                        Main.mouseItem = new Item(lastIngredient.type);
                        string moveIngredient = ledger.GetLocalization("Guidance.RecipeIngredientFromCursor")
                            .Format(Main.mouseItem.Name, Lang.GetItemNameValue(block));
                        string fromCursor = SectLedger.ArenaRecipeGuidance(summon, builder);
                        check(fromCursor.Contains(shortage) && fromCursor.Contains(moveIngredient)
                            && lastIngredient.stack == needed - 1 && Main.mouseItem.stack == 1,
                            "native arena guide leaves inventory totals intact while identifying the final ingredient on the cursor");
                        if (needed > 1)
                            lastIngredient.stack--;
                        else
                            Main.mouseItem = new Item();
                        check(!SectLedger.ArenaRecipeGuidance(summon, builder).Contains(moveIngredient),
                            "native arena guide does not promise full materials when the cursor stack is too small");
                    }
                    finally
                    {
                        lastIngredient.stack = needed - 1;
                        (Main.netMode, Main.myPlayer, Main.mouseItem) = originalIngredientContext;
                    }
                    lastIngredient.stack++;
                    string bench = ledger.GetLocalization("Guidance.WorkBench").Value;
                    string blockName = Lang.GetItemNameValue(block);
                    string needsStation = ledger.GetLocalization("Guidance.ArtificialArenaNeedsStation").Format(bench, blockName);
                    string readyAtStation = ledger.GetLocalization("Guidance.ReadyToCraftAtStation").Format(bench, blockName);
                    string funded = SectLedger.ArenaRecipeGuidance(summon, builder);
                    check(funded.Contains(needsStation) && !funded.Contains(shortage) && !funded.Contains(readyAtStation),
                        "native arena guidance recommends going to the station once the exact remaining materials are carried");
                    string workbenchItem = Lang.GetItemNameValue(ItemID.WorkBench);
                    string placeBench = ledger.GetLocalization("Guidance.TalismanPlaceWorkbench").Format(workbenchItem, blockName);
                    string placeCursorBench = ledger.GetLocalization("Guidance.PlaceWorkbenchFromCursor").Format(workbenchItem, blockName);
                    var oldWorkbenchContext = (Main.netMode, Main.myPlayer, Main.mouseItem);
                    Item priorWorkbenchSlot = builder.inventory[8];
                    try
                    {
                        Main.netMode = NetmodeID.MultiplayerClient;
                        Main.myPlayer = builder.whoAmI;
                        Main.mouseItem = new Item(ItemID.WorkBench);
                        check(SectLedger.ArenaRecipeGuidance(summon, builder).Contains(placeCursorBench),
                            "native arena guide suggests placing the workbench after putting it in the hotbar");
                        builder.inventory[8] = new Item(ItemID.WorkBench);
                        string portable = SectLedger.ArenaRecipeGuidance(summon, builder);
                        check(portable.Contains(placeBench) && !portable.Contains(placeCursorBench) && !portable.Contains(needsStation),
                            "native arena guide prioritizes the workbench already in inventory");
                        builder.adjTile[TileID.WorkBenches] = true;
                        string placed = SectLedger.ArenaRecipeGuidance(summon, builder);
                        check(placed.Contains(readyAtStation) && !placed.Contains(placeBench) && !placed.Contains(placeCursorBench),
                            "native arena guide prioritizes an adjacent bench over portable copies");
                    }
                    finally
                    {
                        builder.inventory[8] = priorWorkbenchSlot;
                        (Main.netMode, Main.myPlayer, Main.mouseItem) = oldWorkbenchContext;
                    }
                    builder.adjTile[TileID.WorkBenches] = true;
                    string atStation = SectLedger.ArenaRecipeGuidance(summon, builder);
                    check(atStation.Contains(readyAtStation) && !atStation.Contains(needsStation)
                        && lastIngredient.stack == needed,
                        "native arena readiness recognizes station adjacency and does not spend inventory");
                    builder.inventory[0].stack = tiles - 1;
                    check(!SectLedger.ArenaRecipeGuidance(summon, builder).Contains(TotalMaterials(1)),
                        "native ledger omits a duplicate total when only one more batch is needed");
                    builder.inventory[0].stack = carriedBlocks;
                    builder.inventory[1] = new Item(block, missing);
                    string enough = ledger.GetLocalization("Guidance.ArtificialArenaCarried").Format(Lang.GetItemNameValue(block), tiles);
                    string carriedGuidance = SectLedger.ArenaRecipeGuidance(summon, builder);
                    check(carriedGuidance == "\n" + enough
                        && builder.inventory[0].stack == carriedBlocks && builder.inventory[1].stack == missing,
                        "native arena crafting stops at exactly enough blocks across inventory stacks");
                    var previousCursor = (Main.netMode, Main.myPlayer, Main.mouseItem);
                    Item carriedBlockStack = builder.inventory[1];
                    try
                    {
                        Main.netMode = NetmodeID.MultiplayerClient;
                        Main.myPlayer = builder.whoAmI;
                        builder.inventory[1] = new Item();
                        Main.mouseItem = new Item(block, missing);
                        string moveBlocks = ledger.GetLocalization("Guidance.ArtificialArenaBlocksFromCursor")
                            .Format(Lang.GetItemNameValue(block), tiles);
                        check(SectLedger.ArenaRecipeGuidance(summon, builder) == "\n" + moveBlocks
                            && Main.mouseItem.stack == missing && builder.inventory[1].IsAir,
                            "native arena guide asks for a cursor transfer when it supplies the full remaining gap");
                        Main.mouseItem.stack--;
                        string movePartial = ledger.GetLocalization("Guidance.ArtificialArenaMovePartial")
                            .Format(Lang.GetItemNameValue(block), missing - 1);
                        string oneBatch = ledger.GetLocalization("Guidance.ArtificialArenaPartial")
                            .Format(Lang.GetItemNameValue(block), tiles, tiles - 1, 1, amount);
                        string cursorPlan = SectLedger.ArenaRecipeGuidance(summon, builder);
                        check(cursorPlan.Contains(movePartial) && cursorPlan.Contains(oneBatch) && !cursorPlan.Contains(moveBlocks)
                            && !cursorPlan.Contains(TotalMaterials(2)) && Main.mouseItem.stack == missing - 1 && builder.inventory[1].IsAir,
                            "native arena guide includes a partial cursor stack and rounds the last missing block to one batch without moving items");
                        Main.myPlayer = builder.whoAmI + 1;
                        bool remoteIgnoresCursor = SectLedger.ArenaRecipeGuidance(summon, builder).Contains(partial);
                        Main.myPlayer = builder.whoAmI;
                        Main.netMode = NetmodeID.Server;
                        string serverPlan = SectLedger.ArenaRecipeGuidance(summon, builder);
                        check(remoteIgnoresCursor && serverPlan.Contains(partial) && !serverPlan.Contains(movePartial),
                            "native artificial arena plans count cursor blocks only for the local player");
                    }
                    finally
                    {
                        (Main.netMode, Main.myPlayer, Main.mouseItem) = previousCursor;
                        builder.inventory[1] = carriedBlockStack;
                    }
                    string centerHint = culture == GameCulture.CultureName.Chinese ? "站在方块群中心附近" : "stand near the center";
                    check(guidanceWithArena.Contains(centerHint) && partialGuidance.Contains(centerHint) && carriedGuidance.Contains(centerHint),
                        "native bilingual arena guidance explains where to stand at every carried-block boundary");
                }
                DownedBossSystem.DownedBosses.Clear(); DownedBossSystem.DownedSpiritVeinWyrm = false;
                for (int targetIndex = 0; targetIndex < targets.Length; targetIndex++) {
                    var target = targets[targetIndex];
                    var snapshot = actor.GetModPlayer<XianXiaPlayer>().CaptureSnapshot();
                    string current = SectLedger.GetNextGuidance(actor);
                    int npcType = ModLoader.GetMod("XianXia").Find<ModNPC>(target.Item2).Type;
                    check(current.Contains(Lang.GetNPCNameValue(npcType)) && !current.Contains("{0}") && !current.Contains("Mods.XianXia."),
                        "native ledger target branch uses the registered localized boss name: " + target.Item2);
                    if (target.Item1 == "spirit_vein_wyrm") {
                        string arena = SectLedger.ArenaRecipeGuidance(items[0]);
                        check(arena.Length > 0 && current.Contains(arena)
                            && current.Contains(culture == GameCulture.CultureName.Chinese ? "任意地点" : "anywhere"),
                            "native first-trial guidance offers a material farming biome without suggesting a summon location gate");
                    }
                    int summonType = items[targetIndex];
                    Item previous = actor.inventory[0];
                    var carriedSummon = new Item(summonType);
                    actor.inventory[0] = carriedSummon;
                    string carried = SectLedger.GetNextGuidance(actor);
                    string use = ledger.GetLocalization("Guidance.CarriedSummon").Format(Lang.GetItemNameValue(summonType));
                    string recipe = SectLedger.RecipeGuidance(summonType, actor).Split('\n', StringSplitOptions.RemoveEmptyEntries)[0];
                    var failure = BossSummonTransactions.PreviewEligibilityFailure(actor,
                        (CultivationBossSummonItem)carriedSummon.ModItem, out bool encounterActive);
                    bool rightObjective = encounterActive
                        ? carried == current && !current.Contains(recipe) && !current.Contains(use)
                        : current.Contains(recipe) && !current.Contains(use) && carried.Contains(use) && !carried.Contains(recipe);
                    check(rightObjective
                        && (failure == null || carried.Contains(failure.ToString()))
                        && carriedSummon.stack == 1 && snapshot == actor.GetModPlayer<XianXiaPlayer>().CaptureSnapshot(),
                        "native localized ledger matches the current battle or shows the applicable crafting and carried-item hints");
                    actor.inventory[0] = previous;
                    DownedBossSystem.DownedBosses.Add(target.Item1);
                    if (target.Item1 == "spirit_vein_wyrm") DownedBossSystem.DownedSpiritVeinWyrm = true;
                }
                string routeHint = SectLedger.RouteGuidance(DownedBossSystem.EndgameRoute.None);
                check(routeHint.Contains(Lang.GetItemNameValue(ModContent.ItemType<RouteMaterial>()))
                    && routeHint.Contains(Lang.GetItemNameValue(ModContent.ItemType<Content.Items.Stations.DaoSeveringAltar>()))
                    && !routeHint.Contains("{0}") && !routeHint.Contains("{1}"),
                    "native ledger explains unselected routes with localized material and station names");
                string furnaceName = Lang.GetItemNameValue(ModContent.ItemType<HeavenFireFurnace>());
                string altarName = Lang.GetItemNameValue(ModContent.ItemType<DaoSeveringAltar>());
                string[] routeLines = routeHint.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                string coreName = Lang.GetNPCNameValue(ModContent.NPCType<OldHeavenDaoCore>());
                string bagName = Lang.GetItemNameValue(ModContent.ItemType<OldHeavenDaoCoreBag>());
                bool chinese = culture == GameCulture.CultureName.Chinese;
                check(routeLines.Length == 3 && routeLines[0].Contains(coreName) && routeLines[0].Contains(bagName)
                    && routeLines[0].Contains(chinese ? "经典模式" : "Classic mode")
                    && routeLines[0].Contains(chinese ? "专家和大师模式" : "Expert and Master modes")
                    && !routeLines[0].Contains("{2}") && !routeLines[0].Contains("{3}") && !routeLines[0].Contains("Mods.XianXia."),
                    "native ledger identifies the localized direct boss drop and boss bag before route selection");
                check(routeLines.Length == 3
                    && routeLines[1].Contains(altarName) && routeLines[1].Contains(furnaceName)
                    && routeLines[1].Contains($"{Lang.GetItemNameValue(ModContent.ItemType<DaoSeveringDust>())} ×12")
                    && routeLines[1].Contains($"{Lang.GetItemNameValue(ModContent.ItemType<Moonbone>())} ×8"),
                    "native ledger displays the altar recipe and its required furnace");
                string forgeGroup = Language.GetTextValue("Mods.XianXia.RecipeGroups.HardmodeForge");
                string anvilGroup = Language.GetTextValue("Mods.XianXia.RecipeGroups.HardmodeAnvil");
                check(routeLines.Length == 3 && routeLines[2].Contains(furnaceName)
                    && routeLines[2].Contains($"{Lang.GetItemNameValue(ModContent.ItemType<HeavenDaoFragment>())} ×12")
                    && routeLines[2].Contains($"{forgeGroup} ×1") && routeLines[2].Contains(anvilGroup)
                    && !routeLines[2].Contains("Mods.XianXia."),
                    "native ledger displays the furnace recipe with both forge and anvil alternatives");
                foreach (var route in new[] { DownedBossSystem.EndgameRoute.RebuildHeaven, DownedBossSystem.EndgameRoute.SeverHeaven, DownedBossSystem.EndgameRoute.AcceptStarAbyss }) {
                    string chosen = SectLedger.RouteGuidance(route);
                    string name = Language.GetTextValue(EndgameRouteTransactions.NameKey(route));
                    check(chosen.Contains(name) && !chosen.Contains("Mods.XianXia.") && !chosen.Contains("{0}")
                        && !chosen.Contains(Lang.GetItemNameValue(ModContent.ItemType<RouteMaterial>())) && !chosen.Contains(furnaceName)
                        && !chosen.Contains(bagName),
                        "native ledger shows each selected world route by its localized name");
                }
                var state = actor.GetModPlayer<XianXiaPlayer>();
                AuditFirstTalismanPreparation(check, ledger);
                AuditEarlyPillPreparation(check, ledger);
                AuditEarlyPillSeller(check, ledger);
                ExportLedgerClientCharacters(check);
                ExportPanelClientCharacter(check);
                AuditPlacedAlchemyStationGuidance(check, ledger);
                AuditSpiritCoreTooltip(check);
                AuditCarriedLateBreakthroughItems(check, ledger);
                AuditScrollSeller(check, ledger);
                AuditFragmentSeller(check, ledger);
                AuditCarriedRetryToken(check, ledger);
                AuditLedgerRouteReadiness(check, ledger, actor);
                foreach (var branch in new[] { (CultivationStage.Tribulation,"DaoSevering"), (CultivationStage.DaoSevering,"Endgame") }) {
                    state.cultivationStage = branch.Item1;
                    string reputation = ledger.GetLocalization("Guidance.SectReputation").Format(DownedBossSystem.SectReputation);
                    string result = SectLedger.GetNextGuidance(actor);
                    check(result.IndexOf(reputation,StringComparison.Ordinal) == 0
                        && result.LastIndexOf(reputation,StringComparison.Ordinal) == 0
                        && result.Contains(ledger.GetLocalization("Guidance." + branch.Item2).Value)
                        && result.Contains(SectLedger.RouteReadiness(actor))
                        && result.Contains(SectLedger.RouteGuidance(DownedBossSystem.ChosenRoute, actor))
                        && !result.Contains("{0}"), "native ledger displays reputation once and retains terminal objective in each culture");
                }
            }
        }
        finally {
            LanguageManager.Instance.SetLanguage(oldCulture);
            Main.hardMode = oldHard; NPC.downedPlantBoss = oldPlant; NPC.downedGolemBoss = oldGolem; NPC.downedMoonlord = oldMoon;
            DownedBossSystem.DownedSpiritVeinWyrm = oldWyrm; DownedBossSystem.DownedBosses.Clear(); DownedBossSystem.DownedBosses.UnionWith(oldBosses);
        }
    }

    private static void AuditFirstTalismanPreparation(Action<bool, string> check, SectLedger ledger)
    {
        var beginner = new Player();
        var state = beginner.GetModPlayer<XianXiaPlayer>();
        var before = state.CaptureSnapshot();
        int stone = ModContent.ItemType<LowGradeSpiritStone>(), gel = ModContent.ItemType<SpiritGel>();
        int talisman = ModContent.ItemType<QiDrawingTalisman>();
        string Materials(int stones, int gels) => ledger.GetLocalization("Guidance.TalismanMaterials").Format(
            Lang.GetItemNameValue(stone), stones, QiDrawingTalisman.SpiritStoneCost,
            Lang.GetItemNameValue(gel), gels, QiDrawingTalisman.SpiritGelCost);
        string fishing = ledger.GetLocalization(Main.notTheBeesWorld
            ? "Guidance.TalismanHoneyFishingSource" : "Guidance.TalismanFishingSource").Format(
            Lang.GetItemNameValue(ModContent.ItemType<SpiritVeinFishingCrate>()),
            ModContent.GetInstance<global::XianXia.Content.Biomes.ShallowSpiritVeinsBiome>().DisplayName.Value);
        string empty = SectLedger.GetPreparation(beginner);
        int artificialBlock = ModContent.ItemType<SpiritVeinBiomeBlock>();
        Recipe artificialRecipe = Main.recipe.Take(Recipe.numRecipes).Single(recipe => recipe.createItem.type == artificialBlock);
        Item stoneInput = artificialRecipe.requiredItem.Single(item => item.type == ItemID.StoneBlock);
        Item starInput = artificialRecipe.requiredItem.Single(item => item.type == ItemID.FallenStar);
        string construction = SectLedger.ArenaRecipeGuidance(ModContent.ItemType<SpiritVeinIncense>(), beginner);
        check(stoneInput.stack == artificialRecipe.createItem.stack && starInput.stack == 1
            && artificialRecipe.HasTile(TileID.WorkBenches), "native artificial vein hint matches the registered recipe inputs and station");
        check(empty.Contains(Materials(0, 0)) && empty.Contains(fishing) && construction.Length > 0
            && empty.EndsWith(construction, StringComparison.Ordinal) && !fishing.Contains("Mods.XianXia."),
            "native beginner ledger shows the localized fishing and artificial habitat routes when materials are missing");
        string chestSource = MaterialDropSources.UndergroundChestStoneHint();
        check(empty.Split('\n').Count(line => line == chestSource) == 1 && !chestSource.Contains("Mods.XianXia."),
            "native beginner missing stones sees exactly one localized underground Gold Chest hint");
        beginner.inventory[0] = new Item(stone, QiDrawingTalisman.SpiritStoneCost);
        string onlyGelMissing = SectLedger.GetPreparation(beginner);
        check(!onlyGelMissing.Contains(chestSource) && onlyGelMissing.Contains(fishing)
            && beginner.inventory[0].stack == QiDrawingTalisman.SpiritStoneCost,
            "native beginner who only needs gel retains fishing guidance without the chest hint");
        beginner.inventory[0] = new Item();
        string pole = ledger.GetLocalization("Guidance.TalismanFishingPole").Format(
            Lang.GetItemNameValue(ItemID.WoodFishingPole), Lang.GetItemNameValue(ItemID.WorkBench));
        var poleRecipe = Main.recipe.Take(Recipe.numRecipes).Single(recipe => !recipe.Disabled
            && recipe.createItem.type == ItemID.WoodFishingPole && recipe.HasTile(TileID.WorkBenches));
        Item rodWood = poleRecipe.requiredItem.Single();
        var rodWoodGroup = poleRecipe.acceptedGroups.Select(id => RecipeGroup.recipeGroups[id])
            .FirstOrDefault(group => group.ValidItems.Contains(rodWood.type));
        string PoleMaterials(int count) => ledger.GetLocalization("Guidance.TalismanFishingPoleMaterials").Format(
            rodWoodGroup?.GetText() ?? Lang.GetItemNameValue(rodWood.type), count, rodWood.stack);
        var handRecipe = Main.recipe.Take(Recipe.numRecipes).Single(candidate => !candidate.Disabled
            && candidate.createItem.type == ItemID.WorkBench && candidate.HasIngredient(ItemID.Wood) && candidate.requiredTile.Count == 0);
        Item wood = handRecipe.requiredItem.Single();
        string woodName = handRecipe.ProcessGroupsForText(wood.type, out string woodGroup) ? woodGroup : Lang.GetItemNameValue(wood.type);
        string craftBench = ledger.GetLocalization("Guidance.TalismanCraftWorkbench").Format(
            Lang.GetItemNameValue(ItemID.WorkBench), $"{woodName} ×{wood.stack}");
        string poleGuidance = pole + "\n" + PoleMaterials(0) + "\n" + craftBench;
        string bait = ledger.GetLocalization("Guidance.TalismanFishingBait").Format(
            Lang.GetItemNameValue(ItemID.BugNet), Lang.GetNPCNameValue(NPCID.Merchant), Lang.GetNPCNameValue(NPCID.Worm), 25);
        check(empty.Contains(poleGuidance) && empty.Contains(bait) && !poleGuidance.Contains("Mods.XianXia.") && !bait.Contains("Mods.XianXia."),
            "native beginner ledger names the actual starter pole, station, net, merchant and critter");
        int alternateWood = rodWoodGroup?.ValidItems.FirstOrDefault(type => type != rodWood.type) ?? rodWood.type;
        if (alternateWood == 0) alternateWood = rodWood.type;
        beginner.inventory[4] = new Item(rodWood.type, 1);
        beginner.inventory[5] = new Item(alternateWood, rodWood.stack - 2);
        beginner.inventory[58] = new Item(rodWood.type);
        beginner.adjTile[TileID.WorkBenches] = true;
        check(SectLedger.GetPreparation(beginner).Contains(PoleMaterials(rodWood.stack - 1)),
            "native rod guidance counts registered wood across stacks and excludes the mouse slot");
        beginner.inventory[5].stack++;
        string readyPole = ledger.GetLocalization("Guidance.ReadyToCraftAtStation").Format(
            Lang.GetItemNameValue(ItemID.WorkBench), Lang.GetItemNameValue(ItemID.WoodFishingPole));
        check(SectLedger.GetPreparation(beginner) == empty.Replace(poleGuidance, readyPole, StringComparison.Ordinal),
            "native exact wood at a workbench gives the rod crafting prompt and preserves the bait hint");
        beginner.adjTile[TileID.WorkBenches] = false;
        string AfterBench(int amount) => ledger.GetLocalization("Guidance.PoleWoodAfterWorkbench").Format(
            rodWoodGroup?.GetText() ?? rodWood.Name, amount, rodWood.stack);
        string withoutBench = SectLedger.GetPreparation(beginner);
        check(withoutBench.Contains(AfterBench(alternateWood == rodWood.type ? 0 : 1))
            && !withoutBench.Contains(PoleMaterials(rodWood.stack)),
            "native pole guidance reserves only the selected bench wood across mixed stacks");
        var fishingBench = new Item(ItemID.WorkBench);
        beginner.inventory[6] = fishingBench;
        string placeFishingBench = ledger.GetLocalization("Guidance.FishingPolePlaceWorkbench").Format(
            Lang.GetItemNameValue(ItemID.WorkBench), Lang.GetItemNameValue(ItemID.WoodFishingPole));
        string placeAndFish = SectLedger.GetPreparation(beginner);
        check(placeAndFish.Contains(placeFishingBench + "\n" + PoleMaterials(rodWood.stack))
            && !placeAndFish.Contains(craftBench) && !placeFishingBench.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
            && beginner.inventory[6] == fishingBench && fishingBench.stack == 1,
            "native fishing preparation tells a player to place the carried workbench and preserves rod material progress");
        beginner.inventory[6].TurnToAir();
        beginner.inventory[4].TurnToAir();
        beginner.inventory[5].TurnToAir();
        beginner.inventory[58] = new Item(ItemID.WoodFishingPole);
        check(SectLedger.GetPreparation(beginner) == empty, "native ledger ignores a fishing pole on the cursor");
        beginner.inventory[57] = new Item(ItemID.ReinforcedFishingPole);
        string packedPole = ledger.GetLocalization("Guidance.TalismanFishingPoleFromInventory").Format(beginner.inventory[57].Name);
        check(SectLedger.GetPreparation(beginner) == empty.Replace(poleGuidance, packedPole, StringComparison.Ordinal),
            "native ledger guides a different carried pole to the hotbar and still explains bait");
        beginner.inventory[57] = new Item();
        beginner.inventory[56] = new Item(ItemID.ApprenticeBait);
        check(SectLedger.GetPreparation(beginner) == empty.Replace("\n" + bait, "", StringComparison.Ordinal),
            "native ledger accepts different carried bait and still explains how to obtain a pole");
        beginner.inventory[56] = new Item(ItemID.BugNet);
        string catchBait = ledger.GetLocalization("Guidance.TalismanFishingNetFromInventory").Format(
            Lang.GetItemNameValue(ItemID.BugNet), Lang.GetNPCNameValue(NPCID.Worm));
        check(SectLedger.GetPreparation(beginner) == empty.Replace(bait, catchBait, StringComparison.Ordinal)
            && !catchBait.Contains("Mods.XianXia."),
            "native ledger replaces the purchase with a hotbar transfer hint for a carried bug net");
        beginner.inventory[58] = beginner.inventory[56];
        beginner.inventory[56] = new Item();
        check(SectLedger.GetPreparation(beginner) == empty, "native ledger ignores a bug net on the cursor");
        int crate = ModContent.ItemType<SpiritVeinFishingCrate>();
        string open = ledger.GetLocalization("Guidance.TalismanOpenCarriedCrate").Format(Lang.GetItemNameValue(crate));
        beginner.inventory[58] = new Item(crate);
        check(SectLedger.GetPreparation(beginner) == empty, "native ledger ignores a crate on the cursor");
        Item carriedCrate = new Item(crate);
        beginner.inventory[55] = carriedCrate;
        string crateReady = SectLedger.GetPreparation(beginner);
        check(crateReady.Contains(Materials(0, 0) + "\n" + open) && !open.Contains("Mods.XianXia.")
            && !crateReady.Contains(fishing) && !crateReady.Contains(pole) && !crateReady.Contains(bait)
            && !crateReady.Contains(construction) && !crateReady.Contains(chestSource)
            && beginner.inventory[55] == carriedCrate && carriedCrate.stack == 1,
            "native ledger directs players with a carried crate to open it without consuming or acquiring another");
        beginner.inventory[0] = new Item(stone, 1);
        beginner.inventory[57] = new Item(stone, 1);
        beginner.inventory[1] = new Item(gel, 5);
        beginner.inventory[58] = new Item(talisman);
        check(SectLedger.GetPreparation(beginner).Contains(Materials(2, 2)),
            "native beginner ledger counts split stacks, caps surplus, and excludes the mouse slot");
        beginner.inventory[3] = new Item(stone, 1);
        string ready = SectLedger.GetPreparation(beginner);
        string workbench = Lang.GetItemNameValue(ItemID.WorkBench), talismanName = Lang.GetItemNameValue(talisman);
        string needsWorkbench = ledger.GetLocalization("Guidance.TalismanNeedsWorkbench").Format(workbench, talismanName);
        string readyAtWorkbench = ledger.GetLocalization("Guidance.ReadyToCraftAtStation").Format(workbench, talismanName);
        check(ready.Contains(craftBench) && !craftBench.StartsWith("Mods.XianXia.", StringComparison.Ordinal),
            "native beginner ledger lists the registered hand-crafted workbench materials in both languages");
        check(ready.Contains(Materials(3, 2)) && ready.Contains(needsWorkbench) && !ready.Contains(readyAtWorkbench)
            && !ready.Contains(fishing) && !ready.Contains(pole) && !ready.Contains(bait) && !ready.Contains(construction)
            && !ready.Contains(open),
            "native beginner ledger directs a fully stocked player without a Work Bench to the station");
        var priorMouseSlot = beginner.inventory[58];
        var carriedWorkbench = new Item(ItemID.WorkBench);
        beginner.inventory[58] = carriedWorkbench;
        check(SectLedger.GetPreparation(beginner) == ready,
            "native beginner ledger excludes a workbench held in the mouse inventory slot");
        beginner.inventory[58] = priorMouseSlot;
        beginner.inventory[4] = carriedWorkbench;
        string placeWorkbench = ledger.GetLocalization("Guidance.TalismanPlaceWorkbench").Format(workbench, talismanName);
        check(SectLedger.GetPreparation(beginner) == ready.Replace(needsWorkbench + "\n" + craftBench, placeWorkbench, StringComparison.Ordinal)
            && !placeWorkbench.StartsWith("Mods.XianXia.", StringComparison.Ordinal) && carriedWorkbench.stack == 1,
            "native beginner ledger directs a stocked player to place a carried workbench without moving it");
        beginner.adjTile[TileID.WorkBenches] = true;
        string atWorkbench = SectLedger.GetPreparation(beginner);
        var recipe = Main.recipe.Take(Recipe.numRecipes).Single(candidate => !candidate.Disabled && candidate.createItem.type == talisman);
        check(recipe.HasTile(TileID.WorkBenches) && atWorkbench.Contains(readyAtWorkbench)
            && !atWorkbench.Contains(needsWorkbench) && !atWorkbench.Contains(placeWorkbench) && !atWorkbench.Contains(craftBench),
            "native beginner ledger reports readiness at the registered talisman crafting station");
        beginner.inventory[2] = new Item(talisman);
        string carried = SectLedger.GetPreparation(beginner);
        check(carried.Contains(ledger.GetLocalization("Guidance.UseCarriedTalisman").Format(Lang.GetItemNameValue(talisman)))
            && !carried.Contains(Materials(3, 2)) && !carried.Contains(readyAtWorkbench)
            && !carried.Contains(fishing) && !carried.Contains(construction) && state.CaptureSnapshot() == before
            && beginner.inventory[0].stack == 1 && beginner.inventory[1].stack == 5 && beginner.inventory[2].stack == 1,
            "native beginner ledger recommends using a carried talisman without consuming items or altering progression");
    }

    private static void ExportLedgerClientCharacters(Action<bool, string> check)
    {
        string directory = Path.Combine(Main.SavePath, "XianXia", "LedgerClientCharacters");
        Directory.CreateDirectory(directory);
        int ledgerType = ModContent.ItemType<SectLedger>();
        foreach (var (name, stage) in new[]
        {
            ("Ledger Condensation", CultivationStage.QiAwakening),
            ("Ledger Foundation", CultivationStage.QiCondensation)
        })
        {
            var character = new Player { name = name, statLifeMax = 100, statLife = 100 };
            character.inventory[0] = new Item(ledgerType);
            var state = character.GetModPlayer<XianXiaPlayer>();
            state.discoveredSpiritualEnergy = true;
            state.cultivationStage = stage;
            string path = Path.Combine(directory, name + ".plr");
            WriteCultivationPlayerFiles(character, path);
            Player restored = Player.LoadPlayer(path, false).Player;
            var restoredState = restored.GetModPlayer<XianXiaPlayer>();
            check(restored.name == name && restored.inventory[0].type == ledgerType && restored.inventory[0].stack == 1
                && restoredState.cultivationStage == stage && restoredState.discoveredSpiritualEnergy
                && restored.inventory.Skip(1).All(item => item.IsAir)
                && SectLedger.GetPreparation(restored) == SectLedger.GetPreparation(character),
                $"native client ledger fixture round-trips its stage, hotbar ledger, and missing-material preparation: {name}");
        }
    }

    private static void ExportPanelClientCharacter(Action<bool, string> check)
    {
        const string name = "Panel Acceptance";
        var character = new Player { name = name, statLifeMax = 500, statLife = 500 };
        var cultivation = character.GetModPlayer<XianXiaPlayer>();
        cultivation.discoveredSpiritualEnergy = true;
        cultivation.cultivationStage = CultivationStage.Tribulation;
        int[] tools = [ModContent.ItemType<RouteMaterial>(), ModContent.ItemType<GreenwoodInscriptionNeedle>(),
            ModContent.ItemType<SectLedger>()];
        int[] targets = [ModContent.ItemType<ThunderPatternSwordCase>(), ModContent.ItemType<FormlessSwordWheel>(),
            ModContent.ItemType<BlackFurnaceWarhammer>(), ModContent.ItemType<CloudpiercerFlyingSword>(),
            ModContent.ItemType<GreenwoodArrayPlate>(), ModContent.ItemType<MoonboneDharmaSword>(),
            ModContent.ItemType<SpiritwoodCrossbow>()];
        for (int slot = 0; slot < tools.Length; slot++)
            character.inventory[slot] = new Item(tools[slot]);
        const int firstTarget = 10;
        for (int index = 0; index < targets.Length; index++)
            character.inventory[firstTarget + index] = new Item(targets[index]);
        var sword = character.inventory[firstTarget].GetGlobalItem<RefinedArtifact>();
        sword.SetLevel(3);
        sword.TryAwaken();

        string directory = Path.Combine(Main.SavePath, "XianXia", "PanelClientCharacter");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, name + ".plr");
        WriteCultivationPlayerFiles(character, path);
        Player restored = Player.LoadPlayer(path, false).Player;
        var restoredState = restored.GetModPlayer<XianXiaPlayer>();
        check(restored.name == name && restored.statLife == 500 && restoredState.discoveredSpiritualEnergy
            && restoredState.cultivationStage == CultivationStage.Tribulation
            && restored.inventory.Take(tools.Length).Select(item => item.type).SequenceEqual(tools),
            "native panel client fixture preserves stage and route, forge and guide hotbar items");
        Item[] restoredTargets = restored.inventory.Skip(firstTarget).Take(targets.Length).ToArray();
        check(restoredTargets.Select(item => item.type).SequenceEqual(targets)
            && restored.inventory.Count(InscribedEquipment.IsEligible) == targets.Length
            && RefinedArtifact.GetLevel(restoredTargets[0]) == 3 && RefinedArtifact.IsAwakened(restoredTargets[0]),
            "native panel client fixture preserves a second page of forge targets and an awakened skill weapon");
    }

    private static void AuditEarlyPillSeller(Action<bool, string> check, SectLedger ledger)
    {
        int type = ModContent.NPCType<HerbSectApprentice>();
        var actor = new Player { active = true, Center = new Vector2(1600, 1600) };
        int slot = Enumerable.Range(0, Main.maxNPCs).First(i => !Main.npc[i].active);
        var saved = Enumerable.Range(0, Main.maxNPCs).Where(i => i == slot || Main.npc[i].type == type)
            .ToDictionary(i => i, i => Main.npc[i]);
        Player previousTeammate = Main.player[1];
        try
        {
            var teammate = new Player { whoAmI = 1 };
            Main.player[1] = teammate;
            foreach (int index in saved.Keys)
                Main.npc[index] = new NPC { whoAmI = index };
            NPC seller = Main.npc[slot];
            seller.SetDefaults(type);
            seller.Center = actor.Center + new Vector2(-160, 80);
            string offset = ledger.GetLocalization("Guidance.SupplyOffset").Format(
                ledger.GetLocalization("Guidance.SupplyLeft").Format(10), ledger.GetLocalization("Guidance.SupplyDown").Format(5));
            foreach (var (realm, pill) in new[] {
                (CultivationStage.QiAwakening, ModContent.ItemType<QiCondensingPill>()),
                (CultivationStage.QiCondensation, ModContent.ItemType<FoundationPill>())
            })
            {
                var state = actor.GetModPlayer<XianXiaPlayer>();
                state.cultivationStage = realm;
                var snapshot = state.CaptureSnapshot();
                string vendor = Lang.GetNPCNameValue(type), item = Lang.GetItemNameValue(pill);
                string fallback = ledger.GetLocalization("Guidance.PillShop").Format(vendor, item);
                string directions = ledger.GetLocalization("Guidance.ScrollShop").Format(vendor, offset, item);
                string housingReady = ledger.GetLocalization("Guidance.CommissionHousingReady").Format(vendor);
                string housingLocked = ledger.GetLocalization("Guidance.CommissionStageOrItem").Format(vendor,
                    CultivationStatusText.StageName(CultivationStage.QiAwakening),
                    Lang.GetItemNameValue(ModContent.ItemType<GreenwoodRoot>()));
                seller.active = false;
                check(SectLedger.GetPreparation(actor).EndsWith(fallback + "\n" + housingReady, StringComparison.Ordinal)
                    && !housingReady.Contains("Mods.XianXia."), "native ledger identifies the pill seller and vacant housing before move-in");
                actor.dead = true;
                check(SectLedger.GetPreparation(actor).EndsWith(fallback + "\n" + housingLocked, StringComparison.Ordinal)
                    && !housingLocked.Contains("Mods.XianXia."), "native ledger lists apprentice move-in requirements for an ineligible viewer");
                teammate.active = true;
                teammate.inventory[0] = new Item(ModContent.ItemType<GreenwoodRoot>());
                check(SectLedger.GetPreparation(actor).EndsWith(fallback + "\n" + housingReady, StringComparison.Ordinal),
                    "native ledger recognizes a different active player's carried apprentice unlock");
                teammate.ghost = true;
                check(SectLedger.GetPreparation(actor).EndsWith(fallback + "\n" + housingLocked, StringComparison.Ordinal),
                    "native ledger ignores the other player's apprentice unlock while they are a ghost");
                teammate.ghost = false;
                teammate.inventory[0].TurnToAir();
                teammate.GetModPlayer<XianXiaPlayer>().cultivationStage = CultivationStage.QiAwakening;
                check(SectLedger.GetPreparation(actor).EndsWith(fallback + "\n" + housingReady, StringComparison.Ordinal),
                    "native ledger recognizes a different active player's apprentice unlock realm");
                teammate.active = false;
                teammate.GetModPlayer<XianXiaPlayer>().cultivationStage = CultivationStage.None;
                actor.dead = false;
                seller.active = true;
                check(SectLedger.GetPreparation(actor).EndsWith(directions, StringComparison.Ordinal)
                    && !directions.Contains("Mods.XianXia."), "native ledger gives the live apprentice offset for the next pill");
                actor.inventory[0] = new Item(pill);
                check(!SectLedger.GetPreparation(actor).Contains(directions) && actor.inventory[0].stack == 1
                    && state.CaptureSnapshot() == snapshot, "native ledger suppresses pill shop directions once the pill is carried");
                actor.inventory[0].TurnToAir();
            }
        }
        finally
        {
            Main.player[1] = previousTeammate;
            foreach (var (index, resident) in saved)
                Main.npc[index] = resident;
        }
    }

    private static void AuditEarlyPillStoneSources(Action<bool, string> check, SectLedger ledger)
    {
        var actor = new Player();
        var state = actor.GetModPlayer<XianXiaPlayer>();
        state.cultivationStage = CultivationStage.QiAwakening;
        var stones = new Item(ModContent.ItemType<LowGradeSpiritStone>(), QiCondensingPill.SpiritStoneCost - 1);
        actor.inventory[0] = stones;
        actor.inventory[1] = new Item(ModContent.ItemType<GreenwoodRoot>(), QiCondensingPill.GreenwoodRootCost);
        string mining = ledger.GetLocalization("Guidance.TalismanStoneMining").Format(
            Language.GetTextValue("Mods.XianXia.Tiles.SpiritOreTile.MapEntry"),
            ModContent.GetInstance<ShallowSpiritVeinsBiome>().DisplayName.Value,
            Lang.GetItemNameValue(ItemID.CopperPickaxe));
        string[] qiPillStoneSources = ModContent.GetInstance<MaterialDropSources>().SpiritStoneSourceHints()
            .Select(hint => hint.Text).Append(mining).ToArray();
        string underfunded = SectLedger.GetPreparation(actor);
        check(qiPillStoneSources.All(source => underfunded.Split('\n').Count(line => line == source) == 1),
            "native qi pill ledger shows each stone source once when short by one");
        stones.stack++;
        string qiPillFunded = SectLedger.GetPreparation(actor);
        check(qiPillStoneSources.All(source => !qiPillFunded.Contains(source)) && stones.stack == QiCondensingPill.SpiritStoneCost,
            "native qi pill ledger hides stone sources at the exact cost without consuming stones");

        state.cultivationStage = CultivationStage.QiCondensation;
        int cauldron = ModContent.ItemType<AlchemyCauldron>();
        int core = ModContent.ItemType<LowGradeSpiritCore>();
        actor.inventory[2] = new Item(cauldron);
        bool ShowsStoneSources()
        {
            string[] lines = SectLedger.GetPreparation(actor).Split('\n');
            return qiPillStoneSources.All(source => lines.Count(line => line == source) == 1);
        }
        bool HidesStoneSources()
        {
            string preparation = SectLedger.GetPreparation(actor);
            return qiPillStoneSources.All(source => !preparation.Contains(source));
        }
        stones.stack = FoundationPill.CoreRecipeStoneCost;
        check(ShowsStoneSources(), "native foundation pill still needs regular recipe stones when the optional core is missing");
        actor.inventory[3] = new Item(core);
        check(HidesStoneSources(), "native foundation pill hides stone sourcing when the core recipe has enough stones");
        stones.stack--;
        check(ShowsStoneSources(), "native foundation pill still shows stone sourcing when short by one with the core");
        stones.stack = FoundationPill.CoreRecipeStoneCost;
        actor.inventory[2] = new Item();
        check(ShowsStoneSources(), "native foundation pill includes the missing cauldron's stone cost");
        stones.stack += AlchemyCauldron.SpiritStoneCost;
        check(HidesStoneSources() && actor.inventory[3].stack == 1
            && stones.stack == FoundationPill.CoreRecipeStoneCost + AlchemyCauldron.SpiritStoneCost,
            "native foundation pill hides stone sourcing at the combined cauldron and core recipe cost without spending materials");
    }

    private static void AuditEarlyPillPreparation(Action<bool, string> check, SectLedger ledger)
    {
        AuditEarlyPillStoneSources(check, ledger);
        var actor = new Player();
        var state = actor.GetModPlayer<XianXiaPlayer>();
        foreach (var (stage, station, breakthroughPill) in new[]
        {
            (CultivationStage.QiAwakening, ModContent.ItemType<EarthClayFurnace>(), ModContent.ItemType<QiCondensingPill>()),
            (CultivationStage.QiCondensation, ModContent.ItemType<AlchemyCauldron>(), ModContent.ItemType<FoundationPill>())
        })
        {
            state.cultivationStage = stage;
            string recipe = SectLedger.RecipeGuidance(station).Split('\n', StringSplitOptions.RemoveEmptyEntries)[0];
            string place = ledger.GetLocalization("Guidance.PlaceCarriedAlchemyStation").Format(Lang.GetItemNameValue(station));
            var stationItem = new Item(station);
            actor.inventory[58] = stationItem;
            string mouseSlotPreparation = SectLedger.GetPreparation(actor);
            string stationLine = mouseSlotPreparation.Split('\n').Single(line => line.StartsWith(
                ledger.GetLocalization("Guidance.StationInventory").Format(stationItem.Name, "").TrimEnd('.', '\u3002', ' '), StringComparison.Ordinal));
            check(mouseSlotPreparation.Contains(recipe) && stationLine.Contains("0/") && !stationLine.Contains("Mods.XianXia."), "native mouse-slot station does not replace the crafting recipe");
            actor.inventory[58] = new Item();
            actor.inventory[5] = stationItem;
            var snapshot = state.CaptureSnapshot();
            string carriedStation = SectLedger.GetPreparation(actor);
            check(carriedStation.Contains(place) && !carriedStation.Contains(recipe) && !carriedStation.Contains(stationLine)
                && actor.inventory[5] == stationItem && stationItem.stack == 1 && state.CaptureSnapshot() == snapshot,
                "native carried station changes only the station preparation hint");
            string nearby = ledger.GetLocalization("Guidance.NearbyAlchemyStation").Format(Lang.GetItemNameValue(station));
            int stationTile = stationItem.createTile;
            actor.adjTile[stationTile] = true;
            check(SectLedger.GetPreparation(actor) == carriedStation.Replace(place, nearby, StringComparison.Ordinal)
                && actor.adjTile[stationTile] && actor.inventory[5] == stationItem && state.CaptureSnapshot() == snapshot,
                "native crafting adjacency takes priority over a carried station and preserves material guidance");
            actor.inventory[6] = new Item(breakthroughPill);
            string carriedPill = SectLedger.GetPreparation(actor);
            check(!carriedPill.Contains(place) && !carriedPill.Contains(nearby),
                "native carried pill takes priority over both station hints");
            actor.inventory[5] = new Item();
            actor.inventory[6] = new Item();
            actor.adjTile[stationTile] = false;
            check(SectLedger.GetPreparation(actor) == mouseSlotPreparation,
                "native crafting recipe returns when the player leaves the station");
        }
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        string stoneName = Lang.GetItemNameValue(stone);
        actor.inventory[0] = new Item(stone, 4);
        actor.inventory[1] = new Item(stone, 3);
        actor.inventory[2] = new Item(ModContent.ItemType<GreenwoodRoot>(), 2);
        state.cultivationStage = CultivationStage.QiAwakening;
        string condensation = SectLedger.GetPreparation(actor);
        check(condensation.Contains(stoneName + " 5/5")
            && condensation.Contains(Lang.GetItemNameValue(ModContent.ItemType<GreenwoodRoot>()) + " 2/3"),
            "native condensation guidance reports capped stone progress and the missing root");
        string furnaceRecipe = SectLedger.RecipeGuidance(ModContent.ItemType<EarthClayFurnace>())
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)[0];
        int condensationPill = ModContent.ItemType<QiCondensingPill>();
        actor.inventory[4] = new Item(condensationPill);
        var awakeningSnapshot = state.CaptureSnapshot();
        string carriedCondensation = SectLedger.GetPreparation(actor);
        check(condensation.Contains(furnaceRecipe) && !carriedCondensation.Contains(furnaceRecipe)
            && carriedCondensation.Contains(ledger.GetLocalization("Guidance.CarriedBreakthroughItem").Format(Lang.GetItemNameValue(condensationPill)))
            && actor.inventory[4].stack == 1 && state.CaptureSnapshot() == awakeningSnapshot,
            "native carried condensation pill suppresses furnace crafting without changing inventory or progression");
        state.cultivationStage = CultivationStage.QiCondensation;
        int coreType = ModContent.ItemType<LowGradeSpiritCore>();
        int bagType = ModContent.ItemType<SpiritVeinWyrmBag>();
        var originalSourceWorld = (Main.GameMode, Main.getGoodWorld);
        var beforeSources = state.CaptureSnapshot();
        try
        {
            Main.GameMode = GameModeID.Normal;
            if (originalSourceWorld.getGoodWorld)
            {
                string effectiveExpertSource = Language.GetTextValue("Mods.XianXia.ClassPaths.BossMaterialBag",
                    Lang.GetItemNameValue(coreType), Lang.GetItemNameValue(bagType),
                    Lang.GetNPCNameValue(ModContent.NPCType<SpiritVeinWyrm>()));
                check(Main.expertMode && SectLedger.GetPreparation(actor).Contains(effectiveExpertSource),
                    "native Foundation preparation points to a wyrm bag on effective Expert special seeds with Classic selected");
            }
            Main.getGoodWorld = false;
            string direct = ClassPathManual.BossMaterialGuidance(actor, coreType);
            check(direct != null && SectLedger.GetPreparation(actor).Contains(direct),
                "native Foundation preparation points to a direct core drop in Classic");
            Main.GameMode = GameModeID.Expert;
            string bagSource = ClassPathManual.BossMaterialGuidance(actor, coreType);
            check(bagSource != null && bagSource != direct && SectLedger.GetPreparation(actor).Contains(bagSource),
                "native Foundation preparation points to a wyrm bag in Expert");
            actor.inventory[3] = new Item(bagType);
            string carriedBag = ClassPathManual.BossMaterialGuidance(actor, coreType);
            string withBag = SectLedger.GetPreparation(actor);
            check(carriedBag != null && carriedBag != bagSource && withBag.Contains(carriedBag) && !withBag.Contains(bagSource)
                && actor.inventory[3].stack == 1 && state.CaptureSnapshot() == beforeSources,
                "native Foundation preparation points to opening the carried bag without spending it");
            actor.inventory[1].stack = FoundationPill.SpiritStoneCost - actor.inventory[0].stack;
            check(SectLedger.GetPreparation(actor).Contains(carriedBag), "native cauldron cost keeps core alternative relevant");
            actor.inventory[1].stack += 8;
            check(!SectLedger.GetPreparation(actor).Contains(carriedBag),
                "native Foundation preparation omits the core source when the regular recipe's stones are funded");
            actor.inventory[1].stack = 3;
            actor.inventory[3] = new Item(coreType);
            check(!SectLedger.GetPreparation(actor).Contains(bagSource),
                "native Foundation preparation omits the core source when the player already has a core");
        }
        finally { (Main.GameMode, Main.getGoodWorld) = originalSourceWorld; }
        actor.inventory[3] = new Item(ModContent.ItemType<LowGradeSpiritCore>());
        var before = state.CaptureSnapshot();
        string foundation = SectLedger.GetPreparation(actor);
        check(foundation.Contains(stoneName + " 7/18") && foundation.Contains(stoneName + " 7/14")
            && foundation.Contains(Lang.GetItemNameValue(actor.inventory[3].type) + " 1/1"),
            "native foundation guidance distinguishes regular and core recipe progress");
        int pill = ModContent.ItemType<FoundationPill>();
        actor.inventory[4] = new Item(pill);
        string carried = SectLedger.GetPreparation(actor);
        string cauldronRecipe = SectLedger.RecipeGuidance(ModContent.ItemType<AlchemyCauldron>())
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)[0];
        check(carried.Contains(ledger.GetLocalization("Guidance.CarriedBreakthroughItem").Format(Lang.GetItemNameValue(pill)))
            && foundation.Contains(cauldronRecipe) && !carried.Contains(cauldronRecipe)
            && !carried.Contains(stoneName + " 7/18") && actor.inventory[4].stack == 1 && state.CaptureSnapshot() == before,
            "native preparation prioritizes a carried pill without consuming it or updating progression");

        int root = ModContent.ItemType<GreenwoodRoot>(), slag = ModContent.ItemType<FurnaceSlagIron>();
        int rootCrate = ModContent.ItemType<GreenwoodFishingCrate>(), slagCrate = ModContent.ItemType<FurnaceFishingCrate>();
        string RootHint() => ledger.GetLocalization("Guidance.SummonMaterialCarriedCrate")
            .Format(Lang.GetItemNameValue(root), Lang.GetItemNameValue(rootCrate));
        string slagHint = ledger.GetLocalization("Guidance.SummonMaterialCarriedCrate")
            .Format(Lang.GetItemNameValue(slag), Lang.GetItemNameValue(slagCrate));
        actor.inventory[4] = new Item();
        var sources = ModContent.GetInstance<MaterialDropSources>();
        string DropHint(int type, MaterialDropSource source) => ledger.GetLocalization("Guidance.RouteRewardMaterialSource")
            .Format(Lang.GetItemNameValue(type), sources.Description(source));
        string[] rootDrops = sources.ForItem(root).Where(MaterialDropSources.IsUnlocked)
            .Select(source => DropHint(root, source)).ToArray();
        string[] slagDrops = sources.ForItem(slag).Where(MaterialDropSources.IsUnlocked)
            .Select(source => DropHint(slag, source)).ToArray();
        state.cultivationStage = CultivationStage.QiAwakening;
        string missingRoot = SectLedger.GetPreparation(actor);
        check(rootDrops.Length > 0 && slagDrops.Length > 0 && rootDrops.All(hint => missingRoot.Contains(hint))
            && !slagDrops.Any(hint => missingRoot.Contains(hint)),
            "native condensation preparation uses registered enemy drops for the missing root only");
        state.cultivationStage = CultivationStage.QiCondensation;
        string missingBoth = SectLedger.GetPreparation(actor);
        check(rootDrops.Concat(slagDrops).All(hint => missingBoth.Contains(hint)),
            "native Foundation preparation locates registered drops for both common ingredients");
        string FishingHint(int material, int crate) => ledger.GetLocalization("Guidance.SummonMaterialCrate")
            .Format(Lang.GetItemNameValue(material), Lang.GetItemNameValue(crate),
                sources.FishingForItem(material).Single(c => c.Type == crate).CatchBiome().DisplayName.Value);
        string rootFishing = FishingHint(root, rootCrate), slagFishing = FishingHint(slag, slagCrate);
        check(missingRoot.Contains(rootFishing) && !missingRoot.Contains(slagFishing)
            && missingBoth.Contains(rootFishing) && missingBoth.Contains(slagFishing),
            "native early pill guidance names fishing alternatives only for required ingredients");
        var priorCursor = (Main.netMode, Main.myPlayer, Main.mouseItem);
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            string Supply(int type, int count) => ledger.GetLocalization("Guidance.PillCursorSupply")
                .Format(Lang.GetItemNameValue(type), count);
            Main.mouseItem = new Item(root, 7);
            string partialRoots = SectLedger.GetPreparation(actor);
            check(partialRoots.Contains(Supply(root, 7)) && partialRoots.Contains(rootFishing),
                "native partial cursor roots retain the cauldron shortfall");
            Main.mouseItem.stack = 8;
            string exactRoots = SectLedger.GetPreparation(actor);
            check(exactRoots.Contains(Supply(root, 8)) && !exactRoots.Contains(rootFishing)
                && !rootDrops.Any(hint => exactRoots.Contains(hint)) && exactRoots.Contains(slagFishing),
                "native roots on cursor cover both cauldron and pill without obscuring slag");
            state.cultivationStage = CultivationStage.QiAwakening;
            string exactPill = SectLedger.GetPreparation(actor);
            check(exactPill.Contains(Supply(root, 1)) && !exactPill.Contains(rootFishing)
                && Main.mouseItem.stack == 8 && actor.inventory[2].stack == 2,
                "native condensation caps cursor credit at one missing root without transferring it");
            state.cultivationStage = CultivationStage.QiCondensation;
            Main.mouseItem = new Item(slag, FoundationPill.FurnaceSlagCost);
            string exactSlag = SectLedger.GetPreparation(actor);
            check(exactSlag.Contains(Supply(slag, FoundationPill.FurnaceSlagCost)) && !exactSlag.Contains(slagFishing)
                && exactSlag.Contains(rootFishing), "native cursor slag covers only the slag shortage");
            var savedCore = actor.inventory[3];
            actor.inventory[3] = new Item();
            string bossHint = ClassPathManual.BossMaterialGuidance(actor, coreType);
            Main.mouseItem = new Item(bagType);
            string moveCoreBag = ledger.GetLocalization("Guidance.BreakthroughBagFromCursor")
                .Format(Main.mouseItem.Name, Lang.GetItemNameValue(coreType));
            string heldBag = SectLedger.GetPreparation(actor);
            check(heldBag.Contains(moveCoreBag) && !heldBag.Contains(bossHint) && Main.mouseItem.stack == 1,
                "native Foundation alternative uses the held wyrm bag instead of recommending another fight");
            Main.mouseItem = new Item(stone, 10);
            check(SectLedger.GetPreparation(actor).Contains(bossHint), "native partial cursor stones retain core alternative");
            Main.mouseItem.stack++;
            string completeStones = SectLedger.GetPreparation(actor);
            check(completeStones.Contains(Supply(stone, 11)) && !completeStones.Contains(bossHint),
                "native regular recipe funded by cursor stones needs no boss source");
            Main.mouseItem = new Item(coreType);
            string heldCore = SectLedger.GetPreparation(actor);
            check(heldCore.Contains(Supply(coreType, 1)) && !heldCore.Contains(bossHint),
                "native cursor core supersedes boss farming");
            actor.inventory[3] = savedCore;
            int combinedCoreCost = AlchemyCauldron.SpiritStoneCost + FoundationPill.CoreRecipeStoneCost;
            int combinedRegularCost = AlchemyCauldron.SpiritStoneCost + FoundationPill.SpiritStoneCost;
            int firstStoneStack = actor.inventory[0].stack;
            int carriedStones = firstStoneStack + actor.inventory[1].stack;
            Main.mouseItem = new Item(stone, combinedRegularCost);
            string cursorWithCore = SectLedger.GetPreparation(actor);
            check(cursorWithCore.Contains(Supply(stone, combinedCoreCost - carriedStones))
                && !cursorWithCore.Contains(Supply(stone, combinedRegularCost - carriedStones)),
                "native foundation cursor transfer is capped at the available core recipe's combined stone shortage");
            actor.inventory[0].stack += combinedCoreCost - carriedStones;
            string fundedCore = SectLedger.GetPreparation(actor);
            check(!fundedCore.Contains(Supply(stone, combinedRegularCost - combinedCoreCost))
                && Main.mouseItem.stack == combinedRegularCost && actor.inventory[3] == savedCore,
                "native funded core recipe does not ask to move extra cursor stones for the regular recipe");
            actor.inventory[0].stack = firstStoneStack;
            Main.mouseItem = new Item(rootCrate);
            string cursorHint = ledger.GetLocalization("Guidance.SummonMaterialCursorCrate")
                .Format(Lang.GetItemNameValue(root), Lang.GetItemNameValue(rootCrate));
            string held = SectLedger.GetPreparation(actor);
            check(held.Contains(cursorHint) && !held.Contains(rootFishing) && held.Contains(slagFishing)
                && !rootDrops.Any(hint => held.Contains(hint)) && Main.mouseItem.stack == 1,
                "native pill guidance prioritizes the local cursor crate without suppressing the other ingredient");
            actor.inventory[5] = new Item(rootCrate);
            string both = SectLedger.GetPreparation(actor);
            check(both.Contains(RootHint()) && !both.Contains(cursorHint), "native carried pill crate beats cursor");
            actor.inventory[5] = new Item();
            Main.myPlayer = (actor.whoAmI + 1) % Main.maxPlayers;
            string remote = SectLedger.GetPreparation(actor);
            check(remote.Contains(rootFishing) && !remote.Contains(cursorHint), "native remote pill guide ignores local cursor");
        }
        finally { (Main.netMode, Main.myPlayer, Main.mouseItem) = priorCursor; }
        actor.inventory[5] = new Item(rootCrate);
        actor.inventory[6] = new Item(slagCrate);
        state.cultivationStage = CultivationStage.QiAwakening;
        string condensationCrates = SectLedger.GetPreparation(actor);
        check(condensationCrates.Contains(RootHint()) && !condensationCrates.Contains(slagHint),
            "native condensation guidance nominates only the carried crate for its missing root");
        state.cultivationStage = CultivationStage.QiCondensation;
        var beforeCrates = state.CaptureSnapshot();
        string foundationCrates = SectLedger.GetPreparation(actor);
        check(foundationCrates.Contains(RootHint()) && foundationCrates.Contains(slagHint)
            && !rootDrops.Concat(slagDrops).Any(hint => foundationCrates.Contains(hint))
            && actor.inventory[5].stack == 1 && actor.inventory[6].stack == 1 && state.CaptureSnapshot() == beforeCrates,
            "native Foundation guidance names both carried ingredient crates without consuming either");
        actor.inventory[2].stack = FoundationPill.GreenwoodRootCost;
        check(SectLedger.GetPreparation(actor).Contains(RootHint()), "native cauldron and pill do not share the same four roots");
        actor.inventory[2].stack += 6;
        string oneMissing = SectLedger.GetPreparation(actor);
        check(!oneMissing.Contains(RootHint()) && oneMissing.Contains(slagHint),
            "native Foundation guidance omits the carried root crate when only slag is missing");
        actor.inventory[7] = new Item(slag, FoundationPill.FurnaceSlagCost);
        string funded = SectLedger.GetPreparation(actor);
        check(!funded.Contains(RootHint()) && !funded.Contains(slagHint)
            && !rootDrops.Concat(slagDrops).Any(hint => funded.Contains(hint)),
            "native Foundation guidance omits carried crate prompts when both common ingredients are funded");
        actor.inventory[8] = new Item(ModContent.ItemType<AlchemyCauldron>());
        string placed = SectLedger.GetPreparation(actor);
        check(placed.Contains(stoneName + " 7/10") && placed.Contains(stoneName + " 6/6")
            && !placed.Contains(stoneName + " 7/18"), "native carried cauldron releases both recipes from station costs");
    }

    private static void AuditPlacedAlchemyStationGuidance(Action<bool, string> check, SectLedger ledger)
    {
        int x = Main.maxTilesX / 2;
        const int y = 30;
        var original = new AuditTileSnapshot[11, 7];
        for (int dx = 0; dx < 11; dx++)
            for (int dy = 0; dy < 7; dy++)
                original[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx - 5, y + dy - 4]);

        int oldMode = Main.netMode, oldLocal = Main.myPlayer;
        Player oldPlayer = Main.player[0];
        Item oldMouse = Main.mouseItem;
        bool oldLeft = Main.mouseLeft, oldRelease = Main.mouseLeftRelease;
        bool oldShowItemText = Main.showItemText;
        int oldRecipeCount = Main.numAvailableRecipes;
        int[] oldRecipes = (int[])Main.availableRecipe.Clone();
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.mouseItem = new Item();
            Main.showItemText = false;
            var beginner = new Player { whoAmI = 0, active = true, Center = new Vector2(x * 16, y * 16) };
            Main.player[0] = beginner;
            for (int dx = -5; dx <= 5; dx++)
                for (int dy = -4; dy <= 2; dy++)
                    Main.tile[x + dx, y + dy].ClearEverything();
            for (int dx = -2; dx <= 2; dx++)
            {
                Tile ground = Main.tile[x + dx, y + 1];
                ground.HasTile = true;
                ground.TileType = TileID.Stone;
            }
            Recipe benchRecipe = Main.recipe.Take(Recipe.numRecipes).Single(recipe => !recipe.Disabled
                && recipe.createItem.type == ItemID.WorkBench && recipe.requiredTile.Count == 0 && recipe.HasIngredient(ItemID.Wood));
            var woodBenches = Main.recipe.Take(Recipe.numRecipes).Where(recipe => !recipe.Disabled
                && recipe.createItem.createTile == TileID.WorkBenches && recipe.createItem.type != ItemID.WorkBench
                && recipe.requiredTile.Count == 0 && recipe.Conditions.Count == 0 && recipe.requiredItem.Count == 1
                && recipe.acceptedGroups.Count == 0 && recipe.requiredItem[0].stack > 1
                && RecipeGroup.recipeGroups[RecipeGroupID.Wood].ValidItems.Contains(recipe.requiredItem[0].type)).ToArray();
            check(woodBenches.Length > 1, "native beginner fixture finds distinct hand-crafted wood benches");
            foreach (var variant in woodBenches)
            {
                Item wood = variant.requiredItem[0];
                beginner.inventory[0] = new Item(wood.type, wood.stack - 1);
                beginner.inventory[58] = new Item(wood.type);
                string Progress(int amount) => ledger.GetLocalization("Guidance.WorkbenchMaterials").Format(wood.Name, amount, wood.stack);
                string partial = SectLedger.GetPreparation(beginner);
                check(partial.Contains(Progress(wood.stack - 1)) && partial.Contains(variant.createItem.Name)
                    && !Progress(wood.stack - 1).Contains("Mods.XianXia."), $"native bench wood excludes cursor slot {wood.type}");
                beginner.inventory[58] = new Item();
                beginner.inventory[1] = new Item(wood.type);
                beginner.inventory[2] = new Item(ItemID.Wood);
                string ready = SectLedger.GetPreparation(beginner);
                check(ready.Contains(Progress(wood.stack)) && ready.Contains(variant.createItem.Name),
                    $"native bench guide prefers funded split stacks {wood.type}");
                Main.CraftItem(variant);
                check(Main.mouseItem.type == variant.createItem.type && beginner.inventory[0].IsAir
                    && beginner.inventory[1].IsAir && beginner.inventory[2].stack == 1,
                    $"native alternate workbench crafts from the advised wood {wood.type}");
                Main.mouseItem = new Item();
                beginner.inventory[2] = new Item();
            }
            Recipe starterPole = Main.recipe.Take(Recipe.numRecipes).Single(r => !r.Disabled
                && r.createItem.type == ItemID.WoodFishingPole && r.HasTile(TileID.WorkBenches));
            Item poleInput = starterPole.requiredItem.Single();
            string poleMaterial = starterPole.ProcessGroupsForText(poleInput.type, out string groupName) ? groupName : poleInput.Name;
            string Remaining(int amount) => ledger.GetLocalization("Guidance.PoleWoodAfterWorkbench").Format(
                poleMaterial, amount, poleInput.stack);
            beginner.inventory[0] = benchRecipe.requiredItem.Single().Clone();
            check(SectLedger.GetPreparation(beginner).Contains(Remaining(0)) && !Remaining(0).Contains("Mods.XianXia."),
                "native bench-only supply leaves zero wood for the starter pole");
            beginner.inventory[3] = new Item(ItemID.Wood, poleInput.stack - 1);
            check(SectLedger.GetPreparation(beginner).Contains(Remaining(poleInput.stack - 1)),
                "native combined workbench and pole budget shows the last missing wood");
            beginner.inventory[3].stack++;
            check(SectLedger.GetPreparation(beginner).Contains(Remaining(poleInput.stack)),
                "native combined workbench and pole budget reaches the exact requirement");
            Main.CraftItem(benchRecipe);
            check(beginner.inventory[3].stack == poleInput.stack && beginner.inventory[0].IsAir
                && !SectLedger.GetPreparation(beginner).Contains(Remaining(poleInput.stack)),
                "native bench crafting leaves the advised pole wood and cursor bench releases the reservation");
            beginner.inventory[3].TurnToAir();
            Item craftedBench = Main.mouseItem;
            string benchDisplay = Lang.GetItemNameValue(ItemID.WorkBench);
            string poleDisplay = Lang.GetItemNameValue(ItemID.WoodFishingPole);
            string talismanDisplay = Lang.GetItemNameValue(ModContent.ItemType<QiDrawingTalisman>());
            var variants = ContentSamples.ItemsByType.Values
                .Where(item => item.type > 0 && item.type < ItemID.Count && item.type != ItemID.WorkBench
                    && item.createTile == TileID.WorkBenches).ToArray();
            check(variants.Length > 1, "native ledger fixture includes multiple vanilla workbench styles");
            foreach (var sample in variants)
            {
                beginner.inventory[57] = new Item(sample.type);
                string placement = ledger.GetLocalization("Guidance.FishingPolePlaceWorkbench").Format(sample.Name, poleDisplay);
                check(SectLedger.GetPreparation(beginner).Contains(placement) && Main.mouseItem == craftedBench,
                    $"native pole guidance prioritizes carried workbench style {sample.type} over the cursor");
            }
            beginner.inventory[57] = new Item();
            string moveBenchForPole = ledger.GetLocalization("Guidance.PlaceWorkbenchFromCursor").Format(benchDisplay, poleDisplay);
            string moveBenchForTalisman = ledger.GetLocalization("Guidance.PlaceWorkbenchFromCursor").Format(benchDisplay, talismanDisplay);
            check(craftedBench.type == ItemID.WorkBench && craftedBench.stack == 1
                && SectLedger.GetPreparation(beginner).Contains(moveBenchForPole)
                && !moveBenchForPole.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
                && Main.mouseItem == craftedBench,
                "native freshly crafted workbench on the cursor is named for starter pole preparation");
            beginner.inventory[0] = new Item(ModContent.ItemType<LowGradeSpiritStone>(), QiDrawingTalisman.SpiritStoneCost);
            beginner.inventory[1] = new Item(ModContent.ItemType<SpiritGel>(), QiDrawingTalisman.SpiritGelCost);
            Main.mouseItem = new Item(variants[0].type);
            string alternateCursor = ledger.GetLocalization("Guidance.PlaceWorkbenchFromCursor").Format(Main.mouseItem.Name, talismanDisplay);
            check(SectLedger.GetPreparation(beginner).Contains(alternateCursor), "native talisman guidance names alternate cursor bench");
            Main.mouseItem = craftedBench;
            check(SectLedger.GetPreparation(beginner).Contains(moveBenchForTalisman) && Main.mouseItem == craftedBench,
                "native cursor workbench is also named when talisman ingredients are ready");
            Main.mouseLeft = Main.mouseLeftRelease = true;
            Terraria.UI.ItemSlot.LeftClick(beginner.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 2);
            string placeBench = ledger.GetLocalization("Guidance.TalismanPlaceWorkbench").Format(benchDisplay, talismanDisplay);
            check(Main.mouseItem.IsAir && beginner.inventory[2].type == ItemID.WorkBench
                && SectLedger.GetPreparation(beginner).Contains(placeBench),
                "native storing the crafted workbench changes the instruction to placement");
            WorldGen.PlaceObject(x, y, beginner.inventory[2].createTile);
            beginner.AdjTiles();
            check(SectLedger.GetPreparation(beginner).Contains(ledger.GetLocalization("Guidance.ReadyToCraftAtStation")
                .Format(benchDisplay, talismanDisplay)), "native placed workbench enables talisman preparation");
            AuditCraftedRetryToken(check, ledger, beginner);
            beginner.inventory[0].TurnToAir();
            beginner.inventory[1].TurnToAir();
            beginner.inventory[2].TurnToAir();
            string netName = Lang.GetItemNameValue(ItemID.BugNet);
            string wormName = Lang.GetNPCNameValue(NPCID.Worm);
            string moveNet = ledger.GetLocalization("Guidance.TalismanFishingNetFromCursor").Format(netName, wormName);
            string catchBait = ledger.GetLocalization("Guidance.TalismanFishingCatchBait").Format(netName, wormName);
            var netOnCursor = new Item(ItemID.BugNet);
            Main.mouseItem = netOnCursor;
            string netPreparation = SectLedger.GetPreparation(beginner);
            check(netPreparation.Contains(moveNet) && !netPreparation.Contains(catchBait)
                && !netPreparation.Contains(Lang.GetNPCNameValue(NPCID.Merchant))
                && !moveNet.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
                && Main.mouseItem == netOnCursor && Main.mouseItem.stack == 1,
                "native beginner ledger guides an untouched cursor net into the hotbar");
            beginner.inventory[1] = new Item(ItemID.Worm);
            check(!SectLedger.GetPreparation(beginner).Contains(moveNet),
                "native carried bait suppresses the cursor net hint");
            beginner.inventory[1].TurnToAir();
            Main.mouseLeft = Main.mouseLeftRelease = true;
            Terraria.UI.ItemSlot.LeftClick(beginner.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 0);
            netPreparation = SectLedger.GetPreparation(beginner);
            check(Main.mouseItem.IsAir && beginner.inventory[0].type == ItemID.BugNet
                && netPreparation.Contains(catchBait) && !netPreparation.Contains(moveNet),
                "native moving the net into the hotbar switches the ledger to catching bait");
            var baitOnCursor = new Item(ItemID.Worm) { stack = 3 };
            Main.mouseItem = baitOnCursor;
            string moveBait = ledger.GetLocalization("Guidance.TalismanFishingBaitFromCursor").Format(baitOnCursor.Name);
            string baitPreparation = SectLedger.GetPreparation(beginner);
            check(baitPreparation.Contains(moveBait) && !baitPreparation.Contains(catchBait)
                && !moveBait.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
                && Main.mouseItem == baitOnCursor && Main.mouseItem.stack == 3,
                "native cursor bait takes precedence over catching more and keeps its stack");
            beginner.inventory[2] = new Item(ItemID.Worm);
            check(!SectLedger.GetPreparation(beginner).Contains(moveBait),
                "native existing inventory bait suppresses the cursor bait hint");
            beginner.inventory[2].TurnToAir();
            Main.mouseLeft = Main.mouseLeftRelease = true;
            Terraria.UI.ItemSlot.LeftClick(beginner.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 1);
            baitPreparation = SectLedger.GetPreparation(beginner);
            check(Main.mouseItem.IsAir && beginner.inventory[1].type == ItemID.Worm && beginner.inventory[1].stack == 3
                && !baitPreparation.Contains(moveBait) && !baitPreparation.Contains(catchBait),
                "native moving bait into inventory clears the bait preparation hint");
            beginner.inventory[1].TurnToAir();
            beginner.inventory[0].TurnToAir();
            foreach (int netType in new[] { ItemID.GoldenBugNet, ItemID.FireproofBugNet })
            {
                var packedNet = new Item(netType);
                beginner.inventory[10] = packedNet;
                string packedHint = ledger.GetLocalization("Guidance.TalismanFishingNetFromInventory").Format(packedNet.Name, wormName);
                check(SectLedger.GetPreparation(beginner).Contains(packedHint) && beginner.inventory[10] == packedNet
                    && !packedHint.StartsWith("Mods.XianXia.", StringComparison.Ordinal),
                    $"native packed net guidance names catching tool {netType} outside the hotbar");
                beginner.inventory[9] = new Item(ItemID.BugNet);
                string hotbarPreparation = SectLedger.GetPreparation(beginner);
                check(hotbarPreparation.Contains(catchBait) && !hotbarPreparation.Contains(packedHint),
                    $"native ready hotbar net takes precedence over packed catching tool {netType}");
                beginner.inventory[9].TurnToAir();
                Main.mouseLeft = Main.mouseLeftRelease = true;
                Terraria.UI.ItemSlot.LeftClick(beginner.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 10);
                string upgradedName = Main.mouseItem.Name;
                string moveUpgraded = ledger.GetLocalization("Guidance.TalismanFishingNetFromCursor").Format(upgradedName, wormName);
                string catchUpgraded = ledger.GetLocalization("Guidance.TalismanFishingCatchBait").Format(upgradedName, wormName);
                check(beginner.inventory[10].IsAir && Main.mouseItem.type == netType
                    && SectLedger.GetPreparation(beginner).Contains(moveUpgraded),
                    $"native cursor guidance names catching tool {netType}");
                Main.mouseLeft = Main.mouseLeftRelease = true;
                Terraria.UI.ItemSlot.LeftClick(beginner.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 0);
                string upgradedPreparation = SectLedger.GetPreparation(beginner);
                check(Main.mouseItem.IsAir && beginner.inventory[0].type == netType
                    && upgradedPreparation.Contains(catchUpgraded) && !upgradedPreparation.Contains(moveUpgraded),
                    $"native carried guidance names catching tool {netType} after transfer");
                beginner.inventory[0].TurnToAir();
            }
            int veinCrate = ModContent.ItemType<SpiritVeinFishingCrate>();
            string veinCrateName = Lang.GetItemNameValue(veinCrate);
            string moveCrate = ledger.GetLocalization("Guidance.TalismanOpenCrateFromCursor").Format(veinCrateName);
            string openCrate = ledger.GetLocalization("Guidance.TalismanOpenCarriedCrate").Format(veinCrateName);
            var crateOnCursor = new Item(veinCrate);
            Main.mouseItem = crateOnCursor;
            string cursorPreparation = SectLedger.GetPreparation(beginner);
            check(cursorPreparation.Contains(moveCrate) && !cursorPreparation.Contains(openCrate)
                && !moveCrate.StartsWith("Mods.XianXia.", StringComparison.Ordinal) && Main.mouseItem == crateOnCursor,
                "native beginner ledger guides an untouched cursor crate into the inventory");
            Main.mouseLeft = Main.mouseLeftRelease = true;
            Terraria.UI.ItemSlot.LeftClick(beginner.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 0);
            string carriedPreparation = SectLedger.GetPreparation(beginner);
            check(Main.mouseItem.IsAir && beginner.inventory[0].type == veinCrate && beginner.inventory[0].stack == 1
                && carriedPreparation.Contains(openCrate) && !carriedPreparation.Contains(moveCrate),
                "native moving the crate into inventory switches the ledger to its opening hint");
            beginner.inventory[0].TurnToAir();
            int poleType = ItemID.WoodFishingPole;
            Recipe poleRecipe = Main.recipe.Take(Recipe.numRecipes).Single(recipe => !recipe.Disabled
                && recipe.createItem.type == poleType && recipe.HasTile(TileID.WorkBenches));
            beginner.inventory[0] = poleRecipe.requiredItem.Single().Clone();
            string bench = Lang.GetItemNameValue(ItemID.WorkBench), pole = Lang.GetItemNameValue(poleType);
            string rodBlocked = ledger.GetLocalization("Guidance.ClearCursorAtWorkbench").Format(bench, pole);
            string rodReady = ledger.GetLocalization("Guidance.ReadyToCraftAtStation").Format(bench, pole);
            var blocker = new Item(ItemID.StoneBlock);
            Main.mouseItem = blocker;
            check(SectLedger.GetPreparation(beginner).Contains(rodBlocked) && Main.mouseItem == blocker,
                "native starter rod prompt names the occupied cursor without moving its item");
            Main.mouseItem = new Item();
            Recipe.FindRecipes();
            check(SectLedger.GetPreparation(beginner).Contains(rodReady)
                && Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(poleRecipe.RecipeIndex),
                "native starter rod prompt becomes ready after clearing the cursor at the placed workbench");
            Main.CraftItem(poleRecipe);
            string rodTransfer = ledger.GetLocalization("Guidance.TalismanFishingPoleFromCursor").Format(Main.mouseItem.Name);
            check(Main.mouseItem.type == poleType && beginner.inventory[0].IsAir
                && !rodTransfer.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
                && SectLedger.GetPreparation(beginner).Contains(rodTransfer),
                "native freshly crafted rod displays the localized transfer prompt");
            Main.mouseLeft = Main.mouseLeftRelease = true;
            Terraria.UI.ItemSlot.LeftClick(beginner.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 0);
            check(Main.mouseItem.IsAir && beginner.inventory[0].type == poleType && !SectLedger.GetPreparation(beginner).Contains(rodTransfer),
                "native transferring the rod to the hotbar ends the cursor prompt");
            var sparePole = new Item(ItemID.ReinforcedFishingPole);
            beginner.inventory[10] = sparePole;
            string packedRod = ledger.GetLocalization("Guidance.TalismanFishingPoleFromInventory").Format(sparePole.Name);
            check(!SectLedger.GetPreparation(beginner).Contains(packedRod),
                "native a hotbar rod takes precedence over an additional rod in the backpack");
            beginner.inventory[0].TurnToAir();
            check(SectLedger.GetPreparation(beginner).Contains(packedRod) && beginner.inventory[10] == sparePole
                && !packedRod.StartsWith("Mods.XianXia.", StringComparison.Ordinal),
                "native the remaining backpack rod is named without moving it");
            Main.mouseLeft = Main.mouseLeftRelease = true;
            Terraria.UI.ItemSlot.LeftClick(beginner.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 10);
            check(beginner.inventory[10].IsAir && Main.mouseItem.type == ItemID.ReinforcedFishingPole
                && SectLedger.GetPreparation(beginner).Contains(ledger.GetLocalization("Guidance.TalismanFishingPoleFromCursor").Format(sparePole.Name)),
                "native lifting the backpack rod changes the guide to its cursor placement step");
            Main.mouseLeft = Main.mouseLeftRelease = true;
            Terraria.UI.ItemSlot.LeftClick(beginner.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 9);
            check(Main.mouseItem.IsAir && beginner.inventory[9].type == ItemID.ReinforcedFishingPole
                && !SectLedger.GetPreparation(beginner).Contains(packedRod),
                "native placing the rod in the last hotbar slot clears the backpack prompt");
            beginner.inventory[9].TurnToAir();
            beginner.inventory[0] = new Item(ModContent.ItemType<LowGradeSpiritStone>(), QiDrawingTalisman.SpiritStoneCost);
            beginner.inventory[1] = new Item(ModContent.ItemType<SpiritGel>(), QiDrawingTalisman.SpiritGelCost);
            int talisman = ModContent.ItemType<QiDrawingTalisman>();
            string benchName = Lang.GetItemNameValue(ItemID.WorkBench), talismanName = Lang.GetItemNameValue(talisman);
            string clearWorkbenchCursor = ledger.GetLocalization("Guidance.ClearCursorAtWorkbench").Format(benchName, talismanName);
            string readyAtWorkbench = ledger.GetLocalization("Guidance.ReadyToCraftAtStation").Format(benchName, talismanName);
            foreach (int materialSlot in new[] { 0, 1 })
            {
                Item material = beginner.inventory[materialSlot];
                int materialType = material.type;
                int count = material.stack;
                Main.mouseItem = material;
                beginner.inventory[materialSlot] = new Item();
                string moveMaterial = ledger.GetLocalization("Guidance.TalismanMaterialFromCursor").Format(material.Name);
                string pending = SectLedger.GetPreparation(beginner);
                check(pending.Contains(moveMaterial) && !pending.Contains(readyAtWorkbench)
                    && !moveMaterial.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
                    && Main.mouseItem == material && Main.mouseItem.stack == count,
                    "native starter ledger guides a missing talisman ingredient into inventory without moving it");
                Main.mouseLeft = Main.mouseLeftRelease = true;
                Terraria.UI.ItemSlot.LeftClick(beginner.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, materialSlot);
                string stocked = SectLedger.GetPreparation(beginner);
                check(Main.mouseItem.IsAir && beginner.inventory[materialSlot].type == materialType
                    && beginner.inventory[materialSlot].stack == count
                    && stocked.Contains(readyAtWorkbench) && !stocked.Contains(moveMaterial),
                    "native storing the talisman ingredient enables the workbench guidance");
            }
            bool TalismanIsListed()
            {
                Recipe.FindRecipes();
                return Main.availableRecipe.Take(Main.numAvailableRecipes).Any(index => Main.recipe[index].createItem.type == talisman);
            }
            var cursor = new Item(ItemID.StoneBlock);
            Main.mouseItem = cursor;
            string blocked = SectLedger.GetPreparation(beginner);
            check(beginner.adjTile[TileID.WorkBenches] && blocked.Contains(clearWorkbenchCursor) && !blocked.Contains(readyAtWorkbench)
                && !clearWorkbenchCursor.StartsWith("Mods.XianXia.", StringComparison.Ordinal) && Main.mouseItem == cursor,
                "native occupied cursor produces a localized clearing hint at a placed workbench without moving the item");
            check(TalismanIsListed(), "native talisman remains listed while the ledger explains how to free its output slot");
            Main.mouseItem = new Item();
            string readyToCraftTalisman = SectLedger.GetPreparation(beginner);
            check(TalismanIsListed() && readyToCraftTalisman.Contains(readyAtWorkbench) && !readyToCraftTalisman.Contains(clearWorkbenchCursor),
                "native clearing the cursor keeps the talisman listed and restores the ready hint");
            Main.CraftItem(Main.recipe.Take(Recipe.numRecipes).Single(recipe => !recipe.Disabled && recipe.createItem.type == talisman));
            Item craftedTalisman = Main.mouseItem;
            string fromCursor = ledger.GetLocalization("Guidance.MoveBreakthroughItemFromCursor").Format(talismanName);
            string afterCrafting = SectLedger.GetPreparation(beginner);
            check(craftedTalisman.type == talisman && craftedTalisman.stack == 1 && beginner.inventory[0].IsAir
                && beginner.inventory[1].IsAir && afterCrafting.Contains(fromCursor)
                && !fromCursor.StartsWith("Mods.XianXia.", StringComparison.Ordinal) && !afterCrafting.Contains(clearWorkbenchCursor)
                && afterCrafting == SectLedger.GetPreparation(beginner) && Main.mouseItem == craftedTalisman,
                "native just-crafted talisman on the cursor takes priority over replenishing spent ingredients");
            Main.mouseLeft = Main.mouseLeftRelease = true;
            Terraria.UI.ItemSlot.LeftClick(beginner.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 0);
            string inHotbar = SectLedger.GetPreparation(beginner);
            check(Main.mouseItem.IsAir && beginner.inventory[0].type == talisman
                && inHotbar.Contains(ledger.GetLocalization("Guidance.UseCarriedTalisman").Format(talismanName)) && !inHotbar.Contains(fromCursor),
                "native moving a crafted talisman into the hotbar switches the ledger to its carried-item hint");
            int coreType = ModContent.ItemType<LowGradeSpiritCore>();
            foreach (var (stage, station, width, height, pill, rootCost, stoneCost, slagCost, useCore) in new[]
            {
                (CultivationStage.QiAwakening, ModContent.ItemType<EarthClayFurnace>(), 3, 3, ModContent.ItemType<QiCondensingPill>(),
                    QiCondensingPill.GreenwoodRootCost, QiCondensingPill.SpiritStoneCost, 0, false),
                (CultivationStage.QiCondensation, ModContent.ItemType<AlchemyCauldron>(), 2, 2, ModContent.ItemType<FoundationPill>(),
                    FoundationPill.GreenwoodRootCost, FoundationPill.SpiritStoneCost, FoundationPill.FurnaceSlagCost, false),
                (CultivationStage.QiCondensation, ModContent.ItemType<AlchemyCauldron>(), 2, 2, ModContent.ItemType<FoundationPill>(),
                    FoundationPill.GreenwoodRootCost, FoundationPill.CoreRecipeStoneCost, FoundationPill.FurnaceSlagCost, true)
            })
            {
                var actor = new Player { whoAmI = 0, active = true, Center = new Vector2(x * 16, y * 16) };
                Main.player[0] = actor;
                for (int dx = -5; dx <= 5; dx++)
                    for (int dy = -4; dy <= 2; dy++)
                        Main.tile[x + dx, y + dy].ClearEverything();
                for (int dx = -2; dx <= 2; dx++)
                {
                    Tile ground = Main.tile[x + dx, y + 1];
                    ground.HasTile = true;
                    ground.TileType = TileID.Stone;
                }

                var state = actor.GetModPlayer<XianXiaPlayer>();
                state.cultivationStage = stage;
                int tileType = new Item(station).createTile;
                actor.AdjTiles();
                string before = SectLedger.GetPreparation(actor);
                check(!actor.adjTile[tileType], "native cleared site has no relevant alchemy station");
                Recipe build = Main.recipe.Take(Recipe.numRecipes).Single(r => !r.Disabled
                    && r.createItem.type == station && r.HasTile(TileID.WorkBenches));
                Main.mouseItem = new Item();
                for (int i = 0; i < build.requiredItem.Count; i++)
                {
                    Item input = build.requiredItem[i];
                    actor.inventory[i] = input.type == ItemID.Wood ? new Item(ItemID.BorealWood, input.stack) : input.Clone();
                }
                if (build.HasIngredient(ItemID.Bottle))
                {
                    int bottleSlot = Array.FindIndex(actor.inventory, item => item.type == ItemID.Bottle);
                    actor.inventory[bottleSlot].TurnToAir();
                    Recipe Smelt(int output, int input) => Main.recipe.Take(Recipe.numRecipes).First(r =>
                        !r.Disabled && r.createItem.type == output && r.HasTile(TileID.Furnaces)
                        && r.requiredItem.Count == 1 && r.HasIngredient(input) && r.Conditions.Count == 0);
                    Recipe glass = Smelt(ItemID.Glass, ItemID.SandBlock);
                    Recipe bottles = Smelt(ItemID.Bottle, ItemID.Glass);
                    string Step(Recipe r)
                    {
                        Item input = r.requiredItem.Single();
                        string material = r.ProcessGroupsForText(input.type, out string group) ? group : input.Name;
                        return ledger.GetLocalization("Guidance.SmeltForAlchemy").Format(Lang.GetItemNameValue(ItemID.Furnace),
                            $"{material} ×{input.stack}", r.createItem.Name, r.createItem.stack);
                    }
                    string sandStep = Step(glass), bottleStep = Step(bottles);
                    check(before.Contains(sandStep + "\n" + bottleStep) && !sandStep.Contains("Mods.XianXia."),
                        "native cauldron guidance explains both furnace batches in order");
                    Recipe furnace = Main.recipe.Take(Recipe.numRecipes).First(r => !r.Disabled
                        && r.createItem.type == ItemID.Furnace && r.HasTile(TileID.WorkBenches) && r.Conditions.Count == 0);
                    string furnaceName = furnace.createItem.Name;
                    string readyFurnace = ledger.GetLocalization("Guidance.ReadyToCraftAtStation").Format(benchDisplay, furnaceName);
                    string cursorFurnace = ledger.GetLocalization("Guidance.PlaceWorkbenchFromCursor").Format(furnaceName, glass.createItem.Name);
                    string placeFurnace = ledger.GetLocalization("Guidance.PlaceCarriedRouteFurnace").Format(furnaceName, glass.createItem.Name);
                    WorldGen.PlaceObject(x, y, TileID.WorkBenches);
                    actor.AdjTiles();
                    for (int i = 0; i < furnace.requiredItem.Count; i++)
                        actor.inventory[20 + i] = furnace.requiredItem[i].Clone();
                    actor.inventory[20].stack--;
                    check(!SectLedger.GetPreparation(actor).Contains(readyFurnace),
                        "native furnace preparation waits for the last ingredient");
                    actor.inventory[20].stack++;
                    Recipe.FindRecipes();
                    check(Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(furnace.RecipeIndex)
                        && SectLedger.GetPreparation(actor).Contains(readyFurnace),
                        "native furnace readiness matches the registered workbench recipe");
                    Main.CraftItem(furnace);
                    check(Main.mouseItem.type == ItemID.Furnace && SectLedger.GetPreparation(actor).Contains(cursorFurnace)
                        && actor.inventory.Skip(20).Take(furnace.requiredItem.Count).All(item => item.IsAir),
                        "native crafted furnace on cursor replaces raw material guidance");
                    actor.inventory[9] = Main.mouseItem;
                    Main.mouseItem = new Item();
                    check(SectLedger.GetPreparation(actor).Contains(placeFurnace),
                        "native carried furnace prompts placement for glass");
                    actor.inventory[7] = new Item(ItemID.Glass);
                    check(SectLedger.GetPreparation(actor).Contains(ledger.GetLocalization("Guidance.PlaceCarriedRouteFurnace")
                        .Format(furnaceName, bottles.createItem.Name)), "native carried glass moves furnace target to bottles");
                    actor.inventory[7].TurnToAir();
                    for (int dx = -1; dx <= 1; dx++) Main.tile[x + dx, y].ClearEverything();
                    WorldGen.PlaceObject(x, y, actor.inventory[9].createTile);
                    actor.AdjTiles();
                    check(actor.adjTile[TileID.Furnaces] && !SectLedger.GetPreparation(actor).Contains(placeFurnace),
                        "native nearby furnace suppresses redundant placement");
                    actor.inventory[9].TurnToAir();
                    actor.inventory[bottleSlot] = glass.requiredItem.Single().Clone();
                    foreach (Recipe batch in new[] { glass, bottles })
                    {
                        Recipe.FindRecipes();
                        check(Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(batch.RecipeIndex),
                            $"native furnace lists advised alchemy input {batch.createItem.type}");
                        Main.CraftItem(batch);
                        string result = SectLedger.GetPreparation(actor);
                        check(Main.mouseItem.type == batch.createItem.type && Main.mouseItem.stack == batch.createItem.stack
                            && !result.Contains(sandStep) && result.Contains(bottleStep) == (batch == glass),
                            $"native smelting advances cursor guidance for {batch.createItem.type}");
                        actor.inventory[bottleSlot] = Main.mouseItem;
                        Main.mouseItem = new Item();
                        string stored = SectLedger.GetPreparation(actor);
                        check(!stored.Contains(sandStep) && stored.Contains(bottleStep) == (batch == glass),
                            $"native stored furnace output skips completed step {batch.createItem.type}");
                    }
                    for (int dx = -2; dx <= 2; dx++)
                        for (int dy = -1; dy <= 0; dy++) Main.tile[x + dx, y + dy].ClearEverything();
                    actor.AdjTiles();
                    actor.inventory[8] = new Item(ItemID.Bottle, actor.inventory[bottleSlot].stack - 1);
                    actor.inventory[bottleSlot].stack = 1;
                }
                string BenchHint(string key) => ledger.GetLocalization("Guidance." + key).Format(benchDisplay, build.createItem.Name);
                check(SectLedger.GetPreparation(actor).Contains(BenchHint("TalismanNeedsWorkbench")),
                    "native funded alchemy station needs a workbench before placement");
                actor.inventory[9] = new Item(ItemID.WorkBench);
                check(SectLedger.GetPreparation(actor).Contains(BenchHint("TalismanPlaceWorkbench")),
                    "native alchemy station points to the carried workbench");
                actor.inventory[9].TurnToAir();
                WorldGen.PlaceObject(x, y, TileID.WorkBenches);
                actor.AdjTiles();
                Main.mouseItem = actor.inventory[0].Clone();
                actor.inventory[0].TurnToAir();
                string transfer = ledger.GetLocalization("Guidance.RecipeIngredientFromCursor").Format(Main.mouseItem.Name, build.createItem.Name);
                check(SectLedger.GetPreparation(actor).Contains(transfer), "native cursor completes the station recipe");
                actor.inventory[1].stack--;
                check(!SectLedger.GetPreparation(actor).Contains(transfer), "native second station deficit suppresses transfer");
                actor.inventory[1].stack++;
                actor.inventory[0] = Main.mouseItem;
                Main.mouseItem = new Item(ItemID.StoneBlock);
                check(SectLedger.GetPreparation(actor).Contains(BenchHint("ClearCursorAtWorkbench")),
                    "native funded station needs a free cursor at the workbench");
                Main.mouseItem = new Item();
                Recipe.FindRecipes();
                check(Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(build.RecipeIndex)
                    && SectLedger.GetPreparation(actor).Contains(BenchHint("ReadyToCraftAtStation")),
                    "native station guidance agrees with available workbench recipe");
                Main.CraftItem(build);
                var stationOnCursor = Main.mouseItem;
                check(stationOnCursor.type == station && actor.inventory.Take(build.requiredItem.Count).All(i => i.IsAir),
                    "native workbench creates the advised alchemy station and spends exact inputs");
                for (int dx = -1; dx <= 1; dx++) Main.tile[x + dx, y].ClearEverything();
                actor.AdjTiles();
                string moveStation = ledger.GetLocalization("Guidance.PlaceAlchemyStationFromCursor").Format(stationOnCursor.Name);
                string placeStation = ledger.GetLocalization("Guidance.PlaceCarriedAlchemyStation").Format(stationOnCursor.Name);
                string cursorStationPreparation = SectLedger.GetPreparation(actor);
                check(!before.Contains(moveStation) && cursorStationPreparation.Contains(moveStation)
                    && !cursorStationPreparation.Contains(placeStation) && !moveStation.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
                    && Main.mouseItem == stationOnCursor && Main.mouseItem.stack == 1,
                    "native missing alchemy station uses the local cursor placement hint without moving the station");
                Main.mouseLeft = Main.mouseLeftRelease = true;
                Terraria.UI.ItemSlot.LeftClick(actor.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 0);
                string storedStationPreparation = SectLedger.GetPreparation(actor);
                check(Main.mouseItem.IsAir && actor.inventory[0].type == station
                    && storedStationPreparation.Contains(placeStation) && !storedStationPreparation.Contains(moveStation),
                    "native moving the alchemy station to the hotbar switches to placement guidance");
                WorldGen.PlaceObject(x, y, actor.inventory[0].createTile);
                actor.inventory[0].TurnToAir();
                actor.AdjTiles();
                string nearby = ledger.GetLocalization("Guidance.NearbyAlchemyStation").Format(Lang.GetItemNameValue(station));
                check(actor.adjTile[tileType] && SectLedger.GetPreparation(actor).Contains(nearby),
                    "native placed alchemy station activates nearby guidance through the engine scan");
                actor.inventory[10] = new Item(ModContent.ItemType<GreenwoodRoot>(), rootCost);
                actor.inventory[11] = new Item(ModContent.ItemType<LowGradeSpiritStone>(), stoneCost);
                if (slagCost > 0)
                    actor.inventory[12] = new Item(ModContent.ItemType<FurnaceSlagIron>(), slagCost);
                if (useCore)
                    actor.inventory[13] = new Item(coreType);
                Main.mouseItem = new Item(ItemID.StoneBlock);
                Recipe.FindRecipes();
                string clearCursor = ledger.GetLocalization("Guidance.ClearCursorAtAlchemyStation").Format(Lang.GetItemNameValue(station));
                check(!Main.availableRecipe.Take(Main.numAvailableRecipes).Any(index => Main.recipe[index].createItem.type == pill)
                    && SectLedger.GetPreparation(actor).Contains(clearCursor) && !SectLedger.GetPreparation(actor).Contains(nearby),
                    "native occupied cursor hides the stocked pill recipe and the ledger names the actual clearing step");
                Main.mouseItem = new Item();
                string ready = ledger.GetLocalization("Guidance.ReadyToCraftAtStation").Format(Lang.GetItemNameValue(station), Lang.GetItemNameValue(pill));
                bool RecipeIsListed()
                {
                    Recipe.FindRecipes();
                    return Main.availableRecipe.Take(Main.numAvailableRecipes).Any(index => Main.recipe[index].createItem.type == pill);
                }
                check(RecipeIsListed() && SectLedger.GetPreparation(actor).Contains(ready),
                    "native clearing the cursor with exact ingredients shows readiness and lists the pill recipe");
                actor.inventory[11].stack--;
                check(!RecipeIsListed() && SectLedger.GetPreparation(actor).Contains(nearby)
                    && !SectLedger.GetPreparation(actor).Contains(ready),
                    "native one missing spirit stone removes both the recipe and the ready hint");
                var occupiedCursor = new Item(ItemID.StoneBlock);
                Main.mouseItem = occupiedCursor;
                string missingWithCursor = SectLedger.GetPreparation(actor);
                check(missingWithCursor.Contains(nearby) && !missingWithCursor.Contains(clearCursor)
                    && !missingWithCursor.Contains(ready) && Main.mouseItem == occupiedCursor
                    && actor.inventory[11].stack == stoneCost - 1,
                    "native an occupied cursor does not mask a one-stone shortfall for the pill");
                var lastStone = new Item(ModContent.ItemType<LowGradeSpiritStone>());
                Main.mouseItem = lastStone;
                string moveStone = ledger.GetLocalization("Guidance.RecipeIngredientFromCursor").Format(lastStone.Name, Lang.GetItemNameValue(pill));
                check(SectLedger.GetPreparation(actor).Contains(moveStone) && Main.mouseItem == lastStone
                    && actor.inventory[11].stack == stoneCost - 1 && !moveStone.StartsWith("Mods.XianXia.", StringComparison.Ordinal),
                    "native the missing stone on the cursor gets a specific inventory transfer hint");
                actor.inventory[10].stack--;
                check(!SectLedger.GetPreparation(actor).Contains(moveStone),
                    "native the cursor transfer hint requires the ingredient to finish a registered recipe");
                actor.inventory[10].stack = rootCost;
                Main.mouseLeft = Main.mouseLeftRelease = true;
                Terraria.UI.ItemSlot.LeftClick(actor.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 11);
                check(Main.mouseItem.IsAir && actor.inventory[11].stack == stoneCost && RecipeIsListed()
                    && SectLedger.GetPreparation(actor).Contains(ready) && !SectLedger.GetPreparation(actor).Contains(moveStone),
                    "native storing the missing stone makes the pill craftable and clears the transfer hint");
                if (useCore)
                {
                    string useCoreHint = ledger.GetLocalization("Guidance.FoundationReadyWithCore").Format(Lang.GetItemNameValue(coreType));
                    string keepCoreHint = ledger.GetLocalization("Guidance.FoundationReadyKeepCore").Format(
                        FoundationPill.SpiritStoneCost, Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritStone>()), Lang.GetItemNameValue(coreType));
                    check(SectLedger.GetPreparation(actor).Contains(useCoreHint)
                        && !SectLedger.GetPreparation(actor).Contains(keepCoreHint),
                        "native Foundation guide identifies the core-spending recipe when it alone is available");
                    actor.inventory[11].stack = FoundationPill.SpiritStoneCost;
                    check(RecipeIsListed() && Main.availableRecipe.Take(Main.numAvailableRecipes).Count(index => Main.recipe[index].createItem.type == pill) == 2
                        && SectLedger.GetPreparation(actor).Contains(keepCoreHint)
                        && !SectLedger.GetPreparation(actor).Contains(useCoreHint) && actor.inventory[13].stack == 1,
                        "native Foundation guide shows how to keep the core when both recipes are available");
                    Main.mouseItem = new Item(ItemID.StoneBlock);
                    check(!SectLedger.GetPreparation(actor).Contains(keepCoreHint) && !SectLedger.GetPreparation(actor).Contains(useCoreHint),
                        "native occupied cursor suppresses both Foundation recipe choice hints");
                    Main.mouseItem = new Item();
                    actor.inventory[11].stack = stoneCost;
                    actor.inventory[13].TurnToAir();
                    check(!RecipeIsListed() && !SectLedger.GetPreparation(actor).Contains(ready),
                        "native alternative stone count without a Spirit Core does not qualify for readiness");
                    actor.inventory[13] = new Item(coreType);
                    check(RecipeIsListed() && SectLedger.GetPreparation(actor).Contains(ready)
                        && Main.availableRecipe.Take(Main.numAvailableRecipes).Select(index => Main.recipe[index])
                            .Single(recipe => recipe.createItem.type == pill).HasIngredient(coreType),
                        "native Spirit Core identifies the only available Foundation Pill recipe at the lower stone cost");
                }
                string pillName = Lang.GetItemNameValue(pill);
                string use = ledger.GetLocalization("Guidance.CarriedBreakthroughItem").Format(pillName);
                string movePill = ledger.GetLocalization("Guidance.MoveBreakthroughItemFromCursor").Format(pillName);
                int pillSlot = CraftProgressionAuditItem(check, actor, pill, output =>
                {
                    string preparation = SectLedger.GetPreparation(actor);
                    check(output.type == pill && output.stack == 1 && output.GetGlobalItem<PillQualitySystem>().Crafted
                        && preparation.Contains(movePill) && !movePill.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
                        && !preparation.Contains(clearCursor) && !preparation.Contains(use)
                        && Main.mouseItem == output && state.cultivationStage == stage,
                        "native crafted breakthrough pill on the cursor gets the transfer hint without changing the pill or realm");
                });
                string crafted = SectLedger.GetPreparation(actor);
                check(crafted.Contains(use) && !crafted.Contains(nearby) && !crafted.Contains(movePill)
                    && actor.inventory.Skip(10).Take(4).All(item => item.IsAir)
                    && actor.inventory[pillSlot].GetGlobalItem<PillQualitySystem>().Crafted,
                    "native crafting consumes the displayed materials and switches the ledger to the crafted pill: " + (useCore ? "Spirit Core" : "standard"));
                Item craftedPill = actor.inventory[pillSlot];
                actor.inventory[pillSlot] = new Item();
                for (int dx = 0; dx < width; dx++)
                    for (int dy = 0; dy < height; dy++)
                        Main.tile[x + dx, y - dy].ClearEverything();
                actor.AdjTiles();
                if (build.HasIngredient(ItemID.Bottle))
                {
                    check(actor.inventory[8].type == ItemID.Bottle && actor.inventory[8].stack == 1
                        && !SectLedger.GetPreparation(actor).Contains(ledger.GetLocalization("Guidance.SmeltForAlchemy")
                            .Format(Lang.GetItemNameValue(ItemID.Furnace), $"{Lang.GetItemNameValue(ItemID.Glass)} ×1",
                                Lang.GetItemNameValue(ItemID.Bottle), 2)),
                        "native spare bottle skips smelting when the cauldron is removed");
                    actor.inventory[8].TurnToAir();
                }
                check(!actor.adjTile[tileType] && SectLedger.GetPreparation(actor) == before,
                    "native removing the station restores crafting preparation after the engine scan");
                actor.inventory[pillSlot] = craftedPill;
                actor.selectedItem = pillSlot;
                var target = stage + 1;
                if (target == CultivationStage.Foundation)
                {
                    const string trial = "tribulation_cloud_avatar";
                    bool trialWasCleared = DownedBossSystem.DownedBosses.Remove(trial);
                    try
                    {
                        var beforeRejection = state.CaptureSnapshot();
                        check(!CombinedHooks.CanUseItem(actor, craftedPill)
                            && state.CaptureSnapshot() == beforeRejection && craftedPill.stack == 1,
                            "native crafted Foundation Pill cannot be used before the cloud avatar trial");
                    }
                    finally
                    {
                        if (trialWasCleared)
                            DownedBossSystem.DownedBosses.Add(trial);
                    }
                }
                check(CombinedHooks.CanUseItem(actor, craftedPill) && ItemLoader.UseItem(craftedPill, actor) is true
                    && state.cultivationStage == target,
                    "native item hook advances cultivation with the same pill produced at the placed station");
                if (target == CultivationStage.Foundation)
                    check(state.tribulationTimer > 0 && SectLedger.GetNextGuidance(actor).Contains(ledger.GetLocalization("Guidance.ActiveTribulation").Value)
                        && CultivationStatusText.Summary(state).Contains(Language.GetTextValue("Mods.XianXia.CultivationStatus.TrialKinds.Minor")),
                        "native Foundation breakthrough immediately changes the ledger to the active tribulation");
                craftedPill.TurnToAir();
            }
            AuditBreakthroughBagGuidance(check, ledger);
        }
        finally
        {
            for (int dx = 0; dx < 11; dx++)
                for (int dy = 0; dy < 7; dy++)
                    original[dx, dy].Restore(Main.tile[x + dx - 5, y + dy - 4]);
            Main.player[0] = oldPlayer;
            Main.myPlayer = oldLocal;
            Main.netMode = oldMode;
            Main.mouseItem = oldMouse;
            Main.mouseLeft = oldLeft;
            Main.mouseLeftRelease = oldRelease;
            Main.showItemText = oldShowItemText;
            Main.numAvailableRecipes = oldRecipeCount;
            Array.Copy(oldRecipes, Main.availableRecipe, oldRecipes.Length);
        }
    }

    private static void AuditCraftedRetryToken(Action<bool, string> check, SectLedger ledger, Player beginner)
    {
        var actor = new Player { whoAmI = beginner.whoAmI, active = true, Center = beginner.Center };
        var state = actor.GetModPlayer<XianXiaPlayer>();
        state.cultivationStage = CultivationStage.Foundation;
        int tokenType = ModContent.ItemType<TribulationTrainingToken>();
        Recipe recipe = Main.recipe.Take(Recipe.numRecipes)
            .Single(entry => !entry.Disabled && entry.createItem.type == tokenType);
        Item stones = recipe.requiredItem.Single(item => item.type == ModContent.ItemType<LowGradeSpiritStone>());
        Item gel = recipe.requiredItem.Single(item => item.type == ModContent.ItemType<SpiritGel>());
        actor.inventory[0] = new Item(stones.type, stones.stack - 1);
        actor.inventory[1] = new Item(stones.type);
        actor.inventory[2] = new Item(gel.type, gel.stack + 1);
        Main.player[0] = actor;
        try
        {
            bool RecipeIsAvailable()
            {
                Recipe.FindRecipes();
                return Main.availableRecipe.Take(Main.numAvailableRecipes)
                    .Any(index => Main.recipe[index].createItem.type == tokenType);
            }
            check(!RecipeIsAvailable(), "native retry token recipe is absent with enough materials but no station adjacency");
            actor.AdjTiles();
            actor.inventory[1].TurnToAir();
            check(actor.adjTile[TileID.WorkBenches] && !RecipeIsAvailable(),
                "native adjacent workbench rejects the retry recipe when short by one stone");
            actor.inventory[1] = new Item(stones.type);
            string name = Lang.GetItemNameValue(tokenType);
            string cursor = ledger.GetLocalization("Guidance.RetryWithCursorToken").Format(name);
            string carried = ledger.GetLocalization("Guidance.RetryWithCarriedToken").Format(name);
            int slot = CraftProgressionAuditItem(check, actor, tokenType, output =>
                check(output.type == tokenType && SectLedger.GetPreparation(actor).Contains(cursor),
                    "native crafted retry token reaches the cursor and updates the ledger"));
            var token = actor.inventory[slot];
            check(actor.inventory[0].type == tokenType && actor.inventory[1].IsAir
                && actor.inventory[2].stack == 1 && SectLedger.GetPreparation(actor).Contains(carried),
                "native retry crafting deducts the split stone stacks, leaves surplus gel and recognizes the stowed token");
            actor.selectedItem = slot;
            check(token.ModItem.CanUseItem(actor) && token.ModItem.UseItem(actor) == true
                && state.tribulationTimer > 0 && state.cultivationStage == CultivationStage.Foundation
                && !token.consumable && token.stack == 1,
                "native exact crafted token starts the Foundation retry and remains reusable");
        }
        finally { Main.player[0] = beginner; }
    }

    private static void AuditBreakthroughBagGuidance(Action<bool, string> check, SectLedger ledger)
    {
        Main.mouseItem = new Item();
        foreach (var (stage, material, bag) in new[]
        {
            (CultivationStage.Foundation, ModContent.ItemType<StarEclipseCrystal>(), ModContent.ItemType<AbyssalStarWombBag>()),
            (CultivationStage.NascentSoul, ModContent.ItemType<HeavenDaoFragment>(), ModContent.ItemType<BrokenHeavenInspectorBag>()),
            (CultivationStage.SpiritSevering, ModContent.ItemType<Moonbone>(), ModContent.ItemType<MoonboneImmortalBag>()),
            (CultivationStage.Tribulation, ModContent.ItemType<DaoSeveringDust>(), ModContent.ItemType<OldHeavenDaoCoreBag>())
        })
        {
            var actor = new Player { name = "Guided from " + stage, whoAmI = 0, active = true, statLife = 100,
                Center = new Vector2(Main.maxTilesX * 8, 480) };
            Main.player[0] = actor;
            var state = actor.GetModPlayer<XianXiaPlayer>();
            state.cultivationStage = stage;
            var before = state.CaptureSnapshot();
            string materialName = Lang.GetItemNameValue(material), bagName = Lang.GetItemNameValue(bag);
            string move = ledger.GetLocalization("Guidance.BreakthroughBagFromCursor").Format(bagName, materialName);
            string open = Language.GetTextValue("Mods.XianXia.ClassPaths.BossMaterialCarriedBag", materialName, bagName);
            actor.inventory[0] = new Item(ModContent.ItemType<SpiritVeinWyrmBag>());
            check(!SectLedger.GetPreparation(actor).Contains(open) && !SectLedger.GetPreparation(actor).Contains(move),
                "native unrelated boss bag does not produce breakthrough guidance");
            Main.mouseItem = new Item(bag);
            string held = SectLedger.GetPreparation(actor);
            check(held.Contains(move) && !held.Contains(open) && Main.mouseItem.stack == 1
                && !move.StartsWith("Mods.XianXia.", StringComparison.Ordinal),
                "native bag on the cursor is named for the next breakthrough material");
            Main.mouseLeft = Main.mouseLeftRelease = true;
            Terraria.UI.ItemSlot.LeftClick(actor.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 1);
            string stored = SectLedger.GetPreparation(actor);
            check(stored.Contains(open) && !stored.Contains(move) && Main.mouseItem.IsAir
                && actor.inventory[1].type == bag && actor.inventory[1].stack == 1 && state.CaptureSnapshot() == before,
                "native putting the boss bag in inventory changes the guide to opening it");
            OpenGuidedBreakthroughBag(check, actor, material);
            int spareSlot = Array.FindIndex(actor.inventory, 0, 58, item => item.IsAir);
            check(spareSlot >= 0 && actor.inventory.Take(58).Any(item => item.type == material && item.stack > 0),
                "native bag reward remains in its actual inventory slot before adding a spare bag");
            actor.inventory[spareSlot] = new Item(bag);
            string acquired = SectLedger.GetPreparation(actor);
            string use = ledger.GetLocalization("Guidance.CarriedBreakthroughItem").Format(materialName);
            check(acquired.Contains(use) && !acquired.Contains(open) && !acquired.Contains(move)
                && actor.inventory[spareSlot].stack == 1 && state.CaptureSnapshot() == before,
                "native receiving the actual drop switches to breakthrough item guidance and leaves a spare bag untouched");
            var previousShots = Main.projectile.Where(shot => shot.active).ToArray();
            UseGuidedBreakthroughReward(check, actor, material, stage, ledger);
            check(Main.projectile.Where(shot => shot.active).SequenceEqual(previousShots),
                "native guided trial restores the active projectile pool for later audits");
        }
    }

    private static void UseGuidedBreakthroughReward(Action<bool, string> check, Player actor, int material,
        CultivationStage stage, SectLedger ledger)
    {
        var target = (CultivationStage)((int)stage + 1);
        var cultivation = actor.GetModPlayer<XianXiaPlayer>();
        var world = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        var inputs = (Main.gameMenu, Main.playerInventory, Player.tileTargetX, Player.tileTargetY);
        var random = Main.rand;
        var projectileSlots = (Projectile[])Main.projectile.Clone();
        string boss = CultivationRules.GetRequiredBoss(target);
        bool wasDowned = DownedBossSystem.DownedBosses.Contains(boss);
        int materialSlot = Array.FindIndex(actor.inventory, 0, 58, item => item.type == material && item.stack > 0);
        (actor.inventory[0], actor.inventory[materialSlot]) = (actor.inventory[materialSlot], actor.inventory[0]);
        actor.selectedItem = 0;
        var obtained = actor.inventory[0];
        int startingStack = obtained.stack;
        using var audio = MuteAuditItemInstruments();
        try
        {
            Main.gameMenu = Main.playerInventory = false;
            Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
            DownedBossSystem.DownedBosses.Remove(boss);
            cultivation.ApplySnapshot(cultivation.CaptureSnapshot() with { ClearedStages = (ushort)(1 << (int)stage) });
            var blockedState = cultivation.CaptureSnapshot();
            void UseHeldReward()
            {
                actor.itemAnimation = actor.itemTime = 0;
                actor.controlUseItem = actor.releaseUseItem = true;
                actor.ItemCheck();
                actor.controlUseItem = false;
            }
            string required = BreakthroughFailureText.Format(target, "BreakthroughRequiresTrial");
            check(obtained.ModItem.UseItem(actor) is false && obtained.stack == startingStack
                && cultivation.CaptureSnapshot() == blockedState,
                $"native {obtained.ModItem.Name} use callback refuses a missing boss without spending the reward");
            if (target == CultivationStage.GoldenCore)
            {
                DownedBossSystem.DownedBosses.Add(boss);
                Main.hardMode = false;
                check(obtained.ModItem.UseItem(actor) is false && obtained.stack == startingStack
                    && cultivation.CaptureSnapshot() == blockedState,
                    "native Star Eclipse Crystal use callback refuses pre-Hardmode even after the boss flag is present");
                Main.hardMode = true;
                cultivation.ApplySnapshot(blockedState with { ClearedStages = 0 });
                var unfinished = cultivation.CaptureSnapshot();
                check(obtained.ModItem.UseItem(actor) is false && obtained.stack == startingStack
                    && cultivation.CaptureSnapshot() == unfinished,
                    "native Star Eclipse Crystal use callback refuses an unfinished Foundation trial");
                cultivation.ApplySnapshot(blockedState);
                DownedBossSystem.DownedBosses.Remove(boss);
            }
            UseHeldReward();
            check(cultivation.GetBreakthroughFailure(target) == "BreakthroughRequiresTrial"
                && SectLedger.GetPreparation(actor).Contains(required)
                && obtained.stack == startingStack && cultivation.CaptureSnapshot() == blockedState,
                "native use of the earned reward before its boss gate cannot spend the item or advance");

            DownedBossSystem.DownedBosses.Add(boss);
            UseHeldReward();
            check(cultivation.cultivationStage == target && obtained.stack == startingStack - 1
                && cultivation.tribulationTimer > 0 && cultivation.tribulationStage == (int)target
                && SectLedger.GetNextGuidance(actor).Contains(ledger.GetLocalization("Guidance.ActiveTribulation").Value),
                "native using the earned reward advances exactly once and begins the next tribulation");
            int timer = cultivation.tribulationTimer;
            UseHeldReward();
            check(obtained.stack == startingStack - 1 && cultivation.cultivationStage == target
                && cultivation.tribulationTimer == timer,
                "native repeat use cannot spend the same breakthrough material during the new tribulation");

            Main.rand = new Terraria.Utilities.UnifiedRandom(790);
            // The engine can reuse a Projectile object in an inactive slot.
            for (int i = 0; i < Main.projectile.Length; i++)
                if (!Main.projectile[i].active)
                    Main.projectile[i] = new Projectile { whoAmI = i };
            if (target == CultivationStage.GoldenCore)
                AuditFullMinorTrial(check, cultivation, target);
            else
                AuditEarnedFieldTrial(check, cultivation, target);
            string afterTrial = SectLedger.GetNextGuidance(actor);
            check(cultivation.cultivationStage == target && obtained.stack == startingStack - 1
                && !afterTrial.Contains(ledger.GetLocalization("Guidance.ActiveTribulation").Value)
                && !afterTrial.Contains(ledger.GetLocalization("Guidance.RetryTribulation").Value),
                "native finishing the trial from a bag reward clears the ledger's active and retry guidance");

            var completed = cultivation.CaptureSnapshot();
            string preparation = SectLedger.GetPreparation(actor);
            string realm = "Guided" + target;
            string path = WriteEarnedCultivationFiles(cultivation, realm);
            Player reloaded = ReloadEarnedCultivationFiles(check, cultivation, realm, path);
            Main.player[actor.whoAmI] = reloaded;
            try
            {
                var restoredState = reloaded.GetModPlayer<XianXiaPlayer>();
                var restored = restoredState.CaptureSnapshot();
                check(restored.Stage == completed.Stage && restored.ClearedStages == completed.ClearedStages
                    && restored.Comprehension == completed.Comprehension && restoredState.maxSpiritualEnergy == cultivation.maxSpiritualEnergy
                    && restored.Energy == completed.Energy && restored.Pressure == completed.Pressure
                    && restored.Timer == 0 && restoredState.TribulationSession == 0 && !restoredState.CanRetryTribulation(),
                    $"native reloaded guided trial keeps {target} completion and its resource rewards");
                check(SectLedger.GetPreparation(reloaded) == preparation && SectLedger.GetNextGuidance(reloaded) == afterTrial,
                    $"native reloaded guided trial keeps the same next preparation and progression guidance: {target}");
                if (target == CultivationStage.DaoSevering)
                    AuditGuidedFinalRouteChoices(check, cultivation, path, ledger);
            }
            finally
            {
                Main.player[actor.whoAmI] = actor;
            }
        }
        finally
        {
            if (!wasDowned) DownedBossSystem.DownedBosses.Remove(boss);
            else DownedBossSystem.DownedBosses.Add(boss);
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = world;
            (Main.gameMenu, Main.playerInventory, Player.tileTargetX, Player.tileTargetY) = inputs;
            Main.rand = random;
            projectileSlots.CopyTo(Main.projectile, 0);
        }
    }

    private static void AuditGuidedFinalRouteChoices(Action<bool, string> check, XianXiaPlayer completed,
        string path, SectLedger ledger)
    {
        var world = ModContent.GetInstance<DownedBossSystem>();
        var originalWorld = new TagCompound();
        var unchosenWorld = new TagCompound();
        world.SaveWorldData(originalWorld);
        world.SaveWorldData(unchosenWorld);
        unchosenWorld["chosenRoute"] = 0;
        int altar = ModContent.TileType<global::XianXia.Content.Tiles.Stations.DaoSeveringAltarTile>();
        var data = Terraria.ObjectData.TileObjectData.GetTileData(altar, 0);
        int x = Main.maxTilesX / 2, y = 30;
        var cells = new List<(int X, int Y, AuditTileSnapshot Original)>();
        for (int dx = -1; dx <= data.Width; dx++)
        for (int dy = -1; dy <= data.Height + 1; dy++)
            cells.Add((x + dx, y + dy, AuditTileSnapshot.Capture(Main.tile[x + dx, y + dy])));
        try
        {
            foreach (var cell in cells) Main.tile[cell.X, cell.Y].ClearEverything();
            for (int dx = 0; dx < data.Width; dx++)
            {
                Tile support = Main.tile[x + dx, y + data.Height];
                support.HasTile = true;
                support.TileType = TileID.Stone;
            }
            WorldGen.PlaceObject(x + data.Origin.X, y + data.Origin.Y, altar, mute: true);
            check(Enumerable.Range(0, data.Width).All(dx => Enumerable.Range(0, data.Height).All(dy =>
                Main.tile[x + dx, y + dy].HasTile && Main.tile[x + dx, y + dy].TileType == altar)),
                "native guided route choice uses a complete, placed Dao Severing Altar");

            int material = ModContent.ItemType<RouteMaterial>();
            foreach (var route in new[] { DownedBossSystem.EndgameRoute.RebuildHeaven, DownedBossSystem.EndgameRoute.SeverHeaven,
                DownedBossSystem.EndgameRoute.AcceptStarAbyss })
            {
                world.LoadWorldData(unchosenWorld);
                Player actor = ReloadEarnedCultivationFiles(check, completed, "GuidedDaoSevering", path);
                Main.player[actor.whoAmI] = actor;
                actor.Center = new Vector2(x * 16 + 8, y * 16 + 8);
                int slot = Array.FindIndex(actor.inventory, 0, 10, item => item.type == material && item.stack > 0);
                check(slot >= 0 && actor.inventory[slot].stack == 1 && SectLedger.RouteReadiness(actor)
                    .Contains(ledger.GetLocalization("Guidance.RouteReady").Format(Lang.GetItemNameValue(material))),
                    "native the reloaded Core bag reward qualifies for the ledger's route selection hint");
                string move = ledger.GetLocalization("Guidance.RouteMaterialFromCursor").Format(Lang.GetItemNameValue(material));
                Main.mouseLeft = Main.mouseLeftRelease = true;
                Terraria.UI.ItemSlot.LeftClick(actor.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, slot);
                check(actor.inventory[slot].IsAir && Main.mouseItem.type == material && Main.mouseItem.stack == 1
                    && SectLedger.RouteReadiness(actor).Contains(move) && SectLedger.RouteMaterialSourceHint(actor).Length == 0
                    && HeavenDaoRouteHint.CurrentPreparation(actor).StartsWith(move, StringComparison.Ordinal)
                    && !move.StartsWith("Mods.XianXia.", StringComparison.Ordinal),
                    "native locally held route reward points to hotbar transfer without repeating its source");
                Main.mouseLeft = Main.mouseLeftRelease = true;
                Terraria.UI.ItemSlot.LeftClick(actor.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, slot);
                check(Main.mouseItem.IsAir && actor.inventory[slot].type == material
                    && SectLedger.RouteReadiness(actor).Contains(ledger.GetLocalization("Guidance.RouteReady").Format(Lang.GetItemNameValue(material))),
                    "native placing the actual route reward back in its hotbar slot restores readiness");
                actor.selectedItem = slot;
                var before = actor.GetModPlayer<XianXiaPlayer>().CaptureSnapshot();
                EndgameRouteTransactions.Request(actor, slot, route);
                check(actor.inventory[slot].IsAir && DownedBossSystem.ChosenRoute == route
                    && actor.GetModPlayer<XianXiaPlayer>().CaptureSnapshot() == before && SectLedger.RouteReadiness(actor).Length == 0
                    && SectLedger.RouteGuidance(route, actor).Contains(Language.GetTextValue(EndgameRouteTransactions.NameKey(route))),
                    $"native route choice consumes only the bag reward and updates the ledger after final trial reload: {route}");
                int coreBag = ModContent.ItemType<OldHeavenDaoCoreBag>();
                int bagSlot = Array.FindIndex(actor.inventory, 0, 58, entry => entry.type == coreBag && entry.stack == 1);
                check(bagSlot >= 0, "native a spare Core bag survives the route commitment");
                string materialName = Lang.GetItemNameValue(material), bagName = Lang.GetItemNameValue(coreBag);
                string openBag = ledger.GetLocalization("Guidance.RouteRewardCarriedBag").Format(materialName, bagName);
                string moveBag = ledger.GetLocalization("Guidance.RouteRewardBagFromCursor").Format(materialName, bagName);
                Main.mouseLeft = Main.mouseLeftRelease = true;
                Terraria.UI.ItemSlot.LeftClick(actor.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, bagSlot);
                string guideWithCursor = SectLedger.RouteRewardGuidance(route, actor);
                check(actor.inventory[bagSlot].IsAir && Main.mouseItem.type == coreBag && Main.mouseItem.stack == 1
                    && guideWithCursor.Contains(moveBag) && !guideWithCursor.Contains(openBag)
                    && !moveBag.StartsWith("Mods.XianXia.", StringComparison.Ordinal),
                    "native reward guide can locate the replacement route material in a Core bag on the cursor");
                Main.mouseLeft = Main.mouseLeftRelease = true;
                Terraria.UI.ItemSlot.LeftClick(actor.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, bagSlot);
                string guideWithBag = SectLedger.RouteRewardGuidance(route, actor);
                check(Main.mouseItem.IsAir && actor.inventory[bagSlot].type == coreBag && actor.inventory[bagSlot].stack == 1
                    && guideWithBag.Contains(openBag) && !guideWithBag.Contains(moveBag),
                    "native returning the spare Core bag to inventory switches back to the opening hint");
            }
        }
        finally
        {
            foreach (var cell in cells) cell.Original.Restore(Main.tile[cell.X, cell.Y]);
            world.LoadWorldData(originalWorld);
        }
    }

    private static void OpenGuidedBreakthroughBag(Action<bool, string> check, Player actor, int material)
    {
        var existing = Main.item.Where(item => item.active).ToHashSet();
        bool right = Main.mouseRight, release = Main.mouseRightRelease;
        int split = Main.stackSplit, focus = Main.focusRecipe;
        var random = Main.rand;
        try
        {
            Main.rand = new Terraria.Utilities.UnifiedRandom(316);
            Main.mouseRight = Main.mouseRightRelease = true;
            Main.stackSplit = 0;
            Terraria.UI.ItemSlot.RightClick(actor.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 1);
            Item[] drops = Main.item.Where(item => item.active && !existing.Contains(item)).ToArray();
            Item[] rewards = drops.Where(item => item.type == material).ToArray();
            check(actor.inventory[1].IsAir && rewards.Sum(item => item.stack) > 0,
                "native opening the bag named by the guide consumes it and drops the required breakthrough material");
            Terraria.UI.ItemSlot.RightClick(actor.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, 1);
            check(actor.inventory[1].IsAir && drops.SequenceEqual(Main.item.Where(item => item.active && !existing.Contains(item))),
                "native repeated right click cannot produce a second set of rewards");
            int routeMaterial = ModContent.ItemType<RouteMaterial>();
            foreach (Item reward in drops.Where(item => item.type == material || item.type == routeMaterial))
                check(actor.GetItem(actor.whoAmI, reward.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    "native inventory pickup accepts the actual breakthrough or route material from the bag");
        }
        finally
        {
            foreach (Item item in Main.item.Where(item => item.active && !existing.Contains(item))) item.TurnToAir();
            Main.mouseRight = right;
            Main.mouseRightRelease = release;
            Main.stackSplit = split;
            Main.focusRecipe = focus;
            Main.rand = random;
        }
    }

    private static void AuditSpiritCoreTooltip(Action<bool, string> check)
    {
        int core = ModContent.ItemType<LowGradeSpiritCore>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        int pill = ModContent.ItemType<FoundationPill>();
        int cauldron = new Item(ModContent.ItemType<AlchemyCauldron>()).createTile;
        var recipes = Main.recipe.Take(Recipe.numRecipes).Where(recipe => !recipe.Disabled && recipe.createItem.type == pill
            && recipe.HasTile(cauldron)).ToArray();
        var standard = recipes.Single(recipe => !recipe.HasIngredient(core));
        var alternate = recipes.Single(recipe => recipe.HasIngredient(core));
        int savings = standard.requiredItem.Single(item => item.type == stone).stack - alternate.requiredItem.Single(item => item.type == stone).stack;
        var lines = new List<TooltipLine>();
        var item = new Item(core).ModItem;
        item.ModifyTooltips(lines);
        check(lines.Single(line => line.Name == "CoreSource").Text == item.GetLocalization("Source").Format(
                Lang.GetNPCNameValue(ModContent.NPCType<SpiritVeinWyrm>()), Lang.GetItemNameValue(ModContent.ItemType<SpiritVeinWyrmBag>()))
            && lines.Single(line => line.Name == "CoreRecipeSavings").Text == item.GetLocalization("RecipeSavings").Format(
                Lang.GetItemNameValue(pill), Lang.GetItemNameValue(ModContent.ItemType<AlchemyCauldron>()), savings, Lang.GetItemNameValue(stone))
            && lines.All(line => !line.Text.Contains("Mods.XianXia.") && !line.Text.Contains("{")),
            "native bilingual Spirit Core tooltip names the registered boss and bag and matches the actual recipe savings");
    }

    private static void AuditScrollSeller(Action<bool, string> check, SectLedger ledger)
    {
        const string boss = "formless_sword_soul", claim = "archive_scroll_spirit_trial";
        int type = ModContent.NPCType<Content.NPCs.Town.ArchiveScrollSpirit>();
        int scroll = ModContent.ItemType<OldHeavenDaoScroll>();
        var tooltips = new List<TooltipLine>();
        new Item(scroll).ModItem.ModifyTooltips(tooltips);
        string[] sources = CultivationStatusText.OldHeavenDaoScrollSources();
        string guide = CultivationStatusText.BreakthroughSource(CultivationStage.NascentSoul);
        check(sources.Length == 3 && tooltips.Select(line => line.Text).SequenceEqual(sources)
            && sources.All(source => !source.Contains("Mods.") && guide.Contains(source))
            && sources[1].Contains(Lang.GetNPCNameValue(type))
            && sources[1].Contains(Lang.GetItemNameValue(ModContent.ItemType<SectTrialToken>()))
            && sources[2].Contains(Lang.GetNPCNameValue(type)),
            "native scroll tooltip and guide share localized gate, shop and commission hints");
        var actor = new Player { active = true, Center = new Vector2(1600, 1600) };
        actor.GetModPlayer<XianXiaPlayer>().cultivationStage = CultivationStage.GoldenCore;
        int slot = Enumerable.Range(0, Main.maxNPCs).First(i => !Main.npc[i].active);
        var saved = Main.npc[slot];
        bool defeated = DownedBossSystem.DownedBosses.Contains(boss);
        bool claimed = DownedBossSystem.ClaimedCommissions.Contains(claim);
        try
        {
            DownedBossSystem.DownedBosses.Remove(boss);
            DownedBossSystem.ClaimedCommissions.Remove(claim);
            NPC seller = Main.npc[slot] = new NPC { whoAmI = slot };
            seller.SetDefaults(type);
            seller.active = true;
            seller.Center = actor.Center + new Vector2(-160, 80);
            string offset = ledger.GetLocalization("Guidance.SupplyOffset").Format(
                ledger.GetLocalization("Guidance.SupplyLeft").Format(10), ledger.GetLocalization("Guidance.SupplyDown").Format(5));
            string Hint(string key) => ledger.GetLocalization("Guidance." + key).Format(
                Lang.GetNPCNameValue(type), offset, Lang.GetItemNameValue(scroll));
            string shop = Hint("ScrollShop"), reward = Hint("ScrollCommission");
            check(!shop.Contains("Mods.") && !reward.Contains("Mods.") && shop != reward
                && SectLedger.GetPreparation(actor).Contains(shop), "native scroll seller shows purchase and both tile offsets before victory");
            DownedBossSystem.DownedBosses.Add(boss);
            check(SectLedger.GetPreparation(actor).Contains(reward) && !DownedBossSystem.ClaimedCommissions.Contains(claim),
                "native scroll seller prioritizes the unclaimed world reward without claiming it");
            DownedBossSystem.ClaimedCommissions.Add(claim);
            check(SectLedger.GetPreparation(actor).Contains(shop), "native scroll seller returns to shop after world claim");
            string housing = ledger.GetLocalization("Guidance.CommissionHousingReady").Format(Lang.GetNPCNameValue(type));
            check(!SectLedger.GetPreparation(actor).Contains(housing, StringComparison.Ordinal),
                "native scroll seller directions take precedence over housing when an archivist is present");
            seller.active = false;
            check(SectLedger.GetPreparation(actor).EndsWith("\n" + housing, StringComparison.Ordinal)
                && !housing.Contains("Mods.XianXia.") && !SectLedger.GetPreparation(actor).Contains(shop),
                "native ledger directs an eligible scroll seeker to prepare housing when the archivist is absent");
            actor.inventory[0] = new Item(scroll);
            check(!SectLedger.GetPreparation(actor).Contains(housing, StringComparison.Ordinal)
                && !SectLedger.GetPreparation(actor).Contains(shop), "native carried scroll suppresses shop and housing directions");
            actor.inventory[0].TurnToAir();

            var world = (Main.hardMode, NPC.downedPlantBoss, Main.netMode, Main.myPlayer);
            try
            {
                Main.hardMode = true;
                NPC.downedPlantBoss = false;
                Main.netMode = NetmodeID.SinglePlayer;
                Main.myPlayer = Main.maxPlayers;
                var state = actor.GetModPlayer<XianXiaPlayer>();
                state.ApplySnapshot(state.CaptureSnapshot() with { ClearedStages = 1 << (int)CultivationStage.GoldenCore });
                var item = new Item(scroll);
                actor.inventory[0] = item;
                var beforeUse = state.CaptureSnapshot();
                check(item.ModItem.UseItem(actor) is false && item.stack == 1 && state.CaptureSnapshot() == beforeUse,
                    "native Old Heaven Dao Scroll refuses a missing world gate without advancing");
                NPC.downedPlantBoss = true;
                check(item.ModItem.UseItem(actor) is true && state.cultivationStage == CultivationStage.NascentSoul
                    && state.tribulationKind == XianXiaPlayer.TribulationKind.HeartDemon && state.tribulationTimer > 0,
                    "native Old Heaven Dao Scroll reports successful use and starts Heart Demon after the world gate");
            }
            finally
            {
                (Main.hardMode, NPC.downedPlantBoss, Main.netMode, Main.myPlayer) = world;
            }
        }
        finally
        {
            Main.npc[slot] = saved;
            if (!defeated) DownedBossSystem.DownedBosses.Remove(boss); else DownedBossSystem.DownedBosses.Add(boss);
            if (!claimed) DownedBossSystem.ClaimedCommissions.Remove(claim); else DownedBossSystem.ClaimedCommissions.Add(claim);
        }
    }

    private static void AuditFragmentSeller(Action<bool, string> check, SectLedger ledger)
    {
        const string boss = "heaven_tablet_guardian", claim = "fallen_heaven_messenger_tablet";
        var messenger = ModContent.GetInstance<FallenHeavenMessenger>();
        var actor = new Player { active = true, Center = new Vector2(1600, 1600) };
        actor.GetModPlayer<XianXiaPlayer>().cultivationStage = CultivationStage.NascentSoul;
        int slot = Enumerable.Range(0, Main.maxNPCs).First(i => !Main.npc[i].active);
        NPC previous = Main.npc[slot];
        bool defeated = DownedBossSystem.DownedBosses.Remove(boss);
        bool claimed = DownedBossSystem.ClaimedCommissions.Remove(claim);
        try
        {
            NPC seller = Main.npc[slot] = new NPC { whoAmI = slot };
            seller.SetDefaults(messenger.Type);
            seller.Center = actor.Center + new Vector2(160, -80);
            string vendor = Lang.GetNPCNameValue(messenger.Type);
            int fragment = ModContent.ItemType<HeavenDaoFragment>();
            string material = Lang.GetItemNameValue(fragment);
            string location = NearbySupplyGuide.RelativeLocation(actor.Center.ToTileCoordinates(), seller.Center.ToTileCoordinates());
            string shop = ledger.GetLocalization("Guidance.ScrollShop").Format(vendor, location, material);
            string reward = ledger.GetLocalization("Guidance.ScrollCommission").Format(vendor, location, material);
            string housing = ledger.GetLocalization("Guidance.CommissionHousingReady").Format(vendor);
            seller.active = false;
            check(SectLedger.GetPreparation(actor).EndsWith(housing, StringComparison.Ordinal),
                "native ledger suggests housing for an absent fragment seller");
            seller.active = true;
            check(SectLedger.GetPreparation(actor).EndsWith(shop, StringComparison.Ordinal) && !shop.Contains("Mods.XianXia."),
                "native ledger gives a fragment shop location before the commission unlocks");
            DownedBossSystem.DownedBosses.Add(boss);
            check(SectLedger.GetPreparation(actor).EndsWith(reward, StringComparison.Ordinal) && !reward.Contains("Mods.XianXia."),
                "native ledger gives the location of the pending fragment commission");
            actor.inventory[0] = new Item(ModContent.ItemType<BrokenHeavenInspectorBag>());
            string bag = Language.GetTextValue("Mods.XianXia.ClassPaths.BossMaterialCarriedBag", material, actor.inventory[0].Name);
            check(SectLedger.GetPreparation(actor).EndsWith(bag, StringComparison.Ordinal),
                "native ledger prioritizes a carried fragment bag over travel to the messenger");
            actor.inventory[0] = new Item(fragment);
            string carried = ledger.GetLocalization("Guidance.CarriedBreakthroughItem").Format(material);
            check(SectLedger.GetPreparation(actor).EndsWith(carried, StringComparison.Ordinal),
                "native ledger prioritizes using a carried fragment");
            actor.inventory[0].TurnToAir();
            DownedBossSystem.ClaimedCommissions.Add(claim);
            check(SectLedger.GetPreparation(actor).EndsWith(shop, StringComparison.Ordinal),
                "native ledger returns to fragment shop directions after claiming the commission");
        }
        finally
        {
            Main.npc[slot] = previous;
            if (!defeated) DownedBossSystem.DownedBosses.Remove(boss);
            if (!claimed) DownedBossSystem.ClaimedCommissions.Remove(claim);
        }
    }

    private static void AuditCarriedLateBreakthroughItems(Action<bool, string> check, SectLedger ledger)
    {
        var actor = new Player();
        var state = actor.GetModPlayer<XianXiaPlayer>();
        foreach (var (stage, itemType) in new[]
        {
            (CultivationStage.Foundation, ModContent.ItemType<StarEclipseCrystal>()),
            (CultivationStage.GoldenCore, ModContent.ItemType<OldHeavenDaoScroll>()),
            (CultivationStage.NascentSoul, ModContent.ItemType<HeavenDaoFragment>()),
            (CultivationStage.SpiritSevering, ModContent.ItemType<Moonbone>()),
            (CultivationStage.Tribulation, ModContent.ItemType<DaoSeveringDust>())
        })
        {
            state.cultivationStage = stage;
            var before = state.CaptureSnapshot();
            actor.inventory[0] = new Item();
            actor.inventory[58] = new Item(itemType);
            string baseline = SectLedger.GetPreparation(actor);
            string requirements = baseline;
            CultivationTownNPC vendor = stage switch
            {
                CultivationStage.GoldenCore => ModContent.GetInstance<ArchiveScrollSpirit>(),
                CultivationStage.NascentSoul => ModContent.GetInstance<FallenHeavenMessenger>(),
                _ => null
            };
            if (vendor != null)
            {
                string housing = "\n" + SectLedger.CommissionHousing(vendor, actor);
                if (baseline.EndsWith(housing, StringComparison.Ordinal))
                    requirements = baseline[..^housing.Length];
            }
            actor.inventory[0] = new Item(itemType);
            string expected = ledger.GetLocalization("Guidance.CarriedBreakthroughItem").Format(Lang.GetItemNameValue(itemType));
            check(SectLedger.GetPreparation(actor) == requirements + "\n" + expected && !baseline.Contains(expected)
                && state.CaptureSnapshot() == before && actor.inventory[0].stack == 1,
                "native later breakthrough guidance appends carried item usage while retaining all requirement and source text");

            var previousContext = (Main.netMode, Main.myPlayer, Main.mouseItem);
            try
            {
                Main.netMode = NetmodeID.MultiplayerClient;
                Main.myPlayer = actor.whoAmI;
                Item cursorItem = new Item(itemType);
                Main.mouseItem = cursorItem;
                check(SectLedger.GetPreparation(actor) == requirements + "\n" + expected,
                    "native later breakthrough item already in inventory takes precedence over a matching cursor item");
                actor.inventory[0].TurnToAir();
                string transfer = ledger.GetLocalization("Guidance.MoveBreakthroughItemFromCursor").Format(Lang.GetItemNameValue(itemType));
                check(SectLedger.GetPreparation(actor) == requirements + "\n" + transfer
                    && !transfer.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
                    && Main.mouseItem == cursorItem && cursorItem.stack == 1 && state.CaptureSnapshot() == before,
                    "native later breakthrough cursor hint preserves the item, progression and underlying requirements");
                Main.myPlayer = (actor.whoAmI + 1) % Main.maxPlayers;
                bool remoteKeepsBaseline = SectLedger.GetPreparation(actor) == baseline;
                Main.myPlayer = actor.whoAmI;
                Main.netMode = NetmodeID.Server;
                check(remoteKeepsBaseline && SectLedger.GetPreparation(actor) == baseline,
                    "native later breakthrough cursor hint stays local in multiplayer and is absent on the server");
            }
            finally
            {
                (Main.netMode, Main.myPlayer, Main.mouseItem) = previousContext;
            }
        }
    }

    private static void AuditCarriedRetryToken(Action<bool, string> check, SectLedger ledger)
    {
        var actor = new Player { active = true };
        var state = actor.GetModPlayer<XianXiaPlayer>();
        state.cultivationStage = CultivationStage.Foundation;
        state.tribulationWeakness = 60;
        int token = ModContent.ItemType<TribulationTrainingToken>();
        var observer = ModContent.GetInstance<Content.NPCs.Town.TribulationObserver>();
        var registeredToken = new Item(token).ModItem;
        var sourceLines = new List<TooltipLine>();
        registeredToken.ModifyTooltips(sourceLines);
        Recipe tokenRecipe = Main.recipe.Take(Recipe.numRecipes).Single(recipe => !recipe.Disabled && recipe.createItem.type == token);
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        int gel = ModContent.ItemType<SpiritGel>();
        string source = registeredToken.GetLocalization("Source").Format(
            tokenRecipe.requiredItem.Single(item => item.type == stone).stack, Lang.GetItemNameValue(stone),
            tokenRecipe.requiredItem.Single(item => item.type == gel).stack, Lang.GetItemNameValue(gel),
            Lang.GetNPCNameValue(observer.Type));
        var observerNpc = new NPC();
        observerNpc.SetDefaults(observer.Type);
        var stock = new List<Item>();
        NPCShopDatabase.AllShops.OfType<NPCShop>().Single(shop => shop.NpcType == observer.Type).FillShop(stock, observerNpc);
        check(tokenRecipe.HasTile(TileID.WorkBenches) && sourceLines.Single(line => line.Name == "TrainingTokenSource").Text == source
            && !source.Contains("Mods.") && stock.Any(item => item.type == token),
            "native retry token tooltip names the registered recipe and observer shop in both languages");
        var retryViewer = (actor.whoAmI, Main.myPlayer);
        try
        {
            actor.whoAmI = Main.maxPlayers;
            Main.myPlayer = 0;
            bool livingCanUse = registeredToken.CanUseItem(actor);
            actor.ghost = true;
            check(livingCanUse && !registeredToken.CanUseItem(actor) && actor.GetModPlayer<XianXiaPlayer>().CanRetryTribulation(),
                "native retry token permits a living visitor and rejects ghosts even with an unfinished trial");
        }
        finally
        {
            actor.ghost = false;
            (actor.whoAmI, Main.myPlayer) = retryViewer;
        }
        string ObserverChat()
        {
            int local = Main.myPlayer;
            Player previous = Main.player[0];
            try
            {
                Main.myPlayer = 0;
                Main.player[0] = actor;
                return observer.GetChat();
            }
            finally
            {
                Main.player[0] = previous;
                Main.myPlayer = local;
            }
        }
        const string dialogue = "Mods.XianXia.TownGuidance.Dialogue.TribulationObserver.";
        string recipe = SectLedger.RecipeGuidance(token);
        string use = ledger.GetLocalization("Guidance.RetryWithCarriedToken").Format(Lang.GetItemNameValue(token));
        string acquire = ledger.GetLocalization("Guidance.RetryTribulation").Value;
        string withoutToken = SectLedger.GetNextGuidance(actor);
        actor.inventory[1] = new Item(ModContent.ItemType<StarEclipseCrystal>());
        string blocked = BreakthroughFailureText.Format(CultivationStage.GoldenCore, "TribulationUnfinished");
        string preparation = SectLedger.GetPreparation(actor);
        check(preparation.Contains(blocked) && preparation.Contains(recipe),
            "native breakthrough preparation shows the retry token recipe even with the next breakthrough item carried");
        int stoneCost = tokenRecipe.requiredItem.Single(item => item.type == stone).stack;
        int gelCost = tokenRecipe.requiredItem.Single(item => item.type == gel).stack;
        int slime = ModContent.NPCType<Content.NPCs.Enemies.WanderingSpiritSlime>();
        string gelSource = ledger.GetLocalization("Guidance.SpiritGelSource").Format(
            Lang.GetItemNameValue(gel), Lang.GetNPCNameValue(slime));
        string chestSource = MaterialDropSources.UndergroundChestStoneHint();
        actor.inventory[2] = new Item(stone, stoneCost - 1);
        actor.inventory[3] = new Item(gel, gelCost);
        string shortStones = SectLedger.GetPreparation(actor);
        check(shortStones.Contains($"{Lang.GetItemNameValue(stone)} {stoneCost - 1}/{stoneCost}")
            && shortStones.Contains(chestSource) && !shortStones.Contains(gelSource),
            "native retry recipe shows stone progress and sources when only stones are missing");
        actor.inventory[2].stack++;
        actor.inventory[3].stack--;
        string shortGel = SectLedger.GetPreparation(actor);
        check(shortGel.Contains($"{Lang.GetItemNameValue(gel)} {gelCost - 1}/{gelCost}")
            && shortGel.Contains(gelSource) && !shortGel.Contains(chestSource),
            "native retry recipe shows gel progress and the registered enemy when only gel is missing");
        actor.inventory[3].stack++;
        string fundedToken = SectLedger.GetPreparation(actor);
        check(fundedToken.Contains($"{Lang.GetItemNameValue(gel)} {gelCost}/{gelCost}")
            && !fundedToken.Contains(gelSource) && !fundedToken.Contains(chestSource)
            && actor.inventory[2].stack == stoneCost && actor.inventory[3].stack == gelCost,
            "native retry recipe hides sources at the exact cost without consuming materials");
        actor.inventory[2] = actor.inventory[3] = new Item();
        int observerSlot = Enumerable.Range(0, Main.maxNPCs).First(i => !Main.npc[i].active);
        NPC previousObserverSlot = Main.npc[observerSlot];
        try
        {
            actor.Center = new Vector2(1600, 1600);
            observerNpc.Center = actor.Center + new Vector2(160, 80);
            Main.npc[observerSlot] = observerNpc;
            string offset = ledger.GetLocalization("Guidance.SupplyOffset").Format(
                ledger.GetLocalization("Guidance.SupplyRight").Format(10), ledger.GetLocalization("Guidance.SupplyDown").Format(5));
            string shop = ledger.GetLocalization("Guidance.ScrollShop").Format(
                Lang.GetNPCNameValue(observer.Type), offset, Lang.GetItemNameValue(token));
            string housing = SectLedger.CommissionHousing(observer, actor);
            observerNpc.active = true;
            string withShop = SectLedger.GetPreparation(actor);
            check(withShop.Contains(shop) && withShop.Contains(recipe) && !withShop.Contains(housing),
                "native retry preparation locates the active observer while retaining the crafting option");
            observerNpc.active = false;
            string withoutShop = SectLedger.GetPreparation(actor);
            check(!withoutShop.Contains(shop) && withoutShop.Contains(housing) && withoutShop.Contains(recipe),
                "native retry preparation replaces a departed observer's shop direction with housing guidance");
        }
        finally { Main.npc[observerSlot] = previousObserverSlot; }
        check(!SectLedger.GetNextGuidance(actor, includeRetryDetails: false).Contains(recipe),
            "native ledger chat leaves the retry recipe to the preparation section");
        check(recipe.Length > 0 && withoutToken.Contains(recipe) && !withoutToken.Contains(use),
            "native failed trial guidance gives the token recipe only when the player needs a token");
        check(ObserverChat().Contains(acquire) && !ObserverChat().Contains(recipe),
            "native observer recommends crafting or buying when no retry token is available");
        check(TribulationGauge.GetStatus(actor).Contains(acquire) && !TribulationGauge.GetStatus(actor).Contains(recipe),
            "native gauge recommends crafting or buying when no retry token is available");
        var retryContext = (Main.netMode, Main.myPlayer, Main.mouseItem);
        string cursorHint = ledger.GetLocalization("Guidance.RetryWithCursorToken").Format(Lang.GetItemNameValue(token));
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = actor.whoAmI;
            Main.mouseItem = new Item(token);
            var beforeCursor = state.CaptureSnapshot();
            string withCursor = SectLedger.GetNextGuidance(actor);
            string cursorPreparation = SectLedger.GetPreparation(actor);
            check(cursorPreparation.Contains(blocked) && cursorPreparation.Contains(cursorHint) && !cursorPreparation.Contains(recipe),
                "native breakthrough preparation prioritizes transferring the local retry token over its recipe");
            check(withCursor.Contains(cursorHint) && !withCursor.Contains(recipe)
                && Main.mouseItem.type == token && Main.mouseItem.stack == 1 && state.CaptureSnapshot() == beforeCursor,
                "native local retry token on the cursor shows the hotbar instruction without mutating inventory or progress");
            check(ObserverChat().StartsWith(cursorHint, StringComparison.Ordinal) && Main.mouseItem.stack == 1 && state.CaptureSnapshot() == beforeCursor,
                "native observer recognizes the local cursor token without consuming it");
            check(TribulationGauge.GetStatus(actor).Contains(cursorHint) && !TribulationGauge.GetStatus(actor).Contains(acquire),
                "native gauge directs the local cursor token to the hotbar");
            actor.inventory[0] = new Item(token);
            check(SectLedger.GetNextGuidance(actor).Contains(use), "native carried retry token takes priority over cursor token");
            actor.inventory[0].TurnToAir();
            Main.myPlayer = actor.whoAmI + 1;
            bool remoteShowsRecipe = SectLedger.GetNextGuidance(actor) == withoutToken;
            Main.myPlayer = actor.whoAmI;
            Main.netMode = NetmodeID.Server;
            check(remoteShowsRecipe && SectLedger.GetNextGuidance(actor) == withoutToken
                && TribulationGauge.GetStatus(actor).Contains(acquire) && !TribulationGauge.GetStatus(actor).Contains(cursorHint),
                "native retry guidance ignores the local cursor on the server and for another player");
        }
        finally
        {
            (Main.netMode, Main.myPlayer, Main.mouseItem) = retryContext;
        }
        actor.inventory[0] = new Item(token);
        var before = state.CaptureSnapshot();
        string withToken = SectLedger.GetNextGuidance(actor);
        string carriedPreparation = SectLedger.GetPreparation(actor);
        check(carriedPreparation.Contains(blocked) && carriedPreparation.Contains(use) && !carriedPreparation.Contains(recipe)
            && actor.inventory[1].stack == 1 && state.CaptureSnapshot() == before,
            "native breakthrough preparation shows the carried retry token without consuming it or the breakthrough item");
        check(withToken.Contains(use) && !withToken.Contains(recipe)
            && actor.inventory[0].stack == 1 && state.CaptureSnapshot() == before,
            "native failed trial guidance shows use of the carried token and preserves weakness and inventory");
        check(ObserverChat().StartsWith(use, StringComparison.Ordinal)
            && actor.inventory[0].stack == 1 && state.CaptureSnapshot() == before,
            "native observer offers the localized retry action without consuming the token");
        state.tribulationTimer = 60;
        string active = SectLedger.GetNextGuidance(actor);
        string activePreparation = SectLedger.GetPreparation(actor);
        check(activePreparation.Contains(blocked) && !activePreparation.Contains(use) && !activePreparation.Contains(recipe),
            "native breakthrough preparation omits the retry action during an active trial");
        check(active.Contains(ledger.GetLocalization("Guidance.ActiveTribulation").Value)
            && !active.Contains(use) && !active.Contains(recipe),
            "native active trial guidance takes priority over a carried retry token");
        var previousKind = state.tribulationKind;
        state.tribulationKind = XianXiaPlayer.TribulationKind.HeavenTablet;
        string otherTrial = SectLedger.GetNextGuidance(actor);
        string minorAdvice = Language.GetTextValue("Mods.XianXia.CultivationStatus.MinorTrialAdvice");
        string demonAdvice = Language.GetTextValue("Mods.XianXia.CultivationStatus.HeartDemonTrialAdvice");
        string tabletAdvice = Language.GetTextValue("Mods.XianXia.CultivationStatus.HeavenTabletTrialAdvice");
        string daoAdvice = Language.GetTextValue("Mods.XianXia.CultivationStatus.DaoSeveringTrialAdvice");
        check(otherTrial.Contains(ledger.GetLocalization("Guidance.ActiveTribulation").Value)
            && !otherTrial.Contains(minorAdvice),
            "native tablet trial guidance does not show the minor lightning advice");
        state.tribulationKind = previousKind;
        check(ObserverChat().StartsWith(Language.GetTextValue(dialogue + "Active"), StringComparison.Ordinal),
            "native observer gives survival advice while the trial is active");

        var gauge = ModContent.GetInstance<TribulationGauge>();
        var adviceByKind = new Dictionary<XianXiaPlayer.TribulationKind, string> {
            [XianXiaPlayer.TribulationKind.Minor] = minorAdvice,
            [XianXiaPlayer.TribulationKind.HeartDemon] = demonAdvice,
            [XianXiaPlayer.TribulationKind.HeavenTablet] = tabletAdvice,
            [XianXiaPlayer.TribulationKind.DaoSevering] = daoAdvice
        };
        state.tribulationTimer = 61;
        state.tribulationWeakness = 61;
        state.tribulationIntensity = 4;
        string weakness = Language.GetTextValue("Mods.XianXia.CultivationStatus.Weakness", 2);
        foreach (var kind in Enum.GetValues<XianXiaPlayer.TribulationKind>())
        {
            state.tribulationKind = kind;
            var snapshot = state.CaptureSnapshot();
            string status = TribulationGauge.GetStatus(actor);
            string ledgerStatus = SectLedger.GetNextGuidance(actor);
            string summary = CultivationStatusText.Summary(state);
            check(status.Contains(summary.Split('\n')[1])
                && status.Contains(gauge.GetLocalization("Gauge.Intensity").Format(4))
                && status.Contains(weakness)
                && adviceByKind.All(pair => status.Contains("\n" + pair.Value, StringComparison.Ordinal) == (pair.Key == kind)
                    && ledgerStatus.Contains("\n" + pair.Value, StringComparison.Ordinal) == (pair.Key == kind)
                    && summary.Contains("\n" + pair.Value, StringComparison.Ordinal) == (pair.Key == kind)
                    && !pair.Value.Contains("Mods.XianXia."))
                && state.CaptureSnapshot() == snapshot,
                "native gauge, ledger and energy tooltip agree on active trial advice");
        }
        state.tribulationTimer = 0;
        foreach (var (pressure, warning) in new[] { (49, "Stable"), (50, "Warning"), (80, "Danger") })
        {
            state.spiritPressure = pressure;
            var snapshot = state.CaptureSnapshot();
            string status = TribulationGauge.GetStatus(actor);
            check(status.Contains(gauge.GetLocalization($"Gauge.{warning}").Value)
                && status.Contains(use) && status.Contains(weakness)
                && adviceByKind.Values.All(advice => !status.Contains(advice, StringComparison.Ordinal))
                && adviceByKind.Values.All(advice => !CultivationStatusText.Summary(state).Contains(advice, StringComparison.Ordinal))
                && !status.Contains(gauge.GetLocalization("Gauge.Intensity").Format(4))
                && actor.inventory[0].stack == 1 && state.CaptureSnapshot() == snapshot,
                "native gauge shows retry guidance alongside each pressure warning without changing state");
        }
        state.tribulationWeakness = 0;
        string recovered = TribulationGauge.GetStatus(actor);
        check(recovered.Contains(use) && !recovered.Contains(Language.GetTextValue("Mods.XianXia.CultivationStatus.Weakness", 0)),
            "native gauge keeps retry guidance and omits the weakness countdown after recovery");
        var cleared = new TagCompound();
        state.SaveData(cleared);
        cleared["clearedTribulationStages"] = new List<int> { (int)CultivationStage.Foundation };
        state.LoadData(cleared);
        string clearedGauge = TribulationGauge.GetStatus(actor);
        check(!clearedGauge.Contains(use) && !clearedGauge.Contains(acquire) && !clearedGauge.Contains(cursorHint),
            "native gauge hides retry guidance after clearing the trial");
        check(!ObserverChat().Contains(use), "native observer hides retry instructions for a cleared trial");
    }

    private static void AuditLedgerRouteReadiness(Action<bool, string> check, SectLedger ledger, Player actor)
    {
        var world = ModContent.GetInstance<DownedBossSystem>();
        var saved = new TagCompound();
        world.SaveWorldData(saved);
        int x = Main.maxTilesX / 2, y = 12;
        Tile tile = Main.tile[x,y];
        var original = AuditTileSnapshot.Capture(tile);
        var center = actor.Center;
        var state = actor.GetModPlayer<XianXiaPlayer>();
        var stage = state.cultivationStage;
        var previousItem = actor.inventory[0];
        var previousMouseSlot = actor.inventory[58];
        var previousLastHotbarSlot = actor.inventory[9];
        var previousFirstBagSlot = actor.inventory[10];
        int furnaceTile = ModContent.TileType<Content.Tiles.Stations.HeavenFireFurnaceTile>();
        bool previousFurnaceAdjacency = actor.adjTile[furnaceTile];
        ModItem routeHint = new Item(ModContent.ItemType<HeavenDaoRouteHint>()).ModItem;
        ModItem routeMaterial = new Item(ModContent.ItemType<RouteMaterial>()).ModItem;
        int previousLocal = Main.myPlayer;
        Player previousLocalActor = Main.player[actor.whoAmI];
        string RouteHintTooltip(string tooltipName)
        {
            var tooltips = new List<TooltipLine>();
            routeHint.ModifyTooltips(tooltips);
            return tooltips.SingleOrDefault(line => line.Name == tooltipName)?.Text ?? "";
        }
        string RouteHintReadiness() => RouteHintTooltip("RouteReadiness");
        string RouteMaterialTooltip(string name)
        {
            var tooltips = new List<TooltipLine>();
            routeMaterial.ModifyTooltips(tooltips);
            return tooltips.SingleOrDefault(line => line.Name == name)?.Text ?? "";
        }
        string RouteMaterialStatus() => RouteMaterialTooltip("RouteSelectionStatus");
        try
        {
            Main.myPlayer = actor.whoAmI;
            Main.player[actor.whoAmI] = actor;
            var unselected = new TagCompound();
            world.SaveWorldData(unselected);
            unselected["chosenRoute"] = 0;
            world.LoadWorldData(unselected);
            tile.HasTile = true;
            tile.TileType = (ushort)ModContent.TileType<Content.Tiles.Stations.DaoSeveringAltarTile>();
            actor.Center = new Microsoft.Xna.Framework.Vector2(x * 16 + 8, y * 16 + 8);
            state.cultivationStage = CultivationStage.NascentSoul;
            check(SectLedger.RouteReadiness(actor) == "\n" + Language.GetTextValue("Mods.XianXia.Routes.NeedRealm"),
                "native ledger route readiness reuses the live realm requirement");
            check(RouteHintReadiness() == Language.GetTextValue("Mods.XianXia.Routes.NeedRealm"),
                "native route guide tooltip displays the first unmet requirement");
            check(HeavenDaoRouteHint.CurrentPreparation(actor).StartsWith(RouteHintReadiness(), StringComparison.Ordinal),
                "native route guide reading starts with the same live blocker as its tooltip");
            string FrameDetail() => EndgameRouteFrameTile.InteractionDetail(actor, DownedBossSystem.ChosenRoute);
            var framePreview = state.CaptureSnapshot();
            check(FrameDetail().StartsWith(RouteHintReadiness(), StringComparison.Ordinal)
                && EndgameRouteFrameTile.InteractionDetail(null, DownedBossSystem.ChosenRoute).Length == 0
                && state.CaptureSnapshot() == framePreview && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
                "native frame provides the viewer's realm blocker without applying progress or selecting a route");
            check(RouteMaterialStatus() == Language.GetTextValue("Mods.XianXia.Routes.NeedRealm"),
                "native route material tooltip displays the current realm requirement");
            state.cultivationStage = CultivationStage.Tribulation;
            int material = ModContent.ItemType<RouteMaterial>();
            string name = Lang.GetItemNameValue(material);
            actor.inventory[0] = new Item();
            check(SectLedger.RouteReadiness(actor) == "\n" + ledger.GetLocalization("Guidance.RouteNeedMaterial").Format(name),
                "native ledger gives localized material guidance near the altar when the bag is empty");
            check(RouteHintReadiness() == ledger.GetLocalization("Guidance.RouteNeedMaterial").Format(name),
                "native route guide tooltip names the missing material");
            string guideWithoutMaterial = SectLedger.RouteGuidance(DownedBossSystem.EndgameRoute.None, actor);
            int coreBagType = ModContent.ItemType<OldHeavenDaoCoreBag>();
            string boss = Lang.GetNPCNameValue(ModContent.NPCType<OldHeavenDaoCore>());
            string bag = Lang.GetItemNameValue(coreBagType);
            const string sourcePrefix = "Mods.XianXia.ClassPaths.BossMaterial";
            string materialSource = Main.expertMode ? Language.GetTextValue(sourcePrefix + "Bag", name, bag, boss)
                : Language.GetTextValue(sourcePrefix + "Direct", name, boss);
            check(HeavenDaoRouteHint.CurrentPreparation(actor).Contains(materialSource, StringComparison.Ordinal),
                "native route guide reading names the registered material source for the current world");
            check(FrameDetail().StartsWith(RouteHintReadiness(), StringComparison.Ordinal)
                && FrameDetail().Contains(materialSource, StringComparison.Ordinal) && actor.inventory[0].IsAir,
                "native frame interaction explains the missing material and its sources without granting an item");
            int sourceMode = Main.GameMode;
            Item previousBagSlot = actor.inventory[57];
            try
            {
                Main.GameMode = GameModeID.Expert;
                actor.inventory[57] = new Item(coreBagType);
                string carriedBag = Language.GetTextValue(sourcePrefix + "CarriedBag", name, bag);
                check(HeavenDaoRouteHint.CurrentPreparation(actor).Contains(carriedBag, StringComparison.Ordinal)
                    && FrameDetail().Contains(carriedBag, StringComparison.Ordinal) && actor.inventory[57].stack == 1,
                    "native route item and frame point to a carried Core bag without opening it");
            }
            finally
            {
                Main.GameMode = sourceMode;
                actor.inventory[57] = previousBagSlot;
            }
            actor.inventory[58] = new Item(material);
            check(SectLedger.RouteGuidance(DownedBossSystem.EndgameRoute.None, actor) == guideWithoutMaterial,
                "native route material in the mouse slot still shows acquisition sources");
            actor.inventory[58].TurnToAir();
            actor.inventory[10] = new Item(material);
            string moveMaterial = ledger.GetLocalization("Guidance.RouteMoveMaterial").Format(name);
            check(SectLedger.RouteReadiness(actor) == "\n" + moveMaterial && RouteHintReadiness() == moveMaterial,
                "native route guides distinguish the first backpack slot from the hotbar");
            actor.inventory[9] = actor.inventory[10];
            actor.inventory[10] = new Item();
            string hotbarReady = ledger.GetLocalization("Guidance.RouteReady").Format(name);
            check(SectLedger.RouteReadiness(actor) == "\n" + hotbarReady && RouteHintReadiness() == hotbarReady
                && actor.inventory[9].stack == 1,
                "native route guides recognize the last hotbar slot and preserve the material");
            actor.inventory[9] = new Item();
            actor.inventory[0] = new Item(material);
            string ready = "\n" + ledger.GetLocalization("Guidance.RouteReady").Format(name);
            check(RouteHintReadiness() == ready.TrimStart('\n'),
                "native route guide tooltip displays the hotbar instruction when ready");
            check(RouteMaterialStatus() == Language.GetTextValue("Mods.XianXia.Routes.ReadyToPreview"),
                "native route material tooltip matches an eligible preview before selecting a route");
            check(SectLedger.RouteReadiness(actor) == ready && SectLedger.GetNextGuidance(actor).Contains(ready)
                && actor.inventory[0].stack == 1 && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
                "native ledger gives the hotbar instruction without spending the material or choosing a route");
            int readinessMode = Main.netMode;
            var transactions = actor.GetModPlayer<InscriptionPlayer>();
            void CheckRouteBlocker(string key)
            {
                string text = Language.GetTextValue(key);
                check(SectLedger.RouteReadiness(actor) == "\n" + text && RouteHintReadiness() == text
                    && RouteMaterialStatus() == text && FrameDetail().StartsWith(text, StringComparison.Ordinal)
                    && actor.inventory[0].stack == 1 && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
                    $"native route readiness surfaces agree on {key} without spending a material");
            }
            try
            {
                Main.netMode = NetmodeID.SinglePlayer;
                check(transactions.BeginTransaction(), "native route guidance fixture starts a shared equipment transaction");
                CheckRouteBlocker("Mods.XianXia.Routes.TransactionCoolingDown");
                actor.noItems = true;
                CheckRouteBlocker("Mods.XianXia.Routes.PlayerUnavailable");
                actor.noItems = false;
                Main.netMode = NetmodeID.MultiplayerClient;
                check(SectLedger.RouteReadiness(actor) == ready && RouteHintReadiness() == ready.TrimStart('\n'),
                    "native multiplayer guidance does not infer the authority cooldown from local state");
                Main.netMode = NetmodeID.SinglePlayer;
                for (int tick = 0; tick < 60; tick++) transactions.UpdateDead();
                check(SectLedger.RouteReadiness(actor) == ready && FrameDetail().StartsWith(ready.TrimStart('\n'), StringComparison.Ordinal),
                    "native route guidance restores the hotbar instruction when the local cooldown expires");
            }
            finally
            {
                actor.noItems = false;
                transactions.Initialize();
                Main.netMode = readinessMode;
            }
            string genericGuidance = SectLedger.RouteGuidance(DownedBossSystem.EndgameRoute.None);
            string carriedGuidance = SectLedger.RouteGuidance(DownedBossSystem.EndgameRoute.None, actor);
            string preparation = HeavenDaoRouteHint.CurrentPreparation(actor);
            check(preparation.StartsWith(ready.TrimStart('\n'), StringComparison.Ordinal)
                && !preparation.Contains(materialSource, StringComparison.Ordinal) && actor.inventory[0].stack == 1
                && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
                "native route guide reading preserves carried material and skips its acquisition instructions");
            check(guideWithoutMaterial.EndsWith(carriedGuidance.TrimStart('\n'), StringComparison.Ordinal)
                && guideWithoutMaterial.Length > carriedGuidance.Length
                && SectLedger.GetNextGuidance(actor).Contains(carriedGuidance)
                && !SectLedger.GetNextGuidance(actor).Contains(genericGuidance),
                "native ledger beside an altar retains preview instructions without repeating material sources or recipes");
            actor.inventory[0].TurnToAir();
            tile.HasTile = false;
            actor.adjTile[furnaceTile] = false;
            string fullGuidance = SectLedger.RouteGuidance(DownedBossSystem.EndgameRoute.None, actor);
            string stationRecipes = genericGuidance[genericGuidance.IndexOf('\n', 1)..];
            check(fullGuidance == guideWithoutMaterial + stationRecipes,
                "native ledger retains both construction recipes away from an altar with an empty bag");
            check(HeavenDaoRouteHint.CurrentPreparation(actor).StartsWith(Language.GetTextValue("Mods.XianXia.Routes.NeedAltar"), StringComparison.Ordinal)
                && HeavenDaoRouteHint.CurrentPreparation(actor).Contains(fullGuidance, StringComparison.Ordinal),
                "native route guide reading offers both registered construction recipes when the altar and its furnace are absent");
            string altarRecipe = fullGuidance[..fullGuidance.LastIndexOf('\n')];
            var carriedFurnace = new Item(ModContent.ItemType<HeavenFireFurnace>());
            actor.inventory[0] = carriedFurnace;
            var furnaceSnapshot = state.CaptureSnapshot();
            string furnacePlacement = ledger.GetLocalization("Guidance.PlaceCarriedRouteFurnace").Format(
                Lang.GetItemNameValue(carriedFurnace.type), Lang.GetItemNameValue(ModContent.ItemType<DaoSeveringAltar>()));
            check(SectLedger.RouteGuidance(DownedBossSystem.EndgameRoute.None, actor) == altarRecipe + "\n" + furnacePlacement,
                "native ledger retains the altar recipe and explains how to place a carried furnace");
            actor.adjTile[furnaceTile] = true;
            check(SectLedger.RouteGuidance(DownedBossSystem.EndgameRoute.None, actor) == altarRecipe
                && actor.inventory[0] == carriedFurnace && carriedFurnace.stack == 1 && state.CaptureSnapshot() == furnaceSnapshot,
                "native nearby furnace suppresses both its recipe and the carried furnace hint without changing state");
            var carriedAltar = new Item(ModContent.ItemType<DaoSeveringAltar>());
            actor.inventory[0] = carriedAltar;
            var routeSnapshot = state.CaptureSnapshot();
            string placement = "\n" + ledger.GetLocalization("Guidance.PlaceCarriedRouteAltar").Format(Lang.GetItemNameValue(carriedAltar.type));
            check(SectLedger.RouteGuidance(DownedBossSystem.EndgameRoute.None, actor) == guideWithoutMaterial + placement
                && SectLedger.GetNextGuidance(actor).Contains(placement)
                && actor.inventory[0] == carriedAltar && carriedAltar.stack == 1 && state.CaptureSnapshot() == routeSnapshot,
                "native ledger explains how to place a carried altar without spending it or changing progression");
            check(HeavenDaoRouteHint.CurrentPreparation(actor).Contains(placement, StringComparison.Ordinal)
                && !HeavenDaoRouteHint.CurrentPreparation(actor).Contains(fullGuidance, StringComparison.Ordinal),
                "native route guide reading gives placement guidance instead of construction recipes when an altar is carried");
            check(FrameDetail().Contains(placement, StringComparison.Ordinal) && !FrameDetail().Contains(fullGuidance, StringComparison.Ordinal),
                "native frame interaction recommends placing an altar already in the viewer's bag");
            foreach (var route in new[] { DownedBossSystem.EndgameRoute.RebuildHeaven,
                DownedBossSystem.EndgameRoute.SeverHeaven, DownedBossSystem.EndgameRoute.AcceptStarAbyss })
            {
                unselected["chosenRoute"] = (int)route;
                world.LoadWorldData(unselected);
                string routeName = Language.GetTextValue(EndgameRouteTransactions.NameKey(route));
                check(SectLedger.RouteReadiness(actor).Length == 0 && RouteHintReadiness().Length == 0,
                    "native guides suppress readiness once the world route is chosen");
                check(RouteHintTooltip("CurrentRoute") == Language.GetTextValue("Mods.XianXia.RouteGuide.Current", routeName),
                    "native route guide tooltip reads the chosen route from the current world");
                check(RouteMaterialStatus() == Language.GetTextValue(EndgameRouteTransactions.WorldRouteLocked),
                    "native route material tooltip reports the permanent selection lock for each chosen route");
                check(RouteMaterialTooltip("CurrentRoute") == RouteHintTooltip("CurrentRoute")
                    && RouteMaterialTooltip("RouteRewardLocked").Length == 0,
                    "native route material names the same completed world route as the portable guide");
                DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");
                check(RouteMaterialTooltip("CurrentRoute") == RouteHintTooltip("CurrentRoute")
                    && RouteMaterialTooltip("RouteRewardLocked") == Language.GetTextValue(EndgameRouteTransactions.LockedRewardNeedsCore),
                    "native route material names the saved route and explains the missing Core defeat");
                DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
                string description = Language.GetTextValue(EndgameRouteTransactions.NameKey(route) + "Description");
                DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");
                string publicRequirement = description + "\n" + Language.GetTextValue(EndgameRouteTransactions.LockedRewardNeedsCore);
                check(FrameDetail() == publicRequirement && EndgameRouteFrameTile.InteractionDetail(null, route) == publicRequirement,
                    $"native frame shows the public Core requirement for {route} even without a viewer");
                DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
                int reward = route switch
                {
                    DownedBossSystem.EndgameRoute.RebuildHeaven => ModContent.ItemType<RebuiltHeavenHeart>(),
                    DownedBossSystem.EndgameRoute.SeverHeaven => ModContent.ItemType<SeveredHeavenEdge>(),
                    _ => ModContent.ItemType<StarAbyssPact>()
                };
                string crafting = SectLedger.RouteRewardGuidance(route, actor);
                check(crafting.Contains(Lang.GetItemNameValue(reward), StringComparison.Ordinal)
                    && FrameDetail() == description + crafting && ReferenceEquals(actor.inventory[0], carriedAltar)
                    && carriedAltar.stack == 1 && actor.armor[3].IsAir,
                    $"native committed frame interaction gives the registered {route} accessory recipe without granting it");
                check(HeavenDaoRouteHint.CurrentPreparation(actor) == crafting.TrimStart('\n')
                    && HeavenDaoRouteHint.CurrentPreparation(null).Length == 0,
                    $"native portable guide switches to the same {route} accessory guidance as the frame for the viewer");
                actor.dead = true;
                try
                {
                    check(FrameDetail() == description,
                        $"native frame keeps the public {route} description but omits a dead player's recipe guidance");
                }
                finally
                {
                    actor.dead = false;
                }
                actor.armor[3] = new Item(reward);
                check(FrameDetail() == description, $"native frame hides {route} crafting guidance once its reward is equipped");
                check(HeavenDaoRouteHint.CurrentPreparation(actor).Length == 0,
                    $"native portable guide suppresses the {route} recipe when the accessory is already equipped");
                actor.armor[3].TurnToAir();
            }
            unselected["chosenRoute"] = 0;
            world.LoadWorldData(unselected);
            check(RouteHintTooltip("CurrentRoute").Length == 0 && RouteHintReadiness().Length != 0
                && RouteMaterialTooltip("CurrentRoute").Length == 0 && RouteMaterialTooltip("RouteRewardLocked").Length == 0,
                "native route guide restores readiness after loading an uncommitted world");
        }
        finally
        {
            world.LoadWorldData(saved);
            original.Restore(tile);
            actor.Center = center;
            actor.inventory[0] = previousItem;
            actor.inventory[58] = previousMouseSlot;
            actor.inventory[9] = previousLastHotbarSlot;
            actor.inventory[10] = previousFirstBagSlot;
            actor.adjTile[furnaceTile] = previousFurnaceAdjacency;
            state.cultivationStage = stage;
            Main.player[actor.whoAmI] = previousLocalActor;
            Main.myPlayer = previousLocal;
        }
    }
}
