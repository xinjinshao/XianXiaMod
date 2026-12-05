using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Systems;

namespace XianXia.Content.NPCs.Bosses;

public partial class GreenwoodMedicineKingEcho
{
    public const int VineSummonQuota = 3;
    private const int VineSpawnRadius = 120, VineBodySize = 48, VineSpawnLift = 60;
    private Vector2 VineSpawnAnchor => new((int)NPC.Center.X, (int)(NPC.Center.Y - VineSpawnLift));
    private int vineSummonsCreated;
    internal void SpawnVineAdds()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !BossTargeting.HasLivingTarget(NPC)) return;
        int type = ModContent.NPCType<global::XianXia.Content.NPCs.Enemies.HerbGardenVineSpirit>();
        while (vineSummonsCreated < VineSummonQuota) {
            if (!TryVineSpawnPosition(out int x, out int y)) break;
            int index = Terraria.NPC.NewNPC(NPC.GetSource_FromAI(), x, y, type, ai0: NPC.whoAmI);
            if (index < 0 || index >= Main.maxNPCs || index == NPC.whoAmI) break;
            NPC created = Main.npc[index];
            if (created == null || !created.active || created.life <= 0 || created.type != type) break;
            created.target = NPC.target;
            created.netUpdate = true;
            vineSummonsCreated++;
        }
        // A later pattern retries only the missing successful creations. Killed adds never replenish the quota.
    }
    internal bool TryVineSpawnPosition(out int x, out int y)
    {
        x = y = 0;
        if (!float.IsFinite(NPC.Center.X) || !float.IsFinite(NPC.Center.Y)) return false;
        float bottom = NPC.Center.Y - VineSpawnLift;
        if (bottom < 64f || bottom > Main.maxTilesY * 16f - 16f) return false;
        int candidateY = (int)bottom;
        int anchorX = (int)VineSpawnAnchor.X;
        for (int attempt = 0; attempt < 12; attempt++) {
            int candidate = anchorX + Main.rand.Next(-VineSpawnRadius, VineSpawnRadius + 1);
            if (candidate < 40f || candidate > Main.maxTilesX * 16f - 40f) continue;
            int candidateX = candidate;
            // NewNPC takes horizontal center and bottom: validate the full 48x48 body.
            Vector2 topLeft = new(candidateX - VineBodySize / 2f, candidateY - VineBodySize);
            if (Collision.SolidCollision(topLeft, VineBodySize, VineBodySize, acceptTopSurfaces: true)
                || Collision.LavaCollision(topLeft, VineBodySize, VineBodySize)) continue;
            x = candidateX; y = candidateY; return true;
        }
        return false; // Stay inside the telegraphed area; a later pattern can retry elsewhere.
    }

}
