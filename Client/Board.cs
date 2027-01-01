using AwAUI.UI;
using AwAUI.Svg;
using I = AwAUI.Icons.Lucide.LucideIcons;
namespace OpenTodo;

public sealed partial class MainPage
{
    static readonly SvgDocument FilledStar = SvgDocument.Parse("""<svg width="24" height="24" viewBox="0 0 24 24"><path fill="#185abd" d="M12 1 L15.4 8.1 23 9.2 17.5 14.6 18.8 22.2 12 18.6 5.2 22.2 6.5 14.6 1 9.2 8.6 8.1 Z"/></svg>""");
    string Title => query != "" ? L("搜索结果", "Search results") : Current is { } b ? Name(b) : Views.FirstOrDefault(x => x.key == page).text ?? "OpenTODO";
    Div Command(SvgDocument icon, string name, Action invoke, bool active = false) => Tap("row cmd g6" + (active ? " current" : ""), invoke, Ic(icon, active ? "blue" : "ink", 17), T(name, active ? "link" : "small"));
    string GroupTitle(Book b, Todo t) => grouping switch
    {
        "list" => Name(b),
        "star" => t.Star ? L("重要", "Important") : L("其他", "Other"),
        "due" => t.Due is not { } due ? L("无日期", "No date") : due < today ? L("已过期", "Overdue") : due <= today.AddDays(1) ? Friendly(due) :
            due <= today.AddDays(7) ? L("未来七天", "Next seven days") : L("更晚", "Later"),
        _ => ""
    };
    Node Board()
    {
        rows.Clear();
        var entries = All.Where(x => query != "" ? (x.t.Title + " " + x.t.Notes + " " + Name(x.b) + " " + string.Join(" ", (x.t.Steps ?? []).Select(s => s.Text))).Contains(query, StringComparison.OrdinalIgnoreCase) : Matches(page, x.b, x.t)).ToArray();
        bool Pending(Todo t) => !t.Done || finishing.Contains(t.Id);
        var done = entries.Where(x => !Pending(x.t)).OrderByDescending(x => x.t.Changed).ToList();
        var pending = entries.Where(x => Pending(x.t));
        var ordered = sort switch
        {
            "name" => pending.OrderBy(x => x.t.Title),
            "star" => pending.OrderByDescending(x => x.t.Star),
            "due" => pending.OrderBy(x => x.t.Due ?? DateOnly.MaxValue),
            _ => pending.OrderByDescending(x => x.t.Created)
        };
        var count = entries.Length - done.Count;
        var wrap = D("col grow board");
        var caption = D("row filters g8", Ic(query != "" ? I.Search : Views.FirstOrDefault(x => x.key == page).icon ?? I.List, "blue", 18),
            T(page == "done" && query == "" ? L("已完成", "Completed") : L("待处理", "Open"), "link"), T((page == "done" && query == "" ? done.Count : count).ToString(), "small"), Gap());
        if (Current is { } list && list.Id != space.DefaultId) caption.Children.Add(Tool(I.Ellipsis, () => ListForm(list)));
        if (CanCompose) wrap.Children.Add(Composer());
        var content = D(grid ? "col grow scroll sheet" : "col grow scroll cards");
        content.Children.Add(caption);
        if (grid && entries.Length > 0) content.Children.Add(D("row columns g10", D("tool"), T(L("标题", "Title"), "small grow"), D("row due", T(L("截止日期", "Due date"), "small")), T(L("重要", "Star"), "tiny")));
        if (entries.Length == 0) content.Children.Add(D("empty col g12",
            D("emptyIcon", Ic(query != "" ? I.Search : page == "day" ? I.Sun : I.ClipboardCheck, "blue", 32)),
            T(query != "" ? L("没有匹配的任务", "No matching tasks") : page == "day" ? L("今天想完成什么？", "What’s on for today?") : L("暂无任务", "No tasks yet"), "emptyTitle"),
            T(page == "day" && query == "" ? DateLabel(today) : query != "" ? L("换个关键词试试", "Try another keyword") : Title, "small")));
        var groups = (reverse ? ordered.Reverse() : ordered).GroupBy(x => grouping == "list" ? x.b.Id : GroupTitle(x.b, x.t));
        int left = limit;
        foreach (var g in grouping == "due" ? groups.OrderBy(g => g.Min(x => x.t.Due ?? DateOnly.MaxValue)) : groups.AsEnumerable())
        {
            if (left <= 0) break;
            if (g.Key != "") content.Children.Add(Key(D("row section g8", T(grouping == "list" ? Name(g.First().b) : g.Key, "bold"), T(g.Count().ToString(), "tiny")), "group:" + g.Key));
            foreach (var (b, t) in g.Take(left)) { content.Children.Add(Row(b, t)); left--; }
        }
        if (done.Count > 0)
        {
            if (page != "done" || query != "") content.Children.Add(Tap("row section g8", () => showDone = !showDone, Ic(showDone ? I.ChevronDown : I.ChevronRight, "ink", 16), T(L("已完成", "Completed"), "bold"), T(done.Count.ToString(), "small")));
            if (showDone || (page == "done" && query == "")) foreach (var (b, t) in done.Take(limit)) content.Children.Add(Row(b, t));
        }
        if (count > limit || ((showDone || page == "done") && done.Count > limit)) content.Children.Add(B(L("显示更多", "More"), () => limit += 60));
        wrap.Children.Add(Track(content, sheet)); return wrap;
    }
    Node Composer()
    {
        var date = quickDate ?? (page == "plan" ? today : null);
        return D("col composer",
            Track(D("row entry g10", Ic(I.Plus, "blue", 21), new Input { Ref = draftInput, Class = "plain grow", Value = draft, Placeholder = L("添加任务，按 Enter 保存", "Add a task and press Enter"), OnInput = e => Change(() => draft = e.Value), OnSubmit = _ => Change(Add) },
                page == "star" ? D("tool", Ic(FilledStar, "blue")) : StarButton(quickStar, () => quickStar = !quickStar)), inputLine),
            D("row footer g4 wrap",
                Command(I.Calendar, date is { } d ? Friendly(d) : L("日期", "Date"), () => Dates(date, v => quickDate = v), date != null),
                Command(I.Bell, quickAlarm?.LocalDateTime.ToString("MM/dd HH:mm") ?? L("提醒", "Remind"), () => Remind(quickAlarm, v => quickAlarm = v), quickAlarm != null),
                Command(I.RefreshCw, quickRepeat == "" ? L("重复", "Repeat") : RepeatName(quickRepeat), () => Repeats(quickRepeat, v => quickRepeat = v), quickRepeat != ""),
                Gap(), B(L("添加", "Add"), Add, true)));
    }
    void Add()
    {
        if (menu != "" || importResult != null || string.IsNullOrWhiteSpace(draft)) return;
        var stamp = Clock.Next(); var id = Clock.Id();
        Store((Current ?? Default).Put(new Todo(id, draft.Trim(), stamp, stamp, Star: page == "star" || quickStar,
            Day: page == "day" ? today : null, Due: quickDate ?? (page == "plan" ? today : null), Reminder: quickAlarm, Repeat: quickRepeat)));
        LaunchTask(id); draft = quickRepeat = ""; quickStar = false; quickDate = null; quickAlarm = null;
    }
    Node Row(Book b, Todo t)
    {
        bool leaving = finishing.Contains(t.Id);
        var meta = D("row g8");
        if (page != b.Id) meta.Children.Add(T(Name(b), "tiny"));
        if (t.Steps is { Length: > 0 } s) meta.Children.Add(T($"{s.Count(x => x.Done)}/{s.Length}", "tiny"));
        if (t.Day == today && page != "day") meta.Children.Add(Ic(I.Sun, "blue", 14));
        if (t.Reminder != null) meta.Children.Add(Ic(I.Bell, "muted", 14));
        if (t.Repeat != "") meta.Children.Add(Ic(I.RefreshCw, "muted", 14));
        if (t.Files is { Length: > 0 }) meta.Children.Add(Ic(I.Paperclip, "muted", 14));
        if (t.Notes != "") meta.Children.Add(Ic(I.FileText, "muted", 14));
        var info = Tap("col grow g4 rowInfo", () => { editId = ""; selected = selected == t.Id ? "" : t.Id; panel = ""; }, T(t.Title, t.Done ? "finished" : "body"));
        if (meta.Children.Count > 0) info.Children.Add(meta);
        var deadline = Tap("row g6 " + (grid ? "due" : "cmd"), () => Dates(t.Due, v =>
        {
            var current = All.FirstOrDefault(x => x.b.Id == b.Id && x.t.Id == t.Id);
            if (current.t == null) return;
            Store(current.b.Put(current.t.Edit() with { Due = v }));
            Reflow();
            if (editId == t.Id) date = v?.ToString("O") ?? "";
        }), Ic(I.Calendar, t.Due == null ? "faint" : "blue", 15), T(t.Due is { } d ? Friendly(d) : "", t.Due < today && !t.Done ? "small red" : "small"));
        var row = D("row task g10" + (grid ? "" : " cardRow") + (selected == t.Id ? " chosen" : "") + (leaving ? " leaving" : ""),
            Tool(t.Done ? I.CircleCheck : I.Circle, () => Toggle(b, t), "blue"), info, deadline,
            StarButton(t.Star, () => { Store(b.Put(t.Edit() with { Star = !t.Star })); Reflow(); }));
        if (flights.FirstOrDefault(f => f.Id == t.Id) is { } flight)
        {
            row.Class += " arriving";
            row.Children.Add(Track(D(grid ? "edge" : "edge boxEdge"), flight.Edge));
        }
        row.Ref = rows[t.Id] = new Ref<Element>(); row.Key = t.Id; return row;
    }
    Node Suggestions()
    {
        var box = Side(L("建议", "Suggestions"));
        var rows = All.Where(x => !x.t.Done && x.t.Day != today).OrderByDescending(x => x.t.Star).ThenBy(x => x.t.Due ?? DateOnly.MaxValue).Take(50).ToList();
        if (rows.Count == 0) box.Children.Add(T(L("暂无其他待办任务", "No more tasks to suggest"), "small"));
        foreach (var (b, t) in rows) box.Children.Add(Key(Tap("row task g8", () => Store(b.Put(t.Edit() with { Day = today })), Ic(I.Plus, "blue"), T(t.Title, "grow body")), t.Id));
        return box;
    }
}

