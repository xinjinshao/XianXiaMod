using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Materials;

namespace XianXia.Content.NPCs.Enemies;

public class TalismanBat : SpiritTideEligibleEnemy
{
    private const int BaseDamage = 13;
    private const int ShotInterval = 120;
    private const int WarningDuration = 25;
    private Player shotTarget;
    private int shotWarning;
    internal int ShotWarningTicks => shotWarning;
    private Vector2 shotDirection;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.EnemyFrameCount;
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.TalismanBat"));
    }

    public override void SetDefaults()
    {
        NPC.width = 38;
        NPC.height = 26;
        NPC.damage = BaseDamage;
        NPC.defense = 2;
        NPC.lifeMax = 38;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath4;
        NPC.value = 50f;
        NPC.aiStyle = NPCAIStyleID.Bat;
        AIType = NPCID.CaveBat;
        NPC.noGravity = true;
    }

    public override float SpawnChance(NPCSpawnInfo spawnInfo)
    {
        if (!global::XianXia.Common.Systems.EnemySpawnRules.Allows(nameof(TalismanBat), Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord)) return 0f;

        return spawnInfo.Player.InModBiome<ShallowSpiritVeinsBiome>() ? 0.18f : 0f;
    }

    public override void PostAI()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            DrawShotWarning();
            if (shotWarning > 0) shotWarning--;
            return;
        }
        if (!NPC.GetGlobalNPC<global::XianXia.Common.Systems.SpiritTideEnemies>().CanAttack
            || !global::XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(NPC, out Player target)
            || !Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height))
        {
            NPC.localAI[0] = 0f;
            shotTarget = null;
            ClearShotWarning();
            return;
        }
        if (!ReferenceEquals(shotTarget, target))
        {
            NPC.localAI[0] = 0f;
            shotTarget = target;
            ClearShotWarning();
        }
        int elapsed = (int)++NPC.localAI[0];
        if (elapsed == ShotInterval - WarningDuration && Main.rand.NextFloat() < 0.15f)
        {
            shotWarning = WarningDuration;
            shotDirection = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
            NPC.netUpdate = true;
        }
        if (elapsed < ShotInterval)
        {
            if (shotWarning > 0) shotWarning = ShotInterval - elapsed;
            DrawShotWarning();
            return;
        }
        NPC.localAI[0] = 0f;
        if (shotWarning == 0) return;
        Vector2 velocity = shotDirection * 5f;
        ClearShotWarning();
        Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity,
            ModContent.ProjectileType<global::XianXia.Content.Projectiles.EnemySpiritBoltProjectile>(),
            BaseDamage / 3, 0.5f);
    }

    private void DrawShotWarning()
    {
        if (Main.dedServ || shotWarning <= 0 || shotWarning % 5 != 0) return;
        Dust.NewDust(NPC.Center + shotDirection * 32f, 4, 4, DustID.MagicMirror,
            shotDirection.X * 2f, shotDirection.Y * 2f);
    }

    private void ClearShotWarning()
    {
        if (shotWarning > 0) NPC.netUpdate = true;
        shotWarning = 0;
        shotDirection = Vector2.Zero;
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
        int remaining = reader.ReadByte();
        Vector2 direction = remaining == 0 ? Vector2.Zero : new Vector2(reader.ReadSingle(), reader.ReadSingle());
        float lengthSquared = direction.LengthSquared();
        if (remaining > WarningDuration || !float.IsFinite(lengthSquared) || lengthSquared < 0.99f || lengthSquared > 1.01f)
            remaining = 0;
        shotWarning = remaining;
        shotDirection = remaining == 0 ? Vector2.Zero : direction;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        => global::XianXia.Common.Systems.EnemyContact.HasSight(NPC, target);

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<SpiritGel>(), 2, 1, 2));
    }
    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 7);
    }
}
