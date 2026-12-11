using Terraria.ModLoader.IO;

namespace XianXia.Common.Systems;

// Typed NBT getters throw on incompatible stored types. Recover each field
// independently and leave gameplay bounds to the owning system.
internal static class SaveTagValues
{
    internal static object Raw(this TagCompound tag, string key) =>
        tag.ContainsKey(key) ? tag[key] : null;

    internal static int ReadInteger(this TagCompound tag, string key) => tag.ReadOptionalInteger(key) ?? 0;

    internal static int? ReadOptionalInteger(this TagCompound tag, string key) => tag.Raw(key) switch
    {
        byte value => value,
        short value => value,
        int value => value,
        long value when value is >= int.MinValue and <= int.MaxValue => (int)value,
        _ => null
    };

    internal static bool ReadFlag(this TagCompound tag, string key) =>
        tag.Raw(key) is true or (byte)1;
}
