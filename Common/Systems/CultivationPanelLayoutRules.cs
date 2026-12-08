namespace XianXia.Common.Systems;

public static class CultivationPanelLayoutRules
{
    public static float FitExtent(int pixels,float scale,int maximum)
    {
        float safeScale = float.IsFinite(scale) && scale > 0 ? scale : 1f;
        float viewport = System.Math.Max(1,pixels / safeScale);
        return System.Math.Min(maximum,System.Math.Max(1,viewport - 20));
    }

    internal static (float X, float Y, float Width, float Height) SkillPanelBounds(
        int pixelsWide, int pixelsHigh, float uiScale, float preferredX, float preferredY)
    {
        float scale = float.IsFinite(uiScale) && uiScale > 0 ? uiScale : 1f;
        float width = FitExtent(pixelsWide, scale, 300);
        float height = FitExtent(pixelsHigh, scale, 300);
        return (System.Math.Clamp(float.IsFinite(preferredX) ? preferredX : 0, 0, System.Math.Max(0, pixelsWide / scale - width)),
            System.Math.Clamp(float.IsFinite(preferredY) ? preferredY : 0, 0, System.Math.Max(0, pixelsHigh / scale - height)),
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
        float availableHeight = System.MathF.Floor(FitExtent(pixelsHigh, uiScale, int.MaxValue));
        bool showsProgress = requiredKills > 0;
        const int barHeight = 8, gap = 6;
        int progressHeight = showsProgress ? gap + barHeight : 0;
        if (availableWidth < 40 || availableHeight < 14 + progressHeight || !float.IsFinite(labelWidth) || !float.IsFinite(labelHeight))
            return default;

        int width = (int)System.Math.Min(300f, availableWidth);
        float scale = System.Math.Min(0.8f, width / System.Math.Max(1f, labelWidth));
        scale = System.Math.Min(scale, (availableHeight - progressHeight) / System.Math.Max(1f, labelHeight));
        int textHeight = (int)System.Math.Ceiling(System.Math.Max(0, labelHeight) * scale);
        int barOffset = showsProgress ? textHeight + gap : 0;
        int x = 10 + (int)((availableWidth - width) * 0.5f);
        int y = (int)System.Math.Clamp(240f, 10f, 10f + availableHeight - textHeight - progressHeight);
        float progress = showsProgress ? (float)System.Math.Clamp(kills, 0, requiredKills) / requiredKills : 0f;
        return (x, y, width, barOffset, (int)(width * progress), scale);
    }
}
