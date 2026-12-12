using System.Collections.Generic;
using System.Collections.ObjectModel;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.UI;
using XianXia.Common.Systems;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Weapons;

namespace XianXia.Common.Items;

internal static class BreakthroughTooltip
{
    internal static bool UsesCompactCatalog(Item item) =>
        !Main.dedServ && item.ModItem is HeavenDaoFragment or Moonbone or DaoSeveringDust;

    internal static bool ShowDetailedCatalog =>
        Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift);

    internal static void AddCatalogSources(ModItem item, List<TooltipLine> tooltips, string prefix, string[] sources)
    {
        if (Main.dedServ || !ShowDetailedCatalog)
        {
            AddSources(item.Mod, tooltips, prefix, sources);
            if (!Main.dedServ)
                AddSource(item.Mod, tooltips, "BreakthroughDetailedCatalog",
                    Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.DetailedCatalog"));
        }
    }

    internal static void AddSources(Mod mod, List<TooltipLine> tooltips, string prefix, string[] sources)
    {
        for (int index = 0; index < sources.Length; index++)
            AddSource(mod, tooltips, prefix + index, sources[index]);
    }

    internal static void AddSource(Mod mod, List<TooltipLine> tooltips, string name, string source)
    {
        string text = Main.dedServ ? source : TooltipTextLayout.Wrap(source, PlayerInput.RealScreenWidth, Main.UIScale);
        tooltips.Add(new TooltipLine(mod, name, text));
    }

    internal static void WrapCatalog(List<TooltipLine> tooltips, int start)
    {
        for (int i = start; i < tooltips.Count; i++)
            tooltips[i].Text = TooltipTextLayout.Wrap(tooltips[i].Text, PlayerInput.RealScreenWidth, Main.UIScale);
    }
}

public sealed class BreakthroughTooltipPosition : GlobalItem
{
    public override bool AppliesToEntity(Item entity, bool lateInstantiation) =>
        entity.ModItem is QiDrawingTalisman or QiCondensingPill or FoundationPill or StarEclipseCrystal
            or OldHeavenDaoScroll or HeavenDaoFragment or Moonbone or DaoSeveringDust;

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (Main.dedServ) return;
        var font = FontAssets.MouseText.Value;
        float width = PlayerInput.RealScreenWidth / CultivationPanelLayoutRules.SafeScale(Main.UIScale) - 32;
        foreach (TooltipLine line in tooltips)
            if (font.MeasureString(line.Text).X > width)
                line.Text = TooltipTextLayout.Wrap(line.Text, PlayerInput.RealScreenWidth, Main.UIScale);
    }

    public override bool PreDrawTooltip(Item item, ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y)
    {
        float scale = CultivationPanelLayoutRules.SafeScale(Main.UIScale);
        var font = FontAssets.MouseText.Value;
        float width = 0, height = 0;
        foreach (TooltipLine line in lines)
        {
            var size = font.MeasureString(line.Text);
            width = System.Math.Max(width, size.X);
            height += size.Y + 4;
        }

        const int padding = 8;
        int right = System.Math.Max(padding, (int)(PlayerInput.RealScreenWidth / scale - width) - padding);
        int bottom = System.Math.Max(padding, (int)(PlayerInput.RealScreenHeight / scale - height) - padding);
        x = System.Math.Clamp(x, padding, right);
        y = System.Math.Clamp(y, padding, bottom);
        return true;
    }
}
