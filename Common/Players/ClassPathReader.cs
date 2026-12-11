using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace XianXia.Common.Players;

// A local reading preference, independent of combat state and world progression.
public sealed class ClassPathReader : ModPlayer
{
    private const string SaveKey = "selectedPath";
    internal int Selected { get; private set; }
    internal int Next => (Selected + 1) % 4;

    internal int Read(bool advance)
    {
        if (advance) Selected = Next;
        return Selected;
    }

    public override void SaveData(TagCompound tag)
    {
        if (Selected != 0) tag[SaveKey] = Selected;
    }

    public override void LoadData(TagCompound tag)
    {
        Selected = tag.ContainsKey(SaveKey) && tag[SaveKey] is int path && path is >= 0 and < 4 ? path : 0;
    }
}
