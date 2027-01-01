using System.Diagnostics;
using Deck.Core;
namespace Deck.Desktop.Services;
public record ProcessMetric(int Pid,string Role,double PrivateMb,double? Cpu,int Threads,int Handles)
{ public string Label { get; init; }=Role; }
public sealed class Telemetry
{
    private readonly Dictionary<int,(DateTime Start,TimeSpan Cpu,long Stamp)> previous=[];
    public IReadOnlyList<ProcessMetric> Processes { get; private set; }=[];
    public ResourceSample Sample(IEnumerable<(int Id,string Role)> ids)
    {
        var stamp=Stopwatch.GetTimestamp(); double memory=0,working=0,cpu=0; int threads=0,handles=0; bool complete=true,cpuComplete=true;
        var rows=new List<ProcessMetric>(); var alive=new HashSet<int>();
        foreach(var (id,role) in ids.DistinctBy(p=>p.Id))
        {
            try
            {
                using var p=Process.GetProcessById(id); var start=p.StartTime; var time=p.TotalProcessorTime;
                double? percent=null;
                if(previous.TryGetValue(id,out var old) && old.Start==start) percent=Math.Clamp((time-old.Cpu).TotalSeconds / Stopwatch.GetElapsedTime(old.Stamp,stamp).TotalSeconds / Environment.ProcessorCount *100,0,100);
                previous[id]=(start,time,stamp); alive.Add(id);
                var mb=p.PrivateMemorySize64/1048576d; memory+=mb; working+=p.WorkingSet64/1048576d;
                var tc=p.Threads.Count; var hc=p.HandleCount; threads+=tc; handles+=hc;
                if(percent is {} value) cpu+=value; else cpuComplete=false;
                rows.Add(new(id,role,mb,percent,tc,hc));
            }
            catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { complete=false; cpuComplete=false; }
        }
        foreach(var stale in previous.Keys.Except(alive).ToArray()) previous.Remove(stale);
        Processes=rows;
        return new(DateTimeOffset.UtcNow,memory,working,cpuComplete?cpu:null,rows.Count,threads,handles,complete);
    }
}
