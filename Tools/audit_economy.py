"""Audit actual engine registrations exported by verify_build.ps1 -ExportEconomyAudit.

All registered shop/recipe conditions are assumed unlocked. This is a potential
coin conversion audit, not proof of progression, harvesting or in-game economics.
"""
from __future__ import annotations
import argparse
from collections import defaultdict, deque
from fractions import Fraction
import json
from pathlib import Path


def alternatives(recipe, ingredient):
    keys = {ingredient["id"]}
    for group in recipe["groups"]:
        if ingredient["id"] in group["items"]:
            keys.update(group["items"])
    return keys


def recipe_unit_cost(recipe: dict, costs: dict[int, Fraction]) -> Fraction | None:
    total = Fraction(0)
    for ingredient in recipe["ingredients"]:
        known = [costs[key] for key in alternatives(recipe, ingredient) if key in costs]
        if not known:
            return None
        total += min(known) * ingredient["quantity"]
    return total / recipe["quantity"]


def decraft_sale_candidates(entries: list[dict], scenario: dict, items: dict) -> list[dict]:
    candidates = []
    for entry in entries:
        recipe = entry["recipe"]
        output = recipe["output"]
        if entry["registration"]["disabled"] or output not in scenario["costs"]:
            continue
        cost = scenario["costs"][output] * recipe["quantity"]
        sell = sum(scenario["prices"][item["id"]]["selling"] * item["quantity"] for item in entry["returns"])
        if sell > cost:
            candidates.append({"name": items[output]["name"], "recipe": recipe["id"], "cost": cost, "sell": sell})
    return candidates


def sale_candidates(mod_items: dict, costs: dict, prices: dict, routes: dict) -> list[dict]:
    return [
        {"name": item["name"], "cost": costs[key], "sell": prices[key]["selling"], "route": routes[key]}
        for key, item in mod_items.items()
        if key in costs and prices[key]["selling"] > costs[key]
    ]


def crate_path(key, buy, items, predecessors, recipes):
    # Only a cycle upstream of this crate can invalidate its cost.
    relevant = {key}
    queue = deque([key])
    while queue:
        target = queue.popleft()
        sources = set(predecessors[target])
        for recipe in recipes[target]:
            for ingredient in recipe["ingredients"]:
                sources.update(alternatives(recipe, ingredient))
        queue.extend(sources - relevant)
        relevant.update(sources)

    # Keep the shop/recipe-only baseline intact for the other audit sections.
    best = {i: (buy["costs"][i], 0) for i in relevant if i in buy["costs"]}
    paths = {i: (buy["routes"][i],) for i in best}
    for _ in range(len(relevant) + 1):
        changed = False
        for target in sorted(relevant):
            for source in predecessors[target]:
                if source not in best:
                    continue
                cost, hops = best[source]
                rank = (cost, hops + 1)
                if target not in best or rank < best[target]:
                    best[target] = rank
                    prefix = paths[source]
                    if not prefix[-1].startswith("shimmer "):
                        prefix += ("shimmer " + items[source]["name"],)
                    paths[target] = prefix[:-1] + (prefix[-1] + " -> " + items[target]["name"],)
                    changed = True
            for recipe in recipes[target]:
                cost, hops, steps = Fraction(0), 0, {}
                for ingredient in recipe["ingredients"]:
                    known = alternatives(recipe, ingredient) & best.keys()
                    if not known:
                        break
                    source = min(known, key=lambda i: (best[i], i))
                    cost += best[source][0] * ingredient["quantity"]
                    hops += best[source][1]
                    steps.update(dict.fromkeys(paths[source]))
                else:
                    rank = (cost / recipe["quantity"], hops)
                    if target not in best or rank < best[target]:
                        best[target] = rank
                        paths[target] = tuple(steps) + (f"recipe {recipe['id']}",)
                        changed = True
        if not changed:
            return (best[key][0], " -> ".join(paths[key])) if key in best else (None, "")
    raise ValueError("Shop-seeded cost-reducing shimmer/recipe cycle; manual review required")


