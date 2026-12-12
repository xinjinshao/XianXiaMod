using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private (int Type, string Prefix, string[] Sources, int ExtraLines)[] breakthroughDrawCases;
    private int breakthroughDrawIndex;
    private bool injectingBreakthroughHover;
    private bool breakthroughDrawFailed;
    private const int DetailedCatalogCaseCount = 3;
    private int BreakthroughDrawCount => breakthroughDrawCases.Length + DetailedCatalogCaseCount;

    private bool CheckBreakthroughTooltipRendering()
    {
        if (breakthroughDrawFailed) return false;
        if (breakthroughDrawCases is null)
        {
            if (!CheckBreakthroughTooltipSizes()) return false;
            breakthroughDrawCases = GetBreakthroughTooltipCases();
        }
        return breakthroughDrawIndex == BreakthroughDrawCount;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (breakthroughDrawCases is null || breakthroughDrawFailed || breakthroughDrawIndex >= BreakthroughDrawCount) return;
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
            var previous = (Main.HoverItem, Main.mouseX, Main.mouseY, Main.keyState);
            try
            {
                bool detailed = breakthroughDrawIndex >= breakthroughDrawCases.Length;
                Main.HoverItem = new Item(breakthroughDrawCases[DrawCaseIndex()].Type);
                Main.keyState = detailed ? new KeyboardState(Keys.LeftShift) : new KeyboardState();
                Main.mouseX = Main.screenWidth - 4;
                Main.mouseY = Main.screenHeight - 4;
                injectingBreakthroughHover = true;
                Main.instance.MouseText(Main.HoverItem.Name, Main.HoverItem.rare);
                draw.Invoke(null, null);
            }
            finally
            {
                injectingBreakthroughHover = false;
                (Main.HoverItem, Main.mouseX, Main.mouseY, Main.keyState) = previous;
            }
            return true;
        }, InterfaceScaleType.UI));
    }

    internal void ObserveBreakthroughDraw(Item item, ReadOnlyCollection<DrawableTooltipLine> lines)
    {
        if (!injectingBreakthroughHover || breakthroughDrawFailed || breakthroughDrawIndex >= BreakthroughDrawCount) return;
        bool detailed = breakthroughDrawIndex >= breakthroughDrawCases.Length;
        var (type, prefix, sources, extraLines) = breakthroughDrawCases[DrawCaseIndex()];
        if (item.type != type) return;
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
        static string WithoutWhitespace(string value) => new(value.Where(character => !char.IsWhiteSpace(character)).ToArray());
        var shown = lines.Where(line => line.Name.StartsWith(prefix, System.StringComparison.Ordinal))
            .Select(line => WithoutWhitespace(line.Text));
        bool hasCatalog = lines.Any(line => line.Name is "BossSourceScope" or "EnemySourceScope");
        bool expectsCompactView = DrawCaseIndex() >= breakthroughDrawCases.Length - DetailedCatalogCaseCount;
        bool hasCatalogHint = lines.Any(line => line.Name == "BreakthroughDetailedCatalog");
        if (detailed ? !hasCatalog || shown.Any() || hasCatalogHint
            : !shown.SequenceEqual(sources.Select(WithoutWhitespace))
                || lines.Count(line => line.Name is "PillStationRecipe" or "PillShopSource") != extraLines
                || expectsCompactView && (hasCatalog || !hasCatalogHint))
        {
            breakthroughDrawFailed = true;
            FailWipe($"drawn breakthrough tooltip missing source: {item.ModItem.Name}");
            return;
        }
        breakthroughDrawIndex++;
        Report($"Loopback drew breakthrough tooltip {role} item={item.ModItem.Name} lines={lines.Count} detailed={detailed}");
    }

    private int DrawCaseIndex() => breakthroughDrawIndex < breakthroughDrawCases.Length
        ? breakthroughDrawIndex : breakthroughDrawIndex - DetailedCatalogCaseCount;
}

public sealed class BreakthroughTooltipDrawAudit : GlobalItem
{
    public override void PostDrawTooltip(Item item, ReadOnlyCollection<DrawableTooltipLine> lines) =>
        ModContent.GetInstance<LocalMultiplayerAuditSystem>().ObserveBreakthroughDraw(item, lines);
}
