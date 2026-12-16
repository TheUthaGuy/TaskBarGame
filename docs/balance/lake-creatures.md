# Fishing pace: lake creatures, prize fish, rod parts and hotspots

December 2026.

Lake creatures add Fishing XP on top of fish, so they make Fishing levels come sooner. I measured how much by fishing non-stop at Willow Lake with the real rules in TaskBarGame.Core: clear weather, no bait, the best rod for the Fishing level (Angler's at 10, Lakewarden at 15, Stormcatcher at 20, Tidecaller at 24) and fishing armour as it unlocks (Oilskin at 5, Mariner at 12, Deepwater at 22). The run without creatures counts the same catches but leaves out the creatures' XP and their fight time.

| Fishing level | Without creatures | With creatures |
| --- | --- | --- |
| 10 | 1.2 h | 1.1 h |
| 20 | 5.5 h | 4.5 h |
| 30 | 13.1 h | 10.7 h |
| 40 | 26.7 h | 21.1 h |
| 50 | 47.5 h | 38.3 h |

Prize fish (Fine, Prize and Record grades, and the trophy wall's Fishing Speed) were added after this, measured the same way:

| Fishing level | Neither | Prize fish only | Both |
| --- | --- | --- | --- |
| 10 | 1.2 h | 1.1 h | 1.0 h |
| 20 | 5.5 h | 4.8 h | 4.3 h |
| 30 | 13.1 h | 11.4 h | 9.9 h |
| 40 | 26.7 h | 23.8 h | 20.0 h |
| 50 | 47.5 h | 41.7 h | 35.2 h |

So Fishing 50 now comes at about 35 hours, next to Farming 50 (about 34) and Garden 17 (about 39). Their XP multipliers (1.5x, 3x, 8x) are smaller than their coin bonuses (2x, 5x, 15x the fish's price) for this reason: at 2x, 5x and 15x XP, Fishing 50 came at about 33 hours.

With the creature XP first tried (twice what's in the game now), level 50 came at about 30 hours, well before Farming 50 (about 34 hours) and Garden 17 (about 39 hours). Halving it puts Fishing 50 at about 38 hours, in line with the farming milestones from the [skill progression review](skill-progression-review.md).

Creature Chance is 4% from Fishing 5, plus 1% to 4% from the rod, 5% from Rumble Bait, 2% in fog and 3% in a thunderstorm. With a Tidecaller Rod and Rumble Bait that's 13% of catches (16% in a storm). A fight takes 3.5 seconds, so creatures also slow the catch rate a little: at 13% they add about 0.5 seconds to each catch on average.

## Rod parts and hotspots (second round)

Rod parts and hotspots add Fishing Speed and Creature Chance on top, which made Fishing 50 come at about 28 to 30 hours in the same simulation (crafting each part as soon as its Fishing level allows, and fishing through every hotspot). To keep it next to Farming 50, I lowered the base Creature Chance from 4% to 3%, cut creature XP by about 30% (Bog Lurker 150, Driftmaw 3,500), and lowered the prize fish XP multipliers to 1.25x, 2x and 5x. The coin bonuses didn't change.

| Fishing level | Without creature XP | Everything |
| --- | --- | --- |
| 10 | 1.0 h | 1.0 h |
| 20 | 4.6 h | 4.0 h |
| 30 | 10.9 h | 9.6 h |
| 40 | 21.6 h | 19.1 h |
| 50 | 38.1 h | 33.9 h |

The tables above this section are from before these changes.
