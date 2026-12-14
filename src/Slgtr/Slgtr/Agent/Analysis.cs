namespace Slgtr.Agent;

public sealed class AnalysisResult
{
    public List<ThreadAnalysis> Threads { get; set; } = [];
}

public sealed class ThreadAnalysis
{
    public string Id { get; set; } = "";
    public bool ExpectsAction { get; set; }
    public bool IsFyi { get; set; }
    public string Action { get; set; } = "";
    public string? DeadlineTime { get; set; }
    public string Language { get; set; } = "";
}