def crate_sales(snapshot, scenarios, items):
    if "fishingCrates" not in snapshot:
        return None
    # Keep vanilla intermediates, even when neither endpoint belongs to the mod.
    recipes = defaultdict(list)
    for recipe in snapshot["recipes"]:
        recipes[recipe["output"]].append(recipe)
    predecessors = defaultdict(list)
    for edge in snapshot.get("shimmer") or []:
        predecessors[edge["output"]].append(edge["input"])
    rows = []
    seen = set()
    for crate in snapshot["fishingCrates"]:
        key, rewards = crate["id"], crate["rewards"]
        if key not in items or key in seen or not rewards or any(
                r["id"] not in items or type(r["min"]) is not int or type(r["max"]) is not int
                or not 0 < r["min"] <= r["max"] for r in rewards):
            raise ValueError("Invalid fishing crate registration")
        seen.add(key)
        for buy in scenarios:
            cost, route = crate_path(key, buy, items, predecessors, recipes)
            for sell in scenarios:
                low, high = (sum(sell["prices"][r["id"]]["selling"] * r[bound] for r in rewards)
                             for bound in ("min", "max"))
                rows.append(dict(name=items[key]["name"], pair=f"{buy['name']} -> {sell['name']}",
                                 cost=cost, route=route, low=low, high=high,
                                 candidate=cost is not None and high > cost))
    if any(i not in seen and item["name"].startswith("XianXia/") and item["name"].endswith("FishingCrate")
           for i, item in items.items()):
        raise ValueError("Missing fishing crate registration")
    return rows


