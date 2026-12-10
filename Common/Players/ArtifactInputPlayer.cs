using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using XianXia.Common.Systems;

namespace XianXia.Common.Players;

public class ArtifactInputPlayer : ModPlayer
{
    public ArtifactSkill? SelectedPanelSkill { get; private set; }
    public override void Initialize() => SelectedPanelSkill = null;
    public override void OnEnterWorld() => SelectedPanelSkill = null;
    public override void UpdateDead() => SelectedPanelSkill = null;

    internal static void RequestPanelSkill(Player player, ArtifactSkill skill)
    {
        if (PanelUnavailableReason(player, skill) == null)
            ArtifactSkillTransactions.Request(player, skill);
    }

    internal static string PanelUnavailableReason(Player player, ArtifactSkill skill) =>
        Main.dedServ || player == null || player.whoAmI != Main.myPlayer || !CanUseSkillPanel(player)
            || CultivationPanelFocus.MaterialPanelOpen || CultivationPanelFocus.HudDragActive
            ? "Mods.XianXia.Skills.PanelInputBlocked"
            : ArtifactSkillTransactions.UnavailableReason(player, skill);

    private static bool CanUseSkillPanel(Player player) =>
        CultivationPanelFocus.CanInteractWithMaterialPanel(player) && !Main.playerInventory
        && player.GetModPlayer<XianXiaPlayer>().discoveredSpiritualEnergy;

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer || Main.gameMenu || Main.blockInput || Main.drawingPlayerChat || !Player.active || Player.dead || Player.noItems || Player.CCed) { SelectedPanelSkill = null; return; }
        if (CultivationPanelFocus.MaterialPanelOpen || CultivationPanelFocus.HudDragActive) { SelectedPanelSkill = null; return; }
        if (!CanUseSkillPanel(Player)) SelectedPanelSkill = null;
        else {
            bool next = ArtifactKeybindSystem.PanelNextKey?.JustPressed == true, previous = ArtifactKeybindSystem.PanelPreviousKey?.JustPressed == true;
            if (ArtifactKeybindSystem.PanelCancelKey?.JustPressed == true || next && previous) { SelectedPanelSkill = null; return; }
            if (next || previous) {
                SelectedPanelSkill = SelectedPanelSkill is ArtifactSkill selected
                    ? ArtifactSkillRules.StepPanelSkill(selected,previous)
                    : ArtifactSkillTransactions.HeldSkill(Player.HeldItem) ?? (previous ? ArtifactSkillRules.LastPanelSkill : ArtifactSkill.SwordBurst);
                return;
            }
            if (ArtifactKeybindSystem.PanelCastKey?.JustPressed == true && SelectedPanelSkill is ArtifactSkill panelSkill) {
                RequestPanelSkill(Player, panelSkill);
                return;
            }
        }
        if (ArtifactKeybindSystem.WardSkillKey?.JustPressed == true) ArtifactSkillTransactions.Request(Player, ArtifactSkill.WardGuard);
        else if (ArtifactKeybindSystem.ArtifactSkillKey?.JustPressed == true && ArtifactSkillTransactions.HeldSkill(Player.HeldItem) is ArtifactSkill skill)
            ArtifactSkillTransactions.Request(Player, skill);
    }
}
