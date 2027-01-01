using Deck.Core;
using Deck.Desktop.Services;
using Deck.Desktop.ViewModels;
using Serilog;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Deck.Desktop;

public partial class MainWindow
{
    private bool optimizing;
    private DateTimeOffset? lastLimitRun;
    private PerformanceProfile? beforeAfk;
    private PerformanceProfile paintedProfile;
    internal readonly DispatcherTimer optimizationTimer=new();
    private readonly HashSet<AccountSession> autoUltra=[];
    private readonly SemaphoreSlim backgroundGate=new(1,1);

    private void SetupOptimization()
    {
        optimizationTimer.Tick+=async(_,_)=>await OptimizeOpen(true,true);
        foreach(var p in Enum.GetValues<PerformanceProfile>())
        {
            var text=new StackPanel();
            text.Children.Add(new TextBlock { Text=MainViewModel.ProfileName(p),FontFamily=(FontFamily)FindResource("PixelTitle"),FontSize=27 });
            var note=new TextBlock { TextWrapping=TextWrapping.Wrap,Text=p switch {
                PerformanceProfile.Normal=>"As contas na tela rodam sem restrição.",
                PerformanceProfile.Economico=>"Alivia as contas que não estão selecionadas.",
                PerformanceProfile.UltraEconomico=>"Alivia todas. Pode demorar mais para responder.",
                _=>"Alivia todas e quase não mede o consumo." } };
            text.Children.Add(note);
            var card=new Button { Content=text,Tag=p,HorizontalContentAlignment=HorizontalAlignment.Left };
            card.Click+=(_,_)=>ChooseProfile(p);
            ProfileCards.Children.Add(card);
        }
        foreach(var s in Model.Accounts)OptimizationRows.Children.Add(OptimizationRow(s));
        IsVisibleChanged+=async(_,_)=>await BackgroundChanged();
        StateChanged+=(_,_)=>ApplyMemoryPolicy();
        PaintProfile();
    }
    private UIElement OptimizationRow(AccountSession s)
    {
        var row=new DockPanel { DataContext=s };
        TextBlock Cell(string path,double width,TextAlignment align=TextAlignment.Left)
        {
            var t=new TextBlock { Width=width,TextAlignment=align,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis };
            t.SetBinding(TextBlock.TextProperty,path); return t;
        }
        var name=Cell("Name",100); name.SetResourceReference(TextBlock.ForegroundProperty,"Accent"); row.Children.Add(name);
        var button=new Button { Content="Otimizar" }; button.Click+=async(_,_)=>await OptimizeOpen(false,false,s);
        button.SetBinding(IsEnabledProperty,new System.Windows.Data.Binding("IsEnabled") { Source=OptimizeAll });
        DockPanel.SetDock(button,Dock.Right); row.Children.Add(button);
        var result=Cell("OptimizationResult",184,TextAlignment.Right); result.Margin=new Thickness(8,0,8,0); result.ToolTip="Resultado da última otimização";
        DockPanel.SetDock(result,Dock.Right); row.Children.Add(result);
        var ram=Cell("RamLabel",80,TextAlignment.Right); DockPanel.SetDock(ram,Dock.Right); row.Children.Add(ram);
        var bar=new ProgressBar { Maximum=100,VerticalAlignment=VerticalAlignment.Center,ToolTip="Parte da memória das contas usada por esta" };
        bar.SetBinding(ProgressBar.ValueProperty,new System.Windows.Data.Binding("MemoryShare") { Mode=System.Windows.Data.BindingMode.OneWay });
        row.Children.Add(bar);
        return new PixelFrame { Style=(Style)FindResource("Chip"),Child=row };
    }

