using System;

using Microsoft.Xna.Framework;

using Terraria;

using Terraria.GameContent.Bestiary;

using Terraria.GameContent.ItemDropRules;

using Terraria.ID;

using Terraria.ModLoader;
using XianXia.Common.Systems;

namespace XianXia.Content.NPCs.Enemies;

public class HeavenTabletGuard : ModNPC

{
    private const int BaseDamage = 92;
    private Player pushTarget;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.EnemyFrameCount;
    }


    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)

    {

        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.HeavenTabletGuard.Text"));

    }



    public override void SetDefaults()

    {

        NPC.width = 48;

        NPC.height = 48;

        NPC.lifeMax = 1500;

        NPC.damage = BaseDamage;

        NPC.defense = 54;

        NPC.value = 750f;

        NPC.knockBackResist = 0.45f;

        NPC.HitSound = SoundID.NPCHit1;

        NPC.DeathSound = SoundID.NPCDeath1;

        NPC.aiStyle = NPCAIStyleID.Fighter;

        AIType = NPCID.Zombie;



        NPC.knockBackResist = 0.1f;

    }



    public override float SpawnChance(NPCSpawnInfo spawnInfo)

    {
        if (!global::XianXia.Common.Systems.EnemySpawnRules.Allows(nameof(HeavenTabletGuard), Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord)) return 0f;


        return spawnInfo.Player.InModBiome<global::XianXia.Content.Biomes.FallenHeavenPalaceBiome>() ? 0.18f : 0f;

    }



    public override void PostAI()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int oldDefense = NPC.defense;
        if (!EnemyTargeting.TryGetLivingTarget(NPC, out Player target)
            || (NPC.localAI[1] > 0f && pushTarget != null && !ReferenceEquals(pushTarget, target)))
        {
            if (NPC.localAI[1] > 0f) NPC.netUpdate = true;
            NPC.localAI[0] = NPC.localAI[1] = 0f;
            pushTarget = null;
            NPC.defense = NPC.velocity.X == 0f ? 62 : 54;
        }
        else if (NPC.localAI[1] > 0f)
        {
            NPC.localAI[1]--;
            NPC.velocity.X = Math.Sign(target.Center.X - NPC.Center.X) * 3f;
            bool canSeeTarget = Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height);
            if (canSeeTarget && NPC.localAI[1] % 45f == 0f)
            {
                Vector2 bolt = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX) * 6f;
                Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, bolt,
                    ModContent.ProjectileType<global::XianXia.Content.Projectiles.BossSpiritBoltProjectile>(),
                    BaseDamage / 3, 1f);
                NPC.netUpdate = true;
            }
            if (canSeeTarget && Vector2.Distance(NPC.Center, target.Center) < 48f)
            {
                Vector2 impulse = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX) * 2f;
                target.velocity += impulse;
                if (Main.netMode == NetmodeID.Server)
                    HeavenTabletGuardPush.Send(target, impulse);
                NPC.localAI[1] = 0f;
                NPC.netUpdate = true;
            }
            NPC.defense = NPC.localAI[1] > 0f ? 82 : NPC.velocity.X == 0f ? 62 : 54;
            if (NPC.localAI[1] == 0f) pushTarget = null;
        }
        else
        {
            NPC.defense = NPC.velocity.X == 0f ? 62 : 54;
            if (++NPC.localAI[0] >= 160f)
            {
                NPC.localAI[0] = 0f;
                NPC.localAI[1] = 180f;
                pushTarget = target;
                NPC.defense = 82;
                NPC.netUpdate = true;
            }
        }
        if (oldDefense != NPC.defense) NPC.netUpdate = true;
    }

    public override void SendExtraAI(System.IO.BinaryWriter writer)
    {
        writer.Write((byte)Math.Clamp((int)NPC.localAI[1], 0, 180));
        writer.Write(NPC.defense);
    }

    public override void ReceiveExtraAI(System.IO.BinaryReader reader)
    {
        NPC.localAI[1] = Math.Min(180, (int)reader.ReadByte());
        NPC.defense = reader.ReadInt32();
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        => global::XianXia.Common.Systems.EnemyContact.HasSight(NPC, target);

    public override void ModifyNPCLoot(NPCLoot npcLoot)

    {

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.BrokenDecreeItem>(), 2, 1, 2));

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.BrokenHeavenJade>(), 4, 1, 2));

    }

    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 7);
    }
}
