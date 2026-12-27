# Architecture and rules

## The idea in one paragraph

An action does not carry a meaning. It gives and takes **stakes**: body, esteem, opportunity, victory, guidance, support, influence, autonomy, belonging, redress, bond, legacy. One table says what each verb gives and takes. One table says what each goal needs. One table says what each role leads people to expect. Everything else reads those three.

```csharp
Verb  -> { stake: amount }      // Attack: target Body -.8, Esteem -.4
Goal  -> { stake: need }        // Recognition: Esteem 1, Opportunity .7, Victory .4
Role  -> { stake: expected }    // Mentor: Body 1, Support .8, Opportunity .4
```

**This is the simplification proposed against the brief.** The brief describes separate machinery for interpreting events, choosing reactions and generating suggestions. Here one motivation function does all three. Read forwards the tables explain an event. Read backwards they find actions somebody would want. The same function scores a reply, scores an idea, and tells the booker how believable their own booking is.

## One event

```
Perform(act)
  Infeasible?      only what is impossible. Out of character is allowed, and said
  Impacts          who gained and lost what, and who is answerable
  Readings         what it could mean, once knowing everything and once as the audience
  Direct effects   titles, membership, roles
  Rules 1 to 8     each proposes changes, with evidence, to a ledger
  Settle ledger    largest cause counts in full, the rest at .3, so nothing is charged twice
  Agreements, questions, memory, crowd
  Reactions        ranked proposals. Nothing is done
```

## State

```csharp
Character { 6 traits, 6 values, goals[], ties{}, memories[<=12], standing 0-100, availability }
Tie       { trust, affection, respect -1..1;  resentment, fear 0..1    // each: now and settled
            depth 0..1, strain 0..1, roles, former roles, moments[<=8] }  // one way, sparse
Grievance { holder, against, nature, events[<=6], weight, rests on which belief, status }
Question  { kind, who, about, weight, whether the audience knows }     // <=3 each, <=12 a promotion
Fact      { what is true }        Belief { what one mind thinks, -1..1 }
Agreement { who is bound, to do or never do what, kept or broken }     // promises and stipulations
```

Dropped or merged from the brief, because nothing needed them apart:

- **Ambition** is how important a goal is. **Patience** is low impulsiveness. **Dependence** never changed a result.
- **Accept, reject, comply, refuse** are one verb with a stance. **Gift, advice, accompaniment** are Help.
- **Leadership** is read from the group, not stored twice.

## Rules

| Rule | In words |
| --- | --- |
| 1, 2 Goals | An event brings a goal nearer or pushes it away. Being passed over is a disappointment, not a wrong |
| 3 Support | Help builds trust, more if it was needed |
| 4 Wrongs | A loss is a wrong only if somebody is to blame, and worse if it breaks an expectation. Small ones collect as strain and spill into one grievance |
| 4b, 4c | Somebody moves in on a place already taken. The same wrong again counts for more, up to a ceiling |
| 5 Evidence | Results move standing. A close loss to somebody better can raise it |
| 6 Conflict | Being close to both sides, or winning in a way you do not hold with |
| 7 Knowledge | Speech changes belief and never truth. Only those who could know are touched |
| 8 Questions | Something left hanging that people would want answered |

## Time and memory

- Nothing sweeps the world weekly. A tie ages when somebody next looks at it.
- A feeling drifts back to its settled value, halving every 20 weeks. An event moves the settled value only as far as it mattered.
- **Significance** is fixed: how much it mattered. **Relevance** is what is left now. Bringing something up restarts it.
- An event is kept only while somebody still counts it among the few things they remember. Four times a year the rest is let go, which is the one pass over the whole world.

## Suggestions

1. Take people something has happened to lately, at most 40.
2. List what is pressing on each: goals, open grievances, and **who is most in their way**.
3. Read the verb table backwards for acts that would supply it, at up to five targets from short lists.
4. Drop anything the character has no real reason to do, however dramatic.
5. Score want, tension, welcome, audience, open question and occasion, less staleness. A big step needs something big to have happened.
6. Pick a varied list. At most a third may be plain matches. One idea may be to leave something alone.

The parts of the score are always shown separately in the results. There is no overall story quality score.

## Assumptions made for you

- The [ACW cast](../src/Narrative.Engine/Worlds.cs) is translated by a fixed key: a named trait is .8, its opposite .2, a named value .8, others .35, goals .85, .7 and .55 in order. Nothing was added.
- The brief does not say who Steele beat for the National title, so it was an unnamed opponent.
- Match results are inputs. The engine does not simulate matches.
- Public events are known to every character.
