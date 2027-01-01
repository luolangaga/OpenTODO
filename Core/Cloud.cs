using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Net.Http.Headers;
namespace OpenTodo;

public sealed class Cloud(string endpoint) : IDisposable
{
    static Uri Check(string endpoint)
    {
        var u = new Uri(endpoint.Trim().TrimEnd('/') + "/");
        if ((u.Scheme != "https" && !(u.IsLoopback && u.Scheme == "http")) ||
            u.UserInfo != "" || u.Query != "" || u.Fragment != "") throw new ArgumentException("HTTPS / localhost");
        return u;
    }
    readonly HttpClient http = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        BaseAddress = Check(endpoint),
        Timeout = TimeSpan.FromSeconds(30),
        MaxResponseContentBufferSize = 4_000_000
    };
    public Session User { get; private set; } = null!;
    public void Dispose() => http.Dispose();
    async Task<string> Request(string method, string path, string? body = null)
    {
        using var req = new HttpRequestMessage(new(method), path);
        if (body != null) req.Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        using var response = await http.SendAsync(req);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"HTTP {(int)response.StatusCode}", null, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }
    async Task<T> Get<T>(string path, JsonTypeInfo<T> info) =>
        JsonSerializer.Deserialize(await Request("GET", path), info) ?? throw new InvalidDataException();
    public async Task Authenticate(Login login, bool register)
    {
        var body = JsonSerializer.Serialize(login, Json.Default.Login);
        User = JsonSerializer.Deserialize(await Request("POST", register ? "register" : "login", body), Json.Default.Session)!;
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", User.Token);
    }
    public Task Logout() => Request("POST", "logout");
    public Task<Overview> Admin() => Get("admin", Json.Default.Overview);
    public Task Configure(Policy policy) => Request("PUT", "admin", JsonSerializer.Serialize(policy, Json.Default.Policy));
    public Task Manage(Manage op) => Request("POST", "admin/users", JsonSerializer.Serialize(op, Json.Default.Manage));
    public Task Share(string id, Grant grant) => Request("POST", "books/" + id + "/share", JsonSerializer.Serialize(grant, Json.Default.Grant));
    public async Task<Workspace> Sync(Workspace snapshot)
    {
        var index = await Get("books", Json.Default.IndexEntryArray);
        var local = snapshot.Books.ToDictionary(b => b.Data.Id);
        var result = new List<LocalBook>();
        foreach (var entry in index)
        {
            if (!Guid.TryParseExact(entry.Id, "N", out _)) throw new InvalidDataException("ID");
            local.Remove(entry.Id, out var current);
            if (current?.Revision != entry.Revision)
            {
                var remote = await Get("books/" + entry.Id, Json.Default.Revision);
                var data = JsonSerializer.Deserialize(remote.Data, Json.Default.Book)!;
                if (data == null || data.Id != entry.Id || data.Name == null || data.Group == null || data.Items == null ||
                   data.Items.Any(t => t is null || t.Title == null || t.Id == null || t.Source == null || t.Notes == null || t.Assigned == null ||
                        t.Steps?.Any(s => s == null || s.Id == null || s.Text == null) == true ||
                        t.Files?.Any(f => f == null || f.Id == null || f.Name == null || f.Content == null) == true))
                    throw new InvalidDataException("List");
                current = new(current?.Dirty == true ? current.Data.Merge(data) : data, remote.Version, current?.Dirty == true, entry.Owner);
            }
            result.Add(current);
        }
        // A missing previously synced id means access was revoked. Never republish it.
        result.AddRange(local.Values.Where(b => b.Revision == 0).Select(b => b with { Owner = User.Name }));
        for (int i = 0; i < result.Count; i++)
        {
            var row = result[i];
            if (!row.Dirty) continue;
            var version = new Revision(row.Revision, JsonSerializer.Serialize(row.Data, Json.Default.Book));
            await Request("PUT", "books/" + row.Data.Id, JsonSerializer.Serialize(version, Json.Default.Revision));
            result[i] = row with { Revision = row.Revision + 1, Dirty = false };
        }
        return new(snapshot.DefaultId, result.ToArray());
    }
}

