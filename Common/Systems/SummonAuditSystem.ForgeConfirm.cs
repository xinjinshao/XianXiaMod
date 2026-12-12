using System;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Common.UI;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;
public partial class SummonAuditSystem
{
    private static InscriptionUIState CreateForgePreview(Player actor, int toolSlot, int targetSlot)
    {
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var panelType = typeof(InscriptionUIState);
        var preview = new InscriptionUIState();
        Item tool = actor.inventory[toolSlot], target = actor.inventory[targetSlot];
        void Set(string name, object value) =>
            (panelType.GetField(name, fields) ?? throw new MissingFieldException(panelType.Name, name)).SetValue(preview, value);
        var readTarget = panelType.GetMethod("ReadTargetState", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(panelType.Name, "ReadTargetState");
        Set("toolSlot", toolSlot);
        Set("toolType", tool.type);
        Set("selectedTool", tool);
        Set("targetSlot", targetSlot);
        Set("selectedTarget", target);
        Set("targetState", readTarget.Invoke(null, new object[] { target }));
        return preview;
    }

    private static void AuditForgeConfirm(Action<bool,string> check)
    {
        var previous = Main.player[0]; int mode = Main.netMode, local = Main.myPlayer;
        bool menu = Main.gameMenu, blocked = Main.blockInput, chat = Main.drawingPlayerChat, inventory = Main.playerInventory;
        Item mouse = Main.mouseItem; var connection = Netplay.Connection;
        var world = ModContent.GetInstance<DownedBossSystem>(); var saved = new TagCompound(); world.SaveWorldData(saved);
        int x = Main.maxTilesX / 2, y = 12; Tile tile = Main.tile[x,y]; bool has = tile.HasTile; ushort oldType = tile.TileType;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        try {
            foreach (var prototype in ModLoader.GetMod("XianXia").GetContent<ModItem>()) {
                var probe = new Item(prototype.Type); if (!RefinedArtifact.SupportsAwakening(probe)) continue;
                foreach (int netMode in new[] { NetmodeID.SinglePlayer,NetmodeID.MultiplayerClient })
                foreach (int scenario in Enumerable.Range(0,10)) {
                    Main.netMode = netMode; Main.myPlayer = 0;
                    Main.gameMenu = Main.blockInput = Main.drawingPlayerChat = false; Main.playerInventory = true; Main.mouseItem = new Item();
                    var output = new AuditOutputSocket(true); Netplay.Connection = new RemoteServer { Socket = output };
                    world.LoadWorldData(new TagCompound()); DownedBossSystem.DownedBosses.Add("greenwood_medicine_king_echo"); DownedBossSystem.DownedBosses.Add("moonbone_immortal");
                    tile.HasTile = true; tile.TileType = (ushort)ModContent.TileType<ArtifactForgeTile>();
                    var actor = new Player { active = true, whoAmI = 0, selectedItem = 0 }; Main.player[0] = actor;
                    actor.Center = new Vector2(x * 16 + 8,y * 16 + 8);
                    var state = actor.GetModPlayer<XianXiaPlayer>(); state.cultivationStage = CultivationStage.DaoSevering; state.discoveredSpiritualEnergy = true;
                    state.TryInitializeNetwork(state.CaptureSnapshot());
                    actor.inventory[0] = new Item(ModContent.ItemType<ArtifactAwakeningSeal>(),2);
                    actor.inventory[1] = new Item(prototype.Type); actor.inventory[2] = new Item(ModContent.ItemType<LowGradeSpiritStone>(),24);
                    var target = actor.inventory[1]; target.GetGlobalItem<RefinedArtifact>().SetLevel(3); target.GetGlobalItem<InscribedEquipment>().SetKind(InscriptionKind.Greenwood);
                    if (scenario == 1) state.cultivationStage = CultivationStage.GoldenCore;
                    if (scenario == 2) DownedBossSystem.DownedBosses.Remove("greenwood_medicine_king_echo");
                    if (scenario == 3) target.GetGlobalItem<RefinedArtifact>().SetLevel(2);
                    if (scenario == 4) target.GetGlobalItem<InscribedEquipment>().SetKind(InscriptionKind.None);
                    if (scenario == 5) actor.inventory[2].stack = 23;
                    if (scenario == 6) tile.HasTile = false;
                    if (scenario == 7) target.GetGlobalItem<RefinedArtifact>().TryAwaken();
                    bool splitPayment = scenario >= 8;
                    bool payable = scenario is 0 or 8;
                    if (splitPayment)
                    {
                        actor.inventory[2].stack = 1;
                        actor.inventory[57] = new Item(ModContent.ItemType<LowGradeSpiritStone>(), payable ? 23 : 22);
                    }

                    var ui = CreateForgePreview(actor, 0, 1);
                    var before = state.CaptureSnapshot();
                    int firstStack = actor.inventory[2].stack, lastStack = actor.inventory[57].stack;
                    bool awake = RefinedArtifact.IsAwakened(target);
                    var confirm = typeof(InscriptionUIState).GetMethod("ConfirmSelection", flags)!;
                    confirm.Invoke(ui, null);
                    if (!payable)
                    {
                        check(output.Sent.Count == 0 && actor.inventory[0].stack == 2
                            && actor.inventory[2].stack == firstStack && actor.inventory[57].stack == lastStack
                            && RefinedArtifact.IsAwakened(target) == awake && state.CaptureSnapshot().Equals(before),
                            $"native forge confirm refuses unmet awakening requirements: {prototype.Name}/{netMode}/{scenario}");
                        check((bool)typeof(InscriptionUIState).GetField("revealConfirmationFailure", flags)!.GetValue(ui)!
                            && (int)typeof(InscriptionUIState).GetField("targetSlot", flags)!.GetValue(ui)! == 1,
                            "native blocked forge confirm retains selection and schedules next-frame requirement feedback");
                        continue;
                    }

                    bool localPayment = netMode == NetmodeID.SinglePlayer;
                    for (int attempt = 0; attempt < (localPayment ? 2 : 1); attempt++)
                    {
                        check(localPayment
                            ? RefinedArtifact.IsAwakened(target) && actor.inventory[0].stack == 1
                                && actor.inventory[2].IsAir && actor.inventory[57].IsAir
                            : output.Sent.Count == 1 && !RefinedArtifact.IsAwakened(target)
                                && actor.inventory[0].stack == 2 && actor.inventory[2].stack == firstStack
                                && actor.inventory[57].stack == lastStack,
                            $"native awakening confirmation pays or sends exactly once: {prototype.Name}/{netMode}/{scenario}/{attempt}");
                        if (localPayment && attempt == 0)
                            confirm.Invoke(ui, null);
                    }
                }
            }
        } finally {
            Main.player[0] = previous; Main.netMode = mode; Main.myPlayer = local; Netplay.Connection = connection;
            Main.gameMenu = menu; Main.blockInput = blocked; Main.drawingPlayerChat = chat; Main.playerInventory = inventory; Main.mouseItem = mouse;
            tile.HasTile = has; tile.TileType = oldType; world.LoadWorldData(saved);
        }
    }
}
