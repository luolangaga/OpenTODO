using AwAUI.UI;
using I = AwAUI.Icons.Lucide.LucideIcons;
namespace OpenTodo;

public sealed partial class MainPage
{
    string FolderName(MailBox folder) => L("收件箱|已发送邮件|草稿|存档|垃圾邮件|已删除邮件", "Inbox|Sent|Drafts|Archive|Junk email|Deleted items").Split('|')[(int)folder];
    static string Sender(Letter m) => m.Display != "" ? m.Display : m.Sender;
    string Subject(Letter m) => m.Subject == "" ? L("（无主题）", "(No subject)") : m.Subject;
    static string Initial(string value) => string.IsNullOrWhiteSpace(value) ? "?" : System.Globalization.StringInfo.GetNextTextElement(value.Trim()).ToUpperInvariant();
    void ToggleFolders()
    {
        if (!Reading) { ReturnToTasks(); return; }
        foldersHidden = !foldersHidden;
        if (!foldersHidden) Reveal(folders, -40, 0);
        Reveal(conversationList, foldersHidden ? 24 : -24, 0);
    }
    Node MailPage()
    {
        var area = WorkspaceArea();
        if (currentMail is not { } a || addingMail)
        {
            area.Children.Add(ConnectionForm()); return area;
        }
        var top = D("row g8", Command(I.CircleCheck, L("待办", "Tasks"), ReturnToTasks),
            T(FolderName(a.Folder), "bold"), Gap(), T(a.Client.Address, "small"), Command(I.Plus, L("添加账号", "Add account"), AddAccount));
        area.Children.Add(top);
        var ribbon = Ribbon(
            B(a.HasDraft ? L("继续编辑", "Resume draft") : L("新邮件", "New mail"), () => Compose(a, null), true),
            Command(I.RefreshCw, L("刷新", "Refresh"), () => Run(() => Fetch(a, a.Folder, a.Offset))));
        if (!a.Writing && a.Open is { } m)
        {
            if (a.Folder != MailBox.Trash) ribbon.Children.Add(Command(I.Trash, L("删除", "Delete"), () => Run(() => MoveMail(a, m, MailBox.Trash))));
            if (a.Folder != MailBox.Archive) ribbon.Children.Add(Command(I.Archive, L("存档", "Archive"), () => Run(() => MoveMail(a, m, MailBox.Archive))));
            if (a.Folder != MailBox.Inbox) ribbon.Children.Add(Command(I.Mail, L("移回收件箱", "Move to inbox"), () => Run(() => MoveMail(a, m, MailBox.Inbox))));
            ribbon.Children.Add(Command(I.ArrowLeft, L("回复", "Reply"), () => Compose(a, m)));
            ribbon.Children.Add(Command(I.Mail, m.Read ? L("标为未读", "Mark unread") : L("标为已读", "Mark read"), () => Run(async () =>
            {
                await a.Client.SetRead(m, a.Folder); ReplaceLetter(a, m with { Read = !m.Read });
            })));
            ribbon.Children.Add(Command(I.Flag, m.Flag ? L("取消标记", "Unflag") : L("标记", "Flag"), () => Run(async () =>
            {
                await a.Client.Flag(m, a.Folder); ReplaceLetter(a, m with { Flag = !m.Flag });
            }), m.Flag));
            ribbon.Children.Add(Command(I.CircleCheck, L("转为待办", "Create task"), () => FromMail(a, m)));
        }
        if (busy) { ribbon.Children.Add(Gap()); ribbon.Children.Add(T(L("正在处理…", "Working…"), "small")); }
        area.Children.Add(ribbon);
        var panes = D("row grow mailBody");
        if (!foldersHidden) panes.Children.Add(MailFolders(a));
        if (!a.Writing) panes.Children.Add(Messages(a));
        var content = Track(D("col grow scroll reader g16"), reader);
        content.Key = "reading:" + a.Client.Address + (a.Writing ? "draft" : a.Open?.Id);
        if (a.Writing) content.Children.Add(Editor(a));
        else if (a.Open is { } item)
        {
            content.Children.Add(T(Subject(item), "subject"));
            var card = D("col card g16", D("row g10", D("avatar", T(Initial(Sender(item)), "bold")),
                D("col grow g4", T(Sender(item), "bold blue"), T(item.Sender, "small")), T(item.Date, "tiny")));
            foreach (var file in item.Files ?? []) card.Children.Add(FileRow(file));
            card.Children.Add(T(item.Body, "prose")); content.Children.Add(card);
        }
        else content.Children.Add(D("empty col g12", D("emptyIcon", Ic(I.Mail, "blue", 30)),
            T(busy ? L("加载中…", "Loading…") : L("选择邮件查看内容", "Select a message"), "body")));
        panes.Children.Add(content); area.Children.Add(panes);
        return area;
    }

