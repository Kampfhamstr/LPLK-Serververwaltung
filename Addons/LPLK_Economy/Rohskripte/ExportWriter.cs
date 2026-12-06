using System.Text.Json;
namespace LPLK_Economy;

// Derived web/status files only. Settings, receipts and the bank journal never
// use this queue. At most one pending snapshot per path; one ordered writer.
public sealed class ExportWriter
{
 private const int ChunkBytes=64*1024;
 private readonly object gate=new();
 private readonly Dictionary<string,byte[]> pending=[];
 private Task? worker;
 private readonly HashSet<string> failed=[];
 internal BankWriteWindow? Window { get; set; }
 private Task WaitForWrite()=>Window?.WaitAsync()??Task.CompletedTask;
 public string? Error {get{lock(gate)return failed.Count==0?null:"Hintergrundexport fehlgeschlagen; betroffene Dateien werden beim nächsten Export erneut versucht.";}}
 public void Queue<T>(string path,T value)
 {
  byte[] json=JsonSerializer.SerializeToUtf8Bytes(value,new JsonSerializerOptions{WriteIndented=true});
  lock(gate){pending[path]=json;if(worker is null||worker.IsCompleted)worker=Task.Run(Write);}
 }
 private async Task Write()
 {
  while(true)
  {
   KeyValuePair<string,byte[]> item;
   lock(gate){if(pending.Count==0){worker=null;return;}item=pending.First();pending.Remove(item.Key);}
   string temporary=item.Key+".export-"+Guid.NewGuid().ToString("N");
   try
   {
    await WaitForWrite().ConfigureAwait(false);
    Directory.CreateDirectory(Path.GetDirectoryName(item.Key)!);
    await WaitForWrite().ConfigureAwait(false);
    // Disable managed buffering so closing a parked stream cannot flush a large pending buffer.
    var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.Asynchronous);
    try
    {
     for(int offset=0;offset<item.Value.Length;offset+=ChunkBytes)
     {
      await WaitForWrite().ConfigureAwait(false);
      await file.WriteAsync(item.Value.AsMemory(offset,Math.Min(ChunkBytes,item.Value.Length-offset))).ConfigureAwait(false);
     }
    }
    finally
    {
     await WaitForWrite().ConfigureAwait(false);
     await file.DisposeAsync().ConfigureAwait(false);
    }
    await WaitForWrite().ConfigureAwait(false);
    File.Move(temporary,item.Key,true);
    lock(gate)failed.Remove(item.Key);
   }
   catch(Exception e)when(e is IOException or UnauthorizedAccessException){lock(gate)failed.Add(item.Key);}
   finally
   {
    try
    {
     await WaitForWrite().ConfigureAwait(false);
     File.Delete(temporary);
    }
    catch(Exception e)when(e is IOException or UnauthorizedAccessException){lock(gate)failed.Add(item.Key);}
   }
  }
 }
 public void Drain(){Task? active;lock(gate)active=worker;active?.GetAwaiter().GetResult();}
}
