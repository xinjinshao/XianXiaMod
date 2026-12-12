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
        {
            string text = Main.dedServ ? sources[index] : TooltipTextLayout.Wrap(sources[index], Main.screenWidth, Main.UIScale);
            tooltips.Add(new TooltipLine(mod, prefix + index, text));
        }
    }
}
