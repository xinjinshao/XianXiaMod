using System;
using System.IO;

using Microsoft.Xna.Framework;

using Terraria;

using Terraria.GameContent.Bestiary;

using Terraria.GameContent.ItemDropRules;

using Terraria.ID;

using Terraria.ModLoader;

namespace XianXia.Content.NPCs.Enemies;

public class ThunderPatternHawk : ModNPC

{
    private const int DiveInterval = 140;
    private const int WarningDuration = 30;
    private int diveWarning;
    private Player diveTarget;
    private Vector2 diveDirection;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.EnemyFrameCount;
    }


    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)

    {

        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.ThunderPatternHawk.Text"));

    }



    public override void SetDefaults()

    {

        NPC.width = 48;

        NPC.height = 48;

        NPC.lifeMax = 300;

        NPC.damage = 48;

        NPC.defense = 18;

        NPC.value = 150f;

        NPC.knockBackResist = 0.45f;

        NPC.HitSound = SoundID.NPCHit1;

        NPC.DeathSound = SoundID.NPCDeath1;

        NPC.aiStyle = NPCAIStyleID.Bat;

        AIType = NPCID.CaveBat;

        NPC.noGravity = true;



    }



    public override float SpawnChance(NPCSpawnInfo spawnInfo)

    {
        if (!global::XianXia.Common.Systems.EnemySpawnRules.Allows(nameof(ThunderPatternHawk), Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord)) return 0f;


        return spawnInfo.Player.InModBiome<global::XianXia.Content.Biomes.ThunderMarshCloudsBiome>() ? 0.18f : 0f;

    }



    public override void PostAI()
    {
        if (!Main.dedServ && NPC.velocity.LengthSquared() > 80f)
            Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.Electric, -NPC.velocity.X * 0.1f, -NPC.velocity.Y * 0.1f);
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            DrawDiveWarning();
            if (diveWarning > 0) diveWarning--;
            return;
        }
        if (!global::XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(NPC, out Player target)
            || !Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height)
            || (diveTarget != null && !ReferenceEquals(diveTarget, target)))
        {
            if (NPC.localAI[1] > 0f)
            {
                NPC.velocity *= 0.3f;
                NPC.netUpdate = true;
            }
            NPC.localAI[0] = NPC.localAI[1] = 0f;
            diveTarget = null;
            SetDiveWarning(0);
            return;
        }
        diveTarget = target;
        bool diving = NPC.localAI[1] > 0f;
        if (++NPC.localAI[0] < (diving ? 30 : DiveInterval))
        {
            if (!diving)
            {
                int remaining = DiveInterval - (int)NPC.localAI[0];
                if (remaining <= WarningDuration && diveWarning == 0)
                    diveDirection = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
                SetDiveWarning(remaining <= WarningDuration ? remaining : 0);
                DrawDiveWarning();
            }
            return;
        }
        NPC.localAI[0] = 0f;
        if (diving)
        {
            NPC.localAI[1] = 0f;
            NPC.velocity *= 0.3f;
        }
        else
        {
            Vector2 direction = diveDirection;
            SetDiveWarning(0);
            if (direction == Vector2.Zero)
                return;
            NPC.localAI[1] = 1f;
            NPC.velocity = direction * 15f;
        }
        NPC.netUpdate = true;
    }

    private void SetDiveWarning(int remaining)
    {
        if ((remaining > 0) != (diveWarning > 0)) NPC.netUpdate = true;
        diveWarning = remaining;
        if (remaining == 0) diveDirection = Vector2.Zero;
    }

    private void DrawDiveWarning()
    {
        if (!Main.dedServ && diveWarning > 0 && diveWarning % 5 == 0)
            Dust.NewDust(NPC.Center + diveDirection * (32 + (WarningDuration - diveWarning) * 4),
                4, 4, DustID.Electric, diveDirection.X, diveDirection.Y);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)diveWarning);
        if (diveWarning == 0)
            return;
        writer.Write(diveDirection.X);
        writer.Write(diveDirection.Y);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        byte remaining = reader.ReadByte();
        Vector2 direction = remaining == 0 ? Vector2.Zero : new Vector2(reader.ReadSingle(), reader.ReadSingle());
        float length = direction.LengthSquared();
        bool valid = remaining is > 0 and <= WarningDuration && float.IsFinite(length) && Math.Abs(length - 1f) < 0.01f;
        diveWarning = valid ? remaining : 0;
        diveDirection = valid ? direction : Vector2.Zero;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)

    {

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.ThunderPatternFeather>(), 2, 1, 2));

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.Materials.TribulationCloudDew>(), 5, 1, 2));

    }

    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 7);
    }
}
