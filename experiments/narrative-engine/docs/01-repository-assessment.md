# Repository assessment

What the game has now, and what a narrative engine would meet if it were ever brought in.

| In the game | What it does | Compared with this experiment |
| --- | --- | --- |
| `Feud`, `FeudBook` | Heat between camps, ten levels, freshness, themes, history tags | One number shared by both sides. Cannot say that one person has moved on and the other has not |
| `SegmentActionType.Betrayal` | The booker picks "betrayal" as an action | Here betrayal is a conclusion about an ordinary act |
| `Turns` | Forecasts a face or heel turn, with reasons | Closest in spirit. Gives reasons already |
| `StoryBooker`, `BookingSuggestions` | Suggest who should meet, from rivalry heat | Work from heat. No motive on either side |
| `AudienceModel`, `CrowdReading` | Fan groups, and what the crowd made of it | Much richer than the crowd here. This one should be used, not replaced |
| `Wrestler` | The performer and the character in one | The engine needs them apart: a real injury must not be a story event |
| `StableSeed` | Repeatable randomness | Reusable as it is |
| Saves | About 3.3 MB after six weeks, with an 8 MB import limit | A world of 500 adds about 3 MB. This is a real constraint |

**Missing altogether:** one-way relationships, goals, factions, who knows what, promises, and a log of events.

## Conflicts to settle before any integration

1. A feud is symmetric and keyed by real name. Two people here can feel differently about each other.
2. Any match can start a rivalry in the game. Here an ordinary match deliberately starts nothing.
3. The database is real people. Motives, grudges and secrets would have to belong to characters, and be written or approved by the player, never guessed from the real person.
4. Two systems would both be suggesting things to the player. One would have to go.

## Boundaries kept

A separate branch and folder, separate projects, no reference in either direction, and no production file changed.
