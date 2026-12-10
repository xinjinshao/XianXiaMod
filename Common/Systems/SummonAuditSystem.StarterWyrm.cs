using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.TreasureBags;
using XianXia.Content.NPCs.Bosses;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditSummonedStarterWyrm(Action<bool, string> check, Player actor, NPC head)
    {
        var progress = ModContent.GetInstance<DownedBossSystem>();
        var previousProgress = new TagCompound();
        progress.SaveWorldData(previousProgress);
        int mode = Main.GameMode;
        try
        {
            if (!Main.getGoodWorld && !Main.zenithWorld)
                Main.GameMode = GameModeID.Normal;
            progress.ClearWorld();
            var existingNpcs = Main.npc.Where(npc => npc.active).ToHashSet();
            var existingItems = Main.item.Where(item => item.active).ToHashSet();
            head.target = actor.whoAmI;
            head.ModNPC.AI();
            NPC[] segments = Main.npc.Where(npc => npc.active && !existingNpcs.Contains(npc)).ToArray();
            int bodyType = ModContent.NPCType<SpiritVeinWyrmBody>(), tailType = ModContent.NPCType<SpiritVeinWyrmTail>();
            check(segments.Count(npc => npc.type == bodyType) == 7 && segments.Count(npc => npc.type == tailType) == 1,
                "native AI of the incense-summoned wyrm creates its complete seven-body chain and tail");

            Vector2 actorCenter = actor.Center;
            try
            {
                actor.Center = head.Center + new Vector2(200f, 0f);
                head.ai[0] = 239f;
                head.velocity = new Vector2(0f, 6f);
                head.ModNPC.AI();
                check(head.ai[1] == -SpiritVeinWyrm.DashWarningTicks && head.velocity == Vector2.Zero,
                    "native starter wyrm holds still at the start of its dash warning");
                int shotTimer = (int)head.ai[2];
                actor.Center = head.Center + new Vector2(0f, 200f);
                for (int tick = 1; tick < SpiritVeinWyrm.DashWarningTicks; tick++)
                {
                    head.ModNPC.AI();
                    check(head.ai[1] < 0f && head.velocity == Vector2.Zero,
                        "native starter wyrm waits for the full warning before advancing");
                }
                head.ModNPC.AI();
                check(head.ai[1] == 41f && head.velocity.X > 0f && Math.Abs(head.velocity.Y) < .001f
                    && head.ai[2] == shotTimer,
                    "native starter wyrm launches along the warned direction without advancing the bolt timer");
                var replacement = new Player { whoAmI = actor.whoAmI, active = true, statLife = 100 };
                replacement.Center = actor.Center;
                Main.player[actor.whoAmI] = replacement;
                head.ModNPC.AI();
                check(head.ai[0] == 0f && head.ai[1] == 0f && head.velocity == Vector2.Zero,
                    "native starter wyrm cancels an active dash on same-slot replacement");
                head.ai[0] = 239f;
                head.ModNPC.AI();
                check(head.ai[1] == -SpiritVeinWyrm.DashWarningTicks,
                    "native starter wyrm starts a fresh warning for the replacement");
                Main.player[actor.whoAmI] = actor;
                head.ModNPC.AI();
                check(head.ai[0] == 0f && head.ai[1] == 0f && head.velocity == Vector2.Zero
                    && head.ai[2] == shotTimer,
                    "native starter wyrm cancels a replaced warning without releasing a dash or advancing spirit bolts");
            }
            finally { Main.player[actor.whoAmI] = actor; actor.Center = actorCenter; }

            int coreType = ModContent.ItemType<LowGradeSpiritCore>();
            bool bagDifficulty = Main.expertMode;
            var previousCombatContext = (Main.netMode, Main.myPlayer, Main.combatText);
            try
            {
                if (bagDifficulty)
                {
                    Main.netMode = NetmodeID.SinglePlayer;
                    Main.myPlayer = actor.whoAmI;
                    Main.combatText = previousCombatContext.combatText.Select(_ => new CombatText { active = true }).ToArray();
                }
                actor.ApplyDamageToNPC(head, 1, 0f, 1, false, DamageClass.Generic);
                head.life = 1;
                NPC body = segments.First(npc => npc.type == bodyType);
                actor.ApplyDamageToNPC(body, 100, 0f, 1, false, DamageClass.Generic);
                if (bagDifficulty)
                    AuditOpenEarnedBossBag(check, actor, existingItems, ModContent.ItemType<SpiritVeinWyrmBag>(), coreType);
            }
            finally { (Main.netMode, Main.myPlayer, Main.combatText) = previousCombatContext; }
            check(!head.active && DownedBossSystem.DownedSpiritVeinWyrm
                && DownedBossSystem.DownedBosses.SetEquals(new[] { "spirit_vein_wyrm" })
                && DownedBossSystem.SectReputation == 5,
                "native fatal hit on the summoned wyrm body defeats its head and records five reputation");

            int RewardAmount(int type) => Main.item.Where(item => item.active && !existingItems.Contains(item) && item.type == type)
                .Sum(item => item.stack);
            int scaleType = ModContent.ItemType<SpiritVeinScale>();
            int stoneType = ModContent.ItemType<LowGradeSpiritStone>();
            int scale = RewardAmount(scaleType), stones = RewardAmount(stoneType);
            check(RewardAmount(coreType) == 1 && scale is >= 12 and <= 18 && stones is >= 12 and <= 18,
                $"native first wyrm defeat awards one core, scales and spirit stones through {(bagDifficulty ? "the bag" : "direct drops")}");
            foreach (NPC segment in segments)
            {
                segment.NPCLoot();
                segment.ModNPC.AI();
            }
            check(segments.All(segment => !segment.active) && RewardAmount(coreType) == 1
                && RewardAmount(scaleType) == scale && RewardAmount(stoneType) == stones && DownedBossSystem.SectReputation == 5,
                "native remaining segments clean up without duplicating the first wyrm rewards or reputation");
            AuditWyrmRewardCrafting(check, actor, Main.item.Where(item => item.active && !existingItems.Contains(item)).ToArray());
        }
        finally
        {
            Main.GameMode = mode;
            progress.LoadWorldData(previousProgress);
        }
    }
}
