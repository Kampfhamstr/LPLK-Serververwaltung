using Microsoft.Data.Sqlite;
using SQLitePCL;
namespace LPLK_Economy;

// One private in-memory ledger on the game thread. The writer only receives
// detached in-memory copies, so slow disk IO never holds the live ledger lock.
public sealed partial class Ledger
{
    private string? persistencePath;
    private RoundMemoryWriter? memoryWriter;
    private long memoryRevision;
    private Task persistenceBarrier=Task.CompletedTask;
    private DateTimeOffset persistenceNotBefore;
    public bool InMemory=>memoryWriter is not null;
    public string PersistencePolicy=>InMemory?"MemoryUntilRoundEndPlus1s":"Immediate";
    public string? PersistenceError=>memoryWriter?.Error;
    public long PersistedRevision=>memoryWriter?.SavedRevision??0;
    public long MemoryRevision=>memoryRevision;
    public double SnapshotMilliseconds {get;private set;}
    public double PersistenceMilliseconds=>memoryWriter?.WriteMilliseconds??0;
    public bool PersistenceRunning=>memoryWriter?.Running??false;
    internal long PersistenceSteps=>memoryWriter?.BackupSteps??0;
    private string SnapshotReadPath=>persistencePath??db.DataSource;

    private static SqliteConnection OpenMemory()
    {
        var connection=new SqliteConnection("Data Source=:memory:;Pooling=False");
        connection.Open();return connection;
    }
    private void EnableRoundMemory(string path)
    {
        if(Networked)throw new InvalidOperationException("Round memory requires a local bank.");
        var copy=OpenMemory();
        try{db.BackupDatabase(copy);}catch{copy.Dispose();throw;}
        db.Dispose();db=copy;persistencePath=path;memoryWriter=new(path,fault);
        Exec("PRAGMA journal_mode=MEMORY; PRAGMA synchronous=OFF; PRAGMA temp_store=MEMORY; PRAGMA foreign_keys=ON;");
    }
    public Task PersistRound(DateTimeOffset? notBefore=null)
    {
        lock(gate)
        {
            ObjectDisposedException.ThrowIf(disposed,this);
            if(memoryWriter is null)return Task.CompletedTask;
            if(transaction is not null)throw new InvalidOperationException("Cannot snapshot an unfinished transaction.");
            if(memoryRevision<=memoryWriter.SavedRevision)return persistenceBarrier;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var copy=OpenMemory();
            try{db.BackupDatabase(copy);}catch{copy.Dispose();throw;}
            SnapshotMilliseconds=timer.Elapsed.TotalMilliseconds;
            if(notBefore is {} boundary&&boundary>persistenceNotBefore)persistenceNotBefore=boundary;
            return persistenceBarrier=memoryWriter.Queue(copy,memoryRevision,persistenceNotBefore);
        }
    }
    internal void UseWriteWindow(BankWriteWindow window)
    {
        if(memoryWriter is not null)memoryWriter.Window=window;
    }
    public Task WaitForRoundPersistence()=>persistenceBarrier;
    // Only orderly unload uses this blocking drain. Gameplay calls PersistRound.
    public void FlushPersistence()=>PersistRound().GetAwaiter().GetResult();
}

