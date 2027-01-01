using OpenTodo;
using System.Text.Json;
namespace Service;

public static class Administration
{
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("", async (Store db, CancellationToken ct) =>
        {
            var users = (await db.Rows(ct, "SELECT name,admin,disabled FROM accounts ORDER BY name")).Select(r => new Member(r[0], r[1] == "1", r[2] == "1")).ToArray();
            var logs = (await db.Rows(ct, "SELECT entry FROM audit ORDER BY stamp DESC LIMIT 100")).Select(r => r[0]).ToArray();
            return TypedResults.Ok(new Overview(await db.Rules(ct), users, logs, true));
        }).WithSummary("Read policy, users and recent audit events");
        api.MapPut("", async (Policy p, HttpContext c, Store db, CancellationToken ct) =>
        {
            if (p.MinLength is < 8 or > 64 || p.MaxUsers is < 1 or > 100000 || p.SessionHours is < 1 or > 720 ||
                p.Title is not { Length: > 0 and <= 60 } || p.Domain is not { Length: <= 100 }) return Results.BadRequest();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Exec(ct, "UPDATE settings SET data={0} WHERE id=1", JsonSerializer.Serialize(p, Json.Default.Policy));
            await db.Audit(c.User(), "policy updated", ct);
            await tx.CommitAsync(ct);
            return Results.NoContent();
        }).WithSummary("Update server policy");
        api.MapPost("/users", async (Manage op, HttpContext c, Store db, CancellationToken ct) =>
        {
            if (c.User() == op.Name || op.Name == null) return Results.BadRequest();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var query = op.Action switch
            {
                "enable" => "UPDATE accounts SET disabled=0 WHERE name={0}",
                "disable" => "UPDATE accounts SET disabled=1 WHERE name={0} AND admin=0",
                "promote" => "UPDATE accounts SET admin=1 WHERE name={0} AND disabled=0",
                "demote" => "UPDATE accounts SET admin=0 WHERE name={0}",
                "revoke" => "UPDATE accounts SET name=name WHERE name={0}",
                _ => null
            };
            if (query == null) return Results.BadRequest();
            await db.Exec(ct, "UPDATE settings SET id=id WHERE id=1");
            if ((await db.Rows(ct, "SELECT 1 FROM accounts WHERE name=@p0 AND admin=1", c.User())).Count == 0) return Results.StatusCode(403);
            if (await db.Exec(ct, query, op.Name) == 0) return Results.NotFound();
            await db.Exec(ct, "DELETE FROM tickets WHERE name={0}", op.Name);
            await db.Audit(c.User(), op.Action + " " + op.Name, ct);
            await tx.CommitAsync(ct);
            return Results.NoContent();
        }).WithSummary("Manage roles, suspend users or revoke sessions");
    }
}
