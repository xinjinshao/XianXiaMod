"""Summarize the standard Boss fight matrix from tModLoader logs."""

import argparse
from itertools import product
import json
from pathlib import Path
from statistics import median

BOSSES = (
    "SpiritVeinWyrm", "GardenWarden", "BlackFurnaceIronGolem", "TribulationCloudAvatar",
    "ThunderMarshJiao", "AbyssalStarWomb", "FormlessSwordSoul", "GreenwoodMedicineKingEcho",
    "HeavenTabletGuardian", "BrokenHeavenInspector", "MoonboneImmortal", "OldHeavenDaoCore",
)
DIFFICULTIES = ("Normal", "Expert", "Master")
PLAYERS = (1, 2, 4)
MARKER = "[XianXia]: BossFightTiming "


def summarize(paths, *, environment="vanilla"):
    samples = {key: [] for key in product(BOSSES, range(len(DIFFICULTIES)), PLAYERS)}
    skipped = 0
    for path in paths:
        with path.open(encoding="utf-8-sig") as log:
            for number, line in enumerate(log, start=1):
                _, marker, payload = line.partition(MARKER)
                if not marker:
                    continue
                try:
                    row = json.loads(payload)
                    boss = row["Boss"]
                    difficulty = row["Difficulty"]
                    players = row["ActivePlayersAtSpawn"]
                    living_players = row.get("LivingPlayersAtSpawn", players)
                    credited = row["CreditedParticipants"]
                    life = row["SpawnLife"]
                    damage = row["SpawnContactDamage"]
                    ticks = row["ElapsedTicks"]
                    seed_flags = (row["ForTheWorthy"], row["Zenith"])
                    if not isinstance(boss, str) or any(type(value) is not int for value in
                        (difficulty, players, living_players, credited, life, damage, ticks)):
                        raise ValueError("unexpected field types")
                    if any(type(flag) is not bool for flag in seed_flags) or min(life, damage) <= 0 or ticks < 0:
                        raise ValueError("invalid seed flags, combat stats or duration")
                    if not 0 <= living_players <= players:
                        raise ValueError("invalid living player count")
                    calamity = row.get("CalamityVersion")
                    if calamity is not None and (not isinstance(calamity, str) or not calamity.strip()):
                        raise ValueError("invalid Calamity version")
                except (TypeError, KeyError, ValueError) as error:
                    raise ValueError(f"{path}:{number}: invalid timing record ({error})") from error
                key = (boss, difficulty, players)
                if (row.get("Audit") is not False or any(seed_flags) or key not in samples
                        or living_players != players or credited != players or ticks == 0):
                    skipped += 1
                    continue
                sample_environment = ("legacy" if "CalamityVersion" not in row
                                      else "calamity" if calamity is not None else "vanilla")
                if environment != sample_environment:
                    skipped += 1
                    continue
                samples[key].append((ticks, life, damage))
    return samples, skipped


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("logs", nargs="+", type=Path)
    parser.add_argument("--environment", choices=("vanilla", "calamity", "legacy"), default="vanilla",
                        help="Select the environment to summarize (default: vanilla). Legacy records lack a marker.")
    parser.add_argument("--require-complete", action="store_true", help="Exit with status 1 if a matrix cell is missing.")
    args = parser.parse_args()
    try:
        samples, skipped = summarize(args.logs, environment=args.environment)
    except (OSError, ValueError) as error:
        parser.error(str(error))

    print("| Boss | Difficulty | Players | Samples | Median ticks | Spawn life range | Contact damage range |")
    print("| --- | --- | ---: | ---: | ---: | ---: | ---: |")
    for (boss, difficulty, players), entries in samples.items():
        base = f"| {boss} | {DIFFICULTIES[difficulty]} | {players} | {len(entries)} |"
        if not entries:
            print(base + " Missing | - | - |")
            continue
        ticks, life, damage = zip(*entries)
        print(base + f" {median(ticks):g} | {min(life)}..{max(life)} | {min(damage)}..{max(damage)} |")
    covered = sum(bool(entries) for entries in samples.values())
    print(f"\nCoverage {covered}/{len(samples)}. Excluded records {skipped}.")
    return int(args.require_complete and covered != len(samples))


if __name__ == "__main__":
    raise SystemExit(main())
