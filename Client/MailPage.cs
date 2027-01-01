using AwAUI.UI;
using I = AwAUI.Icons.Lucide.LucideIcons;
namespace OpenTodo;

public sealed partial class MainPage
{
    sealed class MailSession(IMail client)
    {
        public IMail Client = client;
        public MailBox Folder;
        public Letter[] Letters = [];
        public Letter? Open;
        public int Offset, Filter;
        public string To = "", Subject = "", Body = "", Search = "";
        public Enclosure? Attachment;
        public bool Writing, Reverse;
        public bool HasDraft => To != "" || Subject != "" || Body != "" || Attachment != null;
        public void Clear() { To = Subject = Body = ""; Attachment = null; Writing = false; }
    }

    readonly List<MailSession> accounts = [];
    MailSession? currentMail;
    Microsoft? ms;
    bool addingMail, foldersHidden;
    Settings? mailForm;
    string mailPassword = "", code = "";
    CancellationTokenSource? loginCancel;
    bool MailMode => page == "mail";
    bool Reading => MailMode && currentMail != null && !addingMail;
    readonly Ref<Element> reader = new(), conversationList = new(), folders = new();

    void Disconnect()
    {
        foreach (var account in accounts) (account.Client as IDisposable)?.Dispose();
        accounts.Clear(); ms = null; currentMail = null; addingMail = false; mailForm = null; mailPassword = "";
    }
    void RemoveAccount(MailSession account)
    {
        if (busy) return;
        if (account.HasDraft && confirm != "disconnect:" + account.Client.Address)
        {
            confirm = "disconnect:" + account.Client.Address;
            message = L("再次断开将丢弃此账号的本地草稿", "Disconnect again to discard this local draft");
            return;
        }
        accounts.Remove(account);
        (account.Client as IDisposable)?.Dispose();
        if (account.Client == ms) ms = accounts.Select(x => x.Client).OfType<Microsoft>().FirstOrDefault();
        if (currentMail == account) currentMail = accounts.FirstOrDefault();
        if (currentMail?.Client is Microsoft next) ms = next;
        confirm = message = mailPassword = "";
    }
    void SelectAccount(MailSession account)
    {
        currentMail = account;
        if (account.Client is Microsoft outlook) ms = outlook;
        addingMail = false; mailForm = null; mailPassword = message = confirm = "";
        Reveal(conversationList, 0, 12); Reveal(reader, 18, 0);
    }
    void AddAccount()
    {
        if (busy) return;
        Go("mail"); addingMail = true; mailPassword = "";
        if (accounts.Count > 0) mailForm = pref with { Email = "", Imap = "", Smtp = "" };
    }
    async Task Connect(IMail client)
    {
        var verified = client is InternetMail ? await client.List(MailBox.Inbox, 0) : null;
        var existing = accounts.FirstOrDefault(x => x.Client.GetType() == client.GetType() && string.Equals(x.Client.Address, client.Address, StringComparison.OrdinalIgnoreCase));
        var session = existing ?? new MailSession(client);
        if (existing == null) accounts.Add(session);
        else
        {
            (existing.Client as IDisposable)?.Dispose();
            session.Client = client; session.Letters = []; session.Open = null; session.Folder = MailBox.Inbox; session.Offset = 0; session.Writing = false;
        }
        SelectAccount(session);
        Go("mail"); Invalidate();
        if (verified == null) await Fetch(session, MailBox.Inbox, 0);
        else { session.Letters = verified; session.Folder = MailBox.Inbox; session.Offset = session.Filter = 0; session.Search = ""; session.Open = null; session.Writing = false; }
    }

