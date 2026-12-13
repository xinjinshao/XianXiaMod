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

public class ShatteredJadeWorm : SpiritTideEligibleEnemy
{
    private byte dashSequence;
    private Player dashTarget;
    private const int DashInterval = 120;
    private const int WarningDuration = 25;
    private int dashWarning;
    internal int DashWarningTicks => dashWarning;
    internal byte DashSequence => dashSequence;
    private bool dashWarningActive;
    private Vector2 dashDirection;
    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.EnemyFrameCount;
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.ShatteredJadeWorm"));
    }

    public override void SetDefaults()
    {
        NPC.width = 44;
        NPC.height = 20;
        NPC.damage = 14;
        NPC.defense = 4;
        NPC.lifeMax = 60;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.value = 60f;
        NPC.aiStyle = -1;
        NPC.knockBackResist = 0.4f;
    }

    public override float SpawnChance(NPCSpawnInfo spawnInfo)
    {
        if (!global::XianXia.Common.Systems.EnemySpawnRules.Allows(nameof(ShatteredJadeWorm), Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord)) return 0f;

        return spawnInfo.Player.InModBiome<ShallowSpiritVeinsBiome>() ? 0.2f : 0f;
    }

    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 7);
    }

    public override void AI()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            NPC.rotation = NPC.velocity.LengthSquared() > 16f ? NPC.velocity.ToRotation() : NPC.velocity.X * 0.05f;
            DrawDashWarning();
            if (dashWarning > 0) dashWarning--;
            return;
        }
        if (!NPC.GetGlobalNPC<global::XianXia.Common.Systems.SpiritTideEnemies>().CanAttack
            || !global::XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(NPC, out Player target))
        {
            if (NPC.ai[0] != 0f || NPC.velocity.X != 0f) NPC.netUpdate = true;
            NPC.ai[0] = 0f;
            dashTarget = null;
            ClearDashWarning();
            NPC.velocity.X = 0f;
            return;
        }
        if (dashTarget != null && !ReferenceEquals(dashTarget, target))
        {
            if (NPC.ai[0] != 0f) NPC.netUpdate = true;
            NPC.ai[0] = 0f;
            ClearDashWarning();
        }
        dashTarget = target;
        bool canSeeTarget = Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height);
        if (!canSeeTarget)
        {
            if (NPC.ai[0] != 0f) NPC.netUpdate = true;
            NPC.ai[0] = 0f;
            ClearDashWarning();
        }
        if (!canSeeTarget || ++NPC.ai[0] < DashInterval)
        {
            int remaining = DashInterval - (int)NPC.ai[0];
            if (canSeeTarget && remaining <= WarningDuration)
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
            NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, Math.Sign(target.Center.X - NPC.Center.X) * 2.5f, 0.04f);
            NPC.rotation = NPC.velocity.X * 0.05f;
            if (canSeeTarget && NPC.ai[0] % 30f == 0f) NPC.netUpdate = true;
            return;
        }
        NPC.ai[0] = 0f;
        if (dashWarning == 0) return;
        NPC.velocity = DashVelocity();
        ClearDashWarning();
        NPC.rotation = NPC.velocity.ToRotation();
        dashSequence = unchecked((byte)(dashSequence + 1));
        NPC.netUpdate = true;
        DrawDash();
    }

    private Vector2 DashVelocity() => dashDirection * 9f - Vector2.UnitY * 2f;

    private void DrawDashWarning()
    {
        if (Main.dedServ || dashWarning <= 0 || dashWarning % 5 != 0) return;
        Vector2 direction = DashVelocity().SafeNormalize(Vector2.UnitX);
        Dust.NewDust(NPC.Center + direction * 36f, 6, 6, DustID.Stone, direction.X * 2f, direction.Y * 2f);
    }

    private void ClearDashWarning()
    {
        if (dashWarning > 0) NPC.netUpdate = true;
        dashWarning = 0;
        dashWarningActive = false;
        dashDirection = Vector2.Zero;
    }

    private void DrawDash()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < 4; i++)
            Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.Stone, -NPC.velocity.X * 0.2f, -NPC.velocity.Y * 0.2f);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(dashSequence);
        writer.Write((byte)dashWarning);
        if (dashWarning == 0) return;
        writer.Write(dashDirection.X);
        writer.Write(dashDirection.Y);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        byte sequence = reader.ReadByte();
        byte remaining = reader.ReadByte();
        Vector2 direction = remaining == 0 ? Vector2.Zero : new Vector2(reader.ReadSingle(), reader.ReadSingle());
        float lengthSquared = direction.LengthSquared();
        if (remaining > WarningDuration || !float.IsFinite(lengthSquared) || lengthSquared < 0.99f || lengthSquared > 1.01f)
            remaining = 0;
        dashWarning = remaining;
        // Local visual expiry must not re-enable contact before the authority releases or cancels.
        dashWarningActive = remaining > 0;
        dashDirection = remaining == 0 ? Vector2.Zero : direction;
        if (sequence != dashSequence)
        {
            dashSequence = sequence;
            DrawDash();
        }
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        => !dashWarningActive && global::XianXia.Common.Systems.EnemyContact.HasSight(NPC, target);

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<LowGradeSpiritStone>(), 2, 1, 2));
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<SpiritGel>(), 3));
    }
}
