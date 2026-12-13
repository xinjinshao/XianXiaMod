using System;
using System.IO;

using Microsoft.Xna.Framework;

using Terraria;

using Terraria.GameContent.Bestiary;

using Terraria.GameContent.ItemDropRules;

using Terraria.ID;

using Terraria.ModLoader;

namespace XianXia.Content.NPCs.Enemies;

public partial class CelestialPuppet : ModNPC

{
    private const int BaseDamage = 88;
    private const int AttackInterval = 130;
    private const int ChargeWarningDuration = 30;
    private Player windupTarget;
    private Vector2 chargeDirection;
    private int chargeWarning;
    private bool chargeWarningActive;
    internal bool ChargeAllowsContact => !chargeWarningActive;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.EnemyFrameCount;
    }


    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)

    {

        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.CelestialPuppet.Text"));

    }



    public override void SetDefaults()

    {

        NPC.width = 48;

        NPC.height = 48;

        NPC.lifeMax = 1350;

        NPC.damage = BaseDamage;

        NPC.defense = 46;

        NPC.value = 675f;

        NPC.knockBackResist = 0.45f;

        NPC.HitSound = SoundID.NPCHit1;

        NPC.DeathSound = SoundID.NPCDeath1;

        NPC.aiStyle = NPCAIStyleID.Fighter;

        AIType = NPCID.Zombie;



        NPC.knockBackResist = 0.15f;

    }



    public override float SpawnChance(NPCSpawnInfo spawnInfo)

    {
        if (!global::XianXia.Common.Systems.EnemySpawnRules.Allows(nameof(CelestialPuppet), Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord)) return 0f;


        return spawnInfo.Player.InModBiome<global::XianXia.Content.Biomes.FallenHeavenPalaceBiome>() ? 0.18f : 0f;

    }



    public override void PostAI()
    {
        if (!NPC.active || !SynchronizeSummonTarget()) return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            DrawChargeWarning();
            if (chargeWarning > 0) chargeWarning--;
            return;
        }
        if (!global::XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(NPC, out Player target)
            || !Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height))
        {
            NPC.localAI[0] = 0f;
            windupTarget = null;
            ClearChargeWarning();
            return;
        }
        if (!ReferenceEquals(windupTarget, target))
        {
            windupTarget = target;
            NPC.localAI[0] = 0f;
            ClearChargeWarning();
        }
        int phase = (int)NPC.localAI[1];
        bool warnedMove = UsesChargeWarning;
        int remaining = AttackInterval - (int)++NPC.localAI[0];
        if (remaining > 0)
        {
            if (warnedMove && remaining <= ChargeWarningDuration)
            {
                if (chargeWarning == 0)
                {
                    chargeDirection = phase == 0
                        ? new Vector2(target.Center.X < NPC.Center.X ? -1f : 1f, 0f)
                        : (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
                    chargeWarningActive = true;
                    NPC.netUpdate = true;
                }
                chargeWarning = remaining;
                DrawChargeWarning();
            }
            return;
        }
        NPC.localAI[0] = 0f;
        if (warnedMove && chargeWarning == 0) return;
        NPC.localAI[1] = (phase + 1) % 3;
        switch (phase)
        {
            case 0:
                NPC.velocity.X = (warnedMove ? chargeDirection.X : Math.Sign(target.Center.X - NPC.Center.X)) * 7f;
                break;
            case 1:
                NPC.velocity.Y -= 8f;
                Vector2 aim = (warnedMove ? chargeDirection
                    : (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY)) * 7f;
                Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, aim,
                    ModContent.ProjectileType<global::XianXia.Content.Projectiles.BossSpiritBoltProjectile>(),
                    BaseDamage / 3, 0.5f);
                break;
            case 2:
                NPC.velocity = (UsesChargeWarning ? chargeDirection
                    : (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY)) * 10f;
                break;
        }
        ClearChargeWarning();
        NPC.netUpdate = true;
    }

    private void DrawChargeWarning()
    {
        if (Main.dedServ || chargeWarning <= 0 || chargeWarning % 5 != 0) return;
        Dust.NewDust(NPC.Center + chargeDirection * 48f, 6, 6, DustID.Electric,
            chargeDirection.X * 2f, chargeDirection.Y * 2f);
    }

    private void ClearChargeWarning()
    {
        if (chargeWarning > 0) NPC.netUpdate = true;
        chargeWarning = 0;
        chargeWarningActive = false;
        chargeDirection = Vector2.Zero;
    }

    internal void WriteChargeWarning(BinaryWriter writer)
    {
        writer.Write((byte)chargeWarning);
        if (chargeWarning == 0) return;
        writer.Write(chargeDirection.X);
        writer.Write(chargeDirection.Y);
    }

    internal void ReadChargeWarning(BinaryReader reader)
    {
        byte duration = reader.ReadByte();
        Vector2 direction = duration == 0 ? Vector2.Zero : new Vector2(reader.ReadSingle(), reader.ReadSingle());
        float lengthSquared = direction.LengthSquared();
        if (duration > ChargeWarningDuration || !float.IsFinite(lengthSquared) || lengthSquared < 0.99f || lengthSquared > 1.01f)
            duration = 0;
        chargeWarning = duration;
        // Only the authority's release or cancellation ends the client's contact protection.
        chargeWarningActive = duration > 0;
        chargeDirection = duration == 0 ? Vector2.Zero : direction;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)

    {

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.BrokenHeavenJade>(), 2, 1, 2));

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.Materials.HeavenDaoFragment>(), 3, 1, 2));

    }

    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 7);
    }
}
