# Characters — a plan to talk through

**Status: a draft for the planning session. Nothing here is built. Only the items marked
"decided" are settled.** This plan treats the gimmick as a whole system, designed once, instead of
adding fields one at a time.

## 0. Why this document exists

The owner's complaint (16 Nov 2026) is that gimmicks feel flat, and that the roster feels
**interchangeable**. Doc 19 opens with the thesis this game is meant to rest on: *"Wrestling sells
characters. Matches are where characters pay off."* The game currently works the other way round.
It sells matches, and a character is a fixed modifier on how much somebody draws. Two wrestlers
with the same numbers are the same wrestler, whatever their gimmick says.

What the code does today, checked against the source on 16–17 Nov 2026:

| `Gimmick` field | Read by | Effect |
|---|---|---|
| `NaturalAlignment` | `PerformerProfile` | Sets what the booker intends the crowd to do: cheer or boo. The crowd's opinion can override it. |
| `AppealRatings` | `PerformerProfile`, `AudienceModel` | How much each fan group cares about the wrestler. Feeds their connection with the crowd and how fast each group tires of them. |
| `Durability` | `AudienceModel.Rate` | How fast the act goes stale: short-term ×1.3, long-term ×0.7. |
| `Name` | `AudienceModel` | A new name counts as a new act and resets how samey the crowd finds them. |
| `Type` | Talent screen label | **Nothing in the engine.** |
| `Tone` | — | **Never read.** |
| `PopularityModifier` | — | **Never read.** Set on all 124 entries. |
| `Freshness` | — | **Never read.** (Every other `Freshness` in the code belongs to stipulations.) |
| `GimmickTraits` | — | **Never read.** |
| `PersonaDescriptor` | Profile text, search | Flavour only. |
| Appeal to Online, International, Families, Kids | — | About 40 entries have these ratings. `AudienceModel.Mix` never puts those groups in a crowd. |

What the booker cannot do:

- **Turn anybody.** Nothing writes `NaturalAlignment` after load. `SegmentFactory.CreateBetrayal`
  exists and moves heat, but the betrayer stays the alignment they were.
- **Repackage anybody.** `Wrestler.ChangeGimmick` is never called, and it is broken: it adds the
  *new* gimmick to `PreviousGimmicks` and never makes it the current one. `ChangeName` is called
  only from a test.

How promos work (`SegmentSimulator`):

- Quality is base impact + average charisma × 0.5, times a location factor. Gimmick, tone, type
  and the performer's mic ability do not enter it. Charisma is the only input that belongs to the
  person.
- **Unscripted gets a flat ×1.15 for everybody.** A scripted segment can never botch (it carries
  zero risk). An unscripted one botches 10% of the time below 70 psychology and 2% at 70 or above.
  So the rule picks the winning form, not the people involved. That is the "forcing outcomes"
  the owner objected to, and it is in the code as well as in doc 19.

## 0A. Decided in the planning session

**16–17 Nov — what the work is for.**

- **The main problem is that wrestlers feel interchangeable.** Different characters must play
  differently: they want different booking, are hurt by different booking, and talk differently.
  That comes first. The booker's character actions (turns, repackages) come second, but they are
  in scope.
- **The booked alignment is the player's decision.** The engine never flips it on its own. The
  crowd's actual reaction is computed and *shown*, and the gap between the two is information the
  player can act on.
- **There are two kinds of staleness, and they stay separate.** *Act sameness* (exists in
  `AudienceModel`, measured in weeks) is how samey this wrestler's recent booking has been.
  *Character freshness* (new, measured in months) is how worn the character itself is. Different
  things cause each, and different things restore each.
- **Promos go deep, and neither form wins by rule.** Scripted promos can be superb: consistent,
  well structured stories, given good writers and performers who can deliver written material.
  Improvised promos can be superb too, given performers who can work without a script and the
  right chemistry. **Both can be awful.** What decides it is who is involved: the writers' quality
  and each performer's skill at *that* kind of promo, in *that* register. Mic skill is not one
  number, and it is not "good at scripted" versus "good at improv":
  - some people are bad at promos, full stop;
  - some are worse at one form than the other;
  - some are good at improvised comedy but need a script when the moment is serious.

  This **corrects doc 19's "Sim implications"**, which said scripting everything should give
  "consistent mid-range results". The correction is made inline there.
