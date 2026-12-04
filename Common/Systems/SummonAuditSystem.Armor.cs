using System;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Players;
using XianXia.Content.Items.Armor;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditArmorPreview(Action<bool, string> check)
    {
        foreach (int type in new[] { ModContent.ItemType<SpiritweaveHood>(), ModContent.ItemType<SpiritweaveRobe>(), ModContent.ItemType<SpiritweaveLeggings>(),
            ModContent.ItemType<FurnaceguardHelmet>(), ModContent.ItemType<FurnaceguardBreastplate>(), ModContent.ItemType<FurnaceguardGreaves>() }) {
            var item = new Item(); item.SetDefaults(type);
            var lines = new System.Collections.Generic.List<TooltipLine>(); item.ModItem.ModifyTooltips(lines);
            bool spiritweave = item.ModItem is SpiritweaveArmor;
            string bonus = spiritweave ? SpiritweaveHood.BonusText() : FurnaceguardHelmet.BonusText();
            check(lines.Count == 1 && lines[0].Text.Contains(bonus) && !lines[0].Text.Contains("Mods.XianXia.") && !lines[0].Text.Contains("{0}"),
                "native each unworn cultivation armor piece previews its actual formatted complete-set tradeoff");
            var actor = new Player { active = true }; actor.GetDamage(DamageClass.Generic) = StatModifier.Default;
            var state = actor.GetModPlayer<XianXiaPlayer>(); state.spiritualEnergyCostMultiplier = 1f;
            if (spiritweave) ModContent.GetInstance<SpiritweaveHood>().UpdateArmorSet(actor);
            else ModContent.GetInstance<FurnaceguardHelmet>().UpdateArmorSet(actor);
            check(actor.setBonus == bonus, "native armor preview and active set bonus share exactly the same localized formatter");
        }
    }

    private static void AuditArmorDamageBaseline(Action<bool, string> check)
    {
        Player previous = Main.player[0]; var text = Main.combatText; var random = Main.rand;
        int oldMode = Main.netMode, oldLocal = Main.myPlayer, oldDifficulty = Main.GameMode;
        var rows = new System.Collections.Generic.List<object>();
        int[][] sets = {
            new[] { 0, 0, 0 }, new int[] { ItemID.IronHelmet, ItemID.IronChainmail, ItemID.IronGreaves },
            new[] { ModContent.ItemType<SpiritweaveHood>(), ModContent.ItemType<SpiritweaveRobe>(), ModContent.ItemType<SpiritweaveLeggings>() },
            new[] { ModContent.ItemType<FurnaceguardHelmet>(), ModContent.ItemType<FurnaceguardBreastplate>(), ModContent.ItemType<FurnaceguardGreaves>() }
        };
        string[] names = { "none", "vanilla iron", "Spiritweave", "Furnaceguard" };
        try {
            Main.netMode = NetmodeID.SinglePlayer; Main.myPlayer = 0;
            Main.combatText = Enumerable.Range(0, 100).Select(_ => new CombatText { active = true }).ToArray();
            foreach (int difficulty in new[] { 0, 1, 2 }) foreach (int incoming in new[] { 50, 200 }) {
                Main.GameMode = difficulty; int naked = 0, iron = 0;
                for (int set = 0; set < sets.Length; set++) {
                    Main.rand = new Terraria.Utilities.UnifiedRandom(20261017);
                    var actor = new Player { whoAmI = 0, active = true }; Main.player[0] = actor;
                    for (int i = 0; i < 3; i++) actor.armor[i].SetDefaults(sets[set][i]);
                    actor.ResetEffects(); actor.UpdateEquips(0);
                    actor.head = actor.armor[0].headSlot; actor.body = actor.armor[1].bodySlot; actor.legs = actor.armor[2].legSlot;
                    actor.UpdateArmorSets(0);
                    actor.statLife = actor.statLifeMax2 = 10000; actor.immune = false; actor.immuneTime = 0; Array.Clear(actor.hurtCooldowns);
                    actor.Hurt(Terraria.DataStructures.PlayerDeathReason.ByCustomReason(Terraria.Localization.NetworkText.FromLiteral("XianXia armor damage audit")), incoming, 0, quiet: true, dodgeable: false);
                    int lost = 10000 - actor.statLife;
                    check(lost > 0 && lost <= incoming && !actor.dead, "native armor baseline uses a surviving player and bounded actual health loss");
                    if (set == 0) naked = lost;
                    else check(lost < naked, "native functional armor reduces actual health loss against identical incoming damage");
                    if (set == 1) { iron = lost; check(actor.statDefense == 9, "native vanilla iron baseline includes its two-defense armor set bonus"); }
                    if (set == 3) check(lost < iron, "native Furnaceguard protection exceeds vanilla iron in this controlled incoming-hit baseline");
                    rows.Add(new { difficulty, incoming, armor = names[set], defense = (int)actor.statDefense, endurance = actor.endurance, healthLost = lost });
                }
            }
            string directory = System.IO.Path.Combine(Main.SavePath, "XianXia"); System.IO.Directory.CreateDirectory(directory);
            System.IO.File.WriteAllText(System.IO.Path.Combine(directory, "armor-damage-baseline.json"), System.Text.Json.JsonSerializer.Serialize(new {
                schema = 1, rows, limitations = "Native reset/equip/armor-set and Hurt calls with fixed RNG and occupied hit-text slots; no world/player update, live clients, DPS, mobility or balance acceptance."
            }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        } finally { Main.player[0] = previous; Main.combatText = text; Main.rand = random; Main.netMode = oldMode; Main.myPlayer = oldLocal; Main.GameMode = oldDifficulty; }
        check(Main.player[0] == previous && Main.combatText == text && Main.rand == random && Main.netMode == oldMode && Main.myPlayer == oldLocal && Main.GameMode == oldDifficulty,
            "native armor damage baseline restores player random text and difficulty contexts");
    }

    private static void AuditFurnaceguardArmor(Action<bool, string> check)
    {
        int[] types = { ModContent.ItemType<FurnaceguardHelmet>(), ModContent.ItemType<FurnaceguardBreastplate>(), ModContent.ItemType<FurnaceguardGreaves>() };
        int[] vanilla = { ItemID.IronHelmet, ItemID.IronChainmail, ItemID.IronGreaves };
        int[] defense = { 3, 5, 4 }, bars = { 6, 10, 8 }, slag = { 8, 12, 10 };
        for (int i = 0; i < 3; i++) {
            var item = new Item(); item.SetDefaults(types[i]);
            check(item.defense == defense[i] && !item.vanity && (i == 0 ? item.headSlot : i == 1 ? item.bodySlot : item.legSlot) >= 0,
                "native Furnaceguard piece has its functional defense and independent equip slot");
            check(ItemIO.Load(ItemIO.Save(item)).type == item.type && item.Clone().defense == item.defense,
                "native Furnaceguard serialization and cloning preserve item identity");
            var recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => !entry.Disabled && entry.createItem.type == types[i]);
            check(recipe.createItem.stack == 1 && recipe.requiredTile.Contains(ModContent.TileType<Content.Tiles.Stations.ArtifactForgeTile>())
                && recipe.requiredItem.Any(entry => entry.type == ItemID.IronBar && entry.stack == bars[i])
                && recipe.requiredItem.Any(entry => entry.type == ModContent.ItemType<FurnaceSlagIron>() && entry.stack == slag[i])
                && recipe.requiredItem.Any(entry => entry.type == ModContent.ItemType<OldFurnaceEmber>() && entry.stack == 1),
                "native Furnaceguard recipe preserves all advertised costs and station");
            check(recipe.acceptedGroups.Contains(RecipeGroupID.IronBar) && recipe.AcceptedByItemGroups(ItemID.LeadBar, ItemID.IronBar),
                "native Furnaceguard crafting accepts lead bars as the vanilla iron alternative");
        }
        Player previous = Main.player[0]; int oldMode = Main.netMode, oldLocal = Main.myPlayer;
        try {
            foreach (int mode in new[] { NetmodeID.SinglePlayer, NetmodeID.Server, NetmodeID.MultiplayerClient }) for (int mask = 0; mask < 8; mask++) {
                Main.netMode = mode; Main.myPlayer = 0;
                var actor = new Player { active = true, whoAmI = 0 }; Main.player[0] = actor;
                var state = actor.GetModPlayer<XianXiaPlayer>();
                for (int i = 0; i < 3; i++) actor.armor[i].SetDefaults((mask & (1 << i)) != 0 ? types[i] : vanilla[i]);
                actor.ResetEffects(); actor.UpdateEquips(0); actor.UpdateArmorSets(0);
                bool full = mask == 7;
                check(Math.Abs(actor.endurance - (full ? 0.05f : 0f)) < 0.0001f
                    && Math.Abs(actor.moveSpeed - (full ? 0.9f : 1f)) < 0.0001f && state.GetSpiritualEnergyCost(100) == (full ? 110 : 100),
                    "native Furnaceguard full set grants protection with both mobility and energy penalties; mixed sets do not");
                check(Math.Abs(actor.GetDamage(DamageClass.Generic).ApplyTo(100) - 100) < 0.01f,
                    "native Furnaceguard does not increase generic damage");
                if (full) {
                    check(actor.statDefense == 12 && !string.IsNullOrWhiteSpace(actor.setBonus) && !actor.setBonus.Contains("{0}"),
                        "native Furnaceguard provides twelve defense and formatted localized tradeoff text");
                    actor.ResetEffects(); actor.UpdateEquips(0); actor.UpdateArmorSets(0);
                    check(Math.Abs(actor.endurance - 0.05f) < 0.0001f && Math.Abs(actor.moveSpeed - 0.9f) < 0.0001f && state.GetSpiritualEnergyCost(100) == 110,
                        "native repeated equipment frame does not stack Furnaceguard bonuses or penalties");
                }
            }
        } finally { Main.player[0] = previous; Main.netMode = oldMode; Main.myPlayer = oldLocal; }
        check(Main.player[0] == previous && Main.netMode == oldMode && Main.myPlayer == oldLocal, "native Furnaceguard audit restores occupant and authority context");
    }

    private static void AuditSpiritweaveFrames(Action<bool, string> check)
    {
        Player previous = Main.player[0]; int oldMode = Main.netMode, oldLocal = Main.myPlayer;
        int[] types = { ModContent.ItemType<SpiritweaveHood>(), ModContent.ItemType<SpiritweaveRobe>(), ModContent.ItemType<SpiritweaveLeggings>() };
        try {
            foreach (int mode in new[] { NetmodeID.SinglePlayer, NetmodeID.Server, NetmodeID.MultiplayerClient }) {
                Main.netMode = mode; Main.myPlayer = 0;
                var actor = new Player { whoAmI = 0, active = true }; Main.player[0] = actor;
                var state = actor.GetModPlayer<XianXiaPlayer>();
                for (int phase = 0; phase < 4; phase++) {
                    for (int i = 0; i < 3; i++) actor.armor[i].SetDefaults(types[i]);
                    if (phase == 2) actor.armor[1].SetDefaults(ItemID.WoodBreastplate);
                    if (phase == 3) for (int i = 0; i < 3; i++) { actor.armor[i].TurnToAir(); actor.armor[10 + i].SetDefaults(types[i]); }
                    actor.ResetEffects(); actor.UpdateEquips(0); actor.UpdateArmorSets(0);
                    bool full = phase < 2;
                    check(state.spiritualEnergyRegenBonus == (full ? 1 : 0) && state.GetSpiritualEnergyCost(100) == (full ? 92 : 100),
                        "native reset/equipment/set sequence refreshes Spiritweave sustain without stacking and removes it on mixed/vanity-only equipment");
                    check(Math.Abs(actor.GetDamage(DamageClass.Generic).ApplyTo(100) - (full ? 90 : 100)) < 0.01f,
                        "native equipment frame removes the Spiritweave damage penalty when the functional set is broken");
                    if (full) check(actor.statDefense == 4, "native equipment frame adds exactly four defense from the complete Spiritweave set");
                }
            }
        } finally { Main.player[0] = previous; Main.netMode = oldMode; Main.myPlayer = oldLocal; }
        check(ReferenceEquals(Main.player[0], previous) && Main.netMode == oldMode && Main.myPlayer == oldLocal,
            "native Spiritweave equipment frame audit restores occupant and authority contexts");
    }

    private static void AuditSpiritweaveArmor(Action<bool, string> check)
    {
        int[] types = { ModContent.ItemType<SpiritweaveHood>(), ModContent.ItemType<SpiritweaveRobe>(), ModContent.ItemType<SpiritweaveLeggings>() };
        int[] vanilla = { ItemID.WoodHelmet, ItemID.WoodBreastplate, ItemID.WoodGreaves };
        int[] defense = { 1, 2, 1 }, wood = { 16, 24, 20 }, gel = { 6, 10, 8 }, stone = { 2, 4, 3 };
        for (int i = 0; i < types.Length; i++) {
            var item = new Item(); item.SetDefaults(types[i]);
            int slot = i == 0 ? item.headSlot : i == 1 ? item.bodySlot : item.legSlot;
            check(slot >= 0 && item.defense == defense[i] && !item.vanity && item.maxStack == 1,
                "native Spiritweave piece has functional armor defaults and a registered equip slot");
            Item restored = ItemIO.Load(ItemIO.Save(item)); Item clone = item.Clone();
            check(restored.type == item.type && restored.defense == item.defense && clone.type == item.type && clone.defense == item.defense,
                "native Spiritweave item serialization and cloning preserve armor identity");
            var recipes = Main.recipe.Take(Recipe.numRecipes).Where(recipe => !recipe.Disabled && recipe.createItem.type == types[i]).ToArray();
            int stoneType = ModContent.ItemType<LowGradeSpiritStone>(), gelType = ModContent.ItemType<SpiritGel>();
            check(recipes.Length == (i == 1 ? 2 : 1) && recipes.Any(recipe => recipe.requiredTile.Contains(TileID.WorkBenches)
                && recipe.acceptedGroups.Contains(RecipeGroupID.Wood)
                && recipe.requiredItem.Any(ingredient => ingredient.type == ItemID.Wood && ingredient.stack == wood[i])
                && recipe.requiredItem.Any(ingredient => ingredient.type == gelType && ingredient.stack == gel[i])
                && recipe.requiredItem.Any(ingredient => ingredient.type == stoneType && ingredient.stack == stone[i])),
                "native Spiritweave finalized recipe has its advertised materials and vanilla wood alternatives");
            if (i == 1)
            {
                int scaleType = ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.SpiritVeinScale>();
                check(recipes.Any(recipe => recipe.createItem.stack == 1 && recipe.requiredTile.Contains(TileID.WorkBenches)
                    && recipe.acceptedGroups.Contains(RecipeGroupID.Wood) && recipe.requiredItem.Count == 3
                    && recipe.requiredItem.Any(item => item.type == ItemID.Wood && item.stack == 24)
                    && recipe.requiredItem.Any(item => item.type == scaleType && item.stack == 8)
                    && recipe.requiredItem.Any(item => item.type == gelType && item.stack == 4)),
                    "native wyrm scales provide an additional workbench recipe for the existing robe");
            }
        }
        int oldMode = Main.netMode;
        try {
            foreach (int mode in new[] { NetmodeID.SinglePlayer, NetmodeID.Server, NetmodeID.MultiplayerClient }) for (int mask = 0; mask < 8; mask++) {
                Main.netMode = mode;
                var actor = new Player { active = true };
                var state = actor.GetModPlayer<XianXiaPlayer>(); state.spiritualEnergyRegenBonus = 0; state.spiritualEnergyCostMultiplier = 1f;
                actor.GetDamage(DamageClass.Generic) = StatModifier.Default;
                for (int i = 0; i < 3; i++) actor.armor[i].SetDefaults((mask & (1 << i)) != 0 ? types[i] : vanilla[i]);
                ItemLoader.UpdateArmorSet(actor, actor.armor[0], actor.armor[1], actor.armor[2]);
                bool full = mask == 7;
                check(state.spiritualEnergyRegenBonus == (full ? 1 : 0) && state.GetSpiritualEnergyCost(100) == (full ? 92 : 100),
                    "native armor dispatcher applies energy sustain only to the complete three-piece set in each authority mode");
                check(Math.Abs(actor.GetDamage(DamageClass.Generic).ApplyTo(100) - (full ? 90 : 100)) < 0.01f,
                    "native Spiritweave full-set damage tradeoff applies once and mixed vanilla armor has no bonus or penalty");
                if (full) check(!string.IsNullOrWhiteSpace(actor.setBonus) && !actor.setBonus.Contains("{0}") && !actor.setBonus.Contains("Mods.XianXia."),
                    "native complete armor set displays formatted localized sustain and damage tradeoff");
            }
        } finally { Main.netMode = oldMode; }
        check(Main.netMode == oldMode, "native Spiritweave audit restores authority mode");
    }
}
