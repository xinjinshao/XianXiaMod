using System.IO;
using System.Linq;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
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
                return snapshot.Stage == stage && snapshot.Timer == 0 && snapshot.TrialStage == 0
                    && snapshot.Kind == 0 && snapshot.Intensity == 0 && snapshot.ClearedStages == mask
                    && snapshot.Comprehension == stage - 2 && snapshot.Attempts == 0
                    && p.inventory[0].ModItem?.Name == step[0].Item && p.inventory[0].stack == 1;
            });
            matching = cleared ? matching + 1 : 0;
            if (matching == 45)
            {
                if (trialSpec.Kind == 1 && previewOwners != 3)
                {
                    FailWipe($"missing personal previews stage={stage} owners={previewOwners}");
                    return;
                }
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
            actor.selectedItem = 0;
            actor.inventory[0] = new Item(Mod.Find<ModItem>(spec.Item).Type, 2);
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, actor.whoAmI, 0);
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
            valid &= snapshot.Stage == spec.Stage && trial
                && player.inventory[0].ModItem?.Name == spec.Item && player.inventory[0].stack == spec.Stack;
        }
        if (server) valid &= cooldownSeen == 3;
        matching = valid ? matching + 1 : 0;
        if (matching == 45)
        {
            if (progressionStep == 0 && !CheckProgressionHousing(ready: true)) return;
            if (!server && progressionStep is 1 or 2 && !CheckProgressionPillStock(step[Main.myPlayer].Stage))
                return;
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
        return true;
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
