using System;
using System.IO;

using Microsoft.Xna.Framework;

using Terraria;

using Terraria.GameContent.Bestiary;

using Terraria.GameContent.ItemDropRules;

using Terraria.ID;

using Terraria.ModLoader;

namespace XianXia.Content.NPCs.Enemies;

public class MiasmaFlowerMoth : SpiritTideEligibleEnemy

{
    private const float PoisonRadius = 128f;
    private const int PulseInterval = 45;
    private const int WarningFrame = 30;
    private bool warningShown;
    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.EnemyFrameCount;
    }


    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)

    {

        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.MiasmaFlowerMoth.Text"));

    }



    public override void SetDefaults()

    {

        NPC.width = 48;

        NPC.height = 48;

        NPC.lifeMax = 90;

        NPC.damage = 20;

        NPC.defense = 4;

        NPC.value = 60f;

        NPC.knockBackResist = 0.45f;

        NPC.HitSound = SoundID.NPCHit1;

        NPC.DeathSound = SoundID.NPCDeath1;

        NPC.aiStyle = NPCAIStyleID.Bat;

        AIType = NPCID.CaveBat;

        NPC.noGravity = true;



    }



    public override float SpawnChance(NPCSpawnInfo spawnInfo)

    {
        if (!global::XianXia.Common.Systems.EnemySpawnRules.Allows(nameof(MiasmaFlowerMoth), Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord)) return 0f;


        return spawnInfo.Player.InModBiome<global::XianXia.Content.Biomes.GreenwoodHerbGardenBiome>() ? 0.18f : 0f;

    }



    public override void PostAI()
    {
        NPC.velocity *= 0.985f;
        if (!NPC.GetGlobalNPC<global::XianXia.Common.Systems.SpiritTideEnemies>().CanAttack)
        {
            if (Main.netMode == NetmodeID.Server && NPC.localAI[0] != 0f) NPC.netUpdate = true;
            NPC.localAI[0] = 0f;
            warningShown = false;
            return;
        }
        NPC.localAI[0]++;
        if (NPC.localAI[0] == WarningFrame && Main.netMode == NetmodeID.Server) NPC.netUpdate = true;
        if (NPC.localAI[0] < PulseInterval)
        {
            if (!Main.dedServ && NPC.localAI[0] >= WarningFrame && !warningShown)
            {
                warningShown = true;
                DrawPoisonRing(warning: true);
            }
            return;
        }
        NPC.localAI[0] = 0f;
        warningShown = false;
        if (Main.netMode != NetmodeID.MultiplayerClient)
            foreach (Player player in Main.ActivePlayers)
                if (!player.dead && !player.ghost && Vector2.DistanceSquared(player.Center, NPC.Center) <= PoisonRadius * PoisonRadius
                    && Collision.CanHitLine(NPC.position, NPC.width, NPC.height, player.position, player.width, player.height))
                    global::XianXia.Common.Systems.AuthoritativeBuffSync.Apply(player, BuffID.Poisoned, 90);
        if (!Main.dedServ) DrawPoisonRing(warning: false);
    }

    public override void SendExtraAI(BinaryWriter writer) => writer.Write((byte)NPC.localAI[0]);

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        byte frame = reader.ReadByte();
        if (frame >= PulseInterval) return;
        NPC.localAI[0] = frame;
        if (frame < WarningFrame) warningShown = false;
    }

    private void DrawPoisonRing(bool warning)
    {
        const int particles = 16;
        float speed = warning ? 0f : 0.01f;
        for (int i = 0; i < particles; i++)
        {
            float angle = MathHelper.TwoPi * i / particles;
            Vector2 offset = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * PoisonRadius;
            Dust.NewDust(NPC.Center + offset, 4, 4, DustID.Poisoned,
                offset.X * speed, offset.Y * speed, warning ? 150 : 100, default, warning ? 0.6f : 0.85f);
        }
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        => global::XianXia.Common.Systems.EnemyContact.HasSight(NPC, target);

    public override void ModifyNPCLoot(NPCLoot npcLoot)

    {

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.HerbDew>(), 2, 1, 2));

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.CinnabarPowder>(), 3, 1, 2));

    }

    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 7);
    }
}
