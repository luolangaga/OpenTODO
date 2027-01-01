using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data.Common;
using System.Text.Json;
using OpenTodo;

namespace Service;

public abstract class Store : DbContext
{
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Account>().ToTable("accounts").HasKey(x => x.name);
        model.Entity<Ticket>().ToTable("tickets").HasKey(x => x.hash);
        model.Entity<Document>().ToTable("books").HasKey(x => x.id);
        model.Entity<Access>().ToTable("shares").HasKey(x => new { x.book, x.name });
        model.Entity<Setting>().ToTable("settings").HasKey(x => x.id);
        model.Entity<Log>().ToTable("audit").HasKey(x => x.id);
    }
    public async Task Init(CancellationToken ct)
    {
        using var reader = new StreamReader(typeof(Store).Assembly.GetManifestResourceStream("schema.sql")!); await Database.ExecuteSqlRawAsync((await reader.ReadToEndAsync(ct)).Replace("{", "{{").Replace("}", "}}"), ct);
    }
    public Task<int> Exec(CancellationToken ct, string sql, params object[] args) =>
        Database.ExecuteSqlRawAsync(sql, args, ct);
    // Parameterized reads avoid runtime LINQ compilation under NativeAOT.
    public async Task<List<string[]>> Rows(CancellationToken ct, string sql, params object[] values)
    {
        var connection = Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open) await Database.OpenConnectionAsync(ct);
        await using var cmd = connection.CreateCommand();
        cmd.Transaction = Database.CurrentTransaction?.GetDbTransaction();
        cmd.CommandText = sql;
        for (int i = 0; i < values.Length; i++)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = "@p" + i;
            p.Value = values[i];
            cmd.Parameters.Add(p);
        }
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        List<string[]> result = [];
        while (await reader.ReadAsync(ct))
        {
            var row = new string[reader.FieldCount];
            for (int i = 0; i < row.Length; i++) row[i] = reader.GetValue(i).ToString()!;
            result.Add(row);
        }
        return result;
    }
    public async Task<Policy> Rules(CancellationToken ct) =>
        JsonSerializer.Deserialize((await Rows(ct, "SELECT data FROM settings WHERE id=1"))[0][0], Json.Default.Policy)!;
    public async Task Audit(string actor, string action, CancellationToken ct)
    {
        Add(new Log { id = Clock.Id(), stamp = Clock.Next(), entry = $"{DateTimeOffset.UtcNow:u}  {actor}  {action}" });
        await SaveChangesAsync(ct);
    }
}

public sealed class LiteStore(string connection) : Store
{
    public LiteStore() : this("Data Source=opentodo.db") { }
    protected override void OnConfiguring(DbContextOptionsBuilder b) => b.UseSqlite(connection).UseModel(CompiledLiteStore.LiteStoreModel.Instance);
}
public sealed class PgStore(string connection) : Store
{
    public PgStore() : this("Host=localhost;Database=opentodo") { }
    protected override void OnConfiguring(DbContextOptionsBuilder b) => b.UseNpgsql(connection).UseModel(CompiledPgStore.PgStoreModel.Instance);
}
public sealed class Account
{
    public string name { get; set; } = "";
    public string uid { get; set; } = "";
    public string password { get; set; } = "";
    public int admin { get; set; }
    public int disabled { get; set; }
}
public sealed class Ticket
{
    public string hash { get; set; } = "";
    public string name { get; set; } = "";
    public long expires { get; set; }
}
public sealed class Document
{
    public string id { get; set; } = "";
    public string owner { get; set; } = "";
    public string data { get; set; } = "";
    public int revision { get; set; }
}
public sealed class Access
{
    public string book { get; set; } = "";
    public string name { get; set; } = "";
}
public sealed class Setting
{
    public int id { get; set; }
    public string data { get; set; } = "";
}
public sealed class Log
{
    public string id { get; set; } = "";
    public long stamp { get; set; }
    public string entry { get; set; } = "";
}
