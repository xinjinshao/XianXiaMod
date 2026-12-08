using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.UI;

namespace XianXia.Common.Systems;

#nullable enable

public class SpiritualEnergyUISystem : ModSystem
{
    private UserInterface? userInterface;
    private SpiritualEnergyUIState? state;
    private UserInterface? skillInterface;
    private ArtifactSkillUIState? skillState;

    public override void Load()
    {
        if (Main.dedServ)
        {
            return;
        }

        state = new SpiritualEnergyUIState();
        state.Activate();
        userInterface = new UserInterface();
        userInterface.SetState(state);
        skillState = new ArtifactSkillUIState(); skillState.Activate(); skillInterface = new UserInterface(); skillInterface.SetState(skillState);
    }

    public override void Unload()
    {
        OnWorldUnload();
        state = null;
        userInterface = null;
        skillInterface = null;
        skillState = null;
    }

    public override void OnWorldUnload()
    {
        state?.ResetPosition();
        skillState?.ResetPosition();
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (!Main.gameMenu && Main.LocalPlayer.active && !Main.LocalPlayer.dead && Main.LocalPlayer.GetModPlayer<Common.Players.XianXiaPlayer>().discoveredSpiritualEnergy && !CultivationPanelFocus.MaterialPanelOpen) skillInterface?.Update(gameTime);
        else skillState?.CancelDrag();
        userInterface?.Update(gameTime);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Resource Bars"));
        if (index == -1)
        {
            return;
        }

        layers.Insert(index + 1, new LegacyGameInterfaceLayer(
            "XianXia: Spiritual Energy",
            delegate
            {
                userInterface?.Draw(Main.spriteBatch, new GameTime());
                if (!Main.gameMenu && Main.LocalPlayer.active && !Main.LocalPlayer.dead && Main.LocalPlayer.GetModPlayer<Common.Players.XianXiaPlayer>().discoveredSpiritualEnergy && !CultivationPanelFocus.MaterialPanelOpen) skillInterface?.Draw(Main.spriteBatch, new GameTime());
                return true;
            },
            InterfaceScaleType.UI)
        );
    }
}
