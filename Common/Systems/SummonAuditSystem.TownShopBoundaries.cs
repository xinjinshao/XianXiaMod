using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static (string Seller, string Item, CultivationStage Stage, int Reputation, string Boss)[] TownStockGateFixtures() =>
        new (string Seller,string Item,CultivationStage Stage,int Reputation,string Boss)[] {
            ("HerbSectApprentice","FoundationPill",CultivationStage.QiCondensation,0,null),
            ("WanderingArtificer","CloudpiercerFlyingSword",CultivationStage.None,0,"spirit_vein_wyrm"),
            ("WanderingArtificer","GreenwoodArrayPlate",CultivationStage.None,0,"spirit_vein_wyrm"),
            ("WanderingArtificer","FurnaceHeartRing",CultivationStage.Foundation,0,null),
            ("TribulationObserver","ThunderTalismanArrayPlate",CultivationStage.Foundation,0,null),
            ("TribulationObserver","SummonThunderCallingJade",CultivationStage.Foundation,0,null),
            ("TribulationObserver","TribulationResistingPill",CultivationStage.None,0,"tribulation_cloud_avatar"),
            ("TribulationObserver","ThunderInscriptionNeedle",CultivationStage.None,0,"thunder_marsh_jiao"),
            ("ArchiveScrollSpirit","FormlessSwordWheel",CultivationStage.GoldenCore,0,null),
            ("ArchiveScrollSpirit","NascentSoulJadeBox",CultivationStage.GoldenCore,80,null),
            ("ArchiveScrollSpirit","StarAbyssInscriptionNeedle",CultivationStage.None,0,"abyssal_star_womb"),
            ("FallenHeavenMessenger","BrokenHeavenDecree",CultivationStage.None,0,"heaven_tablet_guardian"),
            ("FallenHeavenMessenger","BrokenHeavenCrownSeal",CultivationStage.None,0,"heaven_tablet_guardian"),
            ("FallenHeavenMessenger","BrokenHeavenInscriptionNeedle",CultivationStage.SpiritSevering,0,"heaven_tablet_guardian"),
            ("FallenHeavenMessenger","DaoSeveringRing",CultivationStage.Tribulation,160,null),
            ("FallenHeavenMessenger","EndgameRouteFrame",CultivationStage.None,0,"moonbone_immortal"),
        };

    private static void AuditTownShopBoundaries(Action<bool,string> check)
    {
        var rules = TownStockGateFixtures();
        Player[] previous=Main.player.Take(2).ToArray();int mode=Main.netMode,local=Main.myPlayer;
        var bosses=DownedBossSystem.DownedBosses.ToArray();bool wyrm=DownedBossSystem.DownedSpiritVeinWyrm;
        var reputation=typeof(DownedBossSystem).GetField("<SectReputation>k__BackingField",BindingFlags.Static|BindingFlags.NonPublic)!;object oldRep=reputation.GetValue(null);
        var mod=ModContent.GetInstance<global::XianXia.XianXia>();int common=mod.Find<ModItem>("LowGradeSpiritStone").Type;
        try {
            Main.netMode=NetmodeID.MultiplayerClient;
            for(int i=0;i<2;i++)Main.player[i]=new Player { whoAmI=i,active=true,statLife=100 };
            foreach(var rule in rules) {
                var cases=new List<(CultivationStage Stage,int Rep,bool Boss,bool Allowed,string Name)> { (rule.Stage,rule.Reputation,true,true,"exact-unlock") };
                if(rule.Stage>CultivationStage.None)cases.Add(((CultivationStage)((int)rule.Stage-1),rule.Reputation,true,false,"below-stage"));
                if(rule.Reputation>0)cases.Add((rule.Stage,rule.Reputation-1,true,false,"below-reputation"));
                if(rule.Boss!=null)cases.Add((rule.Stage,rule.Reputation,false,false,"unrelated-boss"));
                if (rule.Stage > CultivationStage.None && (rule.Boss != null || rule.Reputation > 0))
                    cases.Add(((CultivationStage)((int)rule.Stage - 1), Math.Max(0, rule.Reputation - 1), false, false, "both-locked"));
                foreach(var scenario in cases)foreach(int viewer in new[]{0,1}) {
                    Main.myPlayer=viewer;Main.player[viewer].GetModPlayer<XianXiaPlayer>().cultivationStage=scenario.Stage;Main.player[1-viewer].GetModPlayer<XianXiaPlayer>().cultivationStage=CultivationStage.DaoSevering;
                    DownedBossSystem.DownedBosses.Clear();DownedBossSystem.DownedBosses.Add("garden_warden");
                    if(scenario.Boss&&rule.Boss!=null)DownedBossSystem.DownedBosses.Add(rule.Boss);
                    DownedBossSystem.DownedSpiritVeinWyrm=scenario.Boss&&rule.Boss=="spirit_vein_wyrm";reputation.SetValue(null,scenario.Rep);
                    var npc=new NPC();npc.SetDefaults(mod.Find<ModNPC>(rule.Seller).Type);
                    NPCShop shop=NPCShopDatabase.AllShops.OfType<NPCShop>().Single(s=>s.FullName=="XianXia/"+rule.Seller+"/Shop");
                    var sellerRules = rules.Where(entry => entry.Seller == rule.Seller)
                        .ToDictionary(entry => mod.Find<ModItem>(entry.Item).Type);
                    Item[] ViewShop(int peer)
                    {
                        Main.myPlayer = peer;
                        var stage = Main.LocalPlayer.GetModPlayer<XianXiaPlayer>().cultivationStage;
                        var filled = new List<Item>();
                        shop.FillShop(filled, npc);
                        Item[] stock = Enumerable.Range(0, 40).Select(_ => new Item()).ToArray();
                        filled.CopyTo(stock, 0);
                        var registeredOffers = stock.Select(entry => (
                            Type: entry?.type ?? 0, Value: entry?.value, CustomPrice: entry?.shopCustomPrice,
                            Currency: entry?.shopSpecialCurrency, Stack: entry?.stack)).ToArray();
                        NPCLoader.ModifyActiveShop(npc, "Shop", stock);
                        for (int index = 0; index < stock.Length; index++)
                        {
                            Item offer = stock[index];
                            var registered = registeredOffers[index];
                            bool hiddenByGate = sellerRules.TryGetValue(registered.Type, out var gate)
                                && (stage < gate.Stage || scenario.Rep < gate.Reputation
                                    || (gate.Boss != null && !DownedBossSystem.DownedBosses.Contains(gate.Boss)));
                            bool visible = offer != null && !offer.IsAir;
                            check(visible == (registered.Type != ItemID.None && !hiddenByGate),
                                $"native active shop filters only gated offers: {rule.Seller}/{scenario.Name}/{peer}/{index}/{registered.Type}");
                            if (offer == null || offer.IsAir)
                                continue;
                            check(registered == (offer.type, (int?)offer.value, offer.shopCustomPrice,
                                (int?)offer.shopSpecialCurrency, (int?)offer.stack),
                                $"native active shop preserves registered offer type, value, currency and quantity: {rule.Seller}/{scenario.Name}/{peer}/{index}");
                        }
                        return stock;
                    }

                    Item[] slots = ViewShop(viewer);
                    int item=mod.Find<ModItem>(rule.Item).Type;
                    check(slots.Count(i=>i!=null&&i.type==item)==(scenario.Allowed?1:0),"native town shop boundary respects local realm world reputation and required boss: "+rule.Seller+"/"+rule.Item+"/"+scenario.Name+"/"+viewer);
                    check(slots.Any(i=>i!=null&&i.type==common),"native town shop boundary keeps basic spirit stone service available");
                    check(shop.Entries.Count(e=>e.Item.type==item)==1,"native town shop boundary leaves one unchanged registered product template");
                    Item[] otherSlots = ViewShop(1 - viewer);
                    Item[] reopenedSlots = ViewShop(viewer);
                    if (rule.Seller == "HerbSectApprentice")
                    {
                        int root = ModContent.ItemType<Content.Items.Materials.GreenwoodRoot>();
                        check(new[] { slots, otherSlots, reopenedSlots }.All(stock => stock.Count(entry => entry?.type == root) == 1),
                            $"native apprentice roots remain available on both sides of the foundation pill boundary: {scenario.Name}/{viewer}");
                    }
                    bool otherAllowed = scenario.Rep >= rule.Reputation && scenario.Boss;
                    check(otherSlots.Count(entry => entry?.type == item) == (otherAllowed ? 1 : 0)
                        && reopenedSlots.Count(entry => entry?.type == item) == (scenario.Allowed ? 1 : 0)
                        && slots.Count(entry => entry?.type == item) == (scenario.Allowed ? 1 : 0),
                        $"native town shop isolates successive views of one NPC: {rule.Seller}/{rule.Item}/{scenario.Name}/{viewer}");
                    bool inscription = rule.Item is "ThunderInscriptionNeedle" or "StarAbyssInscriptionNeedle" or "BrokenHeavenInscriptionNeedle";
                    bool artificer = rule.Seller == "WanderingArtificer";
                    bool thunderStock = rule.Item is "ThunderTalismanArrayPlate" or "SummonThunderCallingJade";
                    bool realmOnly = rule.Item is "FoundationPill" or "FormlessSwordWheel" || thunderStock;
                    bool decreeStock = rule.Item is "BrokenHeavenDecree" or "BrokenHeavenCrownSeal";
                    if (rule.Reputation > 0 || inscription || artificer || realmOnly || decreeStock
                        || rule.Item is "EndgameRouteFrame" or "TribulationResistingPill")
                    {
                        const string prefix = "Mods.XianXia.TownGuidance.ShopStock.";
                        string itemName = Lang.GetItemNameValue(item);
                        if (artificer && rule.Boss != null)
                            itemName = Terraria.Localization.Language.GetTextValue(prefix + "ItemPair",
                                Lang.GetItemNameValue(mod.Find<ModItem>("CloudpiercerFlyingSword").Type),
                                Lang.GetItemNameValue(mod.Find<ModItem>("GreenwoodArrayPlate").Type));
                        if (thunderStock)
                            itemName = Terraria.Localization.Language.GetTextValue(prefix + "ItemPair",
                                Lang.GetItemNameValue(mod.Find<ModItem>("ThunderTalismanArrayPlate").Type),
                                Lang.GetItemNameValue(mod.Find<ModItem>("SummonThunderCallingJade").Type));
                        if (decreeStock)
                            itemName = Terraria.Localization.Language.GetTextValue(prefix + "ItemPair",
                                Lang.GetItemNameValue(mod.Find<ModItem>("BrokenHeavenDecree").Type),
                                Lang.GetItemNameValue(mod.Find<ModItem>("BrokenHeavenCrownSeal").Type));
                        foreach (int peer in new[] { viewer, 1 - viewer })
                        {
                            Main.myPlayer = peer;
                            bool allowed = peer == viewer ? scenario.Allowed : otherAllowed;
                            bool needsRealm = Main.LocalPlayer.GetModPlayer<XianXiaPlayer>().cultivationStage < rule.Stage;
                            string hint;
                            if (allowed)
                                hint = Terraria.Localization.Language.GetTextValue(prefix + "Available", itemName);
                            else if (rule.Boss != null && !scenario.Boss)
                            {
                                string bossName = Terraria.Localization.Language.GetTextValue(CultivationBossNames.DisplayKey(rule.Boss));
                                hint = !needsRealm
                                    ? Terraria.Localization.Language.GetTextValue(prefix + "BossRequirement", itemName, bossName)
                                    : Terraria.Localization.Language.GetTextValue(prefix + "BossAndRealmRequirements", itemName, bossName,
                                        CultivationStatusText.StageName(rule.Stage));
                                check(!hint.Contains("Mods.XianXia."), "native inscription requirement resolves the localized boss name");
                            }
                            else if (needsRealm && scenario.Rep >= rule.Reputation)
                                hint = Terraria.Localization.Language.GetTextValue(prefix + "RealmRequirement", itemName,
                                    CultivationStatusText.StageName(rule.Stage));
                            else if (needsRealm)
                                hint = Terraria.Localization.Language.GetTextValue(prefix + "Requirements", itemName,
                                    CultivationStatusText.StageName(rule.Stage), scenario.Rep, rule.Reputation);
                            else
                                hint = Terraria.Localization.Language.GetTextValue(prefix + "ReputationRequirement", itemName, scenario.Rep, rule.Reputation);
                            check(!hint.Contains(prefix) && npc.ModNPC.GetChat().Contains(hint, StringComparison.Ordinal),
                                $"native town dialogue matches active stock: {rule.Seller}/{rule.Item}/{scenario.Name}/{peer}");
                        }
                    }
                }
            }
        } finally {
            for(int i=0;i<2;i++)Main.player[i]=previous[i];Main.netMode=mode;Main.myPlayer=local;DownedBossSystem.DownedBosses.Clear();foreach(var boss in bosses)DownedBossSystem.DownedBosses.Add(boss);DownedBossSystem.DownedSpiritVeinWyrm=wyrm;reputation.SetValue(null,oldRep);
        }
        check(Main.player.Take(2).SequenceEqual(previous)&&DownedBossSystem.DownedBosses.SetEquals(bosses)&&DownedBossSystem.DownedSpiritVeinWyrm==wyrm&&Equals(reputation.GetValue(null),oldRep),"native town shop boundary audit restores players boss flags and exact world reputation");
    }
}
