using System.IO.Compression;
using Microsoft.Data.Sqlite;

namespace JackiVpn.Infrastructure.Updates;

public static class UpdateDataBackup
{
    public static async Task<string> CreateAsync(string dataDirectory,string updateDirectory,CancellationToken ct)
    {
        var root=Path.GetFullPath(dataDirectory); var folder=Path.Combine(updateDirectory,"backups"); Directory.CreateDirectory(folder);
        if(!OperatingSystem.IsWindows()) { File.SetUnixFileMode(folder,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute); }
        var name="before-update-"+DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss",System.Globalization.CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N")[..6]+".zip";
        var target=Path.Combine(folder,name); var temporary=target+".part";
        var ignored=new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "updates","logs","cores","cache","webview","music-cache","temp","backups","run" };
        try
        {
            await using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,81920,FileOptions.Asynchronous))
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Create,true))
            {
                foreach(var file in Enumerate(root,ignored))
                {
                    ct.ThrowIfCancellationRequested();
                    var relative=Path.GetRelativePath(root,file);
                    if(relative.EndsWith("-wal",StringComparison.OrdinalIgnoreCase)||relative.EndsWith("-shm",StringComparison.OrdinalIgnoreCase)) { continue; }
                    if(new FileInfo(file).Length>128L*1024*1024) { throw new IOException("A data file is too large for the automatic backup: "+Path.GetFileName(file)); }
                    var entry=zip.CreateEntry(relative.Replace('\\','/'),CompressionLevel.Fastest);
                    await using var output=entry.Open();
                    if(Path.GetExtension(file) is ".db" or ".sqlite" or ".sqlite3")
                    {
                        var snapshot=Path.Combine(folder,Guid.NewGuid().ToString("N")+".sqlite.tmp");
                        try
                        {
                            await using(var source=new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=file,Mode=SqliteOpenMode.ReadOnly,Pooling=false }.ToString()))
                            await using(var destination=new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=snapshot,Pooling=false }.ToString()))
                            {
                                await source.OpenAsync(ct); await destination.OpenAsync(ct); source.BackupDatabase(destination);
                            }
                            await using var input=File.OpenRead(snapshot); await input.CopyToAsync(output,ct);
                        }
                        finally { File.Delete(snapshot); }
                    }
                    else { await using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete); await input.CopyToAsync(output,ct); }
                }
            }
            File.Move(temporary,target);
            if(!OperatingSystem.IsWindows()) { File.SetUnixFileMode(target,UnixFileMode.UserRead|UnixFileMode.UserWrite); }
            return target;
        }
        catch { File.Delete(temporary); throw; }
    }
    private static IEnumerable<string> Enumerate(string root,HashSet<string> ignored)
    {
        if(!Directory.Exists(root)) { yield break; }
        foreach(var entry in Directory.EnumerateFileSystemEntries(root))
        {
            var attributes=File.GetAttributes(entry); if((attributes&FileAttributes.ReparsePoint)!=0) { continue; }
            if((attributes&FileAttributes.Directory)!=0)
            {
                if(ignored.Contains(Path.GetFileName(entry))) { continue; }
                foreach(var child in Enumerate(entry,ignored)) { yield return child; }
            }
            else { yield return entry; }
        }
    }
}
