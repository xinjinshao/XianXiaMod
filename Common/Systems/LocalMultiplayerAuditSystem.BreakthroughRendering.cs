using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool testingBreakthroughDraw;
    private int breakthroughDrawIndex;
    private int breakthroughDrawType;
    private bool injectingBreakthroughHover;
    private bool breakthroughDrawFailed;

    private bool CheckBreakthroughTooltipRendering()
    {
        if (breakthroughDrawFailed) return false;
        if (breakthroughDrawIndex == 2) return true;
        if (!testingBreakthroughDraw)
        {
            if (!CheckBreakthroughTooltipSizes()) return false;
            testingBreakthroughDraw = true;
        }
        return false;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!testingBreakthroughDraw || breakthroughDrawFailed || breakthroughDrawIndex >= 2) return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (index < 0) return;

        var draw = typeof(Main).GetMethod("DrawPendingMouseText", BindingFlags.NonPublic | BindingFlags.Static);
        if (draw is null)
        {
            breakthroughDrawFailed = true;
            FailWipe("native tooltip draw entry point unavailable");
            return;
        }
        layers.Insert(index, new LegacyGameInterfaceLayer("XianXia: Audit breakthrough hover", () =>
        {
            var previous = (Main.HoverItem, Main.mouseX, Main.mouseY);
            breakthroughDrawType = breakthroughDrawIndex == 0
                ? ModContent.ItemType<StarEclipseCrystal>() : ModContent.ItemType<FoundationPill>();
            try
            {
                Main.HoverItem = new Item(breakthroughDrawType);
                Main.mouseX = Main.screenWidth - 4;
                Main.mouseY = Main.screenHeight - 4;
                injectingBreakthroughHover = true;
                Main.instance.MouseText(Main.HoverItem.Name, Main.HoverItem.rare);
                draw.Invoke(null, null);
            }
            finally
            {
                injectingBreakthroughHover = false;
                (Main.HoverItem, Main.mouseX, Main.mouseY) = previous;
            }
            return true;
        }, InterfaceScaleType.UI));
    }

    internal void ObserveBreakthroughDraw(Item item, ReadOnlyCollection<DrawableTooltipLine> lines)
    {
        if (!injectingBreakthroughHover || breakthroughDrawFailed || item.type != breakthroughDrawType) return;
        float uiScale = Main.UIScale;
        foreach (var line in lines)
        {
            Vector2 size = line.Font.MeasureString(line.Text) * line.BaseScale;
            if (line.X < 0 || line.Y < 0 || (line.X + size.X) * uiScale > Main.screenWidth
                || (line.Y + size.Y) * uiScale > Main.screenHeight)
            {
                breakthroughDrawFailed = true;
                FailWipe($"drawn breakthrough tooltip outside viewport: {item.ModItem.Name}/{line.Name} at {line.X},{line.Y} size={size}");
                return;
            }
        }
        string requiredPrefix = breakthroughDrawIndex == 0 ? "GoldenCoreCrystalSource" : "FoundationRecipes";
        if (!lines.Any(line => line.Name.StartsWith(requiredPrefix, System.StringComparison.Ordinal)))
        {
            breakthroughDrawFailed = true;
            FailWipe($"drawn breakthrough tooltip missing source: {item.ModItem.Name}");
            return;
        }
        breakthroughDrawIndex++;
        Report($"Loopback drew breakthrough tooltip {role} item={item.ModItem.Name} lines={lines.Count}");
    }
}

public sealed class BreakthroughTooltipDrawAudit : GlobalItem
{
    public override void PostDrawTooltip(Item item, ReadOnlyCollection<DrawableTooltipLine> lines) =>
        ModContent.GetInstance<LocalMultiplayerAuditSystem>().ObserveBreakthroughDraw(item, lines);
}
