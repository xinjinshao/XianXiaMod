using System;
using System.Globalization;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
namespace XianXia.Common.UI;

public class ResponsiveTextButton : UITextPanel<string>
{
    private string fullText;
    private readonly float textScale;
    private float lastTextWidth = -1;
    public ResponsiveTextButton(string text,float scale = .75f) : base(text,scale) { fullText = text; textScale = scale; }
    public void SetFullText(string text)
    {
        fullText = text; lastTextWidth = -1;
        SetText(text,textScale,false); Recalculate();
    }
    public override void Recalculate()
    {
        MinWidth.Set(0,0); base.Recalculate();
        if (fullText == null) return;
        float width = Math.Max(0,GetInnerDimensions().Width);
        if (Math.Abs(width - lastTextWidth) < .01f) return;
        lastTextWidth = width;
        string shown = FitLabel(width);
        if (shown != Text) SetText(shown,textScale,false);
    }

    private string FitLabel(float width)
    {
        const string ellipsis = "…";
        var font = FontAssets.MouseText.Value;
        if (font.MeasureString(fullText).X * textScale <= width)
            return fullText;
        if (font.MeasureString(ellipsis).X * textScale > width)
            return string.Empty;

        int[] elementStarts = StringInfo.ParseCombiningCharacters(fullText);
        for (int index = elementStarts.Length - 1; index > 0; index--)
        {
            string candidate = fullText[..elementStarts[index]] + ellipsis;
            if (font.MeasureString(candidate).X * textScale <= width)
                return candidate;
        }
        return ellipsis;
    }
    protected override void DrawSelf(SpriteBatch spriteBatch)
    {
        base.DrawSelf(spriteBatch);
        if (IsMouseHovering) Main.hoverItemName = fullText;
    }
}