    Node MailFolders(MailSession current)
    {
        var box = Track(D("col scroll folders g4"), folders);
        box.Children.Add(T(L("邮箱账号", "ACCOUNTS"), "cap"));
        foreach (var a in accounts)
        {
            var id = accounts.IndexOf(a).ToString();
            box.Children.Add(Key(Tap("row accountRow g6", () => { if (!busy) SelectAccount(a); },
                Ic(a == current ? I.ChevronDown : I.ChevronRight, "ink", 14), T(a.Client.Address, "bold grow")), "account" + id));
            if (a != current) continue;
            foreach (var folder in Enum.GetValues<MailBox>())
            {
                var icon = folder switch { MailBox.Inbox => I.Mail, MailBox.Sent => I.Send, MailBox.Archive => I.Archive, MailBox.Junk => I.Ban, MailBox.Trash => I.Trash, _ => I.Pencil };
                box.Children.Add(Key(Tap("row folder g10" + (a.Folder == folder && !a.Writing ? " current" : ""), () => Run(() => Fetch(a, folder, 0)),
                    Ic(icon, "ink", 16), T(FolderName(folder), a.Folder == folder ? "bold grow" : "body grow")), "folder" + id + folder));
            }
            if (a.HasDraft) box.Children.Add(Command(I.Pencil, L("本地草稿", "Local draft"), () => Compose(a, null)));
            if (a.Client is Microsoft) box.Children.Add(Command(I.CircleCheck, L("导入待办", "Import To Do"), () => Run(Import)));
            box.Children.Add(Command(I.X, L("断开账号", "Disconnect"), () => RemoveAccount(a)));
            box.Children.Add(D("divider"));
        }
        box.Children.Add(Command(I.Plus, L("添加账号", "Add account"), AddAccount));
        return box;
    }

    Node Messages(MailSession a)
    {
        var list = D("col grow scroll");
        var tabs = D("row filters g4");
        for (int i = 0; i < 3; i++)
        {
            var index = i;
            tabs.Children.Add(Key(Tap("row cmd" + (a.Filter == i ? " tabOn" : ""), () => { a.Filter = index; Reveal(conversationList, 0, 8); },
                T(L("全部|未读|标记", "All|Unread|Flagged").Split('|')[i], a.Filter == i ? "link" : "small")), "tab" + i));
        }
        tabs.Children.Add(Gap()); tabs.Children.Add(Tool(I.ArrowUpDown, () => { a.Reverse = !a.Reverse; Reveal(conversationList, 0, 8); }));
        var visible = a.Letters.Where(l => (a.Filter == 0 || (a.Filter == 1 ? !l.Read : l.Flag)) &&
            (l.Sender + " " + l.Display + " " + l.Subject + " " + l.Preview + " " + l.Body).Contains(a.Search.Trim(), StringComparison.OrdinalIgnoreCase));
        string last = "";
        foreach (var l in a.Reverse ? visible.Reverse() : visible)
        {
            var day = l.Date.Split(' ')[0];
            if (day != last)
            {
                last = day;
                list.Children.Add(Key(D("row dayRow", T(day == today.ToString("MM-dd") ? L("今天", "Today") : day == today.AddDays(-1).ToString("MM-dd") ? L("昨天", "Yesterday") : day, "tiny")), "day" + day + l.Id));
            }
            var name = Sender(l);
            var sender = D("row g4", T(name, l.Read ? "body grow" : "bold grow"), T(l.Date.Split(' ')[^1], "tiny"));
            if (l.Flag) sender.Children.Add(Ic(I.Flag, "red", 13));
            var info = D("col grow g4", sender, T(Subject(l), l.Read ? "body" : "bold blue"));
            var snippet = l.Preview != "" ? l.Preview : l.Body;
            if (snippet != "") info.Children.Add(T(snippet[..Math.Min(snippet.Length, 140)].ReplaceLineEndings(" "), "snippet"));
            list.Children.Add(Key(Tap("row mailItem g10" + (l.Read ? "" : " unread") + (a.Open?.Id == l.Id ? " selectedMail" : ""), () => Run(() => ReadMail(a, l)),
                D("avatar hue" + name.Length % 4, T(Initial(name), "bold")), info), l.Id));
        }
        if (list.Children.Count == 0) list.Children.Add(D("empty col", T(busy ? L("加载中…", "Loading…") : L("本页暂无邮件", "No messages on this page"), "small")));
        var pager = D("row filters g6", T(L("本页未读 ", "Unread here · ") + a.Letters.Count(x => !x.Read), "tiny"), Gap(),
            Tool(I.ChevronLeft, () => { if (a.Offset > 0) Run(() => Fetch(a, a.Folder, a.Offset - 30)); }), T((a.Offset / 30 + 1).ToString(), "small"),
            Tool(I.ChevronRight, () => { if (a.Letters.Length == 30) Run(() => Fetch(a, a.Folder, a.Offset + 30)); }));
        return Track(D("col mailList", tabs, list, pager), conversationList);
    }

