using System.IO;
using Microsoft.Xna.Framework;
using System.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Items.Accessories;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Enemies;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int tideStep, tideStoneBaseline;
    private readonly int[,] tideInventoryBaseline = new int[2, 4];

    private static int[] TideRewardTypes() => new[]
    {
        ModContent.ItemType<SpiritTidePearl>(), ModContent.ItemType<SpiritHerbSeeds>(),
        ModContent.ItemType<QiRecoveryPill>(), ModContent.ItemType<LowGradeSpiritStone>()
    };

    private void CheckTidePickup(bool server, int[] types)
    {
        if (!server && Main.myPlayer == 0)
        {
            // Follow the existing world items and let Terraria pick them up.
            foreach (var item in Main.ActiveItems)
            {
                if (item.Center.Y >= 800 || System.Array.IndexOf(types, item.type) < 0) continue;
                Main.LocalPlayer.Center = item.Center;
                Main.LocalPlayer.velocity = Vector2.Zero;
                break;
            }
        }

        foreach (var item in Main.ActiveItems)
            if (item.Center.Y < 800 && System.Array.IndexOf(types, item.type) >= 0) return;

        int[] expected = { 1, 5, 2, 20 };
        for (int player = 0; player < 2; player++)
        for (int i = 0; i < types.Length; i++)
        {
            int delta = RewardCount(player, types[i]) - tideInventoryBaseline[player, i];
            if (delta != (player == 0 ? expected[i] : 0)) return;
        }
        if (++stable < 35) return;
        Report($"Loopback tide pickup {role} collector=1,5,2,20 observer=0,0,0,0");
        role = null;
    }
    private static readonly (int Wave, int Kills)[] TideSteps =
        { (1,0), (1,5), (1,5), (1,5), (2,0), (3,0), (0,0), (1,0), (0,0) };

    private void CheckTide(bool server)
    {
        if (!server)
        {
            Main.LocalPlayer.immune = true;
            Main.LocalPlayer.immuneTime = 2;
        }
        if (Main.player.Take(2).Any(p => !p.active || p.dead ||
            server && !p.GetModPlayer<XianXiaPlayer>().NetworkInitialized)) return;
        if (!File.Exists(Path.Combine(Main.SavePath, $"tide-{tideStep}.enabled"))) return;
        var tide = ModContent.GetInstance<SpiritTideSystem>();
        if (++wormTicks > 900)
        { FailWipe($"tide timeout {tideStep} wave={SpiritTideSystem.Wave} kills={SpiritTideSystem.Kills} day={Main.dayTime} blood={Main.bloodMoon}"); return; }
        if (tideStep == TideSteps.Length)
        {
            CheckTidePickup(server, TideRewardTypes());
            return;
        }
        if (server && wormTicks == 1)
        {
            if (tideStep == 0)
            {
                Main.hardMode = true;
                SetCommissionStage((int)CultivationStage.Foundation);
            }
            if (tideStep is 2 or 3 or 6)
            {
                Main.bloodMoon = tideStep == 2;
                Main.dayTime = tideStep == 6;
                Main.time = 1000;
                NetMessage.SendData(MessageID.WorldData);
            }
            int count = tideStep switch { 1 => 5, 2 or 3 => 1, 4 => 7, 5 => 18, 8 => 54, _ => 0 };
            for (int i = 0; i < count; i++)
            {
                int slot = NPC.NewNPC(new EntitySource_SpawnNPC(), Main.spawnTileX * 16, 100,
                    tideStep == 8 && i == count - 1
                        ? ModContent.NPCType<TalismanBat>()
                        : ModContent.NPCType<WanderingSpiritSlime>());
                if (slot >= Main.maxNPCs) { FailWipe("tide spawn failed"); return; }
                var npc = Main.npc[slot];
                if (tideStep == 3)
                {
                    // Let Terraria dispatch the death and its registered global hooks.
                    npc.Center = new Microsoft.Xna.Framework.Vector2(npc.Center.X, (float)(Main.worldSurface * 16 + 16));
                    npc.StrikeInstantKill();
                    if (npc.active) { FailWipe("underground tide enemy survived"); return; }
                    continue;
                }
                if (tideStep == 8 && i == count - 1)
                {
                    npc.StrikeInstantKill();
                    if (npc.active) { FailWipe("final tide enemy survived"); return; }
                    continue;
                }
                var hook = npc.GetGlobalNPC<SpiritTideEnemies>();
                hook.OnKill(npc);
                hook.OnKill(npc);
                npc.active = false;
            }
        }
        // Advance the clock through dusk, leaving the actual random roll to the event.
        if (server && tideStep is 0 or 7 && !SpiritTideSystem.Active)
        {
            Main.dayTime = wormTicks % 2 == 1;
            Main.time = 1000;
            return;
        }
        var (wave, kills) = TideSteps[tideStep];
        string hud = tide.HudText();
        string prefix = Language.GetTextValue("Mods.XianXia.SpiritTide.Progress", wave, kills, SpiritTideSystem.KillTarget(wave));
        if (tideStep == 2) prefix = Language.GetTextValue("Mods.XianXia.SpiritTide.PausedByEvent", prefix);
        int pearls = 0, seeds = 0, pills = 0, stones = 0;
        foreach (var item in Main.ActiveItems)
        {
            if (item.type == ModContent.ItemType<SpiritTidePearl>()) pearls += item.stack;
            else if (item.type == ModContent.ItemType<SpiritHerbSeeds>()) seeds += item.stack;
            else if (item.type == ModContent.ItemType<QiRecoveryPill>()) pills += item.stack;
            else if (item.type == ModContent.ItemType<LowGradeSpiritStone>()) stones += item.stack;
        }
        bool valid = SpiritTideSystem.Active == (wave > 0) && SpiritTideSystem.Wave == wave &&
            SpiritTideSystem.Kills == kills && Main.dayTime == (tideStep == 6) && Main.bloodMoon == (tideStep == 2) &&
            SpiritTideSystem.CanProgress == (wave > 0 && tideStep != 2) &&
            (wave == 0 ? hud == null : hud != null && hud.StartsWith(prefix + "\n", System.StringComparison.Ordinal)) &&
            pearls == (tideStep == 8 ? 1 : 0) &&
            seeds == (tideStep == 8 ? 5 : 0) && pills == (tideStep == 8 ? 2 : 0);
        // The final bat has no ordinary spirit-stone drop. Earlier stages
        // can contain ordinary loot from the underground slime.
        if (tideStep == 8) valid &= stones == tideStoneBaseline + 20;
        stable = valid ? stable + 1 : 0;
        if (stable < 35) return;
        Report($"Loopback tide {role} step={tideStep} wave={wave} kills={kills} paused={Main.bloodMoon} pearls={pearls} seeds={seeds} pills={pills} stoneReward={(tideStep == 8 ? stones - tideStoneBaseline : 0)}");
        if (tideStep == 7) tideStoneBaseline = stones;
        stable = wormTicks = 0;
        if (++tideStep == TideSteps.Length)
        {
            int[] types = TideRewardTypes();
            for (int player = 0; player < 2; player++)
            for (int i = 0; i < types.Length; i++)
                tideInventoryBaseline[player, i] = RewardCount(player, types[i]);
        }
    }
}
