using WorkTracker.Core.Abstractions;

namespace WorkTracker.Core.Services;

public enum PairRenameResult { Renamed, CategoryNameExists, ProjectNameExists }

/// <summary>
/// Work category (作業科目) and project form one pair.
/// Save a pair with category only, project only, or both. A category is linked to at most
/// one active project so selecting either side in the timer entry bar can auto-fill the other.
/// </summary>
public sealed class PairService(ICategoryRepo cats, IProjectRepo projs)
{
    public async Task<(long? CategoryId, long? ProjectId)> SavePairAsync(
        string? categoryName, string? projectName, string color)
    {
        var cat = categoryName?.Trim() ?? "";
        var prj = projectName?.Trim() ?? "";
        if (cat.Length == 0 && prj.Length == 0) return (null, null);

        long? cid = null;
        long? pid = null;

        if (cat.Length > 0)
        {
            cid = await cats.AddAsync(cat, color);
        }

        if (prj.Length > 0)
        {
            pid = await projs.AddAsync(prj);
            if (cid is long c)
            {
                // Keep a category linked to one project only, and re-link this project.
                await projs.ClearCategoryAsync(c, pid);
                await projs.SetCategoryAsync(pid.Value, c);
            }
        }

        return (cid, pid);
    }

    /// <summary>
    /// Renames an existing category and/or project. History reads names through the id
    /// relation, so renamed names appear everywhere (history, graphs, export).
    /// </summary>
    public async Task<PairRenameResult> RenamePairAsync(
        long? categoryId, string? categoryName, long? projectId, string? projectName)
    {
        var cat = categoryName?.Trim() ?? "";
        var prj = projectName?.Trim() ?? "";

        if (categoryId is long cid && cat.Length > 0 && await cats.NameExistsAsync(cat, cid))
            return PairRenameResult.CategoryNameExists;
        if (projectId is long pid && prj.Length > 0 && await projs.NameExistsAsync(prj, pid))
            return PairRenameResult.ProjectNameExists;

        if (categoryId is long c2 && cat.Length > 0) await cats.RenameAsync(c2, cat);
        if (projectId is long p2 && prj.Length > 0) await projs.RenameAsync(p2, prj);
        return PairRenameResult.Renamed;
    }
}