def analyze(snapshot: dict) -> dict:
    if snapshot.get("schema") != 1:
        raise ValueError("Unsupported economy snapshot schema")
    items = {item["id"]: item for item in snapshot["items"]}
    if len(items) != len(snapshot["items"]) or not items:
        raise ValueError("Missing or duplicate registered item IDs")
    recipes = snapshot["recipes"]
    for recipe in recipes:
        if recipe["output"] not in items or recipe["quantity"] <= 0 or not recipe["ingredients"]:
            raise ValueError("Invalid or ingredient-free recipe; needs explicit review")
        if any(i["id"] not in items or i["quantity"] <= 0 for i in recipe["ingredients"]):
            raise ValueError("Invalid recipe ingredient")
        if any(i not in items for group in recipe["groups"] for i in group["items"]):
            raise ValueError("Unknown recipe-group item")
    mod_items = {key: item for key, item in items.items() if item["name"].startswith("XianXia/")}
    if not mod_items or not snapshot.get("prices"):
        raise ValueError("Missing mod items or native price scenarios")
    shimmer = snapshot.get("shimmer")
    if shimmer is not None:
        seen_inputs = set()
        for edge in shimmer:
            source, target = edge["input"], edge["output"]
            if source not in items or target not in items or source in seen_inputs:
                raise ValueError("Unknown or duplicate registered shimmer mapping")
            seen_inputs.add(source)
        shimmer = [edge for edge in shimmer if edge["input"] in mod_items or edge["output"] in mod_items]
    decraft = None if not any("decraft" in recipe for recipe in recipes) else []
    if decraft is not None:
        for recipe in recipes:
            registration = recipe.get("decraft")
            if registration is None:
                raise ValueError("Incomplete recipe decraft metadata")
            custom = registration["customReturns"]
            returns = recipe["ingredients"] if custom is None else custom
            if any(entry["id"] not in items or entry["quantity"] <= 0 for entry in returns):
                raise ValueError("Invalid recipe decraft return")
            if recipe["output"] in mod_items or any(entry["id"] in mod_items for entry in returns):
                decraft.append({"recipe": recipe, "registration": registration, "returns": returns})
    mod_recipes = [r for r in recipes if r["output"] in mod_items]
    mod_shops = [s for s in snapshot["shops"] if s["name"].startswith("XianXia/")]
    if {s["name"] for s in snapshot["prices"]} != {"neutral", "happy", "happy_discount"} or len(snapshot["prices"]) != 3:
        raise ValueError("Missing or duplicate native price scenarios")
    scenarios = []
    for scenario in snapshot["prices"]:
        prices = {item["id"]: item for item in scenario["items"]}
        if prices.keys() != items.keys() or len(prices) != len(scenario["items"]):
            raise ValueError("Incomplete native price scenario")
        costs: dict[int, Fraction] = {}
        routes: dict[int, str] = {}
        excluded = 0
        for shop in snapshot["shops"]:
            for entry in shop["entries"]:
                if entry["id"] not in items:
                    raise ValueError("Unknown shop item")
                # Older exports lack per-entry quotes. Only use their generic
                # quote when the entry's registered price matches the item value.
                if entry["currency"] != -1:
                    excluded += 1
                    continue
                if "buying" in entry:
                    quotes = entry["buying"]
                    if not isinstance(quotes, dict) or quotes.keys() != {"neutral", "happy", "happy_discount"} or any(
                            type(quote) is not int for quote in quotes.values()):
                        raise ValueError("Incomplete native shop entry quotes")
                    price = quotes[scenario["name"]]
                elif entry["price"] == items[entry["id"]]["value"]:
                    price = prices[entry["id"]]["buying"]
                else:
                    excluded += 1
                    continue
                if price <= 0:
                    excluded += 1
                    continue
                if entry["id"] not in costs or price < costs[entry["id"]]:
                    costs[entry["id"]] = Fraction(price)
                    routes[entry["id"]] = shop["name"]
        # Exact fractions preserve output batches. Unseeded cycles cannot acquire a
        # finite cost. A seeded cost-reducing cycle is reported, never silently cut.
        stable = False
        for _ in range(len(items) + 1):
            changed = False
            for recipe in recipes:
                unit = recipe_unit_cost(recipe, costs)
                output = recipe["output"]
                if unit is not None and (output not in costs or unit < costs[output]):
                    costs[output] = unit
                    routes[output] = f"recipe {recipe['id']}"
                    changed = True
            if not changed:
                stable = True
                break
        if not stable:
            raise ValueError("Shop-seeded cost-reducing recipe cycle; manual review required")
        scenarios.append({"name": scenario["name"], "costs": costs, "prices": prices,
            "candidates": sale_candidates(mod_items, costs, prices, routes), "excluded": excluded, "routes": routes})
    shimmer_sales = None if shimmer is None else []
    mixed_sales = []
    for acquisition in scenarios:
        for resale in scenarios:
            pair = f"{acquisition['name']} -> {resale['name']}"
            if shimmer_sales is not None:
                costs, prices = acquisition["costs"], resale["prices"]
                shimmer_sales.append({"name": pair, "candidates": [
                    {"source": items[edge["input"]]["name"], "target": items[edge["output"]]["name"],
                     "cost": costs[edge["input"]], "sell": prices[edge["output"]]["selling"]}
                    for edge in shimmer
                    if edge["input"] in costs and prices[edge["output"]]["selling"] > costs[edge["input"]]
                ]})
            if acquisition is resale:
                continue
            mixed_sales.append({
                "name": pair,
                "candidates": sale_candidates(mod_items, acquisition["costs"], resale["prices"], acquisition["routes"]),
                "decraft_candidates": [] if decraft is None else decraft_sale_candidates(
                    decraft, {"costs": acquisition["costs"], "prices": resale["prices"]}, items),
            })
    usage = {}
    for key, item in mod_items.items():
        consumers = {items[r["output"]]["name"] for r in recipes if any(
            i["id"] == key or any(key in g["items"] and i["id"] in g["items"] for g in r["groups"])
            for i in r["ingredients"])}
        producers = [r for r in recipes if r["output"] == key]
        stocked = sorted({s["name"] for s in mod_shops if any(e["id"] == key for e in s["entries"])})
        usage[key] = {"consumers": sorted(consumers), "recipes": producers, "shops": stocked}
    return {"items": items, "mod_items": mod_items, "mod_recipes": mod_recipes,
        "mod_shops": mod_shops, "scenarios": scenarios, "mixed_sales": mixed_sales,
        "usage": usage, "shimmer": shimmer, "shimmer_sales": shimmer_sales, "decraft": decraft,
        "crate_sales": crate_sales(snapshot, scenarios, items),
        "decraft_scenarios": None if decraft is None else [
            {"name": scenario["name"], "candidates": decraft_sale_candidates(decraft, scenario, items)}
            for scenario in scenarios]}


