using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Web;

namespace OpenTodo;

public sealed partial class Microsoft
{
    public const string ApplicationId = "743770ad-6312-48a3-a969-9b3dfec8e7fe";
    const string Scopes = "User.Read Tasks.Read Mail.ReadWrite Mail.Send offline_access";
    static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    static HttpListener Listen(out string redirect)
    {
        // Entra ignores localhost ports. Retry if another process takes the selected port.
        for (int i = 0; ; i++)
        {
            using var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            redirect = $"http://localhost:{((IPEndPoint)probe.LocalEndpoint).Port}/";
            probe.Stop();
            var listener = new HttpListener();
            listener.Prefixes.Add(redirect);
            try { listener.Start(); return listener; }
            catch (HttpListenerException) when (i < 4) { listener.Close(); }
        }
    }

    public async Task BrowserLogin(Func<Uri, Task> launch, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        var ct = timeout.Token;
        using var listener = Listen(out var redirect);
        string verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        string state = Base64Url(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var url = new Uri(Identity + "authorize?response_type=code&response_mode=query&prompt=select_account" +
            $"&client_id={Guid.Parse(clientId)}&redirect_uri={Uri.EscapeDataString(redirect)}" +
            $"&scope={Uri.EscapeDataString(Scopes)}&state={state}&code_challenge={challenge}&code_challenge_method=S256");
        await launch(url);
        while (true)
        {
            var context = await listener.GetContextAsync().WaitAsync(ct);
            var req = context.Request;
            using var response = context.Response;
            var query = req.QueryString;
            if (req.RemoteEndPoint == null || !IPAddress.IsLoopback(req.RemoteEndPoint.Address) ||
                req.HttpMethod != "GET" || req.Url?.GetLeftPart(UriPartial.Path) != redirect ||
                query["state"] != state || (query["code"] == null && query["error"] == null))
            {
                response.StatusCode = 400;
                continue;
            }
            response.ContentType = "text/plain; charset=utf-8";
            response.Headers["Cache-Control"] = "no-store";
            response.Headers["Referrer-Policy"] = "no-referrer";
            var bytes = Encoding.UTF8.GetBytes("请返回 OpenTODO 查看登录结果。可以关闭此页面。\nReturn to OpenTODO to check sign-in. You can close this tab.");
            response.ContentLength64 = bytes.Length;
            await response.OutputStream.WriteAsync(bytes, ct);
            response.Close();
            listener.Stop();
            if (query["error"] == "access_denied") throw new OperationCanceledException();
            if (query["error"] != null || string.IsNullOrEmpty(query["code"])) throw new InvalidOperationException("Microsoft OAuth: " + query["error"]);
            var result = await IdentityPost("token", new()
            {
                ["grant_type"] = "authorization_code",
                ["code"] = query["code"]!,
                ["redirect_uri"] = redirect,
                ["code_verifier"] = verifier
            }, ct);
            await CompleteLogin(result, ct);
            return;
        }
    }

    async Task CompleteLogin(System.Text.Json.JsonElement result, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Token(result);
        var me = await Call("me?$select=id,mail,userPrincipalName", ct: ct);
        Address = me.Str("mail") == "" ? me.Str("userPrincipalName") : me.Str("mail");
        userId = me.Str("id");
    }
}

