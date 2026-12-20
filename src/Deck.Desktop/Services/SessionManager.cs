using Deck.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Serilog;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Deck.Desktop.Services;

public sealed class SessionManager : IDisposable
{
    private Task<CoreWebView2Environment>? environmentTask;
    private readonly string dataPath;
    private readonly Dispatcher dispatcher;
    public CoreWebView2Environment? Environment { get; private set; }
    public AccountSession[] Sessions { get; }
    public bool Stopping { get; private set; }
    public bool TestMode { get; }
    public SessionManager(DeckSettings settings, Store store, string root, bool testMode=false)
    {
        TestMode=testMode;
        dataPath = System.IO.Path.Combine(root, "WebView2"); dispatcher = Dispatcher.CurrentDispatcher;
        Sessions = settings.Accounts.OrderBy(a => a.Slot).Select(a => new AccountSession(a, this, store, settings)).ToArray();
        NetworkChange.NetworkAvailabilityChanged += NetworkChanged;
    }
    public Task<CoreWebView2Environment> GetEnvironment() => environmentTask ??= CreateEnvironment();
    private async Task<CoreWebView2Environment> CreateEnvironment()
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, dataPath, new CoreWebView2EnvironmentOptions { AreBrowserExtensionsEnabled = true });
            Environment = env;
            env.BrowserProcessExited += (_, e) =>
            {
                if (Stopping || Environment != env) return;
                Environment = null; environmentTask = null;
                if (e.BrowserProcessExitKind == CoreWebView2BrowserProcessExitKind.Failed)
                    foreach (var s in Sessions.Where(s => s.Wanted)) s.ScheduleRecovery("Processo do navegador terminou");
            };
            return env;
        }
        catch { environmentTask = null; throw; }
    }
    private void NetworkChanged(object? sender, NetworkAvailabilityEventArgs e) => dispatcher.BeginInvoke(() =>
    {
        if (Stopping) return;
        Log.Information("Interface de rede disponível: {Available}", e.IsAvailable);
        foreach (var s in Sessions) s.NetworkChanged(e.IsAvailable);
    });
    public Task StartAll() => Task.WhenAll(Sessions.Select(s => s.StartOrLogin()));
    public async Task RestartAll() { foreach (var s in Sessions) { await s.Restart(); await Task.Delay(300); } }
    public void Dispose() { Stopping = true; NetworkChange.NetworkAvailabilityChanged -= NetworkChanged; foreach (var s in Sessions) s.Dispose(); }
}

public sealed class AccountSession : Observable, IDisposable
{
    private readonly SessionManager manager;
    private readonly Store store;
    private readonly DeckSettings settings;
    private readonly RecoveryPolicy recovery = new();
    private readonly SemaphoreSlim lifecycle = new(1, 1);
    private CancellationTokenSource? pendingRetry;
    private readonly HashSet<string> candidates = [];
    private readonly HashSet<string> sockets = [];
    private readonly List<(CoreWebView2DevToolsProtocolEventReceiver Receiver, EventHandler<CoreWebView2DevToolsProtocolEventReceivedEventArgs> Handler)> receivers = [];
    private int generation;
    private SessionState state;
    private string lastError = "—";
    private string extensionStatus = "Desativada";
    private DateTimeOffset? connectedAt;
    public AccountSettings Account { get; }
    internal LocalLogin Login=>new(Account.ProfileName);
    private int loginRequest;
    private string loginStatus="";
    public string LoginStatus { get=>loginStatus; private set=>Set(ref loginStatus,value); }
    // Only top-level documents. Third-party verification frames still run inside the game.
    internal static bool AllowedPage(string address) =>
        Uri.TryCreate(address,UriKind.Absolute,out var uri) && uri.Scheme=="https" &&
        uri.IsDefaultPort && uri.UserInfo.Length==0 &&
        uri.IdnHost is "pokeidle.io" or "www.pokeidle.io" or "accounts.google.com" or "discord.com";

