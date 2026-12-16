using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using TaskFlow.Api.Models;
using TaskStatus = TaskFlow.Api.Models.TaskStatus;

namespace TaskFlow.Api.Tests;

public class TaskEndpointsTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly TaskFlowFactory _factory = new();
    private readonly HttpClient _client;

    public TaskEndpointsTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    private async Task<TaskResponse> CreateAsync(
        string title, TaskPriority priority = TaskPriority.Medium, DateOnly? due = null)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/tasks", new CreateTaskRequest(title, null, priority, due), Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TaskResponse>(Json))!;
    }

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var response = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Create_ReturnsCreatedWithLocation()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/tasks", new CreateTaskRequest("  Write README  ", "docs", TaskPriority.High), Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var task = await response.Content.ReadFromJsonAsync<TaskResponse>(Json);
        Assert.Equal("Write README", task!.Title);
        Assert.Equal(TaskStatus.Todo, task.Status);
        Assert.EndsWith($"/api/tasks/{task.Id}", response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    public async Task Create_WithInvalidTitle_ReturnsValidationProblem(string title)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/tasks", new CreateTaskRequest(title, null), Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Title", body);
    }

    [Fact]
    public async Task Get_UnknownId_Returns404()
    {
        var response = await _client.GetAsync("/api/tasks/999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task List_FiltersByStatusAndSearch()
    {
        var a = await CreateAsync("Buy groceries");
        await CreateAsync("Fix login bug");
        await _client.PatchAsJsonAsync($"/api/tasks/{a.Id}/status",
            new UpdateStatusRequest(TaskStatus.Done), Json);

        var done = await _client.GetFromJsonAsync<PagedResponse<TaskResponse>>(
            "/api/tasks?status=Done", Json);
        Assert.Single(done!.Items);
        Assert.Equal("Buy groceries", done.Items[0].Title);

        var search = await _client.GetFromJsonAsync<PagedResponse<TaskResponse>>(
            "/api/tasks?search=LOGIN", Json);
        Assert.Equal("Fix login bug", Assert.Single(search!.Items).Title);
    }

    [Fact]
    public async Task List_PaginatesResults()
    {
        for (var i = 1; i <= 5; i++) await CreateAsync($"Task number {i}");

        var page = await _client.GetFromJsonAsync<PagedResponse<TaskResponse>>(
            "/api/tasks?page=2&pageSize=2", Json);

        Assert.Equal(5, page!.TotalCount);
        Assert.Equal(3, page.TotalPages);
        Assert.Equal(["Task number 3", "Task number 2"], page.Items.Select(t => t.Title));
    }

    [Fact]
    public async Task List_InvalidPageSize_Returns400()
    {
        var response = await _client.GetAsync("/api/tasks?pageSize=500");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_SortByPriority_PutsHighFirst()
    {
        await CreateAsync("Low one", TaskPriority.Low);
        await CreateAsync("High one", TaskPriority.High);
        await CreateAsync("Medium one", TaskPriority.Medium);

        var list = await _client.GetFromJsonAsync<PagedResponse<TaskResponse>>(
            "/api/tasks?sort=priority", Json);

        Assert.Equal(["High one", "Medium one", "Low one"], list!.Items.Select(t => t.Title));
    }

    [Fact]
    public async Task Overdue_IsComputedFromClock_AndClearedWhenDone()
    {
        var task = await CreateAsync("Pay rent", due: new DateOnly(2026, 12, 20));
        Assert.False(task.IsOverdue);

        _factory.Clock.Advance(TimeSpan.FromDays(10));
        var later = await _client.GetFromJsonAsync<TaskResponse>($"/api/tasks/{task.Id}", Json);
        Assert.True(later!.IsOverdue);

        var stats = await _client.GetFromJsonAsync<TaskStats>("/api/tasks/stats", Json);
        Assert.Equal(new TaskStats(1, 1, 0, 0, 1), stats);

        var done = await _client.PatchAsJsonAsync($"/api/tasks/{task.Id}/status",
            new UpdateStatusRequest(TaskStatus.Done), Json);
        Assert.False((await done.Content.ReadFromJsonAsync<TaskResponse>(Json))!.IsOverdue);
    }

    [Fact]
    public async Task Update_ReplacesFieldsAndBumpsUpdatedAt()
    {
        var task = await CreateAsync("Draft blog post");
        _factory.Clock.Advance(TimeSpan.FromHours(1));

        var response = await _client.PutAsJsonAsync($"/api/tasks/{task.Id}",
            new UpdateTaskRequest("Publish blog post", "final", TaskPriority.High,
                TaskStatus.InProgress, null), Json);

        var updated = await response.Content.ReadFromJsonAsync<TaskResponse>(Json);
        Assert.Equal("Publish blog post", updated!.Title);
        Assert.Equal(TaskStatus.InProgress, updated.Status);
        Assert.True(updated.UpdatedAt > updated.CreatedAt);

        var reloaded = await _client.GetFromJsonAsync<TaskResponse>($"/api/tasks/{task.Id}", Json);
        Assert.Equal(DateTimeKind.Utc, reloaded!.CreatedAt.Kind);
    }

    [Fact]
    public async Task Delete_RemovesTask_ThenReturns404()
    {
        var task = await CreateAsync("Temporary task");

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/tasks/{task.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/tasks/{task.Id}")).StatusCode);
    }
}
