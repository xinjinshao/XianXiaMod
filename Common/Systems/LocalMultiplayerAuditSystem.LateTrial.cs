using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Buffs;
using XianXia.Common.UI;
using Terraria.GameContent;
using Terraria.Localization;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Weapons;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int previousTrialTimer, lateIndex;
    private bool submittedRetryToken, sawDeniedRetryToken, retryBenchPlaced, retryCleared;
    private bool retryFailureObserved, retryResubmitted, retryDeathTriggered, retryDeathObserved;
    private static readonly int[] LateStages = { 3, 5, 6, 8 };

    private void CheckLateTrial(bool server)
    {
        foreach (int retryStage in LateStages)
        {
            if (!File.Exists(Path.Combine(Main.SavePath, $"rejoin-retry-{retryStage}.enabled"))) continue;
            CheckRetryRejoin(server, retryStage);
            return;
        }
        if (retryCleared) return;
        if (!server && breakthroughDrawCases is not null)
            AdvanceBreakthroughTooltipRendering();
        if (matched && File.Exists(Path.Combine(Main.SavePath, "focused-trial-sample-only.enabled"))) return;
        if (!server)
        {
            Main.LocalPlayer.immune = true;
            Main.LocalPlayer.immuneTime = System.Math.Max(2, Main.LocalPlayer.immuneTime);
        }
        Player owner = Main.player[0], observer = Main.player[1];
        if (!owner.active || owner.name != "Reader0") return;
        int stage = LateStages[lateIndex];
        int prior = (1 << stage) - 8;
        int complete = prior | (1 << stage);
        var trial = Trials[stage - 3];
        var state = owner.GetModPlayer<XianXiaPlayer>();
        bool useRetryToken = File.Exists(Path.Combine(Main.SavePath, "late-trial-token.enabled"));
        int workbenchX = Main.spawnTileX + 10, workbenchY = Main.spawnTileY - 2;
        if (server && seeded == 0)
        {
            if (!state.NetworkInitialized || !File.Exists(Path.Combine(Main.SavePath, $"start-{stage}.enabled"))) return;
            bool firstTrial = lateIndex == 0 || useRetryToken || File.Exists(Path.Combine(Main.SavePath, "focused-trial-tooltip.enabled"));
            if (useRetryToken && (!observer.active || observer.name != "Reader1"
                || !observer.GetModPlayer<XianXiaPlayer>().NetworkInitialized)) return;
            if ((!useRetryToken && observer.active) || (firstTrial && state.CaptureSnapshot().Stage != 0))
            {
                FailWipe("late trial fixture");
                return;
            }
            if (useRetryToken)
            {
                for (int x = workbenchX; x <= workbenchX + 1; x++)
                {
                    Main.tile[x, workbenchY].ClearEverything();
                    Main.tile[x, workbenchY + 1].ResetToType(TileID.Stone);
                }
                if (IsStarterBenchPlaced(workbenchX, workbenchY)) { FailWipe("retry workbench site is occupied"); return; }
                NetMessage.SendTileSquare(-1, workbenchX, workbenchY, 2, 2);
            }
            state.ApplySnapshot(state.CaptureSnapshot() with { Stage = (byte)stage, Discovered = true, ClearedStages = (ushort)prior });
            if (!useRetryToken && !state.TryRetryTribulation()) { FailWipe("late trial start"); return; }
            state.SyncPlayer(-1, -1, false);
            seeded = 1;
            if (!useRetryToken) Report($"Loopback late trial started stage={stage}");
        }
        if (useRetryToken)
        {
            if (!server && role == "Reader0" && state.cultivationStage == (CultivationStage)stage && !submittedRetryToken)
            {
                owner.Center = new Microsoft.Xna.Framework.Vector2(workbenchX * 16 + 16, workbenchY * 16 - 20);
                owner.velocity = Microsoft.Xna.Framework.Vector2.Zero;
                if (!retryBenchPlaced && !CraftAndPlaceRetryWorkbench(owner, workbenchX, workbenchY)) return;
                if (!CraftRetryToken(owner)) return;
                SubmitRetryToken(owner, allowed: true);
            }
            if (server && seeded == 1 && state.tribulationTimer > 0)
            {
                seeded = 2;
                Report($"Loopback late trial started stage={stage}");
            }
        }
        if (!observer.active || observer.name != "Reader1")
        {
            if (previousTrialTimer != 0) FailWipe("late observer disconnected");
            return;
        }
        var guest = observer.GetModPlayer<XianXiaPlayer>();
        if (server && !guest.NetworkInitialized) return;
        if (useRetryToken && !server && role == "Reader1" && state.tribulationTimer > 0 && !submittedRetryToken)
            SubmitRetryToken(observer, allowed: false);
        if (useRetryToken && server && guest.ProgressionItemCooldown > 0)
            sawDeniedRetryToken = true;
        var other = guest.CaptureSnapshot();
        if (other.Stage != 0 || other.Timer != 0 || other.ClearedStages != 0 || other.Kind != 0
            || observer.HasBuff<TribulationPressureBuff>() || observer.HasBuff<ArchiveLockBuff>())
        {
            FailWipe($"trial leaked to observer {other}");
            return;
        }
        var snapshot = state.CaptureSnapshot();
        if (useRetryToken && role == "Reader0" && !retryDeathTriggered && snapshot.Timer > 0
            && File.Exists(Path.Combine(Main.SavePath, "fail-retry-attempt.enabled")))
        {
            retryDeathTriggered = true;
            owner.KillMe(PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral("Loopback retry trial")), 9999, 0);
            if (!owner.dead) { FailWipe("retry fixture did not kill the trial owner"); return; }
            Report($"Loopback retry death triggered {role}");
        }
        if (useRetryToken && server && owner.dead && !retryDeathObserved)
        {
            retryDeathObserved = true;
            Report("Loopback retry death observed server");
        }
        if (useRetryToken && snapshot.Attempts == 1 && snapshot.Timer == 0 && !retryFailureObserved)
        {
            if (snapshot.Stage != stage || snapshot.ClearedStages != prior || snapshot.Weakness <= 0
                || snapshot is not { Kind: 0, TrialStage: 0, Intensity: 0 } || !RetryTokensRetained(owner, observer))
            {
                FailWipe($"invalid failed trial state {snapshot}");
                return;
            }
            retryFailureObserved = true;
            previousTrialTimer = matching = 0;
            Report($"Loopback retry failure synchronized {role} stage={stage} mask={prior} attempts=1");
        }
        if (retryFailureObserved && role == "Reader0" && !owner.dead && !retryResubmitted
            && File.Exists(Path.Combine(Main.SavePath, "use-retry-after-failure.enabled")))
        {
            SubmitRetryToken(owner, allowed: true);
            retryResubmitted = true;
        }
        if (previousTrialTimer == 0 && (snapshot.Stage != stage || useRetryToken && snapshot.Timer == 0)) return;
        if (snapshot.Timer > 0)
        {
            int maximumDuration = retryFailureObserved ? trial.Duration * 9 / 10 : trial.Duration;
            if (snapshot.Stage != stage || snapshot.Kind != trial.Kind || snapshot.TrialStage != stage
                || snapshot.Intensity != stage - 1 || snapshot.ClearedStages != prior
                || snapshot.Timer > maximumDuration || !useRetryToken && snapshot.Timer == maximumDuration
                || retryFailureObserved && (snapshot.Attempts != 1 || snapshot.Weakness <= 0)
                || previousTrialTimer != 0 && snapshot.Timer > previousTrialTimer)
            {
                FailWipe($"late trial invalid snapshot {snapshot}");
                return;
            }
            if (snapshot.Timer != previousTrialTimer && ++matching == 3)
                Report(retryFailureObserved
                    ? $"Loopback shortened retry observed {role} stage={stage} remaining={snapshot.Timer}"
                    : $"Loopback late trial observed {role} stage={stage} remaining={snapshot.Timer}");
            previousTrialTimer = snapshot.Timer;
            if (!matched && File.Exists(Path.Combine(Main.SavePath, $"sample-{stage}.enabled")))
            {
                if (useRetryToken)
                {
                    if (server && !sawDeniedRetryToken || !RetryTokensRetained(owner, observer)
                        || !IsStarterBenchPlaced(workbenchX, workbenchY)) return;
                    Report($"Loopback retry workbench synchronized {role}");
                    Report($"Loopback retry tokens retained {role} stage={stage}");
                }
                if ((role == "Reader0" || useRetryToken && server)
                    && (!owner.HasBuff<TribulationPressureBuff>() || owner.HasBuff<ArchiveLockBuff>() != (trial.Kind == 4)))
                {
                    FailWipe("missing local trial effects");
                    return;
                }
                if (!server && !CheckEnergyTrialTooltip(Main.LocalPlayer.GetModPlayer<XianXiaPlayer>(), stage, cleared: false)) return;
                if (!server && File.Exists(Path.Combine(Main.SavePath, "focused-trial-tooltip.enabled")))
                    BeginBreakthroughTooltipRendering();
                matched = true;
                Report($"Loopback late trial sampled {role} stage={stage} remaining={snapshot.Timer}");
            }
            return;
        }
        if (!matched || snapshot.Stage != stage || snapshot.ClearedStages != complete
            || snapshot is not { TrialStage: 0, Kind: 0, Intensity: 0 })
        {
            FailWipe($"invalid late completion {snapshot}");
            return;
        }
        if (++stable < 45) return;
        if (owner.HasBuff<TribulationPressureBuff>() || owner.HasBuff<ArchiveLockBuff>())
        {
            FailWipe("trial effects remained");
            return;
        }
        if (useRetryToken && !RetryTokensRetained(owner, observer))
        {
            FailWipe("retry tokens changed by trial settlement");
            return;
        }
        if (!server && !CheckEnergyTrialTooltip(Main.LocalPlayer.GetModPlayer<XianXiaPlayer>(), stage, cleared: true)) return;
        if (useRetryToken && !server && !VerifyRetryCharacterSave(stage, complete)) return;
        Report($"Loopback late trial cleared {role} stage={stage} masks={complete},0");
        if (useRetryToken && server) retryCleared = true;
        else if (useRetryToken || role == "Reader1" || ++lateIndex == LateStages.Length) role = null;
        previousTrialTimer = stable = matching = seeded = 0;
        matched = false;
    }

    private void CheckRetryRejoin(bool server, int stage)
    {
        var owner = Main.player[0];
        var guest = Main.player[1];
        if (!owner.active || !guest.active || owner.name != "Reader0" || guest.name != "Reader1") return;
        var ownerState = owner.GetModPlayer<XianXiaPlayer>();
        var guestState = guest.GetModPlayer<XianXiaPlayer>();
        if (server && (!ownerState.NetworkInitialized || !guestState.NetworkInitialized)) return;
        int mask = (1 << (stage + 1)) - 8;
        var ownerSnapshot = ownerState.CaptureSnapshot();
        var guestSnapshot = guestState.CaptureSnapshot();
        bool restored = ownerSnapshot.Stage == stage && ownerSnapshot.ClearedStages == mask
            && ownerSnapshot is { Timer: 0, TrialStage: 0, Kind: 0, Intensity: 0 }
            && guestSnapshot is { Stage: 0, ClearedStages: 0, Timer: 0, TrialStage: 0, Kind: 0, Intensity: 0 }
            && RetryTokensRetained(owner, guest) && IsStarterBenchPlaced(Main.spawnTileX + 10, Main.spawnTileY - 2);
        stable = restored ? stable + 1 : 0;
        if (stable < 45) return;
        if (server && File.Exists(Path.Combine(Main.SavePath, "save-retry-world.enabled")))
        {
            Terraria.IO.WorldFile.SaveWorld(false);
            Report("Loopback retry world saved server");
        }
        Report($"Loopback retry rejoined {role} stage={stage} masks={mask},0 tokens=1,1");
        role = null;
    }

    private bool VerifyRetryCharacterSave(int stage, int complete)
    {
        var file = Main.ActivePlayerFileData;
        string path = Path.GetFullPath(Path.Combine(Main.SavePath, "Players", role + ".plr"));
        if (file.IsCloudSave || file.Player != Main.LocalPlayer || Path.GetFullPath(file.Path) != path)
        {
            FailWipe("unexpected retry character save path");
            return false;
        }
        Player.SavePlayer(file);
        var loaded = Player.LoadPlayer(path, false).Player;
        var saved = loaded.GetModPlayer<XianXiaPlayer>().CaptureSnapshot();
        int expectedStage = role == "Reader0" ? stage : 0;
        int expectedMask = role == "Reader0" ? complete : 0;
        int token = ModContent.ItemType<TribulationTrainingToken>();
        if (loaded.name != role || saved.Stage != expectedStage || saved.ClearedStages != expectedMask
            || saved is not { Timer: 0, TrialStage: 0, Kind: 0, Intensity: 0 }
            || loaded.inventory[0].type != token || loaded.inventory.Take(58).Where(item => item.type == token).Sum(item => item.stack) != 1)
        {
            FailWipe($"retry character reload mismatch {saved}");
            return false;
        }
        Report($"Loopback retry character reloaded {role} stage={expectedStage} mask={expectedMask} tokens=1");
        return true;
    }

    private static bool RetryTokensRetained(Player owner, Player observer)
    {
        int token = ModContent.ItemType<TribulationTrainingToken>();
        return owner.inventory[0].type == token && owner.inventory[0].stack == 1
            && observer.inventory[0].type == token && observer.inventory[0].stack == 1;
    }

    private void SubmitRetryToken(Player actor, bool allowed)
    {
        actor.selectedItem = 0;
        if (!allowed) actor.inventory[0] = new Item(ModContent.ItemType<TribulationTrainingToken>());
        NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, actor.whoAmI, 0);
        NetMessage.SendData(MessageID.PlayerControls, -1, -1, null, actor.whoAmI);
        Item token = actor.HeldItem;
        if (token.ModItem.CanUseItem(actor) != allowed)
        {
            FailWipe("unexpected local retry token gate");
            return;
        }
        if (allowed) token.ModItem.UseItem(actor);
        // Also send one request without the local gate, including a duplicate for the eligible owner.
        CultivationItemTransactions.RequestIfMultiplayer(actor, token);
        submittedRetryToken = true;
    }

    private bool CraftRetryToken(Player actor)
    {
        const int outputSlot = 0;
        int[] emptySlots = Enumerable.Range(1, 57).Where(slot => actor.inventory[slot].IsAir).Take(3).ToArray();
        if (emptySlots.Length < 3)
        {
            FailWipe("retry crafting fixture needs room for materials and the original hotbar item");
            return false;
        }
        int stoneSlot = emptySlots[0], gelSlot = emptySlots[1];
        actor.inventory[emptySlots[2]] = actor.inventory[outputSlot];
        actor.inventory[outputSlot] = new Item();
        int token = ModContent.ItemType<TribulationTrainingToken>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>(), gel = ModContent.ItemType<SpiritGel>();
        var recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => !entry.Disabled && entry.createItem.type == token);
        actor.inventory[stoneSlot] = recipe.requiredItem.Single(item => item.type == stone).Clone();
        actor.inventory[gelSlot] = recipe.requiredItem.Single(item => item.type == gel).Clone();
        if (!CraftStarterItem(actor, token, outputSlot)) return false;
        if (!actor.inventory[stoneSlot].IsAir || !actor.inventory[gelSlot].IsAir)
        {
            FailWipe("retry crafting did not consume the supplied materials");
            return false;
        }
        Report($"Loopback crafted retry token {role}");
        return true;
    }

    private bool CraftAndPlaceRetryWorkbench(Player actor, int x, int y)
    {
        int[] slots = Enumerable.Range(1, 9).Where(slot => actor.inventory[slot].IsAir).Take(2).ToArray();
        if (slots.Length < 2)
        {
            FailWipe("retry workbench fixture needs two free hotbar slots");
            return false;
        }
        int woodSlot = slots[0], benchSlot = slots[1];
        Recipe recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => !entry.Disabled
            && entry.createItem.type == ItemID.WorkBench && entry.HasIngredient(ItemID.Wood));
        actor.inventory[woodSlot] = recipe.requiredItem.Single().Clone();
        if (!CraftStarterItem(actor, ItemID.WorkBench, benchSlot)) return false;
        UseAuditItemOnTile(actor, benchSlot, x, y);
        if (!actor.inventory[woodSlot].IsAir || !actor.inventory[benchSlot].IsAir || !IsStarterBenchPlaced(x, y))
        {
            FailWipe("retry workbench placement or inventory debit failed");
            return false;
        }
        retryBenchPlaced = true;
        Report($"Loopback crafted and placed retry workbench {role}");
        return true;
    }

    private bool CheckEnergyTrialTooltip(XianXiaPlayer state, int stage, bool cleared)
    {
        string text = SpiritualEnergyUIState.TooltipText(state);
        bool localTrialActive = !cleared && role == "Reader0";
        var trials = new[] { (3, "Minor"), (5, "HeartDemon"), (6, "HeavenTablet"), (8, "DaoSevering") };
        if (localTrialActive != (state.tribulationTimer > 0)
            || text.Contains(Language.GetTextValue("Mods.XianXia.CultivationStatus.NoActiveTrial"), System.StringComparison.Ordinal) == localTrialActive
            || trials.Any(trial =>
            {
                string advice = Language.GetTextValue($"Mods.XianXia.CultivationStatus.{trial.Item2}TrialAdvice");
                return advice.Contains("Mods.XianXia.")
                    || text.Contains("\n" + advice, System.StringComparison.Ordinal) != (localTrialActive && trial.Item1 == stage);
            })
            || !text.EndsWith(Language.GetTextValue("Mods.XianXia.CultivationStatus.DragHint"), System.StringComparison.Ordinal))
        {
            FailWipe($"energy tooltip shows wrong local trial advice: {role}");
            return false;
        }
        static string WithoutWhitespace(string value) => new(value.Where(character => !char.IsWhiteSpace(character)).ToArray());
        foreach (float scale in new[] { CultivationPanelLayoutRules.SafeScale(Main.UIScale), 1.25f, 1.5f }.Distinct())
        {
            string wrapped = SpiritualEnergyUIState.FitTooltip(state, Main.screenWidth, Main.screenHeight, scale);
            var size = FontAssets.MouseText.Value.MeasureString(wrapped);
            string actual = WithoutWhitespace(wrapped);
            bool compact = role == "Reader1" && actual == WithoutWhitespace(SpiritualEnergyUIState.TooltipText(state, includeDiscoveryDetails: false));
            if (size.X <= 0 || size.Y <= 0 || size.X * scale > Main.screenWidth || size.Y * scale > Main.screenHeight
                || !compact && actual != WithoutWhitespace(text))
            {
                FailWipe($"energy tooltip exceeds viewport or loses text {role}: {size} at {scale}");
                return false;
            }
            Report($"Loopback late trial energy tooltip {role} stage={stage} culture={Language.ActiveCulture.Name} phase={(cleared ? "cleared" : "sample")} width={size.X:0} height={size.Y:0} scale={scale:0.00} compact={compact}");
        }
        return true;
    }

    private static (int Type, string Prefix, string[] Sources, int ExtraLines)[] GetBreakthroughTooltipCases() =>
        [
            (ModContent.ItemType<QiDrawingTalisman>(), "QiAwakeningSource",
                [CultivationStatusText.BreakthroughSource(CultivationStage.QiAwakening)], 0),
            (ModContent.ItemType<QiCondensingPill>(), "QiCondensationSource", CultivationStatusText.QiCondensationSources(), 2),
            (ModContent.ItemType<FoundationPill>(), "Foundation",
                [CultivationStatusText.FoundationRecipeHint(), CultivationStatusText.FoundationStoneOptions(), CultivationStatusText.FoundationCoreSource()], 2),
            (ModContent.ItemType<StarEclipseCrystal>(), "GoldenCoreCrystalSource", CultivationStatusText.GoldenCoreCrystalSources(), 0),
            (ModContent.ItemType<OldHeavenDaoScroll>(), "OldHeavenDaoScrollSource", CultivationStatusText.OldHeavenDaoScrollSources(), 0),
            (ModContent.ItemType<HeavenDaoFragment>(), "HeavenDaoFragmentSource", CultivationStatusText.HeavenDaoFragmentSources(), 0),
            (ModContent.ItemType<Moonbone>(), "MoonboneSource", CultivationStatusText.MoonboneSources(), 0),
            (ModContent.ItemType<DaoSeveringDust>(), "DaoSeveringDustSource", CultivationStatusText.DaoSeveringDustSources(), 0)
        ];

    private bool CheckBreakthroughTooltipSizes()
    {
        float actualScale = CultivationPanelLayoutRules.SafeScale(Main.UIScale);
        float[] scales = new[] { actualScale, 1.25f, 1.5f }.Distinct().ToArray();
        var font = FontAssets.MouseText.Value;
        static string WithoutWhitespace(string value) => new(value.Where(character => !char.IsWhiteSpace(character)).ToArray());
        foreach (var (type, prefix, sources, extraLines) in GetBreakthroughTooltipCases())
        {
            var item = new Item(type);
            var tooltips = new List<TooltipLine>();
            item.ModItem.ModifyTooltips(tooltips);
            string[] lines = tooltips.Where(line => line.Name.StartsWith(prefix, System.StringComparison.Ordinal)).Select(line => line.Text).ToArray();
            string[] extras = tooltips.Where(line => line.Name is "PillStationRecipe" or "PillShopSource").Select(line => line.Text).ToArray();
            string[] allLines = lines.Concat(extras).ToArray();
            if (extras.Length != extraLines || !lines.Select(WithoutWhitespace).SequenceEqual(sources.Select(WithoutWhitespace))
                || allLines.Any(line => string.IsNullOrWhiteSpace(line) || line.Contains("Mods.XianXia.")))
            {
                FailWipe($"breakthrough tooltip lines missing for {item.ModItem.Name}");
                return false;
            }

            foreach (float scale in scales)
            {
                var shown = scale == actualScale ? allLines : sources.Concat(extras)
                    .Select(source => TooltipTextLayout.Wrap(source, Main.screenWidth, scale)).ToArray();
                var size = font.MeasureString(string.Join("\n", shown.Prepend(item.Name)));
                if (!shown.Select(WithoutWhitespace).SequenceEqual(allLines.Select(WithoutWhitespace))
                    || size.X <= 0 || size.Y <= 0 || size.X * scale > Main.screenWidth || size.Y * scale > Main.screenHeight)
                {
                    FailWipe($"breakthrough tooltip exceeds viewport for {item.ModItem.Name}: {size} at {scale}");
                    return false;
                }
                Report($"Loopback breakthrough tooltip {role} culture={Language.ActiveCulture.Name} item={item.ModItem.Name} width={size.X:0} height={size.Y:0} scale={scale:0.00}");
            }
        }
        return true;
    }
}
