using Deck.Core;
using Deck.Desktop.Services;
using Serilog;
using System.Security.Cryptography;
using System.Text;

namespace Deck.Desktop;
public partial class App : Application
{
    private Mutex? mutex;
    private Store? store;
    public static string DataRoot { get; private set; }="";
    public static LogBuffer Logs { get; }=new();
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            var test=e.Args.Contains("--self-test"); var benchmark=e.Args.Contains("--benchmark-local");
            DataRoot=test?Path.Combine(AppContext.BaseDirectory,"selftest-data"+SelfTest.Suffix):benchmark?Path.Combine(AppContext.BaseDirectory,"benchmark-data"):File.Exists(Path.Combine(AppContext.BaseDirectory,"portable.flag"))?Path.Combine(AppContext.BaseDirectory,"data"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PokeIdleDeck");
            if(!test && !benchmark && e.Args.Contains("--perfis-originais"))
            {
                var original=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","portable","data"));
                if(!Directory.Exists(Path.Combine(original,"WebView2","EBWebView","WV2Profile_conta1")))
                    throw new InvalidOperationException("Não encontrei os perfis originais em portable/data.");
                DataRoot=original;
            }
            Directory.CreateDirectory(DataRoot);
            var key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(DataRoot).ToUpperInvariant())))[..16];
            mutex=new Mutex(true,"Local\\PokeIdleDeck-"+key,out var created);
            if(!created) { MessageBox.Show("Já existe um deck aberto para estes dados. Verifique a bandeja.","PokeIdle Deck"); Shutdown(); return; }
            store=new Store(Path.Combine(DataRoot,"deck.db")); var settings=store.Load();
            Log.Logger=new LoggerConfiguration().MinimumLevel.Debug().WriteTo.Sink(Logs).WriteTo.File(Path.Combine(DataRoot,"logs","deck-.log"),rollingInterval:RollingInterval.Day,fileSizeLimitBytes:5*1024*1024,rollOnFileSizeLimit:true,retainedFileCountLimit:settings.LogDays*4,retainedFileTimeLimit:TimeSpan.FromDays(settings.LogDays),outputTemplate:"{Timestamp:O} [{Level:u3}] conta={Slot} {Message:lj}{NewLine}").CreateLogger();
            Log.Information("Inicialização do deck v{Version}",typeof(App).Assembly.GetName().Version?.ToString(3));
            DispatcherUnhandledException+=(_,args) => { Log.Fatal("Erro não tratado: {Type}",args.Exception.GetType().Name); };
            var window=new MainWindow(settings,store,test,benchmark); MainWindow=window; window.Show();
            if(store.RecoveryNotice is {} notice) MessageBox.Show(window,notice,"Recuperação SQLite");
        }
        catch(Exception ex) { MessageBox.Show($"Não foi possível iniciar: {ex.GetType().Name}\n{ex.Message}","PokeIdle Deck"); Shutdown(1); }
    }
    protected override void OnExit(ExitEventArgs e)
    { store?.Dispose(); Log.CloseAndFlush(); mutex?.Dispose(); base.OnExit(e); }
}
