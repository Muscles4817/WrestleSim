# Results

The files in [`results/`](../results) are engine output. The comments here are written by hand.

| Experiment | What came out | Verdict |
| --- | --- | --- |
| [1 Ordinary booking](../results/01-ordinary-booking.md) | Clean losses left no grievances. After Aftershock the ideas are King sending somebody after Wolfe, Wolfe challenging King, Wolfe going after Steele, Mercer against Wolfe, and Vega asking Mercer for help | Works. Cole confronting King does **not** come up: being passed over once was not enough. It was not tuned in |
| [2 Two mentors](../results/02-competing-mentorships.md) | Vega turns Saint down 51 %, questions him 40 %. After Mercer lets him down three times he accepts 39 %. Mercer's real injury changes nothing. Five endings can all be booked, each with a note on how believable it is | Works, with a weakness: loyalty swamps ambition and losing |
| [3 Faction loyalty](../results/03-faction-loyalty.md) | Same order, different Cole: obeys 9 % as he is, 53 % if loyal to King, 75 % if afraid, practically never if close to Cross | Works. Refusing does not make him leave |
| [4 One attack, seven contexts](../results/04-one-attack-seven-contexts.md) | Hostility, betrayal, protection, provocation, mistaken retaliation, or simply unexplained | Works, including the audience missing that the grudge was a mistake |
| [5 Secrets](../results/05-secrets-and-claims.md) | Lies change minds and not facts. When the lie falls, the grievance falls and turns on the liar | Works, for six kinds of fact only |
| [6 History](../results/06-historical-continuity.md) | A betrayal is still there ten years on, at .14 of relevance. A criticism is gone within 26 weeks. An apology brings the old wrong back | Works. See the failure on lasting resentment |
| [7 Stability](../results/07-stability.md) | Two years of ordinary booking, ten seeds: 0 to 2 grievances, no betrayals, nobody changes sides | Works |
| [8 Left to itself](../results/08-autonomous-sandbox.md) | Different seeds share 11 % of exact events but 56 % of the shapes. Over two years Cole walks out on the Syndicate in 4 worlds of 12, by himself | Mixed. See below |
| [10 Compound segments](../results/10-compound-segments.md) | Stipulations bind whoever loses. Praise and a gift make the attack a worse betrayal | Mixed. A reveal first makes it a *lesser* one |
| [11 Sensitivity](../results/11-sensitivity.md) | All 159 table numbers shaken at random by up to 40 %, 60 times: most findings hold every time | Good. The exact order of ideas, and whether a betrayal outranks "unexplained", depend on the numbers |

## The best thing it did

Cole leaving. Seed 1, week 85, and nobody wrote it: King keeps telling Cole to go after Cross, his old partner. Cole stands in the way, stalls, walks off, refuses. King answers by denying him an opportunity and naming the refusal. Ten weeks later Cole walks out. The full trail is in [experiment 8](../results/08-autonomous-sandbox.md). No rule mentions a faction breaking up.

Shuffle everybody's personality and goals and it goes away. King ordering Cole appears in 16 of 20 runs normally and 3 of 20 shuffled, so it follows the minds and not the names.

## Performance

Desktop .NET 8 on a four-core Linux container, one thread, one run. **This says nothing direct about a browser or a phone.** Full tables: [experiment 9](../results/09-performance.md).

| Characters | One event | Ideas for one promotion | Ideas considered | Ties read per event | Saved size after a year |
| --- | --- | --- | --- | --- | --- |
| 8 | 0.2 ms | 7 ms | 431 | 107 | 35 KB |
| 100 | 0.4 ms | 46 ms | 2,299 | 260 | 576 KB |
| 500 | 0.3 ms | 48 ms | 2,345 | 275 | 3.0 MB |
| 2,000 | 0.3 ms | 53 ms | 2,120 | 274 | 11.8 MB |

- **An event costs about the same in a world of 2,000 as in a world of 100**, because only people with a tie to it are looked at.
- **Twenty years of history does not slow it.** Open grievances and questions stay level. Saved size for 100 people goes from 576 KB after one year to 1.6 MB after twenty.
- **Ideas are the expensive part.** WebAssembly without ahead-of-time compilation is commonly many times slower than desktop, so this could be a noticeable pause on a phone. It should run on demand or in the background. Nobody has measured it.
- **Saves are the binding limit.** 2,000 characters add 12 MB against today's 8 MB import limit. Only the player's own promotion and its rivals could be kept in full.
- Each event allocates about 100 KB of short-lived memory, which matters more in a browser. It has not been optimised.
- The benchmark worlds are far more hostile than real booking: one in three bookings is an angle, at random.
- One small leak in the design: the check for repeats reads every promotion's last eight weeks, so it grows with the world. It should be kept per promotion.

## Tests

134 pass. They are in three kinds: principles that should hold in any world, random play over 25 seeds with bounds checked after, and counterfactuals that change one thing. None of them asserts a storyline. Writing them found three real faults, listed as 21 to 23 in the [decision log](decisions.md).