internal sealed class RoundMemoryWriter(string path,Action<string>? fault)
{
    private const int PagesPerStep=8;
    private sealed record Snapshot(SqliteConnection Database,long Revision,DateTimeOffset NotBefore);
    private readonly object sync=new();
    private Snapshot? pending;
    private Task? worker;
    private long saved;
    private string? error;
    private double milliseconds;
    private long backupSteps;
    internal BankWriteWindow? Window { get; set; }
    private Task WaitForWrite()=>Window?.WaitAsync()??Task.CompletedTask;
    public long SavedRevision {get{lock(sync)return saved;}}
    public string? Error {get{lock(sync)return error;}}
    public double WriteMilliseconds {get{lock(sync)return milliseconds;}}
    public bool Running {get{lock(sync)return worker is not null;}}
    internal long BackupSteps=>Interlocked.Read(ref backupSteps);
    public Task Queue(SqliteConnection copy,long revision,DateTimeOffset notBefore)
    {
        lock(sync)
        {
            // At most the current write and one newer full snapshot are retained.
            pending?.Database.Dispose();pending=new(copy,revision,notBefore);
            worker??=Task.Run(Write);
            return VerifySaved(worker,revision);
        }
    }
    private async Task VerifySaved(Task cycle,long revision)
    {
        await cycle.ConfigureAwait(false);
        if(SavedRevision<revision)throw new IOException(Error??"Bank snapshot was not saved.");
    }
    private async Task Write()
    {
        while(true)
        {
            Snapshot snapshot;
            lock(sync){if(pending is null){worker=null;return;}snapshot=pending;pending=null;}
            using(snapshot.Database)
            {
                try
                {
                    var remaining=snapshot.NotBefore-DateTimeOffset.UtcNow;
                    if(remaining>TimeSpan.Zero)await Task.Delay(remaining).ConfigureAwait(false);
                    await WaitForWrite().ConfigureAwait(false);
                    fault?.Invoke("memory-before-persist");
                    var timer=System.Diagnostics.Stopwatch.StartNew();
                    await WriteSnapshot(snapshot.Database).ConfigureAwait(false);
                    lock(sync){saved=snapshot.Revision;error=null;milliseconds=timer.Elapsed.TotalMilliseconds;}
                }
                catch(Exception e){lock(sync)error="Bank-Speicherung fehlgeschlagen ("+e.GetType().Name+"); aktueller Stand bleibt im Arbeitsspeicher.";}
            }
        }
    }

    private async Task WriteSnapshot(SqliteConnection source)
    {
        await WaitForWrite().ConfigureAwait(false);
        foreach(var name in new[]{path,path+"-wal",path+"-shm"})
            if(new FileInfo(name).LinkTarget is not null)throw new IOException("Linked bank snapshot target.");

        // Keep SQLite's atomic backup transaction on the existing database and WAL.
        // A paused or failed copy cannot publish a partly updated database.
        var target=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=path,Mode=SqliteOpenMode.ReadWrite,Pooling=false,DefaultTimeout=1}.ToString());
        try
        {
            await WaitForWrite().ConfigureAwait(false);
            target.Open();
            SqliteException.ThrowExceptionForRC(raw.sqlite3_busy_timeout(target.Handle!,0),target.Handle);
            using(var command=target.CreateCommand())
            {
                await WaitForWrite().ConfigureAwait(false);
                command.CommandText="PRAGMA synchronous=FULL; PRAGMA wal_autocheckpoint=256;";
                command.ExecuteNonQuery();
            }
            await WaitForWrite().ConfigureAwait(false);
            var backup=raw.sqlite3_backup_init(target.Handle!,"main",source.Handle!,"main");
            if(backup is null||backup.IsInvalid)
            {
                SqliteException.ThrowExceptionForRC(raw.sqlite3_errcode(target.Handle!),target.Handle);
                throw new IOException("Bank snapshot could not start.");
            }
            try
            {
                int busyRetries=0;
                while(true)
                {
                    await WaitForWrite().ConfigureAwait(false);
                    Interlocked.Increment(ref backupSteps);
                    int result=raw.sqlite3_backup_step(backup,PagesPerStep);
                    if(result==raw.SQLITE_DONE)break;
                    if(result==raw.SQLITE_OK)
                    {
                        busyRetries=0;
                        fault?.Invoke("memory-after-backup-step");
                        continue;
                    }
                    if((result==raw.SQLITE_BUSY||result==raw.SQLITE_LOCKED)&&busyRetries++<40)
                    {
                        await Task.Delay(25).ConfigureAwait(false);
                        continue;
                    }
                    SqliteException.ThrowExceptionForRC(result,target.Handle);
                }
            }
            finally
            {
                await WaitForWrite().ConfigureAwait(false);
                SqliteException.ThrowExceptionForRC(raw.sqlite3_backup_finish(backup),target.Handle);
            }
        }
        finally
        {
            await WaitForWrite().ConfigureAwait(false);
            target.Dispose();
        }
    }
}
