using System;
using System.IO;

using Microsoft.Xna.Framework;

using Terraria;

using Terraria.GameContent.Bestiary;

using Terraria.GameContent.ItemDropRules;

using Terraria.ID;

using Terraria.ModLoader;

namespace XianXia.Content.NPCs.Enemies;

public partial class ArchivedImmortalSoul : ModNPC

{
    private const int BaseDamage = 150;
    private const int ShotInterval = 95;
    private const int WarningDuration = 25;
    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.EnemyFrameCount;
    }


    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)

    {

        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.ArchivedImmortalSoul.Text"));

    }



    public override void SetDefaults()

    {

        NPC.width = 48;

        NPC.height = 48;

        NPC.lifeMax = 3600;

        NPC.damage = BaseDamage;

        NPC.defense = 64;

        NPC.value = 1800f;

        NPC.knockBackResist = 0.45f;

        NPC.HitSound = SoundID.NPCHit1;

        NPC.DeathSound = SoundID.NPCDeath1;

        NPC.aiStyle = NPCAIStyleID.Bat;

        AIType = NPCID.CaveBat;

        NPC.noGravity = true;



    }



    public override float SpawnChance(NPCSpawnInfo spawnInfo)

    {
        if (!global::XianXia.Common.Systems.EnemySpawnRules.Allows(nameof(ArchivedImmortalSoul), Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord)) return 0f;


        return spawnInfo.Player.InModBiome<global::XianXia.Content.Biomes.MoonboneAbyssBiome>() ? 0.18f : 0f;

    }



    private readonly Vector2[] recentPositions = new Vector2[20];
    private int positionIndex, positionCount;
    private Player historyTarget;
    private Vector2 shotDirection;
    private int shotWarning;

    public override void PostAI()
    {
        if (!NPC.active) return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (HasValidSummonTargetForShot) DrawShotWarning();
            if (shotWarning > 0) shotWarning--;
            return;
        }
        if (!SynchronizeSummonTarget())
        {
            ResetHistory();
            return;
        }
        if (!global::XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(NPC, out Player target)
            || !Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height))
        {
            ResetHistory();
            return;
        }
        if (!ReferenceEquals(historyTarget, target))
        {
            ResetHistory();
            historyTarget = target;
        }
        recentPositions[positionIndex] = target.Center;
        positionIndex = (positionIndex + 1) % recentPositions.Length;
        positionCount = Math.Min(positionCount + 1, recentPositions.Length);
        int untilShot = ShotInterval - (int)++NPC.localAI[0];
        if (untilShot > 0)
        {
            if (untilShot <= WarningDuration)
            {
                if (shotWarning == 0)
                {
                    shotDirection = PredictShotDirection(target);
                    NPC.netUpdate = true;
                }
                shotWarning = untilShot;
                DrawShotWarning();
            }
            return;
        }
        NPC.localAI[0] = 0f;
        if (positionCount < 18 || shotWarning == 0) return;
        Vector2 direction = shotDirection;
        ClearShotWarning();
        Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, direction * 7f,
            ModContent.ProjectileType<global::XianXia.Content.Projectiles.BossSpiritBoltProjectile>(),
            BaseDamage / 3, 1f);
    }

    private Vector2 PredictShotDirection(Player target)
    {
        Vector2 offset = target.Center - NPC.Center;
        if (positionCount < 18) return offset.SafeNormalize(Vector2.UnitY);
        Vector2 oldPos = recentPositions[(positionIndex - 18 + recentPositions.Length) % recentPositions.Length];
        const float maximumLead = 112f;
        Vector2 lead = target.Center - oldPos;
        if (lead.LengthSquared() > maximumLead * maximumLead)
            lead = lead.SafeNormalize(Vector2.Zero) * maximumLead;
        return (offset + lead).SafeNormalize(offset.SafeNormalize(Vector2.UnitY));
    }

    private void DrawShotWarning()
    {
        if (Main.dedServ || shotWarning <= 0 || shotWarning % 5 != 0) return;
        Dust.NewDust(NPC.Center + shotDirection * 48f, 6, 6, DustID.MagicMirror,
            shotDirection.X * 2f, shotDirection.Y * 2f);
    }

    private void ClearShotWarning()
    {
        if (shotWarning > 0 && Main.netMode != NetmodeID.MultiplayerClient) NPC.netUpdate = true;
        shotWarning = 0;
        shotDirection = Vector2.Zero;
    }

    internal void WriteShotWarning(BinaryWriter writer)
    {
        writer.Write((byte)shotWarning);
        if (shotWarning == 0) return;
        writer.Write(shotDirection.X);
        writer.Write(shotDirection.Y);
    }

    internal void ReadShotWarning(BinaryReader reader)
    {
        byte remaining = reader.ReadByte();
        Vector2 direction = remaining == 0 ? Vector2.Zero : new Vector2(reader.ReadSingle(), reader.ReadSingle());
        float lengthSquared = direction.LengthSquared();
        if (remaining > WarningDuration || !float.IsFinite(lengthSquared) || lengthSquared < 0.99f || lengthSquared > 1.01f)
            remaining = 0;
        shotWarning = remaining;
        shotDirection = remaining == 0 ? Vector2.Zero : direction;
    }

    private void ResetHistory()
    {
        positionIndex = positionCount = 0;
        historyTarget = null;
        NPC.localAI[0] = 0f;
        ClearShotWarning();
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)

    {

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.Materials.DaoSeveringDust>(), 2, 1, 2));

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.ArchiveRemnantLight>(), 4, 1, 2));

    }

    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 7);
    }
}
