using Slgtr.Contracts;

namespace Slgtr.Client.Services;

/// <summary>One scheduled reminder. <see cref="Fired"/> turns true when it is time to show it.</summary>
public sealed record ReminderItem(Guid Id, string Key, string Subject, string Action, TimeOnly? Deadline, DateTimeOffset DueAt, string? DeadlineLabel = null)
{
    public bool Fired { get; internal set; }
}

/// <summary>
/// Reminders live in the browser, not on the server: the host may put the server to sleep between the click
/// and the notification, the open window never sleeps.
/// </summary>
public sealed class ReminderService
{
    public static readonly TimeSpan Delay = TimeSpan.FromSeconds(30);

    private readonly List<ReminderItem> _items = [];

    /// <summary>Raised on the timer thread; the UI marshals it with InvokeAsync.</summary>
    public event Action? Changed;

    public IReadOnlyList<ReminderItem> Items => _items.ToArray();

    public bool IsScheduled(string key) => _items.Any(i => i.Key == key && !i.Fired);

    public void Schedule(TaskItem task, string? deadlineLabel = null)
    {
        var item = new ReminderItem(Guid.NewGuid(), task.Key, task.Subject, task.Action, task.Deadline, DateTimeOffset.Now.Add(Delay), deadlineLabel);
        _items.Add(item);
        Changed?.Invoke();
        _ = FireAsync(item);
    }

    public void Dismiss(Guid id)
    {
        _items.RemoveAll(i => i.Id == id);
        Changed?.Invoke();
    }

    /// <summary>Drops reminders that have not fired yet: they belong to a summary that is no longer on screen.</summary>
    public void CancelPending()
    {
        if (_items.RemoveAll(i => !i.Fired) > 0)
        {
            Changed?.Invoke();
        }
    }

    private async Task FireAsync(ReminderItem item)
    {
        await Task.Delay(Delay);
        if (!_items.Contains(item))
        {
            return;
        }

        item.Fired = true;
        Changed?.Invoke();
    }
}
