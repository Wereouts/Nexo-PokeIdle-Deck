using Deck.Core;
using Deck.Desktop.Services;
using Microsoft.Win32;
using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Diagnostics;

namespace Deck.Desktop;
public partial class MainWindow
{
    int extPage;
    AccountSession ExtTarget=>Model.Accounts[ExtAccount.SelectedIndex];
    DeckSettings PortableSettings()
    {
        var copy=JsonSerializer.Deserialize<DeckSettings>(JsonSerializer.Serialize(Model.Settings))!;
        copy.ExtensionFolder="";
        foreach(var a in copy.Accounts) a.Extensions=[];
        return copy;
    }
    void OpenExtensions()
    {
        ExtAccount.ItemsSource=Model.Accounts.Select(a=>$"{a.Account.Slot}  ·  {a.Name}").ToList();
        ExtAccount.SelectedIndex=Current.Account.Slot-1;
        SwitchPage(0);
    }
    void ExtSelected(object sender,SelectionChangedEventArgs e) { if(ExtAccount.SelectedIndex>=0) RefreshCards(); }
    void ExtTab(object sender,RoutedEventArgs e)=>SwitchPage(int.Parse((string)((Button)sender).Tag));
    void SwitchPage(int page) { extPage=page; ExtQuery.Clear(); RefreshCards(); }
    void ExtFilter(object sender,TextChangedEventArgs e) { if(ExtCards!=null && extPage!=2) RefreshCards(); }
    void ExtKey(object sender,KeyEventArgs e) { if(e.Key==Key.Enter) ExtSearch(sender,e); }
    void ExtSearch(object sender,RoutedEventArgs e)
    {
        if(extPage==2) SearchStore();
        else RefreshCards();
    }
    void SearchStore()=>_ = Run(()=>{
        var q=ExtQuery.Text.Trim();
        var url=Uri.TryCreate(q,UriKind.Absolute,out var u) && u.Scheme=="https" && u.Host=="chromewebstore.google.com"
            ? u.AbsoluteUri : "https://chromewebstore.google.com/search/"+Uri.EscapeDataString(q==""?"pokeidle":q);
        Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
        return Task.CompletedTask;
    });
    async void ChooseExtension(object sender,RoutedEventArgs e)
    {
        var dialog=new OpenFolderDialog{Title="Selecione a pasta que contém manifest.json"};
        if(dialog.ShowDialog(this)==true) await Modify(dialog.FolderName,true,true);
    }
    async Task Modify(string path,bool? enabled,bool add=false)
    {
        var target=ExtTarget;
        ExtensionsPanel.IsEnabled=false;
        try
        {
            if(enabled==true)
            {
                if(add && target.Account.Extensions.Any(x=>StringComparer.OrdinalIgnoreCase.Equals(path,x.Folder)))
                    throw new InvalidDataException("Esta extensão já está na conta.");
                var info=ExtensionPolicy.ValidateFolder(path);
                if(MessageBox.Show(this,$"{info}\n\n{path}\n\nPode ler e alterar o jogo e o login. A verificação do manifesto não garante segurança.\n\nO login automático ficará pausado. Ativar em {target.Name}?","Confirmar extensão",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            }
            await target.ChangeExtension(path,enabled);
            Model.Save();
            if(add) SwitchPage(0);
        }
        catch(Exception ex) { MessageBox.Show(this,ex.Message,"Não foi possível aplicar a extensão"); }
        finally { ExtensionsPanel.IsEnabled=true; RefreshCards(); }
    }
    static IEnumerable<string> InstalledFolders()
    {
        foreach(var browser in new[]{@"Google\Chrome\User Data",@"Microsoft\Edge\User Data"})
        {
            var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),browser);
            foreach(var profile in Children(root).Where(x=>Path.GetFileName(x)=="Default" || Path.GetFileName(x).StartsWith("Profile ")))
            foreach(var id in Children(Path.Combine(profile,"Extensions")))
            foreach(var folder in Children(id))
            {
                try { ExtensionPolicy.ValidateFolder(folder); } catch { continue; }
                yield return folder;
            }
        }
        static string[] Children(string path)
        {
            try { return Directory.GetDirectories(path); }
            catch(IOException) { return []; }
            catch(UnauthorizedAccessException) { return []; }
        }
    }
    TextBlock LabelExt(string text,int size=13,string color="Muted")=>new(){
        Text=text,FontSize=size,Foreground=(Brush)FindResource(color),TextWrapping=TextWrapping.Wrap,
        Margin=new Thickness(3,3,3,6),FontWeight=size>=16?FontWeights.SemiBold:FontWeights.Normal};
    StackPanel AddCard()
    {
        var panel=new StackPanel();
        ExtCards.Children.Add(new Border{Style=(Style)FindResource("Card"),Width=280,Child=panel});
        return panel;
    }
    static void ExtAction(Panel panel,string label,Action action)
    {
        var button=new Button{Content=label};
        button.Click+=(_,_)=>action();
        panel.Children.Add(button);
    }
    int render;
    async void RefreshCards()
    {
        if(ExtAccount.SelectedIndex<0)return;
        int version=++render;
        var target=ExtTarget;
        var list=target.Account.Extensions;
        MyExt.Content=$"Nesta conta   ·   {list.Count}";
        int index=0;
        foreach(var b in new[]{MyExt,LibraryExt,StoreExt}) b.SetResourceReference(Button.BorderBrushProperty,index++==extPage?"Accent":"Line");
        ExtCards.Children.Clear();
        ExtTitle.Text=extPage switch{0=>target.Name,1=>"Biblioteca do PC",_=>"Lojas"};
        ExtHint.Text=extPage switch{
            0=>$"{list.Count(x=>x.Enabled)} de {list.Count} selecionadas. "+(target.Browser==null?"Aplicadas ao ligar a conta.":"Alterações recarregam esta conta. "+target.ExtensionStatus),
            1=>"Extensões das outras contas e pastas compatíveis do Chrome e Edge. Busque pelo nome.",
            _=>"Digite um nome ou cole um link da Chrome Web Store. A busca abre no navegador padrão."};
        if(extPage==2)
        {
            var store=AddCard();
            store.Children.Add(LabelExt("Chrome Web Store",17,"Fg"));
            store.Children.Add(LabelExt("Procure por PokeIdle e instale no Chrome. Depois, abra a biblioteca para selecionar a extensão compatível."));
            ExtAction(store,"Abrir loja ↗",SearchStore);
            ExtAction(store,"Ver biblioteca",()=>SwitchPage(1));
            var local=AddCard();
            local.Children.Add(LabelExt("Instalação local",17,"Fg"));
            local.Children.Add(LabelExt("Use uma pasta extraída com manifest.json V3 e scripts exclusivos para pokeidle.io. Permissões extras e scripts de usuário não são aceitos. Mantenha a pasta no PC."));
            ExtAction(local,"Selecionar pasta",()=>ChooseExtension(this,new RoutedEventArgs()));
            return;
        }
        var items=list.ToList();
        if(extPage==1)
        {
            ExtCards.Children.Add(LabelExt("Procurando extensões compatíveis…"));
            var paths=await Task.Run(()=>InstalledFolders().ToArray());
            if(version!=render)return;
            ExtCards.Children.Clear();
            items=Model.Accounts.SelectMany(a=>a.Account.Extensions.Select(x=>x.Folder)).Concat(paths)
                .Distinct(StringComparer.OrdinalIgnoreCase).Where(p=>!list.Any(x=>StringComparer.OrdinalIgnoreCase.Equals(p,x.Folder)))
                .Select(p=>new DeckExtension(p,false)).ToList();
        }
        foreach(var item in items)
        {
            var path=item.Folder;
            string name=Path.GetFileName(path),v="",desc="Script para pokeidle.io";
            bool valid=true;
            try
            {
                ExtensionPolicy.ValidateFolder(path);
                using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(path,"manifest.json")));
                var root=doc.RootElement;
                name=root.GetProperty("name").GetString()??name;
                v="v"+root.GetProperty("version").GetString();
                if(root.TryGetProperty("description",out var d))desc=d.GetString()??desc;
            }
            catch(Exception ex){valid=false;desc=ex.Message;}
            if(!name.Contains(ExtQuery.Text.Trim(),StringComparison.OrdinalIgnoreCase))continue;
            var card=AddCard();
            card.Children.Add(LabelExt(extPage==1?"＋  DISPONÍVEL":!valid?"⚠  REVISAR":item.Enabled?"●  ATIVADA":"○  DESATIVADA",11,item.Enabled || extPage==1?"Accent":"Muted"));
            card.Children.Add(LabelExt(name,17,"Fg"));
            card.Children.Add(LabelExt(v+"   ·   pokeidle.io"));
            var body=LabelExt(desc);body.MaxHeight=58;body.TextTrimming=TextTrimming.CharacterEllipsis;
            card.Children.Add(body);
            var actions=new WrapPanel();card.Children.Add(actions);
            if(extPage==1) ExtAction(actions,"＋ Adicionar",async()=>await Modify(path,true,true));
            else {
                ExtAction(actions,item.Enabled?"Desativar":"Ativar",async()=>await Modify(path,!item.Enabled));
                ExtAction(actions,"Remover",async()=>{if(MessageBox.Show(this,$"Remover {name} de {target.Name}? A pasta será mantida.","Extensões",MessageBoxButton.YesNo)==MessageBoxResult.Yes)await Modify(path,null);});
            }
            ExtAction(actions,"Detalhes",()=>MessageBox.Show(this,$"{name}  {v}\n{desc}\n\n{path}\n\nAcesso às páginas de pokeidle.io, incluindo o login.", "Extensão"));
        }
        if(ExtCards.Children.Count==0)
        {
            var empty=AddCard();
            empty.Children.Add(LabelExt(ExtQuery.Text.Length>0?"Nenhum resultado":extPage==0?"Adicione sua primeira extensão":"Nenhuma nova extensão compatível",16,"Fg"));
            empty.Children.Add(LabelExt("Selecione uma pasta com manifest.json ou procure uma extensão para PokeIdle."));
            if(extPage==0)ExtAction(empty,"Escolher na biblioteca",()=>SwitchPage(1));
            ExtAction(empty,"Pesquisar na loja",()=>SwitchPage(2));
        }
    }
}
