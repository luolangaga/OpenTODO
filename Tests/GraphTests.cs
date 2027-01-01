using OpenTodo;
using System.Net;
using System.Text.Json;
using Xunit;

public sealed class GraphTests
{
    [Fact]
    public async Task MailFoldersAndChanges()
    {
        var fake = new GraphStub();
        using var ms = new OpenTodo.Microsoft(Clock.Id(), fake);
        await ms.Login((_, _) => Task.CompletedTask, CancellationToken.None);
        string[] paths = ["inbox", "sentitems", "drafts", "archive", "junkemail", "deleteditems"];
        foreach (var folder in Enum.GetValues<MailBox>())
        {
            var item = Assert.Single(await ms.List(folder, 0));
            Assert.Equal(paths[(int)folder], fake.LastFolder);
            Assert.Equal("Demo", item.Display);
            Assert.Equal("Preview", item.Preview);
        }
        var message = await ms.Open(Assert.Single(await ms.List(MailBox.Inbox, 0)), MailBox.Inbox);
        Assert.True(message.Read);
        Assert.Equal("Hello", message.Body);
        await ms.SetRead(message, MailBox.Inbox);
        Assert.Contains("false", fake.Update);
        await ms.Move(message, MailBox.Inbox, MailBox.Trash);
        Assert.Contains("deleteditems", fake.Update);
    }

    sealed class GraphStub : HttpMessageHandler
    {
        public string? Sent, Exchange, Update;
        public string? LastFolder;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            if (req.RequestUri!.Host == "graph.microsoft.com")
                Assert.Equal("Bearer token", req.Headers.Authorization!.ToString());
            if (req.RequestUri.AbsolutePath.EndsWith("/token")) Exchange = await req.Content!.ReadAsStringAsync(ct);
            if (req.RequestUri.AbsolutePath.EndsWith("/sendMail"))
                Sent = await req.Content!.ReadAsStringAsync(ct);
            if (req.RequestUri.AbsolutePath.Contains("/mailFolders/"))
            {
                LastFolder = req.RequestUri.Segments[^2].TrimEnd('/');
                return new(HttpStatusCode.OK) { Content = new StringContent("""{"value":[{"id":"msg","from":{"emailAddress":{"address":"demo@example.org","name":"Demo"}},"receivedDateTime":"2027-01-01T10:00:00Z","subject":"Report","bodyPreview":"Preview"}]}""") };
            }
            if (req.RequestUri.AbsolutePath.StartsWith("/v1.0/me/messages/") && req.Content != null) Update = await req.Content.ReadAsStringAsync(ct);
            var json = req.RequestUri.AbsolutePath switch
            {
                "/v1.0/me/messages/msg" => """{"body":{"content":"Hello"}}""",
                "/v1.0/me/messages/msg/move" => "{}",
                "/common/oauth2/v2.0/devicecode" => """{"user_code":"test","device_code":"local","interval":0,"expires_in":600,"verification_uri":"https://login.microsoftonline.com/"}""",
                "/common/oauth2/v2.0/token" => """{"access_token":"token","expires_in":3600}""",
                "/v1.0/me" => """{"id":"u","mail":"me@example.org"}""",
                "/v1.0/me/todo/lists" => """{"value":[{"id":"x","displayName":"Work"}]}""",
                "/v1.0/me/todo/lists/x/tasks" => """{"value":[{"id":"m","title":"Today","importance":"high","status":"completed","dueDateTime":{"dateTime":"2027-01-04T00:00:00"},"checklistItems":[{"displayName":"First","id":"c","isChecked":true}]}],"@odata.nextLink":"https://graph.microsoft.com/v1.0/next"}""",
                "/v1.0/next" => """{"value":[{"id":"n","title":"Next"}]}""",
                "/v1.0/me/sendMail" => "",
                _ => throw new InvalidOperationException(req.RequestUri.AbsolutePath)
            };
            return new(HttpStatusCode.OK) { Content = new StringContent(json) };
        }
    }
    [Fact]
    public async Task DeviceCodeImportAndOutgoingAttachment()
    {
        var fake = new GraphStub();
        using var ms = new OpenTodo.Microsoft(Clock.Id(), fake);
        await ms.Login((code, _) => { Assert.Equal("test", code); return Task.CompletedTask; }, CancellationToken.None);
        Assert.Equal("me@example.org", ms.Address);
        var list = Assert.Single(await ms.Import());
        Assert.Equal(2, list.Items.Length);
        Assert.True(list.Items[0].Done && list.Items[0].Star && list.Items[0].Steps![0].Done);
        Assert.Equal(new DateOnly(2027, 1, 4), list.Items[0].Due);
        Assert.Equal(2, list.Merge(Assert.Single(await ms.Import())).Items.Length);
        await ms.Send("example@example.org", "test", "body", new Enclosure("a", "notes.txt", [1, 2, 3]));
        using var payload = JsonDocument.Parse(fake.Sent!);
        Assert.Equal("AQID", payload.RootElement.GetProperty("message").GetProperty("attachments")[0].GetProperty("contentBytes").GetString());
    }

    [Fact]
    public async Task BrowserCallbackVerifiesStateAndPkce()
    {
        var stub = new GraphStub();
        using var ms = new OpenTodo.Microsoft(OpenTodo.Microsoft.ApplicationId, stub);
        using var local = new HttpClient(new HttpClientHandler { UseProxy = false });
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        Task<HttpResponseMessage>? good = null, bad = null;
        string? redirect = null, challenge = null;
        await ms.BrowserLogin(uri =>
        {
            Assert.Equal("login.microsoftonline.com", uri.Host);
            var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
            Assert.Equal("select_account", query["prompt"]);
            Assert.Equal("S256", query["code_challenge_method"]);
            Assert.Equal(OpenTodo.Microsoft.ApplicationId, query["client_id"]);
            challenge = query["code_challenge"];
            redirect = query["redirect_uri"];
            Assert.Equal("localhost", new Uri(redirect!).Host);
            bad = local.GetAsync(redirect + "?code=wrong&state=bogus", cancel.Token);
            good = Task.Run(async () =>
            {
                Assert.Equal(HttpStatusCode.BadRequest, (await bad).StatusCode);
                return await local.GetAsync(redirect + "?code=valid&state=" + query["state"], cancel.Token);
            });
            return Task.CompletedTask;
        }, cancel.Token);
        Assert.True((await good!).IsSuccessStatusCode);
        var fields = System.Web.HttpUtility.ParseQueryString(stub.Exchange!);
        Assert.Equal(redirect, fields["redirect_uri"]);
        Assert.Equal("valid", fields["code"]);
        Assert.Null(fields["client_secret"]);
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(fields["code_verifier"]!));
        Assert.Equal(challenge, System.Buffers.Text.Base64Url.EncodeToString(hash));
        Assert.Equal("me@example.org", ms.Address);
    }
}

