using System;
using System.IO;

using Microsoft.Xna.Framework;

using Terraria;

using Terraria.GameContent.Bestiary;

using Terraria.GameContent.ItemDropRules;

using Terraria.ID;

using Terraria.ModLoader;

namespace XianXia.Content.NPCs.Enemies;

public class StarEclipsedCultivator : ModNPC

{
    private const int BaseDamage = 50;
    private const int ShotInterval = 135;
    private const int WarningDuration = 30;
    private const int WarningMarkerSpacing = 36;
    private const int WarningMarkerCount = 6;
    private const float AttackRange = 720f;
    private int shotWarning;
    private Vector2 shotDirection;
    private Player combatTarget;
    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.EnemyFrameCount;
    }


    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)

    {

        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.StarEclipsedCultivator.Text"));

    }



    public override void SetDefaults()

    {

        NPC.width = 48;

        NPC.height = 48;

        NPC.lifeMax = 360;

        NPC.damage = BaseDamage;

        NPC.defense = 20;

        NPC.value = 180f;

        NPC.knockBackResist = 0.45f;

        NPC.HitSound = SoundID.NPCHit1;

        NPC.DeathSound = SoundID.NPCDeath1;

        NPC.aiStyle = NPCAIStyleID.Fighter;

        AIType = NPCID.Zombie;



    }



    public override float SpawnChance(NPCSpawnInfo spawnInfo)

    {
        if (!global::XianXia.Common.Systems.EnemySpawnRules.Allows(nameof(StarEclipsedCultivator), Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord)) return 0f;


        return spawnInfo.Player.InModBiome<global::XianXia.Content.Biomes.StarAbyssRiftBiome>() ? 0.18f : 0f;

    }



    public override void PostAI()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            DrawShotWarning();
            if (shotWarning > 0) shotWarning--;
            return;
        }
        var heart = NPC.GetGlobalNPC<global::XianXia.Common.Systems.HeartDemonStats>();
        bool hasTarget = heart.IsHeartDemon ? heart.TryGetLivingOwner(NPC, out Player target)
            : global::XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(NPC, out target);
        if (!hasTarget)
        {
            NPC.localAI[0] = NPC.localAI[1] = 0f;
            combatTarget = null;
            SetShotWarning(0);
            return;
        }
        if (combatTarget != null && !ReferenceEquals(combatTarget, target))
        {
            NPC.localAI[0] = NPC.localAI[1] = 0f;
            SetShotWarning(0);
        }
        combatTarget = target;
        Vector2 offset = target.Center - NPC.Center;
        float distanceSquared = offset.LengthSquared();
        if (distanceSquared > AttackRange * AttackRange
            || !Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height))
        {
            NPC.localAI[0] = NPC.localAI[1] = 0f;
            SetShotWarning(0);
            return;
        }

        Vector2 away = offset.SafeNormalize(Vector2.Zero) * -1f;
        if (distanceSquared < 240f * 240f)
        {
            NPC.velocity += away * 0.12f;
            if (NPC.localAI[0] % 30f == 0f) NPC.netUpdate = true;
        }
        if (NPC.life < NPC.lifeMax * 0.4f)
        {
            if (++NPC.localAI[1] >= 182f)
            {
                NPC.localAI[1] = 0f;
                NPC.velocity += away * 6f;
                NPC.netUpdate = true;
            }
        }
        else NPC.localAI[1] = 0f;
        if (++NPC.localAI[0] < ShotInterval)
        {
            int remaining = ShotInterval - (int)NPC.localAI[0];
            if (remaining <= WarningDuration && shotWarning == 0)
                shotDirection = offset.SafeNormalize(Vector2.UnitY);
            SetShotWarning(remaining <= WarningDuration ? remaining : 0);
            DrawShotWarning();
            return;
        }
        NPC.localAI[0] = 0f;
        Vector2 velocity = shotDirection * 7.5f;
        bool warned = shotWarning > 0;
        SetShotWarning(0);
        if (!warned) return;
        Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity,
            ModContent.ProjectileType<global::XianXia.Content.Projectiles.BossSpiritBoltProjectile>(),
            BaseDamage / 3, 1f);
    }

    private void SetShotWarning(int remaining)
    {
        if ((remaining > 0) != (shotWarning > 0)) NPC.netUpdate = true;
        shotWarning = remaining;
        if (remaining == 0) shotDirection = Vector2.Zero;
    }

    private void DrawShotWarning()
    {
        if (Main.dedServ || shotWarning <= 0 || shotWarning % 5 != 0) return;
        for (int marker = 1; marker <= WarningMarkerCount; marker++)
        {
            Vector2 position = NPC.Center + shotDirection * (marker * WarningMarkerSpacing);
            if (!Collision.CanHitLine(NPC.Center, 1, 1, position, 1, 1)) break;
            Dust.NewDust(position, 6, 6, DustID.Electric, shotDirection.X * 2f, shotDirection.Y * 2f);
        }
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)shotWarning);
        if (shotWarning == 0) return;
        writer.Write(shotDirection.X);
        writer.Write(shotDirection.Y);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        byte remaining = reader.ReadByte();
        Vector2 direction = remaining == 0 ? Vector2.Zero : new Vector2(reader.ReadSingle(), reader.ReadSingle());
        float lengthSquared = direction.LengthSquared();
        if (remaining > WarningDuration || !float.IsFinite(lengthSquared) || lengthSquared < 0.99f || lengthSquared > 1.01f)
            remaining = 0;
        shotWarning = remaining;
        shotDirection = remaining == 0 ? Vector2.Zero : direction;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        => NPC.GetGlobalNPC<global::XianXia.Common.Systems.HeartDemonStats>().IsHeartDemon
            || global::XianXia.Common.Systems.EnemyContact.HasSight(NPC, target);

    public override void ModifyNPCLoot(NPCLoot npcLoot)

    {

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.Materials.StarEclipseCrystal>(), 2, 1, 2));

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.BrokenHeavenJade>(), 4, 1, 2));

    }

    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 7);
    }
}
