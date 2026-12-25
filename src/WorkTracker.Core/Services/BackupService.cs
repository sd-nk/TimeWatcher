namespace WorkTracker.Core.Services;

public sealed class BackupService(string dbPath)
{
    private string Dir => Path.Combine(Path.GetDirectoryName(dbPath)!, "backups");

    public string Backup()
    {
        Directory.CreateDirectory(Dir);
        var dst = Path.Combine(Dir, $"work_tracker_{DateTime.Now:yyyyMMdd_HHmmss}.db");
        return BackupTo(dst);
    }

    public string BackupTo(string dst)
    {
        var parent = Path.GetDirectoryName(dst);
        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
        File.Copy(dbPath, dst, overwrite: true);
        return dst;
    }

    public void Restore(string src) => File.Copy(src, dbPath, overwrite: true);
}
