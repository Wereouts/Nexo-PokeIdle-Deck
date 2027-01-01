using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Deck.Core;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    { if (EqualityComparer<T>.Default.Equals(field, value)) return false; field = value; Raise(name); return true; }
    public void Raise([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
}
public enum PerformanceProfile { Normal, Economico, UltraEconomico, AFK }
public enum DeckLayout { Grade, Principal, Abas, Monitoramento, Dashboard, Personalizado, Colunas, Linhas, Cinema }
public enum SessionState { Parada, Inicializando, Carregando, PaginaCarregada, Conectada, Desconectada, Reconectando, Falha, Suspensa }
public sealed class AccountSettings
{
    public int Slot { get; set; }
    public string Name { get; set; } = "";
    public bool Muted { get; set; }
    public bool AutoStart { get; set; }
    public string LastState { get; set; } = "Parada";
    public string ProfileName => $"conta{Slot}";
}
public sealed class DeckSettings
{
    public int Version { get; set; } = 1;
    public PerformanceProfile Profile { get; set; } = PerformanceProfile.Normal;
    public DeckLayout Layout { get; set; }
    public bool CloseToTray { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;
    public bool LightTheme { get; set; }
    public bool ScheduledOptimization { get; set; }
    public int OptimizationMinutes { get; set; } = 5;
    public bool AutoOptimize { get; set; }
    public bool MemoryLimitEnabled { get; set; }
    public int MemoryLimitMb { get; set; } = 2500;
    public bool LightenHidden { get; set; } = true;
    public bool UltraInBackground { get; set; }
    public bool StartWithWindows { get; set; }
    public int LogDays { get; set; } = 14;
    public int HistoryDays { get; set; } = 7;
    public int SelectedSlot { get; set; } = 1;
    public double Split { get; set; } = .5;
    public double RowSplit { get; set; } = .5;
    public int[] Order { get; set; } = [1, 2, 3, 4];
    public AccountSettings[] Accounts { get; set; } = Enumerable.Range(1, 4).Select(i => new AccountSettings { Slot = i, Name = $"Conta {i}" }).ToArray();
    public void Validate()
    {
        if (Version != 1 || Accounts is null || Accounts.Length != 4 || !Accounts.Select(a => a.Slot).Order().SequenceEqual([1,2,3,4])) throw new InvalidDataException("São necessários exatamente quatro slots únicos (1–4).");
        if (!Enum.IsDefined(Profile) || !Enum.IsDefined(Layout) || SelectedSlot is < 1 or > 4) throw new InvalidDataException("Configuração inválida.");
        if (Order is null || !Order.Order().SequenceEqual([1,2,3,4])) throw new InvalidDataException("Ordem de contas inválida.");
        if (!double.IsFinite(Split) || !double.IsFinite(RowSplit) || Split is < .2 or > .8 || RowSplit is < .2 or > .8) throw new InvalidDataException("Proporções inválidas.");
        if (OptimizationMinutes is < 1 or > 1440) throw new InvalidDataException("Escolha um intervalo de 1 a 1440 minutos.");
        if (MemoryLimitMb is < 500 or > 64000) throw new InvalidDataException("Escolha um limite de 500 a 64000 MB.");
        if (LogDays is < 1 or > 90 || HistoryDays is < 1 or > 30) throw new InvalidDataException("Retenção inválida.");
        foreach (var a in Accounts) if (string.IsNullOrWhiteSpace(a.Name) || a.Name.Length > 40) throw new InvalidDataException("Nomes devem ter 1–40 caracteres.");
        Accounts = Accounts.OrderBy(a => a.Slot).ToArray();
    }
}
// What the deck may do to save memory. Nothing here reloads a page or touches the game's timers.
public static class MemoryPolicy
{
    public static readonly TimeSpan LimitCooldown = TimeSpan.FromMinutes(10);
    public static bool Lighten(PerformanceProfile profile, bool lightenHidden, bool onScreen, bool selected) => profile switch
    {
        PerformanceProfile.Normal => lightenHidden && !onScreen,
        PerformanceProfile.Economico => !onScreen || !selected,
        _ => true
    };
    public static bool LimitReached(DeckSettings settings, ResourceSample sample, DateTimeOffset? lastRun) =>
        settings.MemoryLimitEnabled && sample.Complete && sample.PrivateMb > settings.MemoryLimitMb &&
        (lastRun is null || sample.At - lastRun >= LimitCooldown);
}
public record ResourceSample(DateTimeOffset At, double PrivateMb, double WorkingSetMb, double? CpuPercent, int Processes, int Threads, int Handles, bool Complete);
public sealed class RecoveryPolicy
{
    private readonly Queue<DateTimeOffset> attempts = new();
    public TimeSpan? Next(DateTimeOffset now, double jitter)
    {
        while (attempts.TryPeek(out var oldest) && now - oldest >= TimeSpan.FromMinutes(15)) attempts.Dequeue();
        if (attempts.Count >= 5) return null;
        var delay = TimeSpan.FromSeconds(Math.Min(120, 5 * Math.Pow(2, attempts.Count)) + Math.Clamp(jitter, 0, 1) * 3);
        attempts.Enqueue(now); return delay;
    }
    public void Reset() => attempts.Clear();
}
public sealed class ResourceOptimizer
{
    private readonly Queue<double> baseline = new();
    public static TimeSpan Interval(PerformanceProfile profile) => TimeSpan.FromSeconds(profile switch { PerformanceProfile.Normal => 2, PerformanceProfile.Economico => 5, PerformanceProfile.UltraEconomico => 15, _ => 30 });
    public string Observe(ResourceSample sample)
    {
        if (!sample.Complete) return "Medição parcial: comparação mantida.";
        if (baseline.Count < 30) { baseline.Enqueue(sample.PrivateMb); return $"Aprendendo o consumo normal: {baseline.Count} de 30 medições."; }
        return sample.PrivateMb > baseline.Average() * 1.5 ? "Memória acima do normal. Otimize as abertas ou passe para o modo Econômico." : "Consumo dentro do normal.";
    }
    public void Reset() => baseline.Clear();
}
