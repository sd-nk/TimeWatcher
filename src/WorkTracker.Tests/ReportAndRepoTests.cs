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

    public void Dispose()
    {
        try { File.Delete(_db.DbPath); } catch { }
    }
}
