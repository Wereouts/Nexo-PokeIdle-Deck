using Deck.Desktop.Services;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Deck.Desktop;

public partial class MainWindow
{
    readonly Dictionary<AccountSession,Button> ultraButtons=[];
    readonly Dictionary<AccountSession,bool> pendingUltra=[];
    readonly Dictionary<AccountSession,string> ultraState=[];


    void SetupUltra()
    {
        UltraAll.Content=PixelIcon.Label("bolt","ULTRA 0/4");
        DeckPanel.ContextMenu=UltraMenu(null);
        LeftRail.ContextMenu=UltraMenu(null);
        var timer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(5) };
        timer.Tick+=async(_,_)=>{
            if(IsVisible || pendingUltra.Count>0) await Run(()=>ChangeUltra(null,refresh:true));
        };
        Closed+=(_,_)=>timer.Stop();
        timer.Start();
    }

    ContextMenu UltraMenu(AccountSession? account)
    {
        var menu=new ContextMenu();
        void Add(string text,bool all,bool enabled)
        {
            var item=new MenuItem { Header=text };
            item.Click+=async(_,_)=>await Run(()=>ChangeUltra(all?null:account??Current,enabled));
            menu.Items.Add(item);
        }
        Add("Ativar ULTRA Economia nesta conta",false,true);
        Add("Sair do ULTRA nesta conta",false,false);
        menu.Items.Add(new Separator());
        Add("Ativar ULTRA Economia nas quatro contas",true,true);
        Add("Sair do ULTRA nas quatro contas",true,false);
        return menu;
    }

    async void ToggleUltraAll(object sender,RoutedEventArgs e)=>await Run(()=>ChangeUltra(null));

    // Use only the game's own controls. Never close an unrelated dialog.
    const string UltraScript="""
        (target=>{
          if(location.origin!=='https://pokeidle.io' || window!==top) return 'wait';
          const get=id=>document.getElementById(id);
          const active=()=>document.documentElement.classList.contains('modo-ultra');
          if(active()){
            if(target===false) get('ultra-sair')?.click();
            return active()?'on':'off';
          }
          if(!get('app') || get('app').classList.contains('hidden') || !get('btn-config')) return 'wait';
          if(target!==true) return 'off';
          const modal=get('modal');
          if(!modal) return 'unsupported';
          if(modal.classList.contains('hidden')) get('btn-config').click();
          else if(!get('cfg-corpo')) return 'busy';
          const toggle=get('cfg-ultra');
          if(!toggle || modal.classList.contains('hidden')) return 'unsupported';
          if(toggle.getAttribute('aria-checked')==='false') toggle.click();
          return active()?'on':'unconfirmed';
        })
        """;

    static async Task<string> UltraSignal(AccountSession account,bool? target)
    {
        if(account.Browser?.CoreWebView2 is not {} core) return "wait";
        try
        {
            var argument=target switch {true=>"true",false=>"false",_=>"null"};
            var reply=await core.ExecuteScriptAsync(UltraScript+"("+argument+")").WaitAsync(TimeSpan.FromSeconds(3));
            if(account.Browser?.CoreWebView2!=core) return "wait";
            return reply switch {
                "\"on\""=>"on", "\"off\""=>"off", "\"wait\""=>"wait", "\"busy\""=>"busy",
                "\"unsupported\""=>"unsupported", _=>"unconfirmed"
            };
        }
        catch(Exception ex)
        {
            Serilog.Log.ForContext("Slot",account.Account.Slot).Debug("ULTRA: {Type}",ex.GetType().Name);
            return "unconfirmed";
        }
    }

    readonly SemaphoreSlim ultraGate=new(1,1);
    internal async Task ChangeUltra(AccountSession? account,bool? target=null,bool refresh=false)
    {
        if(refresh && ultraGate.CurrentCount==0) return;
        await ultraGate.WaitAsync();
        try
        {
            var previousPending=pendingUltra.Count;
            var slots=account==null?Model.Accounts.ToArray():new[]{account};
            if(!refresh && target==null)
            {
                await Task.WhenAll(slots.Select(async s=>ultraState[s]=await UltraSignal(s,null)));
                target=!slots.Where(s=>ultraState[s]!="wait" || pendingUltra.ContainsKey(s))
                    .Select(s=>pendingUltra.TryGetValue(s,out var next)?next:ultraState[s]=="on")
                    .DefaultIfEmpty(false).All(x=>x);
            }
            await Task.WhenAll(slots.Select(async s=>{
                bool? desired=target;
                if(refresh && pendingUltra.TryGetValue(s,out var next)) desired=next;
                var signal=await UltraSignal(s,desired);
                ultraState[s]=signal;
                if(desired.HasValue && (signal=="wait" || (refresh && signal=="busy"))) pendingUltra[s]=desired.Value;
                else pendingUltra.Remove(s);
                var button=ultraButtons[s];
                button.Content=PixelIcon.Label("bolt",signal=="on"?"ULTRA ligado":pendingUltra.ContainsKey(s)?"ULTRA…":"ULTRA");
                button.SetResourceReference(Button.ForegroundProperty,signal=="on"?"Accent":"Fg");
                button.ToolTip=pendingUltra.TryGetValue(s,out var queued)
                    ? (queued?"Ativar":"Desativar")+" ao entrar no jogo"
                    : signal=="on"?"Sair do ULTRA Economia":"Ativar ULTRA Economia";
                if(desired.HasValue && !pendingUltra.ContainsKey(s) && signal!=(desired.Value?"on":"off"))
                {
                    ultraState[s]="error";
                    Serilog.Log.ForContext("Slot",s.Account.Slot).Warning("ULTRA não confirmado: {Signal}",signal);
                }
            }));
            var count=ultraState.Values.Count(x=>x=="on");
            UltraAll.Content=PixelIcon.Label("bolt",$"ULTRA {count}/4"+(pendingUltra.Count>0?"…":""));
            UltraAll.ToolTip=$"ULTRA Economia do jogo nas quatro contas. {pendingUltra.Count} aguardando entrar no jogo.";
            if(!refresh || previousPending!=pendingUltra.Count || slots.Any(s=>ultraState[s]=="error"))
            {
                var failed=slots.Where(s=>ultraState[s]=="error").Select(s=>s.Name).ToArray();
                Model.Status=failed.Length>0?"ULTRA não confirmado em "+string.Join(", ",failed)+". Feche diálogos do jogo e tente novamente."
                    :$"ULTRA Economia · {count}/4 ativas · {pendingUltra.Count} pendentes";
            }
        }
        finally { ultraGate.Release(); }
    }
}
