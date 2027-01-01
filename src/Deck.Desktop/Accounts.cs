using Deck.Desktop.Services;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace Deck.Desktop;

public partial class MainWindow
{
    private void Highlight()
    {
        Inspector.DataContext=Current;
        RefreshSound();
        RefreshPower();
        Fit(Current);
        for(int i=0;i<4;i++)
        {
            var color=Model.Accounts[i]==Current?"Accent":"Outline";
            cards[i].SetResourceReference(PixelFrame.OutlineProperty,color);
            sideButtons[i].SetResourceReference(Button.BorderBrushProperty,color);
            ((Button)AccountTabs.Children[i]).SetResourceReference(Button.BorderBrushProperty,color);
            focusButtons[i].Content=new PixelIcon { Kind=section=="Abas"?"shrink":"expand" };
            focusButtons[i].ToolTip=section=="Abas"?"Sair do foco":"Ampliar esta conta";
        }
        ApplyMemoryPolicy();
    }
    private void BuildAccount(AccountSession s)
    {
        var card=new PixelFrame { Style=(Style)FindResource("Game"),DataContext=s };
        var dock=new DockPanel(); card.Child=dock;
        var top=new DockPanel { Height=38 }; top.SetResourceReference(BackgroundProperty,"Panel");
        DockPanel.SetDock(top,Dock.Top); dock.Children.Add(top);
        Button Tool(string icon,string tip,Func<Task> action)
        {
            var b=new Button { Content=new PixelIcon { Kind=icon },ToolTip=tip,Padding=new Thickness(7,0,7,0),Margin=new Thickness(1,2,1,2),VerticalAlignment=VerticalAlignment.Stretch };
            b.Click+=async(_,_)=>await Run(action);
            DockPanel.SetDock(b,Dock.Right); top.Children.Add(b);return b;
        }
        focusButtons.Add(Tool("expand","Ampliar esta conta",()=>{SelectAccount(s,true);return Task.CompletedTask;}));
        Tool("reload","Reiniciar conta",s.Restart);
        soundButtons[s]=Tool("sound","Silenciar",()=>{ToggleSound(s);return Task.CompletedTask;});
        ultraButtons[s]=Tool("bolt","Modo ULTRA Economia do jogo",()=>ChangeUltra(s));
        ultraButtons[s].Content=PixelIcon.Label("bolt","ULTRA");
        card.ContextMenu=UltraMenu(s);
        s.GameMenuRequested+=()=>Dispatcher.InvokeAsync(()=>{
            if(s.Browser?.IsVisible==true) card.ContextMenu.IsOpen=true;
        });
        var power=Tool("power","Ligar",s.TogglePower);
        var title=new TextBlock { Margin=new Thickness(8,0,2,0),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Cursor=Cursors.Hand };
        title.SetBinding(TextBlock.TextProperty,"Name"); title.SetBinding(ToolTipProperty,"StatusText");
        title.MouseLeftButtonDown+=(_,e)=>SelectAccount(s,e.ClickCount==2);
        top.Children.Add(title);

        // Side list: status light, name, state and memory.
        var dot=new PixelIcon { Kind="dot",Margin=new Thickness(0,0,7,0) };
        var line=new DockPanel(); line.Children.Add(dot);
        var ram=new TextBlock { VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,0,0) };
        ram.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
        ram.SetBinding(TextBlock.TextProperty,"RamLabel"); ram.SetBinding(ToolTipProperty,"Consumption");
        DockPanel.SetDock(ram,Dock.Right); line.Children.Add(ram);
        var caption=new TextBlock { TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center };
        caption.SetBinding(TextBlock.TextProperty,"Name"); line.Children.Add(caption);
        var side=new Button { DataContext=s,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(7,7,7,7),Content=line };
        side.SetBinding(ToolTipProperty,"StatusText"); side.Click+=(_,_)=>SelectAccount(s);
        var rowPower=new Button { Padding=new Thickness(9,0,9,0) };
        rowPower.Click+=async(_,_)=>await Run(s.TogglePower);
        var strip=new DockPanel();
        DockPanel.SetDock(rowPower,Dock.Right);
        strip.Children.Add(rowPower); strip.Children.Add(side);
        sideButtons.Add(side); AccountList.Children.Add(strip);

        s.Surface.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        s.Surface.VerticalContentAlignment=VerticalAlignment.Stretch;
        s.Surface.SizeChanged+=(_,_)=>Fit(s);
        s.Surface.GotKeyboardFocus+=(_,_)=>{if(Current!=s && section is "Grade" or "Personalizado"){Model.Settings.SelectedSlot=s.Account.Slot;Highlight();}};
        void Sync()
        {
            dot.Foreground=s.IsConnected?Brushes.MediumSpringGreen:s.Wanted?Brushes.Orange:Brushes.Gray;
            PaintPower(power,s.Wanted,"");
            PaintPower(rowPower,s.Wanted,"");
            rowPower.ToolTip=power.ToolTip=(s.Wanted?"Desligar ":"Ligar ")+s.Name;
            RefreshPower();
            if(s.Browser!=null)Dispatcher.InvokeAsync(()=>Fit(s));
        }
        s.PropertyChanged+=(_,e)=>{if(e.PropertyName is "State" or "Wanted")Sync();}; Sync();

