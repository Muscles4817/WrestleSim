# Rivalries

Ten levels, how much life is left, what it is about, who is on top, and what fans want next.
Owner's design notes, 24 Dec 2026: three levels make every rivalry play the same; a rivalry that
goes stale at 5 should be worth ending; a 10 should be rare and worth looking back on.

```csharp
class Rivalry                 // Feud + Feud.Rivalry.cs, rules in Engine/Rivalries.cs
{
    List<Side>    Sides;      // two people, two teams, or three and more sides
    int           Level;      // 1-10, from the heat underneath
    double        Freshness;  // 0-100
    Theme         Theme;      // Grudge, Title, Respect, Betrayal, PowerStruggle
    int           UpperHand;  // -5 to +5
    double        Chemistry;  // 1-5, hidden until they have shared three matches or promos
    Demand?       FansWant;   // from level 4
    List<Moment>  Moments;    // some are major
    List<Record>  Past;       // finished runs, for the record book
}
```

## The rules

- **Levels** start at heat 5, 10, 15, 22, 30, 40, 50, 65, 82 and 100. The older stages sit on
  them: cold 1–2, building 3–4, hot 5–6, nuclear 7 and up.
- **Growing.** Heat × theme fit (1.3 feeds, 0.6 cheapens) × repetition (1, 0.75, 0.5, 0.3 over the
  last four developments) × freshness × chemistry × level step × attention.
- **What the next level needs:**
  - 4: at least one match and one promo or attack
  - 6: two of each
  - 7: a major moment
  - 8: two, and a pair who click (or a 4¼-star match to prove it)
  - 9: three, a 4-star match, and a pair who really click (or 4½ stars)
  - 10: four, a 4½-star match, and a pair made for each other (or 4¾ stars)
- **Major moments:** a betrayal, a title change, an injury, a 4½-star match, a gimmick match on a
  premium event, turning the tables from three behind, or giving fans what they want at level 6+.
- **Freshness** falls 0.6 a day plus 0.06 a level while the rivalry is being shown. Matches use some
  up; new kinds of promo, betrayals and title changes put some back. At 10 or less the level falls.
- **Gimmick matches have to suit it.** Growth ×1.3 when they do: cage, tables, no DQ, last man
  standing and I Quit for a grudge or a betrayal; ladder and iron man for a title; iron man and
  submission for respect; cage and no DQ for a power struggle. A violent one cheapens respect (×0.6).
  Fans ask for one that suits, by name.
- **What fans want:** a first match, a rematch, an answer, revenge, a title shot, a gimmick match or
  the final match. Delivering is worth half a level and 20 freshness. While they wait it grows 15%
  faster; after three weeks it wears out 75% faster.
- **Attention.** Each other live rivalry divides growth: 1, 0.8, 0.67, 0.57.
- **Ending.** Any show. The match pays by level and freshness (a fresh 5 beats a stale 7). The
  lasting reward pays in full on a premium event and 40% on a weekly show.
  A clean win makes the winner, a stolen win gives the loser the sympathy, a handshake lifts both
  and suits respect. Dropping one is free when stale, and costs trust when fans were following it.
- **Loser leaves** (career only). The final match can be for the right to stay. The loser cannot be
  booked for eight weeks, is still paid, is not forgotten while gone, and comes back to +2.5
  popularity (damped as usual). The winner gets 1.25 of the lasting reward and the finish is worth
  10% more. Below level 6 nobody believes it, and the finish is worth 10% less.
- **Again.** After six months, old rivals who reached 6 get a head start. Sooner, it starts at 60
  freshness and costs trust.
- **Respect** promises a contest, not a fight, so an even match suits it.
- **A betrayal cannot be picked as a theme, only booked.** In a career a level cannot be declared
  either. Exhibition still lets you set one up.

## Measured

One thing a week between two of the top 70, a match every fourth week, 20 weeks, nothing else on
their minds. `MostRivalriesStopInTheMiddle_AndATenIsRare` keeps a smaller version of this.

| Booked how (300 pairs) | 5 or less | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|
| At random | 30 | 167 | 91 | 12 | 0 | 0 |
| Giving fans what they want | 0 | 1 | 112 | 148 | 36 | 3 |

The same confrontation every week stopped at 3 for all 80 pairs tried. Before this, 59 of 59 pairs
reached the top stage on one confrontation a week.

## Bookers

`Engine/StoryBooker.cs`, shared by the rivals and the player's suggested card.

- Two rivalries move on a weekly show, four on a premium event, one on a house show, biggest first.
- On weekly shows: a promo or an attack that suits the theme and was not just done, or the match when
  fans ask for a first match, a rematch or revenge. Title shots, gimmick matches and final matches wait
  for the premium event.
- A rivalry ends on a premium event from level 5, when fans ask or freshness is under 45. Anything at
  level 3 or more ends once freshness is under 20.
- A gimmick match is used when it suits, is earned, and has not been run in the last three months.
- Nine months of a national world: rivals' finished rivalries peaked at 3 to 10, mostly 3 to 5, with one 10
  and one 9 between the two television companies.

## Not built

- Rival promotions never book loser leaves, and never choose a rivalry's theme. A promotion's
  monthly forecast does not know which rivalries will be running, so it does not plan signings
  around them.
- The upper hand and demands for revenge are for two sides. Three-sided rivalries have the rest.
- The old console app shows the older stage names.
- Old saves load with every rivalry at 7 or below, because heat had no ceiling before.
