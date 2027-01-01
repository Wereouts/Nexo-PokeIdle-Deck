using Deck.Core;
using Deck.Desktop.Services;
using System.Diagnostics;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Deck.Desktop;
public static class SelfTest
{
    // Two halves with separate data can run side by side: --self-test --part=1 and --self-test --part=2.
    internal static readonly int Part=Environment.GetCommandLineArgs().Contains("--part=1")?1:Environment.GetCommandLineArgs().Contains("--part=2")?2:0;
    internal static readonly string Suffix=Part==0?"":"-"+Part;
    public static async Task Run(MainWindow window)
    {
        var results=new List<object>(); var model=window.Model;
        void Capture(string name)
        {
            window.UpdateLayout();
            var visual=(FrameworkElement)window.Content;
            var bmp=new RenderTargetBitmap((int)visual.ActualWidth,(int)visual.ActualHeight,96,96,PixelFormats.Pbgra32); bmp.Render(visual);
            var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bmp));
            using var output=File.Create(Path.Combine(AppContext.BaseDirectory,name+".png")); encoder.Save(output);
        }
        async Task Check(string name,Func<Task> test,int part=0)
        {
            if(part!=0 && Part!=0 && part!=Part)return;
            var watch=Stopwatch.StartNew();
            try { await test().WaitAsync(TimeSpan.FromSeconds(40)); results.Add(new {name,status="PASS",milliseconds=watch.ElapsedMilliseconds}); }
            catch(Exception e) { results.Add(new {name,status="FAIL",error=e.GetType().Name+": "+e.Message}); }
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory,$"selftest-progress{Suffix}.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions {WriteIndented=true}));
        }
        void Assert(bool condition,string message) { if(!condition)throw new InvalidOperationException(message); }
        async Task Loaded(AccountSession s)
        {
            for(int i=0;i<100;i++) { if(s.Browser?.CoreWebView2!=null && await s.Browser.CoreWebView2.ExecuteScriptAsync("document.readyState === 'complete' && document.title === 'Deck fixture'").WaitAsync(TimeSpan.FromSeconds(3))=="true") return; await Task.Delay(100); }
            throw new TimeoutException("Página local não carregou.");
        }
        var fixture=Path.Combine(App.DataRoot,"fixture"); Directory.CreateDirectory(fixture);
        File.WriteAllText(Path.Combine(fixture,"index.html"),"<!doctype html><html><head><title>Deck fixture</title></head><body style='background:#132332;color:#55e0bc;font:24px sans-serif'><h1>Deck • teste local</h1><p>Sem conexão ao jogo.</p><script>window.fixtureTicks=0;setInterval(()=>window.fixtureTicks++,1000);</script></body></html>");
        window.ShowSection("Grade");
        if(Part!=2) { await Task.Delay(150); Capture("ui-shell"); window.ShowSection("Abas"); await Task.Delay(150); Capture("ui-focus"); window.ShowSection("Grade"); }
        await Check("Inicialização de uma conta",async()=> { await model.Accounts[0].Start(); await Loaded(model.Accounts[0]); });
        await Check("Quatro contas simultâneas e perfis",async()=>
        { await model.Manager.StartAll(); foreach(var s in model.Accounts) { await Loaded(s); Assert(s.Browser!.CoreWebView2.Profile.ProfileName==s.Account.ProfileName,"Perfil incorreto"); } });
        await Check("ULTRA por conta, em grupo e após entrar no jogo",part:1,test:async()=>{
            const string setup="""
                (()=>{
                  const host=document.createElement('div');
                  host.id='app';
                  host.innerHTML='<button id="btn-config"></button><div id="modal" class="hidden"></div><button id="ultra-sair"></button>';
                  document.body.append(host);
                  const modal=host.querySelector('#modal');
                  host.querySelector('#btn-config').onclick=()=>{
                    modal.classList.remove('hidden');
                    modal.innerHTML='<div id="cfg-corpo"><button aria-checked="false" id="cfg-ultra"></button></div>';
                    modal.querySelector('button').onclick=()=>{
                      document.documentElement.classList.add('modo-ultra');
                      modal.classList.add('hidden');
                      modal.replaceChildren();
                    };
                  };
                  host.querySelector('#ultra-sair').onclick=()=>document.documentElement.classList.remove('modo-ultra');
                })()
                """;
            async Task AssertMode(int mask)
            {
                foreach(var s in model.Accounts)
                {
                    var on=await s.Browser!.CoreWebView2.ExecuteScriptAsync("document.documentElement.classList.contains('modo-ultra')")=="true";
                    Assert(on==((mask & (1<<(s.Account.Slot-1)))!=0),s.Name+" estado ULTRA incorreto");
                }
            }
            var first=model.Accounts[0];
            var core=first.Browser!.CoreWebView2;
            foreach(var s in model.Accounts) await s.Browser!.CoreWebView2.ExecuteScriptAsync(setup);
            await core.ExecuteScriptAsync("document.getElementById('app').classList.add('hidden')");
            await window.ChangeUltra(null);
            await AssertMode(14);
            await core.ExecuteScriptAsync("document.getElementById('app').classList.remove('hidden')");
            await window.ChangeUltra(null,refresh:true);
            await AssertMode(15);
            await window.ChangeUltra(first);
            await AssertMode(14);
            await window.ChangeUltra(null);
            await AssertMode(15);
            await window.ChangeUltra(null);
            await AssertMode(0);
            await core.ExecuteScriptAsync("document.getElementById('modal').classList.remove('hidden')");
            await window.ChangeUltra(first,true);
            await AssertMode(0);
            foreach(var s in model.Accounts) await s.Browser!.CoreWebView2.ExecuteScriptAsync("document.getElementById('app').remove()");
        });
        bool previousRun=File.Exists(Path.Combine(App.DataRoot,"persist-marker"));
        if(previousRun) await Check("Cookies persistem entre execuções do aplicativo",async()=>
        { foreach(var s in model.Accounts) { var cookies=await s.Browser!.CoreWebView2.CookieManager.GetCookiesAsync("https://pokeidle.io/"); Assert(cookies.Any(c=>c.Name=="deck_test" && c.Value==s.Account.Slot.ToString()),"Cookie de execução anterior ausente"); } });
        await Check("Isolamento de cookies e localStorage",async()=>
        {
            foreach(var s in model.Accounts)
            {
                var core=s.Browser!.CoreWebView2; var cm=core.CookieManager; var c=cm.CreateCookie("deck_test",s.Account.Slot.ToString(),"pokeidle.io","/"); c.Expires=DateTime.UtcNow.AddDays(1); c.IsSecure=true; cm.AddOrUpdateCookie(c);
                await core.ExecuteScriptAsync($"localStorage.setItem('deck_test','{s.Account.Slot}')");
            }
            foreach(var s in model.Accounts)
            {
                var core=s.Browser!.CoreWebView2; var cookies=await core.CookieManager.GetCookiesAsync("https://pokeidle.io/"); Assert(cookies.Single(c=>c.Name=="deck_test").Value==s.Account.Slot.ToString(),"Cookie compartilhado");
                Assert(await core.ExecuteScriptAsync("localStorage.getItem('deck_test')")==$"\"{s.Account.Slot}\"","localStorage compartilhado");
            }
        });
        await Check("Persistência após recriar controle",part:1,test:async()=>
        { var s=model.Accounts[0]; await s.Restart(); await Loaded(s); Assert((await s.Browser!.CoreWebView2.CookieManager.GetCookiesAsync("https://pokeidle.io/")).Any(c=>c.Name=="deck_test" && c.Value=="1"),"Cookie não persistiu"); });
        await Check("Desligar e ligar mantém histórico, cookies e demais contas",part:1,test:async()=>
        {
            var a=model.Accounts[1];var other=model.Accounts[0].Browser;
            await a.TogglePower();
            Assert(!a.Wanted && a.Browser==null && model.Store.RecentEvents(2).Contains("Parada"),"Desligamento incompleto");
            await a.TogglePower();await Loaded(a);
            Assert(a.Wanted && other==model.Accounts[0].Browser && (await a.Browser!.CoreWebView2.CookieManager.GetCookiesAsync("https://pokeidle.io/")).Any(c=>c.Name=="deck_test"&&c.Value=="2"),"Perfil não retomado");
        });
        await Check("Troca dos nove layouts preserva controles",part:1,test:async()=>
        { var views=model.Accounts.Select(a=>a.Browser).ToArray(); foreach(var l in Enum.GetValues<DeckLayout>()) { window.ShowSection(l.ToString()); await Task.Delay(100); Assert(model.Accounts.Select(a=>a.Browser).SequenceEqual(views),"Controle recriado ao trocar layout"); } window.ShowSection("Grade"); });
        await Check("Foco amplia área e zoom sem recarregar a página",part:1,test:async()=>
        {
            var account=model.Accounts[model.Settings.SelectedSlot-1];
            var browser=account.Browser!;
            await Task.Delay(300);
            var width=browser.ActualWidth;
            var zoom=browser.ZoomFactor;
            await browser.CoreWebView2.ExecuteScriptAsync("window.deckFocusTest=42");
            window.ShowSection("Abas"); await Task.Delay(350);
            Assert(browser.ActualWidth>width*1.8 && browser.ZoomFactor>zoom,"Foco não ampliou o jogo");
            window.ShowSection("Grade"); await Task.Delay(350);
            Assert(Math.Abs(browser.ActualWidth-width)<3 && await browser.CoreWebView2.ExecuteScriptAsync("window.deckFocusTest")=="42","Grade alterou a página ou as dimensões");
        });
        await Check("Voltar das ferramentas preserva layout, conta e página",part:1,test:async()=>
        {
            model.Settings.SelectedSlot=3;
            var game=model.Accounts[2].Browser!;
            await game.CoreWebView2.ExecuteScriptAsync("window.deckReturnTest=73");
            foreach(var layout in new[]{DeckLayout.Grade,DeckLayout.Cinema,DeckLayout.Abas})
            {
                window.ShowSection(layout.ToString());
                foreach(var tool in new[]{"Otimizar","Dashboard","Logs","Configurações","Monitoramento"})
                {
                    window.ShowSection(tool);
                    Assert(window.ReturnButton.IsVisible,"Voltar ausente em "+tool);
                }
                if(layout==DeckLayout.Abas)Capture("ui-return");
                window.ReturnButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                await Task.Delay(120);
                Assert(!window.ReturnButton.IsVisible && game.IsVisible && model.Settings.Layout==layout && model.Settings.SelectedSlot==3,"Retorno incorreto");
            }
            Assert(await game.CoreWebView2.ExecuteScriptAsync("window.deckReturnTest")=="73","Página reiniciada");
            window.ShowSection("Grade");
        });
        await Check("Troca dos quatro perfis preserva sessões",part:1,test:()=>
        { foreach(var p in Enum.GetValues<PerformanceProfile>()) model.SetProfile(p); model.SetProfile(PerformanceProfile.Normal); Assert(model.Accounts.All(s=>s.Browser!=null),"Sessão descartada"); return Task.CompletedTask; });
        await Check("Minimização e botão X mantêm controles",part:1,test:async()=>
        { window.WindowState=WindowState.Minimized; await Task.Delay(500); Assert(!window.IsVisible && model.Accounts.All(a=>a.Browser!=null),"Minimização encerrou controle"); window.RestoreWindow(); window.Close(); await Task.Delay(500); Assert(!window.IsVisible && model.Accounts.All(a=>a.Browser!=null),"Fechamento encerrou controle"); window.RestoreWindow(); });
        await Check("Recuperação de queda real do renderizador em fixture",part:1,test:async()=>
        {
            var s=model.Accounts[0]; var count=s.Reconnects;
            try { await s.Browser!.CoreWebView2.CallDevToolsProtocolMethodAsync("Page.crash","{}").WaitAsync(TimeSpan.FromSeconds(3)); } catch(Exception) { }
            for(int i=0;i<200 && s.Reconnects==count;i++) await Task.Delay(100);
            Assert(s.Reconnects>count,"Sem recuperação após Page.crash"); await Loaded(s);
        });
        await Check("Falha de rede simulada e retorno",part:1,test:async()=>
        {
            var s=model.Accounts[1]; s.NetworkChanged(false); Assert(s.State==SessionState.Desconectada,"Sem estado desconectado"); s.NetworkChanged(true);
            var until=DateTime.UtcNow.AddSeconds(20); while(s.State==SessionState.Reconectando && DateTime.UtcNow<until) await Task.Delay(100);
            await Loaded(s);
        });
        await Check("Telemetria real e integridade SQLite",part:1,test:async()=> { await Task.Delay(2500); Assert(model.LastSample?.Processes>=5,"Processos não enumerados"); Assert(model.Store.Integrity()=="ok","SQLite inconsistente"); model.Save(); Assert(model.Store.Load().Accounts.Length==4,"Slots não persistiram"); });
        await Check("Memória individual medida para os quatro perfis",part:1,test:async()=>
        {
            for(int i=0;i<12 && model.Accounts.Any(a=>a.PrivateMb==null);i++)await Task.Delay(500);
            Assert(model.Accounts.All(a=>a.PrivateMb>0) && model.Accounts.Sum(a=>a.PrivateMb)<model.LastSample?.PrivateMb,"Atribuição de memória incompleta");
        });
        await Check("Navegação limitada a páginas autorizadas",part:1,test:()=>{
            Assert(AccountSession.AllowedPage("https://pokeidle.io/app") && AccountSession.AllowedPage("https://accounts.google.com/"),"Página esperada");
            foreach(var uri in new[]{"http://pokeidle.io/app","https://example.org/","https://pokeidle.io:444/","file:///test"})
                Assert(!AccountSession.AllowedPage(uri),"Origem não autorizada");
            return Task.CompletedTask;
        });
        await Check("Acesso protegido e envio único no formulário local",part:1,test:async()=>
        {
            var core=model.Accounts[0].Browser!.CoreWebView2;
            var login=new LocalLogin("teste-"+Guid.NewGuid());
            try
            {
                login.Save("teste","abc123");
                await model.Accounts[0].Restart();
                core=model.Accounts[0].Browser!.CoreWebView2;
                await Loaded(model.Accounts[0]);
                await core.ExecuteScriptAsync("""
                    history.replaceState(null,'','/app');
                    document.body.innerHTML="<form id='form-entrar'><input id='login-id'><input type='password' id='login-senha'><button id='entrar'>Entrar</button></form>";
                    document.forms[0].onsubmit=e=>{e.preventDefault();window.count=(window.count||0)+1};
                    """);
                await Task.Delay(200);
                var outcome=await login.TryOnce(core,()=>true).WaitAsync(TimeSpan.FromSeconds(6));
                Assert(outcome.StartsWith("Login enviado"),outcome);
                Assert(await core.ExecuteScriptAsync("window.count===1 && document.forms[0].method==='post' && document.querySelector('#login-id').value==='teste' && document.querySelector('#login-senha').value==='abc123'")=="true","Envio local falhou");
            }
            finally { if(login.Exists)login.Forget(); }
        });
        await Check("Som por conta, reinício e controle geral",part:2,test:async()=>{
            var first=model.Accounts[0];
            void Click(System.Windows.Controls.Button b)=>b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Click(window.soundButtons[first]);
            Assert(first.Browser!.CoreWebView2.IsMuted && model.Accounts.Skip(1).All(a=>!a.Browser!.CoreWebView2.IsMuted),"Som alterado em outra conta");
            Assert(model.Store.Load().Accounts[0].Muted,"Som não salvo");
            await first.Restart(); await Loaded(first);
            Assert(first.Browser!.CoreWebView2.IsMuted,"Som perdido após reiniciar");
            Click(window.MuteAll);
            Assert(model.Accounts.All(a=>a.Browser!.CoreWebView2.IsMuted),"Falha ao silenciar todas");
            window.ShowSection("Grade"); await Task.Delay(200); Capture("ui-sound");
            Click(window.MuteAll);
            Assert(model.Accounts.All(a=>!a.Browser!.CoreWebView2.IsMuted),"Falha ao ativar todas");
        });
        await Check("Otimizar preserva cookies, armazenamento e meta anterior",part:1,test:async()=>
        {
            var a=model.Accounts[2];var core=a.Browser!.CoreWebView2;
            var old=core.MemoryUsageTargetLevel;
            var views=model.Accounts.Select(x=>x.Browser!.CoreWebView2).ToArray();
            foreach(var view in views)
                await view.ExecuteScriptAsync("window.deckMarker=42; (()=>{ const b=new Uint8Array(16*1024*1024); b.fill(42); })()");
            var ids=model.Manager.Environment!.GetProcessInfos().Select(p=>p.ProcessId).Order().ToArray();
            var task=window.OptimizeOpen(true,false);
            Assert(!window.OptimizeAll.IsEnabled && window.OptimizationProgress.Visibility==Visibility.Visible,"Sem progresso");
            await window.OptimizeOpen(true,true);
            Assert(!task.IsCompleted && !window.OptimizeOne.IsEnabled,"Sobreposição");
            await task;
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"memory-test.txt"),window.MemoryChange.Text+" "+window.OptimizationMessage.Text);
            Assert(window.OptimizationMessage.Text.Contains("concluída"),"Coleta JS indisponível");
            foreach(var view in views)Assert(await view.ExecuteScriptAsync("window.deckMarker")=="42","Página recarregada");
            Assert(ids.SequenceEqual(model.Manager.Environment!.GetProcessInfos().Select(p=>p.ProcessId).Order()),"Processos alterados");
            Assert(window.OptimizeAll.IsEnabled && window.OptimizationMessage.Text.Contains("4/4"),"Sem resultado");
            Assert(core.MemoryUsageTargetLevel==old && (await core.CookieManager.GetCookiesAsync("https://pokeidle.io/")).Any(c=>c.Name=="deck_test" && c.Value=="3") && await core.ExecuteScriptAsync("localStorage.getItem('deck_test')")=="\"3\"","Estado alterado pela otimização");
        });
        await Check("Modos de economia só mudam a meta de memória",part:2,test:async()=>{
            var levels=()=>string.Concat(model.Accounts.Select(a=>a.Browser!.CoreWebView2.MemoryUsageTargetLevel==Microsoft.Web.WebView2.Core.CoreWebView2MemoryUsageTargetLevel.Low?'L':'N'));
            var views=model.Accounts.Select(a=>a.Browser).ToArray();
            void Expect(string expected,string where)=>Assert(levels()==expected,$"{where}: {levels()} em vez de {expected}");
            model.Settings.SelectedSlot=1; window.ShowSection("Grade"); Expect("NNNN","Grade");
            window.ShowSection("Abas"); Expect("NLLL","Foco");
            window.ShowSection("Otimizar"); Expect("LLLL","Ferramentas");
            window.ShowSection("Grade"); window.ChooseProfile(PerformanceProfile.Economico); Expect("NLLL","Econômico");
            window.ChooseProfile(PerformanceProfile.UltraEconomico); Expect("LLLL","Máximo");
            window.ChooseProfile(PerformanceProfile.Normal); Expect("NNNN","Normal");
            window.EnterAfk(); await Task.Delay(200); Expect("LLLL","AFK"); Assert(model.Settings.Profile==PerformanceProfile.AFK,"AFK não ligou");
            window.RestoreWindow(); await Task.Delay(200); Expect("NNNN","Volta do AFK"); Assert(model.Settings.Profile==PerformanceProfile.Normal,"Modo anterior não voltou");
            Assert(model.Accounts.Select(a=>a.Browser).SequenceEqual(views),"Controle recriado");
        });
        await Check("ULTRA na bandeja liga e volta ao estado anterior",part:2,test:async()=>{
            const string setup="""
                (()=>{const h=document.createElement('div');h.id='app';h.innerHTML='<button id="btn-config"></button><div id="modal" class="hidden"></div><button id="ultra-sair"></button>';document.body.append(h);
                const m=h.querySelector('#modal');h.querySelector('#btn-config').onclick=()=>{m.classList.remove('hidden');m.innerHTML='<div id="cfg-corpo"><button aria-checked="false" id="cfg-ultra"></button></div>';
                m.querySelector('button').onclick=()=>{document.documentElement.classList.add('modo-ultra');m.classList.add('hidden');m.replaceChildren();};};
                h.querySelector('#ultra-sair').onclick=()=>document.documentElement.classList.remove('modo-ultra');})()
                """;
            async Task<string> Modes(){var t="";foreach(var s in model.Accounts)t+=await s.Browser!.CoreWebView2.ExecuteScriptAsync("document.documentElement.classList.contains('modo-ultra')")=="true"?'1':'0';return t;}
            async Task Until(string expected){for(int i=0;i<50 && await Modes()!=expected;i++)await Task.Delay(100);var now=await Modes();Assert(now==expected,$"ULTRA {now} em vez de {expected}");}
            foreach(var s in model.Accounts)await s.Browser!.CoreWebView2.ExecuteScriptAsync(setup);
            await window.ChangeUltra(model.Accounts[0],true);
            model.Settings.UltraInBackground=true;
            try { window.Hide(); await Until("1111"); window.RestoreWindow(); await Until("1000"); }
            finally
            {
                model.Settings.UltraInBackground=false; window.RestoreWindow();
                foreach(var s in model.Accounts)await s.Browser!.CoreWebView2.ExecuteScriptAsync("document.getElementById('app').remove();document.documentElement.classList.remove('modo-ultra')");
            }
        });
        await Check("Reiniciar uma por vez ignora contas desligadas",part:2,test:async()=>{
            var off=model.Accounts[3]; await off.TogglePower(); var order=new List<int>();
            await model.Manager.RestartAll(s=>{order.Add(s.Account.Slot);Assert(model.Accounts.Where(a=>a!=off && a!=s).All(a=>a.Browser!=null),"Duas contas fora ao mesmo tempo");});
            Assert(order.SequenceEqual([1,2,3]) && !off.Wanted && off.Browser==null,"Reinício incorreto: "+string.Join(",",order));
            await off.TogglePower(); await Loaded(off);
        });
        await Check("Logs filtram sem perder a posição",part:2,test:async()=>{
            for(int i=0;i<80;i++)Serilog.Log.ForContext("Slot",2).Information("Linha de teste {Number}",i);
            Serilog.Log.Debug("oculto por padrão");
            window.ShowSection("Logs"); await Task.Delay(300);
            var rows=(LogRow[])window.LogList.ItemsSource;
            Assert(rows.Length>=80 && rows.All(r=>r.Level!="DEBUG"),"Filtro principal incorreto");
            window.LogAccount.SelectedIndex=2; rows=(LogRow[])window.LogList.ItemsSource;
            Assert(rows.Length>=80 && rows.All(r=>r.Slot=="2"),"Filtro por conta incorreto");
            Capture("ui-logs");
            window.LogList.ScrollIntoView(rows[^1]); await Task.Delay(200);
            Serilog.Log.ForContext("Slot",2).Information("Chegou durante a leitura"); await Task.Delay(2600);
            Assert(ReferenceEquals(rows,window.LogList.ItemsSource),"Lista mudou durante a leitura");
            window.LogAccount.SelectedIndex=0; window.ShowSection("Grade");
        });
        await Check("Intervalo automático e persistência",part:2,test:async()=>{
            window.ShowSection("Otimizar");
            window.ScheduledOptimization.IsChecked=true;
            window.OptimizationMinutes.Text="0";
            window.ApplyOptimization(window,new RoutedEventArgs());
            Assert(!model.Settings.ScheduledOptimization,"Aceitou intervalo zero");
            window.OptimizationMinutes.Text="1";
            window.ApplyOptimization(window,new RoutedEventArgs());
            var saved=model.Store.Load();
            Assert(saved.ScheduledOptimization && saved.OptimizationMinutes==1,"Agenda não salva");
            try {
                window.optimizationTimer.Interval=TimeSpan.FromMilliseconds(100);
                await Task.Delay(600);
                Assert(!window.OptimizeAll.IsEnabled,"Agenda não iniciou");
                Capture("ui-optimization");
                for(int i=0;i<100 && !window.OptimizeAll.IsEnabled;i++)await Task.Delay(200);
                Assert(window.OptimizationMessage.Text.StartsWith("Automática") && window.OptimizationMessage.Text.Contains("4/4"),"Agenda não concluiu");
            }
            finally {
                window.ScheduledOptimization.IsChecked=false;
                window.OptimizationMinutes.Text="5";
                window.ApplyOptimization(window,new RoutedEventArgs());
            }
        });
        if(Part!=1)
        {
        window.ShowSection("Monitoramento"); await Task.Delay(200); Capture("ui-accounts");
        window.ShowSection("Configurações"); await Task.Delay(200); Capture("ui-settings");
        window.ShowSection("Dashboard"); await Task.Delay(500); Capture("ui-dashboard");
        window.Width=window.MinWidth; window.Height=window.MinHeight; window.ShowSection("Otimizar"); await Task.Delay(300); Capture("ui-small");
        model.Settings.LightTheme=true; window.ApplyTheme(); window.Width=1440; window.Height=920; await Task.Delay(300); Capture("ui-light"); model.Settings.LightTheme=false; window.ApplyTheme();
        }
        File.WriteAllText(Path.Combine(App.DataRoot,"persist-marker"),"test");
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory,$"selftest-results{Suffix}.json"),JsonSerializer.Serialize(new {at=DateTimeOffset.UtcNow,webview=model.Manager.Environment?.BrowserVersionString,previousRun,results,pending=new[]{"Login e atividade reais do jogo","Windows bloqueado","Internet interrompida fisicamente","Teste de carga autenticada 24h"}},new JsonSerializerOptions {WriteIndented=true}));
        window.Quit();
    }
}
