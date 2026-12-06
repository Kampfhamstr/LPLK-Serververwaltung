using System.Text.Json;
using LPLK_Demos;

internal static class ArchiveWriteWindowChecks
{
    internal static async Task RunAsync()
    {
        int checks=0;
        void Check(bool success,string label)
        {
            if(!success)throw new InvalidOperationException(label);
            checks++;
        }

        string directory=Path.Combine(Environment.GetEnvironmentVariable("LPLK_BUILD_ROOT")!,"RecordingMaintenanceChecks","archive-write-window");
        string ram=Path.Combine(directory,"ram"),archivePath=Path.Combine(directory,"archive");
        Directory.CreateDirectory(ram);
        Directory.CreateDirectory(archivePath);
        string file=OwnedName(), second=OwnedName();
        string raw=Path.Combine(ram,file), saved=Path.Combine(archivePath,file), partial=saved+".incoming";
        byte[] content=Recording();
        File.WriteAllBytes(raw,content);
        File.WriteAllBytes(Path.Combine(ram,second),content);

        using(var stop=new CancellationTokenSource())
        {
            var parked=Signal();
            var disk=new DemoDiskWrites(()=>{
                if(!File.Exists(partial)||new FileInfo(partial).Length<DemoDiskWrites.ChunkSize)return true;
                return false;
            },token=>{parked.TrySetResult();return Task.Delay(Timeout.Infinite,token);},stop.Token);
            var exporter=new RamExporter(ram,archivePath,disk,null);
            exporter.Enqueue(file,Environment.TickCount64,1);
            await parked.Task.WaitAsync(TimeSpan.FromSeconds(5));
            exporter.Enqueue(second,Environment.TickCount64,1);
            Check(new FileInfo(partial).Length==DemoDiskWrites.ChunkSize&&!File.Exists(saved),"A closing window parks the first chunk without publishing");
            Check(!File.Exists(Path.Combine(archivePath,second)+".incoming"),"A second worker cannot write from its place in the archive queue");
            stop.Cancel();
            await Task.Run(exporter.Drain).WaitAsync(TimeSpan.FromSeconds(5));
            Check(exporter.Pending==0&&!exporter.TryResult(out _),"Cancellation releases the queued and parked workers without a false failure");
            Check(File.Exists(raw)&&!File.Exists(saved)&&File.ReadAllBytes(partial).SequenceEqual(content[..DemoDiskWrites.ChunkSize]),"A canceled export retains the correct resumable prefix and original");
        }

        bool prefixDiscarded=false;
        var resumedAccess=new DemoDiskWrites(()=>{
            if(File.Exists(partial)&&new FileInfo(partial).Length==0)prefixDiscarded=true;
            return true;
        },_=>Task.CompletedTask,CancellationToken.None);
        var resumed=new RamExporter(ram,archivePath,resumedAccess,null);
        resumed.Enqueue(file,Environment.TickCount64,1);
        await Task.Run(resumed.Drain).WaitAsync(TimeSpan.FromSeconds(5));
        Check(resumed.TryResult(out var result)&&result is {Error:null}&&result.Bytes==content.Length,"A new exporter resumes after the prior instance stopped");
        Check(!prefixDiscarded&&!File.Exists(partial)&&File.ReadAllBytes(saved).SequenceEqual(content),"The validated prefix is used and only exact complete bytes are published");
        Check(File.Exists(raw),"An exported demo stays in RAM until the index commits");

        var indexOpening=Signal();var indexParked=Signal();int indexOpen=0;
        var indexDisk=new DemoDiskWrites(()=>Volatile.Read(ref indexOpen)==1, token=>{indexParked.TrySetResult();return indexOpening.Task.WaitAsync(token);},CancellationToken.None);
        string index=Path.Combine(directory,Guid.NewGuid().ToString("N")+"-index.json");
        var archive=new DemoArchive(archivePath,index,true,indexDisk,resumed.IndexCommitted);
        archive.Load();
        archive.Records.Add(new DemoRecord{File=file,Bytes=content.Length,State="complete",InRam=true});
        archive.Save();
        archive.FlushBuffered();
        await indexParked.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(!File.Exists(index)&&!File.Exists(index+".timeline-incoming")&&File.Exists(raw),"A closed index window creates no disk files and retains the RAM source");
        Volatile.Write(ref indexOpen,1);indexOpening.TrySetResult();
        await Task.Run(archive.WaitForWriter).WaitAsync(TimeSpan.FromSeconds(5));
        var committed=JsonSerializer.Deserialize<List<DemoRecord>>(File.ReadAllText(index))!.Single();
        Check(committed.File==file&&committed.Bytes==content.Length&&!File.Exists(raw),"Only a durable, complete index releases the RAM source");

        string existingTimeline=saved+".timeline.json",nextTimeline=existingTimeline+".timeline-incoming";
        File.WriteAllText(existingTimeline,"{\"committed\":true}");
        var timelineParked=Signal();var timelineOpening=Signal();int allowPublish=0;
        var timelineDisk=new DemoDiskWrites(()=>Volatile.Read(ref allowPublish)==1||!File.Exists(nextTimeline)||new FileInfo(nextTimeline).Length<content.Length,
            token=>{timelineParked.TrySetResult();return timelineOpening.Task.WaitAsync(token);},CancellationToken.None);
        var replacing=timelineDisk.ReplaceAsync(existingTimeline,content);
        await timelineParked.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(File.ReadAllText(existingTimeline)=="{\"committed\":true}"&&new FileInfo(nextTimeline).Length==content.Length,"A closing window before flush leaves the published timeline untouched");
        Volatile.Write(ref allowPublish,1);timelineOpening.TrySetResult();
        await replacing.WaitAsync(TimeSpan.FromSeconds(5));
        Check(!File.Exists(nextTimeline)&&File.ReadAllBytes(existingTimeline).SequenceEqual(content),"Reopening during the same worker flushes and replaces the file atomically");

        string corrupt=Path.Combine(archivePath,second)+".incoming";
        File.WriteAllBytes(corrupt,new byte[DemoDiskWrites.ChunkSize]);
        resumed.Enqueue(second,Environment.TickCount64,1);
        await Task.Run(resumed.Drain).WaitAsync(TimeSpan.FromSeconds(5));
        Check(resumed.TryResult(out var repaired)&&repaired is {Error:null}&&File.ReadAllBytes(Path.Combine(archivePath,second)).SequenceEqual(content),"An invalid partial prefix is rebuilt from the authoritative RAM file");

        string toExpire=OwnedName(),oldDemo=Path.Combine(archivePath,toExpire),timeline=oldDemo+".timeline.json";
        File.WriteAllBytes(oldDemo,content);File.WriteAllText(timeline,"{}");
        using(var stop=new CancellationTokenSource())
        {
            var parked=Signal();
            var disk=new DemoDiskWrites(()=>File.Exists(oldDemo),token=>{parked.TrySetResult();return Task.Delay(Timeout.Infinite,token);},stop.Token);
            var expired=new[]{new DemoRecord{File=toExpire,State="complete",Stopped=DateTimeOffset.UtcNow.AddDays(-4)}};
            var task=DemoMaintenance.RunAsync(archivePath,expired,DateTimeOffset.UtcNow,new DemoSettings(),null,disk);
            await parked.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Check(!File.Exists(oldDemo)&&File.Exists(timeline),"Retention pauses between separate physical deletions");
            stop.Cancel();
            try{await task.WaitAsync(TimeSpan.FromSeconds(5));throw new InvalidOperationException("Canceled retention unexpectedly completed");}
            catch(OperationCanceledException)when(stop.IsCancellationRequested){}
            var finish=DemoMaintenance.Run(archivePath,expired,DateTimeOffset.UtcNow,new DemoSettings());
            Check(finish.Expired.SequenceEqual([toExpire])&&!File.Exists(timeline),"The next window completes an interrupted retention job");
        }

        Console.WriteLine($"Demo archive write windows: {checks} checks passed.");
    }

    private static TaskCompletionSource Signal()=>new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static string OwnedName()=>"lplk_20261206_123456_"+Guid.NewGuid().ToString("N")+".dem";

    private static byte[] Recording()
    {
        using var demo=new MemoryStream();
        demo.Write("PBDEMS2\0"u8);
        demo.Write(new byte[8]);
        demo.WriteByte(7);demo.WriteByte(0);
        int size=DemoDiskWrites.ChunkSize*2+128;
        for(uint value=(uint)size;;value>>=7){demo.WriteByte((byte)(value>127?(value&127)|128:value));if(value<=127)break;}
        demo.Write(new byte[size]);
        demo.Write([7,64,1,0,0,64,0]);
        return demo.ToArray();
    }
}
