namespace Narrative;

/// <summary>Whether something was written, followed mechanically, or was worked out.</summary>
public enum TraceKind { Authored, Mechanical, Inferred, Considered }

/// <summary>One rule firing (or being considered and not firing), with what it looked at.</summary>
public sealed record Trace(string Rule, TraceKind Kind, string Who, string Text, double Value, int[] Evidence);

public sealed record TieChange(string From, string To, Feeling Feeling, double Before, double After, string Why);

public sealed class AudienceNote
{
    public bool Saw { get; set; }
    /// <summary>0–1 each. How much it moved the people watching, by what they come for.</summary>
    public double StoryFans { get; set; }
    public double SportFans { get; set; }
    /// <summary>−1 to 1. Boos can be exactly what was wanted, so this is not a verdict.</summary>
    public double Approval { get; set; }
    public double Satisfaction { get; set; }
    public List<Reading> Reads { get; set; } = [];
    public List<string> Says { get; set; } = [];
}

public sealed class Report
{
    public StoryEvent Event { get; set; } = null!;
    /// <summary>Why it could not happen at all. Null when it did.</summary>
    public string? Impossible { get; set; }
    public string Summary { get; set; } = "";
    public string Coherence { get; set; } = "";
    public List<string> Direct { get; } = [];
    public List<Trace> Traces { get; } = [];
    public List<TieChange> Ties { get; } = [];
    public List<string> Goals { get; } = [];
    public List<Grievance> Grievances { get; } = [];
    public List<Question> Opened { get; } = [];
    public List<Question> Closed { get; } = [];
    public List<Reaction> Reactions { get; } = [];
    public AudienceNote Crowd { get; } = new();
}
