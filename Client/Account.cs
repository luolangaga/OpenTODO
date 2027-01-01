using AwAUI.UI;
using I = AwAUI.Icons.Lucide.LucideIcons;
namespace OpenTodo;

public sealed partial class MainPage
{
    string password = "";
    Overview? overview;
    Policy policy = new();
    int adminLimit = 40;
    async Task SignIn(bool register)
    {
        Preferences();
        var endpoint = pref.Endpoint.Trim();
        var candidate = new Cloud(endpoint);
        try
        {
            await candidate.Authenticate(new Login(pref.Name, password), register);
            var id = Clock.Key(endpoint.TrimEnd('/') + "|" + candidate.User.Id);
            var data = Read(id, Json.Default.Workspace, Workspace.Empty(candidate.User.Id));
            pref = pref with { Endpoint = endpoint, Name = candidate.User.Name }; Preferences();
            profile = id; space = data; cloud = candidate; password = ""; Go("day");
        }
        catch { candidate.Dispose(); throw; }
        await Sync();
    }
    async Task Sync()
    {
        if (cloud == null) return;
        nextSync = DateTime.Now.AddSeconds(Math.Max(15, pref.Interval));
        var before = space;
        var after = await cloud.Sync(before);
        var merged = space.Reconcile(before, after);
        Write(profile, merged, Json.Default.Workspace); space = merged;
        if (Guid.TryParseExact(page, "N", out _) && Current == null) Go("day");
    }
    async Task Logout()
    {
        try { await cloud!.Logout(); }
        finally
        {
            cloud!.Dispose(); cloud = null; overview = null; profile = "guest";
            space = Read(profile, Json.Default.Workspace, Workspace.Empty(Clock.Id()));
            Disconnect(); Go("day");
        }
    }
    void CopyLocal()
    {
        var guest = Read("guest", Json.Default.Workspace, Workspace.Empty(Clock.Id()));
        var data = space;
        foreach (var row in guest.Books.Where(x => !x.Data.Deleted))
        {
            var b = row.Data;
            var id = Clock.Key(space.DefaultId + b.Id);
            if (data.Books.Any(x => x.Data.Id == id)) continue;
            data = data.Save(b with { Id = id, Name = b.Id == guest.DefaultId ? L("本地任务", "Local tasks") : b.Name });
        }
        Save(data);
        message = L("已复制本地清单", "Local lists copied");
    }
    Node SettingsPage()
    {
        var box = D("col grow scroll g16", D("row", T(L("设置", "Settings"), "pageTitle grow"), B(pref.English ? "简体中文" : "English", () => { pref = pref with { English = !pref.English }; Preferences(); })));
        var account = D("card col g12", D("row g8", Ic(I.Cloud, "blue"), T(L("云同步", "Cloud sync"), "sectionTitle")));
        if (cloud == null)
        {
            account.Children.Add(T(L("不登录也可以使用本地清单。端点首位注册用户为管理员。", "Stay local or sign in. The first registered user is the administrator."), "small"));
            account.Children.Add(Label(L("端点地址（含端口）", "Endpoint including port"), Field(pref.Endpoint, "https://todo.example.com:8443", s => pref = pref with { Endpoint = s })));
            account.Children.Add(D("row g12", D("grow", Field(pref.Name, L("账号", "Username"), s => pref = pref with { Name = s })),
                D("grow", Field(password, L("密码，默认至少 10 位", "Password, default minimum 10"), s => password = s, () => Run(() => SignIn(false)), true))));
            account.Children.Add(D("row g8", B(L("登录", "Sign in"), () => Run(() => SignIn(false)), true), B(L("注册", "Register"), () => Run(() => SignIn(true))), B(L("继续本地使用", "Stay local"), () => Go("day"))));
        }
        else
        {
            account.Children.Add(T(cloud.User.Name + "  ·  " + pref.Endpoint));
            account.Children.Add(D("row g8 wrap", B(L("立即同步", "Sync now"), () => Run(async () => { await Sync(); message = L("同步完成", "Synced"); }), true),
                B(L("复制本地清单到云端", "Copy local lists to cloud"), CopyLocal),
                B(L("退出登录", "Sign out"), () => Run(Logout))));
            account.Children.Add(B(L("自动同步 · ", "Auto sync · ") + (pref.Interval == 0 ? L("关闭", "Off") : pref.Interval + "s"),
                () => { pref = pref with { Interval = pref.Interval switch { 60 => 300, 300 => 0, _ => 60 } }; Preferences(); }));
            if (cloud.User.Admin) account.Children.Add(B(L("管理端点", "Manage server"), () => Run(LoadAdmin)));
        }
        box.Children.Add(account);
        var msbox = D("card col g12", D("row g8", Ic(I.Globe, "blue"), T(L("微软账户", "Microsoft account"), "sectionTitle")),
            T(L("授权后可导入 Microsoft To Do 和使用 Outlook 邮箱。", "Authorize Microsoft To Do import and Outlook mail."), "small"));
        if (ms == null)
        {
            if (loginCancel == null)
                msbox.Children.Add(D("row g8 wrap",
                    B(L("使用微软账户登录", "Sign in with Microsoft"), () => Run(() => MicrosoftLogin()), true),
                    B(L("使用设备码", "Use device code"), () => Run(() => MicrosoftLogin(true)))));
        }
        else msbox.Children.Add(D("row g8 wrap", T(ms.Address), B(L("导入待办", "Import To Do"), () => Run(Import)), B("Outlook", OpenOutlook), B(L("断开连接", "Disconnect"), () => RemoveAccount(accounts.First(x => x.Client == ms)))));
        if (loginCancel != null) msbox.Children.Add(B(code + L(" · 取消登录", " · Cancel sign-in"), () => loginCancel?.Cancel())); box.Children.Add(msbox);
        box.Children.Add(D("row g8", B(L("保存设置", "Save settings"), () => { Preferences(); message = L("设置已保存", "Settings saved"); }), B(L("配置其他邮箱", "Other mail accounts"), AddAccount), B(L("最近删除", "Recently deleted"), () => Go("trash"))));
        return box;
    }
    async Task LoadAdmin()
    {
        overview = await cloud!.Admin(); policy = overview.Policy; Go("admin");
    }
    Node AdminPage()
    {
        var data = overview!;
        var box = D("col grow scroll g16", D("row g10", Tool(I.ArrowLeft, () => Go("settings")), T(policy.Title, "pageTitle grow"), T(data.Enterprise ? "Enterprise" : "Cloudflare D1", "link")));
        var card = D("col card g12", Label(L("站点名称", "Site name"), Field(policy.Title, "OpenTODO", v => policy = policy with { Title = v })),
            D("row g10 wrap", B(L("注册", "Registration") + (policy.Registration ? " ✓" : " ×"), () => policy = policy with { Registration = !policy.Registration }),
            B(L("清单共享", "List sharing") + (policy.Sharing ? " ✓" : " ×"), () => policy = policy with { Sharing = !policy.Sharing })));
        Node Number(string label, int n, Action<int> put) => D("grow", Label(label, Field(n.ToString(), "", v => { if (int.TryParse(v, out var i)) put(i); })));
        card.Children.Add(D("row g12", Number(L("密码最短长度", "Min password"), policy.MinLength, i => policy = policy with { MinLength = i }),
            Number(L("会话时长（小时）", "Session hours"), policy.SessionHours, i => policy = policy with { SessionHours = i }),
            Number(L("用户上限", "User limit"), policy.MaxUsers, i => policy = policy with { MaxUsers = i })));
        if (data.Enterprise) card.Children.Add(Label(L("注册账号后缀（不验证邮箱）", "Registration suffix (unverified)"), Field(policy.Domain, "example.org", s => policy = policy with { Domain = s })));
        card.Children.Add(B(L("应用策略", "Apply policy"), () => Run(async () => { await cloud!.Configure(policy); await LoadAdmin(); message = L("已更新", "Updated"); }), true));
        box.Children.Add(card);
        box.Children.Add(T(L("用户管理", "Members") + " · " + data.Users.Length, "sectionTitle"));
        foreach (var member in data.Users.Take(adminLimit))
        {
            var row = D("row g8", T(member.Name + (member.Admin ? "  ·  Admin" : ""), "body grow"));
            void Act(string op) => Run(async () => { await cloud!.Manage(new(member.Name, op)); await LoadAdmin(); });
            if (member.Name != cloud!.User.Name)
            {
                row.Children.Add(B(L("注销会话", "Revoke sessions"), () => Act("revoke")));
                if (!member.Admin) row.Children.Add(B(member.Disabled ? L("启用", "Enable") : L("停用", "Disable"), () => Act(member.Disabled ? "enable" : "disable")));
                if (data.Enterprise && !member.Disabled) row.Children.Add(B(member.Admin ? L("撤销管理员", "Demote") : L("设为管理员", "Promote"), () => Act(member.Admin ? "demote" : "promote")));
            }
            box.Children.Add(Key(row, member.Name));
        }
        if (data.Users.Length > adminLimit) box.Children.Add(B(L("更多", "More"), () => adminLimit += 40));
        if (data.Enterprise) box.Children.Add(D("card col g12", T(L("审计日志", "Audit log"), "sectionTitle"), T(string.Join("\n", data.Audit), "prose")));
        return box;
    }
}



