# The wrestler model: skills, experience and traits

Asked for by the owner on 24 Dec 2026, against MyGM: wrestlers should feel like themselves, ability
is not experience, one charisma number is not enough, and skills are shown as stars.

## What there is

| | Out of | Where it comes from |
|---|---|---|
| Ring skill | 5 stars | `RingSkills`, weighted to their own style |
| Ring presence | 5 stars | `Charisma` plus `PresenceEdge`; the match reads this |
| Talking | 5 stars | `Promo.Delivery` and `Promo.Improvisation` |
| Acting | 5 stars | `Promo.SetPiece` and `Promo.Physicality` |
| Six styles | 5 stars each | `RingSkills`; four stars in two or more is a hybrid |
| Experience | 100 | Years in the ring: 25 at three, 50 at eight, 75 at fifteen |
| Traits | any number | `Wrestler.Traits`, plus those their style stars unlock |

The stars are read from the ratings underneath, not stored beside them, so a screen cannot
disagree with the engine. Half stars are shown; the decimals never are.

## Traits

Names, wording, opposites and every effect are in `Engine/Traits.cs`. Twenty-three pairs of
opposites, three natural alignments (one at most), three ways of being funny (any mix, or
Humourless), five with no opposite, and twelve unlocked by four or five stars in a style.

- **A trait mostly asks for something.** The right night, opponent, story or rules. What somebody is
  always good at is already in their ratings.
- **In points out of 100, where 20 is a star.** Both wrestlers' points are added, and capped at three
  quarters of a star either way. Bigger sides are averaged.
- **Help fades near perfect** (`Traits.Worth`). At full value, 0.86% of the whole booking space reached
  five stars, and `NoCombination_ProducesADegenerateResult` allows 0.5%.
- **The builder and the engine read the same function** (`Traits.Night`), so the warning before a
  match is what the match does.
- **Measured:** a random television match between two of the 124 gains 3.4 points, a sixth of a star,
  with a middle 90% of −1.5 to +9. `AnOrdinaryMatch_IsBarelyMovedByWhoeverIsInIt` holds that.
- **Real people** carry how they perform. Reckless, Phones It In, Troublemaker, Politician, Hired Gun,
  High Maintenance, Injury Prone, Forgettable and Yesterday's News are for generated wrestlers only,
  because on a real person they are claims about conduct or health. A test holds the line.
- **The owner's reads** set Rhea Ripley (acts better than she speaks), LA Knight, Gunther, Cody Rhodes
  and Darby Allin (presence against talking). The other assignments are Claude's first pass.

## Match styles and gimmick matches

- **Fit** (`Engine/MatchFit.cs`). Every kind of match gets points for the people in it: what
  the crowd came for plus what their traits do in it. Zero neither helps nor hurts. *The player saw this as one to
  five stars until the owner said no (24 Dec 2026): you should not know how good a match will be before
  it happens. The builder now gives the reason in words, and only rival bookers read the points.* Over 100
  random real pairs the fit and the engine agree at r = 0.86, and booking the suggested kind gives up
  1.0 point out of 100 where a random one gives up 6.1.
- **Four more gimmick matches** (`Engine/StipulationRules.cs`):

| | How it is won | Suits | Rivalry level | Hurt more often |
|---|---|---|---|---|
| Submission | a tap-out only | technicians, grapplers | 3 | no |
| Tables | through a table | powerhouses, brawlers | 3 | ×1.6 |
| Ladder | climb and take it | high flyers | 5, or 3 for a title | ×1.9 |
| Iron Man | most falls, one against one, 20 minutes or more | grapplers, Ring Generals | 5, or 3 for a title | ×1.1 |

- The older ones now hurt people too: cage ×1.3, last man standing ×1.4, no DQ and I Quit ×1.2.
- Submission and iron man matches are contests, not fights, so Old School, Delicate and Plays It Safe
  do not mind them, and Hard as Nails, Fearless and the brawling traits get nothing from them.
- An iron man match reports a score. Its falls are not separate beats.

## What moved

- `Promos.Centring` 0.298 → 0.254, re-measured.
- A rival's forecast adds trait points; without them it was 7.6 points under on the global company.
- A global company now pays more than twice the asking price to keep its top star, so the test of
  outbidding one offers four times.

## Not built

- (The ten-level rivalries that were listed here are built: see [rivalries](rivalries.md).)
- Traits are fixed. Nobody gains or loses one over a career, except those from style stars.
- Traits do nothing in a battle royal, and only the injury ones count on a house-show loop.
- Contract traits move what somebody asks for. There is no morale, so nobody sulks.
- The old free-text `GimmickTraits` still belong to the character and work as before.
