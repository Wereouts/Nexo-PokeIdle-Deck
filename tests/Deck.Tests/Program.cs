using Deck.Core;
using System.Text.Json;
var results=new List<object>(); var failures=0;
void Test(string name,Action body) { try { body(); results.Add(new {name,status="PASS"}); Console.WriteLine("PASS "+name); } catch(Exception e) { failures++; results.Add(new {name,status="FAIL",error=e.Message}); Console.WriteLine("FAIL "+name+": "+e.Message); } }
void Assert(bool test) { if(!test)throw new Exception("Assertion failed"); }
void Reject(Action body) { try { body(); } catch(InvalidDataException) {return;} throw new Exception("Expected rejection"); }
var root=Path.Combine(Path.GetTempPath(),"DeckTests-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
Test("Exatamente quatro slots / rejeitar quinto",()=> { var s=new DeckSettings(); s.Validate(); s.Accounts=[..s.Accounts,new(){Slot=5,Name="Inválida"}]; Reject(s.Validate); });
Test("Rejeitar slots duplicados e layouts inválidos",()=> { var s=new DeckSettings(); s.Accounts[3].Slot=1; Reject(s.Validate); s=new(); s.Split=double.NaN; Reject(s.Validate); s=new(); s.Order=[1,2,2,4]; Reject(s.Validate); });
Test("Backoff crescente, jitter limitado e circuito aberto",()=> { var p=new RecoveryPolicy(); var now=DateTimeOffset.UtcNow; var a=Enumerable.Range(0,5).Select(_=>p.Next(now,0)!.Value.TotalSeconds).ToArray(); Assert(a.SequenceEqual(new double[]{5,10,20,40,80})); Assert(p.Next(now,1)==null); Assert(p.Next(now.AddMinutes(16),0)==TimeSpan.FromSeconds(5)); });
Test("Perfis só alteram intervalos auxiliares",()=> { Assert(ResourceOptimizer.Interval(PerformanceProfile.Normal)==TimeSpan.FromSeconds(2)); Assert(ResourceOptimizer.Interval(PerformanceProfile.AFK)==TimeSpan.FromSeconds(30)); });
Test("Optimizer ignora amostras parciais e compara linha de base",()=> { var o=new ResourceOptimizer(); var s=new ResourceSample(DateTimeOffset.UtcNow,100,120,null,1,1,1,true); for(int i=0;i<30;i++)o.Observe(s); Assert(o.Observe(s with{PrivateMb=200}).StartsWith("Memória acima")); Assert(o.Observe(s with{Complete=false}).Contains("parcial")); });
Test("Economia de memória segue perfil, visibilidade e seleção",()=> {
    Assert(!MemoryPolicy.Lighten(PerformanceProfile.Normal,true,true,false)); Assert(MemoryPolicy.Lighten(PerformanceProfile.Normal,true,false,true)); Assert(!MemoryPolicy.Lighten(PerformanceProfile.Normal,false,false,true));
    Assert(!MemoryPolicy.Lighten(PerformanceProfile.Economico,false,true,true)); Assert(MemoryPolicy.Lighten(PerformanceProfile.Economico,false,true,false)); Assert(MemoryPolicy.Lighten(PerformanceProfile.UltraEconomico,false,true,true)); });
Test("Limite de memória respeita opção, amostra completa e intervalo mínimo",()=> {
    var s=new DeckSettings{MemoryLimitMb=1000}; var x=new ResourceSample(DateTimeOffset.UtcNow,1500,1,null,1,1,1,true);
    Assert(!MemoryPolicy.LimitReached(s,x,null)); s.MemoryLimitEnabled=true; Assert(MemoryPolicy.LimitReached(s,x,null));
    Assert(!MemoryPolicy.LimitReached(s,x with{PrivateMb=900},null)); Assert(!MemoryPolicy.LimitReached(s,x with{Complete=false},null));
    Assert(!MemoryPolicy.LimitReached(s,x,x.At.AddMinutes(-3))); Assert(MemoryPolicy.LimitReached(s,x,x.At.AddMinutes(-10)));
    s.MemoryLimitMb=10; Reject(s.Validate); });
Test("Configuração antiga recebe os novos padrões",()=> { var s=JsonSerializer.Deserialize<DeckSettings>("{\"Version\":1}")!; s.Validate(); Assert(s.LightenHidden && !s.MemoryLimitEnabled && !s.UltraInBackground); });
Test("SQLite: migração, configurações, eventos, amostras, backup",()=>
{
    var path=Path.Combine(root,"deck.db"); using(var store=new Store(path)) { var s=new DeckSettings(); s.Accounts[0].Name="Conta teste"; store.Save(s); store.Event(1,"Conectada","Handshake"); store.Sample(new(DateTimeOffset.UtcNow,123,160,2,5,20,100,true)); Assert(store.History(TimeSpan.FromHours(1)).Single().PrivateMb==123); Assert(store.RecentEvents(1).Contains("Handshake")); Assert(store.Integrity()=="ok"); store.Backup(Path.Combine(root,"backup.db")); }
    using var reopened=new Store(path); Assert(reopened.Load().Accounts[0].Name=="Conta teste"); using var backup=new Store(Path.Combine(root,"backup.db")); Assert(backup.Load().Accounts[0].Name=="Conta teste");
});
Test("SQLite: retenção e pontos do gráfico limitados",()=> { using var s=new Store(Path.Combine(root,"history.db")); for(int i=0;i<1500;i++)s.Sample(new(DateTimeOffset.UtcNow.AddSeconds(-i*400),100,120,1,1,1,1,true)); s.Sample(new(DateTimeOffset.UtcNow.AddDays(-10),1,1,1,1,1,1,true)); s.Prune(7); Assert(s.History(TimeSpan.FromDays(7)).Count<=722); Assert(s.History(TimeSpan.FromDays(30)).All(x=>x.At>DateTimeOffset.UtcNow.AddDays(-7))); });
Test("SQLite: corrupção preservada em quarentena",()=> { var path=Path.Combine(root,"broken.db"); File.WriteAllText(path,"not a sqlite database"); using var s=new Store(path); Assert(s.RecoveryNotice!=null); Assert(Directory.GetFiles(root,"broken.db.corrupt-*").Length==1); Assert(s.Integrity()=="ok"); });
Test("Export/import preserva configurações válidas",()=> { var s=new DeckSettings{Profile=PerformanceProfile.AFK,Layout=DeckLayout.Principal}; var copy=JsonSerializer.Deserialize<DeckSettings>(JsonSerializer.Serialize(s))!; copy.Validate(); Assert(copy.Profile==PerformanceProfile.AFK); });
Directory.CreateDirectory("artifacts"); File.WriteAllText("artifacts/unit-tests.json",JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"{results.Count-failures}/{results.Count} passaram. Dados temporários: {root}"); return failures==0?0:1;
