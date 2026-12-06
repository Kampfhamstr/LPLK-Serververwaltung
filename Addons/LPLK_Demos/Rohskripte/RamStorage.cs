using System.Collections.Concurrent;
using System.Runtime.InteropServices;
namespace LPLK_Demos;

// Only this bounded tmpfs is a valid recording target. No disk fallback.
public static class RamMount
{
 public const long Limit=2L*1024*1024*1024, Reserve=256L*1024*1024;
 [DllImport("libc",SetLastError=true)]private static extern int statvfs(string path,IntPtr buffer);
 public static (bool Ready,long Free,string? Error) Inspect(string directory)
 {
  if(!OperatingSystem.IsLinux())return(false,0,"RAM-Aufnahme benötigt Linux-tmpfs");
  try{
   string path=Path.GetFullPath(directory);
   var mounts=File.ReadLines("/proc/self/mountinfo").Select(x=>x.Split(' '));
   bool found=mounts.Any(x=>x.Length>9&&x[4].Replace("\\040"," ")==path&&Array.IndexOf(x,"-")is int i&&i>0&&i+2<x.Length&&x[i+1]=="tmpfs"&&x[i+2]=="lplk-demo-ram");
   if(!found)return(false,0,"Begrenzter RAM-Speicher nicht eingebunden; Aufnahme pausiert");
   // The host controller sets the container's cgroup v2 swap allowance to zero.
   // This also works on the installed kernel 6.1, which has no tmpfs noswap option.
   if(!File.Exists("/sys/fs/cgroup/memory.swap.max")||File.ReadAllText("/sys/fs/cgroup/memory.swap.max").Trim()!="0")return(false,0,"RAM-Swap-Schutz fehlt; Aufnahme pausiert");
   IntPtr data=Marshal.AllocHGlobal(256);
   try{if(statvfs(path,data)!=0)return(false,0,"RAM-Belegung nicht lesbar");long unit=Marshal.ReadInt64(data,8),total=checked(unit*Marshal.ReadInt64(data,16)),free=checked(unit*Marshal.ReadInt64(data,32));
    if(total>Limit||total<Limit-1048576)return(false,free,"RAM-Limit entspricht nicht 2 GiB");return(true,free,null);
   }finally{Marshal.FreeHGlobal(data);}
  }catch(Exception e)when(e is IOException or UnauthorizedAccessException or OverflowException){return(false,0,"RAM-Speicher nicht verfügbar");}
 }
}

