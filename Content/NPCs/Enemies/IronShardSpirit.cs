using System;
using System.IO;

using Microsoft.Xna.Framework;

using Terraria;

using Terraria.GameContent.Bestiary;

using Terraria.GameContent.ItemDropRules;

using Terraria.ID;

using Terraria.ModLoader;

namespace XianXia.Content.NPCs.Enemies;

public partial class IronShardSpirit : SpiritTideEligibleEnemy

{
    private Player dashTarget;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.EnemyFrameCount;
    }


    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)

    {

        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.IronShardSpirit.Text"));

    }



    public override void SetDefaults()

    {

        NPC.width = 48;

        NPC.height = 48;

        NPC.lifeMax = 70;

        NPC.damage = 22;

        NPC.defense = 6;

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
        if (!global::XianXia.Common.Systems.EnemySpawnRules.Allows(nameof(IronShardSpirit), Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord)) return 0f;


        return spawnInfo.Player.InModBiome<global::XianXia.Content.Biomes.SunkenFurnaceVeinBiome>() ? 0.18f : 0f;

    }



    public override Color? GetAlpha(Color drawColor) => HasFinishedSummonWarning() ? null : Color.OrangeRed;

    private const int DashInterval = 75;
    private const int DashWarningDuration = 25;
    private int dashWarning;
    private bool dashWarningActive;
    internal bool DashAllowsContact => !dashWarningActive;
    private Vector2 dashDirection;

    public override void PostAI()
    {
        if (!NPC.active) return;
        NPC.rotation = NPC.velocity.X * 0.04f;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            DrawDashWarning();
            if (dashWarning > 0) dashWarning--;
            return;
        }
        if (!SynchronizeSummonTarget() || !HasFinishedSummonWarning()) return;
        if (!NPC.GetGlobalNPC<global::XianXia.Common.Systems.SpiritTideEnemies>().CanAttack
            || !global::XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(NPC, out Player target)
            || !Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height))
        {
            NPC.localAI[0] = 0f;
            dashTarget = null;
            ClearDashWarning();
            return;
        }
        if (!ReferenceEquals(dashTarget, target))
        {
            NPC.localAI[0] = 0f;
            dashTarget = target;
            ClearDashWarning();
        }
        int remaining = DashInterval - (int)++NPC.localAI[0];
        if (remaining > 0)
        {
            if (UsesDashWarning && remaining <= DashWarningDuration)
            {
                if (dashWarning == 0)
                {
                    dashDirection = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
                    dashWarningActive = true;
                    NPC.netUpdate = true;
                }
                dashWarning = remaining;
                DrawDashWarning();
            }
            return;
        }
        NPC.localAI[0] = 0f;
        if (UsesDashWarning && dashWarning == 0) return;
        float swarmBonus = 1f;
        foreach (NPC other in Main.ActiveNPCs)
        {
            if (other.whoAmI == NPC.whoAmI || other.type != NPC.type
                || Vector2.Distance(NPC.Center, other.Center) >= 200f) continue;
            swarmBonus += 0.25f;
            if (swarmBonus >= 2f) break;
        }
        Vector2 direction = UsesDashWarning ? dashDirection : (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
        NPC.velocity = direction * (11f * swarmBonus);
        ClearDashWarning();
        NPC.rotation = NPC.velocity.X * 0.04f;
        NPC.netUpdate = true;
    }

    private void DrawDashWarning()
    {
        if (Main.dedServ || dashWarning <= 0 || dashWarning % 5 != 0) return;
        Dust.NewDust(NPC.Center + dashDirection * 32f, 6, 6, DustID.Torch, dashDirection.X * 2f, dashDirection.Y * 2f);
    }

    private void ClearDashWarning()
    {
        if (dashWarning > 0) NPC.netUpdate = true;
        dashWarning = 0;
        dashWarningActive = false;
        dashDirection = Vector2.Zero;
    }

    internal void WriteDashWarning(BinaryWriter writer)
    {
        writer.Write((byte)dashWarning);
        if (dashWarning == 0) return;
        writer.Write(dashDirection.X);
        writer.Write(dashDirection.Y);
    }

    internal void ReadDashWarning(BinaryReader reader)
    {
        byte remaining = reader.ReadByte();
        Vector2 direction = remaining == 0 ? Vector2.Zero : new Vector2(reader.ReadSingle(), reader.ReadSingle());
        float lengthSquared = direction.LengthSquared();
        if (remaining > DashWarningDuration || !float.IsFinite(lengthSquared) || lengthSquared < 0.99f || lengthSquared > 1.01f)
            remaining = 0;
        dashWarning = remaining;
        // Local countdown expiry only stops the visual. The authority releases contact protection.
        dashWarningActive = remaining > 0;
        dashDirection = remaining == 0 ? Vector2.Zero : direction;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)

    {

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.Materials.ArtifactBlankShard>(), 2, 1, 2));

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.Materials.FurnaceSlagIron>(), 4, 1, 2));

    }

    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 7);
    }
}
