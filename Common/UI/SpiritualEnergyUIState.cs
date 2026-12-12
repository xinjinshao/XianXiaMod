using System.Globalization;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Microsoft.Xna.Framework.Input;
using Terraria.Localization;
using XianXia.Common.Systems;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Players;

namespace XianXia.Common.UI;

public class SpiritualEnergyUIState : UIState
{
    private Asset<Texture2D> frameTexture = null!;
    private Asset<Texture2D> fillTexture = null!;

    private bool dragging;
    private Vector2 dragOffset, configuredPosition;
    private Vector2? sessionPosition;

    public void ResetPosition() { CancelDrag(); sessionPosition = null; }

    private void CancelDrag()
    {
        dragging = false;
        CultivationPanelFocus.EndHudDrag(CultivationPanelFocus.HudDragTarget.EnergyBar);
    }

    private (Vector2 Position, float TextureScale) Layout()
    {
        var config = ModContent.GetInstance<XianXiaClientConfig>();
        Vector2 configured = new(config.EnergyBarX, config.EnergyBarY);
        if (configured != configuredPosition) { configuredPosition = configured; ResetPosition(); }
        Vector2 desired = sessionPosition ?? configured;
        float scale = CultivationPanelLayoutRules.SafeScale(Main.UIScale);
        float width = Main.screenWidth / scale, height = Main.screenHeight / scale;
        Texture2D frame = frameTexture.Value;
        float textureScale = CultivationPanelLayoutRules.FitHudScale(width, height, frame.Width, frame.Height);
        return (new Vector2(
            CultivationPanelLayoutRules.ClampHudCoordinate(desired.X, width, frame.Width * textureScale),
            CultivationPanelLayoutRules.ClampHudCoordinate(desired.Y, height, frame.Height * textureScale)), textureScale);
    }

    private bool Contains(Vector2 mouse, Vector2 position, float textureScale) =>
        mouse.X >= position.X && mouse.X < position.X + frameTexture.Value.Width * textureScale
        && mouse.Y >= position.Y && mouse.Y < position.Y + frameTexture.Value.Height * textureScale;

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        if (!CultivationPanelFocus.CanInteractWithEnergyBar(Main.LocalPlayer)
            || !Main.LocalPlayer.GetModPlayer<XianXiaPlayer>().discoveredSpiritualEnergy) { CancelDrag(); return; }
        var (position, textureScale) = Layout();
        Vector2 mouse = Main.MouseScreen / CultivationPanelLayoutRules.SafeScale(Main.UIScale);
        bool shift = Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift);
        if (!dragging && shift && Main.mouseLeft && Main.mouseLeftRelease
            && Contains(mouse, position, textureScale)
            && CultivationPanelFocus.TryBeginHudDrag(CultivationPanelFocus.HudDragTarget.EnergyBar))
        { dragging = true; dragOffset = mouse - position; }
        if (dragging)
        {
            Main.LocalPlayer.mouseInterface = true;
            if (!Main.mouseLeft || !shift) CancelDrag();
            else sessionPosition = mouse - dragOffset;
        }
    }

    public override void OnInitialize()
    {
        frameTexture = ModContent.Request<Texture2D>("XianXia/Common/UI/SpiritualEnergyBarFrame");
        fillTexture = ModContent.Request<Texture2D>("XianXia/Common/UI/SpiritualEnergyBarFill");
    }

    protected override void DrawSelf(SpriteBatch spriteBatch)
    {
        if (Main.gameMenu || Main.dedServ) return;
        Player player = Main.LocalPlayer;
        if (!player.active || player.dead) return;
        XianXiaPlayer modPlayer = player.GetModPlayer<XianXiaPlayer>();
        if (!modPlayer.discoveredSpiritualEnergy)
        {
            return;
        }

        Texture2D frame = frameTexture.Value;
        Texture2D fill = fillTexture.Value;
        var (position, textureScale) = Layout();
        if (textureScale <= 0) return;
        float ratio = modPlayer.maxSpiritualEnergy <= 0 ? 0f : modPlayer.spiritualEnergy / (float)modPlayer.maxSpiritualEnergy;
        ratio = MathHelper.Clamp(ratio, 0f, 1f);

        Rectangle source = new(0, 0, (int)(fill.Width * ratio), fill.Height);
        spriteBatch.Draw(fill, position + new Vector2(2f, 2f) * textureScale, source, Color.White,
            0f, Vector2.Zero, textureScale, SpriteEffects.None, 0f);
        spriteBatch.Draw(frame, position, null, Color.White, 0f, Vector2.Zero, textureScale, SpriteEffects.None, 0f);

        string text = $"{modPlayer.spiritualEnergy}/{modPlayer.maxSpiritualEnergy}";
        Utils.DrawBorderStringFourWay(
            spriteBatch,
            FontAssets.ItemStack.Value,
            text,
            position.X + 52f * textureScale,
            position.Y + 18f * textureScale,
            new Color(115, 255, 230),
            Color.Black,
            Vector2.Zero,
            0.8f * textureScale
        );
        Vector2 mouse = Main.MouseScreen / CultivationPanelLayoutRules.SafeScale(Main.UIScale);
        if (CultivationPanelFocus.CanInteractWithEnergyBar(player)
            && Contains(mouse, position, textureScale))
        {
            player.mouseInterface = true;
            Main.instance.MouseText(FitTooltip(modPlayer, Main.screenWidth, Main.screenHeight, Main.UIScale));
        }
    }

    internal static string TooltipText(XianXiaPlayer player, bool includeDiscoveryDetails = true)
    {
        string summary = CultivationStatusText.Summary(player, includeDiscoveryDetails);
        if (!includeDiscoveryDetails && player.cultivationStage == CultivationStage.None)
            summary += "\n" + Language.GetTextValue("Mods.XianXia.CultivationStatus.CompactDiscovery",
                Language.GetTextValue("Mods.XianXia.Items.SectLedger.DisplayName"));
        return summary + "\n" + Language.GetTextValue("Mods.XianXia.CultivationStatus.DragHint");
    }

    internal static string FitTooltip(XianXiaPlayer player, int screenWidth, int screenHeight, float uiScale)
    {
        string full = WrapTooltip(TooltipText(player), screenWidth, uiScale);
        if (player.cultivationStage != CultivationStage.None
            || FontAssets.MouseText.Value.MeasureString(full).Y * CultivationPanelLayoutRules.SafeScale(uiScale) <= screenHeight - 24)
            return full;
        return WrapTooltip(TooltipText(player, includeDiscoveryDetails: false), screenWidth, uiScale);
    }

    private static string WrapTooltip(string text, int screenWidth, float uiScale)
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