    internal void ChooseProfile(PerformanceProfile p)
    {
        beforeAfk=null; Model.SetProfile(p); PaintProfile(); ApplyMemoryPolicy();
    }
    private void PaintProfile()
    {
        foreach(Button b in ProfileCards.Children)
        {
            bool on=(PerformanceProfile)b.Tag==Model.Settings.Profile;
            b.SetResourceReference(Button.BackgroundProperty,on?"Purple":"Input");
            b.SetResourceReference(Button.BorderBrushProperty,on?"Accent":"Outline");
            if(on)b.Foreground=Brushes.White; else b.SetResourceReference(Button.ForegroundProperty,"Fg");
        }
        paintedProfile=Model.Settings.Profile;
        ModeLabel.Content="Modo "+MainViewModel.ProfileName(Model.Settings.Profile);
    }
    private bool OnScreen(AccountSession s)=>IsVisible && WindowState!=WindowState.Minimized && DeckPanel.Visibility==Visibility.Visible &&
        s.Surface.Visibility==Visibility.Visible && cards[s.Account.Slot-1].Visibility==Visibility.Visible;
    // Only the browser's own memory target changes. The page, its timers and its connection keep running.
    private void ApplyMemoryPolicy()
    {
        if(exiting)return;
        foreach(var s in Model.Accounts)
            s.Lightened=MemoryPolicy.Lighten(Model.Settings.Profile,Model.Settings.LightenHidden,OnScreen(s),s==Current);
    }
    private async Task BackgroundChanged()
    {
        if(exiting)return;
        Model.InBackground=!IsVisible;
        if(IsVisible && beforeAfk is {} previousProfile)ChooseProfile(previousProfile);
        ApplyMemoryPolicy();
        await backgroundGate.WaitAsync();
        try
        {
            if(exiting)return;
            if(!IsVisible && Model.Settings.UltraInBackground)
            {
                foreach(var s in Model.Accounts)
                {
                    // Leave alone accounts that are already in ULTRA or not in the game yet.
                    if(await UltraSignal(s,null)!="off" || pendingUltra.ContainsKey(s))continue;
                    await ChangeUltra(s,true);
                    if(ultraState[s]=="on")autoUltra.Add(s);
                }
            }
            if(IsVisible && autoUltra.Count>0)
            {
                foreach(var s in autoUltra.ToArray())if(await UltraSignal(s,null)=="on")await ChangeUltra(s,false);
                autoUltra.Clear();
            }
        }
        catch(Exception ex) { Log.Warning("ULTRA em segundo plano falhou: {Type}",ex.GetType().Name); }
        finally { backgroundGate.Release(); }
    }

    private void LoadOptimization()
    {
        var s=Model.Settings;
        ScheduledOptimization.IsChecked=s.ScheduledOptimization; OptimizationMinutes.Text=s.OptimizationMinutes.ToString();
        MemoryLimitEnabled.IsChecked=s.MemoryLimitEnabled; MemoryLimit.Text=s.MemoryLimitMb.ToString();
        LightenHidden.IsChecked=s.LightenHidden; AutoOptimize.IsChecked=s.AutoOptimize; UltraInBackground.IsChecked=s.UltraInBackground;
        IntervalFeedback.Text="";
    }
    private void SaveOptimizationOption(object sender,RoutedEventArgs e)
    {
        var s=Model.Settings;
        s.LightenHidden=LightenHidden.IsChecked==true; s.AutoOptimize=AutoOptimize.IsChecked==true; s.UltraInBackground=UltraInBackground.IsChecked==true;
        ApplyMemoryPolicy(); Model.Save();
    }
    private void ScheduleOptimization()
    {
        optimizationTimer.Stop();
        if(exiting)return;
        var s=Model.Settings;
        var limit=s.MemoryLimitEnabled?$"Automática acima de {s.MemoryLimitMb} MB":"";
        if(!s.ScheduledOptimization) { OptimizationSchedule.Text=limit==""?"Automática desligada":limit; return; }
        optimizationTimer.Interval=TimeSpan.FromMinutes(s.OptimizationMinutes);
        optimizationTimer.Start();
        OptimizationSchedule.Text=$"A cada {s.OptimizationMinutes} min · próxima às {DateTime.Now.AddMinutes(s.OptimizationMinutes):HH:mm}"+(limit==""?"":"\n"+limit);
    }
    internal void ApplyOptimization(object sender,RoutedEventArgs e)
    {
        if(!int.TryParse(OptimizationMinutes.Text,out var minutes) || minutes is <1 or >1440)
        { IntervalFeedback.Text="Minutos: digite um número de 1 a 1440."; OptimizationMinutes.Focus(); return; }
        if(!int.TryParse(MemoryLimit.Text,out var limit) || limit is <500 or >64000)
        { IntervalFeedback.Text="Limite: digite um número de 500 a 64000 MB."; MemoryLimit.Focus(); return; }
        var s=Model.Settings;
        s.ScheduledOptimization=ScheduledOptimization.IsChecked==true; s.OptimizationMinutes=minutes;
        s.MemoryLimitEnabled=MemoryLimitEnabled.IsChecked==true; s.MemoryLimitMb=limit;
        ScheduleOptimization(); Model.Save();
        IntervalFeedback.Text="Salvo. "+OptimizationSchedule.Text.Replace("\n"," · ");
    }
    private async Task CheckMemoryLimit()
    {
        if(optimizing || Model.LastSample is not {} sample || !MemoryPolicy.LimitReached(Model.Settings,sample,lastLimitRun))return;
        lastLimitRun=sample.At;
        Log.Information("Limite de memória atingido: {Memory:F0} MB",sample.PrivateMb);
        await OptimizeOpen(true,true);
    }

