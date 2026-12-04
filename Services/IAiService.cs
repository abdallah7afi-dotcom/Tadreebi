using Tadreebi.Models;

namespace Tadreebi.Services;

public record AiResult<T>(bool Ok, T? Value, string? Error)
{
    public static AiResult<T> Success(T value) => new(true, value, null);
    public static AiResult<T> Fail(string error) => new(false, default, error);
}

public class SuggestionResult
{
    public string? Analysis { get; set; }
    public List<TaskItem> Tasks { get; set; } = new();
}

public class EvaluationResult
{
    public List<Criterion> Criteria { get; set; } = new();
    public string Notes { get; set; } = "";
    public Dictionary<string, int> SkillScores { get; set; } = new();
}

public interface IAiService
{
    bool IsConfigured { get; }
    Task<AiResult<SuggestionResult>> SuggestTasksAsync(User user, CancellationToken ct);
    Task<AiResult<EvaluationResult>> EvaluateTaskAsync(User user, TaskItem task, IReadOnlyList<Attachment> files, CancellationToken ct);
    Task<AiResult<List<string>>> SuggestMajorSkillsAsync(string major, CancellationToken ct);
    Task<AiResult<string>> ChatAsync(User user, string message, IReadOnlyList<Attachment> files, CancellationToken ct);
}
