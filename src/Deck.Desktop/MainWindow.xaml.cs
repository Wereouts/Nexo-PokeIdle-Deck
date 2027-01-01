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
    private readonly List<PixelFrame> cards=[];
    private readonly List<Button> sideButtons=[];
    private readonly List<CheckBox> autoStarts=[];
    private readonly List<TextBox> names=[];
    private readonly bool selfTest;
    private bool exiting,ready;
    private string section="";
    public MainWindow(DeckSettings settings,Store store,bool selfTest=false,bool benchmark=false)
    {
        this.selfTest=selfTest; InitializeComponent();
        // AFK belongs to the tray. Opening the window starts in a mode meant for playing.
        if(settings.Profile==PerformanceProfile.AFK)settings.Profile=PerformanceProfile.Normal;
        Model=new(settings,store,selfTest||benchmark); DataContext=Model;
        PeriodChoice.ItemsSource=new[]{"5 minutos","30 minutos","1 hora","6 horas","24 horas","7 dias"}; PeriodChoice.SelectedIndex=0;
        LogAccount.ItemsSource=new[]{"Todas","Conta 1","Conta 2","Conta 3","Conta 4"}; LogAccount.SelectedIndex=0;
        LogLevel.ItemsSource=new[]{"Principais","Avisos e erros","Só erros","Tudo"}; LogLevel.SelectedIndex=0;
        Title="Nexo  •  PokeIdle Deck";
        Icon=System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/Nexo.ico"));
        tray=new Forms.NotifyIcon { Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!), Text=Title,Visible=true };
        tray.DoubleClick+=(_,_)=>Dispatcher.Invoke(RestoreWindow);
        var menu=new Forms.ContextMenuStrip(); tray.ContextMenuStrip=menu;
        menu.Items.Add("Abrir painel",null,(_,_)=>Dispatcher.Invoke(RestoreWindow));
        menu.Items.Add("Ativar AFK",null,(_,_)=>Dispatcher.Invoke(EnterAfk));
        menu.Items.Add("Otimizar abertas",null,(_,_)=>Dispatcher.Invoke(async()=>await OptimizeOpen(true,false)));
        foreach(var p in Enum.GetValues<PerformanceProfile>()) if(p!=PerformanceProfile.AFK) menu.Items.Add("Modo "+MainViewModel.ProfileName(p),null,(_,_)=>Dispatcher.Invoke(()=>ChooseProfile(p)));
        menu.Items.Add(new Forms.ToolStripSeparator());
        var statuses=new Forms.ToolStripMenuItem[4];
        foreach(var account in Model.Accounts)
        {
            var s=account; statuses[s.Account.Slot-1]=new Forms.ToolStripMenuItem(s.Name); menu.Items.Add(statuses[s.Account.Slot-1]);
            statuses[s.Account.Slot-1].Click+=(_,_)=>Dispatcher.Invoke(async()=>await Run(s.Restart));
            BuildAccount(s);
        }
        menu.Items.Add("Reiniciar ligadas, uma por vez",null,(_,_)=>Dispatcher.Invoke(async()=>await Run(RestartOpen)));
        var usage=new Forms.ToolStripMenuItem("Consumo: aguardando"){Enabled=false}; menu.Items.Add(usage);
        menu.Items.Add("Encerrar completamente",null,(_,_)=>Dispatcher.Invoke(Quit));
        menu.Opening+=(_,_)=> { foreach(var s in Model.Accounts) statuses[s.Account.Slot-1].Text=$"{s.Name}: {s.StatusText} • reiniciar"; usage.Text=$"{Model.Memory} · CPU {Model.Cpu}"; };
        AddButton(Actions,"Reiniciar",()=>Current.Restart());
        selectedSound.Click+=(_,_)=>ToggleSound(Current);
        Actions.Children.Add(selectedSound);
        SetupUltra();
        SetupOptimization();
        var back=new Button {Content=PixelIcon.Label("shrink","Sair do foco")}; back.Click+=(_,_)=>ShowSection(previous.ToString());AccountTabs.Children.Add(back);
        RightRail.Visibility=Visibility.Visible;
        if(settings.Layout is DeckLayout.Monitoramento or DeckLayout.Dashboard)settings.Layout=DeckLayout.Grade;
        LoadSettingsFields(); ScheduleOptimization(); ApplyTheme(); SourceInitialized+=(_,_)=>PaintTitleBar(); ready=true; ShowSection(settings.Layout.ToString());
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
            button.Content=PixelIcon.Label(muted?"mute":"sound",label);
            button.ToolTip=tip;
            System.Windows.Automation.AutomationProperties.SetName(button,tip);
            button.SetResourceReference(Button.ForegroundProperty,muted?"Accent":"Fg");
        }
        foreach(var (account,b) in soundButtons)
            Paint(b,account.Account.Muted,"",(account.Account.Muted?"Ativar som de ":"Silenciar ")+account.Name);
        bool muted=Current.Account.Muted;
        Paint(selectedSound,muted,muted?"Mudo":"Som",muted?"Ativar som da conta":"Silenciar conta");
        int count=Model.Accounts.Count(a=>a.Account.Muted);
        Paint(MuteAll,count==4,count==4?"Mudo":count==0?"Som":$"Som {4-count}/4",
            count==4?"Ativar som nas quatro contas":"Silenciar as quatro contas, incluindo as desligadas");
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
            " O Windows protege os dados deste usuário. Ao iniciar, o deck tenta entrar uma vez em pokeidle.io/app.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,0,4,16)});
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
    private void History(object sender,RoutedEventArgs e)=>ShowHistory(Current);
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
        b.Content=PixelIcon.Label(on?"stop":"power",label);
        b.SetResourceReference(Button.BackgroundProperty,on?"Danger":"Good");
        b.Foreground=Brushes.White;
    }
    private void RefreshPower()
    {
        int count=Model.Accounts.Count(a=>a.Wanted);
        PowerCount.Text=$"{count}/4";
        PaintPower(GroupPower,count==4,count==4?"Desligar todas":count==0?"Ligar todas":"Ligar restantes");
        PaintPower(SelectedPower,Current.Wanted,Current.Wanted?"Desligar":"Ligar");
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
        foreach(Button b in Layouts.Children){bool active=target==b.Tag as string;b.SetResourceReference(Button.BorderBrushProperty,active?"Accent":"Outline");b.SetResourceReference(Button.ForegroundProperty,active?"Accent":"Fg");}
        bool game=Enum.TryParse<DeckLayout>(target,out var layout) && layout is not (DeckLayout.Monitoramento or DeckLayout.Dashboard);
        ToolHeader.Visibility=game?Visibility.Collapsed:Visibility.Visible;
        if(game)Model.Settings.Layout=layout;
        foreach(Button b in NavMenu.Children){bool active=game?(string)b.Tag=="Jogo":(string)b.Tag==target;b.SetResourceReference(Button.BackgroundProperty,active?"PurpleOn":"Purple");b.SetResourceReference(Button.BorderBrushProperty,active?"Accent":"Outline");}
        section=target; PageTitle.Text=target switch { "Grade"=>"Seu deck", "Principal"=>"Conta principal", "Abas"=>"Foco em uma conta", "Monitoramento"=>"Contas", "Dashboard"=>"Consumo", "Configurações"=>"Ajustes", _=>target };
        foreach(var p in new FrameworkElement[]{DeckPanel,OptimizationPanel,DashboardPanel,LogsPanel,SettingsPanel}) p.Visibility=Visibility.Collapsed;
        if(game || target=="Monitoramento") { DeckPanel.Visibility=Visibility.Visible; ApplyLayout(); }
        else if(target=="Dashboard") { DashboardPanel.Visibility=Visibility.Visible; _=RefreshChart(); }
        else if(target=="Otimizar") { LoadOptimization(); OptimizationPanel.Visibility=Visibility.Visible; }
        else if(target=="Logs") { LogsPanel.Visibility=Visibility.Visible; RefreshLogs(true); }
        else if(target=="Configurações") { LoadSettingsFields(); SettingsPanel.Visibility=Visibility.Visible; }
        ApplyMemoryPolicy();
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
        ApplyMemoryPolicy();
        if(layout==DeckLayout.Personalizado)
        {
            var splitControl=new GridSplitter { Width=6,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,Background=(Brush)FindResource("FrameLight"),ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.PreviousAndNext };
            Grid.SetColumn(splitControl,1); Grid.SetRowSpan(splitControl,2); splitControl.DragCompleted+=(_,_)=> { Model.Settings.Split=Math.Clamp(AccountGrid.ColumnDefinitions[0].ActualWidth/(AccountGrid.ColumnDefinitions[0].ActualWidth+AccountGrid.ColumnDefinitions[2].ActualWidth),.2,.8); Model.Save(); }; AccountGrid.Children.Add(splitControl);
            var horizontal=new GridSplitter { Height=6,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Bottom,Background=(Brush)FindResource("FrameLight"),ResizeDirection=GridResizeDirection.Rows,ResizeBehavior=GridResizeBehavior.CurrentAndNext };
            Grid.SetColumnSpan(horizontal,3); horizontal.DragCompleted+=(_,_)=> { Model.Settings.RowSplit=Math.Clamp(AccountGrid.RowDefinitions[0].ActualHeight/(AccountGrid.RowDefinitions[0].ActualHeight+AccountGrid.RowDefinitions[1].ActualHeight),.2,.8); Model.Save(); }; AccountGrid.Children.Add(horizontal);
        }
    }
    private void Navigate(object sender,RoutedEventArgs e)=>ShowSection((string)((Button)sender).Tag);
    private async void StartAll(object sender,RoutedEventArgs e)=>await Run(async()=>{
        var off=Model.Accounts.Where(a=>!a.Wanted).ToArray();
        if(off.Length==0) { foreach(var a in Model.Accounts)a.Stop(false); }
        else await Task.WhenAll(off.Select(a=>a.TogglePower()));
    });
    private void ResetBaseline(object sender,RoutedEventArgs e)=>Model.ResetBaseline();
    private void Afk(object sender,RoutedEventArgs e)=>EnterAfk();
    // Coming back from the tray restores the mode that was active before AFK.
    internal void EnterAfk()
    {
        var current=Model.Settings.Profile;
        if(current!=PerformanceProfile.AFK) { ChooseProfile(PerformanceProfile.AFK); beforeAfk=current; }
        Hide();
    }
    public void RestoreWindow() { Show(); WindowState=WindowState.Normal; Activate(); }
    private void OnClosing(object? sender,CancelEventArgs e) { if(!exiting && Model.Settings.CloseToTray) { e.Cancel=true; Hide(); } else if(!exiting) { e.Cancel=true; Quit(); } }
    private void Exit(object sender,RoutedEventArgs e)=>Quit();
    public void Quit() { if(exiting)return; exiting=true; if(beforeAfk is {} p)Model.Settings.Profile=p; optimizationTimer.Stop(); ready=false; Model.Sampled-=OnSample; Model.Dispose(); tray.Visible=false; tray.Dispose(); Close(); Application.Current.Shutdown(); }
    private void OnSample() { if(paintedProfile!=Model.Settings.Profile) { PaintProfile(); ApplyMemoryPolicy(); } _=CheckMemoryLimit(); if(section=="Logs") RefreshLogs(); if(section=="Dashboard" && DateTimeOffset.UtcNow-chartRead>TimeSpan.FromSeconds(30)) _=RefreshChart(); }
    private void LoadSettingsFields()
    { var s=Model.Settings; CloseTray.IsChecked=s.CloseToTray; MinTray.IsChecked=s.MinimizeToTray; LightTheme.IsChecked=s.LightTheme; StartWithWindows.IsChecked=s.StartWithWindows; LoadOptimization(); LogDays.Text=s.LogDays.ToString(); HistoryDays.Text=s.HistoryDays.ToString(); OrderText.Text=string.Join(",",s.Order); }
    private async void SaveSettings(object sender,RoutedEventArgs e)=>await Run(()=>
    {
        var s=JsonSerializer.Deserialize<DeckSettings>(JsonSerializer.Serialize(Model.Settings))!;
        s.CloseToTray=CloseTray.IsChecked==true; s.MinimizeToTray=MinTray.IsChecked==true; s.LightTheme=LightTheme.IsChecked==true;
        s.LogDays=int.Parse(LogDays.Text); s.HistoryDays=int.Parse(HistoryDays.Text); s.Order=OrderText.Text.Split(',').Select(int.Parse).ToArray();
        for(int i=0;i<4;i++) { s.Accounts[i].Name=names[i].Text.Trim(); s.Accounts[i].AutoStart=autoStarts[i].IsChecked==true; } s.Validate();
        s.StartWithWindows=StartWithWindows.IsChecked==true;
        if(s.StartWithWindows!=Model.Settings.StartWithWindows) StartupRegistration.Set(s.StartWithWindows);
        Model.Settings.StartWithWindows=s.StartWithWindows;
        Model.Settings.CloseToTray=s.CloseToTray; Model.Settings.MinimizeToTray=s.MinimizeToTray; Model.Settings.LightTheme=s.LightTheme; Model.Settings.LogDays=s.LogDays; Model.Settings.HistoryDays=s.HistoryDays; Model.Settings.Order=s.Order;
        for(int i=0;i<4;i++) { Model.Accounts[i].Name=s.Accounts[i].Name; Model.Accounts[i].Account.AutoStart=s.Accounts[i].AutoStart; ((Button)AccountTabs.Children[i]).Content=$"{i+1} · {s.Accounts[i].Name}"; }
        Model.Save(); ApplyTheme(); Model.Status="Ajustes salvos."; return Task.CompletedTask;
    });
    internal void ApplyTheme()
    {
        var light=Model.Settings.LightTheme;
        foreach(var (key,dark,bright) in new[]{("Bg","#171B3A","#86B4D8"),("BgAlt","#1D2349","#94C0E0"),("Panel","#4A272C","#F3E3C3"),("Frame","#6B3A3A","#B98650"),("FrameLight","#94574F","#DDB273"),("FrameShade","#34181C","#8A5C30"),
            ("Outline","#1A0B10","#4A2E18"),("Inset","#1E1119","#FFF8E8"),("Input","#2E1A22","#E7D0A2"),("Line","#5E3A40","#8A6A45"),("Fg","#FFF6EC","#3A2416"),("Muted","#D2B3A8","#6A4C30"),("Accent","#FFD24A","#8A3D00")})
            Application.Current.Resources[key]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(light?bright:dark));
        PaintTitleBar();
    }
    private void PaintTitleBar()=>TitleBar.Paint(this,((SolidColorBrush)FindResource("Panel")).Color,((SolidColorBrush)FindResource("Fg")).Color);
    private async void PeriodChanged(object sender,SelectionChangedEventArgs e) { if(ready) await RefreshChart(); }
    private void ChartResized(object sender,SizeChangedEventArgs e) { if(ready) DrawChart(); }
    private LogRow[] FilterLogs()=>App.Logs.Snapshot().Where(r=>(LogAccount.SelectedIndex==0 || r.Slot==LogAccount.SelectedIndex.ToString()) && LogLevel.SelectedIndex switch { 0=>r.Level is not ("DEBUG" or "VERBOSE"), 1=>r.Level is "WARNING" or "ERROR" or "CRITICAL", 2=>r.Level is "ERROR" or "CRITICAL", _=>true } && r.Message.Contains(LogSearch.Text,StringComparison.OrdinalIgnoreCase)).ToArray();
    // Newest first. While the user is reading further down, the list stays still.
    private void RefreshLogs(bool force=false)
    {
        if(!ready || (!force && LogScroll is { VerticalOffset:>0 }))return;
        var rows=FilterLogs(); Array.Reverse(rows);
        if(!force && LogList.ItemsSource is LogRow[] shown && shown.Length==rows.Length && (rows.Length==0 || ReferenceEquals(shown[0],rows[0])))return;
        LogList.ItemsSource=rows;
        LogCount.Text=rows.Length==0?"Nada por aqui com esse filtro.":$"{rows.Length} registros, do mais novo para o mais antigo";
        LogScroll?.ScrollToTop();
    }
    private ScrollViewer? LogScroll=>VisualTreeHelper.GetChildrenCount(LogList)>0 && VisualTreeHelper.GetChild(LogList,0) is Border b?b.Child as ScrollViewer:null;
    private void LogFilterChanged(object sender,SelectionChangedEventArgs e)=>RefreshLogs(true);
    private void LogSearchChanged(object sender,TextChangedEventArgs e)=>RefreshLogs(true);
    private void ClearLogs(object sender,RoutedEventArgs e) { App.Logs.Clear(); RefreshLogs(true); Model.Status="Painel limpo; arquivos mantidos conforme retenção."; }
    private string? SavePath(string file,string filter) { var d=new SaveFileDialog { FileName=file,Filter=filter }; return d.ShowDialog(this)==true?d.FileName:null; }
    private async void ExportLogs(object sender,RoutedEventArgs e)=>await Run(()=> { var ext=(string)((Button)sender).Tag; if(SavePath("deck-logs."+ext,$"Arquivo {ext}|*.{ext}") is {} p) File.WriteAllText(p,ext=="json"?JsonSerializer.Serialize(FilterLogs(),new JsonSerializerOptions { WriteIndented=true }):string.Join(Environment.NewLine,FilterLogs().Select(r=>r.ToString()))); return Task.CompletedTask; });
    private async void ExportSettings(object sender,RoutedEventArgs e)=>await Run(()=> { if(SavePath("deck-config.json","JSON|*.json") is {} p) File.WriteAllText(p,JsonSerializer.Serialize(Model.Settings,new JsonSerializerOptions { WriteIndented=true })); return Task.CompletedTask; });
    private async void ImportSettings(object sender,RoutedEventArgs e)=>await Run(()=>
    {
        var d=new OpenFileDialog { Filter="Configurações JSON|*.json" }; if(d.ShowDialog(this)!=true)return Task.CompletedTask;
        if(new FileInfo(d.FileName).Length>1024*1024)throw new InvalidDataException("Arquivo muito grande.");
        var s=JsonSerializer.Deserialize<DeckSettings>(File.ReadAllText(d.FileName))??throw new InvalidDataException("JSON inválido."); s.Validate();
        foreach(var a in s.Accounts) a.AutoStart=false;
        Model.Store.Backup(Path.Combine(App.DataRoot,"before-import-"+DateTime.UtcNow.ToString("yyyyMMddHHmmss")+".db"));
        Model.Store.Save(s); Model.Status="Importado. Reinicie o aplicativo para aplicar. Início automático desativado.";
        // Prevent shutdown from overwriting the imported settings.
        CopyImported(s); return Task.CompletedTask;
    });
    private void CopyImported(DeckSettings s)
    {
        var t=Model.Settings; t.CloseToTray=s.CloseToTray; t.MinimizeToTray=s.MinimizeToTray; t.LightTheme=s.LightTheme; t.Profile=s.Profile; t.Layout=s.Layout; t.LogDays=s.LogDays; t.HistoryDays=s.HistoryDays; t.Order=s.Order; t.Split=s.Split; t.RowSplit=s.RowSplit; t.SelectedSlot=s.SelectedSlot; t.AutoOptimize=s.AutoOptimize; t.ScheduledOptimization=s.ScheduledOptimization; t.OptimizationMinutes=s.OptimizationMinutes; t.MemoryLimitEnabled=s.MemoryLimitEnabled; t.MemoryLimitMb=s.MemoryLimitMb; t.LightenHidden=s.LightenHidden; t.UltraInBackground=s.UltraInBackground;
        foreach(var a in Model.Accounts) { var imported=s.Accounts.Single(x=>x.Slot==a.Account.Slot); a.Name=imported.Name; a.SetMuted(imported.Muted); a.Account.AutoStart=false; }
        RefreshSound();
        LoadSettingsFields();
        ScheduleOptimization();
    }
    private async void Backup(object sender,RoutedEventArgs e)=>await Run(()=> { if(SavePath("deck-backup.db","SQLite|*.db") is {} p) Model.Store.Backup(p); return Task.CompletedTask; });
    private void Integrity(object sender,RoutedEventArgs e) { try { Model.Status="Integridade SQLite: "+Model.Store.Integrity(); } catch(Exception ex) { Model.Status="Falha: "+ex.GetType().Name; } }
    private async void ExportDiagnostics(object sender,RoutedEventArgs e)=>await Run(()=>
    { if(SavePath("deck-diagnostico.json","JSON|*.json") is {} p) File.WriteAllText(p,JsonSerializer.Serialize(new { app=typeof(App).Assembly.GetName().Version?.ToString(),runtime=Environment.Version.ToString(),webview=Model.Manager.Environment?.BrowserVersionString,profile=Model.Settings.Profile.ToString(),uptime=Model.Uptime,sample=Model.LastSample,processes=Model.Processes.Select(p=>new {p.Role,p.PrivateMb,p.Cpu,p.Threads,p.Handles}),accounts=Model.Accounts.Select(a=>new { a.Account.Slot,state=a.State.ToString(),a.LastError,a.Reconnects }),integrity=Model.Store.Integrity(),logs=App.Logs.Snapshot() },new JsonSerializerOptions { WriteIndented=true })); return Task.CompletedTask; });
}
