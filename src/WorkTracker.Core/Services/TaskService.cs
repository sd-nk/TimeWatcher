using WorkTracker.Core.Abstractions;
using WorkTracker.Core.Models;

namespace WorkTracker.Core.Services;

public sealed class TaskService(ITaskRepo tasks, ICategoryRepo cats, IProjectRepo projs)
{
    public Task<List<TaskItem>> ListAsync() => tasks.ListActiveWithElapsedAsync();
    public Task<TaskItem?> GetAsync(long id) => tasks.GetAsync(id);
    public Task<List<Category>> CategoriesAsync() => cats.ListActiveAsync();
    public Task<List<Project>> ProjectsAsync() => projs.ListActiveAsync();
    public Task<List<string>> SuggestionsAsync() => tasks.SuggestAsync(DateTime.Now.Hour, 10);
    public Task<TaskItem> CreateAsync(string name, long? cid, long? pid, int? planned, string? remarks)
        => tasks.UpsertByNameAsync(name, cid, pid, planned, remarks);
    public Task SetPlannedAsync(long id, int? m) => tasks.UpdatePlannedAsync(id, m);
    public Task SetRemarksAsync(long id, string? r) => tasks.UpdateRemarksAsync(id, r);
    public Task SetAssignmentsAsync(long id, long? cid, long? pid) => tasks.UpdateAssignmentsAsync(id, cid, pid);
    public async Task UpdateAsync(long id, string name, long? cid, long? pid, int? planned, string? remarks)
    {
        if (!string.IsNullOrWhiteSpace(name)) await tasks.RenameAsync(id, name.Trim());
        await tasks.UpdateAssignmentsAsync(id, cid, pid);
        await tasks.UpdatePlannedAsync(id, planned);
        await tasks.UpdateRemarksAsync(id, string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim());
    }
    public Task ArchiveAsync(long id) => tasks.ArchiveAsync(id);
}