    private async void Optimize(object sender,RoutedEventArgs e)=>await OptimizeOpen(((Button)sender).Tag as string=="all",false);
    private static string Change(double before,double after)
    {
        double a=Math.Round(before),b=Math.Round(after);
        return $"{a} → {b} MB ({(a==b?"igual":$"{b-a:+0;−0}")})";
    }
    internal async Task OptimizeOpen(bool all,bool automatic,AccountSession? only=null)
    {
        if(optimizing || exiting)return;
        var target=only??Current;
        var accounts=Model.Accounts.Where(a=>a.Browser?.CoreWebView2!=null && (all || a==target)).ToArray();
        MemoryChange.Text="";
        if(accounts.Length==0)
        {
            OptimizationMessage.Text=all?"Nenhuma conta aberta.":"Ligue a conta primeiro.";
            ScheduleOptimization();
            return;
        }
        optimizing=true;
        ScheduleOptimization();
        OptimizeAll.IsEnabled=OptimizeOne.IsEnabled=false;
        OptimizationProgress.Value=0; OptimizationProgress.Visibility=Visibility.Visible;
        var watch=System.Diagnostics.Stopwatch.StartNew();
        double expected=15500+(accounts.Length-1)*400;
        var progress=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(500) };
        progress.Tick+=(_,_)=>OptimizationProgress.Value=Math.Min(98,watch.ElapsedMilliseconds/expected*100);
        progress.Start();
        var scope=accounts.Length==1?accounts[0].Name:$"{accounts.Length} contas";
        OptimizationMessage.Text=Model.Status=$"Otimizando {scope}… cerca de 15 s";
        foreach(var a in accounts)a.OptimizationResult="Otimizando…";
        try
        {
            var before=await Model.ReadMemory();
            var results=await Task.WhenAll(accounts.Select(async (a,i)=>{
                try { return await a.Optimize(i*400)?2:1; }
                catch(Exception ex)
                {
                    Log.Warning("Otimização interrompida na conta {Slot}: {Type}",a.Account.Slot,ex.GetType().Name);
                    return 0;
                }
            }));
            var after=await Model.ReadMemory();
            bool comparable=before!=null && after!=null && before.Processes.Keys.ToHashSet().SetEquals(after.Processes.Keys);
            MemoryChange.Text=comparable?Change(before!.Processes.Values.Sum(),after!.Processes.Values.Sum()):"Sem comparação: os processos mudaram";
            for(int i=0;i<accounts.Length;i++)
            {
                var a=accounts[i];
                a.OptimizationResult=results[i]==0?"Interrompida":before!=null && after!=null && before.Accounts.TryGetValue(a,out var x) && after.Accounts.TryGetValue(a,out var y)?Change(x,y):"Concluída";
            }
            int done=results.Count(x=>x>0);
            var result=done!=results.Length?"incompleta":results.Contains(1)?"parcial":"concluída";
            OptimizationMessage.Text=Model.Status=$"{(automatic?"Automática":"Manual")} {result} às {DateTime.Now:HH:mm} · {done}/{results.Length} contas";
            Log.Information("Otimização {Result}: {Change}",result,MemoryChange.Text);
        }
        catch(Exception ex)
        {
            foreach(var a in accounts)a.OptimizationResult="Não concluída";
            OptimizationMessage.Text=Model.Status="Otimização não concluída. Veja os logs.";
            Log.Error("Otimização falhou: {Type}",ex.GetType().Name);
        }
        finally
        {
            progress.Stop();
            OptimizationProgress.Visibility=Visibility.Collapsed;
            OptimizeAll.IsEnabled=OptimizeOne.IsEnabled=true;
            optimizing=false;
        }
    }
    private async void ClearDiskCache(object sender,RoutedEventArgs e)=>await Run(async()=>{
        var open=Model.Accounts.Where(a=>a.Browser?.CoreWebView2!=null).ToArray();
        foreach(var a in open)await a.ClearCache();
        Model.Status=open.Length==0?"Ligue uma conta para limpar o cache dela.":$"Cache em disco limpo em {open.Length} {(open.Length==1?"conta":"contas")}. Logins preservados.";
    });
    private async void RestartAll(object sender,RoutedEventArgs e)
    {
        RestartEach.IsEnabled=false;
        try { await Run(RestartOpen); } finally { RestartEach.IsEnabled=true; }
    }
    private async Task RestartOpen()
    {
        if(!Model.Accounts.Any(a=>a.Wanted)) { Model.Status="Nenhuma conta ligada."; return; }
        await Model.Manager.RestartAll(a=>Model.Status=$"Reiniciando {a.Name}…");
        if(!exiting)Model.Status="Contas ligadas reiniciadas.";
    }
}
