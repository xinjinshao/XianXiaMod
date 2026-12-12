using System.IO;
using System.Linq;
using System.Collections.Generic;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Players;
using XianXia.Content.Items.Guides;
using XianXia.Content.NPCs.Town;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int progressionStep, cooldownSeen;
    private bool awaitingTrial;
    private int previewOwners;
    private int housingInventoryStep;
    private const int ApprenticePillSlot = 2, ApprenticeCoinSlot = 50;
    private static readonly (string Boss, int Kind, int Duration)[] Trials =
    {
        ("TribulationCloudAvatar", 1, 1560),
        ("AbyssalStarWomb", 1, 1800),
        ("FormlessSwordSoul", 2, 2520),
        ("HeavenTabletGuardian", 3, 3300),
        ("BrokenHeavenInspector", 4, 4440),
        ("OldHeavenDaoCore", 4, 4680)
    };
    private static readonly (string Item, int Stage, int Stack)[][] Steps =
    {
        new[] { ("QiDrawingTalisman", 1, 1), ("QiCondensingPill", 0, 2) },
        new[] { ("QiCondensingPill", 2, 1), ("QiDrawingTalisman", 1, 1) },
        new[] { ("FoundationPill", 2, 2), ("QiCondensingPill", 2, 1) },
        new[] { ("QiCondensingPill", 2, 2), ("FoundationPill", 2, 2) },
        new[] { ("FoundationPill", 3, 1), ("FoundationPill", 3, 1) },
        new[] { ("StarEclipseCrystal", 4, 1), ("StarEclipseCrystal", 4, 1) },
        new[] { ("OldHeavenDaoScroll", 5, 1), ("OldHeavenDaoScroll", 5, 1) },
        new[] { ("HeavenDaoFragment", 6, 1), ("HeavenDaoFragment", 6, 1) },
        new[] { ("Moonbone", 7, 1), ("Moonbone", 7, 1) },
        new[] { ("DaoSeveringDust", 8, 1), ("DaoSeveringDust", 8, 1) }
    };

    private void CheckProgression(bool server)
    {
        if (Main.player.Take(2).Any(p => !p.active || p.dead ||
            server && !p.GetModPlayer<XianXiaPlayer>().NetworkInitialized)) return;
        if (++stable <= 30)
        {
            if (stable != 30) return;
            if (Main.player.Take(2).Any(p => p.GetModPlayer<XianXiaPlayer>().CaptureSnapshot().Stage != 0)
                || DownedBossSystem.DownedBosses.Contains("tribulation_cloud_avatar"))
            {
                FailWipe("unclean progression fixture");
                return;
            }
            if (!CheckProgressionHousing(ready: false)) return;
            housingInventoryStep = 0;
            Report($"Loopback progression ready {role}");
            return;
        }
        if (progressionStep == 0 && !CheckHousingInventory(server)) return;
        if (progressionStep >= 4 && !server)
        {
            Main.LocalPlayer.immune = true;
            Main.LocalPlayer.immuneTime = System.Math.Max(2, Main.LocalPlayer.immuneTime);
        }
        var step = Steps[progressionStep];
        bool apprenticePurchase = File.Exists(Path.Combine(Main.SavePath, "housing-root-give.enabled"));
        bool checkPurchasedPill = apprenticePurchase && progressionStep == 3;
        bool clearPurchasedPillTrial = apprenticePurchase && progressionStep == 4;
        if (checkPurchasedPill && DownedBossSystem.DownedBosses.Contains("tribulation_cloud_avatar"))
        {
            FailWipe("purchased pill denial requires the cloud avatar to remain undefeated");
            return;
        }
        int stage = step[0].Stage;
        var trialSpec = progressionStep >= 4 ? Trials[progressionStep - 4] : default;
        if (awaitingTrial)
        {
            if (trialSpec.Kind == 1 && previewOwners != 3)
            {
                foreach (var projectile in Main.ActiveProjectiles)
                    if (projectile.owner is 0 or 1 && projectile.ModProjectile is
                        global::XianXia.Content.Projectiles.TribulationWarningLineProjectile { PreviewExtension: 96 })
                        previewOwners |= 1 << projectile.owner;
                if (previewOwners == 3) Report($"Loopback personal previews {role} stage={stage} owners=3");
            }
            int mask = (1 << (stage + 1)) - 8;
            bool cleared = Main.player.Take(2).All(p =>
            {
                var snapshot = p.GetModPlayer<XianXiaPlayer>().CaptureSnapshot();
                bool purchaseBuyer = clearPurchasedPillTrial && p.whoAmI == 0;
                return snapshot.Stage == stage && snapshot.Timer == 0 && snapshot.TrialStage == 0
                    && snapshot.Kind == 0 && snapshot.Intensity == 0 && snapshot.ClearedStages == mask
                    && snapshot.Comprehension == stage - 2 && snapshot.Attempts == 0
                    && p.inventory[0].ModItem?.Name == step[0].Item && p.inventory[0].stack == (purchaseBuyer ? 2 : 1)
                    && (!clearPurchasedPillTrial || p.inventory[ApprenticePillSlot].IsAir)
                    && (!purchaseBuyer || p.inventory[ApprenticeCoinSlot].IsAir);
            });
            matching = cleared ? matching + 1 : 0;
            if (matching == 45)
            {
                if (trialSpec.Kind == 1 && previewOwners != 3)
                {
                    FailWipe($"missing personal previews stage={stage} owners={previewOwners}");
                    return;
                }
                if (clearPurchasedPillTrial && !server && !CheckPurchasedTrialGuidance(active: false))
                    return;
                previewOwners = 0;
                Report($"Loopback progression cleared {role} stage={stage} masks={mask},{mask} ticks={wormTicks}");
                if (++progressionStep == Steps.Length) role = null;
                credited = awaitingTrial = false;
                matching = wormTicks = 0;
            }
            else if (++wormTicks > trialSpec.Duration + 480) FailWipe($"trial {stage} did not clear");
            return;
        }
        if (progressionStep >= 4 && !credited)
        {
            if (server)
            {
                if (clearPurchasedPillTrial && !File.Exists(Path.Combine(Main.SavePath, "apprentice-trial-gate.enabled")))
                    return;
                // Stage only vanilla prerequisites in the disposable world. Mod flags come from OnKill.
                if (stage == 4) Main.hardMode = true;
                if (stage == 5) NPC.downedPlantBoss = true;
                if (stage == 6) NPC.downedGolemBoss = true;
                if (stage == 7) NPC.downedMoonlord = true;
                Player target = Main.player[0];
                int slot = NPC.NewNPC(target.GetSource_Misc("ProgressionGate"), (int)target.Center.X + 450,
                    (int)target.Center.Y, Mod.Find<ModNPC>(trialSpec.Boss).Type, Target: 0);
                if (slot >= Main.maxNPCs) { FailWipe("trial boss spawn"); return; }
                NPC boss = Main.npc[slot];
                boss.StrikeNPC(new NPC.HitInfo { Damage = boss.life + 100, HitDirection = 1 }, noPlayerInteraction: true);
                if (boss.active) { FailWipe("trial boss survived"); return; }
            }
            if (!DownedBossSystem.DownedBosses.Contains(CultivationRules.GetRequiredBoss((CultivationStage)stage))) return;
            credited = true;
            Report($"Loopback progression gate {role} stage={stage}");
        }
        if (!server && !matched && File.Exists(Path.Combine(Main.SavePath, $"use-{progressionStep}.enabled")))
        {
            Player actor = Main.LocalPlayer;
            var file = Main.ActivePlayerFileData;
            if (file.IsCloudSave || file.Player != actor || actor.whoAmI > 1 ||
                Path.GetFullPath(file.Path) != Path.GetFullPath(Path.Combine(Main.SavePath, "Players", role + ".plr")))
            {
                FailWipe("unexpected progression character");
                return;
            }
            var spec = step[actor.whoAmI];
            bool usePurchasedPill = (checkPurchasedPill || clearPurchasedPillTrial) && actor.whoAmI == 0;
            actor.selectedItem = usePurchasedPill ? ApprenticePillSlot : 0;
            if (!usePurchasedPill)
            {
                actor.inventory[0] = new Item(Mod.Find<ModItem>(spec.Item).Type, 2);
                NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, actor.whoAmI, 0);
            }
            NetMessage.SendData(MessageID.PlayerControls, -1, -1, null, actor.whoAmI);
            Item held = actor.HeldItem;
            if (held.ModItem.CanUseItem(actor) != (spec.Stack == 1))
            {
                FailWipe($"unexpected local gate {spec.Item}");
                return;
            }
            // Send a duplicate and deliberately bypass the local gate for denied requests.
            if (spec.Stack == 1) held.ModItem.UseItem(actor);
            else CultivationItemTransactions.RequestIfMultiplayer(actor, held);
            CultivationItemTransactions.RequestIfMultiplayer(actor, held);
            matched = true;
        }
        bool valid = server || matched;
        for (int index = 0; index < 2; index++)
        {
            Player player = Main.player[index];
            var state = player.GetModPlayer<XianXiaPlayer>();
            if (server && state.ProgressionItemCooldown > 0) cooldownSeen |= 1 << index;
            var snapshot = state.CaptureSnapshot();
            var spec = step[index];
            bool trial = spec.Stage >= 3
                ? snapshot.Timer > 0 && snapshot.Timer <= trialSpec.Duration && snapshot.TrialStage == spec.Stage
                    && snapshot.Kind == trialSpec.Kind && snapshot.Intensity == spec.Stage - 1
                    && snapshot.ClearedStages == (1 << spec.Stage) - 8
                : snapshot.Timer == 0 && snapshot.ClearedStages == 0;
            var expectedStock = (checkPurchasedPill || clearPurchasedPillTrial) && index == 0 ? Steps[2][0] : spec;
            valid &= snapshot.Stage == spec.Stage && trial
                && player.inventory[0].ModItem?.Name == expectedStock.Item && player.inventory[0].stack == expectedStock.Stack;
        }
        if (server) valid &= cooldownSeen == 3;
        if (apprenticePurchase && progressionStep is 2 or 3)
        {
            Item purchased = Main.player[0].inventory[ApprenticePillSlot];
            valid &= purchased.ModItem?.Name == "FoundationPill" && purchased.stack == 1
                && Main.player[0].inventory[ApprenticeCoinSlot].IsAir && Main.player[1].inventory[ApprenticePillSlot].IsAir;
        }
        if (clearPurchasedPillTrial)
            valid &= Main.player[0].inventory[ApprenticePillSlot].IsAir
                && Main.player[0].inventory[ApprenticeCoinSlot].IsAir && Main.player[1].inventory[ApprenticePillSlot].IsAir;
        matching = valid ? matching + 1 : 0;
        if (matching == 45)
        {
            if (progressionStep == 0 && !CheckProgressionHousing(ready: true)) return;
            if (!server && progressionStep is 1 or 2 && !CheckProgressionPillStock(step[Main.myPlayer].Stage))
                return;
            if (checkPurchasedPill)
                Report($"Loopback progression apprentice purchase preserved {role}");
            if (clearPurchasedPillTrial)
            {
                if (!server && !CheckPurchasedTrialGuidance(active: true))
                    return;
                Report($"Loopback progression apprentice purchase consumed {role}");
            }
            Report($"Loopback progression {role} step={progressionStep} stages={step[0].Stage},{step[1].Stage} stacks={step[0].Stack},{step[1].Stack}");
            if (progressionStep >= 4) awaitingTrial = true;
            else progressionStep++;
            matched = false;
            matching = cooldownSeen = wormTicks = 0;
        }
        else if (++wormTicks > 600)
        {
            string details = string.Join(" ", Main.player.Take(2).Select(p =>
                $"{p.name}/{p.GetModPlayer<XianXiaPlayer>().cultivationStage}/{p.inventory[0].ModItem?.Name}/{p.inventory[0].stack}"));
            FailWipe($"progression {progressionStep} cooldown={cooldownSeen} {details}");
        }
    }

    private bool CheckPurchasedTrialGuidance(bool active)
    {
        Player viewer = Main.LocalPlayer;
        var ledger = ModContent.GetInstance<SectLedger>();
        string activeTrial = ledger.GetLocalization("Guidance.ActiveTribulation").Value;
        string minorAdvice = Language.GetTextValue("Mods.XianXia.CultivationStatus.MinorTrialAdvice");
        string guidance = SectLedger.GetNextGuidance(viewer);
        string next = Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Next",
            CultivationStatusText.StageName(CultivationStage.GoldenCore),
            Lang.GetItemNameValue(Mod.Find<ModItem>("StarEclipseCrystal").Type));
        string culture = Language.ActiveCulture.Name;
        bool chinese = culture == "zh-Hans";
        static bool HasChineseText(string text) => text.Any(character => character is >= '\u4e00' and <= '\u9fff');
        if (guidance.Contains(activeTrial, System.StringComparison.Ordinal) != active
            || guidance.Contains("\n" + minorAdvice, System.StringComparison.Ordinal) != active
            || !active && !SectLedger.GetPreparation(viewer).StartsWith(next + "\n", System.StringComparison.Ordinal)
            || activeTrial.Contains("Mods.XianXia.") || minorAdvice.Contains("Mods.XianXia.") || next.Contains("Mods.XianXia.")
            || HasChineseText(activeTrial) != chinese || HasChineseText(minorAdvice) != chinese || HasChineseText(next) != chinese)
        {
            FailWipe($"unexpected purchased Foundation trial ledger guidance active={active}");
            return false;
        }
        Report($"Loopback progression apprentice ledger {role} culture={culture} phase={(active ? "active" : "cleared")}");
        return true;
    }

    private bool CheckProgressionPillStock(int expectedStage)
    {
        int apprentice = ModContent.NPCType<HerbSectApprentice>();
        int condensation = Mod.Find<ModItem>("QiCondensingPill").Type;
        int foundation = Mod.Find<ModItem>("FoundationPill").Type;
        var resident = new NPC();
        resident.SetDefaults(apprentice);
        var shop = NPCShopDatabase.AllShops.OfType<NPCShop>().Single(entry => entry.NpcType == apprentice && entry.Name == "Shop");
        var stock = new List<Item>();
        shop.FillShop(stock, resident);
        var shelf = new Chest();
        stock.CopyTo(shelf.item, 0);
        NPCLoader.ModifyActiveShop(resident, shop.Name, shelf.item);

        bool unlocked = expectedStage >= (int)HerbSectApprentice.FoundationPillStage;
        const string prefix = "Mods.XianXia.TownGuidance.ShopStock.";
        string pill = Lang.GetItemNameValue(foundation);
        string available = Language.GetTextValue(prefix + "Available", pill);
        string locked = Language.GetTextValue(prefix + "RealmRequirement", pill,
            CultivationStatusText.StageName(HerbSectApprentice.FoundationPillStage));
        string dialogue = resident.ModNPC.GetChat();
        if (shelf.item.Count(item => item?.type == condensation) != 1
            || shelf.item.Count(item => item?.type == foundation) != (unlocked ? 1 : 0)
            || dialogue.Contains(available, System.StringComparison.Ordinal) != unlocked
            || dialogue.Contains(locked, System.StringComparison.Ordinal) == unlocked
            || available.StartsWith(prefix, System.StringComparison.Ordinal) || locked.StartsWith(prefix, System.StringComparison.Ordinal))
        {
            FailWipe($"unexpected local apprentice stock or dialogue at stage {expectedStage}");
            return false;
        }
        Report($"Loopback progression apprentice {role} step={progressionStep} foundation={(unlocked ? 1 : 0)}");
        if (unlocked && progressionStep == 1 && File.Exists(Path.Combine(Main.SavePath, "housing-root-give.enabled")))
            return BuyProgressionFoundationPill(resident, shelf, foundation);
        return true;
    }

    private bool BuyProgressionFoundationPill(NPC resident, Chest shelf, int foundation)
    {
        Player buyer = Main.LocalPlayer;
        const int destination = ApprenticePillSlot, coinSlot = ApprenticeCoinSlot;
        int index = System.Array.FindIndex(shelf.item, item => item?.type == foundation);
        if (!Main.mouseItem.IsAir || !buyer.inventory[destination].IsAir || !buyer.inventory[coinSlot].IsAir)
        {
            FailWipe("apprentice purchase requires empty cursor, destination and coin slot");
            return false;
        }

        int previousShop = Main.npcShop;
        int talk = buyer.talkNPC;
        int npcSlot = System.Array.FindIndex(Main.npc, 0, Main.maxNPCs, npc => !npc.active);
        if (npcSlot < 0)
        {
            FailWipe("apprentice purchase requires an unused local NPC slot");
            return false;
        }
        NPC previousResident = Main.npc[npcSlot];
        var previous = (Main.mouseLeft, Main.mouseLeftRelease, Main.stackSplit, Main.mouseItem,
            Main.oldNPCShop, Main.instance.shop[1], Main.shopSellbackHelper, buyer.currentShoppingSettings);
        try
        {
            resident.whoAmI = npcSlot;
            resident.Center = buyer.Center;
            Main.npc[npcSlot] = resident;
            buyer.SetTalkNPC(npcSlot, false);
            Main.SetNPCShopIndex(1);
            Main.instance.shop[1] = shelf;
            Main.shopSellbackHelper = new ItemShopSellbackHelper();
            buyer.currentShoppingSettings = new ShoppingSettings { PriceAdjustment = 1.0 };
            buyer.GetItemExpectedPrice(shelf.item[index], out _, out long quote);
            if (quote != Item.buyPrice(silver: 10))
            {
                FailWipe($"unexpected neutral Foundation Pill quote {quote}");
                return false;
            }
            Main.mouseItem = new Item();
            Main.mouseLeft = Main.mouseLeftRelease = true;
            Main.stackSplit = 0;
            ItemSlot.LeftClick(shelf.item, ItemSlot.Context.ShopItem, index);
            if (!Main.mouseItem.IsAir)
            {
                FailWipe("unfunded apprentice purchase produced a pill");
                return false;
            }
            buyer.inventory[coinSlot] = new Item(ItemID.SilverCoin, 10);
            Main.mouseLeft = Main.mouseLeftRelease = true;
            Main.stackSplit = 0;
            ItemSlot.LeftClick(shelf.item, ItemSlot.Context.ShopItem, index);
            if (Main.mouseItem.type != foundation || Main.mouseItem.stack != 1 || !buyer.inventory[coinSlot].IsAir)
            {
                FailWipe($"apprentice purchase mismatch cursor={Main.mouseItem.type}/{Main.mouseItem.stack} coins={buyer.inventory[coinSlot].stack}");
                return false;
            }
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(buyer.inventory, ItemSlot.Context.InventoryItem, destination);
            if (!Main.mouseItem.IsAir || buyer.inventory[destination].type != foundation || buyer.inventory[destination].stack != 1)
            {
                FailWipe("purchased pill did not move to the buyer's inventory");
                return false;
            }
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, buyer.whoAmI, destination);
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, buyer.whoAmI, coinSlot);
            Report($"Loopback progression apprentice purchase {role} quote={quote}");
            return true;
        }
        finally
        {
            buyer.SetTalkNPC(talk, false);
            Main.npc[npcSlot] = previousResident;
            Main.SetNPCShopIndex(previousShop);
            (Main.mouseLeft, Main.mouseLeftRelease, Main.stackSplit, Main.mouseItem, Main.oldNPCShop,
                Main.instance.shop[1], Main.shopSellbackHelper, buyer.currentShoppingSettings) = previous;
        }
    }

    private bool CheckHousingInventory(bool server)
    {
        if (housingInventoryStep >= 2) return true;
        string action = housingInventoryStep == 0 ? "give" : "remove";
        if (!File.Exists(Path.Combine(Main.SavePath, $"housing-root-{action}.enabled"))) return housingInventoryStep == 0;

        const int slot = 1;
        Player owner = Main.player[0];
        int root = Mod.Find<ModItem>("GreenwoodRoot").Type;
        bool ready = housingInventoryStep == 0;
        if (!server && Main.LocalPlayer == owner)
        {
            owner.inventory[slot] = ready ? new Item(root) : new Item();
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, owner.whoAmI, slot);
        }
        if (ready ? owner.inventory[slot].type != root : !owner.inventory[slot].IsAir) return false;
        if (owner.GetModPlayer<XianXiaPlayer>().cultivationStage != CultivationStage.None)
        {
            FailWipe("apprentice inventory probe unexpectedly acquired a realm");
            return false;
        }
        if (!CheckProgressionHousing(ready, "root-" + action)) return false;
        housingInventoryStep++;
        return false;
    }

    private bool CheckProgressionHousing(bool ready, string sample = null)
    {
        var apprentice = ModContent.GetInstance<HerbSectApprentice>();
        Player viewer = Main.player[1];
        var ledger = ModContent.GetInstance<SectLedger>();
        string vendor = Lang.GetNPCNameValue(apprentice.Type);
        string expected = ready ? ledger.GetLocalization("Guidance.CommissionHousingReady").Format(vendor)
            : ledger.GetLocalization("Guidance.CommissionStageOrItem").Format(vendor,
                CultivationStatusText.StageName(CultivationStage.QiAwakening),
                Lang.GetItemNameValue(Mod.Find<ModItem>("GreenwoodRoot").Type));
        if (apprentice.CanMoveInFor(viewer) || SectLedger.CommissionHousing(apprentice, viewer) != expected)
        {
            FailWipe($"unexpected apprentice housing guidance before personal eligibility: ready={ready}");
            return false;
        }
        Report($"Loopback progression housing {role} {sample ?? (ready ? "ready" : "locked")}");
        return true;
    }
}