    Node Editor(MailSession a)
    {
        var editor = D("card col g12", T(L("发件人  ", "From  ") + a.Client.Address, "bold blue"),
            Field(a.To, L("收件人", "To"), v => a.To = v), Field(a.Subject, L("主题", "Subject"), v => a.Subject = v),
            new AwAUI.Controls.TextBox { AcceptsReturn = true, Class = "letter", Text = a.Body, TextChanged = v => a.Body = v, Watermark = L("邮件正文", "Message") },
            a.Attachment == null ? B(L("添加附件 · 2 MB", "Attach file · 2 MB"), () => Run(async () => a.Attachment = await Pick(2 * 1024 * 1024))) : FileRow(a.Attachment, () => a.Attachment = null),
            D("row g8", B(L("发送", "Send"), () => Run(async () =>
            {
                if (string.IsNullOrWhiteSpace(a.To)) throw new ArgumentException(L("请填写收件人", "Enter a recipient"));
                var draft = (a.To, a.Subject, a.Body, a.Attachment);
                await a.Client.Send(draft.To, draft.Subject, draft.Body, draft.Attachment);
                if (draft == (a.To, a.Subject, a.Body, a.Attachment)) a.Clear();
                message = L("邮件已发送", "Message sent");
            }), true), B(L("收起", "Minimize"), () => a.Writing = false), B(L("丢弃草稿", "Discard draft"), () => { if (!busy) { if (a.HasDraft && confirm != "discard") { confirm = "discard"; message = L("再次点击丢弃草稿", "Click again to discard draft"); } else { a.Clear(); confirm = message = ""; } } })));
        return editor;
    }
    Node ConnectionForm()
    {
        mailForm ??= pref;
        var form = D("card col g16 connect", T(L("添加邮箱账号", "Add an account"), "pageTitle"),
            T(L("Outlook 和 Microsoft 365", "Outlook and Microsoft 365"), "bold"));
        if (loginCancel != null) form.Children.Add(B(code + L(" 取消登录", " Cancel sign-in"), () => loginCancel?.Cancel()));
        else form.Children.Add(D("row g8", B(L("使用微软账号登录", "Sign in with Microsoft"), () => Run(() => MicrosoftLogin()), true),
            B(L("使用设备码", "Device code"), () => Run(() => MicrosoftLogin(true)))));
        form.Children.Add(D("divider"));
        form.Children.Add(T(L("其他邮箱", "Other accounts"), "bold"));
        form.Children.Add(Field(mailForm.Email, L("邮箱地址", "Email address"), s => mailForm = mailForm with { Email = s }));
        form.Children.Add(Field(mailPassword, L("应用授权码或密码，仅本次使用", "App password for this session"), s => mailPassword = s, null, true));
        form.Children.Add(D("row g12", D("grow", Label("IMAP · TLS", Field(mailForm.Imap, "imap.example.com:993", s => mailForm = mailForm with { Imap = s }))),
            D("grow", Label("SMTP · TLS", Field(mailForm.Smtp, "smtp.example.com:465", s => mailForm = mailForm with { Smtp = s })))));
        form.Children.Add(D("row g8", B(L("连接", "Connect"), () => Run(async () =>
        {
            if (mailPassword == "" || mailForm.Email.Trim() == "" || mailForm.Imap.Trim() == "" || mailForm.Smtp.Trim() == "") throw new ArgumentException(L("请填写完整的邮箱信息", "Complete the account settings"));
            var client = new InternetMail(mailForm, mailPassword);
            await Connect(client);
        }), true), B(L("返回", "Back"), () => { mailPassword = ""; if (currentMail != null) addingMail = false; else ReturnToTasks(); })));
        return D("col grow scroll setup", form);
    }
}