def report(snapshot: dict, result: dict) -> str:
    lines = ["# 制作与金币经济注册审计", "", f"引擎：{snapshot['engineVersion']}；模组：{snapshot['modVersion']}。",
        "", f"原生注册：{len(result['mod_items'])}件本模组物品、{len(result['mod_recipes'])}条产物配方、{len(result['mod_shops'])}个商店。",
        "", "数据来自隔离专服实际 PostSetupRecipes 和 GetItemExpectedPrice；没有打开商店或改动玩家库存。",
        "所有条件视为已解锁，制作站只作前置记录；价格为无前缀物品。成本由可购材料及多步配方传播，包含批量产出和配方组最低成本选择。",
        "不模拟 ModifyActiveShop/开店回调、卖回原购品的退款、随机制作奖励/前缀、掉落/种植/钓鱼、旅途复制和其它模组价格钩子。特殊货币与缺少原生报价的旧版自定义价格条目排除。没有可购路径不等于无法获得，零候选不等于完整经济验收。",
        "", "## 金币购买—制作—卖回候选", "", "| 原生价格场景 | 可购或可由购料制作的本模组物品 | 正收益候选 | 排除商店条目 |", "| --- | --- | --- | --- |"]
    for scenario in result["scenarios"]:
        reachable = sum(key in scenario["costs"] for key in result["mod_items"])
        lines.append(f"| {scenario['name']} | {reachable} | {len(scenario['candidates'])} | {scenario['excluded']} |")
        for candidate in scenario["candidates"]:
            lines.append(f"\n候选 {candidate['name']}：最低单位材料成本{float(candidate['cost']):.2f}铜，单位卖价{candidate['sell']}铜，路径{candidate['route']}。")
    lines += ["", "## 购买或制作—单次微光拆解—卖回候选", ""]
    if result["decraft_scenarios"] is None:
        lines.append("此快照未导出配方拆解注册，无法计算该路径。")
    else:
        lines.append("按完整产出批次比较可购成本和注册返还的总卖价。仅计算未禁止拆解的配方，条件视为已满足；不模拟实际微光配方选择、直接转换或多次拆解。")
        lines += ["", "| 原生价格场景 | 正收益拆解候选 |", "| --- | ---: |"]
        lines.extend(f"| {s['name']} | {len(s['candidates'])} |" for s in result["decraft_scenarios"])
        for scenario in result["decraft_scenarios"]:
            for candidate in scenario["candidates"]:
                lines.append(f"\n{scenario['name']} 候选 {candidate['name']}（配方 {candidate['recipe']}）："
                             f"一批成本 {float(candidate['cost']):.2f} 铜，返还物总卖价 {candidate['sell']} 铜。")
    lines += ["", "## 跨场景卖回", "",
              "使用购入档的成本图与卖出档的价格，微光返还按完整批次计算。", "",
              "| 买价 → 卖价 | 普通候选 | 拆解候选 |", "| --- | ---: | ---: |"]
    for scenario in result["mixed_sales"]:
        decraft_count = "无元数据" if result["decraft_scenarios"] is None else str(len(scenario["decraft_candidates"]))
        lines.append(f"| {scenario['name']} | {len(scenario['candidates'])} | {decraft_count} |")
    for scenario in result["mixed_sales"]:
        for candidate in scenario["candidates"] + scenario["decraft_candidates"]:
            route = candidate.get("route") or f"拆解配方 {candidate['recipe']}"
            lines.append(f"\n{scenario['name']} 候选 {candidate['name']}，路径 {route}，"
                         f"成本 {float(candidate['cost']):.2f} 铜，卖价 {candidate['sell']} 铜。")
    lines += ["", "## 指南物品价格复核", "", "| 物品 | 场景 | 配方材料成本（铜） | 卖价（铜） |", "| --- | --- | --- | --- |"]
    for key, item in result["mod_items"].items():
        if item["name"] not in ("XianXia/SectLedger", "XianXia/TribulationGauge"):
            continue
        for scenario in result["scenarios"]:
            known = [cost for recipe in result["usage"][key]["recipes"]
                     if (cost := recipe_unit_cost(recipe, scenario["costs"])) is not None]
            cost_text = f"{float(min(known)):.2f}" if known else "无已知金币路径"
            lines.append(f"| {item['name']} | {scenario['name']} | {cost_text} | {scenario['prices'][key]['selling']} |")
    lines += ["", "## 原生标为材料的用途", "", "下表仅记录配方用途；突破/事务消耗另有运行逻辑。", "", "| 材料 | 产物用途 | 注册商店 |", "| --- | --- | --- |"]
    for key, item in sorted(result["mod_items"].items(), key=lambda pair: pair[1]["name"]):
        if item["material"]:
            usage = result["usage"][key]
            lines.append(f"| {item['name']} | {', '.join(usage['consumers']) or '无（须人工核对）'} | {', '.join(usage['shops']) or '无；另查掉落/制作来源'} |")
    lines += ["", "## 实际配方及制作站", "", "| 产物 | 数量 | 材料 | 制作站ID | 条件键 |", "| --- | --- | --- | --- | --- |"]
    for recipe in sorted(result["mod_recipes"], key=lambda r: (result["items"][r["output"]]["name"], r["id"])):
        ingredients = ', '.join(f"{result['items'][i['id']]['name']} ×{i['quantity']}" for i in recipe['ingredients'])
        lines.append(f"| {result['items'][recipe['output']]['name']} | {recipe['quantity']} | {ingredients} | {', '.join(map(str, recipe['stations'])) or '无'} | {', '.join(recipe['conditions']) or '无'} |")
    lines += ["", "## 直接微光转换注册", ""]
    if result["shimmer"] is None:
        lines.append("此快照未导出直接微光映射。")
    elif not result["shimmer"]:
        lines.append("没有发现涉及本模组物品的直接微光映射。")
    else:
        lines += ["| 输入 | 输出 |", "| --- | --- |"]
        for edge in result["shimmer"]:
            source = result["items"][edge["input"]]["name"]
            target = result["items"][edge["output"]]["name"]
            lines.append(f"| {source} | {target} |")
    if result["shimmer_sales"] is not None:
        lines += ["", "按一次一对一登记转换比较购入成本与目标卖价。运行时解锁和特殊转换仍待核对。", "",
                  "| 买价 → 卖价 | 正收益候选 |", "| --- | ---: |"]
        for scenario in result["shimmer_sales"]:
            lines.append(f"| {scenario['name']} | {len(scenario['candidates'])} |")
        for scenario in result["shimmer_sales"]:
            for candidate in scenario["candidates"]:
                lines.append(f"\n{scenario['name']} 候选 {candidate['source']} → {candidate['target']}，"
                             f"成本 {float(candidate['cost']):.2f} 铜，卖价 {candidate['sell']} 铜。")
    lines += ["", "## 配方微光拆解注册", ""]
    if result["decraft"] is None:
        lines.append("此快照未导出配方拆解注册。")
    else:
        lines += ["| 配方 | 输入 | 注册返还 | 禁止拆解 | 额外拆解条件 |", "| --- | --- | --- | --- | --- |"]
        for entry in result["decraft"]:
            recipe, registration = entry["recipe"], entry["registration"]
            source = result["items"][recipe["output"]]["name"]
            materials = ", ".join(f"{result['items'][item['id']]['name']} ×{item['quantity']}" for item in entry["returns"])
            disabled = "是" if registration["disabled"] else "否"
            conditions = ", ".join(registration["conditions"]) or "无"
            lines.append(f"| {recipe['id']} | {source} ×{recipe['quantity']} | {materials or '无'} | {disabled} | {conditions} |")
        lines.append("此表列出注册候选；实际配方选择、阶段条件和返还数量仍待实测。")
    lines.extend(["", "## 修行匣开匣卖回", ""])
    if result["crate_sales"] is None:
        lines.append("旧快照缺少修行匣奖励数据，未检查。")
    else:
        lines.append("按注册数量范围计算铜币收益。检查商店购入后交替进行的配方合成与一对一微光转化。最高收益超过成本即列为候选，不代表平均盈利。")
        lines.extend(["", "| 匣子 | 买入 → 卖出 | 成本 | 材料卖价 | 判定 | 路径 |", "|---|---|---:|---:|---|---|"])
        for row in result["crate_sales"]:
            cost = row["cost"]
            label = ("缺少购买路径" if cost is None else "保底盈利" if row["low"] > cost
                     else "可能盈利" if row["candidate"] else "无正收益")
            lines.append(f"| {row['name']} | {row['pair']} | {cost if cost is not None else '—'} | "
                         f"{row['low']}–{row['high']} | {label} | {row['route']} |")
    return '\n'.join(lines) + '\n'


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("snapshot", type=Path)
    parser.add_argument("--report", type=Path)
    parser.add_argument("--check", action="store_true", help="Fail on potential positive conversion paths")
    args = parser.parse_args()
    snapshot = json.loads(args.snapshot.read_text(encoding="utf-8-sig"))
    result = analyze(snapshot)
    if args.report:
        args.report.write_text(report(snapshot, result), encoding="utf-8")
    for scenario in result["scenarios"]:
        print(f"{scenario['name']}: {len(scenario['candidates'])} potential positive coin conversions")
        for candidate in scenario["candidates"]:
            print(f"  {candidate['name']}: cost {float(candidate['cost']):.2f}, sell {candidate['sell']}, {candidate['route']}")
    if result["decraft_scenarios"] is None:
        print("No recipe decraft metadata: shimmer refund candidates could not be checked.")
    else:
        for scenario in result["decraft_scenarios"]:
            print(f"{scenario['name']}: {len(scenario['candidates'])} potential positive decraft sales")
            for candidate in scenario["candidates"]:
                print(f"  {candidate['name']} (recipe {candidate['recipe']}): batch cost {float(candidate['cost']):.2f}, returns sell for {candidate['sell']}")
    for scenario in result["mixed_sales"]:
        decraft_count = "unavailable" if result["decraft_scenarios"] is None else str(len(scenario["decraft_candidates"]))
        print(f"{scenario['name']}: {len(scenario['candidates'])} mixed-price conversions, "
              f"{decraft_count} mixed-price decraft sales")
        for candidate in scenario["candidates"] + scenario["decraft_candidates"]:
            route = candidate.get("route") or f"decraft recipe {candidate['recipe']}"
            print(f"  {candidate['name']}: cost {float(candidate['cost']):.2f}, sell {candidate['sell']}, {route}")
    if result["shimmer_sales"] is None:
        print("No direct shimmer metadata: direct transformation sales could not be checked.")
    else:
        for scenario in result["shimmer_sales"]:
            print(f"{scenario['name']}: {len(scenario['candidates'])} potential positive direct shimmer sales")
            for candidate in scenario["candidates"]:
                print(f"  {candidate['source']} -> {candidate['target']}: "
                      f"cost {float(candidate['cost']):.2f}, sell {candidate['sell']}")
    crates = result["crate_sales"]
    flagged = [row for row in crates or [] if row["candidate"]]
    print("No crate data in snapshot" if crates is None else f"Fishing crate sales: {len(flagged)} candidates across {len(crates)} comparisons")
    for row in flagged:
        print(f"  {row['name']} {row['pair']}: cost {row['cost']}, proceeds {row['low']}-{row['high']}, {row['route']}")
    return int(args.check and (bool(flagged) or result["decraft_scenarios"] is None or result["shimmer_sales"] is None or any(
        scenario["candidates"] for scenario in result["scenarios"] + result["decraft_scenarios"] + result["shimmer_sales"]) or any(
        scenario["candidates"] or scenario["decraft_candidates"] for scenario in result["mixed_sales"])))


if __name__ == "__main__":
    raise SystemExit(main())
