using Deck.Core;
using Deck.Desktop.Services;
using System.Globalization;
using System.Text.Json;
namespace Deck.Desktop;
public static class BenchmarkRunner
{
    public static async Task Run(MainWindow window)
    {
        var fixture=Path.Combine(App.DataRoot,"fixture"); Directory.CreateDirectory(fixture);
        File.WriteAllText(Path.Combine(fixture,"index.html"),"<!doctype html><title>Benchmark local</title><body style='background:#122330;color:#55e0bc;font:24px sans-serif'><h1>Benchmark sintético local</h1><p id='counter'></p><script>let ticks=0;setInterval(()=>document.querySelector('#counter').textContent=++ticks,1000);</script>");
        var run=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        var output=Path.Combine(AppContext.BaseDirectory,"benchmarks",run); Directory.CreateDirectory(output);
        var results=new List<object>(); var model=window.Model;
        try
        {
            foreach(var count in new[]{1,2,4})
            {
                foreach(var a in model.Accounts)a.Stop();
                await Task.Delay(1500);
                await Task.WhenAll(model.Accounts.Take(count).Select(a=>a.Start()));
                foreach(var profile in Enum.GetValues<PerformanceProfile>())
                {
                    model.SetProfile(profile); window.ShowSection("Grade"); if(profile==PerformanceProfile.AFK)window.Hide(); else window.RestoreWindow();
                    model.Status=$"Benchmark local: {count} contas / {profile}";
                    await Task.Delay(5000); // warmup; short-run overhead characterization, not steady-state game performance
                    var collector=new Telemetry(); var samples=new List<ResourceSample>();
                    for(int i=0;i<21;i++)
                    {
                        var ids=new List<(int Id,string Role)>{(Environment.ProcessId,"Deck")};
                        if(model.Manager.Environment is {} env) ids.AddRange(env.GetProcessInfos().Select(p=>((int)p.ProcessId,p.Kind.ToString())));
                        var sample=await Task.Run(()=>collector.Sample(ids));
                        if(i>0)samples.Add(sample);
                        await Task.Delay(1000);
                    }
                    var csv="utc,private_mb,working_set_mb,cpu_percent,processes,threads,handles,complete\n"+string.Join("\n",samples.Select(s=>string.Join(",",s.At.ToString("O"),s.PrivateMb.ToString("F3",CultureInfo.InvariantCulture),s.WorkingSetMb.ToString("F3",CultureInfo.InvariantCulture),s.CpuPercent?.ToString("F3",CultureInfo.InvariantCulture)??"",s.Processes,s.Threads,s.Handles,s.Complete)));
                    File.WriteAllText(Path.Combine(output,$"{count}-{profile}.csv"),csv);
                    object Stats(double[] values) { Array.Sort(values); return new {min=values[0],max=values[^1],mean=values.Average(),p50=values[(int)Math.Ceiling(values.Length*.5)-1],p95=values[(int)Math.Ceiling(values.Length*.95)-1],p99=values[(int)Math.Ceiling(values.Length*.99)-1]}; }
                    results.Add(new {accounts=count,profile=profile.ToString(),samples=samples.Count,partial=samples.Count(s=>!s.Complete),privateMb=Stats(samples.Select(s=>s.PrivateMb).ToArray()),cpuPercent=Stats(samples.Where(s=>s.CpuPercent!=null).Select(s=>s.CpuPercent!.Value).DefaultIfEmpty(0).ToArray())});
                    File.WriteAllText(Path.Combine(output,"summary.json"),JsonSerializer.Serialize(new {kind="synthetic-local-fixture-not-game",runtime=model.Manager.Environment?.BrowserVersionString,dotnet=Environment.Version.ToString(),os=Environment.OSVersion.VersionString,logicalProcessors=Environment.ProcessorCount,warmupSeconds=5,samplesPerScenario=20,collectorIntervalSeconds=1,results},new JsonSerializerOptions{WriteIndented=true}));
                }
            }
        }
        catch(Exception e) { File.WriteAllText(Path.Combine(output,"error.txt"),e.GetType().Name+": "+e.Message); }
        finally { window.Quit(); }
    }
}
