# WrestlingSim — Booking System

A professional wrestling booking simulator written in C# (.NET 8), playable in the browser
or the terminal. You play the booker: build feuds with segments, design match plans beat by
beat, and assemble the card. The engine scores every match on technical quality,
storytelling and crowd reaction — then gives you a star rating.

The engine lives in `WrestlingSim.Core` and is shared by both front ends, so the browser
build runs the exact same simulation as the console app rather than a reimplementation.

---

## Getting Started

**Prerequisites:** .NET 8 SDK

There are two front ends over one engine — a browser UI and the original terminal app.

### In VS Code

Open the folder and press **F5**. The default launch configuration starts the web UI on
<http://localhost:5080> and opens your browser.

Other configurations in the Run and Debug panel:

| Configuration | What it does |
|---|---|
| **▶ Run Web UI** | Dev server + browser. No extensions required. |
| **▶ Run Web UI (debug C#)** | Same, with C# breakpoints in the browser. Needs the C# Dev Kit. |
| **▶ Run Web UI (hot reload)** | `dotnet watch` — edits refresh the page automatically. |
| **▶ Run Console App** | The terminal version. |
| **▶ Run Tests** | The xUnit suite. |

`Ctrl+Shift+B` builds. **Terminal → Run Task…** also has *web: publish* and
*web: preview published site*, which serves the exact static output Pages will host.

### From the command line

```bash
git clone https://github.com/Muscles4817/WrestlingSim
cd WrestlingSim

dotnet run --project WrestlingSim.Web   # browser UI on http://localhost:5080
dotnet run --project WrestlingSim       # terminal UI
dotnet test                             # the xUnit suite
```

---

## Deploying to GitHub Pages

The web build is Blazor WebAssembly, so it publishes to plain static files and needs no
server. [`.github/workflows/deploy-pages.yml`](.github/workflows/deploy-pages.yml) runs
the tests, publishes, and deploys on every push to `main`.

To turn it on: **Settings → Pages → Build and deployment → Source: GitHub Actions**.

The workflow handles the three things that otherwise break a Blazor app on Pages:

- rewrites `<base href="/">` to `/<repo>/`, since project sites are served from a sub-path
- adds `.nojekyll`, or Jekyll strips the `_framework` directory
- copies `index.html` to `404.html` as a single-page-app fallback

The roster is compiled into the engine assembly as an embedded resource rather than
fetched, so the app behaves identically at any sub-path. Payload is roughly 6 MB
uncompressed on first load, then cached.

---

## Career Mode

The browser build opens on a landing page, not a booking screen. You either start a
career or drop into **Exhibition** — the old sandbox, where you can book a one-off match,
segment or card with no clock and nothing saved.

A **career** is a save. It owns the promotion, the world clock, the roster whose state
actually changes, the feud book, and the calendar of shows scheduled and run.

```
   Landing ──► New Career ──► Dashboard ◄──────────────┐
      │         (name, tier)      │                    │
      │                           ▼                    │
      └── Continue ──────►    Calendar                 │
                                  │                    │
                        schedule / open a date         │
                                  ▼                    │
                             Book the card             │
                          (matches + segments)         │
                                  ▼                    │
                            Run the show ──────────────┘
                     results persist · clock advances
```

### Defining your shows

A career opens with a three-step wizard: name the promotion and pick its tier, define the
shows you run, then review. Show definitions are the promotion's **standing commitments** —
the ones that come round on a rhythm:

```
   SmackDown   — Television    — every Tuesday
   Raw         — Television    — every Thursday
   Premium Event — Premium Event — last Saturday of the month
```

Two recurrence patterns: **every week on a weekday**, and **once a month on the Nth
weekday** (first through fourth, or last). Definitions materialise dated shows onto the
calendar out to a rolling 120-day horizon, topped up every time the clock moves, so the
calendar never runs dry ahead of you.

Individual dates are then yours to amend — rename a show, change its venue, adjust its
runtime — without disturbing the pattern. The **Shows** screen adds, edits, retires and
reinstates definitions later; a promotion that reaches Established gains television, and a
second TV night is a definition away.

**Editing a definition moves its future dates. Booked and run shows never move.** The line
is booked-or-run, not future-or-past: a card you have written is work and stays where it
is, an empty placeholder is a setting and follows the definition.

**Tier is not a difficulty setting — it is a set of constraints.** It decides whether you
have television at all, how often you run, how long your shows are, how big a card the
audience expects, and what buildings you can fill.

| Tier | Television | Runs about every | Big-night attendance |
|---|---|---|---|
| Local | — | 45 days | 240 |
| Regional Independent | — | 30 days | 720 |
| Super Indie | — | 21 days | 2,240 |
| Established | Weekly | 7 days | 6,400 |
| National | Weekly | 7 days | 12,800 |
| Global Major | Weekly | 7 days | 20,800 |

Below Established there is no television, so the wizard does not offer it — the
guaranteed-income dividing line from doc 01, made mechanical. Everything else (too many
weekly shows, more than one monthly premium event) warns and lets you proceed.

### Overness, momentum and the heat economy

A performer carries two separate values, because being *over* and being *hot* are
different things (doc 17 §1.1):

| | What it is | Speed |
|---|---|---|
| **Overness** | The accumulated audience relationship — how much they care about you | A **stock**: slow to build, slow to lose |
| **Momentum** | Which way you are currently trending, −100…+100 | A **flow**: fast to gain, fast to lose, decays toward zero |

Someone can be very over and cold (a beloved veteran nobody is currently excited about) or
barely over and red hot (a new signing with buzz and no depth). `EffectiveOverness` is the
stock pushed around by the flow, and it is what the crowd actually responds to — momentum
lets you punch above your weight, it does not make you a main eventer.

**Results move standing.** `HeatEconomy` implements the transfer rules from doc 17 §6:

- You can only take status from someone who **has** it.
- Beating someone **above** you transfers a lot; they can afford it.
- Beating someone **below** you gains you almost nothing and costs them a great deal —
  a *net destruction of value*, and the most common booking waste in the business.
- Two people the audience does not care about generate nothing, however good the match.
- The audience forgives a loss it understands, so a DQ or run-in costs less than a clean pin.

Worked from the shipped roster, both in a good match:

```
  Roman Reigns (96) beats Von Wagner (23)      Von Wagner (23) beats Roman Reigns (96)
    Roman      overness  +0.00  momentum  +1     Von Wagner  overness  +5.12  momentum  +48
    Von Wagner overness  −0.59  momentum −10     Roman       overness  −0.21  momentum   −3
    → net status destroyed                       → a star is made, at almost no cost
```

**Nothing stays hot.** Momentum bleeds toward zero every day (a roughly three-week
half-life), and after three weeks off screen overness itself starts to slip. Gains compress
near the ceiling and losses near the floor, so the last ten points of overness are much
harder to buy than the first ten and someone the crowd already ignores cannot be buried
further.

Overness is continuous rather than a whole number: a single result often moves standing by
a fraction of a point, and rounding each one would discard every small change instead of
letting them accumulate.

### Money: what the card sells, and what the show was worth

Every career show has books, and they are kept separately from the star rating, because they
answer a different question. Doc 18 §7: **story sells the ticket; quality sells the next
ticket.**

- **The house is sold on the card as advertised.** Each match pulls on how over the people in
  it are, how hot the feud behind it is, how many times the crowd has already seen it, and
  what is on the line. A card is sold on its top three items. The booking screen shows what the
  card will draw while you can still change it — exactly, because nobody buying a ticket has
  seen the match.
- **Quality sells the next ticket.** Each show's rating moves the promotion's **reputation**,
  and reputation multiplies what the next card draws. A great show for an empty room is an
  investment; a sold-out bad one is a loan.
- **Real dollars, scaled by tier.** Gate, merchandise and — at Established and above — a flat
  television rights fee per episode, against appearance fees, the building, TV production, and
  an office that costs money every day whether or not you run a show. A Local room cannot pay
  for a card of main eventers; at the TV tiers the rights fee carries the night.
- **The television deal has a term.** The fee is fixed for three to five years. Every televised
  episode reports how many watched — the card gets them to the set, the show decides how many
  stay — and when the term runs out the network pays the next one on that audience, with the
  final year counting double. The dashboard shows what the deal would renew at today.
- **Cash can go negative.** Nothing stops a career in the red yet; the dashboard says so.
- **Contracts.** Every wrestler has one asking price, whoever is buying, and it climbs with how
  over they are. Below television nobody signs — you keep regulars and book anybody by the
  night. With television you sign guarantees: paid by the day, appearances covered, the rate
  fixed for the term, injuries extending it. A career opens with a roster sized and budgeted for
  its tier; the rest of the world is the market. The Contracts screen shows what each deal costs
  against what the wrestler would ask today.
- **The audience gets bored — of sameness, not of screen time.** A wrestler on every show with
  a story that keeps moving stays hot; one in the same match week after week does not, and how
  fast depends on their charisma and how long-lived their gimmick is. The weekly viewer tires
  first, the casual fan barely, the hardcore fan soonest and of winning streaks too — so one
  act can be hot with one crowd and stale with another. The show itself goes stale if it is the
  same faces in the same kinds of match, and a card that leaves its slot half empty sells fewer
  tickets. A national promotion cannot run on six wrestlers; nothing in the code says so.
- **Rivals.** You are not alone: a global major, a national challenger and two indies run on
  the same clock, sign from the same ninety wrestlers, sell their houses through the same box
  office and can go broke. Their signed wrestlers cannot work for you; a rival may bid for your
  star in the last sixty days of a deal, and you match it or lose them; you can bid for theirs.
  Every price and every audience follows how many promotions are competing — a rival closing
  makes wages cheaper and crowds smaller for everybody. A rival's show is a real card — title
  matches, tags, promos — in front of its own audience, with its own champions; the Rivals
  screen has the standings, the champions, each rival's last card and the industry's news.

The figures come from docs/wrestling-reference/09 and 29; how they were calibrated, and what
is not built yet (head-to-head nights, acquisitions, going broke), is in
[docs/business-design-record.md](docs/business-design-record.md).

### Time

The clock advances a day at a time, or jumps to the next show. **A show on the calendar is
a commitment**: the clock will not move past one until it has been run or taken off the
calendar. Running a show advances the clock to its date.

This is the layer the rest of the design depends on. Heat, freshness and momentum are only
meaningful relative to a clock that advances and results that are kept — see
[docs/wrestling-reference/17-heat-and-getting-over.md](docs/wrestling-reference/17-heat-and-getting-over.md).

### Saving

The web build publishes to static files and has no server, so saves live in the browser.

- **Autosave** to `localStorage` after every meaningful change — scheduling, booking a card,
  running a show, advancing the clock.
- **Export / Import** a `.json` save file, for backup or moving between browsers.
- If the browser blocks site data, the game says so plainly and stays playable — Export is
  then the only way to keep a career.

Saves store *state*, not roster structure: wrestlers are referenced by a stable `Id`
derived from their real name, and the shipped roster is re-loaded on open. That keeps saves
small and lets the roster be corrected without invalidating them. Anyone missing from the
roster on load is dropped, along with any feud or card item that referenced them.

---

## Main Menu (terminal build)

The console app is still the original session-scoped sandbox — no save, no clock.

```
  ╔══════════════════════════════════════════════════════╗
  ║          ★  W R E S T L I N G   S I M  ★            ║
  ║               B O O K I N G   S Y S T E M            ║
  ╚══════════════════════════════════════════════════════╝

  [ 1 ]   Book a Match
  [ 2 ]   Book a Segment
  [ 3 ]   Book a Show
  [ 4 ]   View Wrestlers
  [ 5 ]   View Feuds
  [ 6 ]   Exit
```

---

## The Booking Loop

The three booking flows feed one shared **feud book** that persists for the session:

```
   Book a Segment ──► deposits heat + history tags ──► Feud
                                                        │
                        raises intensity, unlocks beats │
                                                        ▼
   Book a Match  ◄── reads the feud automatically ──  Blowoff
        │
        └──► deposits more heat + PriorMatch ──► back to the Feud
```

You do not declare that a betrayal happened — you **book** the betrayal, and the tag
gets stamped. Three angles between two wrestlers is roughly enough to reach Building,
which unlocks the feud-gated beats in the match editor.

---

## Booking a Match

Selecting **Book a Match** walks you through up to six steps. Steps that have nothing in
them for this booking are skipped rather than shown empty — most matches have no belt on
the line, so most bookings are five.

### 1 — Pick your wrestlers
First, how many a side: one, two or three. Then the lineup — a slot for each place in the
match, each opening a picker over the page rather than another list on it.

The picker sorts by what matters rather than by popularity: anyone with a live feud against
the side you have already filled comes first, then a standing tag partner of somebody already
booked, then anyone on the last card, then the rest by card position — and a pairing the
crowd has been shown too often sinks below all of it, with the number, so you can see what
the pairing is still worth. Names already booked into this match stay in the list, marked,
and tapping one swaps the two slots. Arrow keys move, Enter picks, Escape closes.

The moment both sides are complete, the pairing's freshness appears under the lineup — how
many times these two have met and what the next one is worth. That is the point at which it
is useful, which is while you can still book something else.

A wrestler cannot be booked on both sides, and the sides must be the same size. Handicap
matches are not blocked out of squeamishness: the engine has no term for a numbers advantage
at all, so a 1v2 would be graded as though it were a normal match rather than generously or
harshly. The error says so, because the rule lifts when that mechanic exists — not when
somebody decides handicap matches are allowed.

### 2 — The championship *(only when one applies)*
Any belt held by somebody in the match, and contested at this side size, can be put on the
line. A tag belt needs *all* of its champions in the match — beating one half of a team does
not take the straps. If nobody in the match holds anything, this step does not appear.

### 3 — The feud
The booker reads the feud these two have actually built. If they have history, it is
shown and used automatically; if they have none you can still declare one by hand,
and that declaration is written back into the feud book so later segments build on it.

Intensity is **derived from accumulated heat**, not chosen:

| Intensity | Heat required | Energy Bonus |
|---|---|---|
| Cold | 5 | +3 |
| Building | 15 | +7 |
| Hot | 30 | +12 |
| Nuclear | 50 | +18 |

**History tags** (Betrayal, InjuryAngle, TitleStolen, FamilyInvolved, ManagerConflict, …)
are stamped by the segments that earn them and gate certain beats:

| Beat | Requires |
|---|---|
| Feud Erupts | Feud at Building or higher |
| Outside Party | Tag `FamilyInvolved` or `ManagerConflict` |
| Goes It Alone | An Outside Party beat earlier in the match |

`Feud.IntensityMultiplier` (×1.05–×1.50) reaches the ring three ways:

- An explicit `FeudalResonance` on a beat pays the full multiplier.
- **Implicit resonance:** beats that are *about* the rivalry — Feud Erupts, Revenge Spot,
  Outside Party, Mind Games, Trash Talk, Goes It Alone — draw 70% of the multiplier
  automatically, with no hand-authored resonance object required.
- At Hot or above, the bad blood bleeds into near-fall drama as well.

Feud intensity also still pays off through starting crowd energy and beat unlocks.

### 4 — The brief

**You say what the match is for, and the game writes the beats.**

This step used to be two: a match type, where you declared a style so the engine could grade
you against the declaration, and a structure, which handed you a frozen beat list. The first
is not a decision a booker has — nobody announces a technical classic — and the second is why
every Face-in-Peril in a career was the same eleven beats.

It opens with what the match already promises, derived rather than asked for:

> **A technical exhibition** — Two mat wrestlers. The crowd is expecting a contest.

That reading comes from the stipulation first, then the feud, then the styles and sizes in
the ring, then whether a belt is on the line. Then the booking, as a sentence you tap to edit:

> **a big match** built as **a technical exhibition**.
> **Becky Lynch** goes over **clean**.
> **Becky Lynch** comes out **as they are**; **Charlotte Flair** comes out **protected**.
> **Nobody teams up**. **Nobody outside it gets involved**

| Decision | Options |
|---|---|
| What it is about | even contest, face in peril, grudge, technical exhibition, David and Goliath, spectacle, showcase |
| How long | opener, television, workhorse, big match, epic |
| Who wins, and how | clean, with the finisher, by submission, on a roll-up, on interference, on a DQ, on a count-out |
| How each side comes out | elevated, protected, as they are, taken down a peg |
| Who teams up *(three or more sides)* | any pair, and whether it breaks |
| Outside factors | a manager at ringside, a run-in, a referee bump |

**How each side comes out is not the same question as who wins.** Booking somebody
`elevated` makes them the protagonist even in defeat — they shine, they take the hope spots,
they make the comeback, and they still lose.

Then the sheet, grouped by stage, each one saying why it is there, with a **re-roll** that
gives a genuinely different match from the same brief. Underneath it, the critique:

> *Bravo is booked elevated and loses without a comeback or a near fall. Nothing in the match
> says they were ever in it.*

The old structure names survive as one-tap presets — TV Formula, Face-in-Peril, Technical
Showcase, Spotfest, Grudge Brawl, Big Match, Epic, Squash, Giant Killer, and for three or
more sides Triple Threat, Three-Way Main Event, Stolen Fall and Two On One. Picking one fills
the brief and every field stays adjustable.

**Length is a cycle count, not a slider.** Doc 18 §3.1's table is a table of contents:
ten to fifteen minutes is one heat and comeback cycle, fifteen to twenty-five adds a second
and a real finishing stretch. The minutes follow from that.

### 5 — Edit in the Beat Editor

```
  ╔══════════════════════════════════════════════════════╗
  ║                    BEAT EDITOR                        ║
  ╚══════════════════════════════════════════════════════╝
  The Rock  (A)     vs     Hulk Hogan  (B)

    #   TYPE                      CONTROL
    ──────────────────────────────────────────────────────
    1   Hot Opening               Even
    2   Heat Segment              B — Hulk Hogan
    3   Crowd Brawl               Even
    4   Third Party Pull-In       Even
    5   Goes It Alone             B — Hulk Hogan
    6   Comeback                  B — Hulk Hogan
    7   Near Fall                 B — Hulk Hogan
    8   Finish: Clean             B — Hulk Hogan
    ──────────────────────────────────────────────────────

  [A]dd   [R]emove   [C]hange control   [I]ntensity   [G]o
```

- **Opening beats** are highlighted cyan, **finish beats** yellow.
- **Add** inserts a new beat before the finish. You pick from the full Beat Library, filtered by your feud state.
- **Remove** deletes a beat. You cannot remove the only opening or the only finish.
- **Change control** reassigns who is driving the action on any beat.
- **Intensity** overrides a beat's intensity and duration away from the template defaults.
- **Go** validates the plan. If there are errors (e.g. a feud-gated beat with no feud set), they are listed and the editor reopens.

The editor also shows the plan's estimated runtime, which is what a match spends
against the show's budget when it goes on a card.

---

## The Beat Library

Every beat in the editor is drawn from a library of named archetypes. Each template has default intensity and duration — both can be overridden.

### Openings
| Template | Type | Default |
|---|---|---|
| Hot Start | HotOpening | High / Short |
| Feeling-Out Process | SlowOpening | Low / Medium |
| Standard Collar-and-Elbow | StandardOpening | Medium / Short |

### Control
| Template | Type | Default |
|---|---|---|
| Power Beatdown | HeatSegment | High / Medium |
| Technical Dissection | HeatSegment | High / Long |
| Methodical Grind | HeatSegment | Medium / Long |
| Suplex Run | HeatSegment | High / Medium |
| Explosive Flurry | HeatSegment | Extreme / Short |

### Comebacks
| Template | Type | Default |
|---|---|---|
| Hot Comeback | Comeback | High / Short |
| Fighting Spirit | Comeback | Extreme / Short |
| Slow Burn Rally | Comeback | Medium / Medium |

### Rest Holds
| Template | Type | Default |
|---|---|---|
| Wear-Down Hold | RestHold | Low / Long |
| Strategic Ground Work | RestHold | Low / Medium |

### Spots
| Template | Type | Default |
|---|---|---|
| Aerial Assault | HighSpot | High / Brief |
| Jaw-Dropper | HighSpot | Extreme / Brief |
| Ringside Brawl | CrowdBrawl | Medium / Short |
| Full-Crowd War | CrowdBrawl | High / Long |

### Near Falls
| Template | Type | Default |
|---|---|---|
| Signature Cover | NearFall | High / Brief |
| Shock Kickout | NearFall | Extreme / Brief |
| Counter Roll-Up | NearFall | Medium / Brief |

### Storytelling
| Template | Type | Notes |
|---|---|---|
| Mind Games | PsychologicalWarfare | Charisma-driven |
| Trash Talk | PsychologicalWarfare | Higher story contribution |
| Revenge Spot | RevengeSpot | Callback to earlier in the feud |
| Feud Erupts | FeudalEscalation | Requires feud: Building+ |
| Outside Party | ThirdPartyPullIn | Requires feud tag: FamilyInvolved or ManagerConflict |
| Goes It Alone | AlliesRejected | Must follow an Outside Party beat |

### Finishes
| Template | Type |
|---|---|
| Clean Victory | FinishClean |
| Dominant Statement | FinishSuperFinisher |
| Roll-Up Steal | FinishRollup |
| Tap Out | FinishSubmission |
| Dirty Win | FinishInterference |
| DQ Finish | FinishDQ |
| Count-Out | FinishCountout |

### Tag
| Template | Type | Notes |
|---|---|---|
| Shine | Shine | The face side on top early. Bookable in a singles match too |
| Cut-Off | Cutoff | The takeover. The only one-beat control shift that *costs* crowd energy |
| Face in Peril | Isolation | Charges the hot tag. Three is the most that pays |
| Near Tag | NearTag | Quietens the room on purpose, and resets its patience |
| Hot Tag | HotTag | The payoff. Worth about half if nothing bought it |
| Quick Tag | Tag | Changes who is legal. Also spends the charge |
| Blind Tag | BlindTag | A tag the opponents did not see |
| Double Team | DoubleTeam | Reads off team chemistry, not the legal man |
| Miscommunication | Miscommunication | Control is the side that blunders; advantage moves against them |
| Save | SaveBreakup | Breaks up the pin. Wears out fast |
| All Four In | AllFourBrawl | Resets the room. Moves nobody's advantage |

---

## Tag Matches

A tag match is not a singles match with four names on it. The format has a specific narrative
machine, and the engine models it:

**Shine → cut-off → isolation → the tag denied → the hot tag.**

The hot tag is the loudest planned moment in professional wrestling, and here it is worth
exactly what the isolation paid for it. `HotTagCharge` returns **0.55** with no peril behind
it — deliberately the same unearned-payoff penalty the engine charges for a finish that
momentum did not support — rising to about **2.0** for three isolations and two denied tags.

| what you spent | hot-tag pop | rating |
|---|---|---|
| nothing | 20.75 | 2.301★ |
| 1 isolation | 44.45 | 2.944★ |
| 3 isolations | 55.76 | 3.079★ |
| 3 isolations + 2 denied tags | 66.61 | 3.209★ |

**The denied tag is the one beat that is supposed to take energy out of the building.** The
room going quiet and frustrated is stored energy, not lost energy, and it comes back bigger
than another isolation would have made it. It also does a second job: it resets the crowd's
patience.

**A long heat is good; an unbroken one is not.** The engine punishes a *run* of isolations
with no hope spot, never the count — because a big match is one that adds a second
heat/comeback cycle, not one that keeps the beating short. Eight isolations in a row rate well
below three; eight punctuated by denied tags rate above both. Past the room's patience the
commentary tells you: duelling chants, the crowd talking amongst itself, a beach ball.

### Who takes the fall

The result is not a team result. Whoever scored the fall and whoever ate it take the full
swing; their partners take **50%** of a win and **35%** of a loss. That asymmetry is the
point — it makes putting the fall on your star's partner a real way to protect the star, and
it still costs something, so it stays a decision.

Who is legal for the finish is decided by the tags you book. Putting your star in on the hot
tag rather than your rookie is worth about half a star on its own.

### Teams

Two singles wrestlers on the same side and a standing team are different acts. `TagTeam`
carries **chemistry**, built from matches worked together and decayed when they stop. It makes
tandem offence land better, and it makes the pair read to a crowd as one act — which is what
lets a strong partner carry a weak one, and why the tag division is where you elevate somebody.

### Tag titles

Held and lost jointly. A tag belt competes for the same finite pool of audience attention as
every other title, so adding one dilutes the singles belts exactly as another singles belt
would.

---

## The Rating System

After execution the engine produces a star rating (0–5★) from three components, weighted
by what the brief said the match was (an even contest shown):

| Component | Weight | Driven by |
|---|---|---|
| Technical | 35% | Ring skills for the style being worked, the opponent's selling, ring psychology |
| Storytelling | 30% | Connection, psychology, feud intensity, beat sequencing |
| Crowd | 35% | Crowd energy arc, capped by how much this audience cares about these two, then scaled by how present the room actually was |

Three adjustments then apply:

- **Finish quality**, ±10 points. If momentum doesn't favour the booked winner when the
  finish lands, the finish is *unearned* and its technical and storytelling contributions
  are cut by 45%.
- **Variety**, ±5 points. Measured as distinct beat types over total beats. A four-beat
  match using four types is fully varied; a twelve-beat match using four types is not.
- **Type coherence**, ±8 points. Whether the beat mix has an identity at all, measured
  against what the brief said the match was.
- **Expectation**, roughly +6 / −9 points. What the match *promised* — read off the
  stipulation, the feud, the bodies in the ring and whether a belt is on the line — against
  what was booked. Serving the room pays and defying it costs, but the cost is discounted by
  how well these particular performers can talk a crowd round, so the same defiant booking is
  a triumph for one pair and a disaster for another. A plan built by hand promised nothing
  and is not graded on it.

### The performer model

Every wrestler resolves to a set of factors before the bell, each centred on 1.00 for a
competent main-roster regular. Beat handlers multiply by the factors relevant to what the
beat is doing, so two wrestlers with the same overall skill produce different matches.

| Factor | From | Drives |
|---|---|---|
| Connection | Effective overness (stock + momentum), gimmick appeal, **ring presence** (charisma, plus or minus their edge) | Crowd reaction on every beat, and the crowd ceiling |
| Workrate | Ring skill for the style being worked | Technical score |
| RingPsych | Psychology, **RingIQ** | Storytelling, whether the match hangs together |
| Selling | **Selling** | How good the *opponent's* offence looks |
| Resilience | **Toughness** | Near-fall credibility |
| Conditioning | **Stamina** | Late-match fade; long matches punish poor conditioning |
| Athleticism | **Agility**, **Speed** | High spots, comebacks, hot openings |
| Power | **Strength**, **Size** | Powerhouse and brawling offence, super-finishers |

The bolded stats were read zero times by the match engine before this model existed.

**Crowd energy mechanics:**
- Starts from average popularity, a "both-over bonus", and the pair's Connection.
- **Has a per-pairing ceiling.** Two people the audience is not invested in cannot reach a
  main-event reaction no matter how the match is booked. Craft raises the ceiling a little;
  it cannot substitute for the crowd already caring who you are. Asking for a long match
  from two poorly-conditioned wrestlers lowers it further.
- Gains compress as the crowd approaches its ceiling — the last 20 points of a reaction are
  much harder to buy than the first 20.

**What kind of reaction, not just how much.** Energy is one number and it cannot tell a room
holding its breath from a room that has stopped caring — so alongside it the engine keeps a
profile: **pop, heat, tension, silence and go-away heat.**

- **Boos are engagement.** A crowd booing somebody it wants beaten is present, and the
  face-in-peril structure runs on exactly that. Heat counts towards investment; go-away heat
  does not.
- **The two quiet rooms are separated.** A denied tag reads as tension — the held breath. An
  overworked heat sequence reads as go-away heat. Both take energy out of the building and
  they mean opposite things.
- **Silence is the failure state.** The crowd component is multiplied by how present the room
  was: a dead building keeps 70% of it, a room there all night gains 6%. The asymmetry is the
  point — being ignored costs far more than being loved pays.
- **Booking, not just casting.** Showing the crowd the same beat four times costs their
  attention however over the wrestlers are, and what it costs is recorded as go-away heat
  rather than as silence.
- Decays 3% naturally between every beat.
- Comebacks from deep momentum deficits earn a larger pop (`earnedBonus` scales with deficit).

**Repetition and fatigue.** Each beat type retains less of its value every time it is
repeated in a match (heat segments 68%, rest holds 60%, near-falls 85%, third-party
run-ins 55%). Technical score decays more slowly than crowd reaction — repeated limb work
is a story, a third identical brawl is not. Past the fifth beat, contributions taper
according to both wrestlers' conditioning. Together these mean **more beats is not a
strategy**: a repeated-beat plan peaks and then declines.

**Crowd disposition** is not simply alignment. It is calculated from popularity and per-fan-group `AppealRatings` on the wrestler's gimmick. A heel with massive nostalgia appeal (e.g. Hulk Hogan at WrestleMania X8) reads as high-disposition and gets massive reactions — exactly as the Toronto crowd gave him.

---

## Wrestlers

Seventy-six wrestlers ship in `Wrestlers.json` — 38 in the women's division, 38 in the
men's, each division spanning all five card positions.

The spread is deliberate. An earlier roster clustered everyone between popularity 70–95
and skill 2.83–3.82, which used a quarter of each stat's range and made every match rate
roughly the same regardless of who was in it. The shipped roster now spans popularity
23–96, charisma 1.6–4.9 and psychology 44–96, and `RosterAttributes_UseMostOfTheirLegalRange`
fails the build if that compresses again.

It is built around archetypes the engine can tell apart:

| Wrestler | The idea | Reads as |
|---|---|---|
| Becky Lynch | Elite at everything | Top of the card on every axis |
| Shayna Baszler | Best pure worker, cannot connect | High Technical score, flat crowd |
| Chad Gable | Elite technician nobody pushes | 48% better ring work than LA Knight, far smaller reaction |
| LA Knight | Pure charisma, limited in-ring | Big crowd, thin Technical score |
| Randy Orton | Veteran: elite psychology, spent body | Excellent short, fades in a marathon |
| Bron Breakker | Freak athlete, green psychology | The inverse of Orton |
| Ricochet | Elite aerial athlete, weak promo | Carries a Spotfest, not a Storytelling match |
| Otis | Comedy act | Appeal well above his workrate |
| Von Wagner | Bottom of the card on every axis | The roster's floor |

Each wrestler has:

**Ring Skills** (1–5 each)
- HighFlyer, Grappler, Powerhouse, Technical, Brawler, Striker

**Mental Attributes** (0–100)
- Psychology, Selling, RingIQ, Toughness

**Gimmick**
- Name, Type (Monster, Anti-Hero, Showman, etc.), Tone (Serious, Comedic, Cryptic…)
- Alignment (Face / Heel / Tweener)
- Fan Group Appeal ratings — determines crowd disposition independently of alignment
- Freshness (0.0–1.0, decays with use)

**Other**
- Overness (0–100), Momentum (−100…+100), Charisma (0–5), Wrestling Style, Division, Moveset, Signatures
- Traits and experience, and the four skills shown as stars — see [the wrestler model](docs/wrestler-model.md)
- Rivalries on ten levels, with freshness, themes, what fans want and a record book — see [rivalries](docs/rivalries.md)

`CardPosition` (Main event → Enhancement) is derived from popularity rather than stored,
so it can never drift out of sync. The booking screens group by it.

---

## Playing on a phone

The web build is designed for mobile, not merely shrunk to fit.

- **Navigation moves to the thumb.** Below 820px the top nav is replaced by a fixed
  bottom tab bar. The top of a phone screen is the hardest place to reach.
- **The wizard footer sticks.** Back/Next sit above the tab bar in the match and segment
  builders, so you never scroll past a nine-beat sheet to advance. Browse screens do not
  get the sticky treatment — a lone "Main menu" button is not worth 60px of screen.
- **Touch targets are 44px minimum.** Buttons, chips, picks and the beat editor's controls.
- **Form controls are 16px+.** Anything smaller makes iOS Safari zoom the viewport on
  focus and never zoom back out.
- **Hover styles are gated behind `(hover: hover)`.** On touch, `:hover` latches after a
  tap — an ungated rule leaves the button you just pressed stuck in its hover state, and
  made an unselected card look selected.
- **Wide tables become cards.** The roster's two 10-column tables are unusable in a 360px
  scroll jail, so below 640px they are replaced by a grouped card list with expandable
  skill bars.
- **Thirty names need filtering.** Every roster picker has a search box and division
  chips, and groups results by card position.
- **Safe-area insets** are honoured top and bottom for notched devices.

Verified at 390×844 and 320×568 with a scripted audit for horizontal overflow,
sub-44px touch targets and iOS zoom triggers.

---

## Booking a Segment

Segments are how feuds get built. The flow mirrors match booking: pick an archetype,
cast it, then edit the action list.

### Segment templates

| Template | Cast | Stamps |
|---|---|---|
| Ring Promo | 1 | — |
| Backstage Interview | 2 | PersonalInsult |
| Face-to-Face Confrontation | 2 | PersonalInsult |
| Contract Signing | 2 | PersonalInsult, ChampionshipRivalry |
| Championship Celebration | 2 | ChampionshipRivalry, TitleStolen |
| Surprise Return | 2 | — |
| Betrayal | 2 | Betrayal |
| Post-Match Beatdown | 2+ | — |
| Faction Dominance | 2+ | FactionConflict |
| Crowd Brawl | 2 | — |
| Authority Announcement | 2+ | ManagerConflict |

Or build from scratch and assemble actions yourself from the **action library**:
Cut a Promo, Trash Talk, Issue a Challenge, Interrupt, Stand Tall, Blindside Attack,
Weapon Shot, Run-In, Turn on a Partner.

### Segment mechanics

- **Charisma** drives talking segments; it does nothing for a run-in.
- **Location** is a real modifier — Crowd ×1.10, Ring ×1.00, ParkingLot ×0.90,
  Backstage ×0.85, GMOffice ×0.80.
- **Scripted vs unscripted** is a trade-off: unscripted gets a ×1.15 rawness bonus
  but risks a botch, resisted by Psychology. A botch costs impact, heat, *and* popularity.
- **Storyline injuries** come from physical actions and are resisted by the target's
  Toughness. One stamps `InjuryAngle` on the feud. These are angles, not medicine — the
  real injury model that takes a wrestler off the roster lives in `InjuryRisk` and only
  matches can cause it.
- **Heat** = action heat + charisma-scaled verbal heat + half the crowd reaction.
  A turn generates the most of anything in the game.

---

## Booking a Show

**Book a Show** assembles a card of matches and segments in any order, on a shared
runtime budget, and runs the whole thing through the real engines.

```
    #  ITEM                                      KIND      MIN
    ──────────────────────────────────────────────────────────
    1  Rhea Ripley vs Charlotte Flair            Match      22
    2  Rhea Ripley Betrays Charlotte Flair       Segment     3
    3  Becky Lynch vs Asuka                      Match      18
    ──────────────────────────────────────────────────────────

  Runtime  █████░░░░░░░░░░░░░░░  43 / 180 min   137 left

  [M]atch   [S]egment   [U]p   [D]own   [R]emove   [G]o   e[X]it
```

- **Position matters** — slot #1 is the opener (×1.2), the last slot is the main event (×1.5).
- **Fatigue** — two items of the same kind back to back take ×0.85. Flagged amber on the sheet.
- **Crowd mood** carries between items: a hot crowd lifts what follows, a flat one drags it down.
- **Runtime** — going over `TotalDurationMinutes` costs up to 35% of the overall score.
- Everything on the card deposits into the feud book, so a beatdown in segment 2
  is worth more heat by the time you book the rematch.

---

## Project Structure

```
WrestlingSim.Core/                  — the engine. No UI, no I/O assumptions.
├── Engine/
│   ├── MatchEngine.cs          — Executes a MatchPlan, returns MatchEngineResult
│   ├── MatchEngineState.cs     — Mutable crowd energy + momentum state during execution
│   ├── BeatLibrary.cs          — Catalogue of all named beat templates
│   ├── MatchStructureLibrary.cs — Seven preset match structures
│   ├── HeatEconomy.cs          — What a win is worth, and to whom; momentum decay
│   ├── SegmentSimulator.cs     — Executes a Segment, returns SegmentResult
│   ├── SegmentActionLibrary.cs — Catalogue of named segment actions
│   ├── SegmentTemplateLibrary.cs — Eleven preset segment archetypes
│   ├── FeudBook.cs             — Session feud store; the segment↔match connector
│   ├── ShowSimulator.cs        — Full card execution on ICardItem
│   └── MatchSimulator.cs       — Legacy match simulator (no longer on any path)
├── Persistence/
│   ├── SaveGame.cs             — Serialisable form of a career (people referenced by id)
│   └── SaveSerializer.cs       — Career ⇄ save JSON, rebinding against the shipped roster
├── Models/
│   ├── World/
│   │   ├── Career.cs           — A save: promotion, clock, roster, feuds, teams, calendar
│   │   ├── TagTeam.cs          — A standing team: members, tenure, chemistry and its decay
│   │   ├── Promotion.cs        — Name + tier, and the constraints tier derives
│   │   ├── ShowDefinition.cs   — A recurring show and its recurrence maths
│   │   └── ScheduledShow.cs    — A show on the calendar, its card and its result
│   ├── Wrestler.cs             — Core wrestler model
│   ├── Gimmick.cs              — Character, alignment, fan appeal
│   ├── RingSkills.cs           — Six-skill matrix + scoring
│   ├── ICardItem.cs            — Uniform view of anything on a show card
│   ├── BookedMatch.cs          — A MatchPlan sitting on a card
│   ├── Show.cs / ShowResult.cs — Card, runtime budget, per-item results
│   ├── Segment/
│   │   ├── Segment.cs          — Cast, actions, location, history tags
│   │   ├── SegmentAction.cs    — A single beat of a segment
│   │   ├── SegmentActionTemplate.cs — Named, reusable action archetype
│   │   ├── SegmentTemplate.cs  — Named, reusable segment archetype
│   │   └── SegmentResult.cs    — Engine output for one segment
│   ├── MatchPlan/
│   │   ├── MatchPlan.cs        — The booker's plan: two sides + beats + feud
│   │   ├── MatchSide.cs        — One side of a match: one wrestler, or a team
│   │   ├── MatchBeat.cs        — A single beat (type, control, intensity, duration)
│   │   ├── BeatTemplate.cs     — Named, reusable beat archetype
│   │   ├── MatchStructure.cs   — Named preset beat sequence
│   │   ├── Feud.cs             — Feud state between two wrestlers
│   │   ├── FeudalResonance.cs  — Contextual feud amplifier on individual beats
│   │   ├── BeatResult.cs       — Engine output for a single beat
│   │   └── MatchEngineResult.cs — Full match output with star rating
│   └── Person/
│       ├── MentalAttributes.cs
│       └── PhysicalAttributes.cs
├── Enums/
│   ├── BeatEnums.cs            — BeatType, BeatControl, BeatIntensity, BeatDuration
│   ├── FeudEnums.cs            — FeudIntensity, FeudHistoryTag, FeudalResonanceType
│   └── ...
└── JSON/                           — Roster, moves, signatures (also embedded)

WrestlingSim/                       — terminal front end
├── UI/
│   ├── MainMenu.cs             — Main menu rendering
│   ├── ConsoleUi.cs            — Shared console rendering + input helpers
│   ├── MatchBookingFlow.cs     — Guided match-booking UI + beat editor
│   ├── SegmentBookingFlow.cs   — Guided segment-booking UI + action editor
│   └── ShowBookingFlow.cs      — Card assembly, reordering, runtime budget
└── Program.cs

WrestlingSim.Web/                   — browser front end (Blazor WebAssembly)
├── Screens/
│   ├── LandingScreen.razor     — Out-of-save front door: new / continue / import
│   ├── NewSaveScreen.razor     — Name the promotion, pick the tier
│   ├── DashboardScreen.razor   — In-save home: date, next show, feuds, history
│   ├── CalendarScreen.razor    — Month grid; schedule and open shows by date
│   ├── ShowsScreen.razor       — Manage the recurring show definitions
│   ├── BookShowScreen.razor    — Book and run a scheduled show; its result
│   ├── MainMenuScreen.razor    — Exhibition hub + live feud summary
│   ├── RosterScreen.razor      — Roster and ring-skill tables
│   ├── FeudsScreen.razor       — Feud book with unlocked-beat hints
│   ├── MatchScreen.razor       — Match wizard + scorecard + play-by-play
│   ├── SegmentScreen.razor     — Segment wizard + outcome
│   └── ShowScreen.razor        — Card sheet, runtime budget, show result
├── Shared/
│   ├── Shell.razor             — Top bar and screen dispatch
│   ├── MatchBuilder.razor      — Reusable 5-step match builder + beat editor
│   ├── SegmentBuilder.razor    — Reusable 3-step segment builder + action editor
│   ├── PlayByPlay.razor        — Beat-by-beat commentary
│   ├── FeudUpdates.razor       — What a booking did to each feud
│   ├── Stars.razor / Meter.razor — Rating and bar primitives
│   └── ConsoleUi-equivalent styling in wwwroot/css/app.css
├── Services/
│   ├── GameState.cs            — App state: mode, the open career, navigation
│   ├── SaveStore.cs            — localStorage autosave + export/import
│   └── SaveHeader.cs           — Cheap header read for listing saves
├── Shared/
│   ├── StateComponent.cs       — Base for screens that re-render on state changes
│   └── ShowDefinitionEditor.razor — One recurring show as a form (wizard + Shows screen)
└── wwwroot/                    — index.html, app.css, .nojekyll

WrestlingSim.Tests/
├── MatchEngineTests.cs         — Match engine tests incl. real-world match recreations
├── MatchSideTests.cs           — The sides abstraction, and singles equivalence
├── TagMatchTests.cs            — The tag formula: the hot-tag charge and what buys it
├── TagMatrixTests.cs           — Distribution audit across every tag structure
├── TagTeamTests.cs             — Chemistry: how it builds, decays and reads
├── TagConsequenceTests.cs      — Heat split, side-keyed feuds, tag titles
├── BeatLibraryTests.cs         — Beat library catalogue and round-trip tests
├── MatchStructureLibraryTests.cs — Structure preset tests
├── SegmentSimulatorTests.cs    — Botch, injury, overness, location, heat
├── SegmentLibraryTests.cs      — Every template builds, casts and simulates
├── FeudBookTests.cs            — Heat thresholds, tag stamping, pair keying
├── ShowSimulatorTests.cs       — Card rules + the end-to-end booking loop
├── CareerTests.cs              — The clock, the calendar, tier-derived constraints
├── HeatEconomyTests.cs         — Status transfer, decay curves, the stock/flow split
├── ShowDefinitionTests.cs      — Recurrence maths, materialisation, resync and retire
├── SaveSerializerTests.cs      — Save round-trips, including reference identity
└── TestRoster.cs               — Shared wrestler factory
```

---

## The Wrestling Operations Reference

`docs/wrestling-reference/` is a 31-document description of **how the professional wrestling
business actually works** — how promotions are run, who does what and what makes them good
or bad at it, who gets hired and fired and when, how many shows get run and why, what
audiences respond to, why performers get hot and cold, why brand splits work or fail, and
where a promotion stops succeeding on merit and starts coasting on cultural inertia.

It exists so that "X should work like real life" has a standing answer that neither a human
nor an AI session has to go and re-derive. Most chapters end with a **Sim implications**
section relating the industry reality back to this engine; the gap analysis and suggested
build order live in [31-sim-mapping.md](docs/wrestling-reference/31-sim-mapping.md).

Start at [docs/wrestling-reference/README.md](docs/wrestling-reference/README.md).

---

## Design Notes

**Why beats instead of a probability roll?** A single-roll match simulator can tell you who won. A beat-based simulator can tell you *how* it went — which is what wrestling actually is. The booker controls the narrative; the engine scores how well it landed with the crowd.

**The "cool heel" problem is modelled.** When a high-disposition heel (e.g. Brock Lesnar) controls the heat segment, `tensionFactor` is low because the crowd isn't generating "save the face" heat. This is why Roman vs Brock WM34 rates around ★★★ even with objectively good execution — the crowd never invested in the story the booker was trying to tell.

**Near-falls have diminishing returns by design.** The third Shock Kickout in a match will never land as hard as the first. If you want to maximise a near-fall sequence, save your biggest one for last.

**The finish must be earned.** If momentum doesn't favour the booked winner when the finish lands, the rating takes a 45% penalty to finish quality. Book your match so the right person has the advantage going into the finish.

---

## Running Tests

```bash
dotnet test
```

Singles behaviour is held byte-identical across the tag-match work by an equivalence harness
described in [docs/tag-matches-design-record.md](docs/tag-matches-design-record.md) — 48,720 matches
covering every structure, match type, roster pairing and familiarity level, comparing per-beat
deltas *and the commentary text*, which is the canary for a changed RNG draw order.

The test suite includes recreations of real-world matches to validate the engine:

- **Goldberg vs Brock — WM20** — Should rate ★¼ (crowd checked out, both turned)
- **Roman vs Brock — WM34** — Should rate ★★★¼ (cool heel problem, no crowd investment)
- Both matches are also re-booked with different beat sequences to demonstrate how a better plan changes the rating.
- **Taker vs HBK WM25** beat coverage verified against the full 14-beat match structure.
