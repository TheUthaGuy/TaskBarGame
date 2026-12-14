# Weather, pets and pests: balance

December 2026. The numbers come from [`tools/balance/pets_weather_pests.py`](../../tools/balance/pets_weather_pests.py),
which copies the rules from TaskBarGame.Core. "Early" is the first few hours (a 12-crop row, little
Farming or Fishing Speed), "Mid" is about 15 hours in (18 crops, +25% Farming Speed, 80 Fishing Speed)
and "Late" is 40 hours or more (24 crops, +45% Farming Speed, 200 Fishing Speed).

## Before and after

Before this change there was no weather, no pets and no pests, so every number below is new. On average
over time the game gets a little stronger: the weather adds about +7.6 Harvest Fortune, +1.3% Farming
Speed and +5.4 Fishing Speed, and pests take back about 2 Harvest Fortune. A pet at level 30 adds between
+15 and +40 Harvest Fortune, or +15 to +30 Fishing Speed. Next to a late game's 400 or so Harvest Fortune
that's about a 10% to 15% boost, spread over many hours of finding and leveling pets, so none of the
existing milestones in the skill pace review move by much.

## Weather

| Weather | Share of the time | About once every |
| --- | --- | --- |
| Clear | 45.0% | 0.6 hours |
| Rain | 28.1% | 0.9 hours |
| Windy | 12.9% | 1.5 hours |
| Fog | 8.6% | 2.2 hours |
| Thunderstorm | 4.2% | 3.2 hours |
| Rainbow | 1.1% | 7.4 hours |

Average over time: +7.6 Harvest Fortune, +1.3% Farming Speed, +1.3% Farming XP, +5.4 Fishing Speed, +0.26% Treasure Chance; pests 1.43x, luck 1.02x

## Pests

| Stage | Pests an hour | Pests on the field on average | Harvest Fortune lost on average | Share of crops blocked |
| --- | --- | --- | --- | --- |
| Early (first hours) | 5.6 | 0.10 | 1.5 of 60 | 0.8% |
| Mid (about 15 hours) | 7.0 | 0.13 | 1.9 of 200 | 0.7% |
| Late (40+ hours) | 8.3 | 0.15 | 2.2 of 400 | 0.6% |

## Hours to a pet (on average, farming or fishing the whole time)

| Pet | Early (first hours) | Mid (about 15 hours) | Late (40+ hours) |
| --- | --- | --- | --- |
| Field Mouse (common) | 1.5 | 1.2 | 1.0 |
| Rabbit (uncommon, carrots) | 2.5 | 2.0 | 1.7 |
| Bee (rare, pumpkin/melon) | 3.7 | 3.0 | 2.5 |
| Hedgehog (rare, pests) | 10.8 | 8.7 | 7.3 |
| Golden Hen (epic) | 18.7 | 15.0 | 12.6 |
| Harvest Owl (legendary) | 49.7 | 40.0 | 33.7 |
| Frog (common, Willow Lake) | 1.1 | 0.7 | 0.5 |
| Duck (uncommon) | 3.0 | 2.0 | 1.4 |
| Hermit Crab (rare, Cove) | 5.5 | 3.7 | 2.7 |
| Otter (rare, rain only) | 7.9 | 5.3 | 3.8 |
| Pelican (epic) | 22.1 | 15.0 | 10.8 |
| Storm Petrel (legendary, storms only) | 70.3 | 47.5 | 34.3 |

## Hours for a pet that's out to reach level 30

| Stage | Common farming pet | Legendary farming pet | Common fishing pet | Legendary fishing pet |
| --- | --- | --- | --- | --- |
| Early (first hours) | 32.4 | 129.7 | 38.1 | 152.3 |
| Mid (about 15 hours) | 6.5 | 26.0 | 8.2 | 32.8 |
| Late (40+ hours) | 2.2 | 8.8 | 2.3 | 9.4 |

## What the numbers show

- **The first pets come quickly.** A Field Mouse takes about an hour and a half of farming and a Frog about
  an hour of fishing, so every player gets a pet in their first session.
- **Each rarity is a step further away.** Uncommon pets take 2 to 3 hours, rare ones 3 to 11, epic ones 11
  to 22, and the legendary Harvest Owl and Storm Petrel about 35 to 70 hours: around when Farming and
  Fishing reach level 50.
- **Weather pets make the weather matter.** The Otter only drops in the rain and the Storm Petrel only in
  thunderstorms, so a storm is worth switching to fishing for.
- **Pests are a small cost.** On average a pest is on the field about a tenth of the time, costing about
  2 Harvest Fortune and blocking under 1% of crops. Clicking them is worth it for the loot, not to avoid a
  big loss.
- **Rarer pets level slower.** A legendary pet needs four times the XP of a common one, so it still has
  about 9 hours of leveling left once it drops in the late game.
