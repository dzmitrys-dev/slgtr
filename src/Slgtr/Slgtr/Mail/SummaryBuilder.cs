using Slgtr.Agent;
using Slgtr.Contracts;

namespace Slgtr.Mail;

/// <summary>Turns threads plus the model's analysis into the view model: tasks nearest first, FYI separately.</summary>
public static class SummaryBuilder
{
    public static Summary Build(IReadOnlyList<MailThread> threads, IReadOnlyList<ThreadAnalysis> analysis, RunInfo run)
    {
        var byKey = analysis.GroupBy(a => a.Id).ToDictionary(g => g.Key, g => g.Last());
        var firstReceived = threads.ToDictionary(t => t.Key, t => t.Emails[0].ReceivedAt);

        var tasks = new List<TaskItem>();
        var fyi = new List<FyiItem>();

        foreach (var thread in threads)
        {
            if (!byKey.TryGetValue(thread.Key, out var entry))
            {
                continue;
            }

            var deadline = Deadlines.Resolve(thread.Emails, Deadlines.TryParse(entry.DeadlineTime));
            var action = entry.Action.Trim();

            if (entry.ExpectsAction && !entry.IsFyi)
            {
                tasks.Add(new TaskItem(
                    thread.Key, thread.Subject, thread.From, entry.Language, action,
                    deadline.Current, deadline.Previous, thread.Emails.Count));
            }
            else
            {
                fyi.Add(new FyiItem(thread.Key, thread.Subject, thread.From, entry.Language, action, thread.Emails.Count));
            }
        }

        return new Summary(
            [.. tasks.OrderBy(t => t.Deadline ?? TimeOnly.MaxValue).ThenBy(t => firstReceived[t.Key])],
            [.. fyi.OrderBy(f => firstReceived[f.Key])],
            run);
    }
}