public sealed record DemoExportResult(string File,long Bytes,string? Error,DemoContents? Contents=null);
public sealed class RamExporter
{
 private readonly string source,destination;
 private readonly Func<bool>? hasSpace;
 private readonly DemoDiskWrites disk;
 private readonly bool retainUntilIndex;
 private readonly ConcurrentDictionary<string,byte> pending=new();
 private readonly ConcurrentDictionary<string,(long Bytes,DateTime Stamp)> awaitingIndex=new();
 private readonly ConcurrentQueue<DemoExportResult> results=new();
 private readonly SemaphoreSlim serial=new(1,1);
 private readonly object gate=new();private readonly List<Task> workers=[];
 public RamExporter(string source,string destination,Func<bool>? canWrite=null)
     :this(source,destination,DemoDiskWrites.Unrestricted,canWrite,false){}
 internal RamExporter(string source,string destination,DemoDiskWrites disk,Func<bool>? hasSpace,bool retainUntilIndex=true)
 {
  this.source=source;this.destination=destination;this.disk=disk;this.hasSpace=hasSpace;this.retainUntilIndex=retainUntilIndex;
 }
 public int Pending=>pending.Count;
 public bool TryResult(out DemoExportResult? result)=>results.TryDequeue(out result);
 public void Enqueue(string file,long earliest,double expectedSeconds=0)
 {
  if(!DemoArchive.OwnedName(file))throw new InvalidDataException("Fremder RAM-Demopfad");
  if(disk.Cancellation.IsCancellationRequested)return;
  if(!pending.TryAdd(file,0))return;
  var task=Task.Run(async()=>{
   try{
    long wait=earliest-Environment.TickCount64;if(wait>0)await Task.Delay((int)Math.Min(int.MaxValue,wait),disk.Cancellation).ConfigureAwait(false);
    await serial.WaitAsync(disk.Cancellation).ConfigureAwait(false);
    try{var saved=await CopyClosed(file,expectedSeconds).ConfigureAwait(false);results.Enqueue(new(file,saved.Bytes,null,saved.Contents));}
    finally{serial.Release();}
   }catch(OperationCanceledException)when(disk.Cancellation.IsCancellationRequested){}
   catch(Exception e){results.Enqueue(new(file,0,e.Message));}
   finally{pending.TryRemove(file,out _);}
  });
  lock(gate){workers.RemoveAll(x=>x.IsCompleted);workers.Add(task);}
 }
 private async Task<(long Bytes,DemoContents Contents)> CopyClosed(string file,double expectedSeconds)
 {
  await disk.BeforeIoAsync().ConfigureAwait(false);
  string from=SafePath(source,file),to=SafePath(destination,file),temporary=to+".incoming";
  DemoDiskWrites.AssertRegular(temporary);
  if(!File.Exists(from)&&File.Exists(to)){
   using var existing=File.OpenRead(to);var checkedContents=DemoContents.Read(existing,disk.Cancellation);checkedContents.Verify(expectedSeconds);return(existing.Length,checkedContents);
  }
  long length=new FileInfo(from).Length;DateTime stamp=File.GetLastWriteTimeUtc(from);
  if(length<16)throw new IOException("Demo noch nicht vollständig");
  // A stopped engine recorder releases its exclusive lock. Also check size/mtime
  // across the whole transfer before publishing, so a growing file stays in RAM.
  using var input=new FileStream(from,FileMode.Open,FileAccess.Read,FileShare.Read,DemoDiskWrites.ChunkSize,FileOptions.Asynchronous|FileOptions.SequentialScan);
  var contents=DemoContents.Read(input,disk.Cancellation);contents.Verify(expectedSeconds);
  byte[] left=new byte[DemoDiskWrites.ChunkSize],right=new byte[DemoDiskWrites.ChunkSize];
  if(File.Exists(to)){
   if(new FileInfo(to).Length!=length||!await MatchesPrefix(input,to,length,left,right).ConfigureAwait(false))
    throw new IOException("Archivkonflikt; beide Dateien erhalten");
   if(File.Exists(temporary)){await disk.BeforeIoAsync().ConfigureAwait(false);File.Delete(temporary);}
  }else{
   long offset=File.Exists(temporary)?new FileInfo(temporary).Length:0;
   bool resume=offset>0&&offset<=length&&await MatchesPrefix(input,temporary,offset,left,right).ConfigureAwait(false);
   if(!resume)offset=0;
   if(offset<length&&hasSpace is not null&&!hasSpace())throw new IOException("Archivreserve unterschritten; Demo bleibt im RAM");
   await disk.BeforeIoAsync().ConfigureAwait(false);
   Directory.CreateDirectory(destination);
   await disk.BeforeIoAsync().ConfigureAwait(false);
   using(var output=DemoDiskWrites.OpenUnbuffered(temporary,resume?FileMode.Open:FileMode.Create)){
    input.Position=offset;output.Position=offset;
    while(offset<length){
     int count=(int)Math.Min(left.Length,length-offset);
     await input.ReadExactlyAsync(left.AsMemory(0,count),disk.Cancellation).ConfigureAwait(false);
     await disk.BeforeIoAsync().ConfigureAwait(false);
     await output.WriteAsync(left.AsMemory(0,count),disk.Cancellation).ConfigureAwait(false);
     offset+=count;
    }
    await disk.BeforeIoAsync().ConfigureAwait(false);
    output.Flush(flushToDisk:true);
   }
   await disk.BeforeIoAsync().ConfigureAwait(false);
   if(input.Length!=length||new FileInfo(temporary).Length!=length||File.GetLastWriteTimeUtc(from)!=stamp)
    throw new IOException("Demo wird noch geschrieben; RAM-Datei erhalten");
   await disk.BeforeIoAsync().ConfigureAwait(false);
   File.Move(temporary,to);
  }
  if(input.Length!=length||File.GetLastWriteTimeUtc(from)!=stamp)throw new IOException("Demo wird noch geschrieben; RAM-Datei erhalten");
  input.Dispose();
  if(retainUntilIndex)awaitingIndex[file]=(length,stamp);
  else File.Delete(from);
  return(length,contents);
 }
 private async Task<bool> MatchesPrefix(FileStream input,string candidate,long length,byte[] left,byte[] right)
 {
  await disk.BeforeIoAsync().ConfigureAwait(false);
  using var comparable=new FileStream(candidate,FileMode.Open,FileAccess.Read,FileShare.Read,1,FileOptions.Asynchronous|FileOptions.SequentialScan);
  input.Position=0;
  if(comparable.Length!=length)return false;
  while(length>0){
   int count=(int)Math.Min(left.Length,length);
   await input.ReadExactlyAsync(left.AsMemory(0,count),disk.Cancellation).ConfigureAwait(false);
   await disk.BeforeIoAsync().ConfigureAwait(false);
   await comparable.ReadExactlyAsync(right.AsMemory(0,count),disk.Cancellation).ConfigureAwait(false);
   if(!left.AsSpan(0,count).SequenceEqual(right.AsSpan(0,count)))return false;
   length-=count;
  }
  return true;
 }
 internal void IndexCommitted(DemoRecord[] records)
 {
  foreach(var record in records){
   if(disk.Cancellation.IsCancellationRequested)return;
   if(!record.InRam||record.State!="complete"||!awaitingIndex.TryGetValue(record.File,out var stamp)||record.Bytes!=stamp.Bytes)continue;
   try{
    string from=SafePath(source,record.File),to=SafePath(destination,record.File);
    if(File.Exists(from)&&File.Exists(to)&&new FileInfo(from).Length==stamp.Bytes&&new FileInfo(to).Length==stamp.Bytes&&File.GetLastWriteTimeUtc(from)==stamp.Stamp)
     File.Delete(from); // This path is in the verified recording tmpfs.
    awaitingIndex.TryRemove(record.File,out _);
   }catch(Exception e)when(e is IOException or UnauthorizedAccessException){/* Keep a recoverable RAM original. */}
  }
 }
 public static string SafePath(string root,string file)
 {
  if(!DemoArchive.OwnedName(file))throw new InvalidDataException("Fremder Demopfad");
  // Called by disk workers; do not consult a stale gameplay metadata cache.
  string full=Path.GetFullPath(root);for(var d=new DirectoryInfo(full);d is not null;d=d.Parent)
   if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Verlinkter Demopfad");
  string path=Path.Combine(full,file);DemoDiskWrites.AssertRegular(path);return path;
 }
 public void Drain(){Task[] tasks;lock(gate)tasks=workers.ToArray();Task.WhenAll(tasks).GetAwaiter().GetResult();}
}
