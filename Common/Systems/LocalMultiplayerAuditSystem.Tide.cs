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
    private int tideStep, tideStoneBaseline, tideNaturalKills;
    private Point tideSurfaceSite;
    private readonly int[,] tideInventoryBaseline = new int[2, 4];

    private readonly System.Collections.Generic.HashSet<int> tideExistingDrops = new();
    private readonly int[] tideRewardSlots = new int[4];

    private static int[] TideRewardTypes() => new[]
    {
        ModContent.ItemType<SpiritTidePearl>(), ModContent.ItemType<SpiritHerbSeeds>(),
        ModContent.ItemType<QiRecoveryPill>(), ModContent.ItemType<LowGradeSpiritStone>()
    };

    private void CheckTidePickup(bool server, int[] types)
    {
        if (!server && Main.myPlayer == 1)
        {
            Main.LocalPlayer.Center = new Vector2(Main.spawnTileX * 16 - 800, Main.LocalPlayer.Center.Y);
        }
        if (!server && Main.myPlayer == 0)
        {
            // Follow the existing world items and let Terraria pick them up.
            foreach (var item in Main.ActiveItems)
            {
                int index = System.Array.IndexOf(types, item.type);
                if (index < 0 || item.whoAmI != tideRewardSlots[index]) continue;
                Main.LocalPlayer.Center = item.Center;
                Main.LocalPlayer.velocity = Vector2.Zero;
                break;
            }
        }

        for (int i = 0; i < tideRewardSlots.Length; i++)
        {
            var item = Main.item[tideRewardSlots[i]];
            if (item.active && item.type == types[i]) { stable = 0; return; }
        }

        int[] expected = { 1, 5, 2, 20 };
        for (int player = 0; player < 2; player++)
        for (int i = 0; i < types.Length; i++)
        {
            int delta = RewardCount(player, types[i]) - tideInventoryBaseline[player, i];
            if (delta != (player == 0 ? expected[i] : 0)) { stable = 0; return; }
        }
        if (++stable < 35) return;
        Report($"Loopback tide pickup {role} collector=1,5,2,20 observer=0,0,0,0 slots={string.Join(",", tideRewardSlots)}");
        role = null;
    }
    private static readonly (int Wave, int Kills)[] TideSteps =
        { (1,0), (1,5), (1,5), (1,5), (2,0), (3,0), (0,0), (1,0), (0,0) };

    private static bool HasTideMark(NPC npc)
    {
        if (npc.ModNPC is not SpiritTideEligibleEnemy) return false;
        string name = Lang.GetNPCNameValue(npc.type);
        string enhanced = name;
        npc.GetGlobalNPC<SpiritTideEnemies>().ModifyTypeName(npc, ref enhanced);
        return enhanced != name;
    }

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
        bool natural = File.Exists(Path.Combine(Main.SavePath, "tide-natural.enabled"));
        if (natural && !server && tideStep != 10)
        {
            if (wormTicks == 0)
            {
                tideSurfaceSite = new Point(Main.spawnTileX, (int)Main.worldSurface);
                int targetY = (int)(Main.worldSurface * .78);
                int bestDistance = int.MaxValue;
                for (int x = Main.spawnTileX - 450; x <= Main.spawnTileX + 450; x += 8)
                {
                    for (int y = 60; y < Main.worldSurface; y++)
                    {
                        if (!WorldGen.SolidTile(x, y)) continue;
                        int distance = System.Math.Abs(y - targetY);
                        if (distance < bestDistance)
                        {
                            bestDistance = distance;
                            tideSurfaceSite = new Point(x, y);
                        }
                        break;
                    }
                }
            }
            Main.LocalPlayer.Center = new Vector2(tideSurfaceSite.X * 16 + 8, tideSurfaceSite.Y * 16 - 32);
            Main.LocalPlayer.velocity = Vector2.Zero;
            if (Main.LocalPlayer.HasBuff(BuffID.Battle))
            { FailWipe("natural tide fixture has a Battle Potion buff"); return; }
        }
        var tide = ModContent.GetInstance<SpiritTideSystem>();
        int rewardStep = natural ? 9 : 8;
        int pickupStep = rewardStep + 1;
        int timeoutTicks = natural && tideStep == 8 ? 14400 : natural || tideStep == pickupStep ? 7200 : 900;
        if (++wormTicks > timeoutTicks)
        {
            string drops = tideStep == pickupStep
                ? string.Join(",", tideRewardSlots.Select(slot => $"{slot}/{Main.item[slot].active}/{Main.item[slot].type}/{Main.item[slot].Center.Y}"))
                : "";
            if (tideStep == pickupStep)
            {
                var types = TideRewardTypes();
                drops += " inventory=" + string.Join(",", Enumerable.Range(0, 2).SelectMany(player =>
                    types.Select((type, index) => RewardCount(player, type) - tideInventoryBaseline[player, index])));
            }
            if (natural && tideStep == 0)
                {
                    drops = $"surface={Main.worldSurface} " + string.Join(",", Main.player.Take(2).Select(p => $"{p.Center}/{p.ZoneOverworldHeight}/{p.townNPCs}"));
                    foreach (var npc in Main.ActiveNPCs) drops += $" npc={npc.type}/{npc.Center.Y}";
                }
            if (natural)
            {
                SpiritTideEnemies.InspectSpawnCandidate = null;
                SpiritTideEnemies.InspectSpawn = null;
            }
            FailWipe($"tide timeout {tideStep} wave={SpiritTideSystem.Wave} kills={SpiritTideSystem.Kills} day={Main.dayTime} blood={Main.bloodMoon} drops={drops}");
            return;
        }
        if (tideStep == pickupStep)
        {
            CheckTidePickup(server, TideRewardTypes());
            return;
        }
        if (server && wormTicks == 1)
        {
            if (tideStep == 0)
            {
                if (natural)
                {
                    var observed = new System.Collections.Generic.HashSet<string>();
                    SpiritTideEnemies.InspectSpawn = (npc, source) =>
                    {
                        string sourceName = source?.GetType().Name ?? "none";
                        string name = npc.ModNPC?.Name ?? npc.type.ToString();
                        if (observed.Add(name + "/" + sourceName))
                            Report($"Loopback tide created npc={name} source={sourceName} y={npc.Center.Y}");
                    };
                    SpiritTideEnemies.InspectSpawnCandidate = (candidate, reason) =>
                    {
                        if (observed.Add(reason))
                            Report($"Loopback tide candidate reason={reason} tile={candidate.SpawnTileY} surface={Main.worldSurface}");
                    };
                }
                tideNaturalKills = 0;
                Main.hardMode = true;
                foreach (var npc in Main.ActiveNPCs)
                {
                    if (!natural || npc.townNPC || npc.boss) continue;
                    npc.active = false;
                    NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
                }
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
            if (natural && tideStep is 1 or 4 or 5 or 8) count = 0;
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
                if (!natural && tideStep == 8 && i == count - 1)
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
        int firstWave = SpiritTideSystem.KillTarget(1);
        int firstTwoWaves = firstWave + SpiritTideSystem.KillTarget(2);
        int fullTide = firstTwoWaves + SpiritTideSystem.KillTarget(3);
        int naturalTarget = tideStep switch
        {
            1 => 5,
            4 => firstWave,
            5 => firstTwoWaves,
            8 when natural => firstTwoWaves + fullTide - 1,
            9 when natural => firstTwoWaves + fullTide,
            _ => 0
        };
        if (server && natural && tideNaturalKills < naturalTarget && wormTicks % 120 == 1)
        {
            // Keep ordinary mobs from saturating spawn slots while the test players stay in place.
            foreach (var npc in Main.ActiveNPCs)
            {
                if (npc.townNPC || npc.boss || HasTideMark(npc) && npc.Center.Y < Main.worldSurface * 16
                    && (tideStep != rewardStep || npc.ModNPC is TalismanBat)) continue;
                npc.active = false;
                NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
            }
        }
        if (server && natural && tideNaturalKills < naturalTarget && wormTicks % 30 == 1)
        {
            foreach (var npc in Main.ActiveNPCs)
            {
                if (npc.Center.Y >= Main.worldSurface * 16 || !HasTideMark(npc)
                    || tideStep == rewardStep && npc.ModNPC is not TalismanBat) continue;
                if (tideStep == rewardStep)
                    npc.Center = new Vector2(Main.spawnTileX * 16, 100);
                int priorKills = SpiritTideSystem.Kills;
                int priorWave = SpiritTideSystem.Wave;
                npc.StrikeInstantKill();
                bool finalKill = priorKills + 1 == SpiritTideSystem.KillTarget(priorWave);
                if (npc.active || SpiritTideSystem.Wave != (finalKill ? (priorWave == 3 ? 0 : priorWave + 1) : priorWave) ||
                    SpiritTideSystem.Kills != (finalKill ? 0 : priorKills + 1))
                { FailWipe("natural tide death did not award one kill"); return; }
                Report($"Loopback tide natural kill {role} count={++tideNaturalKills}");
                break;
            }
        }
        // Advance the clock through dusk, leaving the actual random roll to the event.
        if (server && tideStep is 0 or 7 && !SpiritTideSystem.Active)
        {
            Main.dayTime = wormTicks % 2 == 1;
            Main.time = 1000;
            return;
        }
        var (wave, kills) = natural && tideStep == 8 ? (3, SpiritTideSystem.KillTarget(3) - 1)
            : tideStep == rewardStep ? (0, 0) : TideSteps[tideStep];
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
            pearls == (tideStep == rewardStep ? 1 : 0) &&
            seeds == (tideStep == rewardStep ? 5 : 0) && pills == (tideStep == rewardStep ? 2 : 0);
        // The final bat has no ordinary spirit-stone drop. Earlier stages
        // can contain ordinary loot from the underground slime.
        if (tideStep == rewardStep) valid &= stones == tideStoneBaseline + 20;
        if (natural && valid && tideStep == 0)
        {
            // No test enemy is created before the first stage completes.
            valid = false;
            foreach (var npc in Main.ActiveNPCs)
            {
                if (HasTideMark(npc))
                {
                    valid = true;
                    break;
                }
            }
        }
        stable = valid ? stable + 1 : 0;
        if (stable < 35) return;
        if (!server && hud != null)
        {
            var measured = Terraria.GameContent.FontAssets.MouseText.Value.MeasureString(hud);
            foreach (var (width, height, scale) in new[]
            {
                (Main.screenWidth, Main.screenHeight, Main.UIScale),
                (320, 200, 2f)
            })
            {
                var layout = CultivationPanelLayoutRules.SpiritTideHud(width, height, scale,
                    measured.X, measured.Y, kills, SpiritTideSystem.KillTarget(wave));
                float viewportWidth = width / CultivationPanelLayoutRules.SafeScale(scale);
                float viewportHeight = height / CultivationPanelLayoutRules.SafeScale(scale);
                if (layout.TextScale <= 0 || layout.X < 10 || layout.Y < 10 ||
                    layout.X + layout.Width > viewportWidth - 10 + .01f ||
                    layout.Y + layout.BarOffset + 8 > viewportHeight - 10 + .01f ||
                    measured.X * layout.TextScale > layout.Width + .01f ||
                    measured.Y * layout.TextScale > layout.BarOffset - 6 + .01f)
                { FailWipe($"tide HUD layout outside viewport {width}x{height} scale={scale}"); return; }
            }
        }
        if (natural && tideStep == 0)
        {
            SpiritTideEnemies.InspectSpawnCandidate = null;
            SpiritTideEnemies.InspectSpawn = null;
            Report($"Loopback tide natural spawn {role}");
        }
        Report($"Loopback tide {role} step={tideStep} wave={wave} kills={kills} paused={Main.bloodMoon} pearls={pearls} seeds={seeds} pills={pills} stoneReward={(tideStep == rewardStep ? stones - tideStoneBaseline : 0)}");
        if (natural && server && tideStep == rewardStep - 1)
            Report($"Loopback tide full run ticks={wormTicks} kills={fullTide - 1}");
        if (tideStep == rewardStep - 1)
        {
            tideStoneBaseline = stones;
            tideExistingDrops.Clear();
            foreach (var item in Main.ActiveItems) tideExistingDrops.Add(item.whoAmI);
        }
        stable = wormTicks = 0;
        if (++tideStep == pickupStep)
        {
            int[] types = TideRewardTypes();
            System.Array.Fill(tideRewardSlots, -1);
            foreach (var item in Main.ActiveItems)
            {
                int index = System.Array.IndexOf(types, item.type);
                // The natural run kills its final bat high above the world spawn.
                // Existing ground loot may have been collected and its slot reused.
                bool rewardArea = System.Math.Abs(item.Center.X - Main.spawnTileX * 16) < 160 && item.Center.Y < 700;
                if (index < 0 || (natural ? !rewardArea : tideExistingDrops.Contains(item.whoAmI))) continue;
                if (tideRewardSlots[index] >= 0) { FailWipe("tide reward split across slots"); return; }
                tideRewardSlots[index] = item.whoAmI;
            }
            if (tideRewardSlots.Any(slot => slot < 0)) { FailWipe("tide reward slot missing"); return; }
            for (int player = 0; player < 2; player++)
            for (int i = 0; i < types.Length; i++)
                tideInventoryBaseline[player, i] = RewardCount(player, types[i]);
        }
    }
}
