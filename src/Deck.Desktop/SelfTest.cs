using Deck.Core;
using Deck.Desktop.Services;
using System.Diagnostics;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Deck.Desktop;
public static class SelfTest
{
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
        async Task Check(string name,Func<Task> test)
        {
            var watch=Stopwatch.StartNew();
            try { await test().WaitAsync(TimeSpan.FromSeconds(40)); results.Add(new {name,status="PASS",milliseconds=watch.ElapsedMilliseconds}); }
            catch(Exception e) { results.Add(new {name,status="FAIL",error=e.GetType().Name+": "+e.Message}); }
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"selftest-progress.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions {WriteIndented=true}));
        }
        void Assert(bool condition,string message) { if(!condition)throw new InvalidOperationException(message); }
        async Task Loaded(AccountSession s)
        {
            for(int i=0;i<100;i++) { if(s.Browser?.CoreWebView2!=null && await s.Browser.CoreWebView2.ExecuteScriptAsync("document.readyState === 'complete' && document.title === 'Deck fixture'").WaitAsync(TimeSpan.FromSeconds(3))=="true") return; await Task.Delay(100); }
            throw new TimeoutException("Página local não carregou.");
        }
        var fixture=Path.Combine(App.DataRoot,"fixture"); Directory.CreateDirectory(fixture);
        File.WriteAllText(Path.Combine(fixture,"index.html"),"<!doctype html><html><head><title>Deck fixture</title></head><body style='background:#132332;color:#55e0bc;font:24px sans-serif'><h1>Deck • teste local</h1><p>Sem conexão ao jogo.</p><script>window.fixtureTicks=0;setInterval(()=>window.fixtureTicks++,1000);</script></body></html>");
        window.ShowSection("Grade"); await Task.Delay(150); Capture("ui-shell");
        window.ShowSection("Abas"); await Task.Delay(150); Capture("ui-focus"); window.ShowSection("Grade");
        await Check("Inicialização de uma conta",async()=> { await model.Accounts[0].Start(); await Loaded(model.Accounts[0]); });
        await Check("Quatro contas simultâneas e perfis",async()=>
        { await model.Manager.StartAll(); foreach(var s in model.Accounts) { await Loaded(s); Assert(s.Browser!.CoreWebView2.Profile.ProfileName==s.Account.ProfileName,"Perfil incorreto"); } });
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
        await Check("Persistência após recriar controle",async()=>
        { var s=model.Accounts[0]; await s.Restart(); await Loaded(s); Assert((await s.Browser!.CoreWebView2.CookieManager.GetCookiesAsync("https://pokeidle.io/")).Any(c=>c.Name=="deck_test" && c.Value=="1"),"Cookie não persistiu"); });
        await Check("Desligar e ligar mantém histórico, cookies e demais contas",async()=>
        {
            var a=model.Accounts[1];var other=model.Accounts[0].Browser;
            await a.TogglePower();
            Assert(!a.Wanted && a.Browser==null && model.Store.RecentEvents(2).Contains("Parada"),"Desligamento incompleto");
            await a.TogglePower();await Loaded(a);
            Assert(a.Wanted && other==model.Accounts[0].Browser && (await a.Browser!.CoreWebView2.CookieManager.GetCookiesAsync("https://pokeidle.io/")).Any(c=>c.Name=="deck_test"&&c.Value=="2"),"Perfil não retomado");
        });
        await Check("Troca dos nove layouts preserva controles",async()=>
        { var views=model.Accounts.Select(a=>a.Browser).ToArray(); foreach(var l in Enum.GetValues<DeckLayout>()) { window.ShowSection(l.ToString()); await Task.Delay(100); Assert(model.Accounts.Select(a=>a.Browser).SequenceEqual(views),"Controle recriado ao trocar layout"); } window.ShowSection("Grade"); });
        await Check("Foco amplia área e zoom sem recarregar a página",async()=>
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
        await Check("Voltar das ferramentas preserva layout, conta e página",async()=>
        {
            model.Settings.SelectedSlot=3;
            var game=model.Accounts[2].Browser!;
            await game.CoreWebView2.ExecuteScriptAsync("window.deckReturnTest=73");
            foreach(var layout in new[]{DeckLayout.Grade,DeckLayout.Cinema,DeckLayout.Abas})
            {
                window.ShowSection(layout.ToString());
                foreach(var tool in new[]{"Dashboard","Logs","Extensões","Configurações","Monitoramento"})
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
        await Check("Troca dos quatro perfis preserva sessões",()=>
        { foreach(var p in Enum.GetValues<PerformanceProfile>()) model.SetProfile(p); model.SetProfile(PerformanceProfile.Normal); Assert(model.Accounts.All(s=>s.Browser!=null),"Sessão descartada"); return Task.CompletedTask; });
        await Check("Minimização e botão X mantêm controles",async()=>
        { window.WindowState=WindowState.Minimized; await Task.Delay(500); Assert(!window.IsVisible && model.Accounts.All(a=>a.Browser!=null),"Minimização encerrou controle"); window.RestoreWindow(); window.Close(); await Task.Delay(500); Assert(!window.IsVisible && model.Accounts.All(a=>a.Browser!=null),"Fechamento encerrou controle"); window.RestoreWindow(); });
        await Check("Recuperação de queda real do renderizador em fixture",async()=>
        {
            var s=model.Accounts[0]; var count=s.Reconnects;
            try { await s.Browser!.CoreWebView2.CallDevToolsProtocolMethodAsync("Page.crash","{}").WaitAsync(TimeSpan.FromSeconds(3)); } catch(Exception) { }
            for(int i=0;i<200 && s.Reconnects==count;i++) await Task.Delay(100);
            Assert(s.Reconnects>count,"Sem recuperação após Page.crash"); await Loaded(s);
        });
        await Check("Falha de rede simulada e retorno",async()=>
        {
            var s=model.Accounts[1]; s.NetworkChanged(false); Assert(s.State==SessionState.Desconectada,"Sem estado desconectado"); s.NetworkChanged(true);
            var until=DateTime.UtcNow.AddSeconds(20); while(s.State==SessionState.Reconectando && DateTime.UtcNow<until) await Task.Delay(100);
            await Loaded(s);
        });
        await Check("Extensão MV3 local de teste (não /hunt)",async()=>
        {
            var folder=Path.Combine(App.DataRoot,"test-extension"); Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,"manifest.json"),"{\"manifest_version\":3,\"name\":\"Deck test\",\"version\":\"1.0\",\"content_scripts\":[{\"matches\":[\"https://pokeidle.io/*\"],\"js\":[\"marker.js\"]}]}");
            File.WriteAllText(Path.Combine(folder,"marker.js"),"document.documentElement.setAttribute('data-deck-extension','ok');");
            var s=model.Accounts[0]; await s.ChangeExtension(folder,true); await Task.Delay(1000); await Loaded(s);
            try
            {
                for(int i=0;i<25;i++)
                {
                    if(await s.Browser!.CoreWebView2.ExecuteScriptAsync("document.documentElement.getAttribute('data-deck-extension')")=="\"ok\"")break;
                    if(i==10)s.Browser.CoreWebView2.Reload();
                    await Task.Delay(200);
                }
                Assert(await s.Browser!.CoreWebView2.ExecuteScriptAsync("document.documentElement.getAttribute('data-deck-extension')")=="\"ok\"","Content script não executou");
                foreach(var other in model.Accounts.Skip(1))
                {
                    var core=other.Browser!.CoreWebView2;
                    core.Reload();
                    await Task.Delay(700); await Loaded(other);
                    Assert(await core.ExecuteScriptAsync("document.documentElement.hasAttribute('data-deck-extension')")=="false","Script executado no perfil "+other.Account.Slot);
                    Assert(!(await core.Profile.GetBrowserExtensionsAsync()).Any(x=>x.Name=="Deck test" && x.IsEnabled),"Deck test ativa no perfil "+other.Account.Slot);
                }
            }
            finally { await s.ChangeExtension(folder,false); }
            var second=folder+"2";
            Directory.CreateDirectory(second);
            File.WriteAllText(Path.Combine(second,"manifest.json"),File.ReadAllText(Path.Combine(folder,"manifest.json")).Replace("Deck test","Deck second"));
            File.Copy(Path.Combine(folder,"marker.js"),Path.Combine(second,"marker.js"),true);
            await s.ChangeExtension(second,true);
            model.Save();
            Assert(model.Store.Load().Accounts[0].Extensions.Count==2,"Lista não salva");
            window.ShowSection("Extensões"); window.ExtAccount.SelectedIndex=0;
            await Task.Delay(250); Capture("ui-extensions"); window.ShowSection("Grade");
            var list=await s.Browser!.CoreWebView2.Profile.GetBrowserExtensionsAsync();
            Assert(list.Any(x=>x.Name=="Deck second" && x.IsEnabled) && list.Any(x=>x.Name=="Deck test" && !x.IsEnabled),"Ativação independente");
            await s.ChangeExtension(second,null);
            await s.ChangeExtension(folder,null);
        });
        await Check("Pasta ausente não ativa nem salva extensão",async()=>
        {
            var s=model.Accounts[0];
            try { await s.ChangeExtension("",true); throw new Exception("Ativação indevida"); }
            catch(InvalidDataException) { }
            model.Save();
            Assert(!model.Store.Load().Accounts[0].Extensions.Any(x=>x.Enabled),"Preferência inválida persistida");
        });
        await Check("Telemetria real e integridade SQLite",async()=> { await Task.Delay(2500); Assert(model.LastSample?.Processes>=5,"Processos não enumerados"); Assert(model.Store.Integrity()=="ok","SQLite inconsistente"); model.Save(); Assert(model.Store.Load().Accounts.Length==4,"Slots não persistiram"); });
        await Check("Memória individual medida para os quatro perfis",async()=>
        {
            for(int i=0;i<12 && model.Accounts.Any(a=>a.PrivateMb==null);i++)await Task.Delay(500);
            Assert(model.Accounts.All(a=>a.PrivateMb>0) && model.Accounts.Sum(a=>a.PrivateMb)<model.LastSample?.PrivateMb,"Atribuição de memória incompleta");
        });
        await Check("Navegação limitada a páginas autorizadas",()=>{
            Assert(AccountSession.AllowedPage("https://pokeidle.io/app") && AccountSession.AllowedPage("https://accounts.google.com/"),"Página esperada");
            foreach(var uri in new[]{"http://pokeidle.io/app","https://example.org/","https://pokeidle.io:444/","file:///test"})
                Assert(!AccountSession.AllowedPage(uri),"Origem não autorizada");
            return Task.CompletedTask;
        });
        await Check("Acesso protegido e envio único no formulário local",async()=>
        {
            var core=model.Accounts[0].Browser!.CoreWebView2;
            var login=new LocalLogin("teste-"+Guid.NewGuid());
            try
            {
                login.Save("teste","abc123");
                var testExt=Path.Combine(App.DataRoot,"test-extension");
                await model.Accounts[0].ChangeExtension(testExt,true);
                try {
                    await Loaded(model.Accounts[0]);
                    Assert((await login.TryOnce(core,()=>true)).Contains("pausado"),"Extensão ativa não bloqueou login");
                } finally { await model.Accounts[0].ChangeExtension(testExt,null); }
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
                Assert(outcome.StartsWith("Login enviado"),outcome+" "+string.Join(",",(await core.Profile.GetBrowserExtensionsAsync()).Where(x=>x.IsEnabled).Select(x=>x.Id)));
                Assert(await core.ExecuteScriptAsync("window.count===1 && document.forms[0].method==='post' && document.querySelector('#login-id').value==='teste' && document.querySelector('#login-senha').value==='abc123'")=="true","Envio local falhou");
            }
            finally { if(login.Exists)login.Forget(); }
        });
        await Check("Som por conta, reinício e controle geral",async()=>{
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
        await Check("Otimizar preserva cookies, armazenamento e meta anterior",async()=>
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
        await Check("Intervalo automático e persistência",async()=>{
            window.ShowSection("Configurações");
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
        window.ShowSection("Dashboard"); await Task.Delay(500); Capture("ui-dashboard");
        File.WriteAllText(Path.Combine(App.DataRoot,"persist-marker"),"test");
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"selftest-results.json"),JsonSerializer.Serialize(new {at=DateTimeOffset.UtcNow,webview=model.Manager.Environment?.BrowserVersionString,previousRun,results,pending=new[]{"Login e atividade reais do jogo","/hunt real","Windows bloqueado","Internet interrompida fisicamente","Teste de carga autenticada 24h"}},new JsonSerializerOptions {WriteIndented=true}));
        foreach(var a in model.Accounts) a.Account.Extensions.Clear();
        window.Quit();
    }
}
