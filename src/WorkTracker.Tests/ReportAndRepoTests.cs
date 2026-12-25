using System.Text;
using WorkTracker.Core.Services;
using WorkTracker.Data;
using Xunit;

namespace WorkTracker.Tests;

public sealed class ReportAndRepoTests : IDisposable
{
    private readonly SqliteStore _db = new(Path.Combine(Path.GetTempPath(), $"wt_rep_{Guid.NewGuid():N}.db"));

    public ReportAndRepoTests()
    {
        _db.Migrate();
    }

    [Fact]
    public async Task Reports_WorkWithEmptyAndPopulatedData_NoSqlErrors()
    {
        var cats = new CategoryRepo(_db);
        var projs = new ProjectRepo(_db);
        var tasks = new TaskRepo(_db);
        var entries = new EntryRepo(_db);
        var reports = new ReportService(entries);

        // 1. Empty DB should return empty lists, never throw
        Assert.Empty(await reports.DailyAsync(14));
        Assert.Empty(await reports.ByCategoryAsync());
        Assert.Empty(await reports.ByProjectAsync());
        Assert.Empty(await reports.PlannedVsActualAsync());

        // 2. Populated DB with Japanese text, categories, projects
        var catId = await cats.AddAsync("開発", "#2563EB");
        var dupCatId = await cats.AddAsync("開発", "#2563EB"); // duplicate must not throw
        Assert.Equal(catId, dupCatId);

        var projId = await projs.AddAsync("Project Alpha");
        var dupProjId = await projs.AddAsync("Project Alpha"); // duplicate must not throw
        Assert.Equal(projId, dupProjId);

        var task = await tasks.UpsertByNameAsync("API実装", catId, projId, 60, "備考テスト");
        var now = DateTime.UtcNow;
        await entries.AddManualAsync(task.TaskId, now.AddMinutes(-45), now);

        var daily = await reports.DailyAsync(14);
        var byCat = await reports.ByCategoryAsync();
        var byProj = await reports.ByProjectAsync();
        var pva = await reports.PlannedVsActualAsync();

        Assert.Single(daily);
        Assert.Single(byCat);
        Assert.Equal("開発", byCat[0].Name);
        Assert.Single(byProj);
        Assert.Equal("Project Alpha", byProj[0].Name);
        Assert.Single(pva);
        Assert.Equal("API実装", pva[0].Name);
        Assert.Equal(60, pva[0].Planned);
    }

