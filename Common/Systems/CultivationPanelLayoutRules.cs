namespace XianXia.Common.Systems;

public static class CultivationPanelLayoutRules
{
    internal static float SafeScale(float scale) => float.IsFinite(scale) && scale > 0 ? scale : 1f;

    internal static float ClampHudCoordinate(float preferred, float viewport, float extent) =>
        System.Math.Clamp(float.IsFinite(preferred) ? preferred : 0, 0, System.Math.Max(0, viewport - extent));

    internal static float FitHudScale(float viewportWidth, float viewportHeight, int textureWidth, int textureHeight) =>
        System.Math.Min(1f, System.Math.Min(System.Math.Max(0, viewportWidth) / textureWidth,
            System.Math.Max(0, viewportHeight) / textureHeight));

    public static float FitExtent(int pixels,float scale,int maximum)
    {
        float safeScale = SafeScale(scale);
        float viewport = System.Math.Max(1,pixels / safeScale);
        return System.Math.Min(maximum,System.Math.Max(1,viewport - 20));
    }

    internal static (float X, float Y, float Width, float Height) SkillPanelBounds(
        int pixelsWide, int pixelsHigh, float uiScale, float preferredX, float preferredY)
    {
        float scale = SafeScale(uiScale);
        float width = FitExtent(pixelsWide, scale, 300);
        float height = FitExtent(pixelsHigh, scale, 300);
        return (ClampHudCoordinate(preferredX, pixelsWide / scale, width),
            ClampHudCoordinate(preferredY, pixelsHigh / scale, height),
            width, height);
    }

    internal static float RevealRow(float scroll, float viewHeight, float contentHeight, float rowTop, float rowHeight)
    {
        if (viewHeight <= 0 || contentHeight <= viewHeight)
            return 0;

        float bottom = rowTop + rowHeight;
        if (rowTop < scroll || rowHeight >= viewHeight)
            scroll = rowTop;
        else if (bottom > scroll + viewHeight)
            scroll = bottom - viewHeight;
        return System.Math.Clamp(scroll, 0f, contentHeight - viewHeight);
    }

    internal static (int X, int Y, int Width, int BarOffset, int Fill, float TextScale) SpiritTideHud(
        int pixelsWide, int pixelsHigh, float uiScale, float labelWidth, float labelHeight, int kills, int requiredKills)
    {
        float availableWidth = FitExtent(pixelsWide, uiScale, int.MaxValue);
        float availableHeight = System.MathF.Floor(FitExtent(pixelsHigh, uiScale, int.MaxValue / 2));
        bool showsProgress = requiredKills > 0;
        const int barHeight = 8, gap = 6;
        int progressHeight = showsProgress ? gap + barHeight : 0;
        if (availableWidth < 40 || availableHeight < 14 + progressHeight ||
            !float.IsFinite(labelWidth) || !float.IsFinite(labelHeight) || labelWidth <= 0 || labelHeight <= 0)
            return default;

        int width = (int)System.Math.Min(300f, availableWidth);
        float scale = System.Math.Min(0.8f, width / System.Math.Max(1f, labelWidth));
        scale = System.Math.Min(scale, (availableHeight - progressHeight) / System.Math.Max(1f, labelHeight));
        // The float division can round upward. Keep the rounded pixel height
        // inside the exact budget used by the position clamp.
        int textBudget = (int)availableHeight - progressHeight;
        int textHeight = (int)System.Math.Min(textBudget, System.Math.Ceiling((double)labelHeight * scale));
        int barOffset = showsProgress ? textHeight + gap : 0;
        int x = 10 + (int)((availableWidth - width) * 0.5f);
        int y = (int)System.Math.Clamp(240f, 10f, 10f + availableHeight - textHeight - progressHeight);
        float progress = showsProgress ? (float)System.Math.Clamp(kills, 0, requiredKills) / requiredKills : 0f;
        return (x, y, width, barOffset, (int)(width * progress), scale);
    }
}
