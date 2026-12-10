using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
namespace XianXia.Common.Systems;
public class SpiritTideUISystem : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ) return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (index < 0) return;

        layers.Insert(index, new LegacyGameInterfaceLayer("XianXia: Spirit Tide", () =>
        {
            if (Main.gameMenu) return true;

            string label = ModContent.GetInstance<SpiritTideSystem>().HudText(Main.LocalPlayer);
            if (label == null) return true;
            Vector2 size = FontAssets.MouseText.Value.MeasureString(label);
            var layout = CultivationPanelLayoutRules.SpiritTideHud(Main.screenWidth, Main.screenHeight, Main.UIScale,
                size.X, size.Y, SpiritTideSystem.Kills, SpiritTideSystem.RequiredKills);
            if (layout.Width == 0) return true;

            var color = new Color(120, 245, 220);
            float labelX = layout.X + (layout.Width - size.X * layout.TextScale) * 0.5f;
            Utils.DrawBorderString(Main.spriteBatch, label, new Vector2(labelX, layout.Y), color, layout.TextScale);
            if (!SpiritTideSystem.Active) return true;
            int barY = layout.Y + layout.BarOffset;
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(layout.X, barY, layout.Width, 8), Color.Black);
            if (layout.Fill > 0)
                Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(layout.X, barY, layout.Fill, 8), color);
            return true;
        }, InterfaceScaleType.UI));
    }
}
