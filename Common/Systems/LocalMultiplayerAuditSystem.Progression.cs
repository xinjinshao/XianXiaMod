using System.IO;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int progressionStep, cooldownSeen;
    private static readonly (string Item, int Stage, int Stack)[][] Steps =
    {
        new[] { ("QiDrawingTalisman", 1, 1), ("QiCondensingPill", 0, 2) },
        new[] { ("QiCondensingPill", 2, 1), ("QiDrawingTalisman", 1, 1) },
        new[] { ("FoundationPill", 2, 2), ("QiCondensingPill", 2, 1) },
        new[] { ("QiCondensingPill", 2, 2), ("FoundationPill", 2, 2) },
        new[] { ("FoundationPill", 3, 1), ("FoundationPill", 3, 1) }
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
            Report($"Loopback progression ready {role}");
            return;
        }
        if (progressionStep >= 4 && !server)
        {
            Main.LocalPlayer.immune = true;
            Main.LocalPlayer.immuneTime = System.Math.Max(2, Main.LocalPlayer.immuneTime);
        }
        if (progressionStep == Steps.Length)
        {
            bool cleared = Main.player.Take(2).All(p =>
                p.GetModPlayer<XianXiaPlayer>().CaptureSnapshot() is
                    { Stage: 3, Timer: 0, TrialStage: 0, Kind: 0, ClearedStages: 8 }
                && p.inventory[0].ModItem?.Name == "FoundationPill" && p.inventory[0].stack == 1);
            matching = cleared ? matching + 1 : 0;
            if (matching == 45)
            {
                Report($"Loopback progression cleared {role} masks=8,8");
                role = null;
            }
            else if (++wormTicks > 2100) FailWipe("minor trials did not clear");
            return;
        }
        if (progressionStep == 4 && !credited)
        {
            if (server)
            {
                Player target = Main.player[0];
                int slot = NPC.NewNPC(target.GetSource_Misc("ProgressionGate"), (int)target.Center.X + 450,
                    (int)target.Center.Y, Mod.Find<ModNPC>("TribulationCloudAvatar").Type, Target: 0);
                if (slot >= Main.maxNPCs) { FailWipe("trial boss spawn"); return; }
                NPC boss = Main.npc[slot];
                boss.StrikeNPC(new NPC.HitInfo { Damage = boss.life + 100, HitDirection = 1 }, noPlayerInteraction: true);
                if (boss.active) { FailWipe("trial boss survived"); return; }
            }
            if (!DownedBossSystem.DownedBosses.Contains("tribulation_cloud_avatar")) return;
            credited = true;
            Report($"Loopback progression gate {role}");
        }
        var step = Steps[progressionStep];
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
            bool trial = spec.Stage == 3
                ? snapshot is { Timer: > 0 and <= 1560, TrialStage: 3, Kind: 1, Intensity: 2 }
                : snapshot.Timer == 0;
            valid &= snapshot.Stage == spec.Stage && trial && snapshot.ClearedStages == 0
                && player.inventory[0].ModItem?.Name == spec.Item && player.inventory[0].stack == spec.Stack;
        }
        if (server) valid &= cooldownSeen == 3;
        matching = valid ? matching + 1 : 0;
        if (matching == 45)
        {
            Report($"Loopback progression {role} step={progressionStep} stages={step[0].Stage},{step[1].Stage} stacks={step[0].Stack},{step[1].Stack}");
            progressionStep++;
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
}
