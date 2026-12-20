using Deck.Core;
using Deck.Desktop.Services;
using Deck.Desktop.ViewModels;
using Microsoft.Win32;
using Serilog;
using System.ComponentModel;
using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace Deck.Desktop;
public partial class MainWindow : Window
{
    public MainViewModel Model { get; }
    private readonly Forms.NotifyIcon tray;
    private readonly List<Border> cards=[];
    private readonly List<CheckBox> autoStarts=[];
    private readonly List<TextBox> names=[];
    private readonly bool selfTest;
    private bool exiting,ready;
    private string section="";
    private List<ResourceSample> history=[];
    private DateTimeOffset chartRead=DateTimeOffset.MinValue;
    private int chartGeneration;
    private readonly TimeSpan[] periods=[TimeSpan.FromMinutes(5),TimeSpan.FromMinutes(30),TimeSpan.FromHours(1),TimeSpan.FromHours(6),TimeSpan.FromHours(24),TimeSpan.FromDays(7)];
    public MainWindow(DeckSettings settings,Store store,bool selfTest=false,bool benchmark=false)
    {
        this.selfTest=selfTest; InitializeComponent(); Model=new(settings,store,selfTest||benchmark); DataContext=Model;
        ProfileChoice.ItemsSource=Enum.GetValues<PerformanceProfile>(); ProfileChoice.SelectedItem=settings.Profile;
        PeriodChoice.ItemsSource=new[]{"5 minutos","30 minutos","1 hora","6 horas","24 horas","7 dias"}; PeriodChoice.SelectedIndex=0;
        LogAccount.ItemsSource=new[]{"Todas","1","2","3","4"}; LogAccount.SelectedIndex=0;
        LogLevel.ItemsSource=new[]{"Todos","DEBUG","INFORMATION","WARNING","ERROR","CRITICAL"}; LogLevel.SelectedIndex=0;
        Title="Nexo  •  PokeIdle Deck";
        Icon=System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/Nexo.ico"));
        tray=new Forms.NotifyIcon { Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!), Text=Title,Visible=true };
        tray.DoubleClick+=(_,_)=>Dispatcher.Invoke(RestoreWindow);
        var menu=new Forms.ContextMenuStrip(); tray.ContextMenuStrip=menu;
        menu.Items.Add("Abrir painel",null,(_,_)=>Dispatcher.Invoke(RestoreWindow));
        menu.Items.Add("Ativar AFK",null,(_,_)=>Dispatcher.Invoke(()=> { Model.SetProfile(PerformanceProfile.AFK); ProfileChoice.SelectedItem=PerformanceProfile.AFK; Hide(); }));
        foreach(var p in Enum.GetValues<PerformanceProfile>()) menu.Items.Add(p.ToString(),null,(_,_)=>Dispatcher.Invoke(()=> { Model.SetProfile(p); ProfileChoice.SelectedItem=p; }));
        menu.Items.Add(new Forms.ToolStripSeparator());
        var statuses=new Forms.ToolStripMenuItem[4];
        foreach(var account in Model.Accounts)
        {
            var s=account; statuses[s.Account.Slot-1]=new Forms.ToolStripMenuItem(s.Name); menu.Items.Add(statuses[s.Account.Slot-1]);
            statuses[s.Account.Slot-1].Click+=(_,_)=>Dispatcher.Invoke(async()=>await Run(s.Restart));
            BuildAccount(s);
        }
        menu.Items.Add("Reiniciar todas",null,(_,_)=>Dispatcher.Invoke(async()=>await Run(Model.Manager.RestartAll)));
        var usage=new Forms.ToolStripMenuItem("Consumo: aguardando"){Enabled=false}; menu.Items.Add(usage);
        menu.Items.Add("Encerrar completamente",null,(_,_)=>Dispatcher.Invoke(Quit));
        menu.Opening+=(_,_)=> { foreach(var s in Model.Accounts) statuses[s.Account.Slot-1].Text=$"{s.Name}: {s.State} • reiniciar"; usage.Text=$"{Model.Memory} · CPU {Model.Cpu}"; };
        AddButton(Actions,"Reiniciar",()=>Current.Restart());
        selectedSound.Click+=(_,_)=>ToggleSound(Current);
        Actions.Children.Add(selectedSound);
        var back=new Button {Content="Sair do foco"}; back.Click+=(_,_)=>ShowSection(previous.ToString());AccountTabs.Children.Add(back);
        RightRail.Visibility=Visibility.Visible;
        if(settings.Layout is DeckLayout.Monitoramento or DeckLayout.Dashboard)settings.Layout=DeckLayout.Grade;
        optimizationTimer.Tick+=async(_,_)=>await OptimizeOpen(true,true);
        LoadSettingsFields(); ScheduleOptimization(); ApplyTheme(); ready=true; ShowSection(settings.Layout.ToString());
        KeyDown+=(_,e)=>{
            if(e.Key==Key.Escape && ToolHeader.IsVisible && Keyboard.Modifiers==ModifierKeys.None)
            {
                ReturnToGame();
                e.Handled=true;
            }
        };
        Model.Sampled+=OnSample;
        Closing+=OnClosing; StateChanged+=(_,_)=> { if(WindowState==WindowState.Minimized && Model.Settings.MinimizeToTray) Hide(); };
        PreviewKeyDown+=(_,e)=> { if(Keyboard.Modifiers==ModifierKeys.Alt && e.Key>=Key.D1 && e.Key<=Key.D4) { Model.Settings.SelectedSlot=(int)e.Key-(int)Key.D1+1; ShowSection("Abas"); e.Handled=true; } };
        Loaded+=async(_,_)=>
        {
            if(selfTest) { await SelfTest.Run(this); return; }
            if(benchmark) { await BenchmarkRunner.Run(this); return; }
            await Run(()=>Task.WhenAll(Model.Accounts.Where(a=>a.Account.AutoStart).Select(a=>a.Start())));
        };
    }
    private AccountSession Current => Model.Accounts[Model.Settings.SelectedSlot-1];
    private readonly Button selectedSound=new();
    internal readonly Dictionary<AccountSession,Button> soundButtons=[];
    private void ToggleAllSound(object sender,RoutedEventArgs e)=>ToggleSound(null);
    private void ToggleSound(AccountSession? account)
    {
        bool mute=account!=null?!account.Account.Muted:!Model.Accounts.All(a=>a.Account.Muted);
        foreach(var a in Model.Accounts.Where(a=>account==null || a==account))
        {
            try { a.SetMuted(mute); }
            catch(Exception ex) { Model.Status=$"Falha ao ajustar o som de {a.Name}: {ex.GetType().Name}"; }
        }
        RefreshSound();
        Model.Save();
    }
    private void RefreshSound()
    {
        static void Paint(Button button,bool muted,string label,string tip)
        {
            button.Content=(muted?"🔇":"🔊")+label;
            button.ToolTip=tip;
            System.Windows.Automation.AutomationProperties.SetName(button,tip);
            button.SetResourceReference(Button.ForegroundProperty,muted?"Accent":"Fg");
        }
        foreach(var (account,b) in soundButtons)
            Paint(b,account.Account.Muted,"",(account.Account.Muted?"Ativar som de ":"Silenciar ")+account.Name);
        bool muted=Current.Account.Muted;
        Paint(selectedSound,muted,muted?" Ativar":" Mutar",muted?"Ativar som da conta":"Silenciar conta");
        int count=Model.Accounts.Count(a=>a.Account.Muted);
        Paint(MuteAll,count==4,count==4?" Ativar som de todas":count==0?" Silenciar todas":$" Silenciar todas · {count}/4",
            count==4?"Ativar som nas quatro contas":"Silenciar as quatro contas, incluindo as desligadas");
    }

    private Dictionary<int,long>? MemorySnapshot()
    {
        try
        {
            if(Model.Manager.Environment is not {} env)return null;
            var snapshot=new Dictionary<int,long>();
            foreach(int id in env.GetProcessInfos().Select(p=>(int)p.ProcessId).Append(Environment.ProcessId).Distinct())
            {
                using var process=System.Diagnostics.Process.GetProcessById(id);
                snapshot[id]=process.PrivateMemorySize64;
            }
            return snapshot;
        }
        catch(Exception){return null;}
    }
    private static string MemoryResult(Dictionary<int,long>? before,Dictionary<int,long>? after)
    {
        if(before==null || after==null || !before.Keys.ToHashSet().SetEquals(after.Keys))
            return "Medição indisponível ou processos alterados.";
        var start=Math.Round(before.Values.Sum()/1048576d);
        var end=Math.Round(after.Values.Sum()/1048576d);
        return $"Privada do deck\n{start} → {end} MB · {(end==start?"estável":$"{end-start:+0;-0} MB")}";
    }
    private bool optimizing;
    internal readonly System.Windows.Threading.DispatcherTimer optimizationTimer=new();
    private void LoadOptimization()
    {
        ScheduledOptimization.IsChecked=Model.Settings.ScheduledOptimization;
        OptimizationMinutes.Text=Model.Settings.OptimizationMinutes.ToString();
        IntervalFeedback.Text="";
    }
    private void ScheduleOptimization()
    {
        optimizationTimer.Stop();
        if(exiting)return;
        if(!Model.Settings.ScheduledOptimization)
        {
            OptimizationSchedule.Text="Automática desligada";
            return;
        }
        int minutes=Model.Settings.OptimizationMinutes;
        optimizationTimer.Interval=TimeSpan.FromMinutes(minutes);
        optimizationTimer.Start();
        OptimizationSchedule.Text=$"A cada {minutes} min · próxima às {DateTime.Now.AddMinutes(minutes):HH:mm}";
    }
    private bool ReadOptimization(DeckSettings settings)
    {
        if(!int.TryParse(OptimizationMinutes.Text,out var minutes) || minutes is <1 or >1440)
        {
            IntervalFeedback.Text="Digite um número inteiro de 1 a 1440.";
            OptimizationMinutes.Focus();
            return false;
        }
        settings.ScheduledOptimization=ScheduledOptimization.IsChecked==true;
        settings.OptimizationMinutes=minutes;
        IntervalFeedback.Text="";
        return true;
    }
    internal void ApplyOptimization(object sender,RoutedEventArgs e)
    {
        if(!ReadOptimization(Model.Settings))return;
        ScheduleOptimization();
        Model.Save();
        IntervalFeedback.Text=OptimizationSchedule.Text;
    }
    private async void Optimize(object sender,RoutedEventArgs e)=>
        await OptimizeOpen(((Button)sender).Tag as string=="all",false);
    internal async Task OptimizeOpen(bool all,bool automatic)
    {
        if(optimizing || exiting)return;
        var accounts=Model.Accounts.Where(a=>a.Browser?.CoreWebView2!=null && (all || a==Current)).ToArray();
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
        OptimizationProgress.Visibility=Visibility.Visible;
        var button=all?OptimizeAll:OptimizeOne;
        var label=button.Content;
        button.Content="Otimizando…";
        var origin=automatic?"Automática":"Manual";
        var scope=accounts.Length==1?accounts[0].Name:$"{accounts.Length} contas";
        OptimizationMessage.Text=Model.Status=$"Otimizando {scope}… Aguarde cerca de 15 s.";
        try
        {
            var before=MemorySnapshot();
            var results=await Task.WhenAll(accounts.Select(async (a,i)=>{
                try { return await a.Optimize(clearCache:!automatic,delayMs:i*400)?2:1; }
                catch(Exception ex)
                {
                    Log.Warning("Otimização interrompida na conta {Slot}: {Type}",a.Account.Slot,ex.GetType().Name);
                    return 0;
                }
            }));
            MemoryChange.Text=MemoryResult(before,MemorySnapshot());
            int done=results.Count(x=>x>0);
            var result=done!=results.Length?"Incompleta":results.Contains(1)?"Coleta JS parcial":"Concluída";
            OptimizationMessage.Text=Model.Status=$"{origin} · {result.ToLowerInvariant()} às {DateTime.Now:HH:mm:ss} · {done}/{results.Length} contas";
        }
        finally
        {
            OptimizationProgress.Visibility=Visibility.Collapsed;
            button.Content=label;
            OptimizeAll.IsEnabled=OptimizeOne.IsEnabled=true;
            optimizing=false;
        }
    }
    private async void EditLogin(object sender,RoutedEventArgs e)
    {
        var a=Current;
        var panel=new StackPanel { Margin=new Thickness(20) };
        var dialog=new Window { Owner=this,Title="Login automático • "+a.Name,Width=430,
            SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            ResizeMode=ResizeMode.NoResize,Content=panel };
        var user=new TextBox { MaxLength=64 };
        var password=new PasswordBox { MaxLength=72,Padding=new Thickness(8),Margin=new Thickness(3) };
        panel.Children.Add(new TextBlock {Text=(a.Login.Exists?"Acesso salvo. Preencha para substituir.":"Cadastre o acesso local do jogo.")+
            " O Windows protege os dados deste usuário. Ao iniciar, o deck tenta entrar uma vez em pokeidle.io/app. Com extensões ativas, a senha não será preenchida. Desative as extensões e reinicie a conta para entrar.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,0,4,16)});
        panel.Children.Add(new TextBlock {Text="E-mail ou nome de usuário"});
        panel.Children.Add(user);
        panel.Children.Add(new TextBlock {Text="Senha"});
        panel.Children.Add(password);
        var save=new Button {Content="Salvar e entrar",IsEnabled=false,IsDefault=true};
        void Validate()=>save.IsEnabled=!string.IsNullOrWhiteSpace(user.Text)&&password.SecurePassword.Length>0;
        password.PasswordChanged+=(_,_)=>Validate(); user.TextChanged+=(_,_)=>Validate();
        save.Click+=(_,_)=>dialog.DialogResult=true;
        panel.Children.Add(save);
        bool forget=false;
        var remove=new Button {Content="Esquecer acesso salvo",IsEnabled=a.Login.Exists};
        remove.Click+=(_,_)=>{forget=true;dialog.DialogResult=true;};
        panel.Children.Add(remove);
        if(dialog.ShowDialog()!=true){password.Clear();return;}
        await Run(async()=>{
            a.CancelLogin();
            if(forget){a.Login.Forget();Model.Status="Acesso esquecido. A sessão atual continua aberta.";return;}
            try { a.Login.Save(user.Text,password.Password); } finally { password.Clear(); }
            Model.Status="Acesso salvo para "+a.Name;
            await a.StartOrLogin();
        });
    }
    private readonly double[] manualZoom=new double[4];
    private readonly List<Button> focusButtons=[];
    private readonly List<StackPanel> healthPanels=[];
    private DeckLayout previous=DeckLayout.Grade;
    private void ToggleLeft(object sender,RoutedEventArgs e)=>LeftRail.Visibility=LeftRail.IsVisible?Visibility.Collapsed:Visibility.Visible;
    private void ToggleRight(object sender,RoutedEventArgs e)=>RightRail.Visibility=RightRail.IsVisible?Visibility.Collapsed:Visibility.Visible;
    private void History(object sender,RoutedEventArgs e)=>MessageBox.Show(this,Model.Store.RecentEvents(Current.Account.Slot),Current.Name);
    private void Zoom(object sender,RoutedEventArgs e)
    {
        int delta=int.Parse((string)((Button)sender).Tag);
        if(Current.Browser is not {} view)return;
        manualZoom[Current.Account.Slot-1]=delta==0?0:Math.Clamp(view.ZoomFactor+delta*.1,.25,2);
        Fit(Current);
    }
    private void Fit(AccountSession a)
    {
        int index=a.Account.Slot-1;
        if(a.Browser is not {} view || view.CoreWebView2==null || a.Surface.ActualWidth<1)
        { if(a==Current)ZoomLabel.Text="Aguardando a página"; return; }
        double auto=Math.Clamp(Math.Min(a.Surface.ActualWidth/1280,a.Surface.ActualHeight/800),.25,1);
        double factor=manualZoom[index]>0?manualZoom[index]:auto;
        if(Math.Abs(view.ZoomFactor-factor)>.005)view.ZoomFactor=factor;
        if(a==Current)ZoomLabel.Text=$"{factor:P0}  ·  {(manualZoom[index]>0?"Manual":"Automático")}";
    }
    private void SelectAccount(AccountSession a,bool focus=false)
    {
        Model.Settings.SelectedSlot=a.Account.Slot;
        if(ToolHeader.IsVisible)ShowSection("Abas");
        else if(focus) ShowSection(section=="Abas"?previous.ToString():"Abas");
        else if(!DeckPanel.IsVisible)ShowSection("Grade");
        else { ApplyLayout(); Model.Save(); }
    }
    private async void PowerClick(object sender,RoutedEventArgs e)=>await Run(Current.TogglePower);
    private static void PaintPower(Button b,bool on,string label)
    {
        b.Content=label;
        b.Background=new SolidColorBrush(on?Color.FromRgb(69,36,54):Color.FromRgb(19,61,59));
        b.Foreground=new SolidColorBrush(on?Color.FromRgb(255,168,183):Color.FromRgb(114,242,201));
        b.BorderBrush=new SolidColorBrush(on?Color.FromRgb(128,61,82):Color.FromRgb(37,122,104));
    }
    private void RefreshPower()
    {
        int count=Model.Accounts.Count(a=>a.Wanted);
        PowerCount.Text=$"{count} / 4   ligadas";
        PaintPower(GroupPower,count==4,count==4?"■   Desligar todas":count==0?"▶   Ligar todas":"▶   Ligar restantes");
        PaintPower(SelectedPower,Current.Wanted,Current.Wanted?"■   Desligar":"▶   Ligar");
    }
    private void Highlight()
    {
        Inspector.DataContext=Current;
        RefreshSound();
        RefreshPower();
        Fit(Current);
        for(int i=0;i<4;i++)
        {
            bool selected=Model.Accounts[i]==Current;
            cards[i].SetResourceReference(Border.BorderBrushProperty,selected?"Accent":"Line");
            ((Button)((DockPanel)AccountList.Children[i]).Children[1]).SetResourceReference(Button.BorderBrushProperty,selected?"Accent":"Line");
            ((Button)AccountTabs.Children[i]).SetResourceReference(Button.BorderBrushProperty,selected?"Accent":"Line");
            focusButtons[i].Content=section=="Abas"?"Sair do foco":"⛶";
        }
    }
    private void BuildAccount(AccountSession s)
    {
        var card=new Border { Style=(Style)FindResource("Card"),Padding=new Thickness(0),Margin=new Thickness(2),CornerRadius=new CornerRadius(6),DataContext=s,ClipToBounds=true };
        var dock=new DockPanel(); card.Child=dock;
        var top=new DockPanel { Height=32 }; top.SetResourceReference(BackgroundProperty,"Input");
        DockPanel.SetDock(top,Dock.Top); dock.Children.Add(top);
        Button Tool(string label,string tip,Func<Task> action)
        {
            var b=new Button { Content=label,ToolTip=tip,Background=Brushes.Transparent,Padding=new Thickness(6,0,6,0),Margin=new Thickness(1,3,1,3) };
            b.Click+=async(_,_)=>await Run(action);
            DockPanel.SetDock(b,Dock.Right); top.Children.Add(b);return b;
        }
        focusButtons.Add(Tool("⛶","Alternar foco",()=>{SelectAccount(s,true);return Task.CompletedTask;}));
        Tool("↻","Reiniciar conta",s.Restart);
        soundButtons[s]=Tool("🔊","Silenciar",()=>{ToggleSound(s);return Task.CompletedTask;});
        var power=Tool("▶","Ligar",s.TogglePower);
        var title=new TextBlock { Margin=new Thickness(8,0,2,0),FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Cursor=Cursors.Hand };
        title.SetBinding(TextBlock.TextProperty,"Name"); title.SetBinding(ToolTipProperty,"StatusText");
        title.MouseLeftButtonDown+=(_,e)=>SelectAccount(s,e.ClickCount==2);
        top.Children.Add(title);
        var side=new Button { DataContext=s,HorizontalContentAlignment=HorizontalAlignment.Left };
        var line=new StackPanel { Orientation=Orientation.Horizontal };
        var dot=new TextBlock {Text="●",Margin=new Thickness(0,0,8,0)};
        var caption=new TextBlock { Width=65,TextTrimming=TextTrimming.CharacterEllipsis };
        caption.SetBinding(TextBlock.TextProperty,"Name");line.Children.Add(dot);line.Children.Add(caption);
        var ram=new TextBlock { Width=54,TextAlignment=TextAlignment.Right,FontSize=11,VerticalAlignment=VerticalAlignment.Center };
        ram.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
        ram.SetBinding(TextBlock.TextProperty,"RamLabel");
        ram.SetBinding(ToolTipProperty,"Consumption");
        line.Children.Add(ram);
        side.Padding=new Thickness(6,8,6,8);
        side.Content=line;side.SetBinding(ToolTipProperty,"StatusText");side.Click+=(_,_)=>SelectAccount(s);
        var rowPower=new Button {Padding=new Thickness(8,2,8,2),Margin=new Thickness(0,4,3,4)};
        rowPower.Click+=async(_,_)=>await Run(s.TogglePower);
        var strip=new DockPanel();
        DockPanel.SetDock(rowPower,Dock.Right);
        strip.Children.Add(rowPower);strip.Children.Add(side);
        AccountList.Children.Add(strip);
        s.Surface.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        s.Surface.VerticalContentAlignment=VerticalAlignment.Stretch;
        s.Surface.SizeChanged+=(_,_)=>Fit(s);
        s.Surface.GotKeyboardFocus+=(_,_)=>{if(Current!=s && section is "Grade" or "Personalizado"){Model.Settings.SelectedSlot=s.Account.Slot;Highlight();}};
        void Sync()
        {
            dot.Foreground=s.IsConnected?Brushes.MediumSpringGreen:s.Wanted?Brushes.Orange:Brushes.SlateGray;
            PaintPower(power,s.Wanted,s.Wanted?"■":"▶");
            PaintPower(rowPower,s.Wanted,s.Wanted?"■":"▶");
            rowPower.ToolTip=power.ToolTip=(s.Wanted?"Desligar ":"Ligar ")+s.Name;
            RefreshPower();
            if(s.Browser!=null)Dispatcher.InvokeAsync(()=>Fit(s));
        }
        s.PropertyChanged+=(_,e)=>{if(e.PropertyName is "State" or "Wanted")Sync();}; Sync();
        var info=new StackPanel { Margin=new Thickness(12),VerticalAlignment=VerticalAlignment.Center };
        var badge=new Border { Width=46,Height=46,CornerRadius=new CornerRadius(15),Background=new SolidColorBrush(Color.FromRgb(51,45,90)),Margin=new Thickness(0,0,0,7),
            Child=new TextBlock {Text=$"{s.Account.Slot:00}",FontSize=19,FontWeight=FontWeights.Bold,Foreground=Brushes.Lavender,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
        info.Children.Add(badge);
        var state=new TextBlock {TextWrapping=TextWrapping.Wrap,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(4)};
        state.SetBinding(TextBlock.TextProperty,"StatusText");info.Children.Add(state);
        AddButton(info,"",async()=>{SelectAccount(s);if(!s.Wanted)await s.Start();});
        var open=(Button)info.Children[2];
        void UpdateOpen()=>open.Content=s.Wanted?$"Abrir {s.Name}  →":$"▶   Ligar {s.Name}";
        UpdateOpen();
        s.PropertyChanged+=(_,e)=>{if(e.PropertyName is "Wanted" or "Name")UpdateOpen();};
        open.MinWidth=160;
        open.SetResourceReference(Button.BorderBrushProperty,"Accent");
        info.HorizontalAlignment=HorizontalAlignment.Center;
        var container=info;
        info=new StackPanel();
        healthPanels.Add(info);
        container.Children.Add(info);
        foreach(var property in new[]{"Activity","Uptime","Consumption","LastError"}) { var t=new TextBlock { Margin=new Thickness(0,4,0,0),TextWrapping=TextWrapping.Wrap }; t.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(property) { StringFormat=property=="Uptime"?"Tempo de transporte: {0}":property=="LastError"?"Último erro: {0}":"{0}" }); info.Children.Add(t); }
        AddButton(info,"Histórico desta conta",()=> { MessageBox.Show(this,Model.Store.RecentEvents(s.Account.Slot),s.Name); return Task.CompletedTask; });
        var body=new Grid(); body.Children.Add(new ScrollViewer { Content=container,VerticalScrollBarVisibility=ScrollBarVisibility.Auto }); body.Children.Add(s.Surface); dock.Children.Add(body); cards.Add(card);
        var tab=new Button { Content=$"{s.Account.Slot} · {s.Name}",MaxWidth=112,Padding=new Thickness(7,4,7,4) }; tab.Click+=(_,_)=> { Model.Settings.SelectedSlot=s.Account.Slot; ApplyLayout(); Model.Save(); }; AccountTabs.Children.Add(tab);
        var row=new WrapPanel(); var name=new TextBox { Text=s.Name,Width=170,MaxLength=40 }; names.Add(name); row.Children.Add(name);
        var auto=new CheckBox { Content="Iniciar ao abrir",IsChecked=s.Account.AutoStart }; autoStarts.Add(auto); row.Children.Add(auto);
        AddButton(row,"Limpar cache",async()=> { await s.ClearCache(); Model.Status="Cache em disco limpo; cookies preservados."; }); AccountSettingsPanel.Children.Add(row);
    }
    private void AddButton(Panel panel,string label,Func<Task> action,string? tip=null)
    { var b=new Button { Content=label,Padding=new Thickness(8,5,8,5),ToolTip=tip }; b.Click+=async(_,_)=> { b.IsEnabled=false; try { await Run(action); } finally { b.IsEnabled=true; } }; panel.Children.Add(b); }
    private async Task Run(Func<Task> action)
    { try { await action(); } catch(Exception e) { Model.Status=$"Falha: {e.GetType().Name}. Consulte os logs."; Log.Error("Operação falhou: {Type}",e.GetType().Name); MessageBox.Show(this,e.Message,"Operação não concluída"); } }
    private void BackToGame(object sender,RoutedEventArgs e)=>ReturnToGame();
    private void ReturnToGame()=>ShowSection(Model.Settings.Layout.ToString());
    public void ShowSection(string target)
    {
        if(target=="Abas" && Model.Settings.Layout is DeckLayout.Grade or DeckLayout.Principal or DeckLayout.Personalizado or DeckLayout.Cinema or DeckLayout.Colunas or DeckLayout.Linhas)previous=Model.Settings.Layout;
        foreach(Button b in Layouts.Children){bool active=target==b.Tag as string;b.SetResourceReference(Button.BorderBrushProperty,active?"Accent":"Line");b.SetResourceReference(Button.ForegroundProperty,active?"Accent":"Fg");}
        bool game=Enum.TryParse<DeckLayout>(target,out var layout) && layout is not (DeckLayout.Monitoramento or DeckLayout.Dashboard);
        ToolHeader.Visibility=game?Visibility.Collapsed:Visibility.Visible;
        if(game)Model.Settings.Layout=layout;
        section=target; PageTitle.Text=target switch { "Grade"=>"Seu deck", "Principal"=>"Conta principal", "Abas"=>"Foco em uma conta", "Monitoramento"=>"Contas e saúde", "Dashboard"=>"Desempenho", _=>target };
        foreach(var p in new FrameworkElement[]{DeckPanel,DashboardPanel,LogsPanel,SettingsPanel,ExtensionsPanel}) p.Visibility=Visibility.Collapsed;
        if(game || target=="Monitoramento") { DeckPanel.Visibility=Visibility.Visible; ApplyLayout(); }
        else if(target=="Dashboard") { DashboardPanel.Visibility=Visibility.Visible; _=RefreshChart(); }
        else if(target=="Logs") { LogsPanel.Visibility=Visibility.Visible; RefreshLogs(); }
        else if(target=="Configurações") { LoadSettingsFields(); SettingsPanel.Visibility=Visibility.Visible; }
        else if(target=="Extensões") { ExtensionsPanel.Visibility=Visibility.Visible; OpenExtensions(); }
        if(ready) Model.Save();
    }
    private void ApplyLayout()
    {
        var layout=section=="Monitoramento"?DeckLayout.Monitoramento:Model.Settings.Layout; var selected=Model.Settings.SelectedSlot;
        Highlight(); AccountTabs.Children[4].Visibility=layout==DeckLayout.Abas?Visibility.Visible:Visibility.Collapsed; foreach(var splitter in AccountGrid.Children.OfType<GridSplitter>().ToArray())AccountGrid.Children.Remove(splitter); AccountGrid.RowDefinitions.Clear(); AccountGrid.ColumnDefinitions.Clear();
        AccountTabs.Visibility=layout is DeckLayout.Abas or DeckLayout.Principal or DeckLayout.Cinema?Visibility.Visible:Visibility.Collapsed;
        double split=layout==DeckLayout.Principal?.7:layout==DeckLayout.Personalizado?Model.Settings.Split:.5;
        AccountGrid.ColumnDefinitions.Add(new(){Width=new GridLength(split,GridUnitType.Star)});
        AccountGrid.ColumnDefinitions.Add(new(){Width=new GridLength(layout==DeckLayout.Personalizado?6:0)});
        AccountGrid.ColumnDefinitions.Add(new(){Width=new GridLength(1-split,GridUnitType.Star)});
        int rows=layout==DeckLayout.Principal?3:2;
        for(int i=0;i<rows;i++) AccountGrid.RowDefinitions.Add(new(){Height=new GridLength(layout==DeckLayout.Personalizado?(i==0?Model.Settings.RowSplit:1-Model.Settings.RowSplit):1,GridUnitType.Star)});
        if(layout is DeckLayout.Cinema or DeckLayout.Linhas or DeckLayout.Colunas)
        {
            AccountGrid.ColumnDefinitions.Clear();AccountGrid.RowDefinitions.Clear();
            int columns=layout==DeckLayout.Cinema?3:layout==DeckLayout.Colunas?4:1;
            rows=layout==DeckLayout.Cinema?2:layout==DeckLayout.Linhas?4:1;
            for(int c=0;c<columns;c++)AccountGrid.ColumnDefinitions.Add(new ColumnDefinition());
            for(int r=0;r<rows;r++)AccountGrid.RowDefinitions.Add(new RowDefinition {Height=new GridLength(layout==DeckLayout.Cinema&&r==0?2.3:1,GridUnitType.Star)});
        }
        var order=Model.Settings.Order.ToList(); if(layout is DeckLayout.Principal or DeckLayout.Cinema) { order.Remove(selected); order.Insert(0,selected); }
        for(int i=0;i<4;i++)
        {
            int slot=order[i]; var card=cards[slot-1]; var s=Model.Accounts[slot-1];
            card.Visibility=layout==DeckLayout.Abas && slot!=selected?Visibility.Collapsed:Visibility.Visible;
            s.Surface.Visibility=layout==DeckLayout.Monitoramento?Visibility.Hidden:Visibility.Visible;
            healthPanels[slot-1].Visibility=layout==DeckLayout.Monitoramento?Visibility.Visible:Visibility.Collapsed;
            Grid.SetRowSpan(card,1); Grid.SetColumnSpan(card,1);
            if(layout==DeckLayout.Abas) { Grid.SetRow(card,0); Grid.SetColumn(card,0); Grid.SetColumnSpan(card,3); Grid.SetRowSpan(card,rows); }
            else if(layout==DeckLayout.Cinema){Grid.SetRow(card,i==0?0:1);Grid.SetColumn(card,Math.Max(0,i-1));Grid.SetColumnSpan(card,i==0?3:1);}
            else if(layout==DeckLayout.Linhas){Grid.SetRow(card,i);Grid.SetColumn(card,0);}
            else if(layout==DeckLayout.Colunas){Grid.SetRow(card,0);Grid.SetColumn(card,i);}
            else if(layout==DeckLayout.Principal) { Grid.SetColumn(card,i==0?0:2); Grid.SetRow(card,i==0?0:i-1); if(i==0) Grid.SetRowSpan(card,3); }
            else { Grid.SetRow(card,i/2); Grid.SetColumn(card,i%2==0?0:2); }
            if(card.Parent==null)AccountGrid.Children.Add(card);
        }
        if(layout==DeckLayout.Personalizado)
        {
            var splitControl=new GridSplitter { Width=6,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,Background=(Brush)FindResource("Line"),ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.PreviousAndNext };
            Grid.SetColumn(splitControl,1); Grid.SetRowSpan(splitControl,2); splitControl.DragCompleted+=(_,_)=> { Model.Settings.Split=Math.Clamp(AccountGrid.ColumnDefinitions[0].ActualWidth/(AccountGrid.ColumnDefinitions[0].ActualWidth+AccountGrid.ColumnDefinitions[2].ActualWidth),.2,.8); Model.Save(); }; AccountGrid.Children.Add(splitControl);
            var horizontal=new GridSplitter { Height=6,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Bottom,Background=(Brush)FindResource("Line"),ResizeDirection=GridResizeDirection.Rows,ResizeBehavior=GridResizeBehavior.CurrentAndNext };
            Grid.SetColumnSpan(horizontal,3); horizontal.DragCompleted+=(_,_)=> { Model.Settings.RowSplit=Math.Clamp(AccountGrid.RowDefinitions[0].ActualHeight/(AccountGrid.RowDefinitions[0].ActualHeight+AccountGrid.RowDefinitions[1].ActualHeight),.2,.8); Model.Save(); }; AccountGrid.Children.Add(horizontal);
        }
    }
    private void Navigate(object sender,RoutedEventArgs e)=>ShowSection((string)((Button)sender).Tag);
    private void ProfileChanged(object sender,SelectionChangedEventArgs e) { if(ready && ProfileChoice.SelectedItem is PerformanceProfile p) Model.SetProfile(p); }
    private async void StartAll(object sender,RoutedEventArgs e)=>await Run(async()=>{
        var off=Model.Accounts.Where(a=>!a.Wanted).ToArray();
        if(off.Length==0) { foreach(var a in Model.Accounts)a.Stop(false); }
        else await Task.WhenAll(off.Select(a=>a.TogglePower()));
    });
    private async void RestartAll(object sender,RoutedEventArgs e)=>await Run(Model.Manager.RestartAll);
    private void ApplyEco(object sender,RoutedEventArgs e)=>ProfileChoice.SelectedItem=PerformanceProfile.Economico;
    private void ApplyNormal(object sender,RoutedEventArgs e)=>ProfileChoice.SelectedItem=PerformanceProfile.Normal;
    private void ResetBaseline(object sender,RoutedEventArgs e)=>Model.ResetBaseline();
    private void Afk(object sender,RoutedEventArgs e) { ProfileChoice.SelectedItem=PerformanceProfile.AFK; Hide(); }
    public void RestoreWindow() { Show(); WindowState=WindowState.Normal; Activate(); }
    private void OnClosing(object? sender,CancelEventArgs e) { if(!exiting && Model.Settings.CloseToTray) { e.Cancel=true; Hide(); } else if(!exiting) { e.Cancel=true; Quit(); } }
    private void Exit(object sender,RoutedEventArgs e)=>Quit();
    public void Quit() { if(exiting)return; exiting=true; optimizationTimer.Stop(); ready=false; Model.Sampled-=OnSample; Model.Dispose(); tray.Visible=false; tray.Dispose(); Close(); Application.Current.Shutdown(); }
    private void OnSample() { if(!Equals(ProfileChoice.SelectedItem,Model.Settings.Profile)) ProfileChoice.SelectedItem=Model.Settings.Profile; if(section=="Logs") RefreshLogs(); if(section=="Dashboard" && DateTimeOffset.UtcNow-chartRead>TimeSpan.FromSeconds(30)) _=RefreshChart(); }
    private void LoadSettingsFields()
    { var s=Model.Settings; CloseTray.IsChecked=s.CloseToTray; MinTray.IsChecked=s.MinimizeToTray; LightTheme.IsChecked=s.LightTheme; StartWithWindows.IsChecked=s.StartWithWindows; AutoOptimize.IsChecked=s.AutoOptimize; LoadOptimization(); LogDays.Text=s.LogDays.ToString(); HistoryDays.Text=s.HistoryDays.ToString(); OrderText.Text=string.Join(",",s.Order); }
    private async void SaveSettings(object sender,RoutedEventArgs e)=>await Run(()=>
    {
        var s=JsonSerializer.Deserialize<DeckSettings>(JsonSerializer.Serialize(Model.Settings))!;
        if(!ReadOptimization(s))return Task.CompletedTask;
        s.CloseToTray=CloseTray.IsChecked==true; s.MinimizeToTray=MinTray.IsChecked==true; s.LightTheme=LightTheme.IsChecked==true; s.AutoOptimize=AutoOptimize.IsChecked==true;
        s.LogDays=int.Parse(LogDays.Text); s.HistoryDays=int.Parse(HistoryDays.Text); s.Order=OrderText.Text.Split(',').Select(int.Parse).ToArray();
        for(int i=0;i<4;i++) { s.Accounts[i].Name=names[i].Text.Trim(); s.Accounts[i].AutoStart=autoStarts[i].IsChecked==true; } s.Validate();
        s.StartWithWindows=StartWithWindows.IsChecked==true;
        if(s.StartWithWindows!=Model.Settings.StartWithWindows) StartupRegistration.Set(s.StartWithWindows);
        Model.Settings.StartWithWindows=s.StartWithWindows;
        Model.Settings.ScheduledOptimization=s.ScheduledOptimization;
        Model.Settings.OptimizationMinutes=s.OptimizationMinutes;
        ScheduleOptimization();
        Model.Settings.CloseToTray=s.CloseToTray; Model.Settings.MinimizeToTray=s.MinimizeToTray; Model.Settings.LightTheme=s.LightTheme; Model.Settings.AutoOptimize=s.AutoOptimize; Model.Settings.LogDays=s.LogDays; Model.Settings.HistoryDays=s.HistoryDays; Model.Settings.Order=s.Order;
        for(int i=0;i<4;i++) { Model.Accounts[i].Name=s.Accounts[i].Name; Model.Accounts[i].Account.AutoStart=s.Accounts[i].AutoStart; ((Button)AccountTabs.Children[i]).Content=$"{i+1} · {s.Accounts[i].Name}"; }
        Model.Save(); ApplyTheme(); Model.Status="Configurações salvas."; return Task.CompletedTask;
    });
    private void ApplyTheme()
    {
        var light=Model.Settings.LightTheme;
        foreach(var (key,dark,bright) in new[]{("Bg","#090F1D","#EFF4FA"),("Panel","#10182B","#FFFFFF"),("Input","#1B2843","#E6EEF6"),("Line","#304263","#C8D5E3"),("Fg","#EFF5FF","#172536"),("Muted","#A2B6D1","#50657D"),("Accent","#66EAD7","#087568")})
            Application.Current.Resources[key]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(light?bright:dark));
    }
    private async Task RefreshChart()
    {
        int g=++chartGeneration; var index=Math.Clamp(PeriodChoice.SelectedIndex,0,periods.Length-1); chartRead=DateTimeOffset.UtcNow;
        try { var data=await Task.Run(()=>Model.Store.History(periods[index])); if(g!=chartGeneration || exiting)return; history=data; DrawChart(); } catch(Exception e) { Model.Status="Histórico indisponível: "+e.GetType().Name; }
    }
    private void DrawChart()
    {
        Chart.Children.Clear(); if(history.Count<2) { ChartSummary.Text="Aguardando pelo menos duas amostras históricas reais."; return; }
        double max=history.Max(s=>s.PrivateMb),min=history.Min(s=>s.PrivateMb),width=Math.Max(1,Chart.ActualWidth),height=Chart.Height;
        var line=new System.Windows.Shapes.Polyline { Stroke=(Brush)FindResource("Accent"),StrokeThickness=2 };
        var start=history[0].At; var span=(history[^1].At-start).TotalSeconds;
        foreach(var s in history) line.Points.Add(new Point((s.At-start).TotalSeconds/Math.Max(1,span)*(width-20)+10,height-15-(s.PrivateMb/Math.Max(1,max))*(height-30)));
        Chart.Children.Add(line); ChartSummary.Text=$"Mínimo {min:F0} MB · máximo {max:F0} MB · média das faixas {history.Average(s=>s.PrivateMb):F0} MB · {history.Count} pontos · {history[0].At.LocalDateTime:g} → {history[^1].At.LocalDateTime:g}";
    }
    private async void PeriodChanged(object sender,SelectionChangedEventArgs e) { if(ready) await RefreshChart(); }
    private void ChartResized(object sender,SizeChangedEventArgs e) { if(ready) DrawChart(); }
    private LogRow[] FilterLogs()=>App.Logs.Snapshot().Where(r=>(LogAccount.SelectedIndex==0 || r.Slot==LogAccount.SelectedItem?.ToString()) && (LogLevel.SelectedIndex==0 || r.Level==LogLevel.SelectedItem?.ToString()) && r.Message.Contains(LogSearch.Text,StringComparison.OrdinalIgnoreCase)).ToArray();
    private void RefreshLogs() { if(ready) LogText.Text=string.Join(Environment.NewLine,FilterLogs().Select(r=>r.ToString())); }
    private void LogFilterChanged(object sender,SelectionChangedEventArgs e)=>RefreshLogs();
    private void LogSearchChanged(object sender,TextChangedEventArgs e)=>RefreshLogs();
    private void ClearLogs(object sender,RoutedEventArgs e) { App.Logs.Clear(); RefreshLogs(); Model.Status="Painel limpo; arquivos mantidos conforme retenção."; }
    private string? SavePath(string file,string filter) { var d=new SaveFileDialog { FileName=file,Filter=filter }; return d.ShowDialog(this)==true?d.FileName:null; }
    private async void ExportLogs(object sender,RoutedEventArgs e)=>await Run(()=> { var ext=(string)((Button)sender).Tag; if(SavePath("deck-logs."+ext,$"Arquivo {ext}|*.{ext}") is {} p) File.WriteAllText(p,ext=="json"?JsonSerializer.Serialize(FilterLogs(),new JsonSerializerOptions { WriteIndented=true }):string.Join(Environment.NewLine,FilterLogs().Select(r=>r.ToString()))); return Task.CompletedTask; });
    private async void ExportSettings(object sender,RoutedEventArgs e)=>await Run(()=> { if(SavePath("deck-config.json","JSON|*.json") is {} p) File.WriteAllText(p,JsonSerializer.Serialize(PortableSettings(),new JsonSerializerOptions { WriteIndented=true })); return Task.CompletedTask; });
    private async void ImportSettings(object sender,RoutedEventArgs e)=>await Run(()=>
    {
        var d=new OpenFileDialog { Filter="Configurações JSON|*.json" }; if(d.ShowDialog(this)!=true)return Task.CompletedTask;
        if(new FileInfo(d.FileName).Length>1024*1024)throw new InvalidDataException("Arquivo muito grande.");
        var s=JsonSerializer.Deserialize<DeckSettings>(File.ReadAllText(d.FileName))??throw new InvalidDataException("JSON inválido."); s.Validate();
        // Never activate local code or auto-start sessions through an imported file.
        s.ExtensionFolder=""; foreach(var a in s.Accounts) { a.Extensions=[]; a.ExtensionEnabled=false; a.AutoStart=false; }
        Model.Store.Backup(Path.Combine(App.DataRoot,"before-import-"+DateTime.UtcNow.ToString("yyyyMMddHHmmss")+".db"));
        Model.Store.Save(s); Model.Status="Importado. Reinicie o aplicativo para aplicar. Extensões e início automático desativados.";
        // Prevent shutdown from overwriting the imported settings.
        CopyImported(s); return Task.CompletedTask;
    });
    private void CopyImported(DeckSettings s)
    {
        var t=Model.Settings; t.CloseToTray=s.CloseToTray; t.MinimizeToTray=s.MinimizeToTray; t.LightTheme=s.LightTheme; t.Profile=s.Profile; t.Layout=s.Layout; t.LogDays=s.LogDays; t.HistoryDays=s.HistoryDays; t.Order=s.Order; t.Split=s.Split; t.RowSplit=s.RowSplit; t.SelectedSlot=s.SelectedSlot; t.AutoOptimize=s.AutoOptimize; t.ScheduledOptimization=s.ScheduledOptimization; t.OptimizationMinutes=s.OptimizationMinutes; t.ExtensionFolder="";
        foreach(var a in Model.Accounts) { var imported=s.Accounts.Single(x=>x.Slot==a.Account.Slot); a.Name=imported.Name; a.SetMuted(imported.Muted); a.Account.AutoStart=false; a.Account.ExtensionEnabled=false; a.Account.Extensions=[]; }
        RefreshSound();
        LoadSettingsFields();
        ScheduleOptimization();
    }
    private async void Backup(object sender,RoutedEventArgs e)=>await Run(()=> { if(SavePath("deck-backup.db","SQLite|*.db") is {} p) Model.Store.Backup(p); return Task.CompletedTask; });
    private void Integrity(object sender,RoutedEventArgs e) { try { Model.Status="Integridade SQLite: "+Model.Store.Integrity(); } catch(Exception ex) { Model.Status="Falha: "+ex.GetType().Name; } }
    private async void ExportDiagnostics(object sender,RoutedEventArgs e)=>await Run(()=>
    { if(SavePath("deck-diagnostico.json","JSON|*.json") is {} p) File.WriteAllText(p,JsonSerializer.Serialize(new { app=typeof(App).Assembly.GetName().Version?.ToString(),runtime=Environment.Version.ToString(),webview=Model.Manager.Environment?.BrowserVersionString,profile=Model.Settings.Profile.ToString(),uptime=Model.Uptime,sample=Model.LastSample,processes=Model.Processes.Select(p=>new {p.Role,p.PrivateMb,p.Cpu,p.Threads,p.Handles}),accounts=Model.Accounts.Select(a=>new { a.Account.Slot,state=a.State.ToString(),a.LastError,a.Reconnects }),integrity=Model.Store.Integrity(),logs=App.Logs.Snapshot() },new JsonSerializerOptions { WriteIndented=true })); return Task.CompletedTask; });
}
