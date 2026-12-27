using Narrative.Experiments;

// Usage: [output directory] [experiment numbers...]   Everything, into ./results, when left out.
if (args is ["long", var weeks]) { LongRuns.Tally(int.Parse(weeks)); return; }
string dir = args.Length > 0 ? args[0] : "results";
var want = args.Skip(1).ToHashSet();
foreach (var (n, run) in new (string, Action<string>)[] { ("1", Scripted.One), ("2", Scripted.Two), ("3", Scripted.Three), ("4", Scripted.Four), ("5", Scripted.Five), ("6", Scripted.Six), ("7", LongRuns.Seven), ("8", LongRuns.Eight), ("9", Performance.Run), ("10", Compound.Run), ("11", Sensitivity.Run) })
    if (want.Count == 0 || want.Contains(n)) run(dir);
