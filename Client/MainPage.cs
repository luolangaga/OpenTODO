using AwAUI.UI;
using AwAUI.Svg;
using AwAUI.Platform;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using I = AwAUI.Icons.Lucide.LucideIcons;
using Button = AwAUI.Controls.Button;
using Input = AwAUI.Controls.TextBox;
using Text = AwAUI.UI.Text;

namespace OpenTodo;

public sealed partial class MainPage : Component
{
    static readonly string Home = Environment.GetEnvironmentVariable("OPENTODO_HOME") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenTODO");
    static T Read<T>(string file, JsonTypeInfo<T> type, T fallback)
    {
        var path = Path.Combine(Home, file + ".json");
        return File.Exists(path) ? JsonSerializer.Deserialize(File.ReadAllText(path), type) ?? fallback : fallback;
    }
    static void Write<T>(string file, T value, JsonTypeInfo<T> type)
    {
        Directory.CreateDirectory(Home);
        string path = Path.Combine(Home, file + ".json");
        var tmp = path + "." + Clock.Id();
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, type));
        File.Move(tmp, path, true);
    }
    Settings pref = Read("settings", Json.Default.Settings, new Settings());
    Workspace space = Read("guest", Json.Default.Workspace, Workspace.Empty(Clock.Id()));
    string profile = "guest", page = "day", query = "", draft = "", message = "", selected = "", panel = "", sort = "date";
    Cloud? cloud;
    bool busy, showDone = false, quickStar;
    int limit = 60;
    DateOnly? quickDate;
    DateTime nextSync;
    DateOnly today = DateOnly.FromDateTime(DateTime.Now);
    IDisposable? timer;
    readonly HashSet<string> notified = [];
    string L(string zh, string en) => pref.English ? en : zh;
    CultureInfo Culture => CultureInfo.GetCultureInfo(L("zh-CN", "en-US"));
    string DateLabel(DateOnly d) => d.ToString(L("M月d日 ddd", "ddd, MMM d"), Culture);
    string Name(Book b) => b.Id == space.DefaultId ? L("任务", "Tasks") : b.Name;
    Book Default => space.Books.First(x => x.Data.Id == space.DefaultId).Data;
    Book? Current => space.Books.FirstOrDefault(b => b.Data.Id == page)?.Data;
    IEnumerable<Book> Lists => space.Books.Select(r => r.Data).Where(b => !b.Deleted);
    IEnumerable<(Book b, Todo t)> All => Lists.SelectMany(b => b.Items.Where(t => !t.Deleted).Select(t => (b, t)));
    void Save(Workspace data)
    {
        Write(profile, data, Json.Default.Workspace);
        space = data;
        nextSync = DateTime.Now.AddSeconds(3);
        Invalidate();
    }
    void Store(Book b) => Save(space.Save(b));
    void Preferences() { Write("settings", pref, Json.Default.Settings); Invalidate(); }
    void Go(string key)
    {
        if (IsTaskView) lastTaskPage = page;
        addingMail = false; reverse = showDone = false; menu = ""; quickAlarm = null; quickRepeat = ""; grouping = key == "plan" ? "due" : ""; page = key; sort = key == "plan" ? "due" : "date"; editId = confirm = selected = panel = query = message = draft = ""; quickDate = null; quickStar = false; limit = 60;
        Invalidate();
    }
    void Change(Action action)
    {
        try { action(); } catch (Exception ex) { message = Error(ex); }
        Invalidate();
    }
    string Error(Exception ex) => ex is HttpRequestException h ? h.StatusCode switch
    {
        System.Net.HttpStatusCode.Unauthorized => L("登录失败或会话已失效", "Invalid credentials or session expired"),
        System.Net.HttpStatusCode.Forbidden => L("无权限或注册已关闭", "Forbidden or registration closed"),
        System.Net.HttpStatusCode.Conflict => L("账号已存在或版本冲突，请重试", "Name taken or version conflict. Retry."),
        System.Net.HttpStatusCode.BadRequest => L("检查输入格式、密码长度或清单大小", "Check inputs, password length or list size"),
        _ => h.Message
    } : ex.Message;
    async void Run(Func<Task> action)
    {
        if (busy) return;
        busy = true; message = ""; Invalidate();
        try { await action(); }
        catch (Exception ex) { message = Error(ex); }
        finally { busy = false; if (IsMounted) Invalidate(); }
    }
    protected override void OnMount()
    {
        if (Root is { } root) AwAUI.Themes.Fluent.FluentTheme.SetVariant(root, AwAUI.Themes.Fluent.FluentThemeVariant.Light);
        if (HostWindow != null) HostWindow.StateChanged += WindowChanged;
        var dispatcher = Reactive.CurrentThreadDispatcher ?? Reactive.DefaultDispatcher!;
        timer = new System.Threading.Timer(_ => dispatcher.Post(Tick), null, 1000, 5000);
    }
    protected override void OnUnmount() { if (HostWindow != null) HostWindow.StateChanged -= WindowChanged; StopMotion(); timer?.Dispose(); loginCancel?.Cancel(); cloud?.Dispose(); Disconnect(); }
    void Tick()
    {
        if (!IsMounted) return;
        var now = DateTime.Now;
        if (DateOnly.FromDateTime(now) != today) { today = DateOnly.FromDateTime(now); Invalidate(); }
        foreach (var (_, t) in All.Where(x => !x.t.Done && x.t.Reminder <= DateTimeOffset.Now))
        {
            if (!notified.Add(t.Id + t.Reminder!.Value.UtcTicks)) continue;
            message = L("提醒 · ", "Reminder · ") + t.Title;
            Invalidate(); Notify(t);
        }
        if (!busy && cloud != null && pref.Interval > 0 && now >= nextSync) Run(Sync);
    }
    async void Notify(Todo t)
    {
        try
        {
            if (Platform.Notifications.IsSupported)
                await Platform.Notifications.ShowAsync(new NotificationRequest { Id = t.Id, Title = "OpenTODO", Body = t.Title });
        }
        catch (Exception) { /* The in-app reminder remains visible. */ }
    }
    static Text T(string s, string css = "body") => new(s) { Class = css };
    static Div D(string css, params Node[] nodes) => new() { Class = css, Children = [.. nodes] };
    static Icon Ic(SvgDocument doc, string css = "ink", int px = 18) => new(doc) { Size = px + "px", Class = css };
    Div Tap(string css, Action action, params Node[] nodes) => new() { Class = css + " hit", OnClick = _ => Change(action), Children = [.. nodes] };
    Button B(string text, Action action, bool primary = false) => new()
    {
        Children = [new Text(text)],
        IsAccent = primary,
        OnClick = _ => Change(action),
        Class = "action"
    };
    Input Field(string value, string hint, Action<string> set, Action? submit = null, bool password = false) => new()
    {
        Watermark = hint,
        Text = value,
        IsPassword = password,
        TextChanged = set,
        OnSubmit = submit == null ? null : _ => Change(submit)
    };
    Div Label(string name, Node field) => D("col g6 fieldGroup", T(name, "small"), field);
    Div Tool(SvgDocument doc, Action action, string css = "ink") => Tap("tool", action, Ic(doc, css));
    static Div Gap() => D("grow");
    new static Node Key(Node node, string key) { node.Key = key; return node; }
    (string key, string text, SvgDocument icon, string color)[] Views => [
        ("day",L("我的一天","My Day"),I.Sun,"blue"),
        ("star",L("重要","Important"),I.Star,"orange"),
        ("plan",L("计划内","Planned"),I.Calendar,"green"),
        ("all",L("全部","All"),I.Layers,"purple"),
        ("assigned",L("分配给我","Assigned to me"),I.User,"blue"),
        ("flag",L("标记的邮件","Flagged email"),I.Flag,"red"),
        ("done",L("已完成","Completed"),I.CircleCheck,"muted"),
        (space.DefaultId,L("任务","Tasks"),I.House,"blue")];
    bool Matches(string key, Book b, Todo t) => key switch
    {
        "day" => t.Day == today,
        "plan" => t.Due != null,
        "star" => t.Star,
        "done" => t.Done,
        "all" => true,
        "assigned" => cloud != null && string.Equals(t.Assigned, cloud.User.Name, StringComparison.OrdinalIgnoreCase),
        "flag" => t.Source.StartsWith("mail:"),
        _ => b.Id == key
    };
    Div Nav(string id, string name, SvgDocument icon, string color, int count = -1)
    {
        var active = page == id && query == "";
        var stripe = D("stripe");
        if (active) stripe.Ref = marker = new Ref<Element>();
        var row = Tap("nav" + (page == id && query == "" ? " active" : ""), () => Go(id), active ? stripe : D("stripe blank"), Ic(icon, active ? "blue" : color, 19), T(name, "navtext grow"),
            count > 0 ? D("row total", T(count.ToString(), active ? "link" : "tiny")) : D("blank"));
        row.Key = id; return row;
    }
    Node Sidebar()
    {
        var rows = All.ToArray();
        var nav = D("col scroll grow g4", T(L("智能清单", "SMART LISTS"), "cap"));
        foreach (var view in Views) nav.Children.Add(Nav(view.key, view.text, view.icon, view.color, rows.Count(x => (view.key == "done" || !x.t.Done) && Matches(view.key, x.b, x.t))));
        nav.Children.Add(D("divider"));
        nav.Children.Add(D("row listHeading", T(L("我的清单", "MY LISTS"), "cap"), Gap(), Tool(I.Plus, () => ListForm(null))));
        foreach (var g in Lists.Where(b => b.Id != space.DefaultId).OrderBy(b => b.Group).GroupBy(b => b.Group))
        {
            if (g.Key != "") nav.Children.Add(Key(D("row g8 group", Ic(I.Folder, "muted", 15), T(g.Key, "small")), "group" + g.Key));
            foreach (var b in g) nav.Children.Add(Nav(b.Id, b.Name, I.List, "green", rows.Count(x => !x.t.Done && x.b.Id == b.Id)));
        }
        nav.Children.Add(Tap("nav", () => ListForm(null), D("stripe blank"), Ic(I.Plus, "blue"), T(L("新建清单", "New list"), "link")));
        return Track(D("folders col g4",
            nav, D("divider"),
            Tap("profile", () => Go("settings"), D("avatar", Ic(cloud == null ? I.User : I.Cloud, "blue", 19)),
                D("col grow g4", T(cloud?.User.Name ?? L("本地账户", "Local account"), "bold"),
                T(busy ? L("处理中…", "Working…") : cloud == null ? L("登录并同步", "Sign in to sync") : space.Books.Any(x => x.Dirty) ? L("等待同步", "Pending sync") : L("已同步", "Synced"), "tiny")),
                Ic(I.ChevronRight, "muted", 16))), rail);
    }
    protected override Node Build()
    {
        AnimateChanges();
        var root = D("row grow workspace", ApplicationRail());
        var body = D("col grow mailCanvas");
        if (message != "") body.Children.Add(Tap("notice", () => message = "", T(message, "small grow"), Ic(I.X, "muted", 15)));
        body.Children.Add(MailMode ? MailPage() : TaskWorkspace());
        root.Children.Add(body);
        var shell = D("app col", Chrome(), root);
        foreach (var f in flights) shell.Children.Add(FlightLayer(f));
        if (menu != "") shell.Children.Add(Flyout());
        if (importResult is { } result) shell.Children.Add(ImportDialog(result.Lists, result.Tasks));
        return shell;
    }
}