    [Fact]
    public async Task ExportCsv_WritesUtf8Bom_WithJapaneseText()
    {
        var cats = new CategoryRepo(_db);
        var tasks = new TaskRepo(_db);
        var entries = new EntryRepo(_db);
        var export = new ExportService(entries);

        var catId = await cats.AddAsync("分析", "#16A34A");
        var task = await tasks.UpsertByNameAsync("データ分析", catId, null, 30, "テスト");
        var now = DateTime.UtcNow;
        await entries.AddManualAsync(task.TaskId, now.AddMinutes(-20), now);

        var csvPath = Path.Combine(Path.GetTempPath(), $"wt_exp_{Guid.NewGuid():N}.csv");
        try
        {
            await export.ExportCsvAsync(null, null, csvPath);
            var bytes = File.ReadAllBytes(csvPath);
            // UTF-8 BOM: EF BB BF
            Assert.True(bytes.Length > 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
            var text = File.ReadAllText(csvPath, Encoding.UTF8);
            Assert.Contains("データ分析", text);
            Assert.Contains("分析", text);
        }
        finally
        {
            try { File.Delete(csvPath); } catch { }
        }
    }

    [Fact]
    public async Task BackupAndRestore_RestoresDataImmediatelyWithoutRestart()
    {
        var tasks = new TaskRepo(_db);
        var entries = new EntryRepo(_db);

        var t1 = await tasks.UpsertByNameAsync("BeforeBackup", null, null, 45, "keep me");
        var now = DateTime.UtcNow;
        await entries.AddManualAsync(t1.TaskId, now.AddMinutes(-20), now);

        var backupPath = Path.Combine(Path.GetTempPath(), $"wt_bak_{Guid.NewGuid():N}.db");
        try
        {
            _db.BackupTo(backupPath);

            // Mutate live DB after backup (archive t1 and add a different task)
            await tasks.ArchiveAsync(t1.TaskId);
            await tasks.UpsertByNameAsync("AfterBackupOnly", null, null, 15, null);
            Assert.DoesNotContain(await tasks.ListActiveWithElapsedAsync(), x => x.TaskName == "BeforeBackup");

            // Restore live DB in-place without restarting
            _db.RestoreFrom(backupPath);

            var restored = await tasks.ListActiveWithElapsedAsync();
            Assert.Single(restored, x => x.TaskName == "BeforeBackup");
            Assert.DoesNotContain(restored, x => x.TaskName == "AfterBackupOnly");
            Assert.Equal(1200, restored.Single(x => x.TaskName == "BeforeBackup").CompletedSeconds);
        }
        finally
        {
            try { File.Delete(backupPath); } catch { }
        }
    }

    [Fact]
    public async Task PairService_SavesCategoryAndProjectTogether_AndEitherAloneWorks()
    {
        var cats = new CategoryRepo(_db);
        var projs = new ProjectRepo(_db);
        var pairs = new PairService(cats, projs);

        // both sides -> linked pair
        var (cid, pid) = await pairs.SavePairAsync("DS27H5025", "Project Alpha", "#005FB8");
        Assert.NotNull(cid);
        Assert.NotNull(pid);
        var linked = (await projs.ListActiveAsync()).Single(p => p.ProjectId == pid);
        Assert.Equal(cid, linked.CategoryId);
        Assert.Equal("DS27H5025", linked.CategoryName);

        // category only is accepted
        var (cid2, pid2) = await pairs.SavePairAsync("DS27H5029", null, "#0F7B0F");
        Assert.NotNull(cid2);
        Assert.Null(pid2);

        // project only is accepted
        var (cid3, pid3) = await pairs.SavePairAsync(null, "Solo Project", "#CA5010");
        Assert.Null(cid3);
        Assert.NotNull(pid3);
        Assert.Null((await projs.ListActiveAsync()).Single(p => p.ProjectId == pid3).CategoryId);

        // a category links to only one project, and a project re-links to a new category
        var (cid4, _) = await pairs.SavePairAsync("DS27H5031", "Project Alpha", "#C42B1C");
        var alpha = (await projs.ListActiveAsync()).Single(p => p.ProjectId == pid);
        Assert.Equal(cid4, alpha.CategoryId);
        Assert.Equal("DS27H5031", alpha.CategoryName);

        await pairs.SavePairAsync("DS27H5031", "Project Beta", "#8764B8");
        alpha = (await projs.ListActiveAsync()).Single(p => p.ProjectId == pid);
        Assert.Null(alpha.CategoryId);
    }

    [Fact]
    public async Task YesterdayEntries_AppearInHistoryRangeQuery_AndCsvExport()
    {
        var tasks = new TaskRepo(_db);
        var entries = new EntryRepo(_db);
        var history = new HistoryService(entries, tasks);
        var export = new ExportService(entries);

        var task = await tasks.UpsertByNameAsync("YesterdayTask", null, null, null, null);
        var now = DateTime.Now;
        var yStart = now.Date.AddDays(-1).AddHours(10);
        await entries.AddManualAsync(task.TaskId, yStart.ToUniversalTime(), yStart.AddMinutes(45).ToUniversalTime());
        var todayStart = now.Date.AddMinutes(1);
        await entries.AddManualAsync(task.TaskId, todayStart.ToUniversalTime(), todayStart.AddMinutes(10).ToUniversalTime());

        // "Yesterday" filter range used by the History window
        var yRows = await history.QueryAsync(
            now.Date.AddDays(-1).ToUniversalTime(), now.Date.ToUniversalTime(), null);
        Assert.Single(yRows);
        Assert.Equal(2700, yRows[0].DurationSeconds);

        // "All Time" export must contain yesterday's date.
        var csv = Path.Combine(Path.GetTempPath(), $"wt_hist_{Guid.NewGuid():N}.csv");
        try
        {
            await export.ExportCsvAsync(null, null, csv);
            var text = File.ReadAllText(csv, Encoding.UTF8);
            Assert.Contains(now.Date.AddDays(-1).ToString("yyyy-MM-dd"), text);
            Assert.Contains("YesterdayTask", text);
        }
        finally
        {
            try { File.Delete(csv); } catch { }
        }
    }

    [Fact]
    public async Task PairRename_UpdatesNamesInHistoryAndExport_AndRejectsDuplicateNames()
    {
        var cats = new CategoryRepo(_db);
        var projs = new ProjectRepo(_db);
        var tasks = new TaskRepo(_db);
        var entries = new EntryRepo(_db);
        var pairs = new PairService(cats, projs);
        var history = new HistoryService(entries, tasks);
        var export = new ExportService(entries);

        var (cid, pid) = await pairs.SavePairAsync("OldCat", "OldProj", "#005FB8");
        var task = await tasks.UpsertByNameAsync("Task1", cid, pid, null, null);
        var now = DateTime.UtcNow;
        await entries.AddManualAsync(task.TaskId, now.AddMinutes(-30), now);

        // Rename both sides of the pair.
        Assert.Equal(PairRenameResult.Renamed,
            await pairs.RenamePairAsync(cid, "NewCat", pid, "NewProj"));

        // History and export read names through the relation, so they show the new names.
        var rows = await history.QueryAsync(null, null, null);
        Assert.Single(rows);
        Assert.Equal("NewCat", rows[0].CategoryName);
        Assert.Equal("NewProj", rows[0].ProjectName);

        var csv = Path.Combine(Path.GetTempPath(), $"wt_ren_{Guid.NewGuid():N}.csv");
        try
        {
            await export.ExportCsvAsync(null, null, csv);
            var text = File.ReadAllText(csv, Encoding.UTF8);
            Assert.Contains("NewCat", text);
            Assert.Contains("NewProj", text);
            Assert.DoesNotContain("OldCat", text);
            Assert.DoesNotContain("OldProj", text);
        }
        finally
        {
            try { File.Delete(csv); } catch { }
        }

        // Renaming to an already-used name is rejected and the old name stays.
        await cats.AddAsync("Taken", "#0F7B0F");
        Assert.Equal(PairRenameResult.CategoryNameExists,
            await pairs.RenamePairAsync(cid, "Taken", pid, "NewProj"));
        Assert.Equal("NewCat", (await history.QueryAsync(null, null, null))[0].CategoryName);
    }

    [Fact]
    public async Task CategoryWithoutHistory_CanBeDeactivated_AndHistoryStillShowsItsName()
    {
        var cats = new CategoryRepo(_db);
        var tasks = new TaskRepo(_db);
        var entries = new EntryRepo(_db);
        var history = new HistoryService(entries, tasks);

        var cid = await cats.AddAsync("UnusedCat", "#005FB8");
        var task = await tasks.UpsertByNameAsync("NoHistoryTask", cid, null, null, null);

        // No time entries exist, yet the task references the category.
        await cats.DeactivateAsync(cid);
        Assert.Empty(await cats.ListActiveAsync());
        Assert.True(await cats.NameExistsAsync("UnusedCat", null));

        // A deactivated category still resolves its name for old records.
        var now = DateTime.UtcNow;
        await entries.AddManualAsync(task.TaskId, now.AddMinutes(-10), now);
        Assert.Equal("UnusedCat", (await history.QueryAsync(null, null, null))[0].CategoryName);
    }

    public void Dispose()
    {
        try { File.Delete(_db.DbPath); } catch { }
    }
}
