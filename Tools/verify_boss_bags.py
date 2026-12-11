"""Check native boss-bag routing and preservation of existing loot tables.

This source contract does not replace multiplayer kill/open-bag gameplay tests.
"""
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
bags = sorted((ROOT / "Content/Items/TreasureBags").glob("*Bag.cs"))
assert len(bags) == 12, "All twelve bosses require a bag"
for bag in bags:
    name = bag.stem.removesuffix("Bag")
    boss = (ROOT / f"Content/NPCs/Bosses/{name}.cs").read_text(encoding="utf-8-sig")
    content = bag.read_text(encoding="utf-8-sig")
    assert f"TreasureBags.{name}Bag" in boss, name
    assert "ItemDropRule.BossBag(" in boss, name
    assert "new Conditions.NotExpert()" in boss, name
    assert f"MasterModeCommonDrop(ModContent.ItemType<global::XianXia.Content.Items.MasterRewards.{name}Monument>())" in boss, name
    monument = (ROOT / f"Content/Items/MasterRewards/{name}Monument.cs").read_text(encoding="utf-8")
    tile = (ROOT / f"Content/Tiles/MasterRewards/{name}MonumentTile.cs").read_text(encoding="utf-8")
    assert f"MasterRewards.{name}MonumentTile>()" in monument, name
    assert f"MasterRewards.{name}Monument>()" in tile, name
    normal = re.findall(r"normal\.OnSuccess\((ItemDropRule\.Common\([^\n]+)\);", boss)
    rewards = re.findall(r"itemLoot\.Add\((ItemDropRule\.Common\([^\n]+)\);", content)
    assert re.search(r"protected override int ExpertRewardType => ModContent\.ItemType<global::XianXia\.Content\.Items\.ExpertRewards\.\w+>\(\);", content), name
    assert rewards.count("ItemDropRule.Common(ExpertRewardType)") == 1, f"Guaranteed expert reward missing: {name}"
    rewards.remove("ItemDropRule.Common(ExpertRewardType)")
    assert normal and normal == rewards, f"Reward mismatch: {name}"
    assert "npcLoot.Add(ItemDropRule.Common(" not in boss, f"Duplicate direct loot: {name}"
    assert f"Bosses.{name}>()" in content, name
    assert "CoinsBasedOnNPCValue(BossType)" in content, name
base = (ROOT / "Common/Items/CultivationBossBag.cs").read_text(encoding="utf-8")
for required in ("ItemID.Sets.BossBag[Type] = true", "Item.expert = true",
                 "Item.ResearchUnlockCount = 3", "CanRightClick() => true", "Lang.GetItemNameValue(ExpertRewardType)"):
    assert required in base, required
for locale in ("en-US", "zh-Hans"):
    translations = json.loads((ROOT / f"Localization/boss-bags/{locale}.hjson").read_text(encoding="utf-8-sig"))
    tooltip = translations["Mods"]["XianXia"]["BossBags"]["GuaranteedExpertReward"]
    assert "EXPERT_ACCESSORY" in tooltip.format("EXPERT_ACCESSORY"), locale
    messages = translations["Mods"]["XianXia"]["BossBags"]
    assert messages["Pending"].count("{0}") == 1 and "17" in messages["Pending"].format(17), locale
    assert messages["Delivered"].strip() and "{" not in messages["Delivered"], locale
print("Boss bag routing and identical normal/bag loot verified: 12 bosses.")
