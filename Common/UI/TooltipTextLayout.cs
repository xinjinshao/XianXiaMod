using System.Globalization;
using System.Text;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using XianXia.Common.Systems;

namespace XianXia.Common.UI;

internal static class TooltipTextLayout
{
    internal static string Wrap(string text, int screenWidth, float uiScale)
    {
        int width = System.Math.Max(120, (int)(screenWidth / CultivationPanelLayoutRules.SafeScale(uiScale)) - 32);
        var font = FontAssets.MouseText.Value;
        if (Language.ActiveCulture.Name == "zh-Hans")
        {
            var wrapped = new StringBuilder();
            foreach (string paragraph in text.Split('\n'))
            {
                if (wrapped.Length > 0) wrapped.Append('\n');
                var line = new StringBuilder();
                var elements = StringInfo.GetTextElementEnumerator(paragraph);
                while (elements.MoveNext())
                {
                    string element = elements.GetTextElement();
                    if (line.Length > 0 && font.MeasureString(line.ToString() + element).X > width)
                    {
                        wrapped.Append(line).Append('\n');
                        line.Clear();
                    }
                    line.Append(element);
                }
                wrapped.Append(line);
            }
            return wrapped.ToString();
        }
        string[] lines = Utils.WordwrapString(text, font, width, 64, out int lastLine);
        return string.Join("\n", lines, 0, lastLine + 1);
    }
}