- **Rivals turn and repackage their wrestlers too, when it makes sense to.** One set of
  consequences (#102): a rival's turn is judged by the same model as the player's.

**17 Nov — the open questions, answered.**

- **Promos have more than two axes.** The first draft's 2×2 is replaced by Part 3's three axes:
  form, staging (seated, roaming, set piece, physical) and register (menacing, angry, emotional,
  fearful, funny and more). The booker sets them per segment.
- **The writers start as a creative team rated 1–10, upgraded with money,** like a coach in a
  football management career mode. Named writers come later.
- **Form is chosen per segment**, pre-filled from a standing note on each wrestler.
- **`PopularityModifier` is deleted.**
- **A turn can be a single segment or the payoff of a build-up.** The wrestler does things
  associated with the other alignment over weeks, building anticipation, and then turns
  (Part 5).
- **Fit and promo skill are shown in words that sharpen with time.**
- **Changing a real wrestler's character is allowed. Only renaming them sits behind a toggle**
  (Part 6).

**17 Nov — the last three.**

- **The register list stands**, more or less. It can grow when a gap shows up.
- **Real wrestlers can always be turned.** The toggle covers **names only**, because some players
  will not want a real person's name changed.
- **Any promotion can buy its creative team up to 10.** Tier sets where it starts, not where it
  can end up. The 1–10 team is explicitly a **stopgap** for a writers' room (§3.3), where
  writers have their own strengths and weaknesses. Buying the most expensive team is not the
  answer there; combining writers is.

## 1. What a character is

The gimmick has three layers. Each layer does a different job, and changing each one costs
something different.

| Layer | Holds | Changed by |
|---|---|---|
| **Core** | Type, tone (register), the traits | Repackage |
| **Stance** | Booked alignment | Turn |
| **Presentation** | Name, entrance and music, descriptor | Repackage, or evolution (presentation only) |

On top of the gimmick sit three things that belong to the **performer**, not the character. They
come with the wrestler into any gimmick.

- **Charisma.** Presence: how much people want to look at them. Unchanged.
- **Promo skill** (new, Part 3): how well they talk, by form, staging and register.
- **Fit** (new, Part 1A): how much of the gimmick is really them.

### 1A. Fit

Doc 19 §2.2: a gimmick works when it is "80% the performer and 20% amplification". Fit, from 0 to
1, is how well this gimmick suits this person. It controls how much of the gimmick's potential is
realised, both in connection and in how long the character lasts (Part 4).

- Fit is derived from the performer's attributes against what the type asks for:
  - a Monster wants size and power;
  - a Daredevil wants a high-flyer;
  - a Comedy act and a Showman want charisma and comic promo skill;
  - a Technician or Realist wants ring craft;
  - a Cult Leader or Cryptic act wants serious promo skill and psychology.
- **For the real roster, the shipped gimmick is the person's real, working character, so it
  starts with high fit by construction.** Fit matters most when the character *changes*. A
  repackage is a bet on fit, which is why some repackages make a career and others end one.
- A generated wrestler's starting gimmick is drawn with ordinary fit, some good and some poor. A
  generated wrestler in the wrong character is a real find for a booker who notices.

## 2. Characters on the card — the interchangeability fix

**This is the heart of the plan.** Each type states three things: what *feeds* it, what *damages*
it, and where on a card it does its best work. Traits sharpen that, so two Monsters are not the
same Monster.

Illustrative only. Every number is a first guess for calibration (Part 8).

| Type | Fed by | Damaged by | Notes |
|---|---|---|---|
| Monster | Dominant wins, squashes, being protected | Clean losses (cost far more), long even matches, talking | Doc 19 §2.1: "collapses when beaten too often" |
| Underdog | Close losses, comebacks, beating the odds | Squash wins, a long streak, never getting the payoff | Must eventually win something; the crowd tires of an underdog who never does |
| Showman | Big shows, entrances, the crowd's attention | Being buried low on the card | The entrance is "worth 20–30% of a reaction" (doc 19 §8) |
| Superstar | Main events, title pictures | Being booked below their perceived level | Doc 17 §3.5 |
| Egotist / Sellout | Talking down to people, cheap wins | Losing clean to someone they belittled (the payoff, which is good for the *opponent*) | The classic heel engine |
| Comedy | Light segments, crowd participation | Serious main-event threat (the one-way door, below) | |
| Cult Leader / Cryptic / Dark Persona | Slow builds, vignettes, mystery | Overexposure, being laughed at | Medium-high durability, "ridiculous when it doesn't" land |
| Realist / Traditionalist | Match quality, which carries more of their draw | Gimmick-heavy stipulations | Doc 19: "ceiling is respect rather than love" |
| Daredevil | Spectacle, high-risk spots, stipulations | Repetition: athletic novelty wears fastest (doc 17 §3.4) | Act sameness already models part of this |
| Anti-Hero / Rebel | Defying authority, fighting the system | Having nobody above them to fight | Doc 19: "requires an authority figure" |
| Loner | Fighting against the odds or against groups | Being put in a team or faction | |

How this reaches the game:

- **In the engine:** a result's effect on overness, momentum and appeal is weighted by type
  (a Monster's clean loss is dearer; an Underdog's close loss is cheaper or even pays). The pull
  on the card is weighted by placement. Each segment kind suits some characters better than
  others (Part 3).
- **In the builder:** the roster picker and match builder say *why* a booking suits or harms
  somebody, in words ("a monster cannot take many of these"). This follows the existing
  `BookingSuggestions` band pattern.
- **In the report:** the play-by-play and show report say what the character did ("the crowd
  will not buy Bronson Reed losing clean twice in a month").

**The comedy one-way door.** A flag set once a performer has been booked as comedy for long
enough. While it is set, serious threat (main-event credibility, a heel's danger) is harder to
establish. Only a genuine repackage clears it (doc 19 §5.3).

**Effects are centred.** Averaged across the roster and a typical card, the type weights come to
about 1.0. Characters should differ from each other without the whole roster drawing more or
less (Part 8).

## 3. Promos as performances

*Rewritten 17 Nov 2026 after the owner rejected the first draft's 2×2 (scripted or improvised
against serious or comic) as too narrow. "Is the entire breadth of promos serious or comedic?"
No, and it is not only scripted or improvised either.*

### 3.1 What a promo asks of somebody

Every promo is a request on several axes at once. **The booker sets them when booking the
segment.** Each one has a default taken from the gimmick, so a quick booking needs no choices.

| Axis | The options | Default |
|---|---|---|
| **Form**: how much is written | Fully scripted · bullet points (beats written, words theirs) · free | The wrestler's standing note (§3.4), else bullet points |
| **Staging**: what they are physically asked to do | Seated or still (interview, desk, sit-down) · standing in the ring · free to roam and work the crowd · a set piece (produced, props, a vignette) · physical (the promo turns into or includes a brawl) | From the segment type |
| **Register**: what they are meant to make the audience feel | Menacing · angry · emotional or vulnerable · fearful · funny · arrogant · inspirational · cold and matter-of-fact | From the gimmick's tone |

The register list is a starting set and can grow. It replaces the gimmick's `Tone` as the thing
that matters. Tone becomes the character's *natural* register, the default.

A promo out of character costs something. A Monster asked to be fearful, or a comedy act asked
to be menacing, is working against the gimmick. Sometimes that is the point (a monster afraid of
somebody tells a story), but it is harder to land.

### 3.2 What a performer is good at

A full matrix of every form × staging × register combination is 120 numbers per person. Nobody
could research that for 124 real wrestlers, and nobody could read it. The skill is **factored**
into pieces that can be judged from what is publicly visible, and that combine:

- **Form.** Two ratings: *delivery* (making written words sound like their own) and
  *improvisation* (finding it live). Bullet points draw on both.
- **Staging.** A rating for each: stillness (holding a seated or quiet promo), ring presence,
  crowd work (roaming and using the crowd as a scene partner, doc 19 §3.3), set-piece acting,
  and physicality (selling and brawling inside a promo).
- **Register.** Each performer has **one to three natural registers**, rated, and a **range**
  figure for everything else. A natural register can carry a **form lean** ("menacing, best
  free"; "emotional, needs a script"). The lean is what expresses the owner's example: good at
  improvised comedy, but needs a script when it is serious.
- **Charisma** stays separate. It is presence, not talking.

A promo's skill reading is the performer's form rating × their staging rating × their rating
in the register asked for. If the register has a lean, the lean adjusts the form part. Some
people are poor everywhere. Some are superb in one corner and lost outside it. That variety *is*
the interchangeability fix in promo form: two wrestlers with the same charisma want completely
different promos.

### 3.3 The writers: a creative team you upgrade

**Decided 17 Nov.** The first build is a **creative team rated 1–10, upgraded with money**, like
a coach in a football management career mode. Each step costs more than the last, and there is a
weekly cost to keep it. A promotion's tier sets where it starts. Any promotion, an indie
included, can buy its way to 10 if it can pay.

**This is a stopgap, and it is written down as one.** The intended system is a **writers' room**
of named, hireable writers. Each writer has their own strengths and weaknesses: by register
(superb at menace, hopeless at comedy), by staging (great set pieces, flat sit-downs), and by
the performers they write well for. The room's quality for a given promo is drawn from the
writers suited to it, so the decision is about the *combination* you hire to cover what your
roster needs, not about buying the most expensive person. A 1–10 dial cannot express that, which
is why it is temporary.

Writing quality matters in proportion to how much is written. It is everything in a fully
scripted promo, part of a bullet-point one, and nothing in a free one.

### 3.4 Who decides form

The booker chooses form per segment in the segment builder (`IsScripted` becomes the three-way
form). To spare setting it every time, each wrestler can carry a **standing note**, such as
"always give them free rein" or "script anything serious", which pre-fills the choice. The
builder shows the expected read in words ("far better off the cuff when angry"). The words
sharpen the longer somebody has worked for you, following the existing `Scouting` pattern
(decided).

### 3.5 The quality of a promo

- **Scripted:** writing × the performer's delivery × staging × register. **Free:** the
  performer's improvisation × staging × register, plus partner chemistry in a confrontation and
  psychology for staying on the rails. **Bullet points:** a blend of both.
- **Both forms can fail, in their own ways.** Scripted fails as wooden recital (doc 19 §3.4).
  Free fails as losing the thread, rambling, or dead air. Neither form carries a built-in bonus.
  The flat ×1.15 for unscripted and the "scripted never botches" rule are removed.
- How consistent a promo is depends on the people. A strong writing team with a strong deliverer
  gives reliable quality. A great improviser gives occasional brilliance. A poor talker improvising
  gives disasters, and a poor talker given a script may only be dull. None of that is a rule about
  the form; it comes from the inputs.

### 3.6 Legibility

The report says why a promo landed or did not, naming the axis that decided it: "Scripted, and it
showed: every line sounded read." "Asked to be afraid, and nobody bought it from a man that
size." "Given the run of the place, she found the crowd and never let go."

## 4. A character's life: freshness

**Character freshness** (0–1) is the dead `Gimmick.Freshness` field, brought to life.

- **Wears out** with time on television, weighted by exposure. Doc 17 §4.1 gives 6–18 months
  for a new character. The rate is set by durability (already on the roster), fit (a character
  that is really the person lasts longest, doc 19 §2.1) and type.
- **Restored by** absence, evolution, a turn, a new context (a new brand or division, a title
  picture), and a repackage. Each restores a different amount. Doc 17 §4.2 lists the tools.
- **Effect:** scales the gimmick's appeal, and therefore connection. It is shown on the profile
  in words ("fresh", "established", "getting familiar", "has said everything it has to say").
- **Act sameness is a separate thing.** A repackage or turn resets character freshness. It also
  breaks the run of sameness, because the act is genuinely new; that keeps today's `LastGimmick`
  behaviour, but keys it to the whole character, not only the name. A new opponent breaks
  sameness without touching freshness.

The other dead fields:

- `PopularityModifier` is **deleted**, because appeal already does its job (open question 4);
- `GimmickTraits` become the sharpening effects in Part 2;
- `Tone` becomes the promo register.

The fan groups that never appear in a crowd stay unused until markets put them in one.

## 5. Turns

A turn is something the player books, as a segment. The betrayal segment already exists; a turn
makes it flip alignment, and there is a face-turn counterpart (a rescue, or standing up to a
heel). The booked alignment changes because the player chose it.

How much a turn pays depends on:

- **The crowd's current reading.** A heel the crowd has been cheering for months turns face to an
  enormous reaction. Turning somebody against how the crowd already feels is a harder sell. The
  gap the player has been shown (§0A) is the signal. Doc 12 §4 says the window is about
  3–9 months, after which the audience gets tired of asking.
- **The asymmetry.** Heel turns are easier and more reliable; face turns need forgiveness: a
  greater villain, or an act of sympathy (doc 19 §5.3).
- **The moment.** The size of the show, and what is at stake: a title, a partner of years, a
  feud's peak.
- **Frequency.** Turns are rare. Roughly once every 2–4 years per performer is sustainable; more
  often than that and returns shrink, until alignment stops meaning anything (doc 19 §5.4).
- **Comedy.** A comic character's heel turn reads as a joke unless the door has been cleared.

After a turn:

- the alignment flips;
- character freshness is partly restored;
- appeal moves group by group (hardcore fans often follow a cool turn that casual fans resist);
- the turn becomes a feud history tag, so the revenge spot exists to be booked.

**Building to a turn (decided 17 Nov).** A turn can be a single segment, cold. It can also be
the payoff of a build-up, which is how the best turns work (doc 19 §5.2 rule 1: "surprise but
makes sense in retrospect").

- **Teases** are things the booker has the wrestler do that belong to the other alignment: a face
  who cheats to win, or who shoves the referee; a heel who saves a babyface, or refuses to cheat.
  They can be booked as finishes, match beats or segment actions, and most already exist.
- Each tease adds **turn anticipation**. The crowd's reading drifts toward the other side, and
  the eventual turn pays more.
- The commentary notices ("that is twice in a month he has needed the ropes"), so the build is
  legible while it happens.
- **Anticipation does not keep forever.** Tease too long without paying it off, and the crowd
  stops believing it is coming (the doc 12 §4 window). Tease and then don't turn, and the crowd
  is left with a confused character: a half-turn, which doc 19 §5.2 rule 3 warns against.
- A tease can also be a misdirection: the wrestler looks like they are turning and doesn't, and
  the swerve has its own, smaller payoff. Swerves wear out fast (doc 17 §4.1: two to three a
  year).

## 6. Repackage and evolution

**A repackage** changes the core and the presentation: a new name, type, tone and descriptor, and
possibly alignment. It is booked from the profile and debuts with a segment, usually a vignette.

- Character freshness resets.
- Fit is recalculated against the new type. **This is the gamble**, and the main reason fit
  exists.
- The wrestler loses some momentum, because the audience starts over.
- Too many repackages shrink every version (doc 12 §4.5). So does repackaging somebody the crowd
  has rejected *as a person*, which is sustained low overness rather than a stale character.
- The old character goes into `PreviousGimmicks`, with `ChangeGimmick` fixed.

**Evolution** changes presentation, or tone within a type: the Undertaker template of a fixed
core and periodic surface reinvention (doc 19 §6.3). It costs less, restores less and risks less.

**Names.** A new name must not be any real wrestler's ring name or real name. It is checked
against the database, the generator's taken names and `PreviousNames`.

**Real people (decided 17 Nov).** Real wrestlers can be turned, repackaged and evolved like
anybody else. A change affects only the *character* inside one save; `RealName` and the database
are untouched, so it stays within CLAUDE.md's rule.

The one thing behind a toggle is the **name**. A career option, "Allow renaming real
wrestlers", is on by default. When it is off, a real wrestler's repackage changes type, tone,
alignment and presentation but keeps the shipped ring name, and rivals obey the same rule.
Generated wrestlers can always be renamed.

## 7. Rivals

The rival booker turns and repackages when it makes sense to (decided):

- turn when the gap between booked alignment and the crowd's reading has held for a while;
- repackage when a character is stale and the wrestler is cold;
- evolve somebody whose character is wearing but who is still over.

How often and how well a rival does this follows its booking competence, as everything in
`RivalBooker` already does: a badly run promotion turns people too often or at the wrong time.
The outcome is judged by the same turn model as the player's. Rivals already run promos, so a
rival's promos use the same promo model, and its writing team is part of its promotion. The news
reports a rival's turns and repackages.

## 8. Calibration

- Type weights are centred: averaged over the roster on a typical card, a character's effect is
  about 1.0. Fit for shipped gimmicks starts high and freshness starts from the roster's
  `Freshness` values, so day one of a save draws about what it draws now.
- Anything that moves draw moves `MatchEngine.TypicalInvestment` and
  `BoxOffice.TypicalCardPullFor`. Both are **re-measured, not widened**, in the PR that moves
  them.
- Promo quality is centred too. A typical performer under the typical policy scores about what a
  promo scores today, so segment values on the card (`ShowSimulator`) stay in range.
- Corpus checks use `StableSeed.From(...)`.

## 9. The roster data

- **Promo skill for all 124 real people**, judged relative to people already in the file and
  sourced the way `roster-rubric.md` requires, with a rubric section added for it. Each person
  needs:
  - delivery and improvisation;
  - the five staging ratings;
  - one to three natural registers, each with an optional form lean;
  - a range figure.

  That is about ten judgements a person. They come from watching what the person is publicly
  known for (doc 19 §3.3), and judging them is the largest piece of data work in the plan.
- Traits reviewed so that they are meaningful, now that they will do something.
- Generated wrestlers draw promo skill from their template, shifted like everything else.
- **Old saves:** load with promo skill derived from charisma and psychology, fit high for the
  gimmick they hold, and freshness from the field they already carry.

## 10. Build order (proposed)

Each step is reachable by the booker and legible in the report before it counts as done
(CLAUDE.md, "A feature the player cannot reach is not finished").

1. **Foundations.**
   - Character freshness lives and is shown.
   - The crowd's reading is shown beside the booked alignment in the profile and picker.
   - `PopularityModifier` is deleted.
   - `ChangeGimmick` is fixed.
   - The doc corrections are made.
   **Built (17 Nov 2026).** `Engine.CharacterFreshness`:
   - Each appearance wears the character by durability, charisma and show type. Novelty
     (the same reading act sameness uses) slows the wear.
   - Time away past a 28-day grace restores it toward 0.9, at a four-month half-life.
   - It costs nothing above 0.45. Below that it scales gimmick appeal down to 0.6× at zero.
     Every shipped and generated character starts at 0.5 or more, so day one is unmoved and
     the measured medians stand.
   - The show report says when somebody crosses the line. The profile's new Character panel
     shows freshness in words, and the booked alignment beside `Engine.CrowdReading`. The
     picker marks a crossed reading and a worn character.
   - Freshness is saved per wrestler. `PopularityModifier` is gone from the model, the
     generator and all 124 entries, and `ChangeGimmick` is fixed.

   Measured (`CharacterProbe`, a small world of the real roster, three years, rivals booking
   and the player idle):

   | | Start | 1 year | 2 years | 3 years |
   |---|---|---|---|---|
   | Signed to a television rival: share worn | 0% | 7% | 11% | 19% |
   | Their mean appeal factor | 1.000 | 0.994 | 0.980 | 0.959 |
   | Signed to an untelevised rival: share worn | 0% | 8% | 10% | 20% |
   | Unsigned: share worn | 0% | 1% | 2% | 1% |

   The wear is a slow drift, not a collapse. By year three a fifth of the people a rival
   books every week are worn, because rivals do not yet rest, turn or repackage anybody. That
   is the job of steps 4–5, and why rivals are in them. A few indie regulars reach zero, which
   is the case those steps are for. The full suite (1,285 tests) passes, including both
   measured-median pins.

   Not built, written down:
   - A new context (a move to another promotion, a new brand or division) restoring
     freshness. Contracts are signed in six places, and it belongs with the repackage work.
   - Saving a changed gimmick whole for a real wrestler. Today the save carries freshness and
     the rest of the gimmick reloads from the roster file. Repackaging (step 5) needs the whole
     gimmick saved.
2. **Characters on the card** (Part 2): type and trait weights, fit, builder hints, report lines,
   and the comedy door. *The interchangeability fix.*

   **Built (17 Nov 2026).** `Engine.CharacterTypes`, one table read in three places:
   - **The show.** Each person's standing change from a match is scaled by how their
     character reads the result:
     - a dominant win, a hard win or a stolen win;
     - a close loss, a beating, or a loss the crowd forgives.

     A monster beaten clean pays 1.8×, and an underdog's close loss costs 0.4×. An egotist's
     stolen win counts 1.3×, and whoever beats one clean gets the payoff, 1.15×. Comedy reads
     at 0.85× / 0.6×, and the mystery types pay 1.4× for a clean loss. For the realist types
     the result counts by match quality (0.85× at one star, 1.15× at five). A loner on a team
     reads at 0.8×. The status change says why, so it shows in the show report.
   - **The builder.** `BriefCritique.Character` says what the booked result will do before
     the bell. A clean loss that costs 1.4× or more is a warning.
   - **The profile.** One line on what the character is fed by and hurt by.

   **What a result means comes from the brief, not the beats.** The match's booked story, how
   each side was booked, and the finish that actually happened. A first version measured
   "share of the match" from the beats each side worked. A showcase came out at 57% for its
   winner against an even contest's 67%, because who works a beat is not who is on top in it.
   Reading the brief also makes the builder's warning and the show's consequence one reading.
   Rivals write briefs too, so their shows pay the same prices.

   **Traits:** the common ones are grouped into seven effects. Feared, resilient, respected,
   green, takes shortcuts and protected each adjust a result. Spectacle adds on big nights.
   95 of the 124 real wrestlers have at least one trait that now does something. About a
   hundred rarer traits stay flavour until promos (step 3).

   **The stage:** `Stage` scales how much of a character the crowd feels on each kind of show.
   Showmen and superstars are bigger at premium events, comedy plays best at house shows, and
   realists suit the smaller rooms. Television is 1.0 for everybody. Over the shipped roster it
   averages 1.013 at premium events and 1.000 at house shows. The pinned box-office medians
   read cards without audience response, so they do not move.

   **Wear by type:** comedy and the mystery types wear 1.2× as fast; superstars and the
   realist types 0.85×.

   **A bug this found:** a gimmick built without a type was silently a `Monster`, the enum's
   first value, so every test wrestler paid a monster's prices. `GimmickType.Unspecified` is
   appended and is now the default, priced neutrally. One test caught it.

   Measured (`CharacterProbe`, the same three-year small world, the real roster, against the
   commit before step 2):

   | Type (n) | Before | After |
   |---|---|---|
   | Underdog (9) | −18.1 | −4.2 |
   | Showman (13) | −30.4 | −23.4 |
   | Daredevil (9) | −37.7 | −30.3 |
   | Superstar (8) | −15.9 | −12.0 |
   | Egotist (16) | −22.5 | −21.5 |
   | Monster (15) | −36.7 | −40.9 |
   | Realist (9) | −35.0 | −38.7 |
   | Cryptic, Cult Leader (2 each) | −6, −6 | −33, −19 |
   | **All 124** | **−26.8** | **−25.8** |

   Overness change over three years, mean points. The whole roster moves the same as before,
   so the types change who rises and falls, not the total. Underdogs gain most, because rivals
   hand out close losses without meaning to. Monsters and the mystery types lose more, because
   rivals beat them clean without knowing they should not. That is the case for the rival
   booker booking for characters, below. The three-year fall itself, about 26 points for
   everybody, was there before this work and is not about characters.

   Not built, written down:
   - **Fit** (Part 1A). For a real wrestler the shipped gimmick is their real one, so fit only
     changes anything when the character changes. It moves to step 5, with repackaging.
   - **The comedy door's memory.** A comedy act is a poor threat while it is one. That the
     crowd *remembers* having laughed, after a repackage, belongs to step 5. Being booked into
     comic promos belongs to step 3.
   - **The rival booker does not yet book *for* characters.** It pays the same prices but does
     not protect its monsters or give its underdogs close losses on purpose.
   - **Place on the card.** The stage reads the kind of show, not the slot. A superstar buried
     in the opener is not yet priced.
3. **Promos** (Part 3):
   - the three axes in the segment builder;
   - the performer data;
   - the upgradable creative team;
   - standing notes;
   - the rebuilt promo quality.

   **Built (18 Nov 2026).** `Engine.Promos`, `Models.Person.PromoSkills`:
   - **The three axes** are on every segment: form (scripted, bullet points, free rein),
     staging (seated, in the ring, working the crowd, a set piece, physical; defaulting from
     the segment's type and place) and register (the eight; defaulting to each speaker's own
     note, from their gimmick's tone). The segment builder sets all three and shows each
     speaker's expected read, naming the weak spot.
   - **A promo's quality** is a weighted geometric mean of the person's form skill, staging
     skill and register skill, so a real gap anywhere shows. Charisma adds 15% as presence.
     - **Scripted** multiplies the writing and the delivery, so neither can carry the other.
     - **Free** is improvisation alone.
     - **Bullet points** are half of each.
     - A register's form lean costs 15% in the other form.
     - Working against the character costs 15–20%, e.g. a monster asked to be afraid.

     How far a promo swings comes from the weakest skill being leaned on, whatever the form.
     Below 30 the segment falls apart, and the report says which axis did it.
   - **Removed:** the flat ×1.15 for unscripted promos and the rule that a scripted segment
     could not botch. The doc 19 correction of 17 Nov is now true of the code.
   - **The creative team** is 1–10, starting by tier (local 1 up to global 7). It is bought on
     the business screen at 60 days of the new level's upkeep. Upkeep is 15 × (level² −
     opening level²) a day, so the opening team is free: it is in the tier overheads the
     business tests pin. Any promotion can buy to 10. Rivals write with their tier's team.
   - **Standing notes:** a form for a wrestler's usual material, and optionally for serious
     material. Set on the profile, offered in the builder ("Your note says scripted for this —
     Use it").
   - **The profile** shows how somebody talks in words that sharpen with time:
     - anybody: what they are known for;
     - three months with you: broad bands;
     - a year: the exact word and each note's form lean.
   - **Calibration:** a promo's 0–100 meets the segment's old 0–5 charisma scale through
     `Promos.Centring`, measured: the shipped roster's mean charisma (3.569) less its mean
     promo at bullet points with established-tier writers (3.261) = 0.309. *Re-measured 18 Nov
     after the roster accuracy pass changed 21 tones (and so 21 natural notes): 3.271, 0.298.*
     *Again on 24 Dec, when traits began to move promos and Rhea Ripley was re-judged: 3.315, 0.254.* It is pinned the way
     `TypicalInvestment` is. Both forms give the same mean impact for a person equally good at
     each (3.747 and 3.747).
   - **The data:** all 124 real wrestlers judged on the promo rubric (`docs/roster-rubric.md`)
     by four research agents, 31 each, on public reputation, reviews and interviews.
     - Confidence: 22 high, 63 medium, 39 low. The low ones sit near their charisma.
     - The four batches agree on the scale: each batch's median offset from charisma was −2
       to −4.
     - The basis, sources and confidence for each person are kept in
       `docs/research/promo-skills-2026-11.json`. Some sources are search-result pages that
       were not opened, and some low-confidence entries have none. Both are recorded there.
   - Generated wrestlers copy their template's shape, moved to their own charisma and
     jittered from a stream seeded by their name, so no other generated number moved.

   Not built, written down:
   - **A creative team for rivals that changes.** Rivals do not buy writers.
   - **Room strengths.** The 1–10 team writes every register equally. The writers' room
     (§3.3) is where a room good at drama and poor at comedy belongs.
   - **Chemistry** between particular speakers in a confrontation.
   - **Data questions found by the research, left for the owner** (real people, so not
     changed here):
     - Chelsea Green is filed as a melancholic loner, and Sheamus as "Never Speaks", against
       their actual work.
     - Roxanne Perez is filed as a face; she has been a heel since about 2024.
     - Two real names may be wrong: Talla Tonga ("Taula Fifita") and Zaria ("Daria Hodder").
       One agent recalled otherwise, from memory and unchecked.
4. **Turns** (Part 5): the cold turn, teases and anticipation, with rivals.

   **Built (18 Nov 2026).** `Engine.Turns`:
   - **Booked as a segment.** The segment builder can turn any participant, or tease one, and
     forecasts the turn before it is booked ("Cool Heel turning face: huge"), giving the reasons.
     A betrayal segment is now a heel turn for a betrayer who is not already a heel.
   - **Priced on what doc 19 §5 says decides it.** A payoff of 1.0 is an ordinary turn:
     - **The crowd's reading:** a cheered heel turning face pays ×1.6; a booed face turning heel
       ×1.3; turning against the crowd's feeling ×0.5–0.9.
     - **The asymmetry:** face turns start at 0.75, heel turns at 1.0, a half-turn to tweener at
       0.5 (since 24 Dec 2026, 1.0 when the crowd is already in between; see below).
     - **The moment:** a premium event ×1.3, a house show ×0.5.
     - **How often:** turning again inside a year pays ×0.3, inside two ×0.6, inside three ×0.85.
     - **The build:** each tease adds 0.25 of anticipation, up to 1, worth up to ×1.8.
     - **Comedy:** a comic character's heel turn pays ×0.5.
   - **A turn:**
     - flips the booked alignment;
     - restores the character's freshness by up to 60% of the way to 0.9;
     - clears the build;
     - pays momentum (30 × payoff) and a little standing (3 × payoff, damped).

     A big turn lifts its segment. The report and the news say who turned and how it landed.
   - **Teases:**
     - Booked in a segment, or arising in a match: a babyface who wins by interference, or a heel
       who works the "allies rejected" beat.
     - Anticipation moves the crowd's reading toward where the wrestler is heading before the turn
       (`PerformerProfile.Favour`), and the profile says the crowd senses it coming.
     - It halves in 45 days, and in 15 once the teasing is over 120 days old, when the crowd stops
       believing (doc 12 §4's window).
   - **Rivals** consider it monthly, for anybody whose crowd has crossed the booking (15% a month,
     scaled by booking competence) or whose character is worn (6%), and not turned in two years.
     Their turns are priced by the same `Execute`, and reported in the news.
   - **Saved:** the booked alignment (real wrestlers' gimmicks reload from the roster file, so it
     has to be), turn history, anticipation, and each segment's turn and tease.

   Measured (`CharacterProbe`, three years of a small world, the player idle): rivals turned 37
   times across 36 people, about one in a hundred performers a year. Every turn was for a reason,
   and nobody was turned twice inside two years. Most were heel turns of worn or booed faces. The
   full suite (1,330) passes.

   **Brought up to date (24 Dec 2026)** with the new [wrestler model](wrestler-model.md) and
   [rivalries](rivalries.md):
   - **Natural faces, heels and tweeners.** Turning to the side they belong on pays ×1.25. Making a
     natural heel a face, or the reverse, pays ×0.6, and the forecast warns that their matches will
     suffer. The segment builder starts on the direction that suits them.
   - **Tweeners.** Turning to neither pays a full 1.0 when the crowd is split on them, already
     cheers a heel or boos a face, or they are a natural tweener. Otherwise it is still 0.5. A tease
     can point to neither as well.
   - **Rivalries.** A turn freshens every rivalry they are in (12 × payoff, at most 15) and is
     written into its history, as a major moment from a payoff of 0.9. A heel turn ends a rivalry
     built on respect. A grudge at level 4 or above stays one when the heel turns face. A betrayal is
     not counted twice in its own rivalry.
   - **Rivals** also turn people who are on the wrong side for who they are, and leave natural faces
     and heels where they belong unless the crowd insists. They skip anybody hurt or away.
   - Measured again the same way: 38 turns by 37 people in three years. The full suite is 1,390.

   Not built, written down:
   - **Turns in the suggested card.** It never proposes one.
   - **Turns in a single exhibition segment.** They only happen on a show.
   - **The swerve.** A tease that deliberately does not pay off, with its own smaller payoff.
   - **Appeal moving group by group** after a turn (hardcore fans following a cool turn that
     casual fans resist).
   - **Teases in the match builder as an explicit choice.** Today they arise from the finish and
     the beats.
5. **Repackage and evolution** (Part 6): the real-people toggle, with rivals.
6. Later, written down so as not to look finished: managers and mouthpieces (doc 19 §7);
   entrance and music as an investment (doc 19 §8); **the writers' room**, which replaces the 1–10
   team (§3.3); motivation as a
   field; chemistry between particular pairs; markets that bring the other fan groups into a
   crowd.

## 11. Open questions

None. Everything raised so far was answered on 17 Nov (§0A). New questions go here as the build
turns them up.
