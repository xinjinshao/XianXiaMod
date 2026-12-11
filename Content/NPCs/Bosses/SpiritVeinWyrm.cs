using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Systems;
using XianXia.Content.Items.Materials;

namespace XianXia.Content.NPCs.Bosses;

[AutoloadBossHead]
public partial class SpiritVeinWyrm : global::XianXia.Common.NPCs.LinkedWormNPC
{
    private const int BodySegments = 7;
    internal const int DashWarningTicks = 30;
    private const int DashTicks = 42, FinalDashTicks = 54;
    private const float DashAcceleration = 0.11f, DashSpeedMultiplier = 1.5f;
    private Player dashTarget;
    private Vector2 dashWarningOrigin;
    private bool dashCancelledThisFrame;
    internal override bool IsWormHead => true;
    internal const float SegmentSpacing = 34f;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.SpiritVeinWyrm"));
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.lifeMax = BossStatRules.ScaleLife(NPC.lifeMax, balance, bossAdjustment);
    }

    public override void SetDefaults()
    {
        NPC.width = 52;
        NPC.height = 52;
        var stats = BossStatRules.Get(nameof(SpiritVeinWyrm));
        NPC.lifeMax = stats.Life;
        NPC.damage = stats.Damage;
        NPC.defense = 6;
        NPC.knockBackResist = 0f;
        NPC.value = Item.buyPrice(silver: 80);
        NPC.boss = true;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.aiStyle = -1;
        Music = MusicID.Boss1;
    }

    private bool HasValidDashState => NPC.ai[1] is >= -DashWarningTicks and <= FinalDashTicks
        && NPC.ai[1] == MathF.Truncate(NPC.ai[1]) && (NPC.ai[1] == 0f || float.IsFinite(NPC.ai[3]));

    internal override bool ContactEnabled => !dashCancelledThisFrame && HasValidDashState && NPC.ai[1] >= 0f
        && (NPC.ai[1] == 0f || Main.netMode == NetmodeID.MultiplayerClient
            || (dashTarget != null && Main.player is { } players && NPC.target >= 0 && NPC.target < players.Length
                && ReferenceEquals(dashTarget, players[NPC.target])));

    public override void AI()
    {
        dashCancelledThisFrame = false;
        bool hasTarget = BossTargeting.TryGetLivingTarget(NPC, out Player target);
        if (RetireIfUntargeted(hasTarget)) return;
        if (!hasTarget)
        {
            NPC.velocity = new Vector2(0f, -2f);
            if (Main.netMode != NetmodeID.MultiplayerClient) {
                bool changed = NPC.ai[0] != 0f || NPC.ai[1] != 0f || NPC.ai[2] != 0f || NPC.timeLeft > 30;
                NPC.ai[0] = NPC.ai[1] = NPC.ai[2] = NPC.ai[3] = 0f;
                dashTarget = null;
                if (changed) NPC.netUpdate = true;
                NPC.EncourageDespawn(30);
            }
            return;
        }

        EnsureSegments();

        bool phaseTwo = NPC.life < NPC.lifeMax / 2;
        bool finalPhase = NPC.life < NPC.lifeMax / 4;
        AnnouncePhases(phaseTwo, finalPhase);
        SpawnSplitMinions(phaseTwo);

        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        if (!HasValidDashState || (authority && NPC.ai[1] != 0f
            && (!ReferenceEquals(dashTarget, target) || (NPC.ai[1] < 0f && NPC.Center != dashWarningOrigin))))
        {
            dashCancelledThisFrame = true;
            NPC.velocity = Vector2.Zero;
            if (authority)
            {
                NPC.ai[0] = NPC.ai[1] = NPC.ai[3] = 0f;
                dashTarget = null;
                NPC.netUpdate = true;
            }
            return;
        }
        Vector2 toTarget = target.Center - NPC.Center;
        if (NPC.ai[1] == 0f && authority && ++NPC.ai[0] >= (finalPhase ? 180f : phaseTwo ? 210f : 240f))
        {
            NPC.ai[0] = 0f;
            NPC.ai[1] = -DashWarningTicks;
            dashTarget = target;
            dashWarningOrigin = NPC.Center;
            NPC.ai[3] = toTarget.SafeNormalize(Vector2.UnitY).ToRotation();
            NPC.netUpdate = true;
            NPC.velocity = Vector2.Zero;
            return;
        }
        if (NPC.ai[1] < 0f)
        {
            NPC.velocity = Vector2.Zero;
            if (!authority || ++NPC.ai[1] < 0f) return;
            NPC.ai[1] = finalPhase ? FinalDashTicks : DashTicks;
            NPC.netUpdate = true;
        }

        bool dashing = NPC.ai[1] > 0f;
        float baseSpeed = PhaseSpeed(phaseTwo, finalPhase);
        if (dashing)
        {
            baseSpeed *= DashSpeedMultiplier;
        }

        Vector2 aim = dashing ? new Vector2(1f, 0f).RotatedBy(NPC.ai[3]) : toTarget.SafeNormalize(Vector2.UnitY);
        if (!dashing)
        {
            Vector2 wave = aim.RotatedBy(MathHelper.PiOver2) * (float)Math.Sin(NPC.ai[0] * 0.06f) * 120f;
            aim = (toTarget + wave).SafeNormalize(Vector2.UnitY);
        }

        NPC.velocity = Vector2.Lerp(NPC.velocity, aim * baseSpeed, dashing ? DashAcceleration : 0.045f);
        NPC.rotation = NPC.velocity.ToRotation();

        if (dashing)
        {
            if (authority && --NPC.ai[1] == 0f)
            {
                dashTarget = null;
                NPC.netUpdate = true;
            }
        }
        else FireSpiritBolts(target, phaseTwo, finalPhase);
        if (!Main.dedServ) Lighting.AddLight(NPC.Center, 0.05f, 0.28f, 0.2f);
    }

    private static float PhaseSpeed(bool phaseTwo, bool finalPhase) => finalPhase ? 6.8f : phaseTwo ? 5.9f : 4.8f;

    internal Vector2 DashWarningSize()
    {
        bool finalPhase = NPC.life < NPC.lifeMax / 4;
        int ticks = finalPhase ? FinalDashTicks : DashTicks;
        float speed = PhaseSpeed(NPC.life < NPC.lifeMax / 2, finalPhase) * DashSpeedMultiplier;
        float distance = 0f, velocity = 0f;
        for (int tick = 0; tick < ticks; tick++)
        {
            velocity = MathHelper.Lerp(velocity, speed, DashAcceleration);
            distance += velocity;
        }
        float x = Math.Abs(MathF.Cos(NPC.ai[3])), y = Math.Abs(MathF.Sin(NPC.ai[3]));
        return new Vector2(distance + (x * NPC.width + y * NPC.height) * 0.5f,
            y * NPC.width + x * NPC.height);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (!Main.dedServ && NPC.ai[1] < 0f && HasValidDashState)
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, NPC.Center - screenPos, null, Color.OrangeRed * 0.35f,
                NPC.ai[3], new Vector2(0f, 0.5f), DashWarningSize(), SpriteEffects.None, 0f);
        return true;
    }

    public override void OnKill()
    {
        DownedBossSystem.MarkDowned("spirit_vein_wyrm");
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.BossBag(ModContent.ItemType<global::XianXia.Content.Items.TreasureBags.SpiritVeinWyrmBag>()));
        npcLoot.Add(ItemDropRule.MasterModeCommonDrop(ModContent.ItemType<global::XianXia.Content.Items.MasterRewards.SpiritVeinWyrmMonument>()));
        var normal = new LeadingConditionRule(new Conditions.NotExpert());
        normal.OnSuccess(ItemDropRule.Common(ModContent.ItemType<LowGradeSpiritStone>(), 1, 12, 18));
        normal.OnSuccess(ItemDropRule.Common(ModContent.ItemType<SpiritGel>(), 1, 20, 35));
        normal.OnSuccess(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.SpiritVeinWyrmTrophy>(), 10, 1, 1));
        normal.OnSuccess(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.LowGradeSpiritCore>(), 1, 1, 1));
        normal.OnSuccess(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.SpiritVeinScale>(), 1, 12, 18));
        npcLoot.Add(normal);
    }

    private void EnsureSegments()
    {
        if (NPC.localAI[3] == 1f || Main.netMode == NetmodeID.MultiplayerClient)
        {
            return;
        }

        if (SegmentedWormAI.TrySpawnChain(NPC, ModContent.NPCType<SpiritVeinWyrmBody>(),
            ModContent.NPCType<SpiritVeinWyrmTail>(), BodySegments))
            NPC.localAI[3] = 1f;
    }

    private void AnnouncePhases(bool phaseTwo, bool finalPhase)
    {
        if (phaseTwo && NPC.localAI[0] < 1f)
        {
            NPC.localAI[0] = 1f;
            if (!Main.dedServ)
            {
                CombatText.NewText(NPC.Hitbox, Color.Cyan, Language.GetTextValue("Mods.XianXia.Progression.BossPhase.SpiritVeinTremor"));
            }
        }

        if (finalPhase && NPC.localAI[0] < 2f)
        {
            NPC.localAI[0] = 2f;
            if (!Main.dedServ)
            {
                CombatText.NewText(NPC.Hitbox, Color.OrangeRed, Language.GetTextValue("Mods.XianXia.Progression.BossPhase.ShatteredJadeRampage"));
            }
        }
    }

    private void FireSpiritBolts(Player target, bool phaseTwo, bool finalPhase)
    {
        NPC.ai[2]++;
        int shotInterval = finalPhase ? 90 : phaseTwo ? 130 : 180;
        if (Main.netMode == NetmodeID.MultiplayerClient || NPC.ai[2] < shotInterval)
        {
            return;
        }

        NPC.ai[2] = 0f;
        Vector2 aim = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
        int damage = BossStatRules.HostileProjectileDamage(nameof(SpiritVeinWyrm), 4, 12);
        int spread = finalPhase ? 2 : phaseTwo ? 1 : 0;
        for (int i = -spread; i <= spread; i++)
        {
            Vector2 velocity = aim.RotatedBy(MathHelper.ToRadians(10f * i)) * (finalPhase ? 8.5f : 7f);
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                NPC.Center,
                velocity,
                ModContent.ProjectileType<global::XianXia.Content.Projectiles.BossSpiritBoltProjectile>(),
                damage,
                1.2f,
                Main.myPlayer);
        }
    }
}

