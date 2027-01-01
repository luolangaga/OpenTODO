using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
namespace OpenTodo;

public sealed class InternetMail(Settings settings, string password) : IMail
{
    public string Address => settings.Email;
    static (string host, int port) Host(string value, int fallback)
    {
        var u = new Uri("tcp://" + value.Trim());
        if (u.UserInfo != "" || u.Host.Length == 0) throw new FormatException("host:port");
        return (u.Host, u.Port < 0 ? fallback : u.Port);
    }
    static async Task<IMailFolder> Resolve(ImapClient client, MailBox box)
    {
        if (box == MailBox.Inbox) return client.Inbox;
        var kind = box switch
        {
            MailBox.Sent => SpecialFolder.Sent,
            MailBox.Archive => SpecialFolder.Archive,
            MailBox.Drafts => SpecialFolder.Drafts,
            MailBox.Junk => SpecialFolder.Junk,
            _ => SpecialFolder.Trash
        };
        return client.GetFolder(kind) ?? await client.GetFolderAsync(kind.ToString());
    }
    public Task SetRead(Letter item, MailBox box) => WithFolder(box, async (_, folder) =>
    {
        var id = new UniqueId(uint.Parse(item.Id));
        if (item.Read) await folder.RemoveFlagsAsync(id, MessageFlags.Seen, true);
        else await folder.AddFlagsAsync(id, MessageFlags.Seen, true);
        return true;
    });
    public Task Move(Letter item, MailBox box, MailBox destination) => WithFolder(box, async (client, folder) =>
    {
        await folder.MoveToAsync(new UniqueId(uint.Parse(item.Id)), await Resolve(client, destination));
        return true;
    });
    async Task<T> WithFolder<T>(MailBox box, Func<ImapClient, IMailFolder, Task<T>> action)
    {
        using var client = new ImapClient();
        var (host, port) = Host(settings.Imap, 993);
        await client.ConnectAsync(host, port, port == 143 ? SecureSocketOptions.StartTls : SecureSocketOptions.SslOnConnect);
        await client.AuthenticateAsync(Address, password);
        var folder = await Resolve(client, box);
        await folder.OpenAsync(FolderAccess.ReadWrite);
        var result = await action(client, folder);
        await client.DisconnectAsync(true);
        return result;
    }
    public Task<Letter[]> List(MailBox box, int offset) => WithFolder<Letter[]>(box, async (_, folder) =>
    {
        int last = folder.Count - 1 - offset;
        if (last < 0) return [];
        var rows = await folder.FetchAsync(Math.Max(0, last - 29), last, MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope | MessageSummaryItems.Flags);
        return rows.Reverse().Select(r => new Letter(r.UniqueId.Id.ToString(), r.Envelope!.From.Mailboxes.FirstOrDefault()?.Address ?? "",
            r.Envelope.Subject ?? "", r.Envelope.Date?.LocalDateTime.ToString("MM-dd HH:mm") ?? "",
            r.Flags?.HasFlag(MessageFlags.Seen) == true, r.Flags?.HasFlag(MessageFlags.Flagged) == true, Display: r.Envelope.From.Mailboxes.FirstOrDefault()?.Name ?? "")).ToArray();
    });
    public Task<Letter> Open(Letter item, MailBox box) => WithFolder(box, async (_, folder) =>
    {
        var id = new UniqueId(uint.Parse(item.Id));
        var msg = await folder.GetMessageAsync(id);
        await folder.AddFlagsAsync(id, MessageFlags.Seen, true);
        List<Enclosure> files = [];
        foreach (var part in msg.Attachments.OfType<MimePart>().Take(5))
        {
            if (part.Content == null || part.Content.Stream?.Length > 7 * 1024 * 1024) continue;
            using var output = new MemoryStream();
            await part.Content.DecodeToAsync(output);
            if (output.Length <= 5 * 1024 * 1024) files.Add(new(Clock.Id(), part.FileName ?? "attachment", output.ToArray()));
        }
        return item with { Read = true, Files = files.ToArray(), Body = msg.TextBody ?? new MimeKit.Text.HtmlToText().Convert(msg.HtmlBody ?? "") };
    });
    public Task Flag(Letter item, MailBox box) => WithFolder(box, async (_, folder) =>
    {
        var id = new UniqueId(uint.Parse(item.Id));
        if (item.Flag) await folder.RemoveFlagsAsync(id, MessageFlags.Flagged, true);
        else await folder.AddFlagsAsync(id, MessageFlags.Flagged, true);
        return true;
    });
    public async Task Send(string to, string subject, string body, Enclosure? file)
    {
        var msg = new MimeMessage();
        msg.From.Add(MailboxAddress.Parse(Address)); msg.To.Add(MailboxAddress.Parse(to));
        msg.Subject = subject; var builder = new BodyBuilder { TextBody = body };
        if (file != null) builder.Attachments.Add(file.Name, file.Content);
        msg.Body = builder.ToMessageBody();
        using var client = new SmtpClient();
        var (host, port) = Host(settings.Smtp, 465);
        await client.ConnectAsync(host, port, port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls);
        await client.AuthenticateAsync(Address, password);
        await client.SendAsync(msg);
        await client.DisconnectAsync(true);
    }
}