    async Task MicrosoftLogin(bool device = false)
    {
        Preferences();
        var next = new Microsoft(Microsoft.ApplicationId);
        using var cancel = new CancellationTokenSource();
        loginCancel = cancel;
        try
        {
            if (!device)
            {
                message = L("请在浏览器中完成微软登录", "Complete Microsoft sign-in in your browser");
                Invalidate();
                await next.BrowserLogin(async uri =>
                {
                    if (!Platform.Launcher.IsSupported || !await Platform.Launcher.LaunchUriAsync(uri))
                        throw new InvalidOperationException(L("浏览器无法打开，请使用设备码登录", "Cannot open browser. Try device code."));
                }, cancel.Token);
            }
            else await next.Login(async (value, uri) =>
            {
                code = value; message = uri.ToString() + "   ·   " + value; Invalidate();
                if (Platform.Launcher.IsSupported) await Platform.Launcher.LaunchUriAsync(uri);
            }, cancel.Token);
            cancel.Token.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException) { next.Dispose(); message = L("登录已取消或超时", "Sign-in cancelled or timed out"); return; }
        catch { next.Dispose(); throw; }
        finally { loginCancel = null; code = ""; }
        if (string.IsNullOrWhiteSpace(next.Address)) { next.Dispose(); throw new InvalidOperationException(L("未获得微软账号地址", "No address returned by Microsoft")); }
        await Connect(next);
    }
    async Task Import()
    {
        var source = ms!; var destination = profile;
        var lists = await source.Import();
        if (ms != source || profile != destination) return;
        var data = space;
        foreach (var b in lists)
        {
            var old = data.Books.FirstOrDefault(x => x.Data.Id == b.Id);
            data = data.Save(old == null ? b : old.Data.Merge(b));
        }
        Save(data); Go("all");
        Imported(lists.Count, lists.Sum(b => b.Items.Length));
    }

    void OpenOutlook()
    {
        if (busy || ms == null) return;
        var account = accounts.First(x => x.Client == ms);
        SelectAccount(account); Go("mail");
    }
    async Task Fetch(MailSession a, MailBox folder, int start)
    {
        if (start < 0) return;
        var rows = await a.Client.List(folder, start);
        if (start > 0 && rows.Length == 0) { message = L("已到最后一页", "Last page reached"); return; }
        a.Letters = rows; a.Offset = start; a.Folder = folder; a.Open = null; a.Writing = false; a.Filter = 0; a.Search = "";
        Reveal(conversationList, 0, 10);
    }
    void ReplaceLetter(MailSession a, Letter value)
    {
        a.Open = value;
        a.Letters = a.Letters.Select(x => x.Id == value.Id ? value : x).ToArray();
    }
    async Task ReadMail(MailSession a, Letter item)
    {
        var letter = await a.Client.Open(item, a.Folder);
        ReplaceLetter(a, letter); a.Writing = false; Reveal(reader, 20, 0);
    }
    async Task MoveMail(MailSession a, Letter item, MailBox destination)
    {
        await a.Client.Move(item, a.Folder, destination);
        a.Letters = a.Letters.Where(x => x.Id != item.Id).ToArray(); a.Open = null;
        message = L("已移至 ", "Moved to ") + FolderName(destination);
        await Fetch(a, a.Folder, a.Letters.Length == 0 ? Math.Max(0, a.Offset - 30) : a.Offset);
    }
    void Compose(MailSession a, Letter? reply)
    {
        if (busy) return;
        if (reply != null && a.HasDraft)
        {
            message = L("请先处理当前账号的草稿", "Finish the existing draft first"); a.Writing = true; return;
        }
        if (reply != null) { a.To = reply.Sender; a.Subject = "Re: " + reply.Subject; }
        a.Writing = true; Reveal(reader, 0, 18);
    }
    void FromMail(MailSession a, Letter letter)
    {
        var now = Clock.Next();
        string folder = a.Folder switch { MailBox.Inbox => "False", MailBox.Sent => "True", _ => a.Folder.ToString() };
        var id = Clock.Key(a.Client.Address + "/" + folder + "/" + letter.Id);
        var task = Default.Items.FirstOrDefault(t => t.Id == id);
        if (task == null || task.Deleted) Store(Default.Put(new Todo(id, letter.Subject == "" ? letter.Sender : letter.Subject, now, now,
            Star: true, Notes: letter.Sender + "\n" + letter.Body[..Math.Min(8000, letter.Body.Length)], Source: "mail:" + letter.Id)));
        message = L("已添加到标记的邮件", "Added to Flagged email");
    }
}


