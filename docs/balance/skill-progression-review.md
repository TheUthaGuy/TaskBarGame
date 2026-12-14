# Skill progression pace review

December 2026. First measured on the `fishing-update` branch.

## What changed

Suggestions 1 to 4 below are now in the game:

- Garden XP per crop broken is 1 for Wheat to Melon, 2 for Cocoa Beans to Mushroom, and 3 for Moonbloom, Wild Rose and Nether Wart.
- Collections top out at 500,000 Wheat (2,500,000 Melon) instead of 2,000,000 (10,000,000).
- The Verdant set bonus also gives +5% Farming Speed.
- From Farming 30, each Farming level also gives +1% Farming Speed (+21% at 50).

Simulated the same way (`python3 tools/balance/farming_sim.py` prints both columns):

| Milestone | Before | Now |
| --- | --- | --- |
| Garden 10 | 11.9 h | 8.9 h |
| Garden 14, field 24 | 38.4 h | 24.6 h |
| Garden 15 | 48.7 h | 29.8 h |
| Verdant set | 49.8 h | 30.7 h |
| Farming 50 | 40.3 h | 33.7 h |
| Garden 16 | 62.0 h | 34.0 h |
| Garden 17, all gear | 78.8 h | 39.3 h |
| One collection maxed (endgame gear) | 35.7 h | about 7.5 h |

Nothing in the first 8 hours moves. The late game is about twice as fast, and Garden 17 now comes about 5 hours after Farming 50 instead of 38. Saves carry over: collections keep their counts, so players with big collections jump to their new tiers (and their Fortune) the next time they break that crop. Suggestion 5 (a late coin sink) is still open.

The rest of this page is the review as first written, with the numbers from before the change.

## Summary

I simulated non-stop farming on the fishing-update branch, the same way the fishing rebalance was measured (fishing now reaches level 50 in about 53 hours and finishes its gear in about 16). Farming is in a good place: level 50 takes about 40 hours. The Garden level is the outlier. Garden 17 takes about 79 hours, twice as long as Farming 50. Nether Wart's tool and the Verdant boots wait on it, so all farming gear is also finished only at about 79 hours. Crop collections take about 36 hours each to max even with endgame gear (about 430 hours for all twelve), and coins stop mattering after the first hour.

## How the simulation works

The sim ([`tools/balance/farming_sim.py`](../../tools/balance/farming_sim.py)) is a Python port of the rules in TaskBarGame.Core. It covers the farmer's lap time and break rate, Harvest Fortune from every source, Farming and Garden XP, collection tiers, field expansions, tools, armour and talismans. Rare finds are counted at their median break, and visitors are served as soon as they arrive. The player always works towards whichever unfinished upgrade is quickest to finish, crafts as soon as possible, buys field expansions when they can, and sells anything not needed for an upgrade.

Left out: clicking crops by hand, the Composter and its upgrades, Visitor Shop boosts, the Bazaar, and offline time. All of those would make things a little faster, so treat the hours as an upper bound for someone who leaves the game open. If 12 hours a day are counted offline at half speed, one hour in the table is roughly one fourteenth of a day.

## Milestone times today

| Milestone | Hours of play | Hours since the last row |
| --- | --- | --- |
| Garden 2, field 12 | 0.1 | |
| Straw armour set | 0.3 | 0.2 |
| Garden 4, all Charms | 0.6 | 0.3 |
| Farming 10 | 1.2 | 0.6 |
| Garden 6, Harvester set | 2.3 | 1.1 |
| Farming 20 | 4.9 | 2.6 |
| Garden 8, all Rings | 5.7 | 0.8 |
| Farming 30 | 11.8 | 6.1 |
| Garden 10 | 11.9 | 0.1 |
| Garden 11, field 20 | 16.6 | 4.7 |
| Garden 12 | 22.6 | 6.0 |
| Farming 40 | 25.7 | 3.1 |
| Garden 13 | 29.9 | 4.2 |
| All Relics | 30.7 | 0.8 |
| Garden 14, field 24 | 38.4 | 7.7 |
| Farming 50 | 40.3 | 1.9 |
| Garden 15 (Moonbloom) | 48.7 | 8.4 |
| Verdant set | 49.8 | 1.1 |
| Garden 16 (Wild Rose) | 62.0 | 12.2 |
| Garden 17 (Nether Wart), all gear | 78.8 | 16.8 |

