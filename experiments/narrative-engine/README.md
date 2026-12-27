# Emergent narrative engine: an isolated experiment

Can wrestling stories come out of who people are and what has happened to them, without anybody writing the storylines? This folder tries it, and writes down where it fails.

It is not part of the game. Nothing in `WrestlingSim.*` refers to it, it is not in `WrestlingSim.sln`, it does not read or write saves, and the public site does not build it.

**Short answer:** the part that works out what an event meant is worth building on. The part that proposes what to do next is useful and repetitive. The part that would run on its own is not ready. See [the recommendation](docs/05-recommendation.md).

## Running it

Needs the .NET 8 SDK. From this folder:

```
dotnet test -c Release                                        # 134 tests, about ten seconds
dotnet run --project src/Narrative.Experiments -c Release     # rewrites everything in results/
dotnet run --project src/Narrative.Experiments -c Release -- results 3 4     # only experiments 3 and 4
```

There is no network, no language model and no randomness without a seed. The same inputs and seed give the same files, apart from the timings in experiment 9.

## What is here

| | |
| --- | --- |
| `src/Narrative.Engine` | The engine. No dependencies beyond .NET |
| `src/Narrative.Experiments` | The authored inputs, the self-running sandbox, the benchmarks |
| `tests/Narrative.Tests` | Principles, random-play properties, one-change-at-a-time counterfactuals |
| `results/` | What the engine printed. Not edited by hand. The two `00-` files are from before any tuning |
| `docs/` | [Repository assessment](docs/01-repository-assessment.md) · [Architecture and rules](docs/02-architecture-and-rules.md) · [Results](docs/03-results.md) · [Failures](docs/04-failures.md) · [Recommendation](docs/05-recommendation.md) · [Decision log](docs/decisions.md) · [Lab wireframe](docs/wireframe/index.html) |

## Not built

The interactive laboratory. The brief asks for a wireframe to be agreed first. It is drawn and waiting.
