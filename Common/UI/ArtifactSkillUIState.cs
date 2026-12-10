using System;
using System.Collections.Generic;
using Terraria.GameInput;
using Terraria.ModLoader;
using XianXia.Common.Items;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.Localization;
using Terraria.UI;
using XianXia.Common.Players;
using XianXia.Common.Systems;

namespace XianXia.Common.UI;

public class ArtifactSkillUIState : UIState
{
    private const int HeaderHeight = 28, GridHeight = 246, ButtonHeight = 30;
    private UIPanel panel;
    private UIList viewport;
    private UIElement grid;
    private UIScrollbar scrollbar;
    private ArtifactSkill? previousSelection;
    private bool dragging;
    private Vector2 configuredPosition, dragOffset;
    private Vector2? sessionPosition;
    private UIText status;
    private GameCulture buttonCulture;
    private readonly List<(ResponsiveTextButton Button, ArtifactSkill Skill, string LabelKey)> skillButtons = new();
    private string Text(string key, params object[] args) => Language.GetTextValue("Mods.XianXia.Skills." + key, args);
    public override void OnInitialize()
    {
        panel = new UIPanel(); panel.Left.Set(28,0); panel.Top.Set(140,0); panel.Width.Set(300,0); panel.Height.Set(300,0); Append(panel);
        panel.SetPadding(8);
        viewport = new UIList(); viewport.Top.Set(HeaderHeight, 0); viewport.Width.Set(-20, 1); viewport.Height.Set(-HeaderHeight, 1); panel.Append(viewport);
        scrollbar = new UIScrollbar(); scrollbar.Top.Set(HeaderHeight, 0); scrollbar.Left.Set(-16, 1); scrollbar.Width.Set(16, 0); scrollbar.Height.Set(-HeaderHeight, 1);
        panel.Append(scrollbar); viewport.SetScrollbar(scrollbar);
        grid = new UIElement(); grid.Width.Set(0, 1); grid.Height.Set(GridHeight, 0); viewport.Add(grid);
        status = new UIText("",0.75f); panel.Append(status);
        AddButton("Sword",0,ArtifactSkill.SwordBurst); AddButton("Array",92,ArtifactSkill.ArrayPulse); AddButton("Ward",184,ArtifactSkill.WardGuard);
        AddButton("Moon",0,ArtifactSkill.MoonCrescent,64);
        AddButton("Wheel",92,ArtifactSkill.WheelFormation,64);
        AddButton("Hammer",184,ArtifactSkill.HammerVolley,64);
        AddButton("Thunder",0,ArtifactSkill.ThunderVolley,100);
        AddButton("Flame",92,ArtifactSkill.FlameFan,100);
        AddButton("Woodgrain",184,ArtifactSkill.WoodgrainRecall,100);
        AddButton("Spiritwood",0,ArtifactSkill.SpiritwoodVolley,136);
        AddButton("StarSplit",92,ArtifactSkill.StarSplitVolley,136);
        AddButton("Sect",184,ArtifactSkill.SectVolley,136);
        AddButton("HeavenLaw",0,ArtifactSkill.HeavenLawVolley,172);
        AddButton("Calamity",92,ArtifactSkill.CalamityVolley,172);
        AddButton("Codex",184,ArtifactSkill.CodexConstellation,172);
        AddButton("Decree",0,ArtifactSkill.DecreeTriad,208);
        AddButton("Cauldron",92,ArtifactSkill.CauldronBloom,208);
        AddButton("Discharge",184,ArtifactSkill.ArrayDischarge,208);
        AddButton("Talisman",0,ArtifactSkill.TalismanShot,244);
    }
    private void AddButton(string key,float left,ArtifactSkill skill,float top=28)
    {
        var button = new ResponsiveTextButton("",0.75f);
        button.Left.Set(0, left / 276); button.Top.Set(top - HeaderHeight,0);
        button.Width.Set(-4, 1f / 3); button.Height.Set(ButtonHeight,0);
        skillButtons.Add((button, skill, key));
        button.OnLeftClick += (e, _) => {
            if (!CultivationPanelFocus.HudDragActive && viewport.ContainsPoint(e.MousePosition))
                ArtifactInputPlayer.RequestPanelSkill(Main.LocalPlayer, skill);
        };
        grid.Append(button);
    }
    internal void ResetPosition()
    {
        CancelDrag();
        sessionPosition = null;
    }

    internal void CancelDrag()
    {
        dragging = false;
        CultivationPanelFocus.EndHudDrag(CultivationPanelFocus.HudDragTarget.SkillPanel);
    }

    internal Vector2 PreferredPosition(Vector2 configured)
    {
        if (configured != configuredPosition)
        {
            configuredPosition = configured;
            ResetPosition();
        }
        return sessionPosition ?? configured;
    }

    internal bool UpdatePositionDrag(Vector2 mouse, Vector2 origin, bool header, bool pressed, bool held, bool shift)
    {
        if (!held || !shift)
        {
            CancelDrag();
            return false;
        }
        if (!dragging && header && pressed && CultivationPanelFocus.TryBeginHudDrag(CultivationPanelFocus.HudDragTarget.SkillPanel))
        {
            dragging = true;
            dragOffset = mouse - origin;
        }
        if (dragging) sessionPosition = mouse - dragOffset;
        return dragging;
    }

