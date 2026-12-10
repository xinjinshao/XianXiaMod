using System;

using Microsoft.Xna.Framework;

using Terraria;

using Terraria.GameContent.Bestiary;

using Terraria.GameContent.ItemDropRules;

using Terraria.ID;

using Terraria.Localization;

using Terraria.ModLoader;

using XianXia.Common.Systems;

namespace XianXia.Content.NPCs.Bosses;

public partial class OldHeavenDaoCore : ModNPC

{
    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.BossFrameCount;
    }


    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)

    {

        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.OldHeavenDaoCore.Text"));

    }



    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.lifeMax = BossStatRules.ScaleLife(NPC.lifeMax, balance, bossAdjustment);
    }

    public override void SetDefaults()

    {

        NPC.width = 96;

        NPC.height = 96;

        var stats = BossStatRules.Get(nameof(OldHeavenDaoCore));
        NPC.lifeMax = stats.Life;
        NPC.damage = stats.Damage;

        NPC.defense = 100;

        NPC.knockBackResist = 0f;

        NPC.value = Item.buyPrice(gold: 1);

        NPC.boss = true;

        NPC.noGravity = true;

        NPC.noTileCollide = true;

        NPC.HitSound = SoundID.NPCHit4;

        NPC.DeathSound = SoundID.NPCDeath14;

        NPC.aiStyle = -1;

        Music = MusicID.Boss2;

    }



    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 8);
    }

    public override void AI()

    {

        if (!BossTargeting.TryGetLivingTarget(NPC, out Player target))
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) {
                bool changed = NPC.ai[0] != 0f || NPC.ai[1] != 0f || NPC.ai[2] != 0f || NPC.ai[3] != 0f
                    || NPC.timeLeft > 30 || archiveState == 1 || archiveState == 2 || (archiveTimer > 0 && !retryArchiveWarning);
                AbandonArchives();
                ResetModuleClocks(false);
                if (changed) NPC.netUpdate = true;
                NPC.EncourageDespawn(30);
            }
            NPC.velocity = new Vector2(0f, -2f);
            return;
        }

        Vector2 desired = target.Center - NPC.Center;

        float p2 = 0.75f;

        float p3 = 0.35f;

        bool phaseTwo = NPC.life < (int)(NPC.lifeMax * p2);

        bool finalPhase = NPC.life < (int)(NPC.lifeMax * p3);

        if (phaseTwo && NPC.localAI[0] < 1f)

        {

            NPC.localAI[0] = 1f;

            if (!Main.dedServ)

                CombatText.NewText(NPC.Hitbox, Color.Cyan, Language.GetTextValue("Mods.XianXia.Progression.BossPhase.SpiritPressureSurge"));

        }

        if (finalPhase && NPC.localAI[0] < 2f)

        {

            NPC.localAI[0] = 2f;

            if (!Main.dedServ)

                CombatText.NewText(NPC.Hitbox, Color.OrangeRed, Language.GetTextValue("Mods.XianXia.Progression.BossPhase.DaoScarUnstable"));

        }

        if (UpdateCoreArchives(target, phaseTwo, finalPhase)) return;
        if (UpdateCoreModule(target, phaseTwo, finalPhase)) return;

        float speed = finalPhase ? 10.5f : phaseTwo ? 8f : 5.5f;

        NPC.velocity = archiveState == 2 ? Vector2.Zero : Vector2.Lerp(NPC.velocity, desired.SafeNormalize(Vector2.UnitY) * speed, phaseTwo ? 0.055f : 0.035f);

        NPC.rotation = NPC.velocity.ToRotation();

        if (!Main.dedServ) Lighting.AddLight(NPC.Center, 0.15f, 0.12f, 0.22f);



        NPC.ai[0]++;

        int shotInterval = finalPhase ? 72 : phaseTwo ? 110 : 150;

        if (Main.netMode != NetmodeID.MultiplayerClient && NPC.ai[0] >= shotInterval)

        {

            NPC.ai[0] = 0f;

            Vector2 aim = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);

            int damage = BossStatRules.HostileProjectileDamage(nameof(OldHeavenDaoCore), 3, 18);

            for (int i = -1; i <= 1; i++)

            {

                Vector2 velocity = aim.RotatedBy(MathHelper.ToRadians(12f * i)) * (phaseTwo ? 9.5f : 7.5f);

                Projectile.NewProjectile(

                    NPC.GetSource_FromAI(),

                    NPC.Center,

                    velocity,

                    ModContent.ProjectileType<global::XianXia.Content.Projectiles.BossSpiritBoltProjectile>(),

                    damage,

                    1.5f,

                    Main.myPlayer);

            }

        }



    }

    public override void OnKill() => DownedBossSystem.MarkDowned("old_heaven_dao_core");



    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.BossBag(ModContent.ItemType<global::XianXia.Content.Items.TreasureBags.OldHeavenDaoCoreBag>()));
        npcLoot.Add(ItemDropRule.MasterModeCommonDrop(ModContent.ItemType<global::XianXia.Content.Items.MasterRewards.OldHeavenDaoCoreMonument>()));
        var normal = new LeadingConditionRule(new Conditions.NotExpert());
        normal.OnSuccess(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.RouteMaterial>(), 1));
        normal.OnSuccess(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.Materials.DaoSeveringDust>(), 1, 16, 28));
        normal.OnSuccess(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.Materials.DaoSeveringDust>(), 1, 8, 16));
        normal.OnSuccess(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.Materials.LowGradeSpiritStone>(), 1, 8, 16));
        normal.OnSuccess(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.Materials.SpiritGel>(), 4, 3, 8));
        normal.OnSuccess(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.Materials.ArtifactBlankShard>(), 8, 1, 3));
        normal.OnSuccess(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.SilentTabletDecoration>(), 1, 1, 1));
        npcLoot.Add(normal);
    }

}
