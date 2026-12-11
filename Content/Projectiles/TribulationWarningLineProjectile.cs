using System.IO;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using XianXia.Common.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace XianXia.Content.Projectiles;

public partial class TribulationWarningLineProjectile : ModProjectile
{
    public const int Lifetime = 36;
    public const int CancellationFade = 6;
    private readonly HostileSourceBinding sourceBinding = new();
    private bool strikeReleased, invalidGeometry;
    private bool cueResolved;
    public const int CueWindow = 6;
    public override void OnSpawn(IEntitySource source) => sourceBinding.Capture(source);
    public override bool? CanDamage() => false;
    public override bool CanHitPlayer(Player target) => false;
    public override void SendExtraAI(BinaryWriter writer) { RejectInvalidGeometry(); sourceBinding.Write(writer, Projectile, Lifetime); }
    public override void ReceiveExtraAI(BinaryReader reader) { if (!sourceBinding.Read(reader, Projectile, Lifetime)) strikeReleased = true; }

    private const int StrikeRise = 540;
    public override void SetStaticDefaults()
    {
        // The small marker can be outside the camera while the upper end of the column is visible.
        ProjectileID.Sets.DrawScreenCheckFluff[Type] =
            StrikeRise + TribulationLightningProjectile.StrikeHeight / 2 + MarkerHeight / 2;
    }

    // Leave room above the strike hitbox for tile collision at the top of the map.
    private Vector2 StrikeSpawnCenter => new(Projectile.Center.X, System.Math.Max(48f, Projectile.Center.Y - StrikeRise));

    public override void SetDefaults()
    {
        Projectile.width = MarkerWidth;
        Projectile.height = MarkerHeight;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Lifetime;
        Projectile.netImportant = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.hide = false;
    }

    private bool RejectInvalidGeometry()
    {
        invalidGeometry |= !float.IsFinite(Projectile.Center.X) || !float.IsFinite(Projectile.Center.Y)
            || !float.IsFinite(Projectile.velocity.X) || !float.IsFinite(Projectile.velocity.Y);
        if (!invalidGeometry) return false;
        strikeReleased = cueResolved = true;
        sourceBinding.CancelOnAuthority(Projectile, CancellationFade);
        return true;
    }

    public override void AI()
    {
        if (RejectInvalidGeometry()) { Projectile.velocity = Vector2.Zero; return; }
        Projectile.velocity = Vector2.Zero;
        sourceBinding.CancelIfInvalid(Projectile, CancellationFade, Lifetime);
        Projectile.alpha = sourceBinding.IsCancelled
            ? (int)MathHelper.Lerp(255f, 180f, System.Math.Clamp(Projectile.timeLeft / (float)CancellationFade, 0f, 1f))
            : (int)MathHelper.Lerp(40f, 180f, Projectile.timeLeft / (float)Lifetime);
        if (Main.dedServ) return;
        bool showsWarning = HasVisibleWarning();
        if (!cueResolved && Main.netMode != NetmodeID.Server) {
            // Late joins and rewound snapshots must not replay an expired warning cue.
            if (Projectile.timeLeft > Lifetime || Projectile.timeLeft <= Lifetime - CueWindow)
                cueResolved = true;
            else if (showsWarning) {
                cueResolved = true;
                SoundEngine.PlaySound(SoundID.Item15 with { Volume = 0.4f, MaxInstances = 3, Identifier = "XianXia:TribulationWarning" },Projectile.Center);
            }
        }
        if (!showsWarning) return;
        Lighting.AddLight(Projectile.Center, 0.12f, 0.22f, 0.35f);

        if (Main.rand.NextBool(2))
        {
            Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Electric);
            dust.noGravity = true;
            dust.velocity *= 0.15f;
        }
    }

    private bool HasVisibleWarning() => !strikeReleased && !invalidGeometry
        && Projectile.timeLeft > 0 && Projectile.timeLeft <= Lifetime && sourceBinding.IsValid();

    internal int PreviewExtension => sourceBinding.HasPlayerParent ? PersonalMarkerOffset
        : sourceBinding.HasNpcParent ? 0 : 300;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !HasVisibleWarning()) return false;

        Vector2 spawn = StrikeSpawnCenter - Main.screenPosition;
        float markerY = Projectile.Center.Y - Main.screenPosition.Y;
        int halfHeight = TribulationLightningProjectile.StrikeHeight / 2;
        double left = System.Math.Floor(spawn.X - TribulationLightningProjectile.StrikeWidth / 2f);
        double top = System.Math.Floor(System.Math.Min(spawn.Y, markerY) - halfHeight);
        // NPCs mark the target directly. Personal and ambient markers sit above it.
        double bottom = System.Math.Ceiling(System.Math.Max(spawn.Y, markerY + PreviewExtension) + halfHeight);
        if (!(left >= int.MinValue && left <= int.MaxValue - TribulationLightningProjectile.StrikeWidth
            && top >= int.MinValue && bottom <= int.MaxValue && bottom - top is > 0d and <= int.MaxValue))
            return false;

        var bounds = new Rectangle((int)left, (int)top, TribulationLightningProjectile.StrikeWidth, (int)(bottom - top));
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, bounds, Color.Cyan * 0.35f);
        return true;
    }

    public override void OnKill(int timeLeft)
    {
        if (RejectInvalidGeometry() || Main.netMode == NetmodeID.MultiplayerClient || timeLeft != 0 || strikeReleased || !sourceBinding.IsValid())
        {
            return;
        }

        strikeReleased = true;
        Vector2 velocity = new(0f, 11f);
        Projectile.NewProjectile(
            sourceBinding.StrikeSource(Projectile),
            StrikeSpawnCenter,
            velocity,
            ModContent.ProjectileType<TribulationLightningProjectile>(),
            Projectile.damage,
            1.5f,
            Projectile.owner);
    }
}
