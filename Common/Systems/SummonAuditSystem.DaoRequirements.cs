using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Content.NPCs.Bosses;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditDaoRequirements(Action<bool,string> check)
    {
        Player original=Main.player[0];int mode=Main.netMode,local=Main.myPlayer;var random=Main.rand;
        var clients=(RemoteClient[])Netplay.Clients.Clone();bool broadcast=NetMessage.buffer[0].broadcast;
        var world=ModContent.GetInstance<DownedBossSystem>();var savedWorld=new TagCompound();world.SaveWorldData(savedWorld);
        int x=Main.maxTilesX/2,y=12;Tile tile=Main.tile[x,y];bool has=tile.HasTile;ushort oldType=tile.TileType;
        var output=new AuditOutputSocket(true);var mod=ModContent.GetInstance<global::XianXia.XianXia>();using var probe=mod.GetPacket();int offset=(int)probe.BaseStream.Position;
        int Type(string name)=>mod.Find<ModItem>(name).Type;
        foreach (string reward in new[] { "RebuiltHeavenHeart", "SeveredHeavenEdge", "StarAbyssPact" })
        {
            var restored = ItemIO.Load(ItemIO.Save(new Item(Type(reward))));
            check(restored.ModItem is EndgameRouteReward && restored.ModItem.Texture == $"XianXia/Content/Items/HandGenerated/{reward}",
                $"native route reward retains its dedicated accessory texture after ItemIO storage: {reward}");
        }
        byte[] Inventory(Player actor) {using var stream=new MemoryStream();TagIO.ToStream(new TagCompound {["items"]=actor.inventory.Take(58).Select(ItemIO.Save).ToList()},stream,false);return stream.ToArray();}
        try {
            for(int i=0;i<Netplay.Clients.Length;i++)Netplay.Clients[i]=new RemoteClient {Id=i,Socket=i==0?output:new AuditOutputSocket(),State=i==0?10:0,IsActive=i==0};NetMessage.buffer[0].broadcast=true;
            foreach(int netMode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server})foreach(int route in new[]{1,2,3})
            foreach(string name in new[]{"CloudpiercerFlyingSword","GreenwoodArrayPlate","MoonboneDharmaSword","FormlessSwordWheel","BlackFurnaceWarhammer","ThunderPatternSwordCase","HeavenTabletWardSeal","CinnabarTalismanFlameItem","WoodgrainFlyingSword","SpiritwoodCrossbow","StarEclipseArbalest","BrokenHeavenDecree","ArchiveStarCodex","SectMechanismCrossbow","TalismanCrossbow","GreenwoodMedicineCauldron","ThunderTalismanArrayPlate","HeavenLawArbalest","StarCalamityMechanismCase"})
            for(int scenario=0;scenario<12;scenario++) {
                Main.netMode=netMode;Main.myPlayer=Main.maxPlayers;Main.rand=new Terraria.Utilities.UnifiedRandom(327);
                world.LoadWorldData(new TagCompound {["chosenRoute"]=route});DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
                tile.HasTile=true;tile.TileType=(ushort)mod.Find<ModTile>("DaoSeveringAltarTile").Type;
                var actor=new Player {whoAmI=0,active=true,statLife=100,selectedItem=0};actor.Center=new Microsoft.Xna.Framework.Vector2(x*16+8,y*16+8);Main.player[0]=actor;
                var state=actor.GetModPlayer<XianXiaPlayer>();state.cultivationStage=CultivationStage.DaoSevering;state.discoveredSpiritualEnergy=true;
                check(state.TryInitializeNetwork(state.CaptureSnapshot()),"native Dao readiness fixture imports valid registered player state");
                actor.inventory[0]=new Item(Type("DaoTransformationSeal"),2);actor.inventory[1]=new Item(Type(name));Item target=actor.inventory[1];target.Prefix(PrefixID.Godly);int prefix=target.prefix;
                target.GetGlobalItem<InscribedEquipment>().SetKind(InscriptionKind.Greenwood);var growth=target.GetGlobalItem<RefinedArtifact>();growth.SetLevel(3);growth.TryAwaken();
                int total=38;string expected="";const string key="Mods.XianXia.DaoArtifacts.";
                switch(scenario) {
                    case 1:tile.HasTile=false;expected=key+"NeedAltar";break;
                    case 2:total=35;expected=key+"NeedStones";break;
                    case 3:target.GetGlobalItem<InscribedEquipment>().SetKind(InscriptionKind.None);expected=key+"NeedInscription";break;
                    case 4:growth.SetLevel(2);expected=key+"NeedAwakening";break;
                    case 5:growth.SetLevel(2);growth.SetLevel(3);expected=key+"NeedAwakening";break;
                    case 6:growth.TryTransform((DownedBossSystem.EndgameRoute)route);expected=key+"AlreadyTransformed";break;
                    case 7:state.cultivationStage=CultivationStage.Tribulation;expected=key+"NeedRealm";break;
                    case 8:DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");expected=key+"NeedCore";break;
                    case 9:world.LoadWorldData(new TagCompound());DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");expected=key+"NeedWorldRoute";break;
                    case 10:target.stack=2;expected=key+"ChangedInventory";break;
                }
                actor.inventory[2]=new Item(Type("LowGradeSpiritStone"),1);actor.inventory[3]=new Item(Type("LowGradeSpiritStone"),total-1);
                byte kind=(byte)InscribedEquipment.GetKind(target),level=RefinedArtifact.GetLevel(target),previous=(byte)RefinedArtifact.GetDaoRoute(target),previewRoute=(byte)DownedBossSystem.ChosenRoute;bool awake=RefinedArtifact.IsAwakened(target);
                byte[] before=Inventory(actor);var resources=state.CaptureSnapshot();
                check(DaoArtifactTransactions.RequirementFailure(actor,target)==expected,"native Dao preview returns precise first unmet condition or ready");
                Main.netMode=NetmodeID.MultiplayerClient;check(DaoArtifactTransactions.RequirementFailure(actor,target)==expected,"native client Dao preview shares canonical authority gates");Main.netMode=netMode;
                check(Inventory(actor).SequenceEqual(before)&&state.CaptureSnapshot().Equals(resources),"native Dao preview preserves all inventory slots and resource state");
                if(scenario==11) {world.LoadWorldData(new TagCompound {["chosenRoute"]=route%3+1});DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");expected=key+"ChangedInventory";}
                var chosen=DownedBossSystem.ChosenRoute;
                output.Sent.Clear();DaoArtifactTransactions.Handle(actor,0,actor.inventory[0].type,1,target.type,target.prefix,kind,level,awake,previous,previewRoute);
                if(expected.Length>0)check(Inventory(actor).SequenceEqual(before),"native Dao unmet condition or stale world route spends no materials and preserves all slots");
                else check(actor.inventory[0].stack==1&&actor.inventory[2].IsAir&&actor.inventory[3].stack==2&&target.prefix==prefix&&ReferenceEquals(target,actor.inventory[1])&&growth.Level==3&&growth.Awakened&&growth.DaoRoute==(DownedBossSystem.EndgameRoute)route&&InscribedEquipment.GetKind(target)==InscriptionKind.Greenwood,"native Dao ready confirmation consumes exact materials and preserves growth inscription and prefix");
                check(DownedBossSystem.ChosenRoute==chosen&&state.CaptureSnapshot().Equals(resources),"native Dao item transaction never changes world route or player resources");
                if(netMode==NetmodeID.Server) {
                    byte[] reply=output.Sent.Single(p=>p.Length>offset&&p[offset]==7);using var reader=new BinaryReader(new MemoryStream(reply[(offset+1)..]));
                    check(NetworkText.Deserialize(reader).ToString()==NetworkText.FromKey(expected.Length>0?expected:key+"Success").ToString(),"native Dao server reply agrees with precise requirement or stale preview refusal");
                }
                byte[] after=Inventory(actor);int packets=output.Sent.Count;DaoArtifactTransactions.Handle(actor,0,actor.inventory[0].type,1,target.type,target.prefix,kind,level,awake,previous,previewRoute);
                check(Inventory(actor).SequenceEqual(after)&&output.Sent.Count==packets,"native Dao repeat confirmation cannot spend twice or repeat reply");
            }
            AuditRouteAccessoryEffects(check, world);
        } finally {
            tile.HasTile=has;tile.TileType=oldType;world.LoadWorldData(savedWorld);Main.player[0]=original;Main.netMode=mode;Main.myPlayer=local;Main.rand=random;clients.CopyTo(Netplay.Clients,0);NetMessage.buffer[0].broadcast=broadcast;
        }
        check(ReferenceEquals(Main.player[0],original)&&tile.HasTile==has&&tile.TileType==oldType,"native Dao readiness audit restores player tile world and connections");
    }

    private static void AuditRouteAccessoryEffects(Action<bool, string> check, DownedBossSystem world)
    {
        var mod = ModContent.GetInstance<global::XianXia.XianXia>();
        var rewards = new[] { "RebuiltHeavenHeart", "SeveredHeavenEdge", "StarAbyssPact" };
        var clock = typeof(Main).GetField("_gameUpdateCount", System.Reflection.BindingFlags.Static
            | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)!;
        uint originalTick = Main.GameUpdateCount;
        var previousCulture = Language.ActiveCulture;
        try
        {
            foreach (int mode in new[] { NetmodeID.SinglePlayer, NetmodeID.MultiplayerClient, NetmodeID.Server })
            {
                Main.netMode = mode;
                Main.myPlayer = mode == NetmodeID.Server ? Main.maxPlayers : 0;
                var actor = new Player { whoAmI = 0, active = true, statLife = 100 };
                Main.player[0] = actor;
                var state = actor.GetModPlayer<XianXiaPlayer>();
                for (int i = 0; i < rewards.Length; i++)
                    actor.armor[3 + i] = ItemIO.Load(ItemIO.Save(new Item(mod.Find<ModItem>(rewards[i]).Type)));

                void LoadScenario(int route, bool coreDefeated)
                {
                    world.LoadWorldData(new TagCompound { ["chosenRoute"] = route });
                    if (coreDefeated) DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
                    if (mode != NetmodeID.MultiplayerClient) return;

                    using var payload = new MemoryStream();
                    Main.netMode = NetmodeID.Server;
                    try
                    {
                        using var writer = new BinaryWriter(payload, System.Text.Encoding.UTF8, leaveOpen: true);
                        world.NetSend(writer);
                    }
                    finally
                    {
                        Main.netMode = NetmodeID.MultiplayerClient;
                    }
                    // Simulate a receiver still holding the previous world's route and boss flags.
                    world.LoadWorldData(new TagCompound { ["chosenRoute"] = (route + 1) % 4 });
                    if (!coreDefeated) DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
                    payload.Position = 0;
                    using var reader = new BinaryReader(payload);
                    world.NetReceive(reader);
                    check(payload.Length == 5 && payload.Position == payload.Length && (int)DownedBossSystem.ChosenRoute == route
                        && DownedBossSystem.DownedBosses.Contains("old_heaven_dao_core") == coreDefeated,
                        "native encoded world progress replaces stale client route and core state without changing packet size");
                }

                void CheckTooltips(int worldRoute, bool coreDefeated)
                {
                    foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                    {
                        LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                        const string key = "Mods.XianXia.Routes.";
                        for (int i = 0; i < rewards.Length; i++)
                        {
                            Item reward = actor.armor[3 + i];
                            string route = Language.GetTextValue(key + (DownedBossSystem.EndgameRoute)(i + 1));
                            string expected = !coreDefeated
                                ? Language.GetTextValue(key + "RewardNeedsCore", Lang.GetNPCNameValue(ModContent.NPCType<OldHeavenDaoCore>()))
                                : worldRoute == 0 ? Language.GetTextValue(key + "RewardNeedsRoute", route)
                                : worldRoute == i + 1 ? Language.GetTextValue(key + "RewardActive", route)
                                : Language.GetTextValue(key + "RewardWrongRoute", route,
                                    Language.GetTextValue(key + (DownedBossSystem.EndgameRoute)worldRoute));
                            var tooltips = new List<TooltipLine>();
                            reward.ModItem.ModifyTooltips(tooltips);
                            var recipe = Main.recipe.Take(Recipe.numRecipes).Single(recipe => recipe.createItem.type == reward.type);
                            check(tooltips.Count == 1 && tooltips[0].Name == "RouteRewardStatus" && tooltips[0].Text == expected
                                && !expected.StartsWith(key, StringComparison.Ordinal)
                                && recipe.Conditions.Single().IsMet() == (coreDefeated && worldRoute == i + 1),
                                $"native {reward.Name} tooltip and recipe agree on the current world gate: {culture}/{worldRoute}/{coreDefeated}");
                        }
                    }
                }

                void CheckFrame(int activeRoute, uint tick, int pressure, int expectedPressure)
                {
                    clock.SetValue(null, tick);
                    actor.ResetEffects();
                    PlayerLoader.ResetEffects(actor);
                    state.spiritPressure = pressure;
                    actor.UpdateEquips(actor.whoAmI);
                    float damage = activeRoute == 2 ? 1.12f : activeRoute == 3 ? 1.08f : 1f;
                    check(actor.statDefense == (activeRoute == 1 ? 8 : 0)
                        && actor.lifeRegen == (activeRoute == 1 ? 2 : 0)
                        && state.spiritualEnergyRegenBonus == (activeRoute == 1 ? 2 : activeRoute == 3 ? 4 : 0)
                        && Math.Abs(actor.GetDamage(DamageClass.Generic).Additive - damage) < .001f
                        && Math.Abs(actor.GetArmorPenetration(DamageClass.Generic) - (activeRoute == 2 ? 10 : 0)) < .001f
                        && Math.Abs(state.spiritualEnergyCostMultiplier - (activeRoute == 2 ? 1.12f : 1f)) < .001f
                        && state.spiritPressure == expectedPressure,
                        $"native route accessories apply only the matching world's effects at the checked cadence: {mode}/{activeRoute}/{tick}");
                }

                for (int route = 0; route <= 3; route++)
                {
                    LoadScenario(route, false);
                    CheckFrame(0, 120, 50, 50);
                    if (mode != NetmodeID.SinglePlayer) CheckTooltips(route, false);
                    LoadScenario(route, true);
                    CheckFrame(route, 120, 50, route == 3 && mode != NetmodeID.MultiplayerClient ? 52 : 50);
                    if (mode != NetmodeID.SinglePlayer) CheckTooltips(route, true);
                    CheckFrame(route, 121, 50, 50);
                }
                CheckFrame(3, 240, 99, mode == NetmodeID.MultiplayerClient ? 99 : 100);
                CheckFrame(3, 240, 50, 50);
                CheckFrame(3, uint.MaxValue - uint.MaxValue % 120, 50, mode == NetmodeID.MultiplayerClient ? 50 : 52);
                CheckFrame(3, 0, 50, 50);
                CheckFrame(3, 120, 50, mode == NetmodeID.MultiplayerClient ? 50 : 52);
                state.OnEnterWorld();
                CheckFrame(3, 120, 50, mode == NetmodeID.MultiplayerClient ? 50 : 52);
                for (int i = 0; i < rewards.Length; i++)
                {
                    actor.armor[13 + i] = actor.armor[3 + i];
                    actor.armor[3 + i] = new Item();
                }
                CheckFrame(0, 360, 50, 50);
            }
        }
        finally
        {
            LanguageManager.Instance.SetLanguage(previousCulture);
            clock.SetValue(null, originalTick);
        }
    }
}