    public override void Update(GameTime gameTime)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active || Main.LocalPlayer.dead) return;
        if (buttonCulture != Language.ActiveCulture)
        {
            // The UI state is initialized before the mod's localization is loaded.
            foreach (var entry in skillButtons)
                entry.Button.SetFullText(Text(entry.LabelKey));
            buttonCulture = Language.ActiveCulture;
        }
        var config = Terraria.ModLoader.ModContent.GetInstance<XianXiaClientConfig>();
        float scale = float.IsFinite(Main.UIScale) && Main.UIScale > 0 ? Main.UIScale : 1f;
        Vector2 mouse = Main.MouseScreen / scale;
        Vector2 configured = new(config.SkillPanelX, config.SkillPanelY);
        Vector2 preferred = PreferredPosition(configured);
        var oldBounds = panel.GetDimensions();
        var header = panel.GetInnerDimensions();
        bool overHeader = panel.ContainsPoint(mouse) && mouse.Y < header.Y + HeaderHeight;
        bool shift = Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift);
        if (!CultivationPanelFocus.CanInteractWithMaterialPanel(Main.LocalPlayer)) CancelDrag();
        else if (UpdatePositionDrag(mouse, new Vector2(oldBounds.X, oldBounds.Y), overHeader,
            Main.mouseLeftRelease, Main.mouseLeft, shift))
        {
            Main.LocalPlayer.mouseInterface = true;
            preferred = PreferredPosition(configured);
        }
        var bounds = CultivationPanelLayoutRules.SkillPanelBounds(Main.screenWidth, Main.screenHeight, scale,
            preferred.X, preferred.Y);
        bool resized = panel.Width.Pixels != bounds.Width || panel.Height.Pixels != bounds.Height;
        if (resized || panel.Left.Pixels != bounds.X || panel.Top.Pixels != bounds.Y)
        {
            panel.Left.Set(bounds.X, 0); panel.Top.Set(bounds.Y, 0);
            panel.Width.Set(bounds.Width, 0); panel.Height.Set(bounds.Height, 0);
            panel.Recalculate();
        }
        base.Update(gameTime);
        var state = Main.LocalPlayer.GetModPlayer<XianXiaPlayer>();
        status.SetText(state.wardGuardTimer > 0 ? Text("WardStatus",(state.activeSkillCooldown+59)/60,(state.wardGuardTimer+59)/60)
            : state.activeSkillCooldown > 0 ? Text("Cooldown", (state.activeSkillCooldown + 59)/60) : Text("Ready"));
        if (panel.ContainsPoint(mouse)) Main.LocalPlayer.mouseInterface = true;
        var selected = Main.LocalPlayer.GetModPlayer<ArtifactInputPlayer>().SelectedPanelSkill;
        if (selected.HasValue && (resized || selected != previousSelection))
        {
            var button = skillButtons.Find(entry => entry.Skill == selected.Value).Button;
            if (button != null)
                scrollbar.ViewPosition = CultivationPanelLayoutRules.RevealRow(scrollbar.ViewPosition,
                    viewport.GetInnerDimensions().Height, GridHeight, button.Top.Pixels, ButtonHeight);
        }
        previousSelection = selected;
        bool insideViewport = viewport.ContainsPoint(mouse);
        bool hovered = false;
        foreach (var entry in skillButtons) {
            bool available = ArtifactInputPlayer.PanelUnavailableReason(Main.LocalPlayer, entry.Skill) == null;
            entry.Button.BackgroundColor = available ? new Color(45,75,105) : new Color(45,45,50);
            entry.Button.BorderColor = selected == entry.Skill ? Color.Gold : available ? new Color(130,190,215) : new Color(80,80,85);
            if (insideViewport && entry.Button.ContainsPoint(mouse))
            { hovered = true; Main.instance.MouseText(SkillTooltip(entry.Skill, state)); }
        }
        if (!hovered && overHeader) Main.instance.MouseText(Language.GetTextValue("Mods.XianXia.CultivationStatus.DragHint"));
        else if (!hovered && selected is ArtifactSkill selectedSkill) Main.instance.MouseText(Text("PanelControls") + "\n" + SkillTooltip(selectedSkill,state));
    }
    private string SkillTooltip(ArtifactSkill skill, XianXiaPlayer state)
    {
        var route = ArtifactSkillTransactions.SkillDaoRoute(Main.LocalPlayer,skill);
        int cost = state.GetSpiritualEnergyCost(DaoArtifactRules.SkillCost(skill, route));
        string requirement = skill switch
        {
            ArtifactSkill.SwordBurst => Text(route == DownedBossSystem.EndgameRoute.None ? "SwordRequirement" : "SwordDaoRequirement"),
            ArtifactSkill.ArrayPulse => Text(route == DownedBossSystem.EndgameRoute.None ? "ArrayRequirement" : "ArrayDaoRequirement"),
            ArtifactSkill.MoonCrescent => Text(route == DownedBossSystem.EndgameRoute.None ? "MoonRequirement" : "MoonDaoRequirement"),
            ArtifactSkill.WheelFormation => Text(route == DownedBossSystem.EndgameRoute.None ? "WheelRequirement" : "WheelDaoRequirement"),
            ArtifactSkill.HammerVolley => Text(route == DownedBossSystem.EndgameRoute.None ? "HammerRequirement" : "HammerDaoRequirement"),
            ArtifactSkill.WoodgrainRecall => Text(route == DownedBossSystem.EndgameRoute.None ? "WoodgrainRequirement" : "WoodgrainDaoRequirement"),
            ArtifactSkill.SpiritwoodVolley => Text(route == DownedBossSystem.EndgameRoute.None ? "SpiritwoodRequirement" : "SpiritwoodDaoRequirement"),
            ArtifactSkill.StarSplitVolley => Text(route == DownedBossSystem.EndgameRoute.None ? "StarSplitRequirement" : "StarSplitDaoRequirement"),
            ArtifactSkill.SectVolley => Text(route == DownedBossSystem.EndgameRoute.None ? "SectRequirement" : "SectDaoRequirement"),
            ArtifactSkill.HeavenLawVolley => Text(route == DownedBossSystem.EndgameRoute.None ? "HeavenLawRequirement" : "HeavenLawDaoRequirement"),
            ArtifactSkill.CalamityVolley => Text(route == DownedBossSystem.EndgameRoute.None ? "CalamityRequirement" : "CalamityDaoRequirement"),
            ArtifactSkill.CodexConstellation => Text(route == DownedBossSystem.EndgameRoute.None ? "CodexRequirement" : "CodexDaoRequirement"),
            ArtifactSkill.DecreeTriad => Text(route == DownedBossSystem.EndgameRoute.None ? "DecreeRequirement" : "DecreeDaoRequirement"),
            ArtifactSkill.CauldronBloom => Text(route == DownedBossSystem.EndgameRoute.None ? "CauldronRequirement" : "CauldronDaoRequirement"),
            ArtifactSkill.ArrayDischarge => Text(route == DownedBossSystem.EndgameRoute.None ? "DischargeRequirement" : "DischargeDaoRequirement"),
            ArtifactSkill.TalismanShot => Text(route == DownedBossSystem.EndgameRoute.None ? "TalismanRequirement" : "TalismanDaoRequirement"),
            ArtifactSkill.FlameFan => Text(route == DownedBossSystem.EndgameRoute.None ? "FlameRequirement" : "FlameDaoRequirement"),
            ArtifactSkill.ThunderVolley => Text(route == DownedBossSystem.EndgameRoute.None ? "ThunderRequirement" : "ThunderDaoRequirement"),
            _ => Text(route == DownedBossSystem.EndgameRoute.None ? "WardRequirement" : "WardDaoRequirement")
        };
        if (skill is ArtifactSkill.ArrayPulse or ArtifactSkill.CauldronBloom)
        {
            int radius = skill == ArtifactSkill.ArrayPulse ? ArtifactSkillRules.ArrayPulseRadius : ArtifactSkillRules.CauldronBloomRadius;
            requirement += "\n" + Text("HealingFieldTargets", radius);
        }
        string reason = ArtifactInputPlayer.PanelUnavailableReason(Main.LocalPlayer, skill);
        return (reason == null ? Text("CanRequest") : Language.GetTextValue(reason)) + "\n" + requirement + "\n" + Text("SkillNumbers", cost, ArtifactSkillRules.Cooldown(skill) / 60)
            + DirectControls(skill, Main.LocalPlayer.HeldItem)
            + "\n" + PanelBindings(InputMode.Keyboard, "Keyboard")
            + "\n" + PanelBindings(InputMode.XBoxGamepad, "Gamepad");
    }

    private string DirectControls(ArtifactSkill skill, Item heldItem)
    {
        bool ward = skill == ArtifactSkill.WardGuard;
        if (!ward && ArtifactSkillTransactions.HeldSkill(heldItem) != skill)
            return "";
        ModKeybind binding = ward ? ArtifactKeybindSystem.WardSkillKey : ArtifactKeybindSystem.ArtifactSkillKey;
        string Keys(InputMode mode)
        {
            var assigned = binding?.GetAssignedKeys(mode);
            return assigned == null || assigned.Count == 0 ? Text("Unbound") : string.Join(", ", assigned);
        }
        return "\n" + Text("AssignedControls", Keys(InputMode.Keyboard), Keys(InputMode.XBoxGamepad));
    }

    private string PanelBindings(InputMode mode, string device)
    {
        IReadOnlyList<string> Keys(ModKeybind binding) => binding?.GetAssignedKeys(mode);
        return Text("PanelBindings", CultivationPanelFocus.BindingArguments(Text(device), Text("Unbound"),
            Keys(ArtifactKeybindSystem.PanelPreviousKey), Keys(ArtifactKeybindSystem.PanelNextKey),
            Keys(ArtifactKeybindSystem.PanelCastKey), Keys(ArtifactKeybindSystem.PanelCancelKey)));
    }
}
