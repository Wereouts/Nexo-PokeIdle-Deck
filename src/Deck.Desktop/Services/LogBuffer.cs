using System.Collections.Concurrent;
using Serilog.Core;
using Serilog.Events;
namespace Deck.Desktop.Services;
public record LogRow(DateTimeOffset At,string Level,string Slot,string Message)
{
    public string Time=>At.ToLocalTime().ToString("HH:mm:ss");
    public string Account=>Slot is "1" or "2" or "3" or "4"?"Conta "+Slot:"Deck";
    public string Label=>Level switch {"INFORMATION"=>"INFO","WARNING"=>"AVISO","ERROR"=>"ERRO","CRITICAL"=>"GRAVE",_=>Level};
    public override string ToString() => $"{At:HH:mm:ss}  {Level,-11}  conta {Slot}  {Message}"; }
public sealed class LogBuffer : ILogEventSink
{
    private readonly ConcurrentQueue<LogRow> rows=new();
    public void Emit(LogEvent e)
    {
        rows.Enqueue(new(e.Timestamp,e.Level==LogEventLevel.Fatal?"CRITICAL":e.Level.ToString().ToUpperInvariant(),e.Properties.TryGetValue("Slot",out var slot)?slot.ToString():"—",e.RenderMessage()));
        while(rows.Count>1000) rows.TryDequeue(out _);
    }
    public LogRow[] Snapshot() => rows.ToArray();
    public void Clear() => rows.Clear();
}
