using System.Text.Json.Serialization;

namespace Tadreebi.Models;

public enum TaskState { Suggested, InProgress, Completed, Ignored }

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";

    /// <summary>التخصص الجامعي (أي مجال: أعمال، تقنية، لغات، هندسة، صحة...).</summary>
    public string? Major { get; set; }

    /// <summary>المهارات الجامعية. فارغة مع NoUniversitySkills = true إذا اختار "لا يوجد".</summary>
    public bool NoUniversitySkills { get; set; }
    public List<string> UniversitySkills { get; set; } = new();

    public bool NoTrainingPlace { get; set; }
    public string? TrainingPlace { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public List<WeeklyEvaluation> Weeks { get; set; } = new();
    public List<TaskItem> Tasks { get; set; } = new();
    public int NextTaskId { get; set; } = 1;

    /// <summary>مستوى كل مهارة (0-100) من تقييمات المهام.</summary>
    public Dictionary<string, int> SkillScores { get; set; } = new();
    public string? LastAnalysis { get; set; }
    public List<ChatMessage> Chat { get; set; } = new();

    [JsonIgnore] public WeeklyEvaluation? Draft => Weeks.FirstOrDefault(w => !w.IsSubmitted);
    [JsonIgnore] public IEnumerable<WeeklyEvaluation> SubmittedWeeks => Weeks.Where(w => w.IsSubmitted).OrderBy(w => w.Week);
    [JsonIgnore] public int CurrentWeekNumber => Weeks.Count(w => w.IsSubmitted) + 1;

    [JsonIgnore]
    public TaskItem? NextTask =>
        Tasks.FirstOrDefault(t => t.State == TaskState.InProgress)
        ?? Tasks.FirstOrDefault(t => t.State == TaskState.Suggested);

    [JsonIgnore]
    public IEnumerable<TaskItem> CompletedTasks =>
        Tasks.Where(t => t.State == TaskState.Completed && t.Result != null)
             .OrderBy(t => t.SubmittedOn).ThenBy(t => t.Id);

    [JsonIgnore]
    public int? AverageScore => CompletedTasks.Any()
        ? (int)Math.Round(CompletedTasks.Average(t => t.Result!.Overall))
        : null;
}

public class WeeklyEvaluation
{
    public int Week { get; set; }
    public string? Accomplished { get; set; }
    public List<string> Skills { get; set; } = new();
    public string? Difficulties { get; set; }
    public int Rating { get; set; }
    public bool IsSubmitted { get; set; }
    public DateOnly? SubmittedOn { get; set; }
}

public class ChatMessage
{
    public string Role { get; set; } = "user"; // user | assistant
    public string Text { get; set; } = "";
    public List<string> Attachments { get; set; } = new();
    public DateTime AtUtc { get; set; } = DateTime.UtcNow;
}

public record UploadedFile(string Name, long Size);

public record Criterion(string Name, int Percent);

public class TaskResult
{
    public int Overall { get; set; }
    public List<Criterion> Criteria { get; set; } = new();
    public string AiNotes { get; set; } = "";
}

public class TaskItem
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Level { get; set; } = "";       // متوسط
    public string LevelBadge { get; set; } = "";  // متوسطة
    public int Hours { get; set; }
    public string Skill { get; set; } = "";
    public string Type { get; set; } = "";
    public string SkillsText { get; set; } = "";
    public bool Recommended { get; set; }
    public List<string> Goals { get; set; } = new();
    public List<string> Instructions { get; set; } = new();
    public List<string> CriteriaNames { get; set; } = new();
    public TaskState State { get; set; } = TaskState.Suggested;
    public List<UploadedFile> Files { get; set; } = new();
    public DateOnly? SubmittedOn { get; set; }
    public TaskResult? Result { get; set; }
}
