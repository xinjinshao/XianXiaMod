using Terraria;

namespace XianXia.Common.Systems;

internal static class EnemyContact
{
    internal static bool HasSight(NPC npc, Player target) =>
        target is { active: true, dead: false }
        && float.IsFinite(npc.position.LengthSquared()) && float.IsFinite(target.position.LengthSquared())
        && Collision.CanHitLine(npc.position, npc.width, npc.height, target.position, target.width, target.height);
}
