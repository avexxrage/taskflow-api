using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.Models;
using TaskStatus = TaskFlow.Api.Models.TaskStatus;

namespace TaskFlow.Api.Endpoints;

public static class TaskEndpoints
{
    public static RouteGroupBuilder MapTaskEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/tasks").WithTags("Tasks");

        group.MapGet("/", ListTasks).WithName("ListTasks");
        group.MapGet("/stats", GetStats).WithName("GetTaskStats");
        group.MapGet("/{id:int}", GetTask).WithName("GetTask");
        group.MapPost("/", CreateTask).WithName("CreateTask");
        group.MapPut("/{id:int}", UpdateTask).WithName("UpdateTask");
        group.MapPatch("/{id:int}/status", UpdateStatus).WithName("UpdateTaskStatus");
        group.MapDelete("/{id:int}", DeleteTask).WithName("DeleteTask");

        return group;
    }

    private static async Task<IResult> ListTasks(
        AppDbContext db, TimeProvider clock,
        TaskStatus? status, TaskPriority? priority, string? search,
        string? sort, int page = 1, int pageSize = 20)
    {
        if (page < 1 || pageSize is < 1 or > 100)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["paging"] = ["page must be >= 1 and pageSize between 1 and 100."]
            });
        }

        var query = db.Tasks.AsNoTracking().AsQueryable();
        if (status is not null) query = query.Where(t => t.Status == status);
        if (priority is not null) query = query.Where(t => t.Priority == priority);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(t => t.Title.ToLower().Contains(term)
                || (t.Description != null && t.Description.ToLower().Contains(term)));
        }

        query = sort?.ToLowerInvariant() switch
        {
            "duedate" => query.OrderBy(t => t.DueDate == null).ThenBy(t => t.DueDate),
            "priority" => query.OrderByDescending(t => t.Priority == TaskPriority.High)
                               .ThenByDescending(t => t.Priority == TaskPriority.Medium),
            _ => query.OrderByDescending(t => t.Id),
        };

        var total = await query.CountAsync();
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var today = Today(clock);
        return Results.Ok(new PagedResponse<TaskResponse>(
            items.Select(t => TaskResponse.From(t, today)).ToList(), page, pageSize, total));
    }

    private static async Task<IResult> GetStats(AppDbContext db, TimeProvider clock)
    {
        var today = Today(clock);
        var tasks = await db.Tasks.AsNoTracking()
            .Select(t => new { t.Status, t.DueDate }).ToListAsync();
        return Results.Ok(new TaskStats(
            tasks.Count,
            tasks.Count(t => t.Status == TaskStatus.Todo),
            tasks.Count(t => t.Status == TaskStatus.InProgress),
            tasks.Count(t => t.Status == TaskStatus.Done),
            tasks.Count(t => t.Status != TaskStatus.Done && t.DueDate < today)));
    }

    private static async Task<IResult> GetTask(int id, AppDbContext db, TimeProvider clock)
    {
        var task = await db.Tasks.FindAsync(id);
        return task is null ? Results.NotFound() : Results.Ok(TaskResponse.From(task, Today(clock)));
    }

    private static async Task<IResult> CreateTask(
        CreateTaskRequest request, AppDbContext db, TimeProvider clock)
    {
        if (Validate(request) is { } problem) return problem;

        var now = clock.GetUtcNow().UtcDateTime;
        var task = new TaskItem
        {
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            Priority = request.Priority,
            DueDate = request.DueDate,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        return Results.CreatedAtRoute("GetTask", new { id = task.Id }, TaskResponse.From(task, Today(clock)));
    }

    private static async Task<IResult> UpdateTask(
        int id, UpdateTaskRequest request, AppDbContext db, TimeProvider clock)
    {
        if (Validate(request) is { } problem) return problem;

        var task = await db.Tasks.FindAsync(id);
        if (task is null) return Results.NotFound();

        task.Title = request.Title.Trim();
        task.Description = request.Description?.Trim();
        task.Priority = request.Priority;
        task.Status = request.Status;
        task.DueDate = request.DueDate;
        task.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync();
        return Results.Ok(TaskResponse.From(task, Today(clock)));
    }

    private static async Task<IResult> UpdateStatus(
        int id, UpdateStatusRequest request, AppDbContext db, TimeProvider clock)
    {
        var task = await db.Tasks.FindAsync(id);
        if (task is null) return Results.NotFound();

        task.Status = request.Status;
        task.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync();
        return Results.Ok(TaskResponse.From(task, Today(clock)));
    }

    private static async Task<IResult> DeleteTask(int id, AppDbContext db)
    {
        var deleted = await db.Tasks.Where(t => t.Id == id).ExecuteDeleteAsync();
        return deleted == 0 ? Results.NotFound() : Results.NoContent();
    }

    private static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    private static IResult? Validate(object request)
    {
        var results = new List<ValidationResult>();
        if (Validator.TryValidateObject(request, new ValidationContext(request), results, true))
            return null;

        var errors = results
            .SelectMany(r => r.MemberNames.DefaultIfEmpty(string.Empty), (r, m) => (Member: m, r.ErrorMessage))
            .GroupBy(e => e.Member)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage ?? "Invalid value.").ToArray());
        return Results.ValidationProblem(errors);
    }
}