        // Shown while the account is off, and as the account sheet in "Contas".
        var idle=new StackPanel { Margin=new Thickness(12),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center };
        idle.Children.Add(new PixelIcon { Kind="game",Scale=4,Margin=new Thickness(0,0,0,6) });
        var state=new TextBlock { TextWrapping=TextWrapping.Wrap,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(4) };
        state.SetBinding(TextBlock.TextProperty,"StatusText"); idle.Children.Add(state);
        var open=new Button { MinWidth=180,Style=(Style)FindResource("PurpleButton") };
        open.Click+=async(_,_)=>await Run(async()=>{SelectAccount(s);if(!s.Wanted)await s.StartOrLogin();});
        idle.Children.Add(open);
        void UpdateOpen()=>open.Content=PixelIcon.Label(s.Wanted?"game":"power",s.Wanted?$"Abrir {s.Name}":$"Ligar {s.Name}");
        UpdateOpen();
        s.PropertyChanged+=(_,e)=>{if(e.PropertyName is "Wanted" or "Name")UpdateOpen();};
        var info=new StackPanel { Margin=new Thickness(0,6,0,0) };
        healthPanels.Add(info); idle.Children.Add(info);
        foreach(var (path,format) in new[]{("Uptime","Conectada há {0}"),("RamLabel","Memória: {0}"),("Reconnects","Reconexões: {0}"),("LastError","Último erro: {0}")})
        {
            var t=new TextBlock { TextWrapping=TextWrapping.Wrap,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,2,0,0) };
            t.SetBinding(TextBlock.TextProperty,new Binding(path) { StringFormat=format,Mode=BindingMode.OneWay }); info.Children.Add(t);
        }
        AddButton(info,"Ver histórico",()=>{ShowHistory(s);return Task.CompletedTask;});
        var body=new Grid(); body.Children.Add(new ScrollViewer { Content=idle,VerticalScrollBarVisibility=ScrollBarVisibility.Auto }); body.Children.Add(s.Surface); dock.Children.Add(body); cards.Add(card);

        var tab=new Button { Content=$"{s.Account.Slot} · {s.Name}",MaxWidth=150 }; tab.Click+=(_,_)=> { Model.Settings.SelectedSlot=s.Account.Slot; ApplyLayout(); Model.Save(); }; AccountTabs.Children.Add(tab);
        var row=new WrapPanel(); var name=new TextBox { Text=s.Name,Width=190,MaxLength=40,ToolTip=$"Nome da conta {s.Account.Slot}" }; names.Add(name); row.Children.Add(name);
        var auto=new CheckBox { Content="Ligar ao abrir o Nexo",IsChecked=s.Account.AutoStart,Margin=new Thickness(8,0,0,0),VerticalAlignment=VerticalAlignment.Center }; autoStarts.Add(auto); row.Children.Add(auto);
        AccountSettingsPanel.Children.Add(row);
    }
    private sealed record HistoryRow(string At,string State,string Detail);
    private void ShowHistory(AccountSession s)
    {
        var rows=Model.Store.RecentEvents(s.Account.Slot).Split(Environment.NewLine,StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Split(" | ",4)).Where(p=>p.Length==4)
            .Select(p=>new HistoryRow(DateTimeOffset.TryParse(p[0],out var at)?at.LocalDateTime.ToString("dd/MM HH:mm:ss"):p[0],p[2],p[3])).ToArray();
        FrameworkElementFactory Text(string path,string color,double width=double.NaN)
        {
            var t=new FrameworkElementFactory(typeof(TextBlock)); t.SetBinding(TextBlock.TextProperty,new Binding(path)); t.SetResourceReference(TextBlock.ForegroundProperty,color);
            t.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap); t.SetValue(WidthProperty,width); return t;
        }
        var line=new FrameworkElementFactory(typeof(DockPanel));
        line.AppendChild(Text("At","Muted",160)); line.AppendChild(Text("State","Accent",150)); line.AppendChild(Text("Detail","Fg"));
        UIElement content=rows.Length==0?new TextBlock { Text="Nada registrado ainda.",Margin=new Thickness(8) }:new ListBox { ItemsSource=rows,ItemTemplate=new DataTemplate { VisualTree=line } };
        var dialog=new Window { Owner=this,Title="Histórico • "+s.Name,Width=760,Height=540,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,
            Content=new PixelFrame { Style=(Style)FindResource("Chip"),Margin=new Thickness(8),Padding=new Thickness(0),Child=content } };
        dialog.KeyDown+=(_,e)=>{if(e.Key==Key.Escape)dialog.Close();};
        dialog.ShowDialog();
    }
}