Farming levels take 1.2, 3.7, 6.9, 13.9 and 14.6 hours per block of ten. Garden levels 2 to 10 take 12 hours in all, but each of the last three takes 10 to 17 hours.

Collections, with endgame gear and one crop farmed the whole time (every crop takes the same time by design):

| Tier | 5 | 6 | 7 | 8 | 9 | 10 |
| --- | --- | --- | --- | --- | --- | --- |
| Hours from zero | 0.5 | 1.4 | 3.6 | 9.0 | 17.9 | 35.7 |

## What the numbers show

**Garden XP ignores everything you upgrade.** About 87% of Garden XP is the flat 1 XP per crop broken, which is the same for Wheat as for Nether Wart. No gear raises it except Farming Speed. Collection tiers give only about 1.5% of it (13,000 of 900,000), and visitors about 12%. So the Garden level is mostly a wall clock: about 900,000 breaks at roughly 3 a second.

**Garden gates the end of farming.** Once Garden 17 arrives, Nether Wart's Wart Cutter needs only about 9 minutes of farming, and the Verdant boots wait on Garden 15. The last 30 hours of the farming game are spent waiting for Garden levels.

**Farming levels never unlock anything.** Each level gives +4 Harvest Fortune and coins. The fishing rebalance added something new at least every other level, but Farming 30 to 50 is 28 hours with no new unlocks.

**Collections are a very long tail with a small reward.** A maxed collection takes about 36 hours and gives +20 Harvest Fortune for one crop. Fishing collections were cut from 10,000 to 2,500 for the same reason.

**Coins stop mattering after the first hour.** Over the whole run, the player waited on coins for an upgrade for only 36 minutes, all in the first hour, and ended with about 130 million coins. The most expensive farming purchase is the 400,000-coin field expansion.

**The Verdant set loses speed.** Only the best full set counts, and Verdant (+25 Fortune, +10% XP) has no speed. Swapping from Harvester (+15 Fortune, +5% Speed) to Verdant makes the farmer slower and slows Garden XP a little.

## Suggested changes

1. **Garden XP per break by crop:** 1 plus the crop's Farming XP divided by 4, rounded down. That is 1 for Wheat to Melon, 2 for Cocoa to Mushroom, and 3 for Moonbloom, Wild Rose and Nether Wart. Planting newer crops then speeds up the Garden level.
2. **Collections top out at 500,000 for Wheat** (other crops scaled as now): 200, 1,000, 3,000, 8,000, 20,000, 50,000, 100,000, 200,000, 350,000, 500,000. A maxed collection then takes about 9 hours with endgame gear instead of 36.
3. **Give Verdant +5% Farming Speed**, so the best set is never a step down.
4. **Farming level perks**, like fishing's Double Catch from level 25. For example, +1% Farming Speed per level from Farming 30, or a crop-specific perk every 5 levels.
5. **A late coin sink.** For example, raise the costs of Relics, Verdant armour and Masterwork tools into the millions, or sell Composter and visitor items for coins. This is a design question rather than a pacing fix.

Changes 1 and 2 together, simulated the same way:

| Milestone | Today | With changes 1 and 2 |
| --- | --- | --- |
| Garden 10 | 11.9 h | 8.9 h |
| Garden 14 | 38.4 h | 25.1 h |
| Farming 50 | 40.3 h | 35.2 h |
| Garden 15 | 48.7 h | 30.7 h |
| Verdant set | 49.8 h | 31.8 h |
| Garden 16 | 62.0 h | 35.5 h |
| Garden 17, all gear | 78.8 h | 41.6 h |
| One collection maxed (endgame gear) | 35.7 h | 8.9 h |

With both changes, Garden 17 and Farming 50 land within about 6 hours of each other. The whole farming game then takes a little less than fishing's 53 hours to level 50. Other options I tried: flattening the top of the Garden table to 500k, 600k and 720k brings Garden 17 to 64 hours, and raising collection tier XP from 50 to 500 per tier brings it to 69 hours.
