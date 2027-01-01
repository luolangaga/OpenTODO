using OpenTodo;
using System.Security.Cryptography;
using System.Text;
namespace Service;

public static class Accounts
{
    public static string User(this HttpContext ctx) => (string)ctx.Items["user"]!;
    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    static byte[] Derive(string password, byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(password, salt, 600000, HashAlgorithmName.SHA256, 32);
    public static string Normalize(string? name) => (name ?? "").Trim().ToLowerInvariant();

    public static async Task<IResult> Enter(Login login, bool create, Store db, CancellationToken ct)
    {
        var name = Normalize(login.Name);
        if (name.Length is < 2 or > 100 || name.Any(c => !char.IsAsciiLetterOrDigit(c) && !"@._-+".Contains(c))
            || login.Password is not { Length: > 0 and <= 256 }) return Results.BadRequest();
        var rules = await db.Rules(ct);
        if (create)
        {
            if (login.Password.Length < rules.MinLength) return Results.BadRequest();
            if (!rules.Registration || (rules.Domain.Length > 0 && !name.EndsWith("@" + rules.Domain, StringComparison.OrdinalIgnoreCase))) return Results.StatusCode(403);
            var salt = RandomNumberGenerator.GetBytes(16);
            var encoded = Convert.ToBase64String(salt) + "." + Convert.ToBase64String(Derive(login.Password, salt));
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Exec(ct, "UPDATE settings SET id=id WHERE id=1");
            var total = int.Parse((await db.Rows(ct, "SELECT COUNT(*) FROM accounts"))[0][0]);
            if (total >= rules.MaxUsers) return Results.StatusCode(403);
            if (await db.Exec(ct, "INSERT INTO accounts(name,uid,password,admin,disabled) VALUES({0},{1},{2},{3},0) ON CONFLICT DO NOTHING",
                name, Clock.Id(), encoded, total == 0 ? 1 : 0) == 0) return Results.Conflict();
            await db.Audit(name, "register", ct);
            await tx.CommitAsync(ct);
        }
        var row = (await db.Rows(ct, "SELECT uid,password,admin,disabled FROM accounts WHERE name=@p0", name)).FirstOrDefault();
        if (!create)
        {
            var parts = row?[1].Split('.');
            var bytes = Derive(login.Password, parts == null ? new byte[16] : Convert.FromBase64String(parts[0]));
            if (parts == null || !CryptographicOperations.FixedTimeEquals(bytes, Convert.FromBase64String(parts[1]))) return Results.Unauthorized();
        }
        if (row == null || row[3] == "1") return Results.Unauthorized();
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await db.Exec(ct, "DELETE FROM tickets WHERE expires<={0}", Clock.Next());
        await db.Exec(ct, "INSERT INTO tickets(hash,name,expires) VALUES({0},{1},{2})", Hash(token), name, Clock.Next() + rules.SessionHours * 3600000L);
        await db.Audit(name, "login", ct);
        var result = new Session(token, name, row[0], row[2] == "1");
        return create ? TypedResults.Created("/books", result) : TypedResults.Ok(result);
    }
}
