using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenTodo;

public sealed record Enclosure(string Id, string Name, byte[] Content);
public sealed record Step(string Id, string Text, bool Done = false);

public sealed record Todo(string Id, string Title, long Created, long Changed,
    bool Star = false, bool Done = false, DateOnly? Day = null, DateOnly? Due = null,
    string Notes = "", Step[]? Steps = null, DateTimeOffset? Reminder = null,
    string Repeat = "", string Assigned = "", string Source = "", bool Deleted = false, bool Moved = false, Enclosure[]? Files = null)
{
    public Todo Edit() => this with { Changed = Clock.Next(Changed) };
    public Todo? Next(DateOnly today)
    {
        if (Repeat == "" || Done) return null;
        var date = Due ?? today;
        do
        {
            date = Repeat switch
            {
                "daily" => date.AddDays(1),
                "weekly" => date.AddDays(7),
                "monthly" => date.AddMonths(1),
                "yearly" => date.AddYears(1),
                "weekdays" => date.AddDays(date.DayOfWeek switch
                {
                    DayOfWeek.Friday => 3,
                    DayOfWeek.Saturday => 2,
                    _ => 1
                }),
                _ => default
            };
            if (date == default) return null;
        } while (date <= today);
        var stamp = Clock.Next();
        return this with
        {
            Id = Clock.Key(Id + "/" + date.ToString("O")),
            Changed = stamp,
            Created = stamp,
            Due = date,
            Day = null,
            Steps = Steps?.Select(s => s with { Done = false }).ToArray(),
            Reminder = Reminder?.AddDays(date.DayNumber - (Due ?? today).DayNumber)
        };
    }
}
public static class Clock
{
    public static long Next(long after = 0) => Math.Max(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), after + 1);
    public static string Id() => Guid.NewGuid().ToString("N");
    public static string Key(string s) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(s)))[..32];
}
public sealed record Book(string Id, string Name, long Changed, Todo[] Items, string Group = "", bool Deleted = false)
{
    public Book Put(Todo t) => this with { Items = [t, .. Items.Where(i => i.Id != t.Id)] };
    public Book Toggle(Todo t, DateOnly today)
    {
        var b = Put(t.Edit() with { Done = !t.Done });
        return t.Next(today) is { } next && !Items.Any(x => x.Id == next.Id) ? b.Put(next) : b;
    }
    public Book Merge(Book remote)
    {
        if (remote.Id != Id) throw new InvalidDataException("List ID");
        var header = Changed > remote.Changed ? this : remote;
        var items = remote.Items.Concat(Items).GroupBy(x => x.Id)
            .Select(g => g.MaxBy(x => x.Changed)!).ToArray();
        return header with { Items = items };
    }
}
public sealed record LocalBook(Book Data, int Revision = 0, bool Dirty = true, string Owner = "");
public sealed record Workspace(string DefaultId, LocalBook[] Books)
{
    public static Workspace Empty(string id) => new(id, [new(new(id, "", 0, []))]);
    public Workspace Save(Book b) => this with
    {
        Books = Books.Any(x => x.Data.Id == b.Id)
        ? Books.Select(x => x.Data.Id == b.Id ? x with { Data = b, Dirty = true } : x).ToArray()
        : [.. Books, new(b)]
    };
    public Workspace Reconcile(Workspace before, Workspace synced)
    {
        var rows = synced.Books.ToDictionary(b => b.Data.Id);
        foreach (var now in Books)
        {
            var id = now.Data.Id;
            if (ReferenceEquals(before.Books.FirstOrDefault(x => x.Data.Id == id), now)) continue;
            if (rows.TryGetValue(id, out var result))
                rows[id] = result with { Data = now.Data.Merge(result.Data), Dirty = true };
            else if (!before.Books.Any(x => x.Data.Id == id)) rows[id] = now;
        }
        return new(DefaultId, rows.Values.ToArray());
    }
}
/// <summary>Endpoint credentials.</summary>
public sealed record Login(string Name, string Password);
/// <summary>Authenticated session with a private default list id.</summary>
public sealed record Session(string Token, string Name, string Id, bool Admin);
/// <summary>Accessible list and current revision.</summary>
public sealed record IndexEntry(string Id, string Owner, int Revision);
/// <summary>Compare and swap payload.</summary>
public sealed record Revision(int Version, string Data);
/// <summary>Share or revoke list access.</summary>
public sealed record Grant(string Name, bool Allow);
/// <summary>Server registration and security policy.</summary>
public sealed record Policy(string Title = "OpenTODO", bool Registration = true, int MinLength = 10,
    int SessionHours = 168, int MaxUsers = 1000, bool Sharing = true, string Domain = "");
/// <summary>Account management view.</summary>
public sealed record Member(string Name, bool Admin, bool Disabled);
/// <summary>Administrative summary.</summary>
public sealed record Overview(Policy Policy, Member[] Users, string[] Audit, bool Enterprise);
/// <summary>Administrator action for a member.</summary>
public sealed record Manage(string Name, string Action);
public sealed record Settings(bool English = false, string Endpoint = "http://127.0.0.1:5080", string Name = "", string Email = "", string Imap = "", string Smtp = "", int Interval = 60);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Workspace)), JsonSerializable(typeof(Book)), JsonSerializable(typeof(Settings))]
[JsonSerializable(typeof(Login)), JsonSerializable(typeof(Session)), JsonSerializable(typeof(Revision))]
[JsonSerializable(typeof(Grant)), JsonSerializable(typeof(IndexEntry[])), JsonSerializable(typeof(Policy))]
[JsonSerializable(typeof(Overview)), JsonSerializable(typeof(Manage)), JsonSerializable(typeof(string[]))]
public partial class Json : JsonSerializerContext;