    public Task StartOrLogin()
    {
        if(Browser?.CoreWebView2 is {} c && Login.Exists && !IsConnected)
        {
            if(c.Source=="https://pokeidle.io/app")_ = LoginOnce(c);
            else if(c.Source=="https://pokeidle.io/")c.Navigate("https://pokeidle.io/app");
            return Task.CompletedTask;
        }
        return Start();
    }
    internal void CancelLogin(){ loginRequest++; LoginStatus=""; }
    private async Task LoginOnce(CoreWebView2 c)
    {
        if(manager.TestMode||!Login.Exists||IsConnected)return;
        if(Account.Extensions.Any(x=>x.Enabled))
        {
            LoginStatus="Login automático pausado. Desative as extensões e reinicie a conta.";
            return;
        }
        int request=++loginRequest;
        LoginStatus="Aguardando formulário ou sessão";
        try
        {
            var result=await Login.TryOnce(c,()=>request==loginRequest && Wanted && !IsConnected);
            if(request==loginRequest)LoginStatus=IsConnected?"":result;
        }
        catch(Exception e)
        {
            if(request!=loginRequest)return;
            LoginStatus="Confira o acesso salvo";
            Log.ForContext("Slot",Account.Slot).Warning("Acesso automático indisponível: {Type}",e.GetType().Name);
        }
    }
    public ContentControl Surface { get; } = new();
    public WebView2? Browser { get; private set; }
    private bool wanted;
    public bool Wanted { get=>wanted; private set=>Set(ref wanted,value); }
    public Task TogglePower()
    {
        if(!Wanted){recovery.Reset();return StartOrLogin();}
        Stop(false);
        return Task.CompletedTask;
    }
    public int Reconnects { get; private set; }
    public SessionState State { get => state; private set { if (Set(ref state,value)) { Raise(nameof(StatusText)); Raise(nameof(IsConnected)); } } }
    public bool IsConnected => State == SessionState.Conectada;
    public string StatusText => State switch { SessionState.PaginaCarregada => "Página carregada · login/jogo não verificado", SessionState.Conectada => "WebSocket conectado · atividade não verificada", _ => State.ToString() };
    public string LastError { get => lastError; private set => Set(ref lastError,value); }
    public string ExtensionStatus { get => extensionStatus; private set => Set(ref extensionStatus,value); }
    public string Name { get => Account.Name; set { if (string.IsNullOrWhiteSpace(value) || value.Length>40) return; Account.Name=value.Trim(); Raise(); } }
    public string Uptime => connectedAt is { } at ? (DateTimeOffset.UtcNow-at).ToString(@"dd\.hh\:mm\:ss") : "—";
    public string Activity => "Atividade de jogo: não verificada";
    private double? privateMb;
    public double? PrivateMb { get=>privateMb; internal set { if(Set(ref privateMb,value)){Raise(nameof(RamLabel));Raise(nameof(Consumption));} } }
    public string RamLabel=>PrivateMb is double mb ? $"{mb:F0} MB" : "—";
    public string Consumption => $"Memória privada dos renderizadores exclusivos: {RamLabel}. Processos compartilhados entram apenas no total.";
    public AccountSession(AccountSettings account, SessionManager manager, Store store, DeckSettings settings)
    { Account=account; this.manager=manager; this.store=store; this.settings=settings; }
    private void Transition(SessionState next, string detail)
    {
        if (State == next) return;
        if (next != SessionState.Conectada) connectedAt=null;
        State=next; Account.LastState=next.ToString();
        Log.ForContext("Slot",Account.Slot).Information("Estado {State}: {Detail}",next,detail);
        try { store.Event(Account.Slot,next.ToString(),detail); } catch (Exception e) { Log.Error("Falha ao persistir evento: {Type}",e.GetType().Name); }
    }
    public Task Start()=>StartCore(true);
    private async Task StartCore(bool autoLogin)
    {
        if (manager.Stopping) return;
        Wanted=true; await lifecycle.WaitAsync();
        try
        {
            if (!Wanted || manager.Stopping || Browser != null) return;
            var epoch=++generation;
            Transition(SessionState.Inicializando,"Criando perfil isolado");
            var env=await manager.GetEnvironment();
            if (!Wanted || manager.Stopping || epoch!=generation) return;
            var view=new WebView2 { CreationProperties=new CoreWebView2CreationProperties { ProfileName=Account.ProfileName } };
            Browser=view; Surface.Content=view;
            await view.EnsureCoreWebView2Async(env);
            if (!Wanted || manager.Stopping || epoch!=generation) return;
            var core=view.CoreWebView2;
            core.IsMuted=Account.Muted;
            if(manager.TestMode) core.SetVirtualHostNameToFolderMapping("pokeidle.io",Path.Combine(App.DataRoot,"fixture"),CoreWebView2HostResourceAccessKind.DenyCors);
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreHostObjectsAllowed=false;
            core.Settings.IsWebMessageEnabled=false;
            core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.IsGeneralAutofillEnabled=false;
            core.PermissionRequested += (_,e) => e.State=CoreWebView2PermissionState.Deny;
            core.DownloadStarting += (_,e) => e.Cancel=true;
            core.NewWindowRequested += (_,e) => { e.Handled=true; if (e.IsUserInitiated && AllowedPage(e.Uri)) core.Navigate(e.Uri); else LoginStatus="Janela externa bloqueada."; };
            core.NavigationStarting += (_,e) =>
            {
                if (epoch!=generation) return;
                if (!AllowedPage(e.Uri) && e.Uri!="about:blank") { e.Cancel=true; CancelLogin(); LoginStatus="Navegação externa bloqueada."; return; }
                CancelLogin(); candidates.Clear(); sockets.Clear(); Transition(SessionState.Carregando,"Navegação HTTPS");
            };
            core.NavigationCompleted += (_,e) =>
            {
                if (epoch!=generation || !Wanted) return;
                if (e.IsSuccess) {
                    if (sockets.Count==0) Transition(SessionState.PaginaCarregada,"Carregamento concluído; autenticação não inferida");
                    if(autoLogin && core.Source=="https://pokeidle.io/app"){autoLogin=false;_ = LoginOnce(core);}
                }
                else if (e.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled)
                {
                    LastError=e.WebErrorStatus.ToString();
                    Log.ForContext("Slot",Account.Slot).Warning("Navegação falhou: {Status}",e.WebErrorStatus);
                    if (e.WebErrorStatus is CoreWebView2WebErrorStatus.Disconnected or CoreWebView2WebErrorStatus.ConnectionAborted or CoreWebView2WebErrorStatus.ConnectionReset or CoreWebView2WebErrorStatus.Timeout or CoreWebView2WebErrorStatus.ServerUnreachable or CoreWebView2WebErrorStatus.HostNameNotResolved) ScheduleRecovery("Falha transitória de navegação");
                    else Transition(SessionState.Falha,"Falha não transitória; intervenção manual");
                }
            };
            core.ProcessFailed += (_,e) =>
            {
                if (epoch!=generation) return;
                LastError=e.ProcessFailedKind.ToString();
                if (e.ProcessFailedKind==CoreWebView2ProcessFailedKind.RenderProcessExited) ScheduleRecovery("Renderizador terminou");
                else if (e.ProcessFailedKind==CoreWebView2ProcessFailedKind.RenderProcessUnresponsive) Transition(SessionState.Falha,"Página sem resposta; reinício manual disponível");
                // BrowserProcessExited is coordinated once by the shared environment.
            };
            await ObserveSockets(core,epoch);
            // Do not navigate if the profile's extension state could not be verified.
            await ApplyExtension(false);
            if (epoch==generation && Wanted) core.Navigate(manager.TestMode?"https://pokeidle.io/index.html":"https://pokeidle.io/app");
        }
        catch (Exception e) { if(!Wanted||manager.Stopping)return; Wanted=false; LastError=e.GetType().Name; DestroyView(); Transition(SessionState.Falha,"Inicialização falhou; verifique Runtime e diagnóstico"); Log.ForContext("Slot",Account.Slot).Error("Inicialização falhou: {Type} HRESULT {Code}",e.GetType().Name,e.HResult); }
        finally { lifecycle.Release(); }
    }
    private async Task ObserveSockets(CoreWebView2 core, int epoch)
    {
        void Watch(string name, Action<JsonElement> handle)
        {
            var receiver=core.GetDevToolsProtocolEventReceiver(name);
            EventHandler<CoreWebView2DevToolsProtocolEventReceivedEventArgs> callback=(_,e) =>
            { if(epoch!=generation) return; try { using var doc=JsonDocument.Parse(e.ParameterObjectAsJson); handle(doc.RootElement); } catch(JsonException) { } };
            receiver.DevToolsProtocolEventReceived+=callback; receivers.Add((receiver,callback));
        }
        Watch("Network.webSocketCreated",r => { if(Uri.TryCreate(r.GetProperty("url").GetString(),UriKind.Absolute,out var u) && u.Scheme=="wss" && (u.Host=="pokeidle.io" || u.Host.EndsWith(".pokeidle.io",StringComparison.OrdinalIgnoreCase))) candidates.Add(r.GetProperty("requestId").GetString()!); });
        Watch("Network.webSocketHandshakeResponseReceived",r =>
        {
            var id=r.GetProperty("requestId").GetString()!;
            if(candidates.Contains(id) && r.GetProperty("response").GetProperty("status").GetInt32()==101)
            { sockets.Add(id); connectedAt??=DateTimeOffset.UtcNow; pendingRetry?.Cancel(); pendingRetry=null; Transition(SessionState.Conectada,"Handshake WebSocket confirmado"); }
        });
        Watch("Network.webSocketClosed",r => { var id=r.GetProperty("requestId").GetString()!; candidates.Remove(id); if(sockets.Remove(id) && sockets.Count==0) { Transition(SessionState.Desconectada,"WebSocket fechado; aguardando reconexão do próprio jogo"); _=CheckClosedSocket(epoch); } });
        // No frame listener: payloads and credentials never enter logs or app storage.
        try { await core.CallDevToolsProtocolMethodAsync("Network.enable","{\"maxTotalBufferSize\":0,\"maxResourceBufferSize\":0}"); }
        catch(Exception e) { Log.ForContext("Slot",Account.Slot).Warning("Observação de conexão indisponível: {Type}",e.GetType().Name); }
    }
    private async Task CheckClosedSocket(int epoch)
    {
        await Task.Delay(TimeSpan.FromSeconds(45));
        if(epoch==generation && Wanted && State==SessionState.Desconectada && sockets.Count==0) ScheduleRecovery("WebSocket fechado há 45s sem reconexão nativa");
    }
    public void NetworkChanged(bool available)
    {
        if (!Wanted) return;
        if (!available) { sockets.Clear(); Transition(SessionState.Desconectada,"Windows informou ausência de interface de rede"); }
        else if (State==SessionState.Desconectada) ScheduleRecovery("Interface de rede retornou");
    }
    public void ScheduleRecovery(string reason)
    {
        if(!Wanted || manager.Stopping || pendingRetry!=null) return;
        var delay=recovery.Next(DateTimeOffset.UtcNow,Random.Shared.NextDouble());
        if(delay==null) { Transition(SessionState.Falha,"Limite de cinco tentativas/15 min; reinicie manualmente"); return; }
        Transition(SessionState.Reconectando,reason);
        var cancel=new CancellationTokenSource(); pendingRetry=cancel;
        _=Recover(delay.Value,cancel);
    }
    private async Task Recover(TimeSpan delay,CancellationTokenSource cancel)
    {
        try
        {
            await Task.Delay(delay,cancel.Token);
            if(!Wanted || manager.Stopping) return;
            if (!NetworkInterface.GetIsNetworkAvailable()) { Transition(SessionState.Desconectada,"Sem rede; aguardando evento do Windows"); return; }
            await lifecycle.WaitAsync(cancel.Token);
            try { DestroyView(); Reconnects++; Raise(nameof(Reconnects)); } finally { lifecycle.Release(); }
            await StartCore(false);
        }
        catch(OperationCanceledException) { }
        catch(Exception e) { LastError=e.GetType().Name; Transition(SessionState.Falha,"Falha na recuperação"); }
        finally { if(pendingRetry==cancel) pendingRetry=null; cancel.Dispose(); }
    }
    public async Task Restart() { Stop(false); recovery.Reset(); await Start(); }
    public void Stop(bool suspended=true)
    { Wanted=false; pendingRetry?.Cancel(); pendingRetry=null; DestroyView(); Transition(suspended?SessionState.Suspensa:SessionState.Parada,"Controle fechado; perfil preservado"); }
    private void DestroyView()
    {
        CancelLogin(); generation++; PrivateMb=null;
        foreach(var (receiver,handler) in receivers) receiver.DevToolsProtocolEventReceived-=handler;
        receivers.Clear(); sockets.Clear(); candidates.Clear(); Surface.Content=null; Browser?.Dispose(); Browser=null; connectedAt=null;
    }
    public async Task ChangeExtension(string folder,bool? enabled)
    {
        await lifecycle.WaitAsync();
        CancelLogin();
        var original=Account.Extensions;
        try
        {
            if(enabled==true) ExtensionPolicy.ValidateFolder(folder);
            var next=original.ToList();
            int index=next.FindIndex(x=>StringComparer.OrdinalIgnoreCase.Equals(x.Folder,folder));
            if(index<0 && enabled!=null) next.Add(new(folder,enabled.Value));
            else if(index>=0 && enabled==null) next.RemoveAt(index);
            else if(index>=0) next[index]=next[index] with {Enabled=enabled==true};
            try { await ApplyExtension(true,next); }
            catch { await ApplyExtension(false,original); throw; }
            Account.Extensions=next;
        }
        finally { lifecycle.Release(); }
    }

