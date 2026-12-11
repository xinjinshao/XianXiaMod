using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ID;
using XianXia.Content.NPCs.Town;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private static readonly (string Contact, string Boss, int Rep, string A, int Left, string B, int Right)[] Contracts =
    {
        ("HerbSectApprentice", "garden_warden", 8, "GreenwoodRoot", 10, "SpringReturnPill", 3),
        ("WanderingArtificer", "black_furnace_iron_golem", 8, "FurnaceSlagIron", 10, "ArtifactBlankShard", 3),
        ("TribulationObserver", "thunder_marsh_jiao", 12, "TribulationCloudDew", 8, "TribulationResistingPill", 3),
        ("ArchiveScrollSpirit", "formless_sword_soul", 16, "SectTrialToken", 2, "OldHeavenDaoScroll", 1),
        ("FallenHeavenMessenger", "heaven_tablet_guardian", 24, "HeavenDaoFragment", 6, "BrokenHeavenDecree", 1)
    };
    private int commissionStep, commissionRep, rewardA, rewardB;
    private readonly int[,] originalRewards = new int[2, 2];
    private static int RewardCount(int owner, int type) =>
        Main.player[owner].inventory.Take(58).Where(i => i.type == type).Sum(i => i.stack);

    private void CheckCommissions(bool server)
    {
        if (Main.player.Take(2).Any(p => !p.active || p.dead)) return;
        var c = Contracts[commissionStep];
        Vector2 center = new(Main.spawnTileX * 16, (Main.spawnTileY - 12) * 16);
        if (!server)
        {
            var local = Main.LocalPlayer;
            local.Center = center + new Vector2(Main.myPlayer == 0 ? -36 : 36, 0);
            local.velocity = Vector2.Zero;
            local.fallStart = Main.spawnTileY - 12;
            local.immune = true;
            local.immuneTime = 2;
            if (wormTicks % 10 == 0) NetMessage.SendData(MessageID.PlayerControls, number: Main.myPlayer);
        }
        if (!File.Exists(Path.Combine(Main.SavePath, $"visit-{commissionStep}.enabled"))) return;
        int type = Mod.Find<ModNPC>(c.Contact).Type;
        if (++wormTicks == 1)
        {
            rewardA = Mod.Find<ModItem>(c.A).Type;
            rewardB = Mod.Find<ModItem>(c.B).Type;
            if (server)
            {
                if (DownedBossSystem.ClaimedCommissions.Count != commissionStep)
                { FailWipe("unexpected commission ledger"); return; }
                DownedBossSystem.MarkDowned(c.Boss);
                if (!NPC.AnyNPCs(type))
                {
                    int slot = NPC.NewNPC(new Terraria.DataStructures.EntitySource_Misc("LoopbackCommission"), (int)center.X, (int)center.Y, type);
                    if (slot >= Main.maxNPCs) { FailWipe("commission resident spawn"); return; }
                    NetMessage.SendData(MessageID.SyncNPC, number: slot);
                }
            }
        }
        var npc = Main.npc.FirstOrDefault(n => n.active && n.type == type);
        if (wormTicks > 1800) { FailWipe($"commission timeout {c.Contact} npc={npc?.whoAmI} chats={Main.player[0].talkNPC},{Main.player[1].talkNPC} rep={DownedBossSystem.SectReputation}"); return; }
        if (npc?.ModNPC is not CultivationTownNPC town || !DownedBossSystem.DownedBosses.Contains(c.Boss)) return;
        npc.Center = center;
        npc.velocity = Vector2.Zero;
        if (!server && Main.LocalPlayer.talkNPC != npc.whoAmI)
        {
            Main.LocalPlayer.SetTalkNPC(npc.whoAmI);
            Main.npcChatText = town.GetChat();
        }
        if (!matched)
        {
            if (wormTicks < 180 || server && Main.player.Take(2).Any(p => !town.CanInteractForCommission(p))) return;
            if (town.InitialClaimed) { FailWipe("commission already claimed"); return; }
            for (int i = 0; i < 2; ++i)
            {
                originalRewards[i, 0] = RewardCount(i, rewardA);
                originalRewards[i, 1] = RewardCount(i, rewardB);
            }
            commissionRep = DownedBossSystem.SectReputation;
            matched = true;
            Report($"Loopback visit {role} step={commissionStep} npc={npc.whoAmI}");
        }
        if (!File.Exists(Path.Combine(Main.SavePath, $"claim-{commissionStep}.enabled"))) return;
        if (++stable == 1 && !server)
        {
            if (town.InitialClaimed) { FailWipe("late initial request"); return; }
            Main.npcChatText = "Loopback pending";
            string shop = null;
            town.OnChatButtonClicked(false, ref shop);
            town.OnChatButtonClicked(false, ref shop);
        }
        if (stable < 150 || !town.InitialClaimed) return;
        // The second request supersedes the first locally. Both clients must see a settled claim.
        if (!server)
        {
            if (Main.npcChatText != Terraria.Localization.Language.GetTextValue("Mods.XianXia.NPCs.Commission.AlreadyClaimed"))
            {
                if (stable > 300) FailWipe($"commission reply {c.Contact} text={Main.npcChatText}");
                return;
            }
            Report($"Loopback settled {role} step={commissionStep}");
        }
        if (DownedBossSystem.SectReputation != commissionRep + c.Rep ||
            DownedBossSystem.ClaimedCommissions.Count != commissionStep + 1)
        { FailWipe($"commission progress {c.Contact}"); return; }
        string Counts(int i) => $"{RewardCount(i, rewardA) - originalRewards[i, 0]},{RewardCount(i, rewardB) - originalRewards[i, 1]}";
        Report($"Loopback commission {role} step={commissionStep} contact={c.Contact} rep={commissionRep},{DownedBossSystem.SectReputation} rewards={Counts(0)}/{Counts(1)}");
        if (!server) Main.LocalPlayer.SetTalkNPC(-1);
        stable = wormTicks = 0;
        matched = false;
        if (++commissionStep == Contracts.Length) role = null;
    }
}
