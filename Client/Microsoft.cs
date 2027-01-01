using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text;

namespace OpenTodo;

public sealed record Letter(string Id, string Sender, string Subject, string Date, bool Read, bool Flag, string Body = "", Enclosure[]? Files = null, string Preview = "", string Display = "");
public enum MailBox { Inbox, Sent, Drafts, Archive, Junk, Trash }
public interface IMail
{
    string Address { get; }
    Task<Letter[]> List(MailBox folder, int offset);
    Task<Letter> Open(Letter item, MailBox folder);
    Task Flag(Letter item, MailBox folder);
    Task SetRead(Letter item, MailBox folder);
    Task Move(Letter item, MailBox folder, MailBox destination);
    Task Send(string to, string subject, string body, Enclosure? file);
}
internal static class Fields
{
    public static string Str(this JsonElement node, string key) => node.ValueKind == JsonValueKind.Object && node.TryGetProperty(key, out var val) ? val.ToString() : "";
    public static JsonElement Child(this JsonElement node, string key) => node.ValueKind == JsonValueKind.Object && node.TryGetProperty(key, out var val) ? val : default;
}
public sealed partial class Microsoft(string clientId, HttpMessageHandler? handler = null) : IMail, IDisposable
{
    readonly HttpClient http = new(handler ?? new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(45) };
    const string Identity = "https://login.microsoftonline.com/common/oauth2/v2.0/";
    const string Graph = "https://graph.microsoft.com/v1.0/";
    string refresh = "", token = "", userId = "";
    DateTimeOffset expiry;
    public string Address { get; private set; } = "";
    public void Dispose() => http.Dispose();
    async Task<JsonElement> IdentityPost(string path, Dictionary<string, string> form, CancellationToken ct = default)
    {
        form["client_id"] = Guid.Parse(clientId).ToString();
        using var response = await http.PostAsync(Identity + path, new FormUrlEncodedContent(form), ct);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = doc.RootElement;
        if (!response.IsSuccessStatusCode && data.Str("error") is not ("authorization_pending" or "slow_down"))
            throw new InvalidOperationException(data.Str("error_description"));
        return data.Clone();
    }
    void Token(JsonElement result)
    {
        token = result.GetProperty("access_token").GetString()!;
        if (result.Str("refresh_token") != "") refresh = result.Str("refresh_token");
        expiry = DateTimeOffset.UtcNow.AddSeconds(result.GetProperty("expires_in").GetInt32() - 90);
    }
    public async Task Login(Func<string, Uri, Task> show, CancellationToken ct)
    {
        var device = await IdentityPost("devicecode", new() { ["scope"] = Scopes }, ct);
        await show(device.Str("user_code"), new Uri(device.Str("verification_uri")));
        var until = DateTime.UtcNow.AddSeconds(device.GetProperty("expires_in").GetInt32());
        var delay = device.GetProperty("interval").GetInt32();
        while (DateTime.UtcNow < until)
        {
            await Task.Delay(TimeSpan.FromSeconds(delay), ct);
            var result = await IdentityPost("token", new() { ["grant_type"] = "urn:ietf:params:oauth:grant-type:device_code", ["device_code"] = device.Str("device_code") }, ct);
            if (result.Str("error") == "authorization_pending") continue;
            if (result.Str("error") == "slow_down") { delay += 5; continue; }
            await CompleteLogin(result, ct); return;
        }
        throw new TimeoutException();
    }
    async Task<JsonElement> Call(string path, string method = "GET", JsonObject? json = null, CancellationToken ct = default)
    {
        if (expiry < DateTimeOffset.UtcNow) Token(await IdentityPost("token", new() { ["grant_type"] = "refresh_token", ["refresh_token"] = refresh }));
        var uri = new Uri(new Uri(Graph), path);
        if (uri.Scheme != "https" || uri.Host != "graph.microsoft.com") throw new InvalidDataException();
        using var request = new HttpRequestMessage(new(method), uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.TryAddWithoutValidation("Prefer", "outlook.body-content-type=\"text\"");
        if (json != null) request.Content = new StringContent(json.ToJsonString(), Encoding.UTF8, "application/json");
        using var r = await http.SendAsync(request, ct);
        r.EnsureSuccessStatusCode();
        var text = await r.Content.ReadAsStringAsync();
        if (text.Length == 0) return default;
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }
    async IAsyncEnumerable<JsonElement> Pages(string path)
    {
        while (path != "")
        {
            var data = await Call(path);
            foreach (var row in data.GetProperty("value").EnumerateArray()) yield return row;
            path = data.Str("@odata.nextLink");
        }
    }
    static string Escape(string id) => Uri.EscapeDataString(id);
    public async Task<List<Book>> Import()
    {
        List<Book> result = [];
        await foreach (var list in Pages("me/todo/lists"))
        {
            var id = list.Str("id");
            var path = "me/todo/lists/" + Escape(id) + "/tasks";
            List<Todo> tasks = [];
            await foreach (var task in Pages(path + "?$top=50&$expand=checklistItems"))
            {
                var steps = task.Child("checklistItems");
                var date = task.Child("dueDateTime").Str("dateTime");
                var created = DateTimeOffset.TryParse(task.Str("createdDateTime"), out var c) ? c.ToUnixTimeMilliseconds() : Clock.Next();
                var changed = DateTimeOffset.TryParse(task.Str("lastModifiedDateTime"), out var m) ? m.ToUnixTimeMilliseconds() : created;
                var source = task.Str("id");
                var reminder = task.Child("reminderDateTime");
                var flagged = list.Str("wellknownListName") == "flaggedEmails";
                tasks.Add(new Todo(Clock.Key(userId + ":" + source), task.Str("title"), created, changed,
                    Star: task.Str("importance") == "high", Done: task.Str("status") == "completed",
                    Due: date.Length >= 10 && DateOnly.TryParseExact(date[..10], "yyyy-MM-dd", out var d) ? d : null,
                    Notes: task.Child("body").Str("content"),
                    Steps: steps.ValueKind != JsonValueKind.Array ? [] : steps.EnumerateArray().Select(s => new Step(s.Str("id"), s.Str("displayName"), s.Child("isChecked").ValueKind == JsonValueKind.True)).ToArray(),
                    Reminder: task.Child("isReminderOn").ValueKind == JsonValueKind.True ? Reminder(reminder) : null,
                    Repeat: task.Child("recurrence").Child("pattern").Str("type") switch
                    {
                        "daily" => "daily",
                        "weekly" => "weekly",
                        "absoluteMonthly" => "monthly",
                        "absoluteYearly" => "yearly",
                        _ => ""
                    },
                    Source: (flagged ? "mail:" : "todo:") + source));
            }
            result.Add(new(Clock.Key(userId + "/list/" + id), list.Str("displayName"), 1, tasks.ToArray(), "Microsoft To Do"));
        }
        return result;
    }
    static DateTimeOffset? Reminder(JsonElement raw)
    {
        if (!DateTime.TryParse(raw.Str("dateTime"), out var d)) return null;
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(raw.Str("timeZone"), out var zone)) return null;
        return new DateTimeOffset(DateTime.SpecifyKind(d, DateTimeKind.Unspecified), zone.GetUtcOffset(d));
    }
    static string FolderId(MailBox box) => box switch
    {
        MailBox.Sent => "sentitems",
        MailBox.Drafts => "drafts",
        MailBox.Junk => "junkemail",
        MailBox.Archive => "archive",
        MailBox.Trash => "deleteditems",
        _ => "inbox"
    };
    public async Task SetRead(Letter item, MailBox folder) => await Call("me/messages/" + Escape(item.Id), "PATCH", new JsonObject { ["isRead"] = !item.Read });
    public async Task Move(Letter item, MailBox folder, MailBox destination) => await Call("me/messages/" + Escape(item.Id) + "/move", "POST", new JsonObject { ["destinationId"] = FolderId(destination) });
    public async Task<Letter[]> List(MailBox folder, int offset)
    {

        var data = await Call($"me/mailFolders/{FolderId(folder)}/messages?$top=30&$skip={offset}&$orderby=receivedDateTime%20desc&$select=id,subject,from,receivedDateTime,isRead,flag,bodyPreview");
        return data.GetProperty("value").EnumerateArray().Select(m => new Letter(m.Str("id"),
            m.Child("from").Child("emailAddress").Str("address"), m.Str("subject"),
            DateTimeOffset.Parse(m.Str("receivedDateTime")).LocalDateTime.ToString("MM-dd HH:mm"),
            m.Child("isRead").ValueKind == JsonValueKind.True, m.Child("flag").Str("flagStatus") == "flagged", Preview: m.Str("bodyPreview"), Display: m.Child("from").Child("emailAddress").Str("name"))).ToArray();
    }
    public async Task<Letter> Open(Letter item, MailBox folder)
    {
        var path = "me/messages/" + Escape(item.Id);
        var msg = await Call(path + "?$select=body,hasAttachments");
        if (!item.Read) await Call(path, "PATCH", new JsonObject { ["isRead"] = true });
        List<Enclosure> files = [];
        if (msg.Child("hasAttachments").ValueKind == JsonValueKind.True)
        {
            await foreach (var f in Pages(path + "/attachments?$select=id,name,size,isInline"))
            {
                if (f.Child("isInline").ValueKind == JsonValueKind.True || f.Str("@odata.type") != "#microsoft.graph.fileAttachment" ||
                   f.Child("size").GetInt32() > 5 * 1024 * 1024 || files.Count >= 5) continue;
                var id = f.Str("id");
                var file = await Call(path + "/attachments/" + Escape(id));
                files.Add(new(id, f.Str("name"), Convert.FromBase64String(file.Str("contentBytes"))));
            }
        }
        return item with { Read = true, Body = msg.Child("body").Str("content"), Files = files.ToArray() };
    }
    public async Task Flag(Letter item, MailBox folder) => await Call("me/messages/" + Escape(item.Id), "PATCH",
        new JsonObject { ["flag"] = new JsonObject { ["flagStatus"] = item.Flag ? "notFlagged" : "flagged" } });
    public async Task Send(string to, string subject, string body, Enclosure? file) => await Call("me/sendMail", "POST", new JsonObject
    {
        ["message"] = new JsonObject
        {
            ["attachments"] = file == null ? new JsonArray() : new JsonArray(new JsonObject
            {
                ["@odata.type"] = "#microsoft.graph.fileAttachment",
                ["name"] = file.Name,
                ["contentBytes"] = Convert.ToBase64String(file.Content)
            }),
            ["subject"] = subject,
            ["body"] = new JsonObject { ["contentType"] = "Text", ["content"] = body },
            ["toRecipients"] = new JsonArray(new JsonObject { ["emailAddress"] = new JsonObject { ["address"] = to } })
        }
    });
}




