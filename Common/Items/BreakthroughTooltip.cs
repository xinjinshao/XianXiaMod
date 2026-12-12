using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;
using XianXia.Common.UI;

namespace XianXia.Common.Items;

internal static class BreakthroughTooltip
{
    internal static void AddSources(Mod mod, List<TooltipLine> tooltips, string prefix, string[] sources)
    {
        for (int index = 0; index < sources.Length; index++)
            AddSource(mod, tooltips, prefix + index, sources[index]);
    }

    internal static void AddSource(Mod mod, List<TooltipLine> tooltips, string name, string source)
    {
        string text = Main.dedServ ? source : TooltipTextLayout.Wrap(source, Main.screenWidth, Main.UIScale);
        tooltips.Add(new TooltipLine(mod, name, text));
    }
}
