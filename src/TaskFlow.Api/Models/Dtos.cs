using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Api.Models;

public record CreateTaskRequest(
    [property: Required, StringLength(120, MinimumLength = 3)] string Title,
    [property: StringLength(1000)] string? Description,
    TaskPriority Priority = TaskPriority.Medium,
    DateOnly? DueDate = null);

public record UpdateTaskRequest(
    [property: Required, StringLength(120, MinimumLength = 3)] string Title,
    [property: StringLength(1000)] string? Description,
    TaskPriority Priority,
    TaskStatus Status,
    DateOnly? DueDate);

public record UpdateStatusRequest(TaskStatus Status);

public record TaskResponse(
    int Id,
    string Title,
    string? Description,
    TaskPriority Priority,
    TaskStatus Status,
    DateOnly? DueDate,
    bool IsOverdue,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static TaskResponse From(TaskItem t, DateOnly today) => new(
        t.Id, t.Title, t.Description, t.Priority, t.Status, t.DueDate,
        t.DueDate is { } due && due < today && t.Status != TaskStatus.Done,
        t.CreatedAt, t.UpdatedAt);
}

public record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public record TaskStats(int Total, int Todo, int InProgress, int Done, int Overdue);
