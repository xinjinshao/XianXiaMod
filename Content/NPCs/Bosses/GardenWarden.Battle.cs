using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Systems;
using XianXia.Content.Projectiles;

namespace XianXia.Content.NPCs.Bosses;

// Hand-maintained battle hooks; the generated defaults and loot stay in GardenWarden.cs.
public partial class GardenWarden
{
    public const int BriarCastTicks = 60, RecoveryTicks = 50, DashWarningTicks = 36, DashTicks = 24;
    public const float DashLineLength = DashTicks * 14f + 48f;
    public const int MaximumSession = 0x00ffffff; // Exactly representable in projectile float AI.
    private static int nextSession;
    private Player battleTargetPlayer;
    private Vector2 dashWarningOrigin;
    public int HazardSession { get; private set; }
    public int BattleTarget { get; private set; } = -1;
    public bool HasLivingBattleTarget => HazardSession > 0 && NPC.active && NPC.life > 0
        && NPC.target >= 0 && NPC.target < Main.maxPlayers && BattleTarget == NPC.target
        && Main.player != null && NPC.target < Main.player.Length
        && Main.player[NPC.target] is Player player && player.active && !player.dead && !player.ghost
        && (Main.netMode == NetmodeID.MultiplayerClient || ReferenceEquals(battleTargetPlayer, player))
        && Finite(NPC.Center) && Finite(NPC.velocity) && Finite(player.Center) && Finite(player.velocity)
        && Vector2.DistanceSquared(NPC.Center, player.Center) <= 4000f * 4000f;
    private const int Chase = 0, Briars = 1, Recovery = 2, DashWarning = 3, Dash = 4, DashRecovery = 5;
    private bool FinalPhase => NPC.life < NPC.lifeMax * 0.35f;
    private bool PhaseTwo => NPC.life < NPC.lifeMax * 0.65f;
    private static bool Finite(Vector2 value) => float.IsFinite(value.LengthSquared());
    private void Enter(int state)
    {
        NPC.ai[0] = state; NPC.ai[1] = 0; NPC.netUpdate = true;
    }
    private void RenewSession(Player target)
    {
        nextSession = nextSession >= MaximumSession ? 1 : nextSession + 1;
        HazardSession = nextSession; BattleTarget = NPC.target; battleTargetPlayer = target; NPC.netUpdate = true;
    }
    private void CancelBattle()
    {
        NPC.velocity *= 0.9f;
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        HazardSession = 0; BattleTarget = -1; battleTargetPlayer = null; Enter(Chase); NPC.EncourageDespawn(30);
    }
    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(HazardSession); writer.Write(BattleTarget);
    }
    public override void ReceiveExtraAI(BinaryReader reader)
    {
        int session = reader.ReadInt32(), target = reader.ReadInt32();
        HazardSession = session > 0 && session <= MaximumSession ? session : 0;
        BattleTarget = target >= 0 && target < Main.maxPlayers ? target : -1;
    }
    public override void AI()
    {
        if (!EnemyTargeting.TryGetLivingTarget(NPC, out Player target) || !Finite(NPC.Center)
            || !Finite(target.Center) || !Finite(target.velocity)
            || Vector2.DistanceSquared(NPC.Center, target.Center) > 4000f * 4000f)
        { CancelBattle(); return; }
        bool server = Main.netMode != NetmodeID.MultiplayerClient;
        if (server && (HazardSession == 0 || BattleTarget != NPC.target || !ReferenceEquals(battleTargetPlayer, target)))
        {
            if (NPC.ai[0] == Dash) NPC.velocity = Vector2.Zero;
            RenewSession(target);
            Enter(Chase);
        }
        if (!float.IsFinite(NPC.ai[0]) || NPC.ai[0] != MathF.Truncate(NPC.ai[0])
            || !float.IsFinite(NPC.ai[1]) || NPC.ai[0] < Chase || NPC.ai[0] > DashRecovery)
        { if (server) Enter(Chase); return; }
        NPC.ai[1]++;
        switch ((int)NPC.ai[0])
        {
            case Chase:
                Vector2 perch = target.Center + new Vector2(target.direction >= 0 ? -220 : 220, -120);
                NPC.velocity = Vector2.Lerp(NPC.velocity, (perch - NPC.Center).SafeNormalize(Vector2.UnitY)
                    * (FinalPhase ? 8f : PhaseTwo ? 6f : 4.5f), 0.06f);
                if (!server) break;
                if (NPC.ai[1] % 90 == 0) FireSeeds(target);
                if (NPC.ai[1] >= (FinalPhase ? 110 : PhaseTwo ? 140 : 180)) BeginBriars(target);
                break;
            case Briars:
                NPC.velocity *= 0.88f;
                if (server && NPC.ai[1] >= BriarCastTicks) Enter(Recovery);
                break;
            case Recovery:
                NPC.velocity *= 0.92f;
                if (server && NPC.ai[1] >= RecoveryTicks)
                {
                    if (!FinalPhase) { Enter(Chase); break; }
                    Vector2 aim = BossTargeting.PredictPosition(target, 8f, 160f) - NPC.Center;
                    Vector2 locked = NPC.Center + aim.SafeNormalize(Vector2.UnitY) * DashLineLength;
                    NPC.velocity = Vector2.Zero;
                    dashWarningOrigin = NPC.Center;
                    NPC.ai[2] = locked.X; NPC.ai[3] = locked.Y; Enter(DashWarning);
                }
                break;
            case DashWarning:
                NPC.velocity = Vector2.Zero;
                if (server && NPC.Center != dashWarningOrigin) { Enter(DashRecovery); break; }
                if (server && NPC.ai[1] >= DashWarningTicks)
                {
                    if (!TryGetDashDirection(out Vector2 direction)) { Enter(DashRecovery); break; }
                    NPC.velocity = direction * 14f;
                    Enter(Dash);
                }
                break;
            case Dash:
                if (NPC.ai[1] >= DashTicks)
                {
                    NPC.velocity = Vector2.Zero;
                    if (server) Enter(DashRecovery);
                }
                break;
            case DashRecovery:
                NPC.velocity *= 0.9f;
                if (server && NPC.ai[1] >= RecoveryTicks) Enter(Chase);
                break;
        }
        NPC.rotation = NPC.velocity.ToRotation();
        if (Main.dedServ) return;
        Lighting.AddLight(NPC.Center, 0.12f, 0.22f, 0.06f);
        if (NPC.localAI[3] != NPC.ai[0])
        {
            NPC.localAI[3] = NPC.ai[0];
            if (NPC.ai[0] == Briars || NPC.ai[0] == DashWarning)
                CombatText.NewText(NPC.Hitbox, Color.LightGreen, Language.GetTextValue(
                    NPC.ai[0] == Briars ? "Mods.XianXia.GardenBattle.Briars" : "Mods.XianXia.GardenBattle.Dash"));
        }
    }
    private static int SeedAndBriarDamage => BossStatRules.HostileProjectileDamage(nameof(GardenWarden), 3, 8);

    private void FireSeeds(Player target)
    {
        Vector2 aim = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
        for (int i = -1; i <= 1; i++)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, aim.RotatedBy(i * 0.21f) * 7.5f,
                ModContent.ProjectileType<BossSpiritBoltProjectile>(), SeedAndBriarDamage, 1f, Main.myPlayer);
    }
    private void BeginBriars(Player target)
    {
        // Locked at cast time; two strips leave a 144-pixel central lane. The final
        // phase adds outer strips without filling that lane or following the player.
        Vector2 anchor = target.Bottom + new Vector2(Math.Clamp(target.velocity.X * 8f, -96f, 96f), -24f);
        const float marginX = GardenBriarPatch.PatchWidth / 2f + 16f;
        const float marginY = GardenBriarPatch.PatchHeight / 2f + 16f;
        float right = Main.maxTilesX * 16f - marginX, bottom = Main.maxTilesY * 16f - marginY;
        if (bottom < marginY) { Enter(Recovery); return; }
        anchor.Y = Math.Clamp(anchor.Y, marginY, bottom);
        NPC.ai[2] = anchor.X; NPC.ai[3] = anchor.Y;
        int pairs = FinalPhase ? 2 : 1;
        for (int pair = 1; pair <= pairs; pair++)
            for (int sign = -1; sign <= 1; sign += 2) {
                Vector2 center = anchor + new Vector2(sign * pair * 112f, 0f);
                if (center.X < marginX || center.X > right) continue;
                Projectile.NewProjectile(NPC.GetSource_FromAI(), center, Vector2.Zero,
                    ModContent.ProjectileType<GardenBriarPatch>(), SeedAndBriarDamage, 0f, Main.myPlayer,
                    NPC.whoAmI, HazardSession);
            }
        Enter(Briars);
    }
    private bool TryGetDashDirection(out Vector2 direction)
    {
        Vector2 delta = new Vector2(NPC.ai[2], NPC.ai[3]) - NPC.Center;
        float lengthSquared = delta.LengthSquared();
        direction = Vector2.Zero;
        if (!float.IsFinite(lengthSquared) || lengthSquared <= 0f) return false;
        direction = delta.SafeNormalize(Vector2.Zero);
        return true;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => HasLivingBattleTarget
        && (NPC.ai[0] == Chase || NPC.ai[0] == Dash && NPC.ai[1] is >= 0f and < DashTicks)
        && target is { active: true, dead: false, ghost: false } && float.IsFinite(target.Center.LengthSquared())
        && Collision.CanHitLine(NPC.Center, 1, 1, target.Center, 1, 1);
    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || NPC.ai[0] != DashWarning || !TryGetDashDirection(out Vector2 direction)) return true;
        float width = Math.Abs(direction.Y) * NPC.width + Math.Abs(direction.X) * NPC.height;
        spriteBatch.Draw(TextureAssets.MagicPixel.Value, NPC.Center - screenPos, null,
            Color.LightGreen * 0.35f, direction.ToRotation(), new Vector2(0f, 0.5f),
            new Vector2(DashLineLength, width), SpriteEffects.None, 0f);
        return true;
    }
}
