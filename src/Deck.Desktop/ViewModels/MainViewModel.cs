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
    public IReadOnlyList<ProcessMetric> Processes => telemetry.Processes;
    private readonly Telemetry telemetry=new();
    private readonly ResourceOptimizer optimizer=new();
    private readonly DispatcherTimer timer=new();
    private readonly Stopwatch uptime=Stopwatch.StartNew();
    private bool sampling,disposed;
    private DateTimeOffset lastStore=DateTimeOffset.MinValue,lastPrune=DateTimeOffset.MinValue;
    private string memory="—",cpu="—",status="Pronto. Inicie uma conta para abrir o jogo.",recommendation="Aguardando amostras.";
    private double peak;
    public ResourceSample? LastSample { get; private set; }
    public string Memory { get=>memory; private set=>Set(ref memory,value); }
    public string Cpu { get=>cpu; private set=>Set(ref cpu,value); }
    public string Status { get=>status; set=>Set(ref status,value); }
    public string Recommendation { get=>recommendation; private set=>Set(ref recommendation,value); }
    public string Uptime => uptime.Elapsed.ToString(@"dd\.hh\:mm\:ss");
    public string Connected => $"{Accounts.Count(a=>a.IsConnected)} / 4 WebSockets";
    public string Details => LastSample is {} s ? $"{s.Processes} processos · {s.Threads} threads · {s.Handles} handles · pico privado {peak:F0} MB · GPU indisponível\nWorking set agregado {s.WorkingSetMb:F0} MB (páginas compartilhadas podem repetir) · {(s.Complete?"amostra medida":"amostra parcial")} · reconexões {Accounts.Sum(a=>a.Reconnects)}" : "Aguardando coleta de processos.";
    public event Action? Sampled;
    public MainViewModel(DeckSettings settings,Store store,bool testMode=false)
    {
        Settings=settings; Store=store; Manager=new(settings,store,App.DataRoot,testMode);
        timer.Interval=ResourceOptimizer.Interval(settings.Profile); timer.Tick+=Tick; timer.Start();
        foreach(var a in Accounts) a.PropertyChanged+=(_,e)=> { if(e.PropertyName==nameof(AccountSession.State)) { Raise(nameof(Connected)); if(a.State is SessionState.Inicializando or SessionState.Parada or SessionState.Suspensa) optimizer.Reset(); } };
    }
    public void SetProfile(PerformanceProfile profile)
    { Settings.Profile=profile; timer.Interval=ResourceOptimizer.Interval(profile); Save(); Log.Information("Perfil alterado para {Profile}; coleta {Seconds}s",profile,timer.Interval.TotalSeconds); Status=$"Perfil {profile} · coleta a cada {timer.Interval.TotalSeconds}s"; }
    public void Save() { try { Store.Save(Settings); } catch(Exception e) { Status="Falha ao salvar: "+e.GetType().Name; Log.Error("Persistência falhou: {Type}",e.GetType().Name); } }
    public void ResetBaseline() { optimizer.Reset(); Recommendation="Linha de base reiniciada."; }
    private async void Tick(object? sender,EventArgs e)
    {
        if(sampling || disposed) return; sampling=true;
        try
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
                    if(disposed)return;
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
            var s=await Task.Run(()=>telemetry.Sample(ids)); if(disposed) return;
            foreach(var a in Accounts)
            {
                var rows=telemetry.Processes.Where(p=>owners.GetValueOrDefault(p.Pid)==a).ToArray();
                a.PrivateMb=views[a]==a.Browser && rows.Length>0 ? rows.Sum(p=>p.PrivateMb) : null;
            }
            if(!enumerationOk) s=s with { Complete=false };
            LastSample=s; peak=Math.Max(peak,s.PrivateMb); Memory=$"{s.PrivateMb:F0} MB"; Cpu=s.CpuPercent is {} c?$"{c:F1}%":"—";
            Recommendation=optimizer.Observe(s);
            // Auto action is opt-in and changes only the deck's collection interval.
            if(Settings.AutoOptimize && Settings.Profile==PerformanceProfile.Normal && Recommendation.StartsWith("Memória acima",StringComparison.Ordinal)) SetProfile(PerformanceProfile.Economico);
            if(s.At-lastStore>=TimeSpan.FromSeconds(30)) { await Task.Run(()=>Store.Sample(s)); lastStore=s.At; }
            if(s.At-lastPrune>=TimeSpan.FromHours(1)) { await Task.Run(()=>Store.Prune(Settings.HistoryDays)); lastPrune=s.At; }
            foreach(var a in Accounts) a.Pulse(); Raise(nameof(Processes)); Raise(nameof(Uptime)); Raise(nameof(Connected)); Raise(nameof(Details)); Sampled?.Invoke();
        }
        catch(Exception ex) { Log.Warning("Coleta falhou: {Type}",ex.GetType().Name); Status="Coleta parcial; ver logs."; }
        finally { sampling=false; }
    }
    public void Dispose() { disposed=true; timer.Stop(); Manager.Dispose(); Save(); }
}
