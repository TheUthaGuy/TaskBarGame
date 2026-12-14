"""
Balance numbers for weather, pets and pests (December 2026).

Works out, from the numbers in TaskBarGame.Core (copied below), how much the weather adds on
average, what pests cost, and how long each pet takes to drop at an early, mid and late stage of
the game. Run: python3 tools/balance/pets_weather_pests.py
"""

# Weather: (name, weight, min minutes, max minutes, fortune, speed%, xp%, fishing speed, treasure%, pests x, luck x)
WEATHER = [
    ("Clear",        40, 10, 20,  0,  0,  0,  0, 0, 1.0, 1),
    ("Rain",         25, 10, 20, 20,  0,  0, 15, 0, 2.0, 1),
    ("Windy",        15,  8, 15,  0, 10,  0,  0, 1, 1.5, 1),
    ("Fog",          10,  8, 15,  0,  0, 15,  5, 0, 1.0, 1),
    ("Thunderstorm",  7,  6, 10, 40,  0,  0, 10, 3, 3.0, 1),
    ("Rainbow",       3,  5,  5, 25,  0,  0, 25, 0, 1.0, 3),
]
total = sum(w * (lo + hi) for _, w, lo, hi, *_ in WEATHER)
share = {name: w * (lo + hi) / total for name, w, lo, hi, *_ in WEATHER}

def avg(index):
    return sum(share[row[0]] * row[index] for row in WEATHER)

print("## Weather\n")
print("| Weather | Share of the time | About once every |")
print("| --- | --- | --- |")
for name, w, lo, hi, *_ in WEATHER:
    # spells per hour = share / average spell length
    per_hour = share[name] / ((lo + hi) / 2 / 60)
    print(f"| {name} | {share[name]*100:.1f}% | {1/per_hour:.1f} hours |")
print()
print(f"Average over time: +{avg(4):.1f} Harvest Fortune, +{avg(5):.1f}% Farming Speed, +{avg(6):.1f}% Farming XP, "
      f"+{avg(7):.1f} Fishing Speed, +{avg(8):.2f}% Treasure Chance; pests {avg(9):.2f}x, luck {avg(10):.2f}x\n")

# The farmer: crops broken a second at a field length and Farming Speed.
def breaks_per_second(length, speed_pct, regrow=2.0):
    lap = (length + 1) / (2.5 * (1 + speed_pct / 100)) + 0.6
    return length / max(lap, regrow)

def catches_per_hour(fishing_speed):
    return 3600 / (12 / (1 + fishing_speed / 100) + 0.6 + 0.9 + 0.7 + 0.5)

STAGES = [
    # name, field length, Farming Speed %, typical Fortune, Fishing Speed, farming XP per break, fishing XP per catch
    ("Early (first hours)", 12, 5, 60, 5, 1.0, 26),
    ("Mid (about 15 hours)", 18, 25, 200, 80, 4.0, 80),
    ("Late (40+ hours)", 24, 45, 400, 200, 10.0, 200),
]

PEST_ONE_IN = 2000
PEST_PENALTY = 15
PEST_LIFETIME = 60 + 5  # the farmer squashes it on the first pass after a minute

print("## Pests\n")
print("| Stage | Pests an hour | Pests on the field on average | Harvest Fortune lost on average | Share of crops blocked |")
print("| --- | --- | --- | --- | --- |")
for name, length, speed, fortune, *_ in STAGES:
    bps = breaks_per_second(length, speed + avg(5))
    per_hour = bps * 3600 * avg(9) / PEST_ONE_IN
    on_field = per_hour / 3600 * PEST_LIFETIME
    print(f"| {name} | {per_hour:.1f} | {on_field:.2f} | {on_field * PEST_PENALTY:.1f} of {fortune} | {on_field / length * 100:.1f}% |")
print()

# Pets: (name, source, one in, share of the work it can drop from)
#   source: crops, pests, catches. "share" covers crop-only pets (if you farm that crop), lake-only
#   pets (if you fish that lake) and weather-only pets (the share of the time it's that weather).
luck = avg(10)
PETS = [
    ("Field Mouse (common)",    "crops",   12_000,  1),
    ("Rabbit (uncommon, carrots)", "crops", 20_000, 1),
    ("Bee (rare, pumpkin/melon)", "crops", 30_000, 1),
    ("Hedgehog (rare, pests)",  "pests",       60,  1),
    ("Golden Hen (epic)",       "crops",  150_000,  1),
    ("Harvest Owl (legendary)", "crops",  400_000,  1),
    ("Frog (common, Willow Lake)", "catches", 300, 1),
    ("Duck (uncommon)",         "catches",    800,  1),
    ("Hermit Crab (rare, Cove)", "catches", 1_500,  1),
    ("Otter (rare, rain only)", "catches",    600,  share["Rain"]),
    ("Pelican (epic)",          "catches",  6_000,  1),
    ("Storm Petrel (legendary, storms only)", "catches", 800, share["Thunderstorm"]),
]

print("## Hours to a pet (on average, farming or fishing the whole time)\n")
print("| Pet | " + " | ".join(s[0] for s in STAGES) + " |")
print("| --- |" + " --- |" * len(STAGES))
for pet, source, one_in, part in PETS:
    cells = []
    for name, length, speed, fortune, fspeed, *_ in STAGES:
        if source == "catches":
            per_hour = catches_per_hour(fspeed + avg(7)) * part * luck / one_in
        elif source == "pests":
            per_hour = breaks_per_second(length, speed) * 3600 * avg(9) / PEST_ONE_IN / one_in
        else:
            per_hour = breaks_per_second(length, speed + avg(5)) * 3600 * luck / one_in
        cells.append(f"{1 / per_hour:.1f}")
    print(f"| {pet} | " + " | ".join(cells) + " |")
print()

# Pet levels: 300 x (level - 1)^2 XP, x1 (common) to x4 (legendary); the pet earns the skill XP
# you earn while it's out.
max_xp = 300 * 29 ** 2
print("## Hours for a pet that's out to reach level 30\n")
print("| Stage | Common farming pet | Legendary farming pet | Common fishing pet | Legendary fishing pet |")
print("| --- | --- | --- | --- | --- |")
for name, length, speed, fortune, fspeed, fxp, cxp in STAGES:
    farm = breaks_per_second(length, speed) * 3600 * fxp
    fish = catches_per_hour(fspeed) * cxp
    print(f"| {name} | {max_xp / farm:.1f} | {4 * max_xp / farm:.1f} | {max_xp / fish:.1f} | {4 * max_xp / fish:.1f} |")
