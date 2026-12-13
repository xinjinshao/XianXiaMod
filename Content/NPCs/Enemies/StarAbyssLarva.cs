using System;
using System.IO;

using Microsoft.Xna.Framework;

using Terraria;

using Terraria.GameContent.Bestiary;

using Terraria.GameContent.ItemDropRules;

using Terraria.ID;

using Terraria.ModLoader;

namespace XianXia.Content.NPCs.Enemies;

public class StarAbyssLarva : ModNPC

{
    private const int LeapWindup = 90;
    private const int LeapWarningDuration = 25;
    private const int LeapRecovery = 90;
    private const int LeapSlowWindow = 30;
    private Player leapTarget;
    private int leapWarning;
    private Vector2 leapDirection;
    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.EnemyFrameCount;
    }


    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)

    {

        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.StarAbyssLarva.Text"));

    }



    public override void SetDefaults()

    {

        NPC.width = 48;

        NPC.height = 48;

        NPC.lifeMax = 260;

        NPC.damage = 46;

        NPC.defense = 18;

        NPC.value = 130f;

        NPC.knockBackResist = 0.45f;

        NPC.HitSound = SoundID.NPCHit1;

        NPC.DeathSound = SoundID.NPCDeath1;

        NPC.aiStyle = NPCAIStyleID.Fighter;

        AIType = NPCID.Zombie;



    }



    public override float SpawnChance(NPCSpawnInfo spawnInfo)

    {
        if (!global::XianXia.Common.Systems.EnemySpawnRules.Allows(nameof(StarAbyssLarva), Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord)) return 0f;


        return spawnInfo.Player.InModBiome<global::XianXia.Content.Biomes.StarAbyssRiftBiome>() ? 0.18f : 0f;

    }



    public override void PostAI()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            DrawLeapWarning();
            if (leapWarning > 0) leapWarning--;
            return;
        }
        if (!global::XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(NPC, out Player target)
            || (leapTarget != null && !ReferenceEquals(leapTarget, target)))
        {
            if (NPC.localAI[1] > 0f) NPC.netUpdate = true;
            NPC.localAI[0] = NPC.localAI[1] = 0f;
            leapTarget = null;
            SetLeapWarning(0);
            return;
        }
        leapTarget = target;
        float distanceSquared = Vector2.DistanceSquared(target.Center, NPC.Center);
        bool canSeeTarget = distanceSquared < 260f * 260f
            && Collision.CanHitLine(NPC.Center, 1, 1, target.Center, 1, 1);
        NPC.localAI[0] = canSeeTarget ? Math.Min(LeapWindup, NPC.localAI[0] + 1f) : 0f;
        if (NPC.localAI[1] > 0f)
        {
            bool canSlow = NPC.localAI[1] > LeapRecovery - LeapSlowWindow;
            NPC.localAI[1]--;
            if (canSlow && distanceSquared < 40f * 40f && canSeeTarget)
                global::XianXia.Common.Systems.AuthoritativeBuffSync.Apply(target, BuffID.Slow,
                Main.netMode == NetmodeID.Server ? 30 : 2, Main.netMode == NetmodeID.Server ? 15 : -1);
            if (NPC.localAI[1] == 0f) NPC.netUpdate = true;
        }
        else if (NPC.localAI[0] >= LeapWindup)
        {
            NPC.localAI[0] = 0f;
            if (leapWarning > 0)
            {
                Vector2 leap = leapDirection * 8f;
                leap.Y -= 4f;
                NPC.velocity = leap;
                NPC.localAI[1] = LeapRecovery;
                NPC.netUpdate = true;
            }
        }
        int untilLeap = (int)Math.Max(LeapWindup - NPC.localAI[0], NPC.localAI[1]);
        // The recovery branch cannot launch until the frame after it reaches zero.
        if (untilLeap == 0) untilLeap = 1;
        int remaining = canSeeTarget && untilLeap is > 0 and <= LeapWarningDuration ? untilLeap : 0;
        if (remaining > 0 && leapWarning == 0)
            leapDirection = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
        SetLeapWarning(remaining);
        DrawLeapWarning();
    }

    private void SetLeapWarning(int remaining)
    {
        if ((remaining > 0) != (leapWarning > 0)) NPC.netUpdate = true;
        leapWarning = remaining;
        if (remaining == 0) leapDirection = Vector2.Zero;
    }

    private void DrawLeapWarning()
    {
        if (!Main.dedServ && leapWarning > 0 && leapWarning % 5 == 0)
            Dust.NewDust(NPC.Center + leapDirection * 36f, 6, 6, DustID.MagicMirror, leapDirection.X * 2f, -1f);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)leapWarning);
        if (leapWarning == 0) return;
        writer.Write(leapDirection.X);
        writer.Write(leapDirection.Y);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        byte remaining = reader.ReadByte();
        Vector2 direction = remaining == 0 ? Vector2.Zero : new Vector2(reader.ReadSingle(), reader.ReadSingle());
        float lengthSquared = direction.LengthSquared();
        if (remaining > LeapWarningDuration || !float.IsFinite(lengthSquared) || lengthSquared < 0.99f || lengthSquared > 1.01f)
            remaining = 0;
        leapWarning = remaining;
        leapDirection = remaining == 0 ? Vector2.Zero : direction;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        => global::XianXia.Common.Systems.EnemyContact.HasSight(NPC, target);

    public override void ModifyNPCLoot(NPCLoot npcLoot)

    {

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.AbyssDust>(), 2, 1, 2));

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.DarkBlueSpiritFluid>(), 5, 1, 2));

    }

    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 7);
    }
}