    private async Task ApplyExtension(bool reload,List<DeckExtension>? desired=null)
    {
        var items=desired??Account.Extensions;
        if(Browser?.CoreWebView2 is not {} core) { ExtensionStatus="Alterações ao ligar a conta"; return; }
        var installed=await core.Profile.GetBrowserExtensionsAsync();
        foreach(var ext in installed)
        {
            if(LocalLogin.IsRuntimeComponent(ext.Id))continue;
            if(!items.Any(x=>x.Id==ext.Id && x.Enabled) && ext.IsEnabled) await ext.EnableAsync(false);
            if(!items.Any(x=>x.Id==ext.Id) && Account.Extensions.Any(x=>x.Id==ext.Id)) await ext.RemoveAsync();
        }
        var errors=new List<string>();
        for(int i=0;i<items.Count;i++)
        {
            var item=items[i];
            if(!item.Enabled) continue;
            var existing=installed.FirstOrDefault(x=>x.Id==item.Id);
            try
            {
                ExtensionPolicy.ValidateFolder(item.Folder);
                var ext=existing??await core.Profile.AddBrowserExtensionAsync(item.Folder);
                if(items.Where((_,j)=>j!=i).Any(x=>x.Id==ext.Id)) throw new InvalidDataException("Extensão já cadastrada.");
                items[i]=item with {Id=ext.Id};
                await ext.EnableAsync(true);
            }
            catch(Exception)
            {
                if(existing?.IsEnabled==true) await existing.EnableAsync(false);
                if(reload) throw;
                errors.Add(Path.GetFileName(item.Folder));
            }
        }
        ExtensionStatus=errors.Count==0 ? $"{items.Count(x=>x.Enabled)} ativa(s)" : "Falha ao carregar "+string.Join(", ",errors);
        if(reload) core.Reload();
    }
    public async Task ClearCache()
    {
        if(Browser?.CoreWebView2 is not {} core)throw new InvalidOperationException("Inicie a conta primeiro.");
        await core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.DiskCache);
    }
    public void SetMuted(bool muted)
    {
        if(Browser?.CoreWebView2 is {} core)core.IsMuted=muted;
        Account.Muted=muted;
    }
    public async Task<bool> Optimize(bool clearCache=true, int delayMs=0)
    {
        if(Browser?.CoreWebView2 is not {} core)throw new InvalidOperationException();
        if(delayMs>0)await Task.Delay(delayMs);
        if(Browser?.CoreWebView2!=core)throw new InvalidOperationException();
        if(clearCache)await ClearCache().WaitAsync(TimeSpan.FromSeconds(8));
        if(Browser?.CoreWebView2!=core)throw new InvalidOperationException();
        var old=core.MemoryUsageTargetLevel;
        core.MemoryUsageTargetLevel=CoreWebView2MemoryUsageTargetLevel.Low;
        try
        {
            var hold=Task.Delay(15000);
            bool collected=false;
            try
            {
                await core.CallDevToolsProtocolMethodAsync("HeapProfiler.collectGarbage","{}").WaitAsync(TimeSpan.FromSeconds(5));
                collected=true;
            }
            catch(Exception ex)
            {
                Log.Warning("Coleta JS indisponível na conta {Slot}: {Type}",Account.Slot,ex.GetType().Name);
            }
            await hold;
            if(Browser?.CoreWebView2!=core)throw new InvalidOperationException();
            return collected;
        }
        finally { if(Browser?.CoreWebView2==core)core.MemoryUsageTargetLevel=old; }
    }
    public void Pulse() => Raise(nameof(Uptime));
    public void Dispose() => Stop(false);
}
