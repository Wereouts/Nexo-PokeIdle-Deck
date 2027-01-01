using Deck.Core;
using Deck.Desktop.Services;
using Serilog;
using System.Diagnostics;
using System.Windows.Threading;

namespace Deck.Desktop.ViewModels;
public sealed class MainViewModel : Observable, IDisposable
{
    public DeckSettings Settings { get; }
    public Store Store { get; }
    public SessionManager Manager { get; }
    public AccountSession[] Accounts => Manager.Sessions;
    public IReadOnlyList<ProcessMetric> Processes { get; private set; }=[];
    private readonly Telemetry telemetry=new();
    private readonly ResourceOptimizer optimizer=new();
    private readonly DispatcherTimer timer=new();
    private readonly Stopwatch uptime=Stopwatch.StartNew();
    private bool sampling,disposed;
    private DateTimeOffset lastStore=DateTimeOffset.MinValue,lastPrune=DateTimeOffset.MinValue;
    private string memory="—",cpu="—",status="Pronto. Inicie uma conta para abrir o jogo.",recommendation="Aguardando medições.";
    private double peak;
    public ResourceSample? LastSample { get; private set; }
    public string Memory { get=>memory; private set=>Set(ref memory,value); }
    public string Cpu { get=>cpu; private set=>Set(ref cpu,value); }
    public string Status { get=>status; set=>Set(ref status,value); }
    public string Recommendation { get=>recommendation; private set=>Set(ref recommendation,value); }
    public string Uptime => uptime.Elapsed.ToString(@"dd\.hh\:mm\:ss");
    public string Connected => $"{Accounts.Count(a=>a.IsConnected)}/4";
    public string Details => LastSample is {} s ? $"{s.Processes} processos · {s.Threads} threads · {s.Handles} handles · {Accounts.Sum(a=>a.Reconnects)} reconexões{(s.Complete?"":" · medição parcial")}" : "Aguardando coleta de processos.";
    public string Peak => $"{peak:F0} MB";
    public event Action? Sampled;
    public MainViewModel(DeckSettings settings,Store store,bool testMode=false)
    {
        Settings=settings; Store=store; Manager=new(settings,store,App.DataRoot,testMode);
        timer.Interval=SampleInterval; timer.Tick+=Tick; timer.Start();
        foreach(var a in Accounts) a.PropertyChanged+=(_,e)=> { if(e.PropertyName==nameof(AccountSession.State)) { Raise(nameof(Connected)); if(a.State is SessionState.Inicializando or SessionState.Parada or SessionState.Suspensa) optimizer.Reset(); } };
    }
    private bool inBackground;
    // Nobody is looking at the numbers in the tray, so measure less often there.
    public bool InBackground { get=>inBackground; set { if(inBackground==value)return; inBackground=value; timer.Interval=SampleInterval; } }
    private TimeSpan SampleInterval { get { var t=ResourceOptimizer.Interval(Settings.Profile); return inBackground && t<TimeSpan.FromSeconds(15)?TimeSpan.FromSeconds(15):t; } }
    public static string ProfileName(PerformanceProfile p)=>p switch { PerformanceProfile.Economico=>"Econômico",PerformanceProfile.UltraEconomico=>"Máximo",_=>p.ToString() };
    public void SetProfile(PerformanceProfile profile)
    { Settings.Profile=profile; timer.Interval=SampleInterval; Save(); Log.Information("Perfil alterado para {Profile}; coleta {Seconds}s",profile,timer.Interval.TotalSeconds); Status=$"Modo {ProfileName(profile)} ligado"; }
    public void Save() { try { Store.Save(Settings); } catch(Exception e) { Status="Falha ao salvar: "+e.GetType().Name; Log.Error("Persistência falhou: {Type}",e.GetType().Name); } }
    public void ResetBaseline() { optimizer.Reset(); Recommendation="Comparação recomeçada."; }
    private async Task<(List<(int Id,string Role)> Ids,Dictionary<int,AccountSession> Owners,bool Complete,Dictionary<AccountSession,Microsoft.Web.WebView2.Wpf.WebView2?> Views)> MapProcesses()
    {
        var ids=new List<(int Id,string Role)> { (Environment.ProcessId,"Deck") };
        bool enumerationOk=true;
        var owners=new Dictionary<int,AccountSession>();
        var views=Accounts.ToDictionary(a=>a,a=>a.Browser);
        if(Manager.Environment is {} env)
        {
            try
            {
                var snapshot=await env.GetProcessExtendedInfosAsync();
                foreach(var entry in snapshot)
                {
                    var p=entry.ProcessInfo;
                    ids.Add(((int)p.ProcessId,p.Kind.ToString()));
                    if(p.Kind!=Microsoft.Web.WebView2.Core.CoreWebView2ProcessKind.Renderer)continue;
                    var roots=entry.AssociatedFrameInfos.Select(frame=>{
                        while(frame.ParentFrameInfo is {} parent)frame=parent;
                        return frame.FrameId;
                    }).Distinct().ToArray();
                    if(roots.Length!=1 || roots[0]==0)continue;
                    var matches=Accounts.Where(a=>views[a]==a.Browser && a.Browser?.CoreWebView2?.FrameId==roots[0]).ToArray();
                    if(matches.Length==1)owners[(int)p.ProcessId]=matches[0];
                }
            }
            catch(Exception)
            {
                owners.Clear();
                try { ids.AddRange(env.GetProcessInfos().Select(p=>((int)p.ProcessId,p.Kind.ToString()))); }
                catch(Exception) { enumerationOk=false; }
            }
        }
        return (ids,owners,enumerationOk,views);
    }
    public sealed record MemoryReading(Dictionary<int,double> Processes,Dictionary<AccountSession,double> Accounts);
    public async Task<MemoryReading?> ReadMemory()
    {
        var (ids,owners,complete,_)=await MapProcesses();
        if(!complete)return null;
        return await Task.Run(()=>{
            try
            {
                var all=new Dictionary<int,double>();
                foreach(int id in ids.Select(p=>p.Id).Distinct()) { using var p=Process.GetProcessById(id); all[id]=p.PrivateMemorySize64/1048576d; }
                return new MemoryReading(all,owners.GroupBy(o=>o.Value).ToDictionary(g=>g.Key,g=>g.Sum(o=>all[o.Key])));
            }
            catch(Exception) { return null; }
        });
    }
    private async void Tick(object? sender,EventArgs e)
    {
        if(sampling || disposed) return; sampling=true;
        try
        {
            var (ids,owners,enumerationOk,views)=await MapProcesses(); if(disposed)return;
            var s=await Task.Run(()=>telemetry.Sample(ids)); if(disposed) return;
            foreach(var a in Accounts)
            {
                var rows=telemetry.Processes.Where(p=>owners.GetValueOrDefault(p.Pid)==a).ToArray();
                a.PrivateMb=views[a]==a.Browser && rows.Length>0 ? rows.Sum(p=>p.PrivateMb) : null;
            }
            if(!enumerationOk) s=s with { Complete=false };
            LastSample=s; peak=Math.Max(peak,s.PrivateMb); Memory=$"{s.PrivateMb:F0} MB"; Cpu=s.CpuPercent is {} c?$"{c:F1}%":"—";
            Recommendation=optimizer.Observe(s);
            // Opt-in. The window applies the matching memory target after the sample.
            if(Settings.AutoOptimize && Settings.Profile==PerformanceProfile.Normal && Recommendation.StartsWith("Memória acima",StringComparison.Ordinal)) SetProfile(PerformanceProfile.Economico);
            if(s.At-lastStore>=TimeSpan.FromSeconds(30)) { await Task.Run(()=>Store.Sample(s)); lastStore=s.At; }
            if(s.At-lastPrune>=TimeSpan.FromHours(1)) { await Task.Run(()=>Store.Prune(Settings.HistoryDays)); lastPrune=s.At; }
            double accountsTotal=Accounts.Sum(a=>a.PrivateMb??0);
            foreach(var a in Accounts) { a.MemoryShare=accountsTotal>0?(a.PrivateMb??0)/accountsTotal*100:0; a.Pulse(); }
            Processes=telemetry.Processes.Select(p=>p with { Label=owners.TryGetValue(p.Pid,out var owner)?owner.Name:p.Role switch
                { "Deck"=>"Nexo (esta janela)","Browser"=>"Navegador · compartilhado","Gpu"=>"Vídeo · compartilhado","Utility"=>"Serviços · compartilhado","Renderer"=>"Página do jogo",_=>p.Role } })
                .OrderByDescending(p=>p.PrivateMb).ToArray();
            Raise(nameof(Peak)); Raise(nameof(Processes)); Raise(nameof(Uptime)); Raise(nameof(Connected)); Raise(nameof(Details)); Sampled?.Invoke();
        }
        catch(Exception ex) { Log.Warning("Coleta falhou: {Type}",ex.GetType().Name); Status="Coleta parcial; ver logs."; }
        finally { sampling=false; }
    }
    public void Dispose() { disposed=true; timer.Stop(); Manager.Dispose(); Save(); }
}
