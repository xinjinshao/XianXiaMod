using Terraria;
using Terraria.ID;
using XianXia.Common.Players;
namespace XianXia.Common.Projectiles;

internal readonly struct ArtifactProjectileOwnerBinding
{
    private readonly Player ownerAtSpawn;
    private readonly long sessionAtSpawn;
    private readonly int slotAtSpawn;
    private readonly bool initialized;
    private ArtifactProjectileOwnerBinding(Player owner,long session,int slot) { ownerAtSpawn = owner; sessionAtSpawn = session; slotAtSpawn = slot; initialized = true; }
    internal static void CaptureOnce(Projectile projectile, ref ArtifactProjectileOwnerBinding binding)
    {
        if (!binding.initialized) binding = Capture(projectile);
    }
    internal static ArtifactProjectileOwnerBinding Capture(Projectile projectile)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Main.player == null || projectile.owner < 0
            || projectile.owner >= Main.maxPlayers || projectile.owner >= Main.player.Length) return new ArtifactProjectileOwnerBinding(null, 0, -1);
        Player owner = Main.player[projectile.owner];
        return owner != null && owner.active && !owner.dead && owner.TryGetModPlayer<XianXiaPlayer>(out var state)
            ? new ArtifactProjectileOwnerBinding(owner,state.ArtifactOwnerSession,projectile.owner) : new ArtifactProjectileOwnerBinding(null, 0, -1);
    }
    internal bool Matches(Projectile projectile,Player owner) => Main.netMode == NetmodeID.MultiplayerClient
        || owner != null && projectile.owner == slotAtSpawn && ReferenceEquals(owner,ownerAtSpawn) && sessionAtSpawn != 0
            && owner.TryGetModPlayer<XianXiaPlayer>(out var state) && state.ArtifactOwnerSession == sessionAtSpawn;
}
