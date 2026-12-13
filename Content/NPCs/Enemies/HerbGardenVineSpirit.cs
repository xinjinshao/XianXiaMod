using System;

using Microsoft.Xna.Framework;

using Terraria;

using Terraria.GameContent.Bestiary;

using Terraria.GameContent.ItemDropRules;

using Terraria.ID;

using Terraria.ModLoader;

namespace XianXia.Content.NPCs.Enemies;

public partial class HerbGardenVineSpirit : ModNPC

{
    private const int BaseDamage = 24;
    private const int ShotInterval = 130;
    private const int WarningDuration = 25;
    private Player shotTarget;
    private int shotWarning;
    private Vector2 shotDirection;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.EnemyFrameCount;
    }


    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)

    {

        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.HerbGardenVineSpirit.Text"));

    }



    public override void SetDefaults()

    {

        NPC.width = 48;

        NPC.height = 48;

        NPC.lifeMax = 140;

        NPC.damage = BaseDamage;

        NPC.defense = 8;

        NPC.value = 70f;

        NPC.knockBackResist = 0.45f;

        NPC.HitSound = SoundID.NPCHit1;

        NPC.DeathSound = SoundID.NPCDeath1;

        NPC.aiStyle = NPCAIStyleID.Bat;

        AIType = NPCID.CaveBat;

        NPC.noGravity = true;



    }



    public override float SpawnChance(NPCSpawnInfo spawnInfo)

    {
        if (!global::XianXia.Common.Systems.EnemySpawnRules.Allows(nameof(HerbGardenVineSpirit), Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord)) return 0f;


        return spawnInfo.Player.InModBiome<global::XianXia.Content.Biomes.GreenwoodHerbGardenBiome>() ? 0.18f : 0f;

    }



    public override void PostAI()
    {
        if (!NPC.active || !SynchronizeSummonTarget()) return;
        if (!global::XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(NPC, out Player target))
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) ResetShot(null);
            return;
        }
        float distance = Vector2.Distance(NPC.Center, target.Center);
        if (distance < 160f) NPC.velocity *= 0.92f;
        if (++NPC.localAI[0] >= 90f)
        {
            NPC.localAI[0] = 0f;
            if (Main.netMode != NetmodeID.MultiplayerClient && NPC.life > 0 && NPC.life < NPC.lifeMax)
            {
                NPC.life += Math.Min(4, NPC.lifeMax - NPC.life);
                NPC.netUpdate = true;
            }
            if (!Main.dedServ)
                for (int i = 0; i < 6; i++)
                    Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.Grass, 0f, -0.6f);
        }
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            DrawShotWarning();
            if (shotWarning > 0) shotWarning--;
            return;
        }
        if (!Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height))
        {
            ResetShot(null);
            return;
        }
        if (!ReferenceEquals(shotTarget, target)) ResetShot(target);

        const int warningStart = ShotInterval - WarningDuration;
        int elapsed = (int)++NPC.localAI[1];
        if (elapsed >= warningStart && !(distance > 160f && distance < 480f))
        {
            ResetShot(target);
            NPC.localAI[1] = warningStart - 1;
            return;
        }
        if (elapsed == warningStart)
        {
            shotDirection = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
            NPC.netUpdate = true;
        }
        if (elapsed < ShotInterval)
        {
            if (elapsed >= warningStart) shotWarning = ShotInterval - elapsed;
            DrawShotWarning();
            return;
        }
        if (shotWarning == 0)
        {
            ResetShot(target);
            return;
        }
        Vector2 velocity = shotDirection * 6f;
        ResetShot(target);
        Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity,
            ModContent.ProjectileType<global::XianXia.Content.Projectiles.EnemySpiritBoltProjectile>(),
            BaseDamage / 3, 0.8f);
    }

    private void ResetShot(Player target)
    {
        NPC.localAI[1] = 0f;
        shotTarget = target;
        if (shotWarning > 0) NPC.netUpdate = true;
        shotWarning = 0;
        shotDirection = Vector2.Zero;
    }

    private void DrawShotWarning()
    {
        if (Main.dedServ || shotWarning <= 0 || shotWarning % 5 != 0) return;
        Dust.NewDust(NPC.Center + shotDirection * 36f, 4, 4, DustID.Grass,
            shotDirection.X * 2f, shotDirection.Y * 2f);
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)

    {

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.Materials.GreenwoodRoot>(), 2, 1, 2));

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.HerbDew>(), 3, 1, 2));

    }

    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 7);
    }
}
