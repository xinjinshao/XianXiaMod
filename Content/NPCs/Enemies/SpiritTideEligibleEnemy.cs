using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace XianXia.Content.NPCs.Enemies;

public abstract class SpiritTideEligibleEnemy : ModNPC
{
    // This hook is the engine's natural spawning entry point. Pass its
    // provenance explicitly so the event can distinguish it from summons.
    public override int SpawnNPC(int tileX, int tileY) =>
        NPC.NewNPC(new EntitySource_SpawnNPC(), tileX * 16 + 8, tileY * 16, Type);
}
