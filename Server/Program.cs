using OpenTodo;
using Service;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using System.Text.Json;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateSlimBuilder(args);
if (string.IsNullOrWhiteSpace(builder.Configuration["urls"])) builder.WebHost.UseUrls("http://127.0.0.1:5080");
var pg = builder.Configuration.GetConnectionString("Postgres");
var lite = builder.Configuration.GetConnectionString("Sqlite") ?? "Data Source=opentodo.db";
builder.Services.AddScoped<Store>(_ => string.IsNullOrWhiteSpace(pg) ? new LiteStore(lite) : new PgStore(pg));
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.TypeInfoResolverChain.Insert(0, Json.Default);
    o.SerializerOptions.TypeInfoResolverChain.Insert(0, ServerJson.Default);
});
builder.Services.AddProblemDetails();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 3_500_000);
#if DEBUG
builder.Services.AddOpenApi();
#endif
var app = builder.Build();
#if DEBUG
app.MapOpenApi();
#endif
await using (var scope = app.Services.CreateAsyncScope())
    await scope.ServiceProvider.GetRequiredService<Store>().Init(CancellationToken.None);
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.MapGet("/health", () => TypedResults.Text("ok")).WithSummary("Readiness");
app.MapPost("/register", (Login login, Store db, CancellationToken ct) => Accounts.Enter(login, true, db, ct))
    .RequireRateLimiting("auth").WithSummary("Register and sign in").Produces<Session>(201);
app.MapPost("/login", (Login login, Store db, CancellationToken ct) => Accounts.Enter(login, false, db, ct))
    .RequireRateLimiting("auth").WithSummary("Start a session").Produces<Session>();
var api = app.MapGroup("").AddEndpointFilter(async (context, next) =>
{
    var ctx = context.HttpContext;
    var key = ctx.Request.Headers.Authorization.ToString();
    if (!key.StartsWith("Bearer ", StringComparison.Ordinal) || key.Length != 71) return Results.Unauthorized();
    var hash = Accounts.Hash(key[7..]);
    var db = ctx.RequestServices.GetRequiredService<Store>();
    var rows = await db.Rows(ctx.RequestAborted,
        "SELECT a.name,a.admin FROM accounts a JOIN tickets t ON a.name=t.name WHERE t.hash=@p0 AND t.expires>@p1 AND a.disabled=0",
        hash, Clock.Next());
    if (rows.Count == 0) return Results.Unauthorized();
    ctx.Items["user"] = rows[0][0];
    ctx.Items["key"] = hash;
    ctx.Items["admin"] = rows[0][1] == "1";
    return await next(context);
});
api.MapPost("/logout", async (HttpContext ctx, Store db, CancellationToken ct) =>
{
    await db.Exec(ct, "DELETE FROM tickets WHERE hash={0}", ctx.Items["key"]!);
    return TypedResults.NoContent();
}).WithSummary("Revoke this session");
Books.Map(api);
Administration.Map(api.MapGroup("/admin").AddEndpointFilter((ctx, next) =>
    ctx.HttpContext.Items["admin"] is true ? next(ctx) : ValueTask.FromResult<object?>(Results.StatusCode(403))));
await app.RunAsync();

[JsonSerializable(typeof(Microsoft.AspNetCore.Mvc.ProblemDetails))]
[JsonSerializable(typeof(Microsoft.AspNetCore.Mvc.ValidationProblemDetails))]
internal partial class ServerJson : JsonSerializerContext;
