using OpenTodo;
using System.Text;
namespace Service;

public static class Books
{
    const string Readable = "(owner=@p0 OR EXISTS(SELECT 1 FROM shares WHERE book=books.id AND name=@p0))";
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/books", async (HttpContext c, Store db, CancellationToken ct) =>
        {
            var rows = await db.Rows(ct, "SELECT id,owner,revision FROM books WHERE " + Readable, c.User());
            return TypedResults.Ok(rows.Select(r => new IndexEntry(r[0], r[1], int.Parse(r[2]))).ToArray());
        }).WithSummary("List owned and shared revisions");
        api.MapGet("/books/{id}", async (string id, HttpContext c, Store db, CancellationToken ct) =>
        {
            var row = (await db.Rows(ct, "SELECT revision,data FROM books WHERE id=@p1 AND " + Readable, c.User(), id)).FirstOrDefault();
            return row == null ? Results.NotFound() : TypedResults.Ok(new Revision(int.Parse(row[0]), row[1]));
        }).WithSummary("Download list").Produces<Revision>();
        api.MapPut("/books/{id}", Save).WithSummary("Write list if version matches").Produces(204).Produces(409);
        api.MapPost("/books/{id}/share", Share).WithSummary("Grant or revoke write access").Produces(204);
    }
    static async Task<IResult> Save(string id, Revision body, HttpContext c, Store db, CancellationToken ct)
    {
        if (!Guid.TryParseExact(id, "N", out _) || body.Version < 0 || body.Data == null || Encoding.UTF8.GetByteCount(body.Data) > 1_500_000)
            return Results.BadRequest();
        var count = body.Version == 0
            ? await db.Exec(ct, "INSERT INTO books(id,owner,revision,data) VALUES({0},{1},1,{2}) ON CONFLICT DO NOTHING", id, c.User(), body.Data)
            : await db.Exec(ct, "UPDATE books SET revision=revision+1,data={0} WHERE id={1} AND revision={2} AND (owner={3} OR EXISTS(SELECT 1 FROM shares WHERE book=books.id AND name={3}))", body.Data, id, body.Version, c.User());
        return count == 1 ? Results.NoContent() : Results.Conflict();
    }
    static async Task<IResult> Share(string id, Grant op, HttpContext c, Store db, CancellationToken ct)
    {
        var name = Accounts.Normalize(op.Name);
        if (op.Allow && !(await db.Rules(ct)).Sharing) return Results.StatusCode(403);
        if (name == c.User() || (await db.Rows(ct, "SELECT 1 FROM books,accounts WHERE books.id=@p0 AND owner=@p1 AND accounts.name=@p2", id, c.User(), name)).Count == 0)
            return Results.NotFound();
        if (op.Allow) await db.Exec(ct, "INSERT INTO shares(book,name) VALUES({0},{1}) ON CONFLICT DO NOTHING", id, name);
        else await db.Exec(ct, "DELETE FROM shares WHERE book={0} AND name={1}", id, name);
        await db.Audit(c.User(), $"share {id} {name} {op.Allow}", ct);
        return Results.NoContent();
    }
}
