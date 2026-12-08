using System;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Common.UI;
using XianXia.Content.Items.Weapons;
namespace XianXia.Common.Systems;
public partial class SummonAuditSystem
{
    private static void AuditEarlySkillHints(Action<bool,string> check)
    {
        var previous = Main.player[0]; int mode = Main.netMode,local = Main.myPlayer;
        var previousCulture = Language.ActiveCulture;
        var world = ModContent.GetInstance<DownedBossSystem>(); var saved = new TagCompound(); world.SaveWorldData(saved);
        var tooltip = typeof(ArtifactSkillUIState).GetMethod("SkillTooltip",BindingFlags.Instance | BindingFlags.NonPublic)!;
        var direct = typeof(ArtifactSkillUIState).GetMethod("DirectControls", BindingFlags.Instance | BindingFlags.NonPublic)!;
        try {
            Main.myPlayer = 0; var ui = new ArtifactSkillUIState();
            Vector2 configured = new(28, 140), start = new(48, 150), moved = new(128, 100);
            check(ui.PreferredPosition(configured) == configured && !ui.UpdatePositionDrag(start, configured, false, true, true, true)
                && !ui.UpdatePositionDrag(start, configured, true, true, true, false),
                "native skill panel starts dragging only from the header with Shift held");
            check(ui.UpdatePositionDrag(start, configured, true, true, true, true)
                && ui.UpdatePositionDrag(moved, configured, false, false, true, true)
                && ui.PreferredPosition(configured) == new Vector2(108, 90),
                "native skill panel drag preserves the starting pointer offset outside the header");
            check(!ui.UpdatePositionDrag(moved, configured, false, false, false, true)
                && ui.PreferredPosition(configured) == new Vector2(108, 90),
                "native released skill panel drag retains the session position");
            Vector2 changed = new(80, 80);
            check(ui.PreferredPosition(changed) == changed, "native skill panel config change replaces the session position");
            ui.UpdatePositionDrag(start, changed, true, true, true, true);
            ui.UpdatePositionDrag(moved, changed, false, false, true, true);
            ui.ResetPosition();
            check(ui.PreferredPosition(changed) == changed, "native leaving the world resets the skill panel session position");
            var skills = new[]
            {
                (ArtifactSkill.SwordBurst, ModContent.ItemType<CloudpiercerFlyingSword>(), "Sword", 0),
                (ArtifactSkill.ArrayPulse, ModContent.ItemType<GreenwoodArrayPlate>(), "Array", 160),
                (ArtifactSkill.CauldronBloom, ModContent.ItemType<GreenwoodMedicineCauldron>(), "Cauldron", 200)
            };
            foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                string ExpectedPanelBindings(InputMode inputMode, string device)
                {
                    const string keyPrefix = "Mods.XianXia.Skills.";
                    var bindings = new[] { ArtifactKeybindSystem.PanelPreviousKey, ArtifactKeybindSystem.PanelNextKey,
                        ArtifactKeybindSystem.PanelCastKey, ArtifactKeybindSystem.PanelCancelKey };
                    var parts = bindings.Select(binding => binding?.GetAssignedKeys(inputMode))
                        .Select(keys => keys == null || keys.Count == 0 ? Language.GetTextValue(keyPrefix + "Unbound") : string.Join(", ", keys));
                    return Language.GetTextValue(keyPrefix + "PanelBindings",
                        new object[] { Language.GetTextValue(keyPrefix + device) }.Concat(parts.Cast<object>()).ToArray());
                }
                string keyboard = ExpectedPanelBindings(InputMode.Keyboard, "Keyboard");
                string gamepad = ExpectedPanelBindings(InputMode.XBoxGamepad, "Gamepad");
                foreach (int netMode in new[] { 0,1,2 }) foreach (var (skill, type, label, radius) in skills)
                foreach (int record in new[] { 0,1,2,3 }) foreach (int route in new[] { 0,1,2,3 }) foreach (bool core in new[] { false,true }) {
                    Main.netMode = netMode; world.LoadWorldData(new TagCompound { ["chosenRoute"] = route }); if (core) DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
                    var actor = new Player { active = true,whoAmI = 0,selectedItem = 0 }; Main.player[0] = actor;
                    var state = actor.GetModPlayer<XianXiaPlayer>(); state.cultivationStage = CultivationStage.DaoSevering; state.spiritualEnergy = 100;
                    actor.inventory[0] = new Item(type);
                    var growth = actor.HeldItem.GetGlobalItem<RefinedArtifact>(); growth.SetLevel(3); growth.TryAwaken(); if (record > 0) growth.TryTransform((DownedBossSystem.EndgameRoute)record);
                    var before = state.CaptureSnapshot();
                    string text = (string)tooltip.Invoke(ui,new object[] { skill,state })!;
                    bool active = record > 0 && record == route && core;
                    string key = "Mods.XianXia.Skills." + label + (active ? "DaoRequirement" : "Requirement");
                    check(text.Contains(Language.GetTextValue(key)) && !text.Contains("Mods.XianXia.") && !text.Contains("{0}"),
                        "native early artifact actual skill panel tooltip selects active Dao or ordinary requirement for every world and network mode");
                    string healing = Language.GetTextValue("Mods.XianXia.Skills.HealingFieldTargets", radius);
                    check(text.Contains(healing) == (radius > 0) && (radius == 0 || healing.Contains(radius.ToString())),
                        "native skill panel shows the corresponding healing radius only for field healing skills");
                    if (record == 0 && route == 0 && !core)
                    {
                        check(keyboard != gamepad && text.EndsWith(keyboard + "\n" + gamepad, StringComparison.Ordinal),
                            $"native {culture} skill tooltip shows independent keyboard and gamepad panel bindings for {skill}/{netMode}");
                        string directControl = (string)direct.Invoke(ui, new object[] { skill, actor.HeldItem })!;
                        check(directControl.Length > 0 && text.Contains(directControl, StringComparison.Ordinal),
                            $"native {culture} tooltip shows the direct shortcut for the held {skill} artifact");
                        Item held = actor.inventory[0];
                        actor.inventory[0] = new Item();
                        try
                        {
                            string emptyHand = (string)tooltip.Invoke(ui, new object[] { skill, state })!;
                            string wardControl = (string)direct.Invoke(ui, new object[] { ArtifactSkill.WardGuard, actor.HeldItem })!;
                            check(!emptyHand.Contains(directControl, StringComparison.Ordinal)
                                && emptyHand.EndsWith(keyboard + "\n" + gamepad, StringComparison.Ordinal)
                                && wardControl.Length > 0,
                                $"native {culture} tooltip hides unrelated held-artifact shortcuts and retains the dedicated ward shortcut");
                        }
                        finally
                        {
                            actor.inventory[0] = held;
                        }
                    }
                    check(state.CaptureSnapshot().Equals(before) && (int)RefinedArtifact.GetDaoRoute(actor.HeldItem) == record && RefinedArtifact.IsAwakened(actor.HeldItem),
                        "native early artifact skill panel description preserves resources and item growth");
                }
            }
        } finally { LanguageManager.Instance.SetLanguage(previousCulture); Main.player[0] = previous; Main.netMode = mode; Main.myPlayer = local; world.LoadWorldData(saved); }
    }
}