public class SpiritVeinWyrmBody : global::XianXia.Common.NPCs.LinkedWormNPC
{
    public override void SetStaticDefaults() => Main.npcFrameCount[Type] = 1;

    public override void SetDefaults()
    {
        NPC.width = 48;
        NPC.height = 48;
        NPC.damage = 18;
        NPC.defense = 6;
        NPC.lifeMax = 1200;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.aiStyle = -1;
    }

    public override bool CheckActive() => false;

    public override void AI() => SegmentedWormAI.FollowPreviousSegment(NPC, SpiritVeinWyrm.SegmentSpacing, 0.03f, 0.22f, 0.16f, ModContent.NPCType<SpiritVeinWyrm>());
}

public class SpiritVeinWyrmTail : global::XianXia.Common.NPCs.LinkedWormNPC
{
    public override void SetStaticDefaults() => Main.npcFrameCount[Type] = 1;

    public override void SetDefaults()
    {
        NPC.width = 44;
        NPC.height = 36;
        NPC.damage = 16;
        NPC.defense = 5;
        NPC.lifeMax = 1200;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.aiStyle = -1;
    }

    public override bool CheckActive() => false;

    public override void AI() => SegmentedWormAI.FollowPreviousSegment(NPC, SpiritVeinWyrm.SegmentSpacing, 0.02f, 0.16f, 0.12f, ModContent.NPCType<SpiritVeinWyrm>());
}
