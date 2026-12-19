using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Deck.Core;

public sealed class Store : IDisposable
{
    private readonly SqliteConnection connection;
    private readonly object gate = new();
    public string DatabasePath { get; }
    public string? RecoveryNotice { get; private set; }
    public Store(string path)
    {
        DatabasePath = path; Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        try { connection.Open(); if (Scalar("PRAGMA quick_check") != "ok") throw new SqliteException("Integrity", 11); }
        catch (SqliteException e) when (e.SqliteErrorCode is 11 or 26)
        {
            connection.Close();
            var quarantine = path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
            File.Move(path, quarantine);
            foreach (var suffix in new[] { "-wal", "-shm" }) if (File.Exists(path + suffix)) File.Move(path + suffix, quarantine + suffix);
            RecoveryNotice = "Banco inválido preservado em quarentena. Configurações reiniciadas; perfis do navegador preservados.";
            connection.Open();
        }
        var version = int.Parse(Scalar("PRAGMA user_version"));
        if (version > 1) throw new InvalidDataException("Banco criado por uma versão mais recente.");
        Execute("PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=5000;");
        if (version == 0) Execute("BEGIN; CREATE TABLE settings (id INTEGER PRIMARY KEY CHECK(id=1), json TEXT NOT NULL); CREATE TABLE events (id INTEGER PRIMARY KEY, at TEXT NOT NULL, slot INTEGER, state TEXT NOT NULL, detail TEXT NOT NULL); CREATE TABLE samples (at TEXT PRIMARY KEY, private REAL, working REAL, cpu REAL, processes INTEGER, threads INTEGER, handles INTEGER, complete INTEGER); CREATE INDEX events_at ON events(at); PRAGMA user_version=1; COMMIT;");
    }
    private string Scalar(string sql) { using var c = connection.CreateCommand(); c.CommandText = sql; return Convert.ToString(c.ExecuteScalar()) ?? ""; }
    private void Execute(string sql) { using var c = connection.CreateCommand(); c.CommandText = sql; c.ExecuteNonQuery(); }
    public DeckSettings Load()
    {
        lock (gate) { var json = Scalar("SELECT json FROM settings WHERE id=1"); if (json == "") return new(); var s = JsonSerializer.Deserialize<DeckSettings>(json) ?? throw new InvalidDataException("Configuração vazia."); s.Validate(); return s; }
    }
    public void Save(DeckSettings settings)
    {
        settings.Validate(); lock (gate) { using var c = connection.CreateCommand(); c.CommandText = "INSERT INTO settings VALUES(1,$json) ON CONFLICT(id) DO UPDATE SET json=$json"; c.Parameters.AddWithValue("$json", JsonSerializer.Serialize(settings)); c.ExecuteNonQuery(); }
    }
    public void Event(int? slot, string state, string detail)
    {
        lock (gate) { using var c = connection.CreateCommand(); c.CommandText = "INSERT INTO events(at,slot,state,detail) VALUES($at,$slot,$state,$detail)"; c.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O")); c.Parameters.AddWithValue("$slot", (object?)slot ?? DBNull.Value); c.Parameters.AddWithValue("$state", state); c.Parameters.AddWithValue("$detail", detail); c.ExecuteNonQuery(); }
    }
    public void Sample(ResourceSample s)
    {
        lock (gate) { using var c = connection.CreateCommand(); c.CommandText = "INSERT OR REPLACE INTO samples VALUES($at,$p,$w,$c,$n,$t,$h,$ok)"; c.Parameters.AddWithValue("$at", s.At.ToString("O")); c.Parameters.AddWithValue("$p", s.PrivateMb); c.Parameters.AddWithValue("$w", s.WorkingSetMb); c.Parameters.AddWithValue("$c", (object?)s.CpuPercent ?? DBNull.Value); c.Parameters.AddWithValue("$n", s.Processes); c.Parameters.AddWithValue("$t", s.Threads); c.Parameters.AddWithValue("$h", s.Handles); c.Parameters.AddWithValue("$ok", s.Complete); c.ExecuteNonQuery(); }
    }
    public List<ResourceSample> History(TimeSpan period)
    {
        lock (gate)
        {
            using var c = connection.CreateCommand();
            // Bound chart output to roughly 720 buckets, independent of retention length.
            c.CommandText = "SELECT min(at),avg(private),avg(working),avg(cpu),max(processes),max(threads),max(handles),min(complete) FROM samples WHERE at >= $from GROUP BY CAST(unixepoch(at)/$bucket AS INTEGER) ORDER BY min(at)";
            c.Parameters.AddWithValue("$from", (DateTimeOffset.UtcNow - period).ToString("O")); c.Parameters.AddWithValue("$bucket", Math.Max(1, (int)period.TotalSeconds / 720));
            using var r = c.ExecuteReader(); var items = new List<ResourceSample>();
            while (r.Read()) items.Add(new(DateTimeOffset.Parse(r.GetString(0)),r.GetDouble(1),r.GetDouble(2),r.IsDBNull(3)?null:r.GetDouble(3),r.GetInt32(4),r.GetInt32(5),r.GetInt32(6),r.GetBoolean(7))); return items;
        }
    }
    public string RecentEvents(int? slot = null)
    {
        lock(gate) { using var c = connection.CreateCommand(); c.CommandText = "SELECT at,slot,state,detail FROM events WHERE ($slot IS NULL OR slot=$slot) ORDER BY id DESC LIMIT 200"; c.Parameters.AddWithValue("$slot", (object?)slot ?? DBNull.Value); using var r = c.ExecuteReader(); var lines = new List<string>(); while(r.Read()) lines.Add($"{r.GetString(0)} | conta {(r.IsDBNull(1)?"—":r.GetInt32(1))} | {r.GetString(2)} | {r.GetString(3)}"); return string.Join(Environment.NewLine,lines); }
    }
    public void Prune(int days) { lock(gate) { using var c=connection.CreateCommand(); c.CommandText="DELETE FROM samples WHERE at < $at; DELETE FROM events WHERE at < $at"; c.Parameters.AddWithValue("$at",DateTimeOffset.UtcNow.AddDays(-days).ToString("O")); c.ExecuteNonQuery(); } }
    public void Backup(string destination) { lock(gate) { using var target=new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=destination, Pooling=false }.ToString()); target.Open(); connection.BackupDatabase(target); } }
    public string Integrity() { lock(gate) return Scalar("PRAGMA quick_check"); }
    public void Dispose() { lock(gate) connection.Dispose(); }
}
